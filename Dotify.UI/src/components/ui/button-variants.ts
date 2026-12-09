import { cva } from "class-variance-authority"

/**
 * Lives apart from button.tsx so that file exports only a component, which is
 * what React Fast Refresh needs to hot-reload it. `LinkButton` consumes these
 * classes to style a real anchor.
 *
 * Buttons behave like physical objects: they sit on a hard offset shadow, lift
 * toward the pointer on hover, and sink into the page on press. The transform
 * and the shadow change together, or the object appears to detach from its own
 * shadow mid-press.
 */
export const buttonVariants = cva(
  [
    "group/button relative inline-flex shrink-0 items-center justify-center gap-2",
    "border-[3px] border-border font-bold uppercase tracking-wide whitespace-nowrap",
    "transition-[transform,box-shadow,background-color] duration-75 select-none outline-none",
    "shadow-brut hover:-translate-x-[2px] hover:-translate-y-[2px] hover:shadow-brut-lg",
    "active:translate-x-[2px] active:translate-y-[2px] active:shadow-brut-sm",
    "disabled:pointer-events-none disabled:opacity-40 disabled:shadow-brut-sm",
    "[&_svg]:pointer-events-none [&_svg]:shrink-0 [&_svg:not([class*='size-'])]:size-4",
  ].join(" "),
  {
    variants: {
      variant: {
        default: "bg-primary text-primary-foreground",
        secondary: "bg-secondary text-secondary-foreground",
        accent: "bg-accent text-accent-foreground",
        outline: "bg-card text-card-foreground",
        destructive: "bg-destructive text-ink",
        // Ghost is the one control without a border or shadow, for dense rows
        // where a full object per item would be noise.
        ghost:
          "border-transparent shadow-none hover:translate-x-0 hover:translate-y-0 hover:bg-muted hover:shadow-none active:translate-x-0 active:translate-y-0 active:shadow-none",
        link: "border-transparent shadow-none hover:translate-x-0 hover:translate-y-0 hover:shadow-none active:translate-x-0 active:translate-y-0 active:shadow-none underline underline-offset-4 normal-case tracking-normal font-medium",
      },
      size: {
        default: "h-11 px-5 text-sm",
        xs: "h-7 px-2 text-[0.65rem]",
        sm: "h-9 px-3 text-xs",
        lg: "h-14 px-8 text-base",
        icon: "size-11",
        "icon-xs": "size-7",
        "icon-sm": "size-9",
        "icon-lg": "size-14",
      },
    },
    defaultVariants: {
      variant: "default",
      size: "default",
    },
  }
)
