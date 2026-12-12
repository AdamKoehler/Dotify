using Dotify.Server.Common;
using Dotify.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace Dotify.Server.Features.Import;

public static class ImportEndpoints
{
    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder api)
    {
        var import = api.MapGroup("/admin/import")
            .WithTags("Import")
            .RequireAuthorization("Admin");

        import.MapGet("/search", async (
            string? q,
            int? page,
            IImportSource source,
            DotifyDbContext db,
            CancellationToken ct) =>
        {
            ImportSearchPage results;

            try
            {
                results = await source.SearchAsync(q ?? "", page ?? 1, ct);
            }
            catch (HttpRequestException)
            {
                return new Error(
                    ErrorKind.Conflict,
                    "import_source_unavailable",
                    $"Could not reach {source.Name}. Try again shortly.").ToHttpResult();
            }

            var identifiers = results.Items.Select(i => i.Identifier).ToList();
            var known = await db.ImportJobs
                .Where(j => j.SourceName == source.Name &&
                            identifiers.Contains(j.ItemIdentifier) &&
                            j.Status != ImportJobStatus.Failed)
                .Select(j => j.ItemIdentifier)
                .ToListAsync(ct);

            var items = results.Items
                .Select(i => new ImportSearchResultDto(
                    i.Identifier,
                    i.Title,
                    i.Creator,
                    i.Year,
                    ArchiveOrgImportSource.LicenseIdentifier(i.LicenseUrl),
                    i.LicenseUrl,
                    $"https://archive.org/details/{i.Identifier}",
                    known.Contains(i.Identifier)))
                .ToList();

            return Results.Ok(new ImportSearchResponseDto(items, results.TotalFound));
        }).WithName("SearchImportSource");

        // 202, not 201: the work is accepted, and nothing it will create exists
        // yet to point a Location at.
        import.MapPost("/jobs", async (
                QueueImportRequest request, IImportJobService jobs, CancellationToken ct) =>
            (await jobs.QueueAsync(request.Identifier, ct))
                .ToHttpResult(StatusCodes.Status202Accepted))
            .WithName("QueueImport");

        import.MapGet("/jobs", async (IImportJobService jobs, CancellationToken ct) =>
                await jobs.ListAsync(ct))
            .WithName("ImportJobs");

        return api;
    }
}
