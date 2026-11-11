# Competitor Brief: Binance, CoinMarketCap, CoinGecko

Benchmark for CoinBucket (crypto exchange + market-data site, VI-first / EN-second). Researched Nov 2026 from public sources. Conclusions are labeled **→ CoinBucket**.

## 1. Information Architecture

### Binance (binance.com)

**Header nav (desktop):** `Buy Crypto` (P2P / Card / Balance services) · `Markets` (spot rankings, gainers/losers) · `Trade` (Spot / Convert / Margin) · `Futures` / `Options` · `Earn` (Simple Earn, Staking) · `Square` (social/news feed) · `Web3` (wallet). Right side: search icon, notifications bell, `Log In` / `Register` (yellow button), language globe (40+ languages incl. **Tiếng Việt**), currency switcher (USD, VND, EUR...).

**Footer:** About Us / Products / Service / Support / Legal column groups, community icons (X, Telegram, Facebook, YouTube), regulatory disclosures, and — for VN traffic — Vietnamese-entity risk warnings.

**Key pages:** homepage (trending coins, top movers, "new listings", CTA to trade), `/markets` (full rankings table), `/trade/BTC_USDT` (terminal), wallet overview (Fiat & Spot / Funding balances, P2P balances), earn dashboard.

### CoinMarketCap (CMC)

**Header:** logo · `Cryptocurrencies` · `Exchanges` · `Community` · `Products` (Widgets, API, Shop) · `Learn` — plus a persistent **search omnibox** (finds coins, exchanges, pairs; shows thumbnail + rank in results) and star-based watchlist behind free login.

**Top of homepage — global stats bar:** global market cap ($2.4–2.7T range at time of research) with 24h % change, 24h volume, **BTC dominance (~58%)**, ETH dominance, and market fear/greed. CMC/Gecko both render this as a single dense strip of big number + small label + colored % chip.

**Footer:** rankings links, tools, company/legal, "Powered by Binance" data attribution.

### CoinGecko

Same skeleton as CMC but lighter: global market-cap sentence, table, trending coins, recently added, category browsers. Praised for cleaner visual design; CMC is stronger on alerts, watchlist sharing, and community features.

**→ CoinBucket:** top nav of 6–7 single-word items max ( Markets · Trade · Watchlist · Learn), persistent search omnibox, currency selector defaulting to **VND** for VI users, language toggle VI/EN. Global stats strip on the market-data homepage. Footer with legal + risk disclosure (Vietnam regulatory context matters — unlicensed-operation fines were proposed in 2025).

## 2. Trading Terminal Layout (Binance Spot, desktop)

Default panel arrangement:

```
+------------------------------------------------------------+----------------+
| pair header: BTC/USDT  price  24h change  24hHigh/Low/Vol  |                |
+----------------+------------------------------+------------+  order form    |
| MARKETS list   |  CHART (TradingView)         | ORDER BOOK |  (Buy/Sell     |
| (search + tabs |  timeframes 1m..1M, candles/ | asks       |   tabs)        |
|  USDT/BTC/...  |  line, indicators, drawing   | spread     |                |
|  favorites)    |                              | bids       |  Fund mode     |
+----------------+------------------------------+------------+  order types    |
| TRADES (time/price/amount tape)  |  depth indicator         |  % buttons     |
+----------------------------------+--------------------------+----------------+
| Orders panel: tabs [Open Orders | Order History | Trade History | Funds]     |
+-----------------------------------------------------------------------------+
```

- **Pair header:** last price (huge, colored by tick direction), 24h change %, 24h high, 24h low, 24h volume (base), 24h turnover (quote) — one dense strip of label-over-number cells.
- **Order book:** two columns of rows (price | amount | cumulative total) with a horizontal depth bar behind each row sized to cumulative volume; asks red on top, spread row in middle, bids green below; clicking a price fills the order form. Right half of the panel is the **recent trades tape** (time, price, amount, buy/sell tinted).
- **Order form:** Buy (green) / Sell (red) tabs; order-type tabs Limit (price + amount + total), Market (amount or total), Stop-Limit / Stop-Market (trigger + limit), plus advanced types OCO, trailing stop, TWAP. Balance row shows available quote/base; **25% / 50% / 75% / 100% buttons** (slider on mobile) size the order from balance; fee preview; yellow CTA `Buy BTC` / red `Sell BTC`.
- **Orders tabs:** Open Orders / Order History / Trade History / Funds, filtered to current pair or all pairs.
- Layout is customizable (theme, panel toggles, classic vs. modern layout) via a settings gear.
- **Responsiveness:** Binance serves a separate mobile web/app layout — panels stack vertically: pair header → chart → order book/tabs → order form as a bottom sheet with a **drag slider instead of % buttons**. Desktop minimum ~1280px for full 4-panel layout.

**→ CoinBucket:** adopt the 4-zone grid (pairs / chart / book+tape / form) with the orders strip below. Ship Limit + Market + Stop-Limit at MVP; keep % allocation buttons and depth-bar order book — users expect these verbatim. Mobile: stacked chart → book → slider form.

## 3. Market Table (the CMC/Gecko pattern)

Exact column set, in order (both products, nearly identical):

| Column | Content |
|---|---|
| # | rank number + star (watchlist toggle); star also on hover |
| Name | logo thumbnail, **Name (SYMBOL)** — e.g. ₿ Bitcoin (BTC) |
| Price | fiat price, right-aligned, 2–8 significant decimals depending on magnitude |
| 1h % | colored chip, +/-, 2 decimals |
| 24h % | same |
| 7d % | same |
| Market Cap | abbreviated $1.48T / $890.2B |
| Volume (24h) | abbreviated |
| Circulating Supply | `19.8M BTC` (amount + symbol) |
| Last 7 Days | inline **sparkline**, colored by 7d direction |

Behaviors worth copying:

- **Sorting** by clicking any column header (rank default).
- **Category tabs** above the table: All / Cryptocurrencies / DeFi / NFT / Memes (CMC), or L1s/Stablecoins etc. (Gecko). Binance's equivalent page has **Hot / New Listings / Gainers / Losers / Volume** tabs.
- **"Only show rows with..." filter panel** (CMC): filters by market-cap range, price range, volume, tags (Algorithm, Platform, Category).
- **Rows-per-page selector** (10/20/50/100) + numbered pagination (CMC), vs. near-infinite scroll (Gecko homepage).
- Search omnibox filters the table instantly.
- Numbers are **right-aligned, tabular figures**; % chips have soft tinted backgrounds (green/red at ~10% opacity) not just text color.
- Volume figures link to a per-coin markets breakdown; price links to detail page; some rows carry an "Ads" or verified badge.

**→ CoinBucket:** ship the exact 10-column table with tabs (Tất cả / Gainers / Losers / Mới listings / Khối lượng), server-side sort + pagination (CMC pattern), sparklines from TimescaleDB buckets, star = watchlist.

## 4. Coin Detail Page (CMC bitcoin page)

Section order top→bottom:

1. **Header row:** logo, `Bitcoin` + grey `(BTC)` + tag chips (#1 rank badge, "Mineable", "Payments"), star. Below: big fiat price + 24h % chip; low-24h / high-24h / volume mini-stats; `Buy` CTA.
2. **Key metrics strip:** Market Cap · 24h Volume · Circulating Supply · Max Supply · Fully Diluted Valuation · All-Time High (with green/red distance %) / All-Time Low — cards or a single stats row.
3. **Interactive chart:** timeframes 24h / 7d / 1M / 3M / 1Y / YTD / All; line ↔ candle toggle; hover crosshair shows date + price tooltip; optional volume bars. Latest price marked with a pulsing dot.
4. **Converter widget** (crypto↔fiat, e.g. `BTC to VND` calculator — CMC supports 93 fiat currencies).
5. **Tabs/sections:** **Markets** (per-exchange pair table: pair, price, 24h volume, confidence score), **Historical Data** (daily OHLC + market cap table), **About** (project description), plus analytics (IntoTheBlock on-chain metrics, Simetri rating).
6. **SEO text block:** "The current CoinMarketCap ranking is #1, with a live market cap of ..." — this paragraph is the single biggest organic-traffic driver; every coin page has one.
7. Sidebar (desktop): watchlist button, share, similar coins, categories, tags.

**→ CoinBucket:** replicate 1–5 + the SEO paragraph. Use TimescaleDB candles for the chart; provide a `BTC/VND` converter; markets tab lists CoinBucket's own order books first.

## 5. Visual System

**Binance dark palette (the de-facto industry standard):**

| Token | Hex |
|---|---|
| Page background | `#0B0E11` |
| Card / panel | `#181A20` |
| Elevated surface / hover | `#2B3139` |
| Primary text | `#EAECEF` |
| Secondary text | `#848E9C` |
| Tertiary text | `#5E6673` |
| Up / buy / long | `#0ECB81` |
| Down / sell / short | `#F6465D` |
| Accent / primary CTA | `#FCD535` (web UI) / `#F0B90B` (logo yellow) |

- **Up/down colors:** Binance global (including the VI locale) uses green-up / red-down. Crucially, **Vietnamese markets use the same convention** — HOSE/HNX boards are green-up, red-down (with yellow for the unchanged reference price); sources FHSC, DSC, VFS confirm "Tại Việt Nam, chúng ta theo chuẩn quốc tế: xanh là tăng". So CoinBucket must use **green = up, red = down** — do NOT copy China/Japan/Korea red-up. (A yellow "unchanged" tint exists in VN stock boards but is irrelevant for crypto tick coloring.)
- **Density:** terminal and tables are dense — 12–14px data text, 4/8px vertical rhythm, hairline `#2B3139` borders, no card shadows on panels. CMC tables: 14–16px, roomier.
- **Typography:** Binance uses custom **BinancePlex** (Inter/IBM-Plex-like). Tabular numerals everywhere numbers update; weight 500+ for headings/interactive, 600–700 for prices. 8px base spacing scale (4/8/12/16/20/24/32/48). Radii: 8px inputs, 12px cards, pill for CTA buttons.
- Accent discipline: exactly **one** accent (yellow). Green/red are reserved exclusively for direction — never for generic "success" buttons that sit near prices.
- CMC light-mode default vs. Binance/Gecko dark: crypto traders overwhelmingly prefer dark; CMC now themes dark too. **→ CoinBucket:** dark default, light optional later.

## 6. i18n & VND

- **Language:** Binance offers Tiếng Việt; CMC/Gecko are EN-only (VI users use them in EN — an underserved audience CoinBucket targets directly). Keep all UI strings in dictionaries; VI primary, EN secondary via a header toggle; persist choice per account + cookie; `<html lang="vi">`, localized number/date via `Intl` with `vi-VN` locale.
- **VND formatting (`vi-VN` CLDR):** thousands separator is **dot** (`1.500.000 ₫`), decimal separator is comma (`0,5`), and VND is customarily written **without decimals** (smallest unit in practice is 1,000₫). Suffix `₫` or `VND`; "K" colloquial for thousands (100K = 100.000₫). Format VND with `Intl.NumberFormat('vi-VN', { style:'currency', currency:'VND', maximumFractionDigits: 0 })`.
- **Fiat switching:** Binance header currency selector re-renders every price site-wide (rate × USDT price), persisted per user/session; CMC per-user default currency with "Your default currency" setting. Crypto↔crypto pairs still quote in the base pair; fiat overlay is a display-layer conversion.
- Rate source: Binance's VND rate tracks the USDT/VND P2P rate (~26,200₫ at research time) rather than the interbank USD rate — for CoinBucket, publish the rate source + timestamp so users trust the number.
- Vietnamese decimal/percent nuance: percentages use comma decimals in pure VI typography (`0,5%`), but most VN crypto UIs keep dot-decimals in EN-style numbers; either is acceptable — pick one and be consistent.

## 7. UX details that signal production quality

- **Flash-on-change:** every price/orderbook/trade row briefly flashes green/red background (200–500ms ease-out, CSS keyframes), throttled during bursts — this is the single most "alive" signal; Binance order book rows also animate depth-bar widths on update.
- **Live updates without jank:** websocket deltas applied per-row (keyed reconciliation), never re-rendering the whole table; chart appends candles without full redraw; scroll position and hover states preserved.
- **Connection status:** subtle "live/reconnecting" indicator; Binance shows a network-error toast and greyed pulsing dot on socket loss; stale data must be visually distinguishable.
- **Table virtualization:** CMC renders 100 rows/page + pagination; infinite scroll requires windowing (Gecko style) — CoinBucket Phase 1 should prefer server pagination (simpler, SEO-friendly).
- **Loading/empty states:** skeletons matching final layout (row-height bars, not spinners); watchlist empty state with suggested coins; "no results" states for search/filters.
- **Misc expected:** last-price colored tick on pair header; countdown on candle; hover crosshair + tooltip on chart; click orderbook price → fills form; double-click a market row → opens terminal; keyboard `/` focuses search (power-user convention); number copy-on-click.

## 8. Feature checklist ("must have" at Binance/CMC level)

**Market data (Phase 1):** global stats strip (cap/vol/dominance) · full rankings table (10 cols, sort, tabs, filters, pagination) · sparklines · coin page (metrics strip, chart 24h→All, converter, markets table, about) · search omnibox · watchlist with star toggles · VND/EN currency switch · SEO coin paragraphs · sitemap/metadata per coin.

**Exchange (later phases):** terminal (pairs/search/favorites, TradingView-style chart, order book + depth bars, trades tape, order form with Limit/Market/Stop + 25/50/75/100% sizing, open orders/history tabs) · wallet overview with balances + hidden-zero toggle · KYC-gated flows · price alerts · P2P/VND on/off ramps (Binance handles VN fiat via P2P — CoinBucket's eventual wedge) · portfolio view · API keys · convert (simple swap).

**Trust layer:** verified badges, exchange confidence scores, methodology pages, 24/7 status page, risk disclosures in Vietnamese.

## 9. CoinBucket positioning notes

1. The gap: **no major competitor has a Vietnamese-first UI** — Binance VI exists but is a translation; CMC/Gecko are EN-only. VI-native copy, VND-first display, and VN-specific education content is the differentiator.
2. Use Binance's exact dark palette + green-up/red-down (matches VN convention) so the terminal feels native to traders who already use Binance.
3. Copy CMC's table/coin-page information architecture (it's SEO-optimized and battle-tested) but adopt Gecko's cleaner visual restraint.
4. BinancePlex → use a font stack like **Inter (UI) + JetBrains Mono or Inter tabular-nums (data)**; `font-variant-numeric: tabular-nums` on every price cell.

### Sources

- [Mobbin — Binance brand colors](https://mobbin.com/colors/brand/binance) · [open-design.ai — Binance design system](https://open-design.ai/plugins/design-system-binance)
- [Binance — Guide to Spot Trading](https://www.binance.com/en/academy/articles/your-guide-to-binance-spot-trading) · [Order types](https://www.binance.com/en/academy/articles/what-order-types-can-you-use-on-binance) · [Trading page customization](https://www.binance.com/en/support/faq/detail/70bf06528a9948c2afae16b8390e9d54)
- [Binance markets/gainers-losers pages](https://www.binance.com/en/markets/trading_data/rankings) · [Binance.US price tabs](https://www.binance.us/price)
- [CMC — How to use CoinMarketCap](https://coinmarketcap.com/academy/article/how-to-use-coinmarketcap) · [CMC all coins table](https://coinmarketcap.com/all/views/all) · [CMC gainers-losers](https://coinmarketcap.com/gainers-losers) · [CMC charts/dominance](https://coinmarketcap.com/charts)
- [CoinGecko homepage](https://www.coingecko.com) · [CoinGecko portfolio](https://www.coingecko.com/en/portfolio)
- VN color convention: [FHSC](https://fhsc.com.vn/cac-mau-trong-bang-chung-khoan) · [DSC](https://www.dsc.com.vn/kien-thuc/cac-mau-trong-chung-khoan-y-nghia-va-tac-dong-den-nha-dau-tu) · [Yuanta](https://yuanta.com.vn/tin-tuc/y-nghia-cac-mau-sac-trong-chung-khoan)
- VND formatting: [MSU Vietnamese culture notes](https://openbooks.lib.msu.edu/vietnamese/chapter/u13-culture-notes) · [vi-VN CLDR discussion](https://www.reddit.com/r/VietNam/comments/197t60o/do_vietnamese_use_comma_or_dot_for_decimal)
- Realtime UX: [Smashing Magazine — real-time dashboards](https://www.smashingmagazine.com/2025/09/ux-strategies-real-time-dashboards) · [CoinAPI — order book update frequency](https://www.coinapi.io/blog/order-book-websocket-update-frequency)
