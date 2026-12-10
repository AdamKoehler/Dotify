using Dotify.Server.Data;
using Microsoft.AspNetCore.Http.Features;

namespace Dotify.Server.Features.Admin;

public static class AdminRegistration
{
    public static IHostApplicationBuilder AddDotifyAdmin(this IHostApplicationBuilder builder)
    {
        var dotify = builder.Configuration
            .GetSection(DotifyOptions.SectionName)
            .Get<DotifyOptions>() ?? new DotifyOptions();

        // Stateless and thread-safe; ATL opens the path per call.
        builder.Services.AddSingleton<ITagReader, AtlTagReader>();
        builder.Services.AddScoped<UploadService>();

        // The multipart default is ~128 MB for the whole body, which would fail an
        // otherwise valid batch of several large files before any of them reached
        // the per-file check. The per-file limit is enforced in UploadService.
        builder.Services.Configure<FormOptions>(o =>
            o.MultipartBodyLengthLimit = (long)dotify.MaxUploadSizeMb * 1024 * 1024 * 10);

        return builder;
    }
}
