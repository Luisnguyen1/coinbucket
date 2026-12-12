# CoinBucket Design System

Surface mode: **Operate** (exchange-grade market-data terminal; later trading screens inherit this
system). This file is the durable contract every frontend change follows. Source of truth for
tokens: `frontend/src/index.css`.

## World

A dark-first exchange terminal. The screen is a dense field of trustworthy numbers: compact rows,
12–14px data text, tabular numerals everywhere, prices flashing green/red on live updates. Brand
lives in precise details — the amber primary, the caret, the selection color — not in decoration.
Light theme is fully supported; dark is default.

## Type

- **Be Vietnam Pro** (self-hosted via `@fontsource/be-vietnam-pro`, weights 400/500/600/700 imported
  in `src/main.tsx`) — chosen for excellent Vietnamese diacritics; it is both the UI and display
  voice. No display face, no mono costume: mono (`ui-monospace` stack) is reserved for raw ids and
  hashes only.
- Body/data text 12–14px on tables and stats; page titles `text-2xl font-semibold tracking-tight`.
  Numbers always tabular (`tabular-nums`; `font-feature-settings: 'tnum'` is on `body`).
- Percentages keep the Latin form (`+2.35%`) in both languages; dates/numbers/currency follow the
  active locale via `Intl` (`vi-VN` / `en-US`) through `src/lib/format.ts` + `useFormat()`.

## Color (oklch tokens in `index.css`)

Anchored to the Binance dark palette (the de-facto standard Vietnamese traders already use), kept in
oklch; the amber primary plays Binance-yellow's CTA role without copying it.

- **Primary (brand):** amber/gold `oklch(0.8 0.16 82)` dark, `oklch(0.72 0.16 75)` light. Used for
  actions, focus rings, live states, caret, selection tint. Exactly one accent. When the brand color
  renders as **text** (links, active stars), use `text-link` instead — `--link` is the same amber
  darkened to pass 4.5:1 on light surfaces (`oklch(0.56 0.15 75)` light, full amber dark).
- **Up / down (green-up / red-down — also the VN market convention, never invert):** dark
  `--up: oklch(0.743 0.171 158)` (#0ECB81), `--down: oklch(0.654 0.211 18)` (#F6465D); light-theme
  variants darker for contrast. Green/red are reserved exclusively for direction — never for generic
  success buttons sitting near prices. Fixed hex mirrors in `candle-chart.tsx` (lightweight-charts
  cannot read CSS vars). `flash-up`/`flash-down` keyframes (200–500ms ease-out) tint a price cell on
  live change; the connection indicator distinguishes live/connecting/reconnecting/offline so stale
  data is visible.
- **Surface tiers (dark, from Binance anchors):** `--background` oklch(0.163 0.008 248) (#0B0E11) →
  `--card` oklch(0.218 0.012 271) (#181A20) → `--popover` one step above card → `--secondary`
  oklch(0.311 0.017 256) (#2B3139, elevated/active controls) → `--accent`/`--muted` subtle hover
  fills and wells. Borders are hairlines (`--border`, white 8–10% dark), never shadows, on data
  panels.
- **Text:** `--foreground` oklch(0.942 0.005 258) (#EAECEF), `--muted-foreground`
  oklch(0.643 0.024 257) (#848E9C), tertiary via opacity (#5E6673 family).
- **Semantics:** `--success`/`--success-foreground` (status toasts; same green family as up),
  `--warning`/`--warning-foreground` (orange, distinct from the amber CTA), `--info`/`--info-foreground`
  (blue), `--destructive` for errors. `--chart-1..4` for future series.
- Neutral hue is a faint blue-violet (248–271) tinting every neutral token — never pure gray.

## Elevation (declared once)

- **Resting surfaces (cards, tables, inputs, header): border only, no shadow.** 1px `--border`.
- **Floating surfaces (dropdowns, popovers, dialogs, toasts): shadow only, no border** —
  `--shadow-overlay` with real offset+blur.
- Card radius 12px (`--radius-lg`), controls 8–10px (`--radius-md`), pills only for tiny chips.

## Density & rhythm

Binance-like density: table rows ~44px, compact cell padding (`px-3 p-3`), section stack `gap-6`,
page header `gap-1` with more space above a heading than below. One spacing rhythm; tight groups,
generous separation.

## Browser surfaces (themed, never default)

- `::selection` — primary at ~30% over background; readable text preserved.
- `caret-color: var(--primary)` on inputs.
- Scrollbars: thin, transparent track, thumb = foreground at ~20% (hover ~35%); themed for both
  light and dark.
- Focus: every interactive element shows a consistent `focus-visible` ring (ring/50, 3px); a
  skip-link ("Bỏ qua nội dung / Skip to content") is the first tab stop.

## States

Every interactive element ships hover, disabled, loading (skeletons already on tables/stats), error
(text `--destructive`, named problem + recovery), and empty (designed, copy-driven, with an action —
see watchlist). Live data flashes; loading never fakes data.

## Theme modes & boot (2026-12-12, CB4-7)

- Three-way preference `system | light | dark`, persisted at `cb-theme`; with nothing stored the app
  follows the OS. `index.html` resolves the class before first paint, so an explicit choice never
  flashes the opposite theme. The trigger icon shows the preference (Monitor = system).
- Light is not "dark inverted": surfaces, borders, text and chart series resolve through the same
  oklch tokens; charts re-theme from the store, never from hardcoded colours. The ambient glow is
  dark-only.
- Boot splash: static HTML + CSS in `index.html` (brand mark + one thin amber indeterminate bar) so
  the first frame is branded with no JS. It fades 180 ms after React mounts; reduced motion shows a
  static bar.
- Page pending state: `BrandLoader` is the router `defaultPendingComponent`, shown only after 400 ms
  and kept for at least 300 ms; small mark + thin amber bar inside the content column (header/footer
  stay), plus a 2 px bar along the viewport top. Partial loads keep their skeletons. No spinner,
  emoji, gradient, or big centred "Loading…".
- Failures: route errors use one calm panel (problem, retry that re-runs the router, back to
  markets); 404 shares the layout. Raw error text is dev-only.

## Copy & i18n

- i18next (`src/lib/i18n/`), default `vi`, fallback `en`, persisted at `cb:lang`.
- Keys are feature-prefixed: `common.*`, `nav.*`, `footer.*`, `market.*`, `auth.*`, `watchlist.*`.
  Vietnamese copy is natural professional fintech Vietnamese ("Thị trường", "Danh sách theo dõi",
  "Giá", "Thay đổi 24h", "Vốn hóa thị trường", "Khối lượng 24h").
- Controls name their action; errors name the problem and the recovery.

## Display currency

`useDisplayCurrency()` / `useFormat()` from `src/lib/format.ts`; USD default, VND + EUR supported;
persisted at `cb:currency`. All prices/market caps/volumes flow through it. VND formats per vi-VN
CLDR: dot thousands separator, zero decimals, `₫` suffix (`1.500.000 ₫`), via
`Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND', maximumFractionDigits: 0 })`.
Conversion uses a labeled static reference-rate snapshot (`FX_RATES` in `src/lib/currency.ts`,
source + as-of date recorded) until a live FX endpoint exists — never present converted values as
live quotes.

## Bans (absolute)

No eyebrow/kicker labels, no gradient text, no icon-card page scaffolds, no glass decoration, no
colored left borders on cards, no hard offset shadows, no mono-as-costume, no emoji/unicode-glyph
icons (lucide only), no border+shadow double elevation, contrast ≥4.5:1 body text.

---

## Elevation layer (2026-11-13 UI excellence pass — binding for this pass)

The identity above stands. This pass elevates every surface to award-grade craft. Modes: **Operate**
for terminal/account/admin/wallet surfaces, **Persuade** for home marketing hero and auth screens.
When this section and an older ban conflict, this section wins for the listed exceptions only.

### Allowed new vocabulary (the only additions)

- **Ambient brand glow:** at most one radial amber glow per page, `color-mix(var(--primary) 4–8%,
  transparent)`, behind the hero/page top on dark. Never a gradient text, never on data panels.
- **Chart area gradient fills** under line/area charts (up-green→transparent, down-red→transparent,
  portfolio→amber→transparent). Standard exchange language, not decoration.
- **Entrance choreography (load, not scroll):** staggered fade + 8–12px rise on first paint of a
  page's sections (60–80ms stagger, ≤350ms ease-out). Hero/lead content only; tables may fade as one
  unit. Nothing scroll-linked. Nothing enters twice. Honor `prefers-reduced-motion`.
- **Hover layer:** linked cards lift 2px (`translate-y`) with border brighten; buttons brighten on
  hover and scale 0.98 on press; nav underline draws; row hover = full-row tint. 150–200ms.
- **Ticker marquee:** duplicated track, 30–60s loop, pauses on hover, `aria-hidden` on the clone,
  disabled under reduced motion.
- **Shimmer skeletons:** sweep highlight instead of pulse, 1.4–1.8s loop, paused under reduced motion.
- **Count-up** on hero/global stat numerals on first paint only (≤800ms, tabular, no layout shift).
- **Depth bars** in the order book: horizontal bid/ask depth tint behind each price row
  (up/down at 8–14% alpha), rows animate width via CSS transition only.
- **Coin brand logos:** local `/coins/<slug>.svg` (18 already downloaded from thesvg.org) with
  API-image and letter-avatar fallbacks. Real brand art everywhere a coin appears.

### Bans that still hold (unchanged)

No violet accent, no gradient text, no glass/blur cards, no colored left borders, no emoji icons,
lucide only, no tilt/parallax/scroll-jacking, contrast ≥4.5:1 body text, tabular numerals, no
border+shadow double elevation on resting surfaces, no invented data — all numbers come from the
live API/hooks.

### Motion budget per page

One entrance choreography + one continuous element (marquee, shimmer, or glow) + the live flash
layer. Never more. Auth screens may add one brand moment (animated amber field, ≤3 elements).
