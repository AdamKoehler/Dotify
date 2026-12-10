using System.Net;
using System.Net.Http.Json;
using Dotify.Server.Features.Admin;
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
}
