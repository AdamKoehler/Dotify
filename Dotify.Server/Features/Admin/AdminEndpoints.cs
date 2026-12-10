namespace Dotify.Server.Features.Admin;

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder api)
    {
        var admin = api.MapGroup("/admin").WithTags("Admin").RequireAuthorization("Admin");

        // Sequential on purpose. Each file commits before the next is hashed, so
        // two copies of the same audio inside one batch are caught by the same
        // duplicate check that catches a re-upload.
        admin.MapPost("/tracks", async (
                IFormFileCollection files, UploadService uploads, CancellationToken ct) =>
        {
            var results = new List<UploadResultDto>(files.Count);

            foreach (var file in files)
            {
                await using var stream = file.OpenReadStream();
                results.Add(await uploads.UploadAsync(stream, file.FileName, ct));
            }

            return Results.Ok(results);
        })
        // Does NOT disable CSRF. Binding IFormFileCollection makes minimal APIs
        // demand that antiforgery already ran, and that check throws during
        // binding — before any endpoint filter — so an unprotected request came
        // back as 500 instead of the documented 403. Turning the built-in check
        // off hands validation to the /api group's AntiforgeryEndpointFilter,
        // which every other mutation already uses and which answers
        // 403 csrf_failed.
        .DisableAntiforgery()
        .WithName("UploadTracks");

        return api;
    }
}
