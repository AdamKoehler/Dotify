using Microsoft.AspNetCore.Identity;

namespace Dotify.Server.Data;

public class AppUser : IdentityUser { }

public class Artist
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public List<Album> Albums { get; set; } = [];
}

public class Album
{
    public Guid Id { get; set; }
    public required string Title { get; set; }
    public Guid ArtistId { get; set; }
    public Artist? Artist { get; set; }
    public int? Year { get; set; }
    public string? CoverPath { get; set; }
    public string? License { get; set; }          // display identifier, e.g. "CC BY-NC-SA 4.0"
    public string? LicenseUrl { get; set; }       // the deed link CC-BY obliges us to carry
    public string? Attribution { get; set; }
    public string? SourceUrl { get; set; }
    public List<Track> Tracks { get; set; } = [];
}

public class Track
{
    public Guid Id { get; set; }
    public required string Title { get; set; }
    public Guid AlbumId { get; set; }
    public Album? Album { get; set; }
    public Guid ArtistId { get; set; }
    public Artist? Artist { get; set; }
    public int? TrackNumber { get; set; }
    public int DurationSeconds { get; set; }
    public required string FilePath { get; set; }        // relative to data root, e.g. "audio/{Id}.mp3"
    public required string ContentType { get; set; }     // "audio/mpeg" | "audio/mp4" | "audio/aac"
    public long FileSizeBytes { get; set; }
    public required string AudioHash { get; set; }       // SHA-256 hex of file bytes, dedupe key
    public DateTimeOffset UploadedAt { get; set; }

    // Null means "inherit from the album". Netlabel compilations carry a per-track
    // creator that differs from the album artist; single-artist releases do not.
    public string? License { get; set; }
    public string? LicenseUrl { get; set; }
    public string? Attribution { get; set; }
    public string? SourceUrl { get; set; }
}

public class Playlist
{
    public Guid Id { get; set; }
    public required string OwnerUserId { get; set; }
    public required string Name { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<PlaylistTrack> Tracks { get; set; } = [];
}

public class PlaylistTrack
{
    public Guid PlaylistId { get; set; }
    public Guid TrackId { get; set; }
    public Track? Track { get; set; }
    public int Position { get; set; }
}

public enum ImportJobStatus { Queued = 0, Running = 1, Completed = 2, Failed = 3 }

/// <summary>
/// Durable rather than an in-memory queue, for two reasons: the queue survives
/// the restarts a self-hosted box will have, and the rows are what give the
/// admin UI its progress state without a second mechanism.
/// </summary>
public class ImportJob
{
    public Guid Id { get; set; }
    public required string SourceName { get; set; }
    public required string ItemIdentifier { get; set; }
    public required string ItemTitle { get; set; }
    public ImportJobStatus Status { get; set; }
    public int TotalFiles { get; set; }
    public int CompletedFiles { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset QueuedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public List<ImportJobFile> Files { get; set; } = [];
}

public class ImportJobFile
{
    public Guid Id { get; set; }
    public Guid ImportJobId { get; set; }
    public required string FileName { get; set; }
    public required string Status { get; set; }    // UploadService.Accepted | .Rejected
    public string? Reason { get; set; }
    public Guid? TrackId { get; set; }
}

public class Favorite
{
    public required string UserId { get; set; }
    public Guid TrackId { get; set; }
    public Track? Track { get; set; }
    public DateTimeOffset AddedAt { get; set; }
}
