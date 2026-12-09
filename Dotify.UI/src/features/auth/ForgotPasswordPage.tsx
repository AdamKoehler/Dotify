import { useState } from "react"
import { Link } from "react-router"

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
import { useForgotPassword } from "@/features/auth/useAuth"

/**
 * The API returns 204 for every well-formed address, existing or not, so this
 * page must not imply the account was found. The confirmation copy says what
 * was done, not what exists.
 */
function ForgotPasswordPage() {
  const [email, setEmail] = useState("")
  const forgot = useForgotPassword()

  if (forgot.isSuccess) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>Check your email</CardTitle>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <Alert variant="info">
            <div>
              <AlertTitle>Link sent</AlertTitle>
              <AlertDescription>
                If {email} has an account, a reset link is on its way. The link
                works for 24 hours.
              </AlertDescription>
            </div>
          </Alert>
        </CardContent>
        <CardFooter>
          <Link to="/login" className="text-sm font-bold underline underline-offset-4">
            Back to sign in
          </Link>
        </CardFooter>
      </Card>
    )
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Reset password</CardTitle>
      </CardHeader>

      <form
        onSubmit={(event) => {
          event.preventDefault()
          forgot.mutate({ email })
        }}
      >
        <CardContent className="flex flex-col gap-4">
          <p className="text-sm text-muted-foreground">
            Enter the email on your account and we will send a reset link.
          </p>

          <div className="flex flex-col gap-2">
            <Label htmlFor="email">Email</Label>
            <Input
              id="email"
              name="email"
              type="email"
              autoComplete="email"
              autoFocus
              required
              value={email}
              onChange={(event) => setEmail(event.target.value)}
            />
          </div>
        </CardContent>

        <CardFooter className="flex-col items-stretch gap-3">
          <Button type="submit" size="lg" disabled={forgot.isPending}>
            {forgot.isPending ? "Sending" : "Send reset link"}
          </Button>
          <p className="text-center text-sm">
            <Link to="/login" className="font-bold underline underline-offset-4">
              Back to sign in
            </Link>
          </p>
        </CardFooter>
      </form>
    </Card>
  )
}

export { ForgotPasswordPage }
