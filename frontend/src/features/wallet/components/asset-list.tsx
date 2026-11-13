import { CircleOff, Search } from 'lucide-react'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import type { MyAssets } from '@/features/trading/api/types'
import { useFormat } from '@/lib/format'

import { AssetIcon } from './asset-icon'

/** Balances under this USD estimate are "small assets" the filter can hide. */
const SMALL_ASSET_USD = 10

type AssetRow = {
  asset: string
  available: number
  locked: number
  usd: number
}

/**
 * Coin balances: searchable rows with brand glyphs and available / in-orders /
 * value columns, plus a hide-small-assets affordance. Secondary columns drop
 * out under `md` so the table never overflows on phones.
 */
export function AssetList({
  assets,
  isLoading,
  hidden,
}: {
  assets: MyAssets | undefined
  isLoading: boolean
  /** Master balances toggle from the hero — masked rows stay in sync. */
  hidden: boolean
}) {
  const { t } = useTranslation()
  const fmt = useFormat()
  const [query, setQuery] = useState('')
  const [hideSmall, setHideSmall] = useState(false)

  const rows = useMemo<AssetRow[]>(() => {
    if (!assets) return []
    return assets.balances
      .map((b) => ({
        asset: b.assetCode,
        available: Number(b.available),
        locked: Number(b.locked),
        usd: Number(b.estimatedUsd),
      }))
      .sort((a, b) => b.usd - a.usd)
  }, [assets])

  const filtered = useMemo(() => {
    const q = query.trim().toUpperCase()
    return rows.filter((row) => {
      if (q && !row.asset.includes(q)) return false
      if (hideSmall && row.usd < SMALL_ASSET_USD) return false
      return true
    })
  }, [rows, query, hideSmall])

  return (
    <Card className="enter-up enter-delay-1">
      <CardHeader className="flex-row flex-wrap items-center justify-between gap-3">
        <div className="flex flex-col gap-1.5">
          <CardTitle>{t('wallet.assets.title')}</CardTitle>
          <CardDescription>{t('wallet.assets.description')}</CardDescription>
        </div>
        <label className="flex items-center gap-2 text-xs text-muted-foreground">
          <Checkbox checked={hideSmall} onCheckedChange={(v) => setHideSmall(v === true)} />
          {t('wallet.assets.hideSmall')}
        </label>
      </CardHeader>
      <CardContent className="flex flex-col gap-3">
        <div className="relative max-w-xs">
          <Search
            aria-hidden
            className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground"
          />
          <Input
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder={t('wallet.assets.searchPlaceholder')}
            aria-label={t('wallet.assets.search')}
            className="pl-8"
          />
        </div>

        {isLoading || !assets ? (
          <div className="flex flex-col gap-2">
            {Array.from({ length: 3 }, (_, i) => (
              <Skeleton key={i} className="skeleton-shimmer h-11 w-full" />
            ))}
          </div>
        ) : filtered.length === 0 ? (
          <div className="flex flex-col items-center gap-2 py-10 text-center">
            <CircleOff aria-hidden className="size-5 text-muted-foreground" />
            <p className="text-sm text-muted-foreground">
              {rows.length === 0 ? t('wallet.assets.empty') : t('wallet.assets.noMatch')}
            </p>
          </div>
        ) : (
          <div className="overflow-x-auto">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>{t('wallet.assets.colAsset')}</TableHead>
                  <TableHead className="text-right">{t('wallet.assets.colAvailable')}</TableHead>
                  <TableHead className="text-right md:table-cell">
                    {t('wallet.assets.colInOrders')}
                  </TableHead>
                  <TableHead className="text-right">{t('wallet.assets.colValue')}</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {filtered.map((row) => (
                  <TableRow key={row.asset} className="transition-colors hover:bg-accent/40">
                    <TableCell>
                      <span className="flex items-center gap-2.5 font-medium">
                        <AssetIcon assetCode={row.asset} />
                        {row.asset}
                      </span>
                    </TableCell>
                    <TableCell className="text-right tabular-nums">
                      {hidden ? MASKED : fmtAmount(row.available)}
                    </TableCell>
                    <TableCell className="text-right tabular-nums text-muted-foreground md:table-cell">
                      {hidden ? MASKED : fmtAmount(row.locked)}
                    </TableCell>
                    <TableCell className="text-right font-medium tabular-nums">
                      {hidden ? MASKED : fmt.price(row.usd)}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </div>
        )}
      </CardContent>
    </Card>
  )
}

const MASKED = '••••••'

/** Crypto amounts: up to 8dp, grouped, tabular. */
function fmtAmount(value: number): string {
  return new Intl.NumberFormat('en-US', { maximumFractionDigits: 8 }).format(value)
}
