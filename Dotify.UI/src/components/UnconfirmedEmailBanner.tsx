import { useState } from "react"
import { toast } from "sonner"

import { Button } from "@/components/ui/button"
import { useAuth, useResendConfirmation } from "@/features/auth/useAuth"

/**
 * An unconfirmed user is fully signed in — the API deliberately allows it — so
 * this is a nudge, not a wall. It is dismissible for the session because
 * blocking the app on a mail round trip would be worse than the unconfirmed
 * state itself.
 */
function UnconfirmedEmailBanner() {
  const { me } = useAuth()
  const [dismissed, setDismissed] = useState(false)
  const resend = useResendConfirmation()

  if (!me || me.emailConfirmed || dismissed) return null

  return (
    <div className="flex flex-wrap items-center gap-3 border-b-[3px] border-border bg-volt px-4 py-2 text-ink">
      <span className="text-sm font-bold uppercase tracking-wide">
        Confirm your email
      </span>
      <span className="text-sm">
        We sent a link to {me.email}.
      </span>
      <div className="ml-auto flex items-center gap-2">
        <Button
          variant="outline"
          size="sm"
          disabled={resend.isPending}
          onClick={() =>
            resend.mutate(undefined, {
              onSuccess: () => toast.success("Confirmation link sent"),
            })
          }
        >
          {resend.isPending ? "Sending" : "Resend"}
        </Button>
        <Button variant="ghost" size="sm" onClick={() => setDismissed(true)}>
          Dismiss
        </Button>
      </div>
    </div>
  )
}

export { UnconfirmedEmailBanner }
