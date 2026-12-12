using System.Security.Cryptography;
using Dotify.Server.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dotify.Server.Features.Admin;

public record UploadResultDto(string FileName, string Status, string? Reason, Guid? TrackId);

/// <summary>
/// Provenance for imported material. CC-BY and its variants oblige credit, so
/// these travel with the bytes rather than being inferred per source: netlabel
/// releases are individually licensed.
/// </summary>
public sealed record LicenseInfo(
    string? License, string? LicenseUrl, string? Attribution, string? SourceUrl);

/// <summary>
/// What a caller knows that the file itself does not. The importer reads the
/// archive.org item before it reads the audio, and that metadata beats the
/// embedded ID3 on much of this material.
///
/// <paramref name="AlbumArtist"/> exists because an album is keyed on
/// (artist, title): without it a compilation whose tracks name different
/// performers produces one single-track album per performer instead of one
/// release. When supplied, the album is filed under that artist while each
/// track keeps its own.
/// </summary>
public sealed record UploadMetadata(
    TrackTags? Tags = null, LicenseInfo? License = null, string? AlbumArtist = null);

/// <summary>
/// One file in, one result out. A batch is just the endpoint looping, so a bad
/// file never costs its neighbours their upload — which is why this returns a
/// per-file result rather than a <c>Result</c> that would fail the whole call.
/// </summary>
public sealed class UploadService(
    DotifyDbContext db,
    ITagReader tagReader,
    IOptions<DotifyOptions> options,
    IHostEnvironment env,
    ILogger<UploadService> logger)
{
    public const string Accepted = "accepted";
    public const string Rejected = "rejected";

    public const string UnsupportedFormat = "unsupported format";
    public const string Duplicate = "duplicate";
    public const string TooLarge = "file too large";
    public const string ServerError = "server error";

    private const string UnknownArtist = "Unknown Artist";
    private const string UnknownAlbum = "Unknown Album";

    private static readonly Dictionary<string, string> ContentTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".mp3"] = "audio/mpeg",
            [".m4a"] = "audio/mp4",
            [".aac"] = "audio/aac",
        };

    public async Task<UploadResultDto> UploadAsync(
        Stream content, string fileName, CancellationToken ct, UploadMetadata? metadata = null)
    {
        var extension = Path.GetExtension(fileName);
        if (!ContentTypes.TryGetValue(extension, out var contentType))
        {
            return Reject(fileName, UnsupportedFormat);
        }

        var dataRoot = options.Value.ResolveDataRoot(env);
        var maxBytes = (long)options.Value.MaxUploadSizeMb * 1024 * 1024;
        var tempPath = Path.Combine(dataRoot, $"upload-{Guid.NewGuid():N}.tmp");

        try
        {
            long size;
            string hash;

            await using (var temp = File.Create(tempPath))
            {
                var copied = await CopyWithLimitAsync(content, temp, maxBytes, ct);
                if (copied is null)
                {
                    return Reject(fileName, TooLarge);
                }

                size = copied.Value;
                temp.Position = 0;
                hash = Convert.ToHexString(await SHA256.HashDataAsync(temp, ct));
            }

            // Content-addressed, so the same bytes under a different name are still
            // caught. The unique index on AudioHash is the real guarantee; this
            // check is what turns a violation into a per-file reason.
            if (await db.Tracks.AnyAsync(t => t.AudioHash == hash, ct))
            {
                return Reject(fileName, Duplicate);
            }

            var embedded = WithoutTempNameTitle(tagReader.Read(tempPath), tempPath);
            var tags = Merge(embedded, metadata?.Tags);
            var trackArtist = await GetOrCreateArtistAsync(tags.Artist ?? UnknownArtist, ct);
            var albumArtist = metadata?.AlbumArtist is { Length: > 0 } albumArtistName
                ? await GetOrCreateArtistAsync(albumArtistName, ct)
                : trackArtist;

            var album = await GetOrCreateAlbumAsync(
                albumArtist, tags.Album ?? UnknownAlbum, tags.Year, metadata?.License, ct);

            await SaveCoverArtAsync(album, tags, dataRoot, ct);

            var track = NewTrack(
                tags, fileName, extension, contentType, album, trackArtist, size, hash,
                metadata?.License);
            var finalPath = Path.Combine(dataRoot, track.FilePath);

            File.Move(tempPath, finalPath);
            try
            {
                db.Tracks.Add(track);
                await db.SaveChangesAsync(ct);
            }
            catch
            {
                // The row is what makes the file reachable. Without this the audio
                // would sit on disk forever with nothing pointing at it.
                File.Delete(finalPath);
                throw;
            }

            return new UploadResultDto(fileName, Accepted, null, track.Id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Upload failed for {FileName}.", fileName);
            return Reject(fileName, ServerError);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static UploadResultDto Reject(string fileName, string reason) =>
        new(fileName, Rejected, reason, null);

    /// <summary>
    /// A tag reader that falls back to the file's own name for an untitled file
    /// reads our temp copy, so an untitled upload arrives titled
    /// "upload-{guid}". Treating that as absent is what lets the real fallback
    /// to the uploaded file's name run. ATL does exactly this, and archive.org
    /// leaves the per-file title empty on much of the netlabels collection, so
    /// without this a whole imported release is titled by GUID.
    /// </summary>
    private static TrackTags WithoutTempNameTitle(TrackTags tags, string tempPath) =>
        tags.Title == Path.GetFileNameWithoutExtension(tempPath)
            ? tags with { Title = null }
            : tags;

    /// <summary>
    /// A supplied value wins; a null one falls through to the embedded tag.
    /// DurationSeconds is the exception: it is non-nullable, so there is no
    /// "unset" to test and a zero means the caller did not know.
    /// </summary>
    private static TrackTags Merge(TrackTags embedded, TrackTags? overrides) =>
        overrides is null
            ? embedded
            : new TrackTags(
                overrides.Title ?? embedded.Title,
                overrides.Artist ?? embedded.Artist,
                overrides.Album ?? embedded.Album,
                overrides.TrackNumber ?? embedded.TrackNumber,
                overrides.Year ?? embedded.Year,
                overrides.DurationSeconds > 0 ? overrides.DurationSeconds : embedded.DurationSeconds,
                overrides.CoverArt ?? embedded.CoverArt);

    /// <summary>
    /// Stops at the first byte past the limit instead of writing the whole stream
    /// and measuring afterwards, so an oversized upload cannot fill the disk on
    /// its way to being rejected. Returns null when the limit is exceeded.
    /// </summary>
    private static async Task<long?> CopyWithLimitAsync(
        Stream source, Stream destination, long maxBytes, CancellationToken ct)
    {
        var buffer = new byte[81920];
        long total = 0;
        int read;

        while ((read = await source.ReadAsync(buffer, ct)) > 0)
        {
            total += read;
            if (total > maxBytes)
            {
                return null;
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), ct);
        }

        return total;
    }

    private Track NewTrack(
        TrackTags tags,
        string fileName,
        string extension,
        string contentType,
        Album album,
        Artist artist,
        long size,
        string hash,
        LicenseInfo? license)
    {
        var id = Guid.NewGuid();

        return new Track
        {
            Id = id,
            Title = tags.Title ?? Path.GetFileNameWithoutExtension(fileName),
            AlbumId = album.Id,
            ArtistId = artist.Id,
            TrackNumber = tags.TrackNumber,
            DurationSeconds = tags.DurationSeconds,
            FilePath = Path.Combine("audio", $"{id}{extension.ToLowerInvariant()}"),
            ContentType = contentType,
            FileSizeBytes = size,
            AudioHash = hash,
            UploadedAt = DateTimeOffset.UtcNow,
            License = license?.License,
            LicenseUrl = license?.LicenseUrl,
            Attribution = license?.Attribution,
            SourceUrl = license?.SourceUrl,
        };
    }

    private static async Task SaveCoverArtAsync(
        Album album, TrackTags tags, string dataRoot, CancellationToken ct)
    {
        // First track to carry art wins. Later tracks on the same album do not
        // overwrite it, so one oddly-tagged file cannot replace the album cover.
        if (tags.CoverArt is not { Length: > 0 } || album.CoverPath is not null)
        {
            return;
        }

        var relative = Path.Combine("covers", $"{album.Id}.jpg");
        await File.WriteAllBytesAsync(Path.Combine(dataRoot, relative), tags.CoverArt, ct);
        album.CoverPath = relative;
    }

    private async Task<Artist> GetOrCreateArtistAsync(string name, CancellationToken ct)
    {
        var artist = await db.Artists.FirstOrDefaultAsync(a => a.Name == name, ct);
        if (artist is not null)
        {
            return artist;
        }

        artist = new Artist { Id = Guid.NewGuid(), Name = name };
        db.Artists.Add(artist);
        await db.SaveChangesAsync(ct);

        return artist;
    }

    private async Task<Album> GetOrCreateAlbumAsync(
        Artist artist, string title, int? year, LicenseInfo? license, CancellationToken ct)
    {
        var album = await db.Albums.FirstOrDefaultAsync(
            a => a.ArtistId == artist.Id && a.Title == title, ct);

        if (album is not null)
        {
            return album;
        }

        // The first file to claim an album sets its credit, as with CoverPath, so
        // one oddly-tagged file cannot rewrite a release's attribution.
        album = new Album
        {
            Id = Guid.NewGuid(),
            Title = title,
            ArtistId = artist.Id,
            Year = year,
            License = license?.License,
            LicenseUrl = license?.LicenseUrl,
            Attribution = license?.Attribution,
            SourceUrl = license?.SourceUrl,
        };

        db.Albums.Add(album);
        await db.SaveChangesAsync(ct);

        return album;
    }
}
