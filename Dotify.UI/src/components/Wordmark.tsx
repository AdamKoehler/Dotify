import { Meter } from "@/components/Meter"
import { cn } from "@/lib/utils"

/**
 * The meter sits inside the wordmark rather than beside it, so the identity is
 * one object. The volt block behind it is the only place the hero accent is
 * used purely for identity rather than for an action.
 */
function Wordmark({ className }: { className?: string }) {
  return (
    <div className={cn("inline-flex items-center gap-2", className)}>
      <span className="flex h-9 w-9 items-center justify-center border-[3px] border-border bg-volt text-ink shadow-brut-sm">
        <Meter className="h-4" animate />
      </span>
      <span className="text-xl font-black uppercase tracking-tighter">Dotify</span>
    </div>
  )
}

export { Wordmark }
