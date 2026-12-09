import { cn } from "@/lib/utils"

/**
 * The signature motif: a stepped level meter.
 *
 * It appears as the wordmark glyph, the active-nav marker, and the loading
 * state, so one idea carries the identity instead of several competing ones.
 * Animating it is opt-in because a permanently bouncing meter in the nav would
 * compete with whatever the page is actually showing.
 */
function Meter({
  animate = false,
  className,
  ...props
}: React.ComponentProps<"span"> & { animate?: boolean }) {
  return (
    <span
      aria-hidden="true"
      data-animate={animate}
      className={cn("meter", className)}
      {...props}
    >
      <i />
      <i />
      <i />
      <i />
    </span>
  )
}

export { Meter }
