import { createFileRoute, redirect } from '@tanstack/react-router'

/** /trade → /trade/btcusdt (default pair). */
export const Route = createFileRoute('/trade/')({
  beforeLoad: () => {
    throw redirect({ to: '/trade/$pair', params: { pair: 'btcusdt' } })
  },
})
