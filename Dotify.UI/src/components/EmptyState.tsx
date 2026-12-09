import { Meter } from "@/components/Meter"

/**
 * An empty screen is an invitation to act, so every use passes an action when
 * one exists. The meter stands in for artwork rather than an illustration,
 * which keeps the one motif doing the work.
 */
function EmptyState({
  title,
  body,
  action,
}: {
  title: string
  body: string
  action?: React.ReactNode
}) {
  return (
    <div className="mx-auto flex max-w-xl flex-col items-center gap-4 border-[3px] border-border bg-card px-6 py-16 text-center shadow-brut-lg">
      <Meter className="h-10 text-muted-foreground" />
      <div className="flex flex-col gap-1">
        <h2 className="text-xl font-black uppercase tracking-tighter">{title}</h2>
        <p className="max-w-prose text-sm text-muted-foreground">{body}</p>
      </div>
      {action}
    </div>
  )
}

export { EmptyState }
