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

    /// <summary>
    /// Reproduces ATL's behaviour of falling back to the file's own name when a
    /// file carries no title tag. The file a reader sees is the upload's temp
    /// copy, so this is what makes an untitled upload arrive titled
    /// "upload-{guid}".
    /// </summary>
    public bool EchoFileNameAsTitle { get; set; }

    public TrackTags Read(string filePath)
    {
        if (EchoFileNameAsTitle)
        {
            return Default with { Title = Path.GetFileNameWithoutExtension(filePath) };
        }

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
