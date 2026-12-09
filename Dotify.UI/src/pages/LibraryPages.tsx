import { useParams } from "react-router"

import { EmptyState } from "@/components/EmptyState"
import { PageHeader } from "@/components/PageHeader"
import { LinkButton } from "@/components/ui/link-button"
import { useAuth } from "@/features/auth/useAuth"

/**
 * Routed shells for the library. They render the real headers and the real
 * empty states now; the album grid, artist lists, and track tables land with
 * the browse API. Nothing here fetches yet, so every one of them shows the
 * genuinely-empty case, which is also what a fresh install will show.
 */

function UploadPrompt() {
  const { isAdmin } = useAuth()
  if (!isAdmin) return null

  return <LinkButton to="/admin">Upload music</LinkButton>
}

function HomePage() {
  const { me } = useAuth()

  return (
    <>
      <PageHeader
        eyebrow={me ? `Signed in as ${me.userName}` : undefined}
        title="Your library"
      />
      <EmptyState
        title="No music yet"
        body="Albums appear here once audio has been uploaded. Artist and album details are read from each file's own tags."
        action={<UploadPrompt />}
      />
    </>
  )
}

function ArtistsPage() {
  return (
    <>
      <PageHeader eyebrow="Library" title="Artists" />
      <EmptyState
        title="No artists yet"
        body="Artists are created from the tags on uploaded files, so this fills in as the library grows."
        action={<UploadPrompt />}
      />
    </>
  )
}

function ArtistDetailPage() {
  const { id } = useParams()

  return (
    <>
      <PageHeader eyebrow="Artist" title="Artist" />
      <EmptyState
        title="Nothing to show"
        body={`No albums are on file for artist ${id ?? "unknown"}.`}
      />
    </>
  )
}

function AlbumDetailPage() {
  const { id } = useParams()

  return (
    <>
      <PageHeader eyebrow="Album" title="Album" />
      <EmptyState
        title="Nothing to show"
        body={`No tracks are on file for album ${id ?? "unknown"}.`}
      />
    </>
  )
}

function SearchPage() {
  return (
    <>
      <PageHeader eyebrow="Library" title="Search" />
      <EmptyState
        title="Search is not wired up yet"
        body="Searching across artists, albums, and tracks arrives with the search endpoint."
      />
    </>
  )
}

function FavoritesPage() {
  return (
    <>
      <PageHeader eyebrow="Your collection" title="Favorites" />
      <EmptyState
        title="No favorites yet"
        body="Tracks you mark as favorites collect here."
      />
    </>
  )
}

function PlaylistsPage() {
  return (
    <>
      <PageHeader eyebrow="Your collection" title="Playlists" />
      <EmptyState
        title="No playlists yet"
        body="Playlists you build collect here."
      />
    </>
  )
}

function PlaylistDetailPage() {
  const { id } = useParams()

  return (
    <>
      <PageHeader eyebrow="Playlist" title="Playlist" />
      <EmptyState
        title="Nothing to show"
        body={`No tracks are on file for playlist ${id ?? "unknown"}.`}
      />
    </>
  )
}

function AdminPage() {
  return (
    <>
      <PageHeader eyebrow="Admin" title="Upload" />
      <EmptyState
        title="Uploading is not available yet"
        body="Drag-and-drop upload with per-file results arrives with the upload pipeline. Admin is granted by the server's seeder, never through the app."
      />
    </>
  )
}

function NotFoundPage() {
  return (
    <>
      <PageHeader eyebrow="404" title="No such page" />
      <EmptyState
        title="That address does not exist"
        body="Check the link, or head back to your library."
        action={<LinkButton to="/">Back to library</LinkButton>}
      />
    </>
  )
}

export {
  AdminPage,
  AlbumDetailPage,
  ArtistDetailPage,
  ArtistsPage,
  FavoritesPage,
  HomePage,
  NotFoundPage,
  PlaylistDetailPage,
  PlaylistsPage,
  SearchPage,
}
