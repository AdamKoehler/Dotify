import { Link, useParams } from "react-router"

import { EmptyState } from "@/components/EmptyState"
import { PageHeader } from "@/components/PageHeader"
import { Skeleton } from "@/components/ui/skeleton"
import { LinkButton } from "@/components/ui/link-button"
import { AlbumCover } from "@/features/library/AlbumCover"
import { LicenseNotice } from "@/features/library/LicenseNotice"
import { formatDuration, useAlbum, type TrackDto } from "@/features/library/useLibrary"
import { ApiError } from "@/lib/api"

/**
 * One row per track. The number column is fixed-width and tabular so the titles
 * line up regardless of how many tracks the album has, and an untracked file
 * shows a dash rather than collapsing the column.
 *
 * A row earns a credit line exactly when its own artist differs from the
 * album's, which is the netlabel-compilation case: the importer files a
 * compilation under its label while each track keeps its performer. Repeating
 * the album artist on every row of a single-artist release would be noise.
 */
function TrackRow({ track, albumArtistName }: { track: TrackDto; albumArtistName: string }) {
  const guest = track.artistName !== albumArtistName

  return (
    <li className="flex items-baseline gap-4 border-b-[3px] border-border px-4 py-3 last:border-b-0">
      <span className="label-data w-8 shrink-0 text-xs text-muted-foreground">
        {track.trackNumber === null ? "--" : String(track.trackNumber).padStart(2, "0")}
      </span>
      <span className="min-w-0 flex-1">
        <span className="block truncate font-medium">{track.title}</span>
        {guest ? (
          <Link
            to={`/artists/${track.artistId}`}
            className="block truncate text-xs text-muted-foreground underline underline-offset-4"
          >
            {track.artistName}
          </Link>
        ) : null}
      </span>
      <span className="label-data shrink-0 text-xs text-muted-foreground">
        {formatDuration(track.durationSeconds)}
      </span>
    </li>
  )
}

function AlbumDetailPage() {
  const { id } = useParams()
  const { data: album, isPending, error } = useAlbum(id)

  if (isPending) {
    return (
      <>
        <PageHeader eyebrow="Album" title="Loading" />
        <div className="flex flex-col gap-8 md:flex-row">
          <Skeleton className="aspect-square w-full md:w-64" />
          <Skeleton className="h-64 flex-1" />
        </div>
      </>
    )
  }

  if (error) {
    const missing = error instanceof ApiError && error.status === 404

    return (
      <>
        <PageHeader eyebrow="Album" title={missing ? "Not found" : "Error"} />
        <EmptyState
          title={missing ? "No such album" : "Could not load this album"}
          body={
            missing
              ? "This album is not in the library. It may have been removed."
              : "The server did not answer. Refresh to try again."
          }
          action={<LinkButton to="/">Back to library</LinkButton>}
        />
      </>
    )
  }

  const totalSeconds = album.tracks.reduce((sum, t) => sum + t.durationSeconds, 0)

  return (
    <>
      <PageHeader
        eyebrow={
          <>
            <Link to={`/artists/${album.artistId}`} className="underline underline-offset-4">
              {album.artistName}
            </Link>
          </>
        }
        title={album.title}
      />

      <div className="flex flex-col gap-8 md:flex-row md:items-start">
        <AlbumCover
          coverUrl={album.coverUrl}
          title={album.title}
          className="w-full shadow-brut-lg md:w-64 md:shrink-0"
        />

        <div className="min-w-0 flex-1">
          <div className="mb-4 flex flex-wrap items-center gap-3">
            {album.year !== null ? (
              <span className="label-data text-xs text-muted-foreground">{album.year}</span>
            ) : null}
            <span className="label-data text-xs text-muted-foreground">
              {album.tracks.length} {album.tracks.length === 1 ? "track" : "tracks"}
            </span>
            {totalSeconds > 0 ? (
              <span className="label-data text-xs text-muted-foreground">
                {formatDuration(totalSeconds)}
              </span>
            ) : null}
          </div>

          {album.tracks.length === 0 ? (
            <EmptyState
              title="No tracks"
              body="This album has no tracks on file."
            />
          ) : (
            <ol className="border-[3px] border-border bg-card shadow-brut-lg">
              {album.tracks.map((track) => (
                <TrackRow
                  key={track.id}
                  track={track}
                  albumArtistName={album.artistName}
                />
              ))}
            </ol>
          )}

          <LicenseNotice album={album} className="mt-6" />
        </div>
      </div>
    </>
  )
}

export { AlbumDetailPage }
