using Dotify.Server.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dotify.Server.Tests;

public class LicenseFieldTests(DotifyApiFactory factory) : IClassFixture<DotifyApiFactory>
{
    private async Task<(Guid AlbumId, Guid TrackId)> SeedAsync(
        string? trackLicense, string? trackAttribution)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();

        var artist = new Artist { Id = Guid.NewGuid(), Name = $"Netlabel {Guid.NewGuid():N}" };
        var album = new Album
        {
            Id = Guid.NewGuid(),
            Title = $"Release {Guid.NewGuid():N}",
            ArtistId = artist.Id,
            License = "CC BY-NC-SA 4.0",
            LicenseUrl = "https://creativecommons.org/licenses/by-nc-sa/4.0/",
            Attribution = "Various Artists",
            SourceUrl = "https://archive.org/details/some-release",
        };
        var track = new Track
        {
            Id = Guid.NewGuid(),
            Title = "Opener",
            AlbumId = album.Id,
            ArtistId = artist.Id,
            DurationSeconds = 180,
            FilePath = $"audio/{Guid.NewGuid():N}.mp3",
            ContentType = "audio/mpeg",
            AudioHash = Guid.NewGuid().ToString("N"),
            UploadedAt = DateTimeOffset.UtcNow,
            License = trackLicense,
            Attribution = trackAttribution,
        };

        db.Artists.Add(artist);
        db.Albums.Add(album);
        db.Tracks.Add(track);
        await db.SaveChangesAsync();

        return (album.Id, track.Id);
    }

    [Fact]
    public async Task Album_license_and_attribution_round_trip()
    {
        var (albumId, _) = await SeedAsync(null, null);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
        var album = await db.Albums.AsNoTracking().SingleAsync(a => a.Id == albumId);

        Assert.Equal("CC BY-NC-SA 4.0", album.License);
        Assert.Equal("https://creativecommons.org/licenses/by-nc-sa/4.0/", album.LicenseUrl);
        Assert.Equal("Various Artists", album.Attribution);
        Assert.Equal("https://archive.org/details/some-release", album.SourceUrl);
    }

    [Fact]
    public async Task Track_license_fields_are_optional_and_default_to_null()
    {
        var (_, trackId) = await SeedAsync(null, null);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
        var track = await db.Tracks.AsNoTracking().SingleAsync(t => t.Id == trackId);

        Assert.Null(track.License);
        Assert.Null(track.LicenseUrl);
        Assert.Null(track.Attribution);
        Assert.Null(track.SourceUrl);
    }

    [Fact]
    public async Task Track_may_carry_its_own_credit_for_a_compilation()
    {
        var (_, trackId) = await SeedAsync("CC BY 4.0", "Specific Contributor");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();
        var track = await db.Tracks.AsNoTracking().SingleAsync(t => t.Id == trackId);

        Assert.Equal("CC BY 4.0", track.License);
        Assert.Equal("Specific Contributor", track.Attribution);
    }
}
