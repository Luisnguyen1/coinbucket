import { createFileRoute, redirect } from '@tanstack/react-router'

/** /trade → /trade/BTCUSDT (default pair; wire symbols are uppercase). */
export const Route = createFileRoute('/trade/')({
  beforeLoad: () => {
    throw redirect({ to: '/trade/$pair', params: { pair: 'BTCUSDT' } })
  },
})
