using Dotify.Server.Common;
using Dotify.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace Dotify.Server.Features.Library;

/// <summary>
/// Read-only slices. Per the layering contract these project straight from the
/// DbContext to a response DTO with no service in between, because there is no
/// rule here to own, only a shape.
/// </summary>
public static class LibraryEndpoints
{
    /// <summary>
    /// Built in C# rather than concatenated in the query on purpose. SQL Server
    /// renders a uniqueidentifier in uppercase, so composing the URL in the
    /// projection produced "/api/covers/04F279FD-..." next to a lowercase "id"
    /// in the same payload. One formatting rule, applied here.
    ///
    /// The route itself belongs to #15. Until then a non-null value means "art
    /// exists" and the SPA falls back to its own placeholder on a failed load,
    /// which it must do for a broken file afterwards anyway.
    /// </summary>
    private static string? CoverUrl(Guid albumId, bool hasCover) =>
        hasCover ? $"/api/covers/{albumId}" : null;

    private static IResult NotFound(string what) =>
        new Error(ErrorKind.NotFound, "not_found", $"No such {what}.").ToHttpResult();

    private sealed record AlbumRow(
        Guid Id, string Title, Guid ArtistId, string ArtistName, int? Year, bool HasCover,
        string? License, string? LicenseUrl, string? Attribution, string? SourceUrl);

    private static AlbumSummaryDto ToSummary(AlbumRow a) =>
        new(a.Id, a.Title, a.ArtistId, a.ArtistName, a.Year, CoverUrl(a.Id, a.HasCover),
            a.License, a.LicenseUrl, a.Attribution, a.SourceUrl);

    // A guest credit needs no field of its own: the importer files a compilation
    // under its netlabel while each track keeps its own performer, so a row earns
    // a credit line exactly when its ArtistName differs from the album's. Both
    // are already denormalized onto the DTOs, and the SPA compares them.

    public static IEndpointRouteBuilder MapLibraryEndpoints(this IEndpointRouteBuilder api)
    {
        var library = api.MapGroup("").WithTags("Library");

        library.MapGet("/albums", async (DotifyDbContext db, CancellationToken ct) =>
        {
            var albums = await db.Albums
                .OrderBy(a => a.Title)
                .Select(a => new AlbumRow(
                    a.Id, a.Title, a.ArtistId, a.Artist!.Name, a.Year, a.CoverPath != null,
                    a.License, a.LicenseUrl, a.Attribution, a.SourceUrl))
                .ToListAsync(ct);

            return albums.Select(ToSummary).ToList();
        }).WithName("Albums");

        library.MapGet("/albums/{id:guid}", async (
            Guid id, DotifyDbContext db, CancellationToken ct) =>
        {
            var album = await db.Albums
                .Where(a => a.Id == id)
                .Select(a => new
                {
                    Row = new AlbumRow(
                        a.Id, a.Title, a.ArtistId, a.Artist!.Name, a.Year, a.CoverPath != null,
                        a.License, a.LicenseUrl, a.Attribution, a.SourceUrl),
                    // Untracked files sort last rather than first, which is what
                    // ?? int.MaxValue buys over a plain ascending sort on null.
                    Tracks = a.Tracks
                        .OrderBy(t => t.TrackNumber ?? int.MaxValue)
                        .ThenBy(t => t.Title)
                        .Select(t => new TrackDto(
                            t.Id,
                            t.Title,
                            a.Id,
                            a.Title,
                            t.ArtistId,
                            t.Artist!.Name,
                            t.TrackNumber,
                            t.DurationSeconds))
                        .ToList(),
                })
                .FirstOrDefaultAsync(ct);

            if (album is null)
            {
                return NotFound("album");
            }

            var summary = ToSummary(album.Row);

            return Results.Ok(new AlbumDetailDto(
                summary.Id,
                summary.Title,
                summary.ArtistId,
                summary.ArtistName,
                summary.Year,
                summary.CoverUrl,
                summary.License,
                summary.LicenseUrl,
                summary.Attribution,
                summary.SourceUrl,
                album.Tracks));
        }).WithName("Album");

        library.MapGet("/artists", async (DotifyDbContext db, CancellationToken ct) =>
            await db.Artists
                .OrderBy(a => a.Name)
                .Select(a => new ArtistSummaryDto(a.Id, a.Name, a.Albums.Count))
                .ToListAsync(ct))
            .WithName("Artists");

        library.MapGet("/artists/{id:guid}", async (
            Guid id, DotifyDbContext db, CancellationToken ct) =>
        {
            var artist = await db.Artists
                .Where(a => a.Id == id)
                .Select(a => new
                {
                    a.Id,
                    a.Name,
                    Albums = a.Albums
                        .OrderBy(album => album.Year)
                        .ThenBy(album => album.Title)
                        .Select(album => new AlbumRow(
                            album.Id, album.Title, a.Id, a.Name, album.Year,
                            album.CoverPath != null,
                            album.License, album.LicenseUrl, album.Attribution, album.SourceUrl))
                        .ToList(),
                })
                .FirstOrDefaultAsync(ct);

            return artist is null
                ? NotFound("artist")
                : Results.Ok(new ArtistDetailDto(
                    artist.Id, artist.Name, artist.Albums.Select(ToSummary).ToList()));
        }).WithName("Artist");

        library.MapGet("/tracks/{id:guid}", async (
            Guid id, DotifyDbContext db, CancellationToken ct) =>
        {
            var track = await db.Tracks
                .Where(t => t.Id == id)
                .Select(t => new TrackDto(
                    t.Id,
                    t.Title,
                    t.AlbumId,
                    t.Album!.Title,
                    t.ArtistId,
                    t.Artist!.Name,
                    t.TrackNumber,
                    t.DurationSeconds))
                .FirstOrDefaultAsync(ct);

            return track is null ? NotFound("track") : Results.Ok(track);
        }).WithName("Track");

        return api;
    }
}
