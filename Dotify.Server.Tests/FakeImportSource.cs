using System.Collections.Concurrent;
using System.Text;
using Dotify.Server.Features.Import;

namespace Dotify.Server.Tests;

/// <summary>
/// Stands in for archive.org so tests need no network and no valid audio
/// encoding, the way <see cref="FakeTagReader"/> stands in for ATL. The real
/// source's parsing and selection rules are covered by
/// <see cref="ArchiveOrgFormatSelectionTests"/>.
/// </summary>
public sealed class FakeImportSource : IImportSource
{
    private readonly ConcurrentDictionary<string, ImportItem> _items = new();
    private readonly ConcurrentDictionary<string, string> _bytes = new();

    private int _openCount;

    public string Name => "fake-source";

    public int OpenCount => Volatile.Read(ref _openCount);

    /// <summary>Set to make every OpenFileAsync throw, for the failure path.</summary>
    public Exception? OpenFailure { get; set; }

    public const string DefaultLicenseUrl = "https://creativecommons.org/licenses/by-nc-sa/4.0/";
    public const string DefaultCreator = "Fake Netlabel";

    public ImportItem Stage(
        string identifier,
        (string Name, string Title)[] files,
        string? licenseUrl = DefaultLicenseUrl,
        string? creator = DefaultCreator,
        string?[]? fileArtists = null)
    {
        var importFiles = files
            .Select((f, i) => new ImportFile(
                f.Name,
                $"fake://{identifier}/{f.Name}",
                f.Title,
                fileArtists is not null && i < fileArtists.Length ? fileArtists[i] : null,
                i + 1,
                100 + i,
                2048))
            .ToList();

        foreach (var f in files)
        {
            // Unique per staging call so two releases never collide on the
            // SHA-256 duplicate check in UploadService.
            _bytes[$"fake://{identifier}/{f.Name}"] = $"{identifier}:{f.Name}:{Guid.NewGuid():N}";
        }

        var item = new ImportItem(
            identifier,
            $"Release {identifier}",
            creator,
            2014,
            licenseUrl,
            $"https://archive.org/details/{identifier}",
            importFiles);

        _items[identifier] = item;

        return item;
    }

    public ImportItem Stage(string identifier, params (string Name, string Title)[] files) =>
        Stage(identifier, files, DefaultLicenseUrl, DefaultCreator);

    public Task<ImportSearchPage> SearchAsync(string query, int page, CancellationToken ct)
    {
        var matches = _items.Values
            .Where(i => string.IsNullOrWhiteSpace(query) ||
                        i.Identifier.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        i.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(i => new ImportSearchItem(
                i.Identifier, i.Title, i.Creator, i.Year, i.LicenseUrl))
            .OrderBy(i => i.Identifier, StringComparer.Ordinal)
            .ToList();

        return Task.FromResult(new ImportSearchPage(matches, matches.Count));
    }

    public Task<ImportItem?> GetItemAsync(string identifier, CancellationToken ct) =>
        Task.FromResult(_items.TryGetValue(identifier, out var item) ? item : null);

    public Task<Stream> OpenFileAsync(ImportFile file, CancellationToken ct)
    {
        Interlocked.Increment(ref _openCount);

        if (OpenFailure is not null)
        {
            return Task.FromException<Stream>(OpenFailure);
        }

        var content = _bytes.TryGetValue(file.DownloadUrl, out var b) ? b : "missing";

        return Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(content)));
    }
}
