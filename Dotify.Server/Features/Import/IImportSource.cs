namespace Dotify.Server.Features.Import;

public sealed record ImportSearchItem(
    string Identifier, string Title, string? Creator, int? Year, string? LicenseUrl);

public sealed record ImportSearchPage(IReadOnlyList<ImportSearchItem> Items, int TotalFound);

public sealed record ImportFile(
    string Name,
    string DownloadUrl,
    string? Title,
    string? Artist,
    int? TrackNumber,
    int DurationSeconds,
    long SizeBytes);

public sealed record ImportItem(
    string Identifier,
    string Title,
    string? Creator,
    int? Year,
    string? LicenseUrl,
    string DetailsUrl,
    IReadOnlyList<ImportFile> Files);

/// <summary>
/// The seam that keeps the catalog out of the importer, the way
/// <c>ITagReader</c> keeps ATL out of <c>UploadService</c>. Integration tests
/// substitute a fake so they need no network.
/// </summary>
public interface IImportSource
{
    string Name { get; }

    Task<ImportSearchPage> SearchAsync(string query, int page, CancellationToken ct);

    Task<ImportItem?> GetItemAsync(string identifier, CancellationToken ct);

    Task<Stream> OpenFileAsync(ImportFile file, CancellationToken ct);
}
