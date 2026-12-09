import { Toaster as SonnerToaster } from "sonner"

/**
 * Toasts are themed by hand rather than through sonner's `theme` prop, because
 * the default skin is rounded with a soft shadow and nothing else in the app
 * is.
 *
 * Colour lives on the per-type keys and never on the shared `toast` key.
 * Sonner applies both, so a background on the base class collides with the
 * type's own: both carry `!important`, the tie breaks on stylesheet order
 * rather than on which is more specific, and the base quietly won — every
 * error toast rendered on the neutral card surface instead of alarm red.
 */
function Toaster() {
  return (
    <SonnerToaster
      position="bottom-right"
      toastOptions={{
        classNames: {
          toast:
            "!border-[3px] !border-border !rounded-none !shadow-brut-lg !font-sans",
          title: "!font-extrabold !uppercase !tracking-tight !text-sm",
          description: "!text-sm",
          actionButton:
            "!border-[3px] !border-border !rounded-none !bg-primary !text-primary-foreground !font-bold !uppercase",
          cancelButton:
            "!border-[3px] !border-border !rounded-none !bg-card !text-card-foreground !font-bold !uppercase",
          default: "!bg-card !text-card-foreground",
          error: "!bg-alarm !text-ink",
          success: "!bg-go !text-ink",
          warning: "!bg-volt !text-ink",
          info: "!bg-cyan !text-ink",
        },
      }}
    />
  )
}

export { Toaster }
