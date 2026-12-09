import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"

import { api, ApiError, forgetCsrfToken } from "@/lib/api"

export type Me = {
  userName: string
  email: string
  isAdmin: boolean
  emailConfirmed: boolean
}

export const meQueryKey = ["auth", "me"] as const

/**
 * The session. A 401 is a valid answer meaning "signed out", not a failure, so
 * it resolves to null instead of throwing into the error toast.
 */
export function useMe() {
  return useQuery({
    queryKey: meQueryKey,
    queryFn: async () => {
      try {
        return await api<Me>("/auth/me")
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) return null
        throw error
      }
    },
    staleTime: 60_000,
    retry: false,
  })
}

export function useAuth() {
  const { data, isPending } = useMe()

  return {
    me: data ?? null,
    isLoading: isPending,
    isAuthenticated: data != null,
    isAdmin: data?.isAdmin ?? false,
  }
}

/**
 * Every identity transition invalidates the cached antiforgery token, because
 * the server binds request tokens to the authenticated principal.
 */
function useIdentityTransition() {
  const client = useQueryClient()

  return async (me: Me | null) => {
    forgetCsrfToken()
    if (me) {
      client.setQueryData(meQueryKey, me)
    } else {
      client.setQueryData(meQueryKey, null)
    }
    await client.invalidateQueries()
  }
}

export function useLogin() {
  const onTransition = useIdentityTransition()

  return useMutation({
    mutationFn: (input: { userName: string; password: string }) =>
      api<Me>("/auth/login", { method: "POST", body: input }),
    onSuccess: onTransition,
    meta: { inlineErrors: true },
  })
}

export function useSignup() {
  const onTransition = useIdentityTransition()

  return useMutation({
    mutationFn: (input: { userName: string; email: string; password: string }) =>
      api<Me>("/auth/signup", { method: "POST", body: input }),
    onSuccess: onTransition,
    meta: { inlineErrors: true },
  })
}

export function useLogout() {
  const onTransition = useIdentityTransition()

  return useMutation({
    mutationFn: () => api("/auth/logout", { method: "POST" }),
    onSuccess: () => onTransition(null),
  })
}

export function useResendConfirmation() {
  return useMutation({
    mutationFn: () => api("/auth/email/resend", { method: "POST" }),
  })
}

export function useConfirmEmail() {
  const client = useQueryClient()

  return useMutation({
    mutationFn: (input: { userId: string; token: string }) =>
      api("/auth/email/confirm", { method: "POST", body: input }),
    onSuccess: () => client.invalidateQueries({ queryKey: meQueryKey }),
    meta: { inlineErrors: true },
  })
}

export function useForgotPassword() {
  return useMutation({
    mutationFn: (input: { email: string }) =>
      api("/auth/password/forgot", { method: "POST", body: input }),
  })
}

export function useResetPassword() {
  return useMutation({
    mutationFn: (input: { userId: string; token: string; newPassword: string }) =>
      api("/auth/password/reset", { method: "POST", body: input }),
    meta: { inlineErrors: true },
  })
}

export function useChangePassword() {
  return useMutation({
    mutationFn: (input: { currentPassword: string; newPassword: string }) =>
      api("/auth/password/change", { method: "POST", body: input }),
  })
}
