using System.Security.Cryptography;
using Dotify.Server.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dotify.Server.Features.Admin;

public record UploadResultDto(string FileName, string Status, string? Reason, Guid? TrackId);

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
        Stream content, string fileName, CancellationToken ct)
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

            var tags = tagReader.Read(tempPath);
            var artist = await GetOrCreateArtistAsync(tags.Artist ?? UnknownArtist, ct);
            var album = await GetOrCreateAlbumAsync(artist, tags.Album ?? UnknownAlbum, tags.Year, ct);

            await SaveCoverArtAsync(album, tags, dataRoot, ct);

            var track = NewTrack(tags, fileName, extension, contentType, album, artist, size, hash);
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
        string hash)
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
        Artist artist, string title, int? year, CancellationToken ct)
    {
        var album = await db.Albums.FirstOrDefaultAsync(
            a => a.ArtistId == artist.Id && a.Title == title, ct);

        if (album is not null)
        {
            return album;
        }

        album = new Album { Id = Guid.NewGuid(), Title = title, ArtistId = artist.Id, Year = year };
        db.Albums.Add(album);
        await db.SaveChangesAsync(ct);

        return album;
    }
}
