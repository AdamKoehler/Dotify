using Dotify.Server.Features.Import;

namespace Dotify.Server.Tests;

/// <summary>
/// Pure selection and parsing rules, so this class needs no container. The
/// fixtures mirror shapes observed in live archive.org responses, including the
/// two opposite derivation directions: an MP3 derived from a lossless original,
/// and an MP3 that is itself the original with everything else derived from it.
/// </summary>
public class ArchiveOrgFormatSelectionTests
{
    private static ArchiveOrgFile File(
        string name, string format, string? original = null, string? length = null) =>
        new()
        {
            Name = name,
            Format = format,
            Original = original,
            Length = length,
            Size = "1000",
        };

    [Fact]
    public void Prefers_the_VBR_MP3_derivative_over_lossless_and_lower_bitrates()
    {
        var files = new[]
        {
            File("opener.flac", "Flac"),
            File("opener.mp3", "VBR MP3", original: "opener.flac", length: "3:21"),
            File("opener_64kb.mp3", "64Kbps MP3", original: "opener.flac"),
            File("cover.jpg", "JPEG"),
        };

        var picked = ArchiveOrgImportSource.SelectAudioFiles(files);

        Assert.Single(picked);
        Assert.Equal("opener.mp3", picked[0].Name);
    }

    [Fact]
    public void Keeps_one_file_per_recording_when_several_mp3_derivatives_exist()
    {
        var files = new[]
        {
            File("a.flac", "Flac"),
            File("a.mp3", "VBR MP3", original: "a.flac"),
            File("a_64kb.mp3", "64Kbps MP3", original: "a.flac"),
            File("b.flac", "Flac"),
            File("b.mp3", "VBR MP3", original: "b.flac"),
        };

        var picked = ArchiveOrgImportSource.SelectAudioFiles(files);

        Assert.Equal(2, picked.Count);
        Assert.Equal(["a.mp3", "b.mp3"], picked.Select(f => f.Name).Order().ToArray());
    }

    /// <summary>
    /// The opposite derivation direction, taken from a live item: the MP3 is the
    /// original and the Ogg, spectrogram, and peaks files all point back at it.
    /// Grouping must not fold those into the MP3's group and must not drop it.
    /// </summary>
    [Fact]
    public void Keeps_an_mp3_that_is_itself_the_original()
    {
        var files = new[]
        {
            File("show.afpk", "Columbia Peaks", original: "show.mp3"),
            File("show.mp3", "VBR MP3", length: "57:00"),
            File("show.ogg", "Ogg Vorbis", original: "show.mp3", length: "3414.56"),
            File("show_spectrogram.png", "Spectrogram", original: "show.mp3"),
            File("item_meta.xml", "Metadata"),
        };

        var picked = ArchiveOrgImportSource.SelectAudioFiles(files);

        Assert.Single(picked);
        Assert.Equal("show.mp3", picked[0].Name);
    }

    [Fact]
    public void Falls_back_to_a_lower_bitrate_when_no_VBR_derivative_exists()
    {
        var files = new[] { File("only.flac", "Flac"), File("only_64kb.mp3", "64Kbps MP3") };

        var picked = ArchiveOrgImportSource.SelectAudioFiles(files);

        Assert.Single(picked);
        Assert.Equal("only_64kb.mp3", picked[0].Name);
    }

    [Fact]
    public void Rejects_an_item_with_no_supported_audio()
    {
        var files = new[] { File("track.flac", "Flac"), File("notes.txt", "Text") };

        Assert.Empty(ArchiveOrgImportSource.SelectAudioFiles(files));
    }

    /// <summary>
    /// Items carrying only a torrent and metadata exist in the netlabels
    /// collection; one was the first item sampled while building this.
    /// </summary>
    [Fact]
    public void Rejects_an_item_holding_only_a_torrent_and_metadata()
    {
        var files = new[]
        {
            File("item_archive.torrent", "Archive BitTorrent"),
            File("item_files.xml", "Metadata"),
            File("item_meta.xml", "Metadata"),
        };

        Assert.Empty(ArchiveOrgImportSource.SelectAudioFiles(files));
    }

    [Theory]
    [InlineData("3:21", 201)]
    [InlineData("57:00", 3420)]
    [InlineData("1:02:03", 3723)]
    [InlineData("3414.56", 3414)]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("nonsense", 0)]
    public void Parses_the_several_shapes_of_the_length_field(string? length, int expected)
    {
        Assert.Equal(expected, ArchiveOrgImportSource.ParseDuration(length));
    }

    [Theory]
    [InlineData("3", 3)]
    [InlineData("03", 3)]
    [InlineData("4/12", 4)]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("nonsense", null)]
    public void Parses_the_several_shapes_of_the_track_field(string? track, int? expected)
    {
        Assert.Equal(expected, ArchiveOrgImportSource.ParseTrackNumber(track));
    }

    [Theory]
    [InlineData("https://creativecommons.org/licenses/by-nc-sa/4.0/", "CC BY-NC-SA 4.0")]
    [InlineData("http://creativecommons.org/licenses/by/3.0/", "CC BY 3.0")]
    [InlineData("http://creativecommons.org/licenses/by-nc-nd/3.0/", "CC BY-NC-ND 3.0")]
    [InlineData("https://creativecommons.org/publicdomain/zero/1.0/", "CC0 1.0")]
    [InlineData("https://creativecommons.org/publicdomain/mark/1.0/", "PDM 1.0")]
    [InlineData("https://creativecommons.org/licenses/by-nc-nd/2.5/legalcode", "CC BY-NC-ND 2.5")]
    [InlineData("https://example.com/custom-terms", null)]
    [InlineData("not a url", null)]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void Derives_a_display_identifier_from_a_Creative_Commons_deed_url(
        string? licenseUrl, string? expected)
    {
        Assert.Equal(expected, ArchiveOrgImportSource.LicenseIdentifier(licenseUrl));
    }

    /// <summary>
    /// Jurisdiction-ported licenses are common on this material: the first live
    /// netlabels item sampled carried a German port of BY-NC-ND 2.0. The port is
    /// part of the license's name, so it belongs in the displayed identifier.
    /// </summary>
    [Theory]
    [InlineData("http://creativecommons.org/licenses/by-nc-nd/2.0/de/", "CC BY-NC-ND 2.0 DE")]
    [InlineData("http://creativecommons.org/licenses/by-sa/2.5/se/", "CC BY-SA 2.5 SE")]
    public void Keeps_the_jurisdiction_of_a_ported_license(string licenseUrl, string expected)
    {
        Assert.Equal(expected, ArchiveOrgImportSource.LicenseIdentifier(licenseUrl));
    }
}
