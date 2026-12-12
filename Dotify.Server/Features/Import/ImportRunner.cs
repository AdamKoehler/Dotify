using Dotify.Server.Data;
using Dotify.Server.Features.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dotify.Server.Features.Import;

/// <summary>
/// Drains queued jobs into <see cref="UploadService"/>. An import of a few
/// hundred tracks runs for minutes, so it cannot live inside a request.
///
/// Hangfire and Quartz were considered and rejected: both are dependencies
/// bought mainly for a dashboard this does not need, and the job rows already
/// carry the progress state the admin UI renders.
/// </summary>
public sealed class ImportRunner(
    IServiceScopeFactory scopes,
    IOptions<DotifyOptions> options,
    ILogger<ImportRunner> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var poll = TimeSpan.FromSeconds(Math.Max(1, options.Value.Import.PollSeconds));

        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!await RunNextAsync(ct))
                {
                    await Task.Delay(poll, ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // A fault here must not end the loop, or one bad job stops every
                // later import until the host restarts.
                logger.LogError(ex, "Import runner iteration failed.");
                await Task.Delay(poll, ct);
            }
        }
    }

    /// <summary>Returns true when a job was processed, so the caller skips its delay.</summary>
    private async Task<bool> RunNextAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DotifyDbContext>();

        var job = await db.ImportJobs
            .Where(j => j.Status == ImportJobStatus.Queued)
            .OrderBy(j => j.QueuedAt)
            .FirstOrDefaultAsync(ct);

        if (job is null)
        {
            return false;
        }

        job.Status = ImportJobStatus.Running;
        job.StartedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        var source = scope.ServiceProvider.GetRequiredService<IImportSource>();
        var uploads = scope.ServiceProvider.GetRequiredService<UploadService>();

        try
        {
            var item = await source.GetItemAsync(job.ItemIdentifier, ct)
                ?? throw new InvalidOperationException(
                    $"'{job.ItemIdentifier}' is no longer available from {source.Name}.");

            var license = new LicenseInfo(
                ArchiveOrgImportSource.LicenseIdentifier(item.LicenseUrl),
                item.LicenseUrl,
                item.Creator,
                item.DetailsUrl);

            job.TotalFiles = item.Files.Count;

            // Sequential on purpose, matching the admin batch: each file commits
            // before the next is hashed, so a duplicate inside one release is
            // caught by the same check that catches a re-import. It is also the
            // concurrency cap this keyless API asks for.
            foreach (var file in item.Files)
            {
                var result = await ImportFileAsync(source, uploads, item, file, license, ct);

                db.ImportJobFiles.Add(new ImportJobFile
                {
                    Id = Guid.NewGuid(),
                    ImportJobId = job.Id,
                    FileName = result.FileName,
                    Status = result.Status,
                    Reason = result.Reason,
                    TrackId = result.TrackId,
                });

                job.CompletedFiles++;
                await db.SaveChangesAsync(ct);
            }

            job.Status = ImportJobStatus.Completed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Import of {Identifier} failed.", job.ItemIdentifier);
            job.Status = ImportJobStatus.Failed;
            job.Error = ex.Message;
        }

        job.FinishedAt = DateTimeOffset.UtcNow;

        // Not ct: a job that reached a terminal state must record it even when
        // the host is shutting down, or it stays Running forever.
        await db.SaveChangesAsync(CancellationToken.None);

        return true;
    }

    private static async Task<UploadResultDto> ImportFileAsync(
        IImportSource source,
        UploadService uploads,
        ImportItem item,
        ImportFile file,
        LicenseInfo license,
        CancellationToken ct)
    {
        await using var stream = await source.OpenFileAsync(file, ct);

        // The item metadata beats the embedded ID3 on much of this material, and
        // the artist, album, and track number are known before the audio is read.
        var tags = new TrackTags(
            file.Title,
            file.Artist ?? item.Creator,
            item.Title,
            file.TrackNumber,
            item.Year,
            file.DurationSeconds,
            null);

        // The album is filed under the item's creator, the netlabel, so a
        // compilation stays one release while each track keeps its own performer.
        return await uploads.UploadAsync(
            stream, file.Name, ct, new UploadMetadata(tags, license, item.Creator));
    }
}
