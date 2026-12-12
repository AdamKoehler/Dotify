import { useEffect, useRef, useState } from "react"
import { Link } from "react-router"

import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import {
  useImportJobs,
  useRefreshLibraryOnImport,
  type ImportJobDto,
} from "@/features/admin/useImport"

const statusVariant: Record<ImportJobDto["status"], "go" | "alarm" | "default"> = {
  Queued: "default",
  Running: "default",
  Completed: "go",
  Failed: "alarm",
}

function JobRow({ job }: { job: ImportJobDto }) {
  const [open, setOpen] = useState(false)
  const running = job.status === "Running" || job.status === "Queued"

  return (
    <li className="border-b-[3px] border-border last:border-b-0">
      <div className="flex flex-wrap items-center gap-3 px-4 py-3">
        <Badge variant={statusVariant[job.status]}>{job.status}</Badge>

        <div className="min-w-0 flex-1">
          <p className="truncate font-medium">{job.itemTitle}</p>
          <p className="label-data mt-0.5 truncate text-[0.65rem] text-muted-foreground">
            {job.itemIdentifier} · {job.sourceName}
          </p>
        </div>

        <span className="label-data shrink-0 text-xs text-muted-foreground">
          {job.completedFiles} / {job.totalFiles}
        </span>

        {job.files.length > 0 ? (
          <Button variant="ghost" size="sm" onClick={() => setOpen((v) => !v)}>
            {open ? "Hide" : "Files"}
          </Button>
        ) : running ? (
          <span className="label-data shrink-0 text-xs text-muted-foreground">
            Working
          </span>
        ) : null}
      </div>

      {job.error ? (
        <p className="px-4 pb-3 text-xs font-medium text-destructive">{job.error}</p>
      ) : null}

      {open ? (
        <ul className="border-t-[3px] border-border bg-background">
          {job.files.map((file, index) => (
            <li
              key={`${file.fileName}-${index}`}
              className="flex flex-wrap items-center gap-3 border-b-[3px] border-border px-4 py-2 last:border-b-0"
            >
              <Badge variant={file.status === "accepted" ? "go" : "alarm"}>
                {file.status === "accepted" ? "Added" : "Skipped"}
              </Badge>
              <span className="min-w-0 flex-1 truncate text-sm">{file.fileName}</span>
              {file.reason ? (
                <span className="label-data shrink-0 text-xs text-muted-foreground">
                  {file.reason}
                </span>
              ) : null}
              {file.trackId ? (
                <Link
                  to="/"
                  className="label-data shrink-0 text-xs underline underline-offset-4"
                >
                  Library
                </Link>
              ) : null}
            </li>
          ))}
        </ul>
      ) : null}
    </li>
  )
}

/**
 * Mirrors the upload panel: one row per job carrying its own outcome, with a
 * per-file list underneath, so a skipped file sits beside an accepted one rather
 * than failing the release.
 */
function ImportJobs() {
  const { data: jobs } = useImportJobs()
  const refreshLibrary = useRefreshLibraryOnImport()
  const previouslyActive = useRef(false)

  const active = (jobs ?? []).some((j) => j.status === "Queued" || j.status === "Running")

  // The library only changed once a job stopped running, so refetching it on
  // every poll would be wasted work.
  useEffect(() => {
    if (previouslyActive.current && !active) {
      refreshLibrary()
    }

    previouslyActive.current = active
  }, [active, refreshLibrary])

  if (!jobs || jobs.length === 0) {
    return null
  }

  return (
    <section className="flex flex-col gap-4">
      <h2 className="text-xl font-black uppercase tracking-tighter">Import jobs</h2>

      <div className="border-[3px] border-border bg-card shadow-brut-lg">
        <ul>
          {jobs.map((job) => (
            <JobRow key={job.id} job={job} />
          ))}
        </ul>
      </div>
    </section>
  )
}

export { ImportJobs }
