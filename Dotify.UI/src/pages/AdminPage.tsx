import { useRef, useState } from "react"
import { Link } from "react-router"

import { PageHeader } from "@/components/PageHeader"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Meter } from "@/components/Meter"
import { Separator } from "@/components/ui/separator"
import { ImportJobs } from "@/features/admin/ImportJobs"
import { ImportSearch } from "@/features/admin/ImportSearch"
import {
  acceptedExtensions,
  useUploadTracks,
  type UploadResultDto,
} from "@/features/admin/useUpload"
import { ApiError } from "@/lib/api"
import { cn } from "@/lib/utils"

/**
 * The server answers 200 with a per-file verdict, so a rejected file sits beside
 * an accepted one rather than failing the batch. This page mirrors that: one row
 * per file, each carrying its own outcome and reason.
 */
function ResultRow({ result }: { result: UploadResultDto }) {
  const accepted = result.status === "accepted"

  return (
    <li className="flex items-center gap-3 border-b-[3px] border-border px-4 py-3 last:border-b-0">
      <Badge variant={accepted ? "go" : "alarm"}>{accepted ? "Added" : "Skipped"}</Badge>
      <span className="min-w-0 flex-1 truncate font-medium">{result.fileName}</span>
      {result.reason ? (
        <span className="label-data shrink-0 text-xs text-muted-foreground">
          {result.reason}
        </span>
      ) : null}
      {accepted && result.trackId ? (
        <Link
          to={`/`}
          className="label-data shrink-0 text-xs underline underline-offset-4"
        >
          Library
        </Link>
      ) : null}
    </li>
  )
}

function AdminPage() {
  const [queued, setQueued] = useState<File[]>([])
  const [dragging, setDragging] = useState(false)
  const inputRef = useRef<HTMLInputElement>(null)
  const upload = useUploadTracks()

  const results = upload.data ?? []
  const accepted = results.filter((r) => r.status === "accepted").length
  const rejected = results.length - accepted

  function addFiles(list: FileList | null) {
    if (!list || list.length === 0) return
    setQueued((current) => [...current, ...Array.from(list)])
  }

  function send() {
    if (queued.length === 0) return
    upload.mutate(queued, { onSuccess: () => setQueued([]) })
  }

  return (
    <>
      <PageHeader
        eyebrow="Admin"
        title="Upload"
        actions={
          queued.length > 0 ? (
            <Button size="lg" disabled={upload.isPending} onClick={send}>
              {upload.isPending
                ? "Uploading"
                : `Upload ${queued.length} ${queued.length === 1 ? "file" : "files"}`}
            </Button>
          ) : null
        }
      />

      <div className="flex flex-col gap-6">
        <div
          onDragOver={(event) => {
            event.preventDefault()
            setDragging(true)
          }}
          onDragLeave={() => setDragging(false)}
          onDrop={(event) => {
            event.preventDefault()
            setDragging(false)
            addFiles(event.dataTransfer.files)
          }}
          className={cn(
            "flex flex-col items-center gap-4 border-[3px] border-border px-6 py-14 text-center transition-transform duration-75",
            dragging
              ? "-translate-x-[2px] -translate-y-[2px] bg-volt text-ink shadow-brut-lg"
              : "bg-card shadow-brut"
          )}
        >
          <Meter className="h-10 text-current" animate={upload.isPending} />
          <div className="flex flex-col gap-1">
            <p className="text-xl font-black uppercase tracking-tighter">
              {dragging ? "Drop to queue" : "Drag audio here"}
            </p>
            <p className="text-sm opacity-80">
              {acceptedExtensions.join(", ")} · artist and album come from each file's tags
            </p>
          </div>

          <input
            ref={inputRef}
            type="file"
            multiple
            accept={acceptedExtensions.join(",")}
            className="sr-only"
            onChange={(event) => {
              addFiles(event.target.files)
              // Reset so re-picking the same file fires change again.
              event.target.value = ""
            }}
          />
          <Button variant="outline" onClick={() => inputRef.current?.click()}>
            Choose files
          </Button>
        </div>

        {queued.length > 0 ? (
          <div className="border-[3px] border-border bg-card shadow-brut">
            <div className="flex items-center gap-3 border-b-[3px] border-border px-4 py-3">
              <span className="flex-1 font-extrabold uppercase tracking-tight">
                Queued ({queued.length})
              </span>
              <Button variant="ghost" size="sm" onClick={() => setQueued([])}>
                Clear
              </Button>
            </div>
            <ul>
              {queued.map((file, index) => (
                <li
                  key={`${file.name}-${index}`}
                  className="flex items-center gap-3 border-b-[3px] border-border px-4 py-2 last:border-b-0"
                >
                  <span className="min-w-0 flex-1 truncate text-sm">{file.name}</span>
                  <span className="label-data shrink-0 text-xs text-muted-foreground">
                    {Math.max(1, Math.round(file.size / 1024))} KB
                  </span>
                </li>
              ))}
            </ul>
          </div>
        ) : null}

        {upload.isError ? (
          <Alert variant="destructive">
            <div>
              <AlertTitle>Upload failed</AlertTitle>
              <AlertDescription>
                {upload.error instanceof ApiError
                  ? upload.error.message
                  : "The server did not answer. Try again."}
              </AlertDescription>
            </div>
          </Alert>
        ) : null}

        {results.length > 0 ? (
          <div className="border-[3px] border-border bg-card shadow-brut-lg">
            <div className="flex flex-wrap items-center gap-3 border-b-[3px] border-border px-4 py-3">
              <span className="flex-1 font-extrabold uppercase tracking-tight">Results</span>
              {accepted > 0 ? <Badge variant="go">{accepted} added</Badge> : null}
              {rejected > 0 ? <Badge variant="alarm">{rejected} skipped</Badge> : null}
            </div>
            <ul>
              {results.map((result, index) => (
                <ResultRow key={`${result.fileName}-${index}`} result={result} />
              ))}
            </ul>
          </div>
        ) : null}

        <Separator />

        <ImportSearch />
        <ImportJobs />
      </div>
    </>
  )
}

export { AdminPage }
