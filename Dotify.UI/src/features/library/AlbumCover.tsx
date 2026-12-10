import { useState } from "react"

import { Meter } from "@/components/Meter"
import { cn } from "@/lib/utils"

/**
 * Cover art with a fallback that is not an error state.
 *
 * Two reasons the image may not arrive: the album has no embedded art, or the
 * cover route does not exist yet (#15 adds it, and #11 already emits the URL).
 * Both land on the same placeholder, so this page does not need to know which,
 * and a broken file later behaves the same way.
 *
 * `pixelated` is applied so dropping in pixel art later needs no change here.
 */
function AlbumCover({
  coverUrl,
  title,
  className,
}: {
  coverUrl: string | null
  title: string
  className?: string
}) {
  const [failed, setFailed] = useState(false)
  const showArt = coverUrl !== null && !failed

  return (
    <div
      className={cn(
        "relative aspect-square overflow-hidden border-[3px] border-border bg-muted",
        className
      )}
    >
      {showArt ? (
        <img
          src={coverUrl}
          alt=""
          loading="lazy"
          onError={() => setFailed(true)}
          className="pixelated h-full w-full object-cover"
        />
      ) : (
        <div className="flex h-full w-full items-center justify-center">
          <Meter className="h-1/3 text-muted-foreground" />
          <span className="sr-only">No cover art for {title}</span>
        </div>
      )}
    </div>
  )
}

export { AlbumCover }
