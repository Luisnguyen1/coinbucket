import { createFileRoute } from '@tanstack/react-router'

import { TradingTerminal } from '@/features/trading/components/trading-terminal'
import { tradingQueries } from '@/features/trading/api/trading-api'

/**
 * Trading terminal. `$pair` is the pair symbol; wire symbols are UPPERCASE
 * ("BTCUSDT" — PublicPairDto.symbol), so normalize the URL param toUpperCase.
 * Unknown symbols render an in-terminal notice once the pair list resolves.
 */
export const Route = createFileRoute('/trade/$pair')({
  loader: ({ context, params }) => {
    // Fire-and-forget prefetches: the pair list gates the whole screen, the
    // ticker warms the stats strip. Neither blocks navigation. The canonical
    // (uppercase) symbol keeps the prefetch key identical to the component's.
    const symbol = params.pair.toUpperCase()
    void context.queryClient.prefetchQuery(tradingQueries.pairs())
    void context.queryClient.prefetchQuery(tradingQueries.ticker(symbol))
  },
  component: TradePage,
})

function TradePage() {
  // Normalize defensively: REST paths case-fold server-side, but cache keys and
  // hub `pair` fields use the canonical uppercase symbol.
  const pair = Route.useParams().pair.toUpperCase()
  return <TradingTerminal pairSymbol={pair} />
}
