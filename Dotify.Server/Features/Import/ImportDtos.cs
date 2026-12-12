namespace Dotify.Server.Features.Import;

public record ImportJobFileDto(string FileName, string Status, string? Reason, Guid? TrackId);

public record ImportJobDto(
    Guid Id,
    string SourceName,
    string ItemIdentifier,
    string ItemTitle,
    string Status,
    int TotalFiles,
    int CompletedFiles,
    string? Error,
    DateTimeOffset QueuedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    List<ImportJobFileDto> Files);

/// <summary>
/// AlreadyImported is what stops an admin queueing a release twice and finding
/// out from a 409. The license identifier is derived here rather than in the SPA
/// so a non-CC URL renders as a raw terms link instead of a wrong claim.
/// </summary>
public record ImportSearchResultDto(
    string Identifier,
    string Title,
    string? Creator,
    int? Year,
    string? License,
    string? LicenseUrl,
    string DetailsUrl,
    bool AlreadyImported);

public record ImportSearchResponseDto(List<ImportSearchResultDto> Items, int TotalFound);

public record QueueImportRequest(string? Identifier);
