/**
 * SEO head helpers for TanStack Router (`head: () => seoMeta({ ... })` on route files).
 *
 * Meta entries follow the router's head contract: `{ title }` becomes `<title>`,
 * every other entry is spread as attributes onto a `<meta>` tag. When several
 * matched routes emit the same `name`/`property`, the deepest (most specific)
 * route wins — so `__root.tsx` carries the defaults and each route overrides.
 *
 * All copy is Vietnamese by design: VI is the default experience and the primary
 * SEO market (see PRODUCT.md); crawlers see `index.html`'s static VI defaults
 * before hydration.
 */

export const SITE_NAME = 'CoinBucket'

/**
 * TODO(seo): no production origin is committed yet. Leave empty (keeps og:image
 * relative — some scrapers resolve it against the page URL) and set it once the
 * domain is final; also update public/sitemap.xml + robots.txt at the same time.
 */
export const SITE_URL = ''

/** Default share image (1200×630) served from public/. See docs/seo.md for the PNG TODO. */
export const DEFAULT_OG_IMAGE = '/og-default.svg'

export const DEFAULT_TITLE = 'CoinBucket — Giá Bitcoin, Ethereum & tiền mã hoá'

export const DEFAULT_DESCRIPTION =
  'Giá Bitcoin, Ethereum và các đồng tiền mã hoá theo thời gian thực: vốn hóa thị trường, khối lượng 24h, biểu đồ giá và danh sách theo dõi — cập nhật liên tục, tiếng Việt.'

export type SeoMetaInput = {
  title: string
  description: string
  /** Absolute path (e.g. '/og-default.svg') or full URL; defaults to the brand image. */
  image?: string
  /** Emit <meta name="robots" content="noindex"> for private/app-like routes. */
  noIndex?: boolean
}

/** One head tag: either the special `{ title }` entry or a flat attribute bag. */
export type HeadTag = { title: string } | { [attribute: string]: string }

/** Shape accepted by the `head` route option (`{ meta, links, scripts, styles }`). */
export type RouteHead = { meta: HeadTag[] }

function absoluteUrl(path: string): string {
  if (/^https?:\/\//.test(path)) return path
  return `${SITE_URL}${path}`
}

/**
 * Builds the standard head props for a route: `<title>` plus description,
 * Open Graph (title/description/type/image) and twitter:card.
 *
 * ```
 * export const Route = createFileRoute('/login')({
 *   head: () => seoMeta({ title: 'Đăng nhập | CoinBucket', description: '…', noIndex: true }),
 *   component: LoginPage,
 * })
 * ```
 */
export function seoMeta({ title, description, image, noIndex }: SeoMetaInput): RouteHead {
  const meta: HeadTag[] = [
    { title },
    { name: 'description', content: description },
    { property: 'og:title', content: title },
    { property: 'og:description', content: description },
    { property: 'og:type', content: 'website' },
    { property: 'og:image', content: absoluteUrl(image ?? DEFAULT_OG_IMAGE) },
    { name: 'twitter:card', content: 'summary_large_image' },
  ]
  if (noIndex) meta.push({ name: 'robots', content: 'noindex' })
  return { meta }
}

/** Fields of CoinSummaryDto/CoinDetailDto used by coin page meta (structural, no API import). */
export type SeoCoin = {
  name: string
  symbol: string
  rank: number | null
  price: number
  marketCap: number | null
}

/** USD price for SEO copy: enough significant digits to stay honest at any magnitude. */
function formatPrice(price: number): string {
  const decimals = price >= 1 ? 2 : price >= 0.01 ? 4 : 8
  return new Intl.NumberFormat('vi-VN', { maximumFractionDigits: decimals }).format(price)
}

/** Compact VI market cap ("2,4 tỷ") for SEO copy. */
function formatMarketCap(value: number): string {
  return new Intl.NumberFormat('vi-VN', {
    notation: 'compact',
    maximumFractionDigits: 2,
  }).format(value)
}

/**
 * Coin detail head meta — the CoinMarketCap-style SEO paragraph in Vietnamese:
 * rank, live market cap and price in one sentence. Works with CoinSummary or CoinDetail.
 */
export function coinSeoMeta(coin: SeoCoin): RouteHead {
  const title = `Giá ${coin.name} (${coin.symbol}) hôm nay | ${SITE_NAME}`

  const parts = [`Giá ${coin.name} (${coin.symbol}) hôm nay là ${formatPrice(coin.price)} USD`]
  if (coin.rank != null) parts.push(`xếp hạng #${coin.rank}`)
  if (coin.marketCap != null)
    parts.push(`vốn hóa thị trường ${formatMarketCap(coin.marketCap)} USD`)
  const description = `${parts.join(', ')}. Xem biến động 24h, biểu đồ giá và thống kê đầy đủ trên ${SITE_NAME}.`

  return seoMeta({ title, description })
}
