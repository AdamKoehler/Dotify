namespace Dotify.Server.Features.Library;

/// <summary>
/// Names are denormalized onto every DTO so the SPA can render a track row or an
/// album card without a second request to resolve its artist.
/// </summary>
public record TrackDto(
    Guid Id,
    string Title,
    Guid AlbumId,
    string AlbumTitle,
    Guid ArtistId,
    string ArtistName,
    int? TrackNumber,
    int DurationSeconds);

public record AlbumSummaryDto(
    Guid Id,
    string Title,
    Guid ArtistId,
    string ArtistName,
    int? Year,
    string? CoverUrl,
    string? License,
    string? LicenseUrl,
    string? Attribution,
    string? SourceUrl);

public record AlbumDetailDto(
    Guid Id,
    string Title,
    Guid ArtistId,
    string ArtistName,
    int? Year,
    string? CoverUrl,
    string? License,
    string? LicenseUrl,
    string? Attribution,
    string? SourceUrl,
    List<TrackDto> Tracks);

public record ArtistSummaryDto(Guid Id, string Name, int AlbumCount);

public record ArtistDetailDto(Guid Id, string Name, List<AlbumSummaryDto> Albums);
