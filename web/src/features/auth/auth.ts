import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiError, must } from '../../api/client'

export interface Credentials {
  email: string
  password: string
}

/** The signed-in owner, or null when signed out. */
export function useCurrentUser() {
  return useQuery({
    queryKey: ['me'],
    queryFn: async () => {
      const result = await api.GET('/api/auth/manage/info')
      if (result.response.status === 401) return null
      if (!result.response.ok) throw new ApiError(result.response.status, 'Could not check sign-in.')
      return result.data ?? null
    },
    retry: false,
  })
}

export function useSignIn() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (credentials: Credentials) => {
      const result = await api.POST('/api/auth/login', {
        params: { query: { useCookies: true } },
        body: credentials,
      })
      if (result.response.ok) return
      // Identity answers 401 for a wrong password and for a locked account (detail "LockedOut"); the rate limiter 429.
      const detail = (result.error as { detail?: string } | undefined)?.detail
      if (result.response.status === 429) throw new ApiError(429, 'Too many sign-in attempts. Wait a minute and try again.')
      if (detail === 'LockedOut') throw new ApiError(401, 'Too many wrong passwords. This account is locked for 15 minutes.')
      throw new ApiError(result.response.status, 'Email or password is incorrect.')
    },
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

export function useRegister() {
  return useMutation({
    mutationFn: async (credentials: Credentials) => {
      const result = await api.POST('/api/auth/register', { body: credentials })
      if (!result.response.ok) {
        const errors = (result.error as { errors?: Record<string, string[]> } | undefined)?.errors
        throw new ApiError(result.response.status, errors ? Object.values(errors).flat().join(' ') : 'Could not create the account.')
      }
    },
  })
}

/**
 * Deletes the account with the salon, its figures and every plan. The API asks for the password again; a wrong one
 * comes back as a field error (a value, not a throw) so the dialog can show it under the field.
 */
export function useDeleteAccount() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (password: string): Promise<string | null> => {
      const result = await api.DELETE('/api/auth/account', { body: { password } })
      if (result.response.ok) return null
      const problem = result.error as { errors?: { password?: string[] }; detail?: string } | undefined
      if (result.response.status === 400 && problem?.errors?.password) return problem.errors.password.join(' ')
      throw new ApiError(result.response.status, problem?.detail ?? 'Could not delete the account. Try again.')
    },
    onSuccess: (fieldError) => {
      if (!fieldError) queryClient.clear()
    },
  })
}

export function useSignOut() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async () => {
      await api.POST('/api/auth/logout')
    },
    onSuccess: () => queryClient.clear(),
  })
}

/** Browsers signed in to this account, this device first. */
export function useSessions() {
  return useQuery({
    queryKey: ['sessions'],
    queryFn: async () => must(await api.GET('/api/auth/sessions')),
    staleTime: 60_000,
  })
}

/** Signs one other device out; it has to sign in again on its next request. */
export function useSignOutSession() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      const result = await api.DELETE('/api/auth/sessions/{id}', { params: { path: { id } } })
      if (!result.response.ok && result.response.status !== 404) throw new ApiError(result.response.status, 'Could not sign out that device.')
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: ['sessions'] }),
  })
}

export function useSignOutOtherSessions() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async () => {
      const result = await api.POST('/api/auth/sessions/sign-out-others')
      if (!result.response.ok) throw new ApiError(result.response.status, 'Could not sign out the other devices.')
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: ['sessions'] }),
  })
}

export type PasswordFieldErrors = Partial<Record<'currentPassword' | 'newPassword', string[]>>

/**
 * Changes the password. This device stays signed in; every other device is signed out.
 * Field errors (wrong current password, a rule the new one breaks) come back as a value, not a throw, so the form
 * can put each one under its field.
 */
export function useChangePassword() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (body: { currentPassword: string; newPassword: string }): Promise<PasswordFieldErrors | null> => {
      const result = await api.POST('/api/auth/password', { body })
      if (result.response.ok) return null
      const errors = (result.error as { errors?: PasswordFieldErrors } | undefined)?.errors
      if (result.response.status === 400 && errors) return errors
      const detail = (result.error as { detail?: string } | undefined)?.detail
      throw new ApiError(result.response.status, detail ?? 'Could not change the password. Try again.')
    },
    onSuccess: (errors) => {
      if (!errors) return queryClient.invalidateQueries({ queryKey: ['sessions'] })
    },
  })
}
