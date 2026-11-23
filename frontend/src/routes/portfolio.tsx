import { createFileRoute, redirect } from '@tanstack/react-router'

import { PortfolioPage } from '@/features/portfolio/components/portfolio-page'

export const Route = createFileRoute('/portfolio')({
  // Protected route: bounce anonymous users to login and come back afterwards.
  beforeLoad: ({ context, location }) => {
    if (!context.isAuthenticated()) {
      throw redirect({ to: '/login', search: { redirect: location.href } })
    }
  },
  component: PortfolioPage,
})
