import type { CoinDetail } from '@/lib/api/types'
import { formatCompactNumber, formatCompactUsd, formatDate, formatUsd } from '@/lib/format'

export function CoinStats({ coin }: { coin: CoinDetail }) {
  const symbol = coin.symbol.toUpperCase()
  const rows: { label: string; value: string }[] = [
    { label: 'Market cap', value: formatCompactUsd(coin.marketCapUsd) },
    { label: 'Volume (24h)', value: formatCompactUsd(coin.volume24hUsd) },
    { label: '24h high', value: formatUsd(coin.high24hUsd) },
    { label: '24h low', value: formatUsd(coin.low24hUsd) },
    {
      label: 'Circulating supply',
      value: `${formatCompactNumber(coin.circulatingSupply)} ${symbol}`,
    },
    { label: 'Total supply', value: `${formatCompactNumber(coin.totalSupply)} ${symbol}` },
    {
      label: 'Max supply',
      value: coin.maxSupply == null ? '∞' : `${formatCompactNumber(coin.maxSupply)} ${symbol}`,
    },
    {
      label: 'All-time high',
      value: coin.athUsd == null ? '—' : `${formatUsd(coin.athUsd)} · ${formatDate(coin.athDate)}`,
    },
  ]

  return (
    <dl className="grid grid-cols-1 gap-x-6 sm:grid-cols-2">
      {rows.map((row) => (
        <div key={row.label} className="flex items-center justify-between border-b py-2.5 text-sm">
          <dt className="text-muted-foreground">{row.label}</dt>
          <dd className="font-medium tabular-nums">{row.value}</dd>
        </div>
      ))}
    </dl>
  )
}
