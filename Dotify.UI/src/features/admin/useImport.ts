import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"

import { api } from "@/lib/api"

export type ImportSearchResultDto = {
  identifier: string
  title: string
  creator: string | null
  year: number | null
  /** Null when the deed URL is absent or is not one we recognize. */
  license: string | null
  licenseUrl: string | null
  detailsUrl: string
  alreadyImported: boolean
}

export type ImportSearchResponseDto = {
  items: ImportSearchResultDto[]
  totalFound: number
}

export type ImportJobStatus = "Queued" | "Running" | "Completed" | "Failed"

export type ImportJobFileDto = {
  fileName: string
  status: string
  reason: string | null
  trackId: string | null
}

export type ImportJobDto = {
  id: string
  sourceName: string
  itemIdentifier: string
  itemTitle: string
  status: ImportJobStatus
  totalFiles: number
  completedFiles: number
  error: string | null
  queuedAt: string
  startedAt: string | null
  finishedAt: string | null
  files: ImportJobFileDto[]
}

/**
 * Submitted rather than typed-through: the catalog API is keyless and
 * donation-funded, and a request per keystroke is exactly what it asks callers
 * not to do.
 */
export function useImportSearch(query: string | null) {
  return useQuery({
    queryKey: ["import", "search", query],
    meta: { inlineErrors: true },
    queryFn: () =>
      api<ImportSearchResponseDto>(
        `/admin/import/search?q=${encodeURIComponent(query ?? "")}`
      ),
    enabled: query !== null,
  })
}

/**
 * Polled only while something is unfinished. A settled list is static, so
 * polling it would add server load for no new information.
 */
export function useImportJobs() {
  return useQuery({
    queryKey: ["import", "jobs"],
    meta: { inlineErrors: true },
    queryFn: () => api<ImportJobDto[]>("/admin/import/jobs"),
    refetchInterval: (query) =>
      query.state.data?.some((j) => j.status === "Queued" || j.status === "Running")
        ? 2000
        : false,
  })
}

export function useQueueImport() {
  const client = useQueryClient()

  return useMutation({
    mutationFn: (identifier: string) =>
      api<ImportJobDto>("/admin/import/jobs", { method: "POST", body: { identifier } }),
    onSuccess: () => {
      // The search list carries alreadyImported, so it is stale the moment a
      // job is queued.
      client.invalidateQueries({ queryKey: ["import", "jobs"] })
      client.invalidateQueries({ queryKey: ["import", "search"] })
    },
    meta: { inlineErrors: true },
  })
}

/** Refetched when a job finishes, because that is when the library changed. */
export function useRefreshLibraryOnImport() {
  const client = useQueryClient()

  return () => {
    client.invalidateQueries({ queryKey: ["albums"] })
    client.invalidateQueries({ queryKey: ["artists"] })
  }
}
