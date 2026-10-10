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
})

export const Route = createFileRoute('/login')({
  validateSearch: searchSchema,
  component: LoginPage,
})

function LoginPage() {
  const { redirect } = Route.useSearch()
  return (
    <div className="flex justify-center py-10">
      <LoginForm redirectTo={redirect} />
    </div>
  )
}
