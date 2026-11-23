# SEO implementation notes

Status of search/social optimization for the CoinBucket frontend (Phase 1 market-data
scope). Vietnamese-first by design: VI is the default experience and the primary SEO
market; all crawler-facing copy is Vietnamese.

## What is in place

- **`frontend/src/lib/seo.ts`** — shared head helpers.
  - `seoMeta({ title, description, image?, noIndex? })` returns TanStack Router head
    props (`{ meta: [...] }`): `<title>`, `description`, `og:title/description/type/image`,
    `twitter:card` (+ `robots: noindex` when asked). Signature is stable; other
    features (coin pages) import it — do not rename.
  - `coinSeoMeta(coin)` builds the CoinMarketCap-style coin-page paragraph
    ("Giá {name} ({symbol}) hôm nay… xếp hạng #… vốn hóa thị trường…").
  - `DEFAULT_TITLE` / `DEFAULT_DESCRIPTION` are the site defaults; keep `index.html`
    in sync when they change (static HTML is what no-JS crawlers see).
- **Route head wiring** (`head: () => seoMeta(...)` on route files). The root route
  (`__root.tsx`) carries site defaults; child routes override — deepest match wins for
  `<title>` and each `name`/`property`. `<HeadContent />` renders the tags (React 19
  hoists `title`/`meta` into `<head>`).
  - `/` — keyword-rich VI title/description (landing = market index).
  - `/login`, `/register` — `noindex`.
  - `/watchlist`, `/assets` — `noindex` (private, per-user).
  - Coin pages (`/coins/$slug`) and trade pages are owned by other streams; coin
    pages should call `coinSeoMeta(coin)`.
- **`index.html`** — static VI defaults (`lang="vi"`, title, description, `theme-color`
  `#0b0e11`, `og:site_name`, og defaults, `twitter:card`). Tags the router replaces
  are marked `data-seo-fallback` and removed on mount so exactly one copy stays live.
  They must remain in the file for crawlers and scrapers that never execute JS.
- **Favicon** — `public/favicon.svg`: amber coin mark (brand amber `#f0b90b` on
  `#0b0e11` details), replacing the Vite default.
- **`public/robots.txt`** — public routes allowed (`/`, `/coins/`); app-like and
  private areas disallowed (`/account`, `/admin`, `/trade`, `/assets`, `/wallet`,
  `/watchlist`).
- **Landing hero band** — `/` only: one headline row ("Thị trường tiền mã hoá theo
  thời gian thực") plus a live subline fed by the global-stats query. The right side
  of the row is intentionally empty: it is the reserved slot for the search omnibox.

## Decisions and open TODOs

1. **Production domain unknown.** `SITE_URL` in `seo.ts` is empty, so `og:image` stays
   a relative path (some scrapers resolve it against the page URL; many don't — see
   next item). When the domain is final: set `SITE_URL`, fix the `Sitemap:` line in
   `robots.txt`, and replace the example.com placeholder in `sitemap.xml`.
2. **OG image is SVG.** `public/og-default.svg` (1200×630, brand mark + wordmark).
   No SVG rasterizer exists in the repo (no sharp/resvg dependency; installing one is
   out of scope), and the major scrapers (Facebook, X/Twitter, LinkedIn) do not
   rasterize SVG `og:image` — WhatsApp and browsers do. **TODO: export the SVG to
   `og-default.png` (any design tool or `npx`-free CLI available to you), switch
   `DEFAULT_OG_IMAGE` to the PNG, and keep the SVG as source.** This is the single
   biggest gap in social previews today.
3. **Sitemap strategy.** Static `public/sitemap.xml` listing the only stable public
   indexable URL (`/`). Coin detail URLs change with listings, so they are a
   documented TODO: the robust end-state is a backend-generated sitemap
   (`GET /sitemap.xml` from the coin catalog, cached, daily) rather than a build-time
   script — no package.json/npm-script changes were allowed for this task.
4. **SPA crawlability.** This is a client-rendered SPA: Google executes JS and picks
   up route meta; social scrapers and most other bots read the static `index.html`
   only, so per-route og tags (e.g. coin pages) will not appear in share previews
   until the app prerenders or SSRs (a deployment-level decision, out of scope).
5. **Language.** Route meta is VI-only by design (crawler sees the VI default; VI is
   the target market). Localized titles per active language would need reactive head
   updates — revisit only if EN-market SEO becomes a goal.

## Lighthouse expectations

- **SEO score ~100** on `/`: title, meta description, descriptive link text,
  crawlable `href`s (real links, no JS handlers on anchors), `lang` set; the SPA
   caveat below applies to deep routes on first fetch.
- **Bots see `index.html` first**: it carries complete defaults, so no "missing
  title/description" findings even without JS.
- **Social previews**: site_name + card type present; image previews depend on
  TODO #2 (PNG export).
- **Best-practices**: `theme-color`, favicon, UTF-8, viewport all set; no console
  errors expected from head management (React 19 native hoisting, no DOM patching).
