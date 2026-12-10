namespace Dotify.Server.Features.Admin;

public sealed class AtlTagReader : ITagReader
{
    public TrackTags Read(string filePath)
    {
        var track = new ATL.Track(filePath);
        var cover = track.EmbeddedPictures.FirstOrDefault()?.PictureData;

        // ATL returns empty strings rather than null for absent tags, and 0 for an
        // absent year or track number. Normalising here means the caller's
        // "Unknown Artist" fallbacks only have to test for null.
        return new TrackTags(
            Title: Blank(track.Title),
            Artist: Blank(track.Artist),
            Album: Blank(track.Album),
            TrackNumber: track.TrackNumber > 0 ? track.TrackNumber : null,
            Year: track.Year > 0 ? track.Year : null,
            DurationSeconds: track.Duration,
            CoverArt: cover is { Length: > 0 } ? cover : null);
    }

    private static string? Blank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
