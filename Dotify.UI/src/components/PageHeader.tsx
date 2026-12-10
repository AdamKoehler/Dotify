import { cn } from "@/lib/utils"

/**
 * The eyebrow carries the section a page belongs to, which is information the
 * sidebar also shows but which a deep-linked page otherwise loses.
 */
function PageHeader({
  eyebrow,
  title,
  actions,
  className,
}: {
  // ReactNode rather than string: an album's eyebrow is a link to its artist.
  eyebrow?: React.ReactNode
  title: string
  actions?: React.ReactNode
  className?: string
}) {
  return (
    <header className={cn("mb-8 flex flex-wrap items-end gap-4", className)}>
      <div className="flex min-w-0 flex-col gap-1">
        {eyebrow ? (
          <p className="label-data text-[0.65rem] text-muted-foreground">{eyebrow}</p>
        ) : null}
        <h1 className="text-4xl font-black uppercase tracking-tighter md:text-5xl">
          {title}
        </h1>
      </div>
      {actions ? <div className="ml-auto flex items-center gap-2">{actions}</div> : null}
    </header>
  )
}

export { PageHeader }
