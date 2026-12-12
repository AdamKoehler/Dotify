import { useQuery } from "@tanstack/react-query"

import { api } from "@/lib/api"

export type TrackDto = {
  id: string
  title: string
  albumId: string
  albumTitle: string
  artistId: string
  artistName: string
  trackNumber: number | null
  durationSeconds: number
}

export type AlbumSummaryDto = {
  id: string
  title: string
  artistId: string
  artistName: string
  year: number | null
  coverUrl: string | null
  /** Display identifier, e.g. "CC BY-NC-SA 4.0". Null on hand-uploaded audio. */
  license: string | null
  licenseUrl: string | null
  attribution: string | null
  sourceUrl: string | null
}

export type AlbumDetailDto = AlbumSummaryDto & { tracks: TrackDto[] }

export type ArtistSummaryDto = {
  id: string
  name: string
  albumCount: number
}

export type ArtistDetailDto = {
  id: string
  name: string
  albums: AlbumSummaryDto[]
}

export function useAlbums() {
  return useQuery({
    queryKey: ["albums"],
    meta: { inlineErrors: true },
    queryFn: () => api<AlbumSummaryDto[]>("/albums"),
  })
}

export function useAlbum(id: string | undefined) {
  return useQuery({
    queryKey: ["albums", id],
    meta: { inlineErrors: true },
    queryFn: () => api<AlbumDetailDto>(`/albums/${id}`),
    enabled: Boolean(id),
  })
}

export function useArtists() {
  return useQuery({
    queryKey: ["artists"],
    meta: { inlineErrors: true },
    queryFn: () => api<ArtistSummaryDto[]>("/artists"),
  })
}

export function useArtist(id: string | undefined) {
  return useQuery({
    queryKey: ["artists", id],
    meta: { inlineErrors: true },
    queryFn: () => api<ArtistDetailDto>(`/artists/${id}`),
    enabled: Boolean(id),
  })
}

/** Durations render as m:ss; the API counts whole seconds. */
export function formatDuration(totalSeconds: number): string {
  if (!Number.isFinite(totalSeconds) || totalSeconds < 0) return "--:--"

  const minutes = Math.floor(totalSeconds / 60)
  const seconds = Math.floor(totalSeconds % 60)

  return `${minutes}:${seconds.toString().padStart(2, "0")}`
}
