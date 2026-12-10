import { Meter } from "@/components/Meter"
import { cn } from "@/lib/utils"

/**
 * The meter sits inside the wordmark rather than beside it, so the identity is
 * one object. The volt block behind it is the only place the hero accent is
 * used purely for identity rather than for an action.
 *
 * Deliberately static. A permanently bouncing logo spends the motion budget on
 * decoration, and at 16px the animation's low frames read as a row of dots
 * rather than a meter. Movement is reserved for the states where it means
 * something: loading now, playback later.
 */
function Wordmark({ className }: { className?: string }) {
  return (
    <div className={cn("inline-flex items-center gap-2", className)}>
      <span className="flex h-9 w-9 items-center justify-center border-[3px] border-border bg-volt text-ink shadow-brut-sm">
        <Meter className="h-4" />
      </span>
      <span className="text-xl font-black uppercase tracking-tighter">Dotify</span>
    </div>
  )
}

export { Wordmark }
