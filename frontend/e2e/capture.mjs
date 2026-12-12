import { chromium } from '@playwright/test'
import { mkdirSync } from 'node:fs'

/**
 * After-shots for the Hallmark packages, next to the `before/` set.
 *
 * Usage (one web server at a time, preview only):
 *   $env:BASE_URL='http://localhost:4173'; $env:SHOT_DIR='...\after\cb41'; node e2e/capture.mjs
 *
 * The demo account is used through the seeded "Dùng thử tài khoản Demo" button.
 * The access token lives in memory, so after login every route is reached by an
 * in-app click, exactly like the smoke spec does.
 */

const BASE = process.env.BASE_URL ?? 'http://localhost:4173'
const OUT = process.env.SHOT_DIR ?? 'C:\\Users\\Admin\\flow-studio\\_coinbucket_demo\\after\\cb41'
const ONLY = process.env.SHOT_ONLY ? new RegExp(process.env.SHOT_ONLY) : null

/** slug = the name already used by `_coinbucket_demo/before`. */
const ROUTES = [
  { slug: 'home', path: '/' },
  { slug: 'coin-bitcoin', path: '/coins/bitcoin' },
  { slug: 'coin-ethereum', path: '/coins/ethereum' },
  { slug: 'compare', path: '/compare' },
  { slug: 'convert', path: '/convert' },
  { slug: 'analyst', path: '/analyst' },
  { slug: 'insights', path: '/insights' },
  { slug: 'screener', path: '/screener' },
  { slug: 'assets', path: '/assets' },
  { slug: 'trade', path: '/trade' },
  { slug: 'trade-pair', path: '/trade/BTCUSDT' },
  { slug: 'watchlist', path: '/watchlist' },
  { slug: 'portfolio', path: '/portfolio' },
  { slug: 'wallet', path: '/wallet' },
  { slug: 'login', path: '/login' },
  { slug: 'register', path: '/register' },
  { slug: 'forgot-password', path: '/forgot-password' },
  { slug: 'reset-password', path: '/reset-password?uid=11111111-1111-4111-8111-111111111111&token=preview-token' },
  { slug: 'verify-email', path: '/verify-email?userId=11111111-1111-4111-8111-111111111111&token=preview-token' },
  { slug: 'security-not-me', path: '/security/not-me' },
  { slug: 'auth-callback', path: '/auth/callback' },
  { slug: 'account', path: '/account' },
  { slug: 'account-profile', path: '/account/profile' },
  { slug: 'account-security', path: '/account/security' },
  { slug: 'account-verification', path: '/account/verification' },
  { slug: 'account-kyc', path: '/account/kyc' },
  { slug: 'account-api-keys', path: '/account/api-keys' },
  { slug: 'account-alerts', path: '/account/alerts' },
  { slug: 'account-notifications', path: '/account/notifications' },
  { slug: 'account-privacy', path: '/account/privacy' },
  { slug: 'settings', path: '/settings' },
  { slug: 'settings-profile', path: '/settings/profile' },
  { slug: 'settings-sessions', path: '/settings/sessions' },
  { slug: 'settings-login-history', path: '/settings/login-history' },
  { slug: 'settings-api-keys', path: '/settings/api-keys' },
  { slug: 'admin', path: '/admin' },
  { slug: 'admin-users', path: '/admin/users' },
  { slug: 'admin-audit', path: '/admin/audit' },
  { slug: 'admin-kyc', path: '/admin/kyc' },
  { slug: 'admin-kyc-detail', path: '/admin/kyc/limits' },
]

/**
 * True client-side navigation. A plain anchor click is treated as a document
 * load, which drops the in-memory access token and spends a refresh token;
 * pushState + popstate hands the new location to the router without reloading.
 */
const clientGoto = async (page, to) => {
  await page.evaluate((href) => {
    history.pushState({}, '', href)
    window.dispatchEvent(new PopStateEvent('popstate', { state: window.history.state }))
  }, to)
}

const shoot = async (page, slug, label) => {
  // Let the route's queries finish: skeletons use the shadcn `animate-pulse`.
  await page.waitForTimeout(900)
  await page
    .waitForFunction(() => !document.querySelector('.animate-pulse'), { timeout: 10_000 })
    .catch(() => {})
  await page.waitForTimeout(600)
  await page.screenshot({ path: `${OUT}\\${slug}_${label}.png`, animations: 'disabled', fullPage: true })
  console.log(`shot ${slug}_${label}`)
}

const run = async () => {
  mkdirSync(OUT, { recursive: true })
  const browser = await chromium.launch({ channel: 'chrome' })
  const context = await browser.newContext({ viewport: { width: 1440, height: 900 }, deviceScaleFactor: 1 })
  const page = await context.newPage()

  await page.goto(`${BASE}/login`)
  await page.waitForTimeout(1000)
  await page.getByRole('button', { name: /demo/i }).first().click({ timeout: 8000 }).catch(() => {})
  await page.waitForFunction(() => !location.pathname.startsWith('/login'), { timeout: 25000 }).catch(() => {})
  await page.waitForTimeout(1800)

  const list = ROUTES.filter((r) => !ONLY || ONLY.test(r.slug))

  await page.setViewportSize({ width: 1440, height: 900 })
  for (const route of list) {
    await clientGoto(page, route.path)
    await shoot(page, route.slug, '1440x900')
  }

  // one light-mode pass, then back to the pinned dark default
  const setTheme = async (value) => {
    const trigger = page
      .locator('header button[aria-label*="giao diện" i], header button[aria-label*="theme" i]')
      .first()
    if (!(await trigger.count())) return false
    await trigger.click()
    const label = value === 'light' ? /^(sáng|light)$/i : /^(tối|dark)$/i
    const item = page.getByRole('menuitemradio', { name: label }).first()
    if (!(await item.count())) {
      await page.keyboard.press('Escape')
      return false
    }
    await item.click()
    await page.waitForTimeout(400)
    return true
  }

  const lightAll = process.env.LIGHT_ALL === '1'
  const lightRoutes = lightAll ? list : list.filter((r) => r.slug === 'home')
  if (lightRoutes.length) {
    await clientGoto(page, '/')
    const switched = await setTheme('light')
    if (switched) {
      for (const route of lightRoutes) {
        await clientGoto(page, route.path)
        await shoot(page, route.slug, 'light-1440x900')
      }
      await clientGoto(page, '/')
      await setTheme('dark')
    }
  }

  await page.setViewportSize({ width: 390, height: 844 })
  for (const route of list) {
    await clientGoto(page, route.path)
    await shoot(page, route.slug, '390x844')
  }

  if (lightAll) {
    // Switch theme at desktop width (the toggle lives in the mobile menu at 390),
    // then resize for the phone light shots.
    await page.setViewportSize({ width: 1440, height: 900 })
    await clientGoto(page, '/')
    const switched = await setTheme('light')
    await page.setViewportSize({ width: 390, height: 844 })
    if (switched) {
      for (const route of list) {
        await clientGoto(page, route.path)
        await shoot(page, route.slug, 'light-390x844')
      }
    }
  }

  await context.close()
  await browser.close()
  console.log('capture done ->', OUT)
}

run().catch((e) => {
  console.error('capture failed:', e)
  process.exitCode = 1
})
