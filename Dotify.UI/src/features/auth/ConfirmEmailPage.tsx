import { useEffect, useRef } from "react"
import { useSearchParams } from "react-router"

import { Meter } from "@/components/Meter"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { LinkButton } from "@/components/ui/link-button"
import {
  Card,
  CardContent,
  CardFooter,
  CardHeader,
  CardTitle,
} from "@/components/ui/card"
import { useConfirmEmail } from "@/features/auth/useAuth"
import { ApiError } from "@/lib/api"

/**
 * Target of the emailed confirmation link. Confirmation needs no input, so the
 * page posts on arrival rather than asking the user to press a button to do the
 * thing they already clicked a link to do.
 *
 * The ref guard matters: React 19 StrictMode double-invokes effects in
 * development, and the token is single-use, so firing twice would confirm and
 * then report the second attempt as an invalid token.
 */
function ConfirmEmailPage() {
  const [params] = useSearchParams()
  const confirm = useConfirmEmail()
  const attempted = useRef(false)

  const userId = params.get("userId") ?? ""
  const token = params.get("token") ?? ""
  const linkIncomplete = !userId || !token

  useEffect(() => {
    if (linkIncomplete || attempted.current) return
    attempted.current = true
    confirm.mutate({ userId, token })
  }, [confirm, linkIncomplete, token, userId])

  const failed =
    linkIncomplete ||
    (confirm.isError && confirm.error instanceof ApiError)

  if (confirm.isSuccess) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>Email confirmed</CardTitle>
        </CardHeader>
        <CardContent>
          <Alert variant="success">
            <div>
              <AlertTitle>All set</AlertTitle>
              <AlertDescription>
                Your email address is confirmed.
              </AlertDescription>
            </div>
          </Alert>
        </CardContent>
        <CardFooter>
          <LinkButton to="/">Go to your library</LinkButton>
        </CardFooter>
      </Card>
    )
  }

  if (failed) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>Link no longer valid</CardTitle>
        </CardHeader>
        <CardContent>
          <Alert variant="destructive">
            <div>
              <AlertTitle>Could not confirm</AlertTitle>
              <AlertDescription>
                Confirmation links expire after 24 hours and work only once. Sign
                in and request a fresh one from the banner.
              </AlertDescription>
            </div>
          </Alert>
        </CardContent>
        <CardFooter>
          <LinkButton to="/login">Sign in</LinkButton>
        </CardFooter>
      </Card>
    )
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Confirming</CardTitle>
      </CardHeader>
      <CardContent className="flex items-center gap-3">
        <Meter className="h-6 text-foreground" animate />
        <p className="text-sm text-muted-foreground">Checking your link.</p>
      </CardContent>
    </Card>
  )
}

export { ConfirmEmailPage }
