import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'

import { LoginForm } from '@/features/auth/components/login-form'

export const loginSearchSchema = z.object({
  // Only allow in-app paths to avoid open redirects.
  redirect: z
    .string()
    .refine((v) => v.startsWith('/') && !v.startsWith('//'))
    .optional()
    .catch(undefined),
  // Set after a password reset so the user gets told to sign in again.
  // The router JSON-parses search values, so `?reset=1` arrives as a number.
  reset: z
    .union([z.literal(1), z.literal('1')])
    .transform(() => 1)
    .optional()
    .catch(undefined),
})

export const Route = createFileRoute('/login')({
  validateSearch: loginSearchSchema,
  component: LoginPage,
})

function LoginPage() {
  const { redirect, reset } = Route.useSearch()
  return (
    <div className="flex flex-col items-center gap-4 py-10">
      {reset !== undefined && (
        <p role="status" className="w-full max-w-sm rounded-md bg-up/10 px-4 py-3 text-sm text-up">
          Your password has been reset. Please log in with your new password.
        </p>
      )}
      <LoginForm redirectTo={redirect} />
    </div>
  )
}
