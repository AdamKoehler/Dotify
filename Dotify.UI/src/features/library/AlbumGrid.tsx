import { Link } from "react-router"

import { Skeleton } from "@/components/ui/skeleton"
import { AlbumCover } from "@/features/library/AlbumCover"
import type { AlbumSummaryDto } from "@/features/library/useLibrary"

/**
 * The album card is the repeated unit of the whole library, so it carries the
 * press physics the buttons use: the whole card is the target, and it lifts
 * toward the pointer rather than tinting.
 */
function AlbumCard({ album, showArtist = true }: { album: AlbumSummaryDto; showArtist?: boolean }) {
  return (
    <Link
      to={`/albums/${album.id}`}
      className="group flex flex-col gap-2 border-[3px] border-border bg-card p-2 shadow-brut transition-transform duration-75 hover:-translate-x-[2px] hover:-translate-y-[2px] hover:shadow-brut-lg active:translate-x-[2px] active:translate-y-[2px] active:shadow-brut-sm"
    >
      <AlbumCover coverUrl={album.coverUrl} title={album.title} />
      <div className="flex min-w-0 flex-col">
        <span className="truncate text-sm font-extrabold uppercase tracking-tight">
          {album.title}
        </span>
        {showArtist ? (
          <span className="truncate text-sm text-muted-foreground">{album.artistName}</span>
        ) : null}
        {album.year !== null ? (
          <span className="label-data text-[0.65rem] text-muted-foreground">{album.year}</span>
        ) : null}
      </div>
    </Link>
  )
}

function AlbumGrid({
  albums,
  showArtist = true,
}: {
  albums: AlbumSummaryDto[]
  showArtist?: boolean
}) {
  return (
    <div className="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-4 xl:grid-cols-5">
      {albums.map((album) => (
        <AlbumCard key={album.id} album={album} showArtist={showArtist} />
      ))}
    </div>
  )
}

function AlbumGridSkeleton({ count = 10 }: { count?: number }) {
  return (
    <div className="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-4 xl:grid-cols-5">
      {Array.from({ length: count }, (_, index) => (
        <div key={index} className="flex flex-col gap-2 border-[3px] border-border bg-card p-2">
          <Skeleton className="aspect-square w-full" />
          <Skeleton className="h-4 w-3/4" />
          <Skeleton className="h-4 w-1/2" />
        </div>
      ))}
    </div>
  )
}

export { AlbumCard, AlbumGrid, AlbumGridSkeleton }
