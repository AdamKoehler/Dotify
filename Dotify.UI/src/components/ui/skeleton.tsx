import { cn } from "@/lib/utils"

/**
 * Loading is a flat bordered block, not a shimmer. A soft pulsing gradient
 * would be the one place the system admits a blur, so instead the block steps
 * between two opacities.
 */
function Skeleton({ className, ...props }: React.ComponentProps<"div">) {
  return (
    <div
      data-slot="skeleton"
      className={cn(
        "animate-pulse border-[3px] border-border bg-muted",
        className
      )}
      {...props}
    />
  )
}

export { Skeleton }
