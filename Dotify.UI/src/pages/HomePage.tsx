import { EmptyState } from "@/components/EmptyState"
import { PageHeader } from "@/components/PageHeader"
import { LinkButton } from "@/components/ui/link-button"
import { AlbumGrid, AlbumGridSkeleton } from "@/features/library/AlbumGrid"
import { useAuth } from "@/features/auth/useAuth"
import { useAlbums } from "@/features/library/useLibrary"

function UploadPrompt() {
  const { isAdmin } = useAuth()
  if (!isAdmin) return null

  return <LinkButton to="/admin">Upload music</LinkButton>
}

function HomePage() {
  const { data: albums, isPending, isError } = useAlbums()

  return (
    <>
      <PageHeader
        eyebrow={
          albums && albums.length > 0
            ? `${albums.length} ${albums.length === 1 ? "album" : "albums"}`
            : undefined
        }
        title="Your library"
      />

      {isPending ? <AlbumGridSkeleton /> : null}

      {isError ? (
        <EmptyState
          title="Could not load your library"
          body="The server did not answer. Refresh to try again."
        />
      ) : null}

      {albums && albums.length === 0 ? (
        <EmptyState
          title="No music yet"
          body="Albums appear here once audio has been uploaded. Artist and album details are read from each file's own tags."
          action={<UploadPrompt />}
        />
      ) : null}

      {albums && albums.length > 0 ? <AlbumGrid albums={albums} /> : null}
    </>
  )
}

export { HomePage }
