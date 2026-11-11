# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

Primary: Vietnamese-speaking retail crypto users (vi default language) who check prices, charts and
rankings frequently on both desktop and mobile, and who maintain a personal watchlist. Secondary:
English-speaking users using the same market-data surfaces. (Assumed from the orchestration brief;
user was unavailable for interview.)

## Product Purpose

CoinBucket is a crypto exchange (Binance-like) plus a market-data site (CoinMarketCap-like), built
in phases. Phase 1 (MVP, live scope) is market data and coin listings: real-time prices, 24h
statistics, candle charts, search/sort over ranked coins, and an authenticated watchlist. Success
means a user can trust the numbers at a glance, at exchange-grade density and latency, in Vietnamese
or English. Later phases add KYC, spot trading, wallets and real-money custody.

## Positioning

Vietnamese-first fintech craft: an exchange-grade terminal (density, tabular numerals, live-updating
tables, amber CoinBucket brand accent distinct from Binance's yellow) that reads natively in
Vietnamese rather than being translated afterthought-fashion. Correctness and security beat speed
because real money is coming.

## Operating Context

Users open the markets page as a glanceable terminal (kept open, scanned, not read), drill into a
coin for stats and candles, star coins into a watchlist, and register/log in to persist it. Data
arrives over SignalR (`TickerUpdated` batches merged into the query cache) with prices denominated
in USD from the API. Display currency (USD default; VND, EUR) and language are per-device
preferences persisted in localStorage; profile-backed persistence comes later. Dark theme is the
default; light must remain fully usable.

## Capabilities and Constraints

- Live scope (routes that exist): `/` markets table + global stats, `/coins/$slug` detail with chart
  and stats, `/login`, `/register`, `/watchlist` (protected). Nav must not link to unshipped pages.
- All money/amounts flow through the shared formatter (`src/lib/format.ts`), which is locale- and
  display-currency-aware; crypto amounts are `decimal` end to end, never `double`.
- Auth: access token in memory only; refresh token httpOnly cookie. Never tokens in localStorage.
- i18n via i18next/react-i18next; Vietnamese default (`vi`), English fallback (`en`); every
  user-facing string externalized under feature-prefixed keys (`common.*`, `nav.*`, `market.*`,
  `auth.*`, `watchlist.*`, `footer.*`).
- Display-currency conversion has no live FX endpoint yet (assumed from brief; API surface has none),
  so conversion uses a labeled static reference-rate snapshot until the FX provider lands.
- No financial advice: market data is informational; a disclaimer must ship in VI and EN.

## Brand Commitments

Name "CoinBucket". Amber/gold primary (oklch 0.8 0.16 82 dark / 0.72 0.16 75 light), green up /
red down (international convention), Be Vietnam Pro for UI type (chosen for Vietnamese diacritics),
dark-first exchange-grade density. Committed by the orchestration brief; treat as binding.

## Evidence on Hand

Backend running against Simulated market provider (dev), OpenAPI schema at
`frontend/src/lib/api/schema.d.ts`, competitor research planned at `docs/plan/competitor-brief.md`
(not present when this was written). No marketing copy, testimonials, or pricing exists yet; do not
fabricate any.

## Product Principles

1. Correctness and security beat speed — real money is coming.
2. Vietnamese is the default experience, not a translation layer.
3. Numbers are the interface: tabular, live, glanceable, honestly formatted.
4. Ship only what exists; no placeholder routes or claims for later phases.

## Accessibility & Inclusion

Bilingual VI/EN with proper diacritics rendering; skip-link and keyboard focus are part of the shell;
contrast floor 4.5:1 for body text. (Standard assumed from brief's craft floor; no product-specific
statutory requirement recorded yet.)
