import { createFileRoute } from '@tanstack/react-router'

import { RegisterForm } from '@/features/auth/components/register-form'

export const Route = createFileRoute('/register')({
  component: RegisterPage,
})

function RegisterPage() {
  return (
    <div className="flex justify-center py-10">
      <RegisterForm />
    </div>
  )
}
