import { createFileRoute } from '@tanstack/react-router'

import { AlertsPage } from '@/features/alerts/components/alerts-page'

export const Route = createFileRoute('/account/alerts')({
  component: AlertsPage,
})
