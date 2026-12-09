import { Outlet } from "react-router"

import { Wordmark } from "@/components/Wordmark"

/**
 * Signed-out pages get no sidebar and no player strip — there is nothing to
 * navigate to yet, and a disabled shell around a login form is noise.
 */
function AuthLayout() {
  return (
    <div className="flex min-h-dvh flex-col items-center justify-center gap-8 bg-background p-4">
      <Wordmark />
      <div className="w-full max-w-md">
        <Outlet />
      </div>
    </div>
  )
}

export { AuthLayout }
