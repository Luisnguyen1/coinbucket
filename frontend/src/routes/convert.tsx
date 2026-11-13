import { createFileRoute, redirect } from '@tanstack/react-router'

import { ConvertPage } from '@/features/convert/components/convert-page'

export const Route = createFileRoute('/convert')({
  // Protected route: bounce anonymous users to login and come back afterwards.
  beforeLoad: ({ context, location }) => {
    if (!context.isAuthenticated()) {
      throw redirect({ to: '/login', search: { redirect: location.href } })
    }
  },
  component: ConvertPage,
})
