using Dotify.Server.Data;
using Microsoft.Extensions.Options;

namespace Dotify.Server.Features.Import;

public static class ImportRegistration
{
    public static IHostApplicationBuilder AddDotifyImport(this IHostApplicationBuilder builder)
    {
        builder.Services.AddHttpClient<IImportSource, ArchiveOrgImportSource>((sp, client) =>
        {
            var import = sp.GetRequiredService<IOptions<DotifyOptions>>().Value.Import;

            // The API is keyless and donation-funded, and an anonymous client is
            // the first thing it rate-limits.
            client.DefaultRequestHeaders.UserAgent.ParseAdd(import.UserAgent);

            // A netlabels item can be a 57-minute radio show of over 130 MB, so
            // the default 100 seconds is not enough for one file.
            client.Timeout = TimeSpan.FromMinutes(10);
        });

        builder.Services.AddScoped<IImportJobService, ImportJobService>();
        builder.Services.AddHostedService<ImportRunner>();

        return builder;
    }
}
