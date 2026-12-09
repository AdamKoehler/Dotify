import { cn } from "@/lib/utils"

/**
 * Inputs are inset rather than raised — they read as a slot cut into the page,
 * which is the opposite of the button's lifted object.
 */
function Input({ className, type, ...props }: React.ComponentProps<"input">) {
  return (
    <input
      type={type}
      data-slot="input"
      className={cn(
        "flex h-11 w-full border-[3px] border-border bg-card px-3 py-2 text-base",
        "text-foreground placeholder:text-muted-foreground",
        "inset-shadow-brut transition-shadow outline-none",
        "focus-visible:outline-3 focus-visible:outline-offset-2 focus-visible:outline-accent",
        "disabled:cursor-not-allowed disabled:opacity-40",
        "aria-invalid:border-destructive",
        "file:border-0 file:bg-transparent file:text-sm file:font-bold file:uppercase",
        className
      )}
      {...props}
    />
  )
}

export { Input }
