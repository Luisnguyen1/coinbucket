import { createFileRoute } from '@tanstack/react-router'

import { TradingTerminal } from '@/features/trading/components/trading-terminal'
import { tradingQueries } from '@/features/trading/api/trading-api'

/**
 * Trading terminal. `$pair` is the URL-safe pair symbol (e.g. "btcusdt");
 * unknown symbols render an in-terminal notice once the pair list resolves.
 */
export const Route = createFileRoute('/trade/$pair')({
  loader: ({ context, params }) => {
    // Fire-and-forget prefetches: the pair list gates the whole screen, the
    // ticker warms the stats strip. Neither blocks navigation.
    void context.queryClient.prefetchQuery(tradingQueries.pairs())
    void context.queryClient.prefetchQuery(tradingQueries.ticker(params.pair))
  },
  component: TradePage,
})

function TradePage() {
  // Route params are lowercased symbols by convention; normalize defensively.
  const pair = Route.useParams().pair.toLowerCase()
  return <TradingTerminal pairSymbol={pair} />
}
