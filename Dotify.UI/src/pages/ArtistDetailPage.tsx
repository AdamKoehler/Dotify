import { useParams } from "react-router"

import { EmptyState } from "@/components/EmptyState"
import { PageHeader } from "@/components/PageHeader"
import { LinkButton } from "@/components/ui/link-button"
import { AlbumGrid, AlbumGridSkeleton } from "@/features/library/AlbumGrid"
import { useArtist } from "@/features/library/useLibrary"
import { ApiError } from "@/lib/api"

function ArtistDetailPage() {
  const { id } = useParams()
  const { data: artist, isPending, error } = useArtist(id)

  if (isPending) {
    return (
      <>
        <PageHeader eyebrow="Artist" title="Loading" />
        <AlbumGridSkeleton count={4} />
      </>
    )
  }

  if (error) {
    const missing = error instanceof ApiError && error.status === 404

    return (
      <>
        <PageHeader eyebrow="Artist" title={missing ? "Not found" : "Error"} />
        <EmptyState
          title={missing ? "No such artist" : "Could not load this artist"}
          body={
            missing
              ? "This artist is not in the library. They may have been removed."
              : "The server did not answer. Refresh to try again."
          }
          action={<LinkButton to="/artists">Back to artists</LinkButton>}
        />
      </>
    )
  }

  return (
    <>
      <PageHeader
        eyebrow={`${artist.albums.length} ${artist.albums.length === 1 ? "album" : "albums"}`}
        title={artist.name}
      />

      {artist.albums.length === 0 ? (
        <EmptyState
          title="No albums"
          body={`Nothing by ${artist.name} is on file.`}
        />
      ) : (
        // The artist's name is already the page title, so repeating it on every
        // card would be noise.
        <AlbumGrid albums={artist.albums} showArtist={false} />
      )}
    </>
  )
}

export { ArtistDetailPage }
