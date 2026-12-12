using Dotify.Server.Common;
using Dotify.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace Dotify.Server.Features.Import;

public interface IImportJobService
{
    Task<Result<ImportJobDto>> QueueAsync(string? identifier, CancellationToken ct);

    Task<List<ImportJobDto>> ListAsync(CancellationToken ct);
}

public sealed class ImportJobService(DotifyDbContext db, IImportSource source) : IImportJobService
{
    private const int RecentJobs = 50;

    public async Task<Result<ImportJobDto>> QueueAsync(string? identifier, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return Result<ImportJobDto>.Fail(new Error(
                ErrorKind.Validation,
                "invalid_input",
                "An item identifier is required.",
                new Dictionary<string, string[]>
                {
                    ["identifier"] = ["An item identifier is required."],
                }));
        }

        identifier = identifier.Trim();

        var existing = await db.ImportJobs.FirstOrDefaultAsync(
            j => j.SourceName == source.Name && j.ItemIdentifier == identifier, ct);

        // Checked before GetItemAsync so a known item costs no request at all.
        // A failed job is retryable on purpose: losing power or network
        // mid-import is the normal case on a self-hosted box.
        if (existing is { Status: not ImportJobStatus.Failed })
        {
            return Result<ImportJobDto>.Fail(new Error(
                ErrorKind.Conflict,
                "import_already_queued",
                $"'{identifier}' has already been queued from {source.Name}."));
        }

        ImportItem? item;

        try
        {
            item = await source.GetItemAsync(identifier, ct);
        }
        catch (HttpRequestException)
        {
            // The catalog is a third party, so a transport fault is its outage
            // rather than a bug here, and the SPA needs a code it can branch on.
            return Result<ImportJobDto>.Fail(new Error(
                ErrorKind.Conflict,
                "import_source_unavailable",
                $"Could not reach {source.Name}. Try again shortly."));
        }

        if (item is null)
        {
            return Result<ImportJobDto>.Fail(new Error(
                ErrorKind.NotFound, "not_found", $"No such item: '{identifier}'."));
        }

        if (item.Files.Count == 0)
        {
            return Result<ImportJobDto>.Fail(new Error(
                ErrorKind.Validation,
                "invalid_input",
                $"'{identifier}' carries no importable audio."));
        }

        var job = existing ?? new ImportJob
        {
            Id = Guid.NewGuid(),
            SourceName = source.Name,
            ItemIdentifier = identifier,
            ItemTitle = item.Title,
        };

        job.ItemTitle = item.Title;
        job.Status = ImportJobStatus.Queued;
        job.TotalFiles = item.Files.Count;
        job.CompletedFiles = 0;
        job.Error = null;
        job.QueuedAt = DateTimeOffset.UtcNow;
        job.StartedAt = null;
        job.FinishedAt = null;

        if (existing is null)
        {
            db.ImportJobs.Add(job);
        }
        else
        {
            // A retry reports its own outcomes; the previous attempt's per-file
            // rows would otherwise be counted alongside them.
            db.ImportJobFiles.RemoveRange(
                db.ImportJobFiles.Where(f => f.ImportJobId == job.Id));
        }

        await db.SaveChangesAsync(ct);

        return Result<ImportJobDto>.Ok(ToDto(job, []));
    }

    public async Task<List<ImportJobDto>> ListAsync(CancellationToken ct) =>
        (await db.ImportJobs
            .AsNoTracking()
            .Include(j => j.Files)
            .OrderByDescending(j => j.QueuedAt)
            .Take(RecentJobs)
            .ToListAsync(ct))
        .Select(j => ToDto(j, j.Files))
        .ToList();

    private static ImportJobDto ToDto(ImportJob job, IEnumerable<ImportJobFile> files) =>
        new(job.Id,
            job.SourceName,
            job.ItemIdentifier,
            job.ItemTitle,
            job.Status.ToString(),
            job.TotalFiles,
            job.CompletedFiles,
            job.Error,
            job.QueuedAt,
            job.StartedAt,
            job.FinishedAt,
            files
                .OrderBy(f => f.FileName, StringComparer.OrdinalIgnoreCase)
                .Select(f => new ImportJobFileDto(f.FileName, f.Status, f.Reason, f.TrackId))
                .ToList());
}
