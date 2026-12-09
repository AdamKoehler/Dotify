import { Link, type LinkProps } from "react-router"
import type { VariantProps } from "class-variance-authority"

import { buttonVariants } from "@/components/ui/button-variants"
import { cn } from "@/lib/utils"

/**
 * A navigation action that looks like a button.
 *
 * These primitives are built on base-ui, which composes through a `render`
 * prop rather than Radix's `asChild`, so rather than bend the Button we style a
 * real anchor. That is the correct element for navigation anyway: it gets
 * middle-click, open-in-new-tab, and the right screen-reader role for free.
 */
function LinkButton({
  className,
  variant,
  size,
  ...props
}: LinkProps & VariantProps<typeof buttonVariants>) {
  return (
    <Link
      data-slot="link-button"
      className={cn(buttonVariants({ variant, size, className }))}
      {...props}
    />
  )
}

export { LinkButton }
