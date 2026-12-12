using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dotify.Server.Data;
using Microsoft.Extensions.Options;

namespace Dotify.Server.Features.Import;

/// <summary>
/// One entry from an item's file list. Public so the selection rules can be
/// tested against observed shapes without a network call.
/// </summary>
public sealed class ArchiveOrgFile
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("format")] public string Format { get; set; } = "";
    [JsonPropertyName("original")] public string? Original { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("artist")] public string? Artist { get; set; }
    [JsonPropertyName("track")] public string? Track { get; set; }
    [JsonPropertyName("length")] public string? Length { get; set; }
    [JsonPropertyName("size")] public string? Size { get; set; }
}

public sealed class ArchiveOrgImportSource(
    HttpClient http,
    IOptions<DotifyOptions> options,
    ILogger<ArchiveOrgImportSource> logger) : IImportSource
{
    public string Name => "archive.org";

    private ImportOptions Options => options.Value.Import;

    /// <summary>
    /// Ordered best first. An item carries FLAC, 24-bit FLAC, Ogg, and several
    /// MP3 derivatives of every recording, and <c>UploadService</c> accepts only
    /// mp3, m4a, and aac, so the lossless original is never the right pick.
    /// </summary>
    private static readonly string[] FormatPreference =
    [
        "VBR MP3", "MP3", "128Kbps MP3", "96Kbps MP3", "64Kbps MP3", "32Kbps MP3",
    ];

    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Derivation runs in both directions on this material. An MP3 transcoded
    /// from a FLAC points at the FLAC; an MP3 that is itself the upload points at
    /// nothing while the Ogg and spectrogram point at it. Grouping on
    /// <c>original ?? name</c> handles both and is what stops a 64Kbps copy
    /// riding along beside the VBR one as a second "track".
    /// </summary>
    public static List<ArchiveOrgFile> SelectAudioFiles(IEnumerable<ArchiveOrgFile> files) =>
        files
            .Where(f => f.Name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
            .Select(f => new
            {
                File = f,
                Recording = Path.GetFileNameWithoutExtension(
                    string.IsNullOrEmpty(f.Original) ? f.Name : f.Original),
                Rank = Array.IndexOf(FormatPreference, f.Format),
            })
            .Where(x => x.Rank >= 0)
            .GroupBy(x => x.Recording, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderBy(x => x.Rank).First().File)
            .ToList();

    /// <summary>
    /// The field arrives as "m:ss", "h:mm:ss", or a float of seconds depending on
    /// which derivation step wrote it, and is absent on some files. Observed on
    /// one live item as "57:00" for the MP3 and "3414.56" for the Ogg beside it.
    /// </summary>
    public static int ParseDuration(string? length)
    {
        if (string.IsNullOrWhiteSpace(length))
        {
            return 0;
        }

        if (length.Contains(':'))
        {
            var total = 0d;

            foreach (var part in length.Split(':'))
            {
                if (!double.TryParse(part, CultureInfo.InvariantCulture, out var value))
                {
                    return 0;
                }

                total = (total * 60) + value;
            }

            return (int)total;
        }

        return double.TryParse(length, CultureInfo.InvariantCulture, out var seconds)
            ? (int)seconds
            : 0;
    }

    /// <summary>"3", "03", and "4/12" all appear.</summary>
    public static int? ParseTrackNumber(string? track)
    {
        if (string.IsNullOrWhiteSpace(track))
        {
            return null;
        }

        var head = track.Split('/')[0];

        return int.TryParse(head, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    /// <summary>
    /// Captured per release rather than assumed per source: netlabel releases are
    /// individually licensed and commonly BY-NC or BY-NC-SA, often as a
    /// jurisdiction port. Returns null for a non-CC URL so the UI links the raw
    /// terms instead of claiming a license we did not recognize.
    /// </summary>
    public static string? LicenseIdentifier(string? licenseUrl)
    {
        if (string.IsNullOrWhiteSpace(licenseUrl) ||
            !Uri.TryCreate(licenseUrl, UriKind.Absolute, out var uri) ||
            !uri.Host.EndsWith("creativecommons.org", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var parts = uri.AbsolutePath.Trim('/').Split('/');

        return parts switch
        {
            ["publicdomain", "zero", var version, ..] => $"CC0 {version}",
            ["publicdomain", "mark", var version, ..] => $"PDM {version}",
            ["licenses", var clauses, var version, ..] =>
                $"CC {clauses.ToUpperInvariant()} {version}{Jurisdiction(parts)}",
            _ => null,
        };
    }

    /// <summary>
    /// A ported license carries a country code as its fourth segment, as in
    /// <c>/licenses/by-nc-nd/2.0/de/</c>. Anything longer is a path such as
    /// <c>legalcode</c> and is not a jurisdiction.
    /// </summary>
    private static string Jurisdiction(string[] parts) =>
        parts.Length > 3 && parts[3].Length == 2
            ? $" {parts[3].ToUpperInvariant()}"
            : "";

    public async Task<ImportSearchPage> SearchAsync(string query, int page, CancellationToken ct)
    {
        // The VBR MP3 clause is a correctness filter, not an optimisation: the
        // collection holds items whose only files are a torrent and metadata, and
        // offering one would queue a job that could import nothing.
        var terms =
            $"collection:({Options.Collection}) AND mediatype:(audio) AND format:(\"VBR MP3\")";

        if (!string.IsNullOrWhiteSpace(query))
        {
            terms += $" AND ({query})";
        }

        var url =
            "https://archive.org/advancedsearch.php" +
            $"?q={Uri.EscapeDataString(terms)}" +
            "&fl%5B%5D=identifier&fl%5B%5D=title&fl%5B%5D=creator" +
            "&fl%5B%5D=year&fl%5B%5D=licenseurl" +
            $"&rows={Options.PageSize}&page={Math.Max(1, page)}&output=json";

        using var doc = await GetJsonAsync(url, ct);
        var response = doc.RootElement.GetProperty("response");

        var items = new List<ImportSearchItem>();

        foreach (var row in response.GetProperty("docs").EnumerateArray())
        {
            var identifier = Text(row, "identifier");

            if (identifier is null)
            {
                continue;
            }

            items.Add(new ImportSearchItem(
                identifier,
                Text(row, "title") ?? identifier,
                Text(row, "creator"),
                Year(row, "year") ?? Year(row, "date"),
                Text(row, "licenseurl")));
        }

        return new ImportSearchPage(items, response.GetProperty("numFound").GetInt32());
    }

    public async Task<ImportItem?> GetItemAsync(string identifier, CancellationToken ct)
    {
        using var doc = await GetJsonAsync(
            $"https://archive.org/metadata/{Uri.EscapeDataString(identifier)}", ct);

        // The metadata endpoint answers 200 with "{}" for an unknown identifier
        // rather than 404, so an empty document is the not-found signal.
        if (!doc.RootElement.TryGetProperty("metadata", out var metadata))
        {
            return null;
        }

        var wire = doc.RootElement.TryGetProperty("files", out var fileArray)
            ? fileArray.Deserialize<List<ArchiveOrgFile>>(Json) ?? []
            : [];

        var files = SelectAudioFiles(wire)
            .Select(f => new ImportFile(
                f.Name,
                DownloadUrl(identifier, f.Name),
                f.Title,
                f.Artist,
                ParseTrackNumber(f.Track),
                ParseDuration(f.Length),
                long.TryParse(f.Size, CultureInfo.InvariantCulture, out var size) ? size : 0))
            .OrderBy(f => f.TrackNumber ?? int.MaxValue)
            .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ImportItem(
            identifier,
            Text(metadata, "title") ?? identifier,
            Text(metadata, "creator"),
            Year(metadata, "year") ?? Year(metadata, "date"),
            Text(metadata, "licenseurl"),
            $"https://archive.org/details/{identifier}",
            files);
    }

    public static string DownloadUrl(string identifier, string fileName) =>
        $"https://archive.org/download/{Uri.EscapeDataString(identifier)}/{Uri.EscapeDataString(fileName)}";

    public async Task<Stream> OpenFileAsync(ImportFile file, CancellationToken ct)
    {
        var resp = await SendWithBackoffAsync(
            () => new HttpRequestMessage(HttpMethod.Get, file.DownloadUrl), ct);

        resp.EnsureSuccessStatusCode();

        return await resp.Content.ReadAsStreamAsync(ct);
    }

    /// <summary>
    /// Several metadata fields are a string on one item and an array of strings
    /// on the next, because they are multi-valued in the underlying record.
    /// </summary>
    private static string? Text(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.ToString(),
            JsonValueKind.Array => value.EnumerateArray()
                .Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() : e.ToString())
                .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)),
            _ => null,
        };
    }

    /// <summary>
    /// Both "year" and "date" are absent on much of this material, and "date"
    /// when present is a full timestamp whose leading four digits are the year.
    /// </summary>
    private static int? Year(JsonElement parent, string name)
    {
        var text = Text(parent, name);

        if (text is null || text.Length < 4)
        {
            return null;
        }

        return int.TryParse(text[..4], CultureInfo.InvariantCulture, out var year) ? year : null;
    }

    private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct)
    {
        var resp = await SendWithBackoffAsync(
            () => new HttpRequestMessage(HttpMethod.Get, url), ct);

        resp.EnsureSuccessStatusCode();

        await using var stream = await resp.Content.ReadAsStreamAsync(ct);

        return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
    }

    /// <summary>
    /// 503 is archive.org's load-shedding answer and is routine rather than
    /// exceptional. A fresh request per attempt, because an HttpRequestMessage
    /// cannot be sent twice.
    /// </summary>
    private async Task<HttpResponseMessage> SendWithBackoffAsync(
        Func<HttpRequestMessage> request, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var resp = await http.SendAsync(
                request(), HttpCompletionOption.ResponseHeadersRead, ct);

            var retryable = resp.StatusCode is HttpStatusCode.ServiceUnavailable
                or HttpStatusCode.TooManyRequests
                or HttpStatusCode.GatewayTimeout;

            if (!retryable || attempt >= Options.MaxRetries)
            {
                return resp;
            }

            resp.Dispose();

            var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt));
            logger.LogWarning(
                "archive.org answered {Status}; retrying in {Delay}s (attempt {Attempt}).",
                (int)resp.StatusCode, delay.TotalSeconds, attempt + 1);

            await Task.Delay(delay, ct);
        }
    }
}
