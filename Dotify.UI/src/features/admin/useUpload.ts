import { useMutation, useQueryClient } from "@tanstack/react-query"

import { api } from "@/lib/api"

export type UploadStatus = "accepted" | "rejected"

export type UploadResultDto = {
  fileName: string
  status: UploadStatus
  reason: string | null
  trackId: string | null
}

/** Extensions the server maps to a content type; anything else it rejects. */
export const acceptedExtensions = [".mp3", ".m4a", ".aac"] as const

export function useUploadTracks() {
  const client = useQueryClient()

  return useMutation({
    mutationFn: (files: File[]) => {
      const form = new FormData()
      for (const file of files) {
        form.append("files", file, file.name)
      }

      return api<UploadResultDto[]>("/admin/tracks", { method: "POST", body: form })
    },
    onSuccess: (results) => {
      // A batch can be entirely rejected, in which case nothing changed and
      // refetching the library would be wasted work.
      if (results.some((r) => r.status === "accepted")) {
        client.invalidateQueries({ queryKey: ["albums"] })
        client.invalidateQueries({ queryKey: ["artists"] })
      }
    },
    // The page lists per-file reasons itself, and a whole-request failure gets
    // its own inline alert.
    meta: { inlineErrors: true },
  })
}
