import { useTranslation } from 'react-i18next'

import type { CoinDetail } from '@/lib/api/types'
import { useFormat } from '@/lib/format'

export function CoinStats({ coin }: { coin: CoinDetail }) {
  const { t } = useTranslation()
  const { price, compactCurrency, compactNumber, date } = useFormat()
  const symbol = coin.symbol.toUpperCase()
  const rows: { label: string; value: string }[] = [
    { label: t('market.coinStats.marketCap'), value: compactCurrency(coin.marketCap) },
    { label: t('market.coinStats.volume24h'), value: compactCurrency(coin.volume24h) },
    { label: t('market.coinStats.high24h'), value: price(coin.high24h) },
    { label: t('market.coinStats.low24h'), value: price(coin.low24h) },
    {
      label: t('market.coinStats.circulatingSupply'),
      value: `${compactNumber(coin.circulatingSupply)} ${symbol}`,
    },
    {
      label: t('market.coinStats.totalSupply'),
      value: `${compactNumber(coin.totalSupply)} ${symbol}`,
    },
    {
      label: t('market.coinStats.maxSupply'),
      value: coin.maxSupply == null ? '∞' : `${compactNumber(coin.maxSupply)} ${symbol}`,
    },
    {
      label: t('market.coinStats.ath'),
      value: coin.ath == null ? '—' : `${price(coin.ath)} · ${date(coin.athDate)}`,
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
