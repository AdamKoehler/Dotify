import { createBrowserRouter } from "react-router"

import { AppShell } from "@/components/AppShell"
import { RequireAdmin, RequireAuth } from "@/components/RequireAuth"
import { AuthLayout } from "@/features/auth/AuthLayout"
import { ConfirmEmailPage } from "@/features/auth/ConfirmEmailPage"
import { ForgotPasswordPage } from "@/features/auth/ForgotPasswordPage"
import { LoginPage } from "@/features/auth/LoginPage"
import { ResetPasswordPage } from "@/features/auth/ResetPasswordPage"
import { SignupPage } from "@/features/auth/SignupPage"
import { AdminPage } from "@/pages/AdminPage"
import { AlbumDetailPage } from "@/pages/AlbumDetailPage"
import { ArtistDetailPage } from "@/pages/ArtistDetailPage"
import { ArtistsPage } from "@/pages/ArtistsPage"
import { HomePage } from "@/pages/HomePage"
import {
  FavoritesPage,
  NotFoundPage,
  PlaylistDetailPage,
  PlaylistsPage,
  SearchPage,
} from "@/pages/LibraryPages"
import { StyleguidePage } from "@/pages/StyleguidePage"

/**
 * Three groups:
 *
 *  - signed-out pages under AuthLayout
 *  - /confirm-email and /reset-password, which sit outside both layouts because
 *    they are opened from an email, often in a browser with no session at all
 *  - everything else behind RequireAuth inside the app shell
 */
export const router = createBrowserRouter([
  {
    element: <AuthLayout />,
    children: [
      { path: "/login", element: <LoginPage /> },
      { path: "/signup", element: <SignupPage /> },
      { path: "/forgot-password", element: <ForgotPasswordPage /> },
      { path: "/reset-password", element: <ResetPasswordPage /> },
      { path: "/confirm-email", element: <ConfirmEmailPage /> },
    ],
  },
  {
    element: <RequireAuth />,
    children: [
      {
        element: <AppShell />,
        children: [
          { path: "/", element: <HomePage /> },
          { path: "/albums/:id", element: <AlbumDetailPage /> },
          { path: "/artists", element: <ArtistsPage /> },
          { path: "/artists/:id", element: <ArtistDetailPage /> },
          { path: "/search", element: <SearchPage /> },
          { path: "/favorites", element: <FavoritesPage /> },
          { path: "/playlists", element: <PlaylistsPage /> },
          { path: "/playlists/:id", element: <PlaylistDetailPage /> },
          { path: "/styleguide", element: <StyleguidePage /> },
          {
            element: <RequireAdmin />,
            children: [{ path: "/admin", element: <AdminPage /> }],
          },
          { path: "*", element: <NotFoundPage /> },
        ],
      },
    ],
  },
])
