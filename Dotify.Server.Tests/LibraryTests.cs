using System.Net;
using System.Net.Http.Json;
using Dotify.Server.Data;
using Dotify.Server.Features.Admin;
using Dotify.Server.Features.Import;
using Dotify.Server.Features.Library;

namespace Dotify.Server.Tests;

public class LibraryTests : IClassFixture<DotifyApiFactory>
{
    private readonly DotifyApiFactory _factory;
    public LibraryTests(DotifyApiFactory factory) => _factory = factory;

    private static string Unique() => Guid.NewGuid().ToString("N")[..10];

    /// <summary>
    /// Uploads one track with the given tags and returns its id. Tags are staged
    /// against the file's own content so parallel fixtures inside a class cannot
    /// read each other's.
    /// </summary>
    private async Task<Guid> SeedTrackAsync(
        HttpClient admin,
        string marker,
        string title,
        string artist,
        string album,
        int? trackNumber,
        int? year = 1970,
        byte[]? cover = null)
    {
        _factory.Tags.StageForContent(
            marker, new TrackTags(title, artist, album, trackNumber, year, 200, cover));

        return await TestData.UploadTrackAsync(admin, $"{marker}.mp3", marker);
    }

    [Fact]
    public async Task Browsing_requires_authentication()
    {
        var anonymous = _factory.CreateClient();

        foreach (var path in new[]
                 {
                     "/api/albums",
                     "/api/artists",
                     $"/api/albums/{Guid.NewGuid()}",
                     $"/api/artists/{Guid.NewGuid()}",
                     $"/api/tracks/{Guid.NewGuid()}",
                 })
        {
            var resp = await anonymous.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }
    }

    [Fact]
    public async Task A_listener_can_browse_without_being_an_admin()
    {
        var listener = await TestData.ListenerClientAsync(_factory, "lib");

        var resp = await listener.GetAsync("/api/albums");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task An_uploaded_track_appears_in_the_album_listing_with_denormalized_names()
    {
        var admin = await TestData.AdminClientAsync(_factory);
        var marker = Unique();
        await SeedTrackAsync(admin, marker, "So What", $"Miles {marker}", $"Blue {marker}", 1, 1959);

        var albums = await admin.GetFromJsonAsync<List<AlbumSummaryDto>>("/api/albums");

        var album = Assert.Single(albums!, a => a.Title == $"Blue {marker}");
        Assert.Equal($"Miles {marker}", album.ArtistName);
        Assert.Equal(1959, album.Year);
        Assert.Null(album.CoverUrl);
    }

    [Fact]
    public async Task Album_detail_returns_tracks_ordered_by_track_number()
    {
        var admin = await TestData.AdminClientAsync(_factory);
        var marker = Unique();
        var album = $"Ordered {marker}";
        var artist = $"Artist {marker}";

        // Seeded out of order on purpose.
        await SeedTrackAsync(admin, $"c{marker}", "Third", artist, album, 3);
        await SeedTrackAsync(admin, $"a{marker}", "First", artist, album, 1);
        await SeedTrackAsync(admin, $"b{marker}", "Second", artist, album, 2);

        var albums = await admin.GetFromJsonAsync<List<AlbumSummaryDto>>("/api/albums");
        var albumId = Assert.Single(albums!, a => a.Title == album).Id;

        var detail = await admin.GetFromJsonAsync<AlbumDetailDto>($"/api/albums/{albumId}");

        Assert.Equal(["First", "Second", "Third"], detail!.Tracks.Select(t => t.Title));
        Assert.All(detail.Tracks, t => Assert.Equal(album, t.AlbumTitle));
        Assert.All(detail.Tracks, t => Assert.Equal(artist, t.ArtistName));
    }

    [Fact]
    public async Task Tracks_without_a_number_sort_after_numbered_ones()
    {
        var admin = await TestData.AdminClientAsync(_factory);
        var marker = Unique();
        var album = $"Partial {marker}";
        var artist = $"Artist {marker}";

        await SeedTrackAsync(admin, $"u{marker}", "Untracked", artist, album, null);
        await SeedTrackAsync(admin, $"n{marker}", "Numbered", artist, album, 1);

        var albums = await admin.GetFromJsonAsync<List<AlbumSummaryDto>>("/api/albums");
        var albumId = Assert.Single(albums!, a => a.Title == album).Id;

        var detail = await admin.GetFromJsonAsync<AlbumDetailDto>($"/api/albums/{albumId}");

        Assert.Equal(["Numbered", "Untracked"], detail!.Tracks.Select(t => t.Title));
    }

    [Fact]
    public async Task Artists_listing_counts_each_artists_albums()
    {
        var admin = await TestData.AdminClientAsync(_factory);
        var marker = Unique();
        var artist = $"Prolific {marker}";

        await SeedTrackAsync(admin, $"x{marker}", "One", artist, $"First {marker}", 1);
        await SeedTrackAsync(admin, $"y{marker}", "Two", artist, $"Second {marker}", 1);

        var artists = await admin.GetFromJsonAsync<List<ArtistSummaryDto>>("/api/artists");

        var found = Assert.Single(artists!, a => a.Name == artist);
        Assert.Equal(2, found.AlbumCount);
    }

    [Fact]
    public async Task Artist_detail_lists_their_albums_oldest_first()
    {
        var admin = await TestData.AdminClientAsync(_factory);
        var marker = Unique();
        var artist = $"Chrono {marker}";

        await SeedTrackAsync(admin, $"late{marker}", "Late", artist, $"Later {marker}", 1, 1990);
        await SeedTrackAsync(admin, $"early{marker}", "Early", artist, $"Earlier {marker}", 1, 1970);

        var artists = await admin.GetFromJsonAsync<List<ArtistSummaryDto>>("/api/artists");
        var artistId = Assert.Single(artists!, a => a.Name == artist).Id;

        var detail = await admin.GetFromJsonAsync<ArtistDetailDto>($"/api/artists/{artistId}");

        Assert.Equal([$"Earlier {marker}", $"Later {marker}"], detail!.Albums.Select(a => a.Title));
        Assert.All(detail.Albums, a => Assert.Equal(artist, a.ArtistName));
    }

    [Fact]
    public async Task Track_detail_carries_its_album_and_artist_names()
    {
        var admin = await TestData.AdminClientAsync(_factory);
        var marker = Unique();
        var trackId = await SeedTrackAsync(
            admin, marker, "Solo", $"Artist {marker}", $"Album {marker}", 7);

        var track = await admin.GetFromJsonAsync<TrackDto>($"/api/tracks/{trackId}");

        Assert.Equal("Solo", track!.Title);
        Assert.Equal($"Album {marker}", track.AlbumTitle);
        Assert.Equal($"Artist {marker}", track.ArtistName);
        Assert.Equal(7, track.TrackNumber);
        Assert.Equal(200, track.DurationSeconds);
    }

    [Fact]
    public async Task An_album_with_embedded_art_exposes_a_cover_url()
    {
        var admin = await TestData.AdminClientAsync(_factory);
        var marker = Unique();
        await SeedTrackAsync(
            admin, marker, "Art", $"Artist {marker}", $"Covered {marker}", 1, 1980,
            cover: [1, 2, 3]);

        var albums = await admin.GetFromJsonAsync<List<AlbumSummaryDto>>("/api/albums");

        var album = Assert.Single(albums!, a => a.Title == $"Covered {marker}");
        Assert.Equal($"/api/covers/{album.Id}", album.CoverUrl);
    }

    [Theory]
    [InlineData("albums")]
    [InlineData("artists")]
    [InlineData("tracks")]
    public async Task An_unknown_id_returns_404_problem_details(string resource)
    {
        var admin = await TestData.AdminClientAsync(_factory);

        var resp = await admin.GetAsync($"/api/{resource}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        Assert.Equal("application/problem+json", resp.Content.Headers.ContentType?.MediaType);

        var problem = await resp.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("not_found", problem!["code"].ToString());
    }

    /// <summary>
    /// Imports a release through the real queue and runner, so the license the
    /// library serves is the one the importer actually wrote.
    /// </summary>
    private async Task<string> ImportReleaseAsync(
        HttpClient admin,
        (string Name, string Title)[] files,
        string?[]? fileArtists = null)
    {
        var id = $"lib{Guid.NewGuid():N}"[..16];
        _factory.Imports.Stage(
            id, files, FakeImportSource.DefaultLicenseUrl, FakeImportSource.DefaultCreator,
            fileArtists);

        var queued = await admin.PostAsJsonWithCsrfAsync(
            "/api/admin/import/jobs", new { identifier = id });
        Assert.Equal(HttpStatusCode.Accepted, queued.StatusCode);

        var job = (await queued.Content.ReadFromJsonAsync<ImportJobDto>())!;
        var deadline = DateTime.UtcNow.AddSeconds(60);

        while (DateTime.UtcNow < deadline)
        {
            var jobs = await admin.GetFromJsonAsync<List<ImportJobDto>>("/api/admin/import/jobs");
            var current = jobs!.Single(j => j.Id == job.Id);

            if (current.Status == nameof(ImportJobStatus.Completed))
            {
                return id;
            }

            Assert.NotEqual(nameof(ImportJobStatus.Failed), current.Status);
            await Task.Delay(250);
        }

        throw new TimeoutException($"Import of {id} never completed.");
    }

    [Fact]
    public async Task Album_detail_carries_license_attribution_and_source()
    {
        var admin = await TestData.AdminClientAsync(_factory);
        var id = await ImportReleaseAsync(admin, [("01-a.mp3", "A"), ("02-b.mp3", "B")]);

        var albums = await admin.GetFromJsonAsync<List<AlbumSummaryDto>>("/api/albums");
        var summary = albums!.Single(a => a.SourceUrl == $"https://archive.org/details/{id}");

        Assert.Equal("CC BY-NC-SA 4.0", summary.License);
        Assert.Equal(FakeImportSource.DefaultLicenseUrl, summary.LicenseUrl);
        Assert.Equal(FakeImportSource.DefaultCreator, summary.Attribution);

        var detail = await admin.GetFromJsonAsync<AlbumDetailDto>($"/api/albums/{summary.Id}");

        Assert.Equal("CC BY-NC-SA 4.0", detail!.License);
        Assert.Equal(FakeImportSource.DefaultCreator, detail.Attribution);
        Assert.Equal(2, detail.Tracks.Count);

        // Every track is by the album's own artist here, so no row earns a credit.
        Assert.All(detail.Tracks, t => Assert.Equal(detail.ArtistName, t.ArtistName));
    }

    /// <summary>
    /// A compilation must stay one release. An album is keyed on (artist, title),
    /// so before the importer filed albums under the item's creator this produced
    /// one single-track album per guest performer.
    /// </summary>
    [Fact]
    public async Task A_compilation_with_guest_performers_stays_one_album()
    {
        var admin = await TestData.AdminClientAsync(_factory);
        var guest = $"Guest{Guid.NewGuid():N}"[..18];

        var id = await ImportReleaseAsync(
            admin,
            [("01-house.mp3", "House Cut"), ("02-guest.mp3", "Guest Cut")],
            fileArtists: [null, guest]);

        var albums = await admin.GetFromJsonAsync<List<AlbumSummaryDto>>("/api/albums");
        var matching = albums!.Where(a => a.SourceUrl == $"https://archive.org/details/{id}").ToList();

        var summary = Assert.Single(matching);
        Assert.Equal(FakeImportSource.DefaultCreator, summary.ArtistName);

        var detail = await admin.GetFromJsonAsync<AlbumDetailDto>($"/api/albums/{summary.Id}");
        Assert.Equal(2, detail!.Tracks.Count);

        var house = detail.Tracks.Single(t => t.Title == "House Cut");
        var guestTrack = detail.Tracks.Single(t => t.Title == "Guest Cut");

        // The guest earns a credit line because its artist differs from the
        // album's; the house track does not.
        Assert.Equal(FakeImportSource.DefaultCreator, house.ArtistName);
        Assert.Equal(guest, guestTrack.ArtistName);
    }

    [Fact]
    public async Task A_hand_uploaded_album_carries_no_license()
    {
        var admin = await TestData.AdminClientAsync(_factory);
        var marker = Unique();
        var albumTitle = $"Personal {marker}";

        await SeedTrackAsync(admin, marker, "Mine", $"Me {marker}", albumTitle, 1);

        var albums = await admin.GetFromJsonAsync<List<AlbumSummaryDto>>("/api/albums");
        var summary = albums!.Single(a => a.Title == albumTitle);

        Assert.Null(summary.License);
        Assert.Null(summary.LicenseUrl);
        Assert.Null(summary.Attribution);
        Assert.Null(summary.SourceUrl);
    }
}
