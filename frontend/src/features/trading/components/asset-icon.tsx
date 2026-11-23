import { CoinIcon } from '@/features/market/components/coin-icon'
import { cn } from '@/lib/utils'

/**
 * Asset code → local brand-art slug for the 18 SVGs under /coins (CoinGecko
 * ids). Unknown assets render CoinIcon's letter-avatar fallback.
 */
const ASSET_SLUGS: Record<string, string> = {
  AVAX: 'avalanche-2',
  BCH: 'bitcoin-cash',
  BNB: 'binancecoin',
  BTC: 'bitcoin',
  ADA: 'cardano',
  DOGE: 'dogecoin',
  LINK: 'chainlink',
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

/**
 * A coin glyph anywhere in the terminal: real brand art via CoinIcon (local
 * /coins/<slug>.svg tried first through CoinIcon's `slug` hop, then its own
 * letter-avatar fallback).
 */
export function AssetIcon({
  asset,
  className,
}: {
  asset: string
  className?: string
}) {
  const slug = ASSET_SLUGS[asset]
  return <CoinIcon src={null} symbol={asset} slug={slug} className={cn('size-4', className)} />
}
