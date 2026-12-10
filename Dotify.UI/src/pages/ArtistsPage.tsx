import { Link } from "react-router"

import { EmptyState } from "@/components/EmptyState"
import { PageHeader } from "@/components/PageHeader"
import { LinkButton } from "@/components/ui/link-button"
import { Skeleton } from "@/components/ui/skeleton"
import { useAuth } from "@/features/auth/useAuth"
import { useArtists, type ArtistSummaryDto } from "@/features/library/useLibrary"

function UploadPrompt() {
  const { isAdmin } = useAuth()
  if (!isAdmin) return null

  return <LinkButton to="/admin">Upload music</LinkButton>
}

function ArtistRow({ artist }: { artist: ArtistSummaryDto }) {
  return (
    <Link
      to={`/artists/${artist.id}`}
      className="flex items-baseline gap-4 border-[3px] border-border bg-card px-4 py-3 shadow-brut transition-transform duration-75 hover:-translate-x-[2px] hover:-translate-y-[2px] hover:shadow-brut-lg active:translate-x-[2px] active:translate-y-[2px] active:shadow-brut-sm"
    >
      <span className="min-w-0 flex-1 truncate font-extrabold uppercase tracking-tight">
        {artist.name}
      </span>
      <span className="label-data shrink-0 text-xs text-muted-foreground">
        {artist.albumCount} {artist.albumCount === 1 ? "album" : "albums"}
      </span>
    </Link>
  )
}

function ArtistsPage() {
  const { data: artists, isPending, isError } = useArtists()

  return (
    <>
      <PageHeader
        eyebrow={artists && artists.length > 0 ? `${artists.length} in the library` : undefined}
        title="Artists"
      />

      {isPending ? (
        <div className="flex flex-col gap-3">
          {Array.from({ length: 6 }, (_, index) => (
            <Skeleton key={index} className="h-12 w-full" />
          ))}
        </div>
      ) : null}

      {isError ? (
        <EmptyState
          title="Could not load artists"
          body="The server did not answer. Refresh to try again."
        />
      ) : null}

      {artists && artists.length === 0 ? (
        <EmptyState
          title="No artists yet"
          body="Artists are created from the tags on uploaded files, so this fills in as the library grows."
          action={<UploadPrompt />}
        />
      ) : null}

      {artists && artists.length > 0 ? (
        <div className="flex flex-col gap-3">
          {artists.map((artist) => (
            <ArtistRow key={artist.id} artist={artist} />
          ))}
        </div>
      ) : null}
    </>
  )
}

export { ArtistsPage }
