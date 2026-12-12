using System.Net;
using System.Net.Http.Json;
using System.Text;
using Dotify.Server.Data;
using Dotify.Server.Features.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dotify.Server.Tests;

public class UploadTests : IClassFixture<DotifyApiFactory>
{
    private readonly DotifyApiFactory _factory;
    public UploadTests(DotifyApiFactory factory) => _factory = factory;

    private record UploadResult(string FileName, string Status, string? Reason, Guid? TrackId);

    private static string Unique() => Guid.NewGuid().ToString("N")[..12];

    private async Task<HttpClient> AdminClientAsync()
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonWithCsrfAsync("/api/auth/login",
            new { userName = "admin", password = "AdminPass1!" });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return client;
    }

    private async Task<HttpClient> ListenerClientAsync()
    {
        var name = "up" + Unique();
        var client = _factory.CreateClient();
        var signup = await client.PostAsJsonWithCsrfAsync("/api/auth/signup",
            new { userName = name, email = $"{name}@example.com", password = "Password1!" });

        Assert.Equal(HttpStatusCode.Created, signup.StatusCode);
        return client;
    }

    private static MultipartFormDataContent Form(params (string FileName, string Content)[] files)
    {
        var form = new MultipartFormDataContent();

        foreach (var (fileName, content) in files)
        {
            var part = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
            form.Add(part, "files", fileName);
        }

        return form;
    }

    private static async Task<List<UploadResult>> ResultsOf(HttpResponseMessage resp)
    {
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<List<UploadResult>>())!;
    }

    private Task<HttpResponseMessage> UploadAsync(HttpClient client, MultipartFormDataContent form) =>
        client.PostWithCsrfAsync("/api/admin/tracks", form);

    [Fact]
    public async Task Uploading_requires_the_admin_role()
    {
        var listener = await ListenerClientAsync();

        var resp = await UploadAsync(listener, Form(($"{Unique()}.mp3", "bytes")));

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task Uploading_anonymously_returns_401()
    {
        var resp = await UploadAsync(_factory.CreateClient(), Form(($"{Unique()}.mp3", "bytes")));

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Uploading_without_the_antiforgery_header_is_rejected()
    {
        var admin = await AdminClientAsync();

        // Deliberately not PostWithCsrfAsync. The endpoint carries no
        // DisableAntiforgery, so it inherits the /api group's filter like every
        // other mutation; a multipart body must not be an exception to CSRF.
        var resp = await admin.PostAsync("/api/admin/tracks", Form(($"{Unique()}.mp3", "bytes")));

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        var problem = await resp.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("csrf_failed", problem!["code"].ToString());
    }

    [Fact]
    public async Task An_accepted_file_creates_a_track_with_its_artist_and_album()
    {
        var admin = await AdminClientAsync();
        var marker = Unique();
        _factory.Tags.StageForContent(
            marker, new TrackTags("So What", "Miles Davis", "Kind of Blue", 1, 1959, 545, null));

        var resp = await UploadAsync(admin, Form(($"{marker}.mp3", $"audio-{marker}")));

        var result = Assert.Single(await ResultsOf(resp));
        Assert.Equal(UploadService.Accepted, result.Status);
        Assert.Null(result.Reason);
        Assert.NotNull(result.TrackId);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
        var track = await db.Tracks
            .Include(t => t.Album)
            .Include(t => t.Artist)
            .SingleAsync(t => t.Id == result.TrackId);

        Assert.Equal("So What", track.Title);
        Assert.Equal("Miles Davis", track.Artist!.Name);
        Assert.Equal("Kind of Blue", track.Album!.Title);
        Assert.Equal(1959, track.Album.Year);
        Assert.Equal(1, track.TrackNumber);
        Assert.Equal(545, track.DurationSeconds);
        Assert.Equal("audio/mpeg", track.ContentType);
    }

    [Fact]
    public async Task An_accepted_file_lands_on_disk_at_the_recorded_path()
    {
        var admin = await AdminClientAsync();
        var marker = Unique();

        var resp = await UploadAsync(admin, Form(($"{marker}.mp3", $"audio-{marker}")));
        var result = Assert.Single(await ResultsOf(resp));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
        var track = await db.Tracks.SingleAsync(t => t.Id == result.TrackId);

        var absolute = Path.Combine(_factory.DataRoot, track.FilePath);
        Assert.True(File.Exists(absolute), $"Expected audio at {absolute}.");
        Assert.Equal($"audio-{marker}", await File.ReadAllTextAsync(absolute));
    }

    [Fact]
    public async Task The_same_bytes_uploaded_twice_are_rejected_as_duplicate()
    {
        var admin = await AdminClientAsync();
        var marker = Unique();

        var first = await UploadAsync(admin, Form(($"{marker}.mp3", $"audio-{marker}")));
        Assert.Equal(UploadService.Accepted, Assert.Single(await ResultsOf(first)).Status);

        // A different name carrying identical bytes is still the same recording.
        var second = await UploadAsync(admin, Form(($"renamed-{marker}.mp3", $"audio-{marker}")));
        var result = Assert.Single(await ResultsOf(second));

        Assert.Equal(UploadService.Rejected, result.Status);
        Assert.Equal(UploadService.Duplicate, result.Reason);
        Assert.Null(result.TrackId);
    }

    [Fact]
    public async Task A_duplicate_inside_one_batch_is_caught()
    {
        var admin = await AdminClientAsync();
        var marker = Unique();

        var resp = await UploadAsync(admin, Form(
            ($"a-{marker}.mp3", $"audio-{marker}"),
            ($"b-{marker}.mp3", $"audio-{marker}")));

        var results = await ResultsOf(resp);

        Assert.Equal(2, results.Count);
        Assert.Equal(UploadService.Accepted, results[0].Status);
        Assert.Equal(UploadService.Rejected, results[1].Status);
        Assert.Equal(UploadService.Duplicate, results[1].Reason);
    }

    [Fact]
    public async Task An_unsupported_extension_is_rejected()
    {
        var admin = await AdminClientAsync();

        var resp = await UploadAsync(admin, Form(($"{Unique()}.txt", "not audio")));
        var result = Assert.Single(await ResultsOf(resp));

        Assert.Equal(UploadService.Rejected, result.Status);
        Assert.Equal(UploadService.UnsupportedFormat, result.Reason);
    }

    [Fact]
    public async Task A_rejected_file_does_not_stop_the_rest_of_the_batch()
    {
        var admin = await AdminClientAsync();
        var marker = Unique();

        var resp = await UploadAsync(admin, Form(
            ($"bad-{marker}.txt", "not audio"),
            ($"good-{marker}.mp3", $"audio-{marker}")));

        var results = await ResultsOf(resp);

        Assert.Equal(2, results.Count);
        Assert.Equal(UploadService.UnsupportedFormat, results[0].Reason);
        Assert.Equal(UploadService.Accepted, results[1].Status);
    }

    [Fact]
    public async Task Missing_tags_fall_back_to_unknown_artist_and_album()
    {
        var admin = await AdminClientAsync();
        var marker = Unique();
        _factory.Tags.StageForContent(marker, new TrackTags(null, null, null, null, null, 0, null));

        var resp = await UploadAsync(admin, Form(($"{marker}.mp3", $"audio-{marker}")));
        var result = Assert.Single(await ResultsOf(resp));
        Assert.Equal(UploadService.Accepted, result.Status);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
        var track = await db.Tracks
            .Include(t => t.Album)
            .Include(t => t.Artist)
            .SingleAsync(t => t.Id == result.TrackId);

        Assert.Equal("Unknown Artist", track.Artist!.Name);
        Assert.Equal("Unknown Album", track.Album!.Title);
        // An untitled file falls back to its own name rather than to "Unknown".
        Assert.Equal(marker, track.Title);
    }

    [Fact]
    public async Task Two_files_on_one_album_reuse_the_same_artist_and_album_rows()
    {
        var admin = await AdminClientAsync();
        var marker = Unique();
        var artist = $"Artist {marker}";
        var album = $"Album {marker}";

        _factory.Tags.StageForContent($"one-{marker}",
            new TrackTags("One", artist, album, 1, 2001, 100, null));
        _factory.Tags.StageForContent($"two-{marker}",
            new TrackTags("Two", artist, album, 2, 2001, 110, null));

        var resp = await UploadAsync(admin, Form(
            ($"one-{marker}.mp3", $"one-{marker}"),
            ($"two-{marker}.mp3", $"two-{marker}")));

        var results = await ResultsOf(resp);
        Assert.All(results, r => Assert.Equal(UploadService.Accepted, r.Status));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();

        Assert.Equal(1, await db.Artists.CountAsync(a => a.Name == artist));
        Assert.Equal(1, await db.Albums.CountAsync(a => a.Title == album));
    }

    [Fact]
    public async Task A_rejected_file_leaves_no_temp_file_behind()
    {
        var admin = await AdminClientAsync();

        var resp = await UploadAsync(admin, Form(($"{Unique()}.txt", "not audio")));
        Assert.Equal(UploadService.Rejected, Assert.Single(await ResultsOf(resp)).Status);

        var leftovers = Directory.GetFiles(_factory.DataRoot, "upload-*.tmp");

        Assert.Empty(leftovers);
    }

    [Fact]
    public async Task Embedded_cover_art_is_written_once_per_album()
    {
        var admin = await AdminClientAsync();
        var marker = Unique();
        var artist = $"Cover Artist {marker}";
        var album = $"Cover Album {marker}";
        var cover = Encoding.UTF8.GetBytes("first-cover");

        _factory.Tags.StageForContent($"one-{marker}",
            new TrackTags("One", artist, album, 1, 2002, 100, cover));
        _factory.Tags.StageForContent($"two-{marker}",
            new TrackTags("Two", artist, album, 2, 2002, 110,
                Encoding.UTF8.GetBytes("second-cover")));

        var resp = await UploadAsync(admin, Form(
            ($"one-{marker}.mp3", $"one-{marker}"),
            ($"two-{marker}.mp3", $"two-{marker}")));
        Assert.All(await ResultsOf(resp), r => Assert.Equal(UploadService.Accepted, r.Status));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
        var stored = await db.Albums.SingleAsync(a => a.Title == album);

        Assert.NotNull(stored.CoverPath);
        var absolute = Path.Combine(_factory.DataRoot, stored.CoverPath!);
        Assert.True(File.Exists(absolute));
        // The first file to carry art wins; a later track must not overwrite it.
        Assert.Equal("first-cover", await File.ReadAllTextAsync(absolute));
    }

    /// <summary>
    /// ATL reports an untitled file's own name as its title, and the file it
    /// reads is the upload's temp copy, so without a guard the track would be
    /// titled "upload-{guid}". Found by hand-uploading an untitled file through
    /// the running app; the fake reader could not have shown it.
    /// </summary>
    [Fact]
    public async Task An_untitled_file_is_titled_from_its_own_name_not_the_temp_file()
    {
        var admin = await AdminClientAsync();
        var marker = Unique();

        _factory.Tags.EchoFileNameAsTitle = true;
        try
        {
            var resp = await UploadAsync(admin, Form(($"{marker}.mp3", $"audio-{marker}")));
            var result = Assert.Single(await ResultsOf(resp));
            Assert.Equal(UploadService.Accepted, result.Status);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
            var track = await db.Tracks.SingleAsync(t => t.Id == result.TrackId);

            Assert.Equal(marker, track.Title);
            Assert.DoesNotContain("upload-", track.Title);
        }
        finally
        {
            _factory.Tags.EchoFileNameAsTitle = false;
        }
    }

    [Fact]
    public async Task Override_metadata_wins_over_embedded_tags()
    {
        var marker = Unique();
        _factory.Tags.StageForContent(
            marker,
            new TrackTags("Embedded Title", "Embedded Artist", "Embedded Album", 9, 1990, 100, null));

        using var scope = _factory.Services.CreateScope();
        var uploads = scope.ServiceProvider.GetRequiredService<UploadService>();
        await using var content = new MemoryStream(Encoding.UTF8.GetBytes($"audio-{marker}"));

        var metadata = new UploadMetadata(
            Tags: new TrackTags(
                $"Real Title {marker}", $"Real Artist {marker}", $"Real Album {marker}",
                3, 2011, 240, null),
            License: new LicenseInfo(
                "CC BY-NC 4.0",
                "https://creativecommons.org/licenses/by-nc/4.0/",
                $"Real Artist {marker}",
                $"https://archive.org/details/{marker}"));

        var result = await uploads.UploadAsync(content, $"{marker}.mp3", default, metadata);

        Assert.Equal(UploadService.Accepted, result.Status);

        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
        var track = await db.Tracks
            .Include(t => t.Album)
            .Include(t => t.Artist)
            .SingleAsync(t => t.Id == result.TrackId);

        Assert.Equal($"Real Title {marker}", track.Title);
        Assert.Equal($"Real Artist {marker}", track.Artist!.Name);
        Assert.Equal($"Real Album {marker}", track.Album!.Title);
        Assert.Equal(3, track.TrackNumber);
        Assert.Equal(240, track.DurationSeconds);
        Assert.Equal("CC BY-NC 4.0", track.License);
        Assert.Equal($"https://archive.org/details/{marker}", track.Album!.SourceUrl);
        Assert.Equal("CC BY-NC 4.0", track.Album.License);
    }

    [Fact]
    public async Task Null_override_fields_fall_back_to_embedded_tags()
    {
        var marker = Unique();
        _factory.Tags.StageForContent(
            marker,
            new TrackTags(
                $"Embedded Title {marker}", $"Embedded Artist {marker}",
                $"Embedded Album {marker}", 7, 1988, 321, null));

        using var scope = _factory.Services.CreateScope();
        var uploads = scope.ServiceProvider.GetRequiredService<UploadService>();
        await using var content = new MemoryStream(Encoding.UTF8.GetBytes($"audio-{marker}"));

        // Only the album is overridden; everything else must come from the tag.
        var metadata = new UploadMetadata(
            Tags: new TrackTags(null, null, $"Overridden Album {marker}", null, null, 0, null));

        var result = await uploads.UploadAsync(content, $"{marker}.mp3", default, metadata);
        Assert.Equal(UploadService.Accepted, result.Status);

        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
        var track = await db.Tracks
            .Include(t => t.Album)
            .Include(t => t.Artist)
            .SingleAsync(t => t.Id == result.TrackId);

        Assert.Equal($"Embedded Title {marker}", track.Title);
        Assert.Equal($"Embedded Artist {marker}", track.Artist!.Name);
        Assert.Equal($"Overridden Album {marker}", track.Album!.Title);
        Assert.Equal(7, track.TrackNumber);
        Assert.Equal(321, track.DurationSeconds);
        // No LicenseInfo supplied, so the columns stay as the admin path leaves them.
        Assert.Null(track.License);
        Assert.Null(track.Album!.License);
    }
}
