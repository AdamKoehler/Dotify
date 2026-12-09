import { useState } from "react"
import { NavLink, Outlet, useNavigate } from "react-router"
import { Heart, Home, ListMusic, Moon, Search, Sun, Upload, Users } from "lucide-react"

import { Meter } from "@/components/Meter"
import { UnconfirmedEmailBanner } from "@/components/UnconfirmedEmailBanner"
import { Wordmark } from "@/components/Wordmark"
import { Button } from "@/components/ui/button"
import { useAuth, useLogout } from "@/features/auth/useAuth"
import { useTheme } from "@/lib/theme"
import { cn } from "@/lib/utils"

type NavItem = {
  to: string
  label: string
  icon: React.ComponentType<{ className?: string }>
  adminOnly?: boolean
}

const navItems: NavItem[] = [
  { to: "/", label: "Home", icon: Home },
  { to: "/artists", label: "Artists", icon: Users },
  { to: "/search", label: "Search", icon: Search },
  { to: "/favorites", label: "Favorites", icon: Heart },
  { to: "/playlists", label: "Playlists", icon: ListMusic },
  { to: "/admin", label: "Upload", icon: Upload, adminOnly: true },
]

function ThemeToggle() {
  const [theme, setTheme] = useTheme()
  const next = theme === "dark" ? "light" : "dark"

  return (
    <Button
      variant="outline"
      size="icon-sm"
      aria-label={`Switch to ${next} mode`}
      onClick={() => setTheme(next)}
    >
      {theme === "dark" ? <Sun /> : <Moon />}
    </Button>
  )
}

function SidebarNav({ onNavigate }: { onNavigate?: () => void }) {
  const { isAdmin } = useAuth()

  return (
    <nav className="flex flex-col gap-2">
      {navItems
        .filter((item) => !item.adminOnly || isAdmin)
        .map(({ to, label, icon: Icon }) => (
          <NavLink
            key={to}
            to={to}
            end={to === "/"}
            onClick={onNavigate}
            className={({ isActive }) =>
              cn(
                "group flex items-center gap-3 border-[3px] border-transparent px-3 py-2",
                "text-sm font-bold uppercase tracking-wide transition-transform duration-75",
                isActive
                  ? "border-border bg-volt text-ink shadow-brut"
                  : "hover:-translate-x-[2px] hover:-translate-y-[2px] hover:border-border hover:bg-muted hover:shadow-brut-sm"
              )
            }
          >
            {({ isActive }) => (
              <>
                <Icon className="size-4" />
                <span className="flex-1">{label}</span>
                {/* The active marker is the signature motif, so position in the
                    nav is indicated by the same object that marks playback. */}
                {isActive ? <Meter className="h-3" /> : null}
              </>
            )}
          </NavLink>
        ))}
    </nav>
  )
}

function AccountBlock() {
  const { me } = useAuth()
  const logout = useLogout()
  const navigate = useNavigate()

  if (!me) return null

  return (
    <div className="border-[3px] border-border bg-card p-3">
      <p className="truncate text-sm font-extrabold uppercase tracking-tight">
        {me.userName}
      </p>
      <p className="label-data truncate text-[0.65rem] text-muted-foreground">
        {me.isAdmin ? "Admin" : "Listener"}
      </p>
      <Button
        variant="outline"
        size="sm"
        className="mt-3 w-full"
        disabled={logout.isPending}
        onClick={() =>
          logout.mutate(undefined, { onSuccess: () => navigate("/login") })
        }
      >
        Sign out
      </Button>
    </div>
  )
}

/**
 * Layout: a hard-bordered sidebar, the page outlet, and a reserved strip at the
 * bottom for the player bar that #16 fills. The strip exists now so every page
 * is laid out against the height it will actually have, instead of every page
 * shifting when the player lands.
 */
function AppShell() {
  const [mobileNavOpen, setMobileNavOpen] = useState(false)

  return (
    <div className="flex min-h-dvh flex-col bg-background">
      <UnconfirmedEmailBanner />

      <div className="flex flex-1 overflow-hidden">
        {/* Desktop sidebar */}
        <aside className="hidden w-60 shrink-0 flex-col justify-between gap-6 border-r-[3px] border-border bg-sidebar p-4 md:flex">
          <div className="flex flex-col gap-6">
            <Wordmark />
            <SidebarNav />
          </div>
          <div className="flex flex-col gap-3">
            <ThemeToggle />
            <AccountBlock />
          </div>
        </aside>

        <div className="flex min-w-0 flex-1 flex-col">
          {/* Mobile bar */}
          <div className="flex items-center gap-3 border-b-[3px] border-border bg-sidebar px-4 py-3 md:hidden">
            <Button
              variant="outline"
              size="icon-sm"
              aria-label="Toggle navigation"
              aria-expanded={mobileNavOpen}
              onClick={() => setMobileNavOpen((open) => !open)}
            >
              <span aria-hidden="true" className="text-base leading-none">
                {mobileNavOpen ? "✕" : "☰"}
              </span>
            </Button>
            <Wordmark />
            <div className="ml-auto">
              <ThemeToggle />
            </div>
          </div>

          {mobileNavOpen ? (
            <div className="flex flex-col gap-3 border-b-[3px] border-border bg-sidebar p-4 md:hidden">
              <SidebarNav onNavigate={() => setMobileNavOpen(false)} />
              <AccountBlock />
            </div>
          ) : null}

          <main className="flex-1 overflow-y-auto p-4 md:p-8">
            <Outlet />
          </main>
        </div>
      </div>

      {/* Reserved for #16. Labelled rather than blank so it does not read as a
          rendering bug during Phase 2. */}
      <div
        data-slot="player-bar-slot"
        className="flex h-16 shrink-0 items-center gap-3 border-t-[3px] border-border bg-card px-4"
      >
        <Meter className="h-5 text-muted-foreground" />
        <span className="label-data text-[0.65rem] text-muted-foreground">
          Player arrives in phase 3
        </span>
      </div>
    </div>
  )
}

export { AppShell }
