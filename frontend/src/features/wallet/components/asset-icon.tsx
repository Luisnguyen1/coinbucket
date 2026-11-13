import { useState } from 'react'

import { cn } from '@/lib/utils'

/**
 * Asset code → local brand art slug (public/coins/<slug>.svg, the same set the
 * market feature uses). Unknown codes fall back to a letter avatar.
 */
const ASSET_SLUGS: Record<string, string> = {
  AVAX: 'avalanche-2',
  BNB: 'binancecoin',
  BCH: 'bitcoin-cash',
  BTC: 'bitcoin',
  ADA: 'cardano',
  LINK: 'chainlink',
  DOGE: 'dogecoin',
  ETH: 'ethereum',
  LTC: 'litecoin',
  NEAR: 'near',
  DOT: 'polkadot',
  XRP: 'ripple',
  SOL: 'solana',
  XLM: 'stellar',
  USDT: 'tether',
  TON: 'toncoin',
  TRX: 'tron',
  USDC: 'usd-coin',
}

type AssetIconProps = {
  assetCode: string
  className?: string
}

/** Coin brand logo with a quiet letter-avatar fallback (real brand art everywhere). */
export function AssetIcon({ assetCode, className }: AssetIconProps) {
  const [failed, setFailed] = useState(false)
  const slug = ASSET_SLUGS[assetCode.toUpperCase()]

  if (!slug || failed) {
    return (
      <span
        aria-hidden
        className={cn(
          'inline-flex size-6 shrink-0 items-center justify-center rounded-full bg-muted text-[10px] font-semibold text-muted-foreground',
          className,
        )}
      >
        {assetCode.slice(0, 3).toUpperCase()}
      </span>
    )
  }

  return (
    <img
      src={`/coins/${slug}.svg`}
      alt=""
      loading="lazy"
      decoding="async"
      draggable={false}
      onError={() => setFailed(true)}
      className={cn('size-6 shrink-0 rounded-full ring-1 ring-foreground/10', className)}
    />
  )
}
