import { useState } from "react"

import { EmptyState } from "@/components/EmptyState"
import { Meter } from "@/components/Meter"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import {
  useImportSearch,
  useQueueImport,
  type ImportSearchResultDto,
} from "@/features/admin/useImport"
import { ApiError } from "@/lib/api"

/**
 * The server answers with a stable code in the ProblemDetails extensions, so
 * this branches on the code rather than parsing the prose in detail.
 */
function queueFailureMessage(error: unknown): string {
  if (!(error instanceof ApiError)) {
    return "The server did not answer. Try again."
  }

  switch (error.code) {
    case "import_already_queued":
      return "Already queued from this catalog."
    case "not_found":
      return "No longer available from the catalog."
    case "import_source_unavailable":
      return "archive.org is unreachable. Try again shortly."
    case "invalid_input":
      return error.message
    default:
      return error.message
  }
}

function ResultRow({
  item,
  onQueue,
  queueing,
  failure,
}: {
  item: ImportSearchResultDto
  onQueue: (identifier: string) => void
  queueing: boolean
  failure: string | null
}) {
  return (
    <li className="flex flex-wrap items-center gap-3 border-b-[3px] border-border px-4 py-3 last:border-b-0">
      <div className="min-w-0 flex-1">
        <p className="truncate font-medium">{item.title}</p>
        <p className="label-data mt-0.5 truncate text-[0.65rem] text-muted-foreground">
          {item.creator ?? "Unknown creator"}
          {item.year !== null ? ` · ${item.year}` : ""}
          {` · `}
          <a
            href={item.detailsUrl}
            target="_blank"
            rel="noreferrer"
            className="underline underline-offset-4"
          >
            {item.identifier}
          </a>
        </p>
        {failure ? (
          <p className="mt-1 text-xs font-medium text-destructive">{failure}</p>
        ) : null}
      </div>

      {item.license ? (
        <Badge variant="go">{item.license}</Badge>
      ) : item.licenseUrl ? (
        <a href={item.licenseUrl} target="_blank" rel="noreferrer">
          <Badge variant="alarm">Unrecognized license</Badge>
        </a>
      ) : (
        // Much of the collection carries no licenseurl. Saying so is the point:
        // the admin decides knowingly rather than the app inventing a license.
        <Badge variant="alarm">No license metadata</Badge>
      )}

      {item.alreadyImported ? (
        <Badge>In library</Badge>
      ) : (
        <Button
          size="sm"
          disabled={queueing}
          onClick={() => onQueue(item.identifier)}
        >
          {queueing ? "Queueing" : "Import"}
        </Button>
      )}
    </li>
  )
}

/**
 * Curated picking rather than bulk ingest. Partly product judgement, since an
 * admin choosing releases is the useful product, and partly the R2 free tier:
 * 10 GB holds roughly 20 to 80 netlabel releases.
 */
function ImportSearch() {
  const [draft, setDraft] = useState("")
  const [query, setQuery] = useState<string | null>(null)
  const [pending, setPending] = useState<string | null>(null)
  const [failures, setFailures] = useState<Record<string, string>>({})

  const search = useImportSearch(query)
  const queue = useQueueImport()

  function onQueue(identifier: string) {
    setPending(identifier)
    setFailures((current) => {
      const next = { ...current }
      delete next[identifier]
      return next
    })

    queue.mutate(identifier, {
      onError: (error) =>
        setFailures((current) => ({
          ...current,
          [identifier]: queueFailureMessage(error),
        })),
      onSettled: () => setPending(null),
    })
  }

  return (
    <section className="flex flex-col gap-4">
      <h2 className="text-xl font-black uppercase tracking-tighter">Import from archive.org</h2>

      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(event) => {
          event.preventDefault()
          setQuery(draft.trim())
        }}
      >
        <div className="flex min-w-60 flex-1 flex-col gap-1.5">
          <Label htmlFor="import-search">Search the netlabels collection</Label>
          <Input
            id="import-search"
            value={draft}
            placeholder="Label, artist, or release"
            onChange={(event) => setDraft(event.target.value)}
          />
        </div>
        <Button type="submit" size="lg" disabled={search.isFetching}>
          {search.isFetching ? "Searching" : "Search"}
        </Button>
      </form>

      {query === null ? (
        <p className="text-sm text-muted-foreground">
          Leave the box empty to browse the whole collection.
        </p>
      ) : null}

      {search.isFetching ? (
        <div className="flex items-center gap-3 border-[3px] border-border bg-card px-4 py-6 shadow-brut">
          <Meter className="h-6 text-muted-foreground" animate />
          <span className="text-sm text-muted-foreground">Asking archive.org</span>
        </div>
      ) : null}

      {search.isError && !search.isFetching ? (
        <Alert variant="destructive">
          <div>
            <AlertTitle>Search failed</AlertTitle>
            <AlertDescription>
              {search.error instanceof ApiError &&
              search.error.code === "import_source_unavailable"
                ? "archive.org is unreachable. Try again shortly."
                : "The server did not answer. Try again."}
            </AlertDescription>
          </div>
        </Alert>
      ) : null}

      {search.data && !search.isFetching ? (
        search.data.items.length === 0 ? (
          <EmptyState
            title="No releases"
            body="Nothing in the collection matched that. Try a label or artist name."
          />
        ) : (
          <div className="border-[3px] border-border bg-card shadow-brut-lg">
            <div className="flex flex-wrap items-center gap-3 border-b-[3px] border-border px-4 py-3">
              <span className="flex-1 font-extrabold uppercase tracking-tight">Releases</span>
              <span className="label-data text-xs text-muted-foreground">
                {search.data.items.length} of {search.data.totalFound.toLocaleString()}
              </span>
            </div>
            <ul>
              {search.data.items.map((item) => (
                <ResultRow
                  key={item.identifier}
                  item={item}
                  onQueue={onQueue}
                  queueing={pending === item.identifier}
                  failure={failures[item.identifier] ?? null}
                />
              ))}
            </ul>
          </div>
        )
      ) : null}
    </section>
  )
}

export { ImportSearch }
