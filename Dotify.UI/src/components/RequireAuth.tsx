import { Navigate, Outlet, useLocation } from "react-router"

import { Meter } from "@/components/Meter"
import { useAuth } from "@/features/auth/useAuth"

function SessionLoading() {
  return (
    <div className="flex min-h-dvh items-center justify-center bg-background">
      <Meter className="h-10 text-foreground" animate />
      <span className="sr-only">Checking your session</span>
    </div>
  )
}

/**
 * Gate for everything behind a session. The attempted path is carried in
 * location state so login can return the user where they were headed rather
 * than dumping them on the home page.
 */
function RequireAuth() {
  const { isAuthenticated, isLoading } = useAuth()
  const location = useLocation()

  if (isLoading) return <SessionLoading />

  if (!isAuthenticated) {
    return <Navigate to="/login" state={{ from: location.pathname }} replace />
  }

  return <Outlet />
}

/**
 * Admin is granted only by the seeder, never by an API path, so this is a UI
 * convenience on top of the server's own authorization — not the enforcement.
 */
function RequireAdmin() {
  const { isAdmin, isLoading } = useAuth()

  if (isLoading) return <SessionLoading />
  if (!isAdmin) return <Navigate to="/" replace />

  return <Outlet />
}

export { RequireAuth, RequireAdmin }
