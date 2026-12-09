import { useState } from "react"
import { Link, useLocation, useNavigate } from "react-router"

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
import { useLogin } from "@/features/auth/useAuth"
import { ApiError } from "@/lib/api"

type LocationState = { from?: string }

/**
 * A locked account and bad credentials are different situations and get
 * different copy, which is the whole reason the API returns 423 `account_locked`
 * separately from 401 `invalid_credentials`. Branching on the code rather than
 * the message is what keeps that working if the prose changes.
 */
function errorFor(error: unknown): { title: string; body: string } | null {
  if (!(error instanceof ApiError)) return null

  switch (error.code) {
    case "account_locked":
      return {
        title: "Account locked",
        body: "Too many failed attempts. Wait 15 minutes, or reset your password to unlock it now.",
      }
    case "invalid_credentials":
      return {
        title: "Incorrect sign-in",
        body: "That username and password do not match.",
      }
    case "rate_limited":
      return {
        title: "Too many attempts",
        body: "You have tried too many times in a row. Wait a minute and try again.",
      }
    case "invalid_input":
      return { title: "Missing details", body: "Enter both a username and a password." }
    default:
      return { title: "Could not sign in", body: error.message }
  }
}

function LoginPage() {
  const [userName, setUserName] = useState("")
  const [password, setPassword] = useState("")
  const login = useLogin()
  const navigate = useNavigate()
  const location = useLocation()

  const problem = errorFor(login.error)
  const returnTo = (location.state as LocationState | null)?.from ?? "/"

  return (
    <Card>
      <CardHeader>
        <CardTitle>Sign in</CardTitle>
      </CardHeader>

      <form
        onSubmit={(event) => {
          event.preventDefault()
          login.mutate(
            { userName, password },
            { onSuccess: () => navigate(returnTo, { replace: true }) }
          )
        }}
      >
        <CardContent className="flex flex-col gap-4">
          {problem ? (
            <Alert variant="destructive">
              <div>
                <AlertTitle>{problem.title}</AlertTitle>
                <AlertDescription>{problem.body}</AlertDescription>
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
              value={userName}
              onChange={(event) => setUserName(event.target.value)}
            />
          </div>

          <div className="flex flex-col gap-2">
            <Label htmlFor="password">Password</Label>
            <Input
              id="password"
              name="password"
              type="password"
              autoComplete="current-password"
              required
              value={password}
              onChange={(event) => setPassword(event.target.value)}
            />
          </div>

          <Link
            to="/forgot-password"
            className="self-start text-sm underline underline-offset-4"
          >
            Forgot your password?
          </Link>
        </CardContent>

        <CardFooter className="flex-col items-stretch gap-3">
          <Button type="submit" size="lg" disabled={login.isPending}>
            {login.isPending ? "Signing in" : "Sign in"}
          </Button>
          <p className="text-center text-sm">
            No account?{" "}
            <Link to="/signup" className="font-bold underline underline-offset-4">
              Sign up
            </Link>
          </p>
        </CardFooter>
      </form>
    </Card>
  )
}

export { LoginPage }
