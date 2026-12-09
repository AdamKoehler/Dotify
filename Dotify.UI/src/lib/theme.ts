import { useSyncExternalStore } from "react"

export type Theme = "light" | "dark"

const STORAGE_KEY = "dotify-theme"

function readStoredTheme(): Theme {
  const stored = localStorage.getItem(STORAGE_KEY)
  if (stored === "light" || stored === "dark") return stored

  return window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light"
}

let current: Theme = "light"
const listeners = new Set<() => void>()

function emit() {
  for (const listener of listeners) listener()
}

export function applyTheme(theme: Theme): void {
  current = theme
  document.documentElement.classList.toggle("dark", theme === "dark")
  localStorage.setItem(STORAGE_KEY, theme)
  emit()
}

export function initTheme(): void {
  applyTheme(readStoredTheme())
}

/**
 * One store rather than per-component state: the shell renders a toggle in the
 * desktop sidebar and another in the mobile bar, and with local state each kept
 * its own copy — toggling one then crossing the md breakpoint showed the other
 * still displaying the previous icon and aria-label.
 */
export function useTheme(): [Theme, (theme: Theme) => void] {
  const theme = useSyncExternalStore(
    (listener) => {
      listeners.add(listener)
      return () => listeners.delete(listener)
    },
    () => current,
    () => "light" as Theme
  )

  return [theme, applyTheme]
}
