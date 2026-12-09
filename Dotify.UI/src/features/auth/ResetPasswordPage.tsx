import { useState } from "react"
import { Link, useNavigate, useSearchParams } from "react-router"

import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Button } from "@/components/ui/button"
import {
  Card,
  CardContent,
  CardFooter,
  CardHeader,
  CardTitle,
} from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { useResetPassword } from "@/features/auth/useAuth"
import { ApiError } from "@/lib/api"

/**
 * Target of the emailed reset link. The page reads `userId` and `token` from
 * the query string and posts them, which is why the API endpoint is anonymous:
 * the link is often opened in a different browser from the one that asked.
 *
 * A reset does not sign the user in, so success sends them to login.
 */
function ResetPasswordPage() {
  const [params] = useSearchParams()
  const [newPassword, setNewPassword] = useState("")
  const reset = useResetPassword()
  const navigate = useNavigate()

  const userId = params.get("userId") ?? ""
  const token = params.get("token") ?? ""
  const linkIncomplete = !userId || !token

  const error = reset.error instanceof ApiError ? reset.error : null
  const badToken = error?.code === "invalid_token"
  const passwordError = error?.fieldError("NewPassword")

  if (linkIncomplete) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>Link incomplete</CardTitle>
        </CardHeader>
        <CardContent>
          <Alert variant="destructive">
            <div>
              <AlertTitle>Something is missing</AlertTitle>
              <AlertDescription>
                This reset link is missing part of its address. Request a new one.
              </AlertDescription>
            </div>
          </Alert>
        </CardContent>
        <CardFooter>
          <Button onClick={() => navigate("/forgot-password")}>
            Request a new link
          </Button>
        </CardFooter>
      </Card>
    )
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Choose a new password</CardTitle>
      </CardHeader>

      <form
        onSubmit={(event) => {
          event.preventDefault()
          reset.mutate(
            { userId, token, newPassword },
            { onSuccess: () => navigate("/login", { replace: true }) }
          )
        }}
      >
        <CardContent className="flex flex-col gap-4">
          {badToken ? (
            <Alert variant="destructive">
              <div>
                <AlertTitle>Link no longer valid</AlertTitle>
                <AlertDescription>
                  Reset links expire after 24 hours and work only once. Request a
                  new one.
                </AlertDescription>
              </div>
            </Alert>
          ) : null}

          <div className="flex flex-col gap-2">
            <Label htmlFor="newPassword">New password</Label>
            <Input
              id="newPassword"
              name="newPassword"
              type="password"
              autoComplete="new-password"
              autoFocus
              required
              aria-invalid={passwordError ? true : undefined}
              aria-describedby={passwordError ? "newPassword-error" : undefined}
              value={newPassword}
              onChange={(event) => setNewPassword(event.target.value)}
            />
            {passwordError ? (
              <p id="newPassword-error" className="text-sm font-bold text-destructive">
                {passwordError}
              </p>
            ) : (
              <p className="text-sm text-muted-foreground">
                At least 8 characters, with a number, a symbol, and mixed case.
              </p>
            )}
          </div>
        </CardContent>

        <CardFooter className="flex-col items-stretch gap-3">
          <Button type="submit" size="lg" disabled={reset.isPending}>
            {reset.isPending ? "Saving" : "Save password"}
          </Button>
          {badToken ? (
            <p className="text-center text-sm">
              <Link
                to="/forgot-password"
                className="font-bold underline underline-offset-4"
              >
                Request a new link
              </Link>
            </p>
          ) : null}
        </CardFooter>
      </form>
    </Card>
  )
}

export { ResetPasswordPage }
