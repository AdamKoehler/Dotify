namespace Dotify.Server.Data;

public class DotifyOptions
{
    public const string SectionName = "Dotify";
    public string? DataRoot { get; set; }
    public int MaxUploadSizeMb { get; set; } = 200;

    // The SPA's origin, not the API's. Required; validated in AddDotifyAuth().
    public string? PublicBaseUrl { get; set; }

    public AdminSeedOptions Admin { get; set; } = new();

    public AuthOptions Auth { get; set; } = new();

    public ImportOptions Import { get; set; } = new();

    /// <summary>
    /// The fallback deliberately leaves the source tree. Combining with
    /// ContentRootPath resolved to <c>Dotify.Server/Data/</c> on a
    /// case-insensitive filesystem — the folder holding this file — so uploads
    /// landed beside the C# that defines them. See #81.
    /// </summary>
    public string ResolveDataRoot(IHostEnvironment env) =>
        DataRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Dotify",
            "data");
}

public class AuthOptions
{
    public int MaxFailedAccessAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;

    public int LoginAttemptsPerMinute { get; set; } = 10;
    public int SignupsPerHour { get; set; } = 5;
    public int PasswordResetsPerHour { get; set; } = 3;
    public int ConfirmationResendsPerHour { get; set; } = 3;
}

public class ImportOptions
{
    // A configured collection rather than new code: the Live Music Archive, the
    // Great 78 Project, and Musopen all run on the same archive.org API.
    public string Collection { get; set; } = "netlabels";

    // The API is keyless and donation-funded. Identify ourselves, cap
    // concurrency, and back off rather than hammering it.
    public string UserAgent { get; set; } = "Dotify/0.1 (+https://dotifyrad.io)";
    public int PageSize { get; set; } = 20;
    public int MaxRetries { get; set; } = 4;
    public int PollSeconds { get; set; } = 5;
}

public class AdminSeedOptions
{
    public string? UserName { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }

    public string ResolveEmail() =>
        string.IsNullOrWhiteSpace(Email) ? $"{UserName}@dotify.local" : Email;
}
