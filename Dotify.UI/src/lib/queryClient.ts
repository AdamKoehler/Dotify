import { QueryClient, QueryCache, MutationCache } from "@tanstack/react-query"
import { toast } from "sonner"

import { ApiError } from "./api"

declare module "@tanstack/react-query" {
  interface Register {
    mutationMeta: { inlineErrors?: boolean }
    queryMeta: { inlineErrors?: boolean }
  }
}

/**
 * Two things never toast:
 *
 *  - 401, because an expired or missing session is handled by redirecting to
 *    /login, and a toast on top of that reads as an error the user caused
 *  - anything flagged `inlineErrors`, because the form or page already renders
 *    the failure next to the control that caused it, and showing both means
 *    the same sentence appears twice on screen
 */
function shouldReport(error: unknown, inlineErrors: boolean | undefined): boolean {
  if (inlineErrors) return false
  if (error instanceof ApiError && error.status === 401) return false
  return true
}

function messageFor(error: unknown): string {
  return error instanceof ApiError ? error.message : "Something went wrong."
}

export const queryClient = new QueryClient({
  queryCache: new QueryCache({
    onError: (error, query) => {
      if (shouldReport(error, query.meta?.inlineErrors)) {
        toast.error(messageFor(error))
      }
    },
  }),
  mutationCache: new MutationCache({
    onError: (error, _variables, _context, mutation) => {
      if (shouldReport(error, mutation.meta?.inlineErrors)) {
        toast.error(messageFor(error))
      }
    },
  }),
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      retry: (failureCount, error) => {
        // Retrying a 4xx just repeats a rejected request. Only transient
        // failures are worth a second attempt.
        if (error instanceof ApiError && error.status < 500) return false
        return failureCount < 2
      },
    },
  },
})
