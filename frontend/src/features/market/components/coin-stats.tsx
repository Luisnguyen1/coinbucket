import { useTranslation } from 'react-i18next'

import type { CoinDetail } from '@/lib/api/types'
import { useFormat } from '@/lib/format'

type StatRow = {
  label: string
  value: string
  /** Optional muted second line for long values (e.g. a date under the ATH). */
  sub?: string
}

/**
 * Key statistics as a quiet evidence list: muted label on the left, one tabular
 * number on the right. Rows keep a fixed 36px rhythm and never truncate an amount —
 * a clipped "86.800,00 U…" is worse than a tight font.
 */
export function CoinStats({ coin }: { coin: CoinDetail }) {
  const { t } = useTranslation()
  const { price, compactCurrency, compactNumber, date } = useFormat()
  const symbol = coin.symbol.toUpperCase()

  const rows: StatRow[] = [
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
      value: coin.ath == null ? t('common.noData') : price(coin.ath),
      sub: coin.ath == null ? undefined : date(coin.athDate),
    },
  ]

  return (
    <dl className="divide-y">
      {rows.map((row) => (
        <div
          key={row.label}
          className="flex min-h-9 items-center justify-between gap-4 py-1.5"
        >
          <dt className="text-xs text-muted-foreground">{row.label}</dt>
          <dd className="flex items-baseline gap-2 text-right text-sm font-medium tabular-nums">
            <span className="whitespace-nowrap">{row.value}</span>
            {row.sub && (
              <span className="text-[11px] font-normal text-muted-foreground">{row.sub}</span>
            )}
          </dd>
        </div>
      ))}
    </dl>
  )
}
