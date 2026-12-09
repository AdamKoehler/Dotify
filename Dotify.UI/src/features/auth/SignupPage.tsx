import { useState } from "react"
import { Link, useNavigate } from "react-router"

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
import { useSignup } from "@/features/auth/useAuth"
import { ApiError } from "@/lib/api"

/**
 * Username is the login credential; email is required and unique and is what
 * the confirmation and reset links are sent to. A taken username and a taken
 * email both come back as 409 with distinct codes, so each is reported against
 * the field that caused it rather than as a generic banner.
 */
function SignupPage() {
  const [userName, setUserName] = useState("")
  const [email, setEmail] = useState("")
  const [password, setPassword] = useState("")
  const signup = useSignup()
  const navigate = useNavigate()

  const error = signup.error instanceof ApiError ? signup.error : null
  const takenUserName = error?.code === "username_taken"
  const takenEmail = error?.code === "email_taken"

  const userNameError = takenUserName
    ? "That username is taken."
    : error?.fieldError("UserName")
  const emailError = takenEmail
    ? "That email is already registered."
    : error?.fieldError("Email")
  const passwordError = error?.fieldError("Password")

  const bannerError =
    error && !takenUserName && !takenEmail && !error.fields ? error : null

  return (
    <Card>
      <CardHeader>
        <CardTitle>Create account</CardTitle>
      </CardHeader>

      <form
        onSubmit={(event) => {
          event.preventDefault()
          signup.mutate(
            { userName, email, password },
            { onSuccess: () => navigate("/", { replace: true }) }
          )
        }}
      >
        <CardContent className="flex flex-col gap-4">
          {bannerError ? (
            <Alert variant="destructive">
              <div>
                <AlertTitle>Could not sign up</AlertTitle>
                <AlertDescription>{bannerError.message}</AlertDescription>
              </div>
            </Alert>
          ) : null}

          <div className="flex flex-col gap-2">
            <Label htmlFor="userName">Username</Label>
            <Input
              id="userName"
              name="userName"
              autoComplete="username"
              autoFocus
              required
              aria-invalid={userNameError ? true : undefined}
              aria-describedby={userNameError ? "userName-error" : undefined}
              value={userName}
              onChange={(event) => setUserName(event.target.value)}
            />
            {userNameError ? (
              <p id="userName-error" className="text-sm font-bold text-destructive">
                {userNameError}
              </p>
            ) : (
              <p className="text-sm text-muted-foreground">
                This is what you sign in with.
              </p>
            )}
          </div>

          <div className="flex flex-col gap-2">
            <Label htmlFor="email">Email</Label>
            <Input
              id="email"
              name="email"
              type="email"
              autoComplete="email"
              required
              aria-invalid={emailError ? true : undefined}
              aria-describedby={emailError ? "email-error" : undefined}
              value={email}
              onChange={(event) => setEmail(event.target.value)}
            />
            {emailError ? (
              <p id="email-error" className="text-sm font-bold text-destructive">
                {emailError}
              </p>
            ) : (
              <p className="text-sm text-muted-foreground">
                Used for confirmation and password resets.
              </p>
            )}
          </div>

          <div className="flex flex-col gap-2">
            <Label htmlFor="password">Password</Label>
            <Input
              id="password"
              name="password"
              type="password"
              autoComplete="new-password"
              required
              aria-invalid={passwordError ? true : undefined}
              aria-describedby={passwordError ? "password-error" : undefined}
              value={password}
              onChange={(event) => setPassword(event.target.value)}
            />
            {passwordError ? (
              <p id="password-error" className="text-sm font-bold text-destructive">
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
          <Button type="submit" size="lg" disabled={signup.isPending}>
            {signup.isPending ? "Creating account" : "Create account"}
          </Button>
          <p className="text-center text-sm">
            Already have one?{" "}
            <Link to="/login" className="font-bold underline underline-offset-4">
              Sign in
            </Link>
          </p>
        </CardFooter>
      </form>
    </Card>
  )
}

export { SignupPage }
