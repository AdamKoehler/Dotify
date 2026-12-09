import { cva, type VariantProps } from "class-variance-authority"

import { cn } from "@/lib/utils"

/**
 * Badges are stamps. The slight rotation is deliberate and only applied by the
 * `stamp` prop, so metadata that wants to read as applied-after-the-fact can,
 * while inline status badges stay square to the grid.
 */
const badgeVariants = cva(
  "inline-flex items-center gap-1 border-[3px] border-border px-2 py-0.5 text-[0.65rem] font-bold uppercase tracking-wider",
  {
    variants: {
      variant: {
        default: "bg-volt text-ink",
        cyan: "bg-cyan text-ink",
        punch: "bg-punch text-ink",
        alarm: "bg-alarm text-ink",
        go: "bg-go text-ink",
        outline: "bg-card text-card-foreground",
      },
      stamp: {
        true: "-rotate-3 shadow-brut-sm",
        false: "",
      },
    },
    defaultVariants: { variant: "default", stamp: false },
  }
)

function Badge({
  className,
  variant,
  stamp,
  ...props
}: React.ComponentProps<"span"> & VariantProps<typeof badgeVariants>) {
  return (
    <span
      data-slot="badge"
      className={cn(badgeVariants({ variant, stamp, className }))}
      {...props}
    />
  )
}

export { Badge }
