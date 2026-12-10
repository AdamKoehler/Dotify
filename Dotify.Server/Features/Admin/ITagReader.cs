namespace Dotify.Server.Features.Admin;

public record TrackTags(
    string? Title,
    string? Artist,
    string? Album,
    int? TrackNumber,
    int? Year,
    int DurationSeconds,
    byte[]? CoverArt);

/// <summary>
/// The seam that keeps ATL out of <see cref="UploadService"/>. Integration tests
/// substitute a fake so fixtures do not have to be valid encoded audio.
/// </summary>
public interface ITagReader
{
    TrackTags Read(string filePath);
}
