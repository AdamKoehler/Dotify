using System.Net;
using System.Net.Http.Json;
using Dotify.Server.Data;
using Dotify.Server.Features.Import;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dotify.Server.Tests;

public class ImportTests(DotifyApiFactory factory) : IClassFixture<DotifyApiFactory>
{
    private static string UniqueId() => $"rel{Guid.NewGuid():N}"[..16];

    private static async Task<string> CodeOf(HttpResponseMessage resp)
    {
        var problem = await resp.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        return problem!["code"].ToString()!;
    }

    private static async Task<ImportJobDto> QueueAsync(HttpClient admin, string identifier)
    {
        var resp = await admin.PostAsJsonWithCsrfAsync(
            "/api/admin/import/jobs", new { identifier });

        Assert.Equal(HttpStatusCode.Accepted, resp.StatusCode);

        return (await resp.Content.ReadFromJsonAsync<ImportJobDto>())!;
    }

    /// <summary>
    /// The runner polls, so a job is still queued when the POST returns. The
    /// budget is generous because a container is slower than a laptop.
    /// </summary>
    private static async Task<ImportJobDto> WaitForTerminalAsync(HttpClient admin, Guid jobId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);

        while (DateTime.UtcNow < deadline)
        {
            var jobs = await admin.GetFromJsonAsync<List<ImportJobDto>>("/api/admin/import/jobs");
            var job = jobs!.SingleOrDefault(j => j.Id == jobId);

            if (job is not null &&
                job.Status is nameof(ImportJobStatus.Completed) or nameof(ImportJobStatus.Failed))
            {
                return job;
            }

            await Task.Delay(250);
        }

        throw new TimeoutException($"Job {jobId} never reached a terminal status.");
    }

    [Fact]
    public async Task Import_fills_the_library_with_credited_tracks()
    {
        var id = UniqueId();
        factory.Imports.Stage(id, ("01-opener.mp3", "Opener"), ("02-closer.mp3", "Closer"));

        var admin = await TestData.AdminClientAsync(factory);
        var queued = await QueueAsync(admin, id);
        var job = await WaitForTerminalAsync(admin, queued.Id);

        Assert.Equal(nameof(ImportJobStatus.Completed), job.Status);
        Assert.Equal(2, job.TotalFiles);
        Assert.Equal(2, job.CompletedFiles);
        Assert.Equal(2, job.Files.Count);
        Assert.All(job.Files, f => Assert.Equal("accepted", f.Status));
        Assert.All(job.Files, f => Assert.NotNull(f.TrackId));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
        var album = await db.Albums
            .Include(a => a.Tracks)
            .SingleAsync(a => a.SourceUrl == $"https://archive.org/details/{id}");

        Assert.Equal("CC BY-NC-SA 4.0", album.License);
        Assert.Equal(FakeImportSource.DefaultLicenseUrl, album.LicenseUrl);
        Assert.Equal(FakeImportSource.DefaultCreator, album.Attribution);
        Assert.Equal(2, album.Tracks.Count);
        Assert.Contains(album.Tracks, t => t.Title == "Opener");
        Assert.Contains(album.Tracks, t => t.Title == "Closer");
        Assert.All(album.Tracks, t => Assert.Equal("CC BY-NC-SA 4.0", t.License));
    }

    [Fact]
    public async Task Re_queueing_a_completed_item_is_a_conflict_and_downloads_nothing()
    {
        var id = UniqueId();
        factory.Imports.Stage(id, ("01-only.mp3", "Only"));

        var admin = await TestData.AdminClientAsync(factory);
        var queued = await QueueAsync(admin, id);
        await WaitForTerminalAsync(admin, queued.Id);

        var before = factory.Imports.OpenCount;

        var resp = await admin.PostAsJsonWithCsrfAsync(
            "/api/admin/import/jobs", new { identifier = id });

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        Assert.Equal("import_already_queued", await CodeOf(resp));

        // The whole point of checking the identifier: no bandwidth spent
        // discovering a duplicate the SHA-256 check would only catch afterwards.
        Assert.Equal(before, factory.Imports.OpenCount);
    }

    [Fact]
    public async Task Queueing_an_unknown_identifier_is_a_404()
    {
        var admin = await TestData.AdminClientAsync(factory);

        var resp = await admin.PostAsJsonWithCsrfAsync(
            "/api/admin/import/jobs", new { identifier = UniqueId() });

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        Assert.Equal("not_found", await CodeOf(resp));
    }

    [Fact]
    public async Task Queueing_a_blank_identifier_is_a_400()
    {
        var admin = await TestData.AdminClientAsync(factory);

        var resp = await admin.PostAsJsonWithCsrfAsync(
            "/api/admin/import/jobs", new { identifier = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Equal("invalid_input", await CodeOf(resp));
    }

    [Fact]
    public async Task Queueing_an_item_with_no_importable_audio_is_a_400()
    {
        var id = UniqueId();
        factory.Imports.Stage(id, []);

        var admin = await TestData.AdminClientAsync(factory);

        var resp = await admin.PostAsJsonWithCsrfAsync(
            "/api/admin/import/jobs", new { identifier = id });

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Equal("invalid_input", await CodeOf(resp));
    }

    [Fact]
    public async Task A_failed_job_can_be_queued_again()
    {
        var id = UniqueId();
        factory.Imports.Stage(id, ("01-track.mp3", "Track"));

        var admin = await TestData.AdminClientAsync(factory);

        factory.Imports.OpenFailure = new HttpRequestException("archive.org is down");
        try
        {
            var first = await QueueAsync(admin, id);
            var failed = await WaitForTerminalAsync(admin, first.Id);

            Assert.Equal(nameof(ImportJobStatus.Failed), failed.Status);
            Assert.NotNull(failed.Error);
        }
        finally
        {
            factory.Imports.OpenFailure = null;
        }

        // Losing power or network mid-import is the normal case on a self-hosted
        // box, so a failed job must not be permanently poisoned by its own row.
        var retried = await QueueAsync(admin, id);
        var completed = await WaitForTerminalAsync(admin, retried.Id);

        Assert.Equal(nameof(ImportJobStatus.Completed), completed.Status);
        Assert.Equal(1, completed.CompletedFiles);
        Assert.Single(completed.Files);
    }

    [Fact]
    public async Task Search_marks_items_already_in_the_library()
    {
        var id = UniqueId();
        factory.Imports.Stage(id, ("01-track.mp3", "Track"));

        var admin = await TestData.AdminClientAsync(factory);

        var before = await admin.GetFromJsonAsync<ImportSearchResponseDto>(
            $"/api/admin/import/search?q={id}");
        Assert.All(before!.Items, i => Assert.False(i.AlreadyImported));

        var queued = await QueueAsync(admin, id);
        await WaitForTerminalAsync(admin, queued.Id);

        var after = await admin.GetFromJsonAsync<ImportSearchResponseDto>(
            $"/api/admin/import/search?q={id}");

        Assert.Contains(after!.Items, i => i.Identifier == id && i.AlreadyImported);
    }

    [Fact]
    public async Task Search_derives_a_display_license_from_the_deed_url()
    {
        var id = UniqueId();
        factory.Imports.Stage(id, ("01-track.mp3", "Track"));

        var admin = await TestData.AdminClientAsync(factory);
        var page = await admin.GetFromJsonAsync<ImportSearchResponseDto>(
            $"/api/admin/import/search?q={id}");

        var item = page!.Items.Single(i => i.Identifier == id);

        Assert.Equal("CC BY-NC-SA 4.0", item.License);
        Assert.Equal(FakeImportSource.DefaultLicenseUrl, item.LicenseUrl);
        Assert.Equal($"https://archive.org/details/{id}", item.DetailsUrl);
    }

    /// <summary>
    /// Much of the netlabels collection carries no licenseurl at all. Such an
    /// item still imports, with null license fields, so the admin sees the gap
    /// rather than the app inventing a license it cannot support.
    /// </summary>
    [Fact]
    public async Task An_item_with_no_license_metadata_imports_with_null_license_fields()
    {
        var id = UniqueId();
        factory.Imports.Stage(id, [("01-track.mp3", "Track")], licenseUrl: null);

        var admin = await TestData.AdminClientAsync(factory);

        var page = await admin.GetFromJsonAsync<ImportSearchResponseDto>(
            $"/api/admin/import/search?q={id}");
        var found = page!.Items.Single(i => i.Identifier == id);

        Assert.Null(found.License);
        Assert.Null(found.LicenseUrl);

        var queued = await QueueAsync(admin, id);
        var job = await WaitForTerminalAsync(admin, queued.Id);
        Assert.Equal(nameof(ImportJobStatus.Completed), job.Status);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
        var album = await db.Albums
            .SingleAsync(a => a.SourceUrl == $"https://archive.org/details/{id}");

        Assert.Null(album.License);
        Assert.Null(album.LicenseUrl);
    }

    [Fact]
    public async Task Import_endpoints_are_admin_only()
    {
        var listener = await TestData.ListenerClientAsync(factory, "imp");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await listener.GetAsync("/api/admin/import/jobs")).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await listener.GetAsync("/api/admin/import/search?q=x")).StatusCode);

        var queue = await listener.PostAsJsonWithCsrfAsync(
            "/api/admin/import/jobs", new { identifier = "anything" });

        Assert.Equal(HttpStatusCode.Forbidden, queue.StatusCode);
    }

    [Fact]
    public async Task Import_endpoints_reject_an_anonymous_caller()
    {
        var anonymous = factory.CreateClient();

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/admin/import/jobs")).StatusCode);
    }

    [Fact]
    public async Task Queueing_without_a_csrf_token_is_403_csrf_failed()
    {
        var admin = await TestData.AdminClientAsync(factory);

        var resp = await admin.PostAsJsonAsync(
            "/api/admin/import/jobs", new { identifier = "anything" });

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        Assert.Equal("csrf_failed", await CodeOf(resp));
    }
}
