import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'

import { LoginForm } from '@/features/auth/components/login-form'

const searchSchema = z.object({
  // Only allow in-app paths to avoid open redirects.
  redirect: z
    .string()
    .refine((v) => v.startsWith('/') && !v.startsWith('//'))
    .optional()
    .catch(undefined),
  // Set after a password reset so the user gets told to sign in again.
  reset: z.string().optional().catch(undefined),
})

export const Route = createFileRoute('/login')({
  validateSearch: searchSchema,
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
