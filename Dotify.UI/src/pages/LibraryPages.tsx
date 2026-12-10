import { useParams } from "react-router"

import { EmptyState } from "@/components/EmptyState"
import { PageHeader } from "@/components/PageHeader"
import { LinkButton } from "@/components/ui/link-button"

/**
 * Routed shells for the parts of the app that later issues fill. They render
 * the real headers and the real empty states now, so the shape of each page is
 * settled before its data arrives.
 *
 * Home, albums, and artists have moved to their own files now that they render
 * real data.
 */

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
      <EmptyState title="No playlists yet" body="Playlists you build collect here." />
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
        body="The API accepts uploads already; the drag-and-drop screen for them is still to come. Admin is granted by the server's seeder, never through the app."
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
  FavoritesPage,
  NotFoundPage,
  PlaylistDetailPage,
  PlaylistsPage,
  SearchPage,
}
