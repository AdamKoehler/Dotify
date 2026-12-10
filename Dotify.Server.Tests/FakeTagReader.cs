using System.Collections.Concurrent;
using Dotify.Server.Features.Admin;

namespace Dotify.Server.Tests;

/// <summary>
/// Stands in for ATL so fixtures can be arbitrary bytes rather than valid
/// encoded audio. Real tag extraction is exercised against actual files in the
/// manual verification for #14.
/// </summary>
public sealed class FakeTagReader : ITagReader
{
    private readonly ConcurrentDictionary<string, TrackTags> _byFileName = new();

    public TrackTags Default { get; set; } =
        new("Fake Title", "Fake Artist", "Fake Album", 1, 1999, 123, null);

    /// <summary>
    /// Tags returned for the next file whose temp path is read. Keyed by the
    /// content of the uploaded bytes so a test can stage tags per file.
    /// </summary>
    public void StageForContent(string marker, TrackTags tags) => _byFileName[marker] = tags;

    public TrackTags Read(string filePath)
    {
        var content = File.ReadAllText(filePath);

        foreach (var (marker, tags) in _byFileName)
        {
            if (content.Contains(marker, StringComparison.Ordinal))
            {
                return tags;
            }
        }

        return Default;
    }
}
