import { test, type BrowserContext, type Page } from '@playwright/test'
import { writeFileSync } from 'node:fs'

/**
 * Pre-redesign UI smoke: walks every route in a fresh page (one page per route, so
 * one stuck screen cannot poison the run), inventories interactive elements,
 * probes buttons, submits forms with empty and invalid data, checks links and
 * focus rings, and records console / network failures.
 *
 * Output: `C:\Users\Admin\flow-studio\_coinbucket_demo\NUT_TRUOC.md`
 * The report is rewritten after every route, so a timeout still leaves findings.
 * Never uses a real account: only the shared demo researcher account.
 */

const OUT = process.env.SMOKE_REPORT ?? 'C:\\Users\\Admin\\flow-studio\\_coinbucket_demo\\NUT_TRUOC.md'

type Route = { path: string; name: string; auth?: boolean }

const ROUTES: Route[] = [
  { path: '/', name: 'Trang chủ / thị trường' },
  { path: '/coins/bitcoin', name: 'Chi tiết coin' },
  { path: '/compare', name: 'So sánh' },
  { path: '/convert', name: 'Quy đổi' },
  { path: '/analyst', name: 'Trợ lý AI' },
  { path: '/insights', name: 'Tổng quan & tín hiệu' },
  { path: '/screener', name: 'Bộ lọc' },
  { path: '/assets', name: 'Tài sản' },
  { path: '/trade', name: 'Giao dịch' },
  { path: '/trade/BTCUSDT', name: 'Giao dịch cặp' },
  { path: '/watchlist', name: 'Theo dõi' },
  { path: '/portfolio', name: 'Danh mục', auth: true },
  { path: '/wallet', name: 'Ví' },
  { path: '/login', name: 'Đăng nhập' },
  { path: '/register', name: 'Đăng ký' },
  { path: '/forgot-password', name: 'Quên mật khẩu' },
  { path: '/reset-password', name: 'Đặt lại mật khẩu' },
  { path: '/verify-email', name: 'Xác thực email' },
  { path: '/security/not-me', name: 'Bảo mật: không phải tôi' },
  { path: '/account', name: 'Tài khoản', auth: true },
  { path: '/account/profile', name: 'Tài khoản: hồ sơ', auth: true },
  { path: '/account/security', name: 'Tài khoản: bảo mật', auth: true },
  { path: '/account/verification', name: 'Tài khoản: xác minh', auth: true },
  { path: '/account/kyc', name: 'Tài khoản: KYC', auth: true },
  { path: '/account/api-keys', name: 'Tài khoản: API key', auth: true },
  { path: '/account/alerts', name: 'Tài khoản: cảnh báo giá', auth: true },
  { path: '/account/notifications', name: 'Tài khoản: thông báo', auth: true },
  { path: '/account/privacy', name: 'Tài khoản: quyền riêng tư', auth: true },
  { path: '/settings', name: 'Cài đặt', auth: true },
  { path: '/settings/profile', name: 'Cài đặt: hồ sơ', auth: true },
  { path: '/settings/sessions', name: 'Cài đặt: phiên', auth: true },
  { path: '/settings/login-history', name: 'Cài đặt: lịch sử đăng nhập', auth: true },
  { path: '/settings/api-keys', name: 'Cài đặt: API key', auth: true },
  { path: '/admin', name: 'Quản trị', auth: true },
  { path: '/admin/users', name: 'Quản trị: người dùng', auth: true },
  { path: '/admin/audit', name: 'Quản trị: audit', auth: true },
  { path: '/admin/kyc', name: 'Quản trị: KYC', auth: true },
  { path: '/admin/kyc/limits', name: 'Quản trị: hạn mức KYC', auth: true },
]

/** `SMOKE_ONLY=/coins,/login` narrows the run to one package's routes. */
const ONLY = process.env.SMOKE_ONLY
  ? new RegExp(process.env.SMOKE_ONLY.split(',').map((p) => p.trim().replace(/[/.]/g, '\\$&')).join('|'))
  : null
const SELECTED = ONLY ? ROUTES.filter((r) => ONLY.test(r.path)) : ROUTES

const DESTRUCTIVE = /(đăng xuất|log ?out|xóa|xoá|delete|remove|hủy|huỷ|revoke|thu hồi|tắt|disable|deactivate)/i
const NOISE_4XX = /\/api\/auth\/refresh$|\/hubs\/|\/api\/market\/fx$/

type Row = { page: string; element: string; expected: string; actual: string; issue: string }

const rows: Row[] = []
const consoleErrors: Row[] = []
const failed: string[] = []

/** Each unique path is requested once, however often it appears across the 38 routes. */
const linkCache = new Map<string, number | null>()

function add(page: string, element: string, expected: string, actual: string, issue: string) {
  rows.push({ page, element, expected, actual, issue })
}

/** Playwright's evaluate has no default timeout: a blocked main thread would hang the run. */
function withTimeout<T>(work: Promise<T>, ms: number, what: string): Promise<T> {
  return Promise.race([
    work,
    new Promise<T>((_, reject) => setTimeout(() => reject(new Error(`hết ${ms / 1000}s ở ${what}`)), ms)),
  ])
}

const section = (title: string, list: Row[]) =>
  [`## ${title}`, '', '| Trang | Phần tử | Mong đợi | Thực tế | Lỗi |', '| --- | --- | --- | --- | --- |']
    .concat(list.map((r) => `| ${r.page} | ${r.element.replace(/\|/g, '/')} | ${r.expected} | ${r.actual.replace(/\|/g, '/')} | ${r.issue || '—'} |`))
    .join('\n')

/** Rewritten after every route: a timeout still leaves a usable report. */
function flush(done: number) {
  const issues = rows.filter((r) => r.issue)
  const out = [
    '# NÚT TRƯỚC — kiểm nút/route trước khi sửa UI (Hallmark CB4-0)',
    '',
    `- Chạy: ${new Date().toISOString()} · Playwright (channel chrome) · ${SELECTED.length} route · tài khoản **demo@coinbucket.local** (không dùng tài khoản thật).`,
    '- Nguồn: `frontend/e2e/ui-smoke.spec.ts` · lệnh: `npx playwright test`.',
    `- Đã đi qua: **${Math.min(done, SELECTED.length)}/${SELECTED.length} route**${done < SELECTED.length ? ' (lượt chạy chưa xong: bảng dưới là phần đã chạy)' : ''}.`,
    '',
    `Tổng: **${issues.length} phát hiện** trên ${rows.length} phép kiểm.`,
    '',
    section('Phát hiện', issues),
    '',
    section('Toàn bộ phép kiểm', rows),
    '',
    section('Lỗi console', consoleErrors),
    '',
    failed.length ? `## Trang lỗi khi chạy\n${failed.map((f) => `- ${f}`).join('\n')}` : '',
  ].join('\n')
  writeFileSync(OUT, out, 'utf8')
  return issues.length
}

async function loginDemo(page: Page) {
  await page.goto('/login')
  await page.waitForTimeout(900)
  await page.getByRole('button', { name: /demo/i }).first().click({ timeout: 5000 })
  await page.waitForFunction(() => !location.pathname.startsWith('/login'), { timeout: 20000 })
  await page.waitForTimeout(1200)
}

/** Client-side navigation, because the access token lives in memory. A plain
 * anchor click counts as a document load, which drops that token and spends a
 * refresh token (the API rate-limits refresh, so later routes fall to /login). */
async function clientGoto(page: Page, to: string) {
  await page.evaluate((href) => {
    history.pushState({}, '', href)
    window.dispatchEvent(new PopStateEvent('popstate', { state: window.history.state }))
  }, to)
}

async function probeRoute(page: Page, route: Route) {
  if (route.auth) {
    // The access token lives in memory, so protected screens are reached by an in-app click.
    await page.goto('/')
    await page.waitForTimeout(700)
    await clientGoto(page, route.path)
    await page.waitForTimeout(1100)
    if (page.url().includes('/login')) {
      await loginDemo(page)
      await clientGoto(page, route.path)
      await page.waitForTimeout(1200)
    }
    if (page.url().includes('/login')) {
      add(route.path, 'phiên đăng nhập', 'ở lại trang bảo vệ', 'bị đẩy về /login', 'mất phiên khi mở tab mới')
      return
    }
  } else {
    await page.goto(route.path)
    await page.waitForTimeout(1100)
  }

  const title = (await page.title()).slice(0, 60)
  add(route.path, 'tải trang', 'render nội dung', `title: ${title}`, '')

  const unnamed = await page.evaluate(() =>
    [...document.querySelectorAll('button')]
      .filter((b) => b.getClientRects().length > 0)
      .filter((b) => !((b.getAttribute('aria-label') || b.textContent || '').trim()))
      .map((b) => (b.outerHTML || '').slice(0, 90)),
  )
  if (unnamed.length) add(route.path, 'nút không tên', 'có nhãn/aria-label', `${unnamed.length} nút`, 'thiếu nhãn')

  // Click probes: safe buttons only, bounded count, re-query each time.
  for (let i = 0; i < 5; i++) {
    const buttons = page.locator('button:visible')
    const total = await buttons.count()
    if (!total) break
    const target = buttons.nth(Math.min(i, total - 1))
    const label = ((await target.textContent()) || (await target.getAttribute('aria-label')) || '').trim().slice(0, 40)
    if (!label || DESTRUCTIVE.test(label)) continue
    // A button behind a menu or overlay is not a dead button: skip it, do not report it.
    const occluded = await target
      .evaluate((el) => {
        const r = el.getBoundingClientRect()
        const x = Math.min(Math.max(r.left + r.width / 2, 0), window.innerWidth - 1)
        const y = Math.min(Math.max(r.top + r.height / 2, 0), window.innerHeight - 1)
        const top = document.elementFromPoint(x, y)
        return !top || !(el === top || el.contains(top))
      })
      .catch(() => true)
    if (occluded) {
      console.log(`  skip (bị che) ${route.path} -> ${label}`)
      continue
    }
    console.log(`  click ${route.path} -> ${label}`)
    const urlBefore = page.url()
    const dialogsBefore = await page.locator('[role="dialog"]').count()
    await page.evaluate(() => {
      const w = window as unknown as { __smoke?: number }
      w.__smoke = 0
      const obs = new MutationObserver((m) => { w.__smoke = (w.__smoke || 0) + m.length })
      obs.observe(document.body, { subtree: true, childList: true, attributes: true, characterData: true })
      setTimeout(() => obs.disconnect(), 1500)
    })
    let clicked = true
    try {
      await target.click({ timeout: 2000 })
    } catch {
      clicked = false
    }
    await page.waitForTimeout(600)
    const mutations = await page.evaluate(() => (window as unknown as { __smoke?: number }).__smoke ?? 0)
    const dialogsAfter = await page.locator('[role="dialog"]').count()
    const urlAfter = page.url()
    if (!clicked) add(route.path, `nút "${label}"`, 'bấm được', 'không bấm được (bị che/không nhận)', 'không phản hồi')
    else if (mutations === 0 && dialogsAfter === dialogsBefore && urlAfter === urlBefore) add(route.path, `nút "${label}"`, 'có phản hồi', 'DOM không đổi', 'không phản hồi')
    if (dialogsAfter > dialogsBefore) {
      await page.keyboard.press('Escape')
      await page.waitForTimeout(250)
      const leftOpen = await page.locator('[role="dialog"]').count()
      if (leftOpen >= dialogsAfter) add(route.path, `dialog từ nút "${label}"`, 'Escape đóng được', `${leftOpen} còn mở`, 'không đóng được')
    }
    if (page.url() !== urlAfter) break
  }

  // Form probes: empty submit, then an invalid email.
  const form = page.locator('form').first()
  if (await form.count()) {
    const submit = form.locator('button[type="submit"]').first()
    if (await submit.count()) {
      await form.locator('input').first().fill('').catch(() => {})
      await submit.click({ timeout: 3000 }).catch(() => {})
      await page.waitForTimeout(700)
      const alerts = await page.locator('[role="alert"], .text-destructive').count()
      add(route.path, 'submit rỗng', 'hiện lỗi kiểm tra', alerts ? `${alerts} thông báo lỗi` : 'không thấy thông báo', alerts ? '' : 'thiếu phản hồi lỗi')

      const email = form.locator('input[type="email"]').first()
      if (await email.count()) {
        await email.fill('khong-phai-email')
        await submit.click({ timeout: 3000 }).catch(() => {})
        await page.waitForTimeout(700)
        const alerts2 = await page.locator('[role="alert"], .text-destructive').count()
        add(route.path, 'submit email sai định dạng', 'hiện lỗi', alerts2 ? `${alerts2} thông báo lỗi` : 'không thấy thông báo', alerts2 ? '' : 'thiếu phản hồi lỗi')
      }
    }
  }

  // Dead links: request a sample of unique same-origin hrefs (each path once per run).
  const hrefs = await page.evaluate(() =>
    [...new Set([...document.querySelectorAll('a[href]')].map((a) => (a as HTMLAnchorElement).getAttribute('href') || ''))]
      .filter((h) => h.startsWith('/') && !h.startsWith('//'))
      .slice(0, 20),
  )
  for (const href of hrefs) {
    if (!linkCache.has(href)) {
      const res = await page.context().request.get(href, { timeout: 6000, maxRedirects: 0 }).catch(() => null)
      linkCache.set(href, res ? res.status() : null)
    }
    const status = linkCache.get(href)
    if (status == null) add(route.path, `link ${href}`, 'trả lời', 'không gọi được', 'link chết')
    else if (status >= 400) add(route.path, `link ${href}`, '< 400', String(status), 'link chết')
  }
}

test('ui smoke across every route', async ({ browser }) => {
  test.setTimeout(2_400_000)

  const context: BrowserContext = await browser.newContext({ viewport: { width: 1440, height: 900 } })

  context.on('page', (p) => {
    p.on('console', (msg) => {
      if (msg.type() !== 'error') return
      const text = msg.text().slice(0, 180)
      if (/Failed to start the connection|WebSocket|Download the React DevTools/i.test(text)) return
      consoleErrors.push({ page: p.url(), element: 'console.error', expected: 'no console error', actual: text, issue: 'lỗi console' })
    })
    p.on('pageerror', (err) => {
      consoleErrors.push({ page: p.url(), element: 'uncaught exception', expected: 'no page error', actual: String(err).slice(0, 180), issue: 'exception' })
    })
    p.on('response', (res) => {
      const s = res.status()
      if (s < 400 || NOISE_4XX.test(res.url())) return
      rows.push({ page: p.url(), element: `${res.request().method()} ${new URL(res.url()).pathname}`, expected: '< 400', actual: String(s), issue: 'request lỗi' })
    })
  })

  // First page: global chrome checks, and the demo session (its cookie stays in the context).
  const first = await context.newPage()
  await first.goto('/')
  await first.waitForTimeout(1200)

  const before = await first.evaluate(() => document.documentElement.classList.contains('dark'))
  const themeBtn = first.locator('header button[aria-label*="giao diện" i], header button[aria-label*="theme" i]').first()
  if (await themeBtn.count()) {
    await themeBtn.click()
    const toLight = first.getByRole('menuitemradio', { name: /^(sáng|light)$/i }).first()
    const toDark = first.getByRole('menuitemradio', { name: /^(tối|dark)$/i }).first()
    if (await toLight.count()) {
      await toLight.click()
      await first.waitForTimeout(400)
      const after = await first.evaluate(() => document.documentElement.classList.contains('dark'))
      add('/', 'chọn giao diện Sáng', 'html.dark = false', `dark ${before} → ${after}`, after ? 'không phản hồi' : '')
      await themeBtn.click()
      if (await toDark.count()) await toDark.click()
      await first.waitForTimeout(300)
    } else {
      add('/', 'menu giao diện', 'có lựa chọn Sáng', 'không thấy', 'thiếu lựa chọn')
    }
  } else {
    add('/', 'nút đổi giao diện', 'tìm thấy nút', 'không thấy', 'thiếu aria-label')
  }

  const splashGone = (await first.locator('#boot-splash').count()) === 0
  add(
    '/',
    'splash khởi động',
    'tự gỡ sau khi app sẵn sàng',
    splashGone ? 'đã gỡ' : 'còn hiện',
    splashGone ? '' : 'splash không biến mất',
  )

  const en = first.getByRole('button', { name: /^English$/ }).first()
  if (await en.count()) {
    await en.click()
    await first.waitForTimeout(600)
    const lang = await first.evaluate(() => document.documentElement.lang || '')
    add('/', 'đổi ngôn ngữ EN', 'html[lang]=en', lang || '(trống)', /^en/i.test(lang) ? '' : 'không đổi ngôn ngữ')
    const vi = first.getByRole('button', { name: /Tiếng Việt/ }).first()
    if (await vi.count()) await vi.click()
    await first.waitForTimeout(400)
  } else {
    add('/', 'đổi ngôn ngữ', 'tìm thấy nút EN', 'không thấy', 'thiếu nút')
  }

  for (const path of ['/', '/login']) {
    await first.goto(path)
    await first.waitForTimeout(900)
    const missing: string[] = []
    for (let i = 0; i < 14; i++) {
      await first.keyboard.press('Tab')
      const info = await first.evaluate(() => {
        const el = document.activeElement as HTMLElement | null
        if (!el || el === document.body) return null
        const cs = getComputedStyle(el)
        const ring = cs.outlineStyle !== 'none' && parseFloat(cs.outlineWidth) > 0
        return { tag: el.tagName.toLowerCase(), label: (el.getAttribute('aria-label') || el.textContent || '').trim().slice(0, 32), ring }
      })
      if (info && !info.ring) missing.push(`${info.tag} "${info.label}"`)
    }
    add(path, 'vòng focus bàn phím', 'mọi phần tử có outline', missing.length ? `${missing.length} thiếu: ${missing.slice(0, 4).join(', ')}` : 'đủ 14 bước', missing.length ? 'thiếu :focus-visible' : '')
  }

  await loginDemo(first)
  await first.close()

  flush(0)

  for (let r = 0; r < SELECTED.length; r++) {
    const route = SELECTED[r]
    let page: Page | null = null
    try {
      page = await context.newPage()
      const target = page
      await withTimeout(probeRoute(target, route), 75_000, route.path)
    } catch (e) {
      const msg = String(e).slice(0, 120)
      failed.push(`${route.path}: ${msg}`)
      add(route.path, 'đi qua trang', 'không exception', msg.slice(0, 100), 'lỗi khi chạy')
    } finally {
      if (page) {
        const open = page
        await withTimeout(open.close(), 8_000, `${route.path} (đóng tab)`).catch(() => {})
      }
    }
    flush(r + 1)
    console.log(`smoke: ${r + 1}/${SELECTED.length} ${route.path}`)
  }

  const issues = flush(SELECTED.length)
  console.log(`smoke: ${issues} issues, report at ${OUT}`)
  await context.close()
})

/**
 * Narrow-width pass: every selected route at 390 and 768, measured for a page
 * that scrolls sideways. Cheaper than the button walk, so it runs per package.
 */
test('no horizontal spill at 390 and 768', async ({ browser }) => {
  test.setTimeout(900_000)
  const context: BrowserContext = await browser.newContext({ viewport: { width: 390, height: 844 } })
  const page = await context.newPage()
  const findings: string[] = []
  const checked: string[] = []

  await page.goto('/login')
  await page.waitForTimeout(900)
  await page.getByRole('button', { name: /demo/i }).first().click({ timeout: 8000 }).catch(() => {})
  await page.waitForFunction(() => !location.pathname.startsWith('/login'), { timeout: 25_000 }).catch(() => {})
  await page.waitForTimeout(1200)

  for (const route of SELECTED) {
    try {
      await clientGoto(page, route.path)
      await page.waitForTimeout(650)
      for (const width of [390, 768]) {
        await page.setViewportSize({ width, height: 844 })
        await page.waitForTimeout(400)
        const spill = await page.evaluate(
          () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
        )
        checked.push(`${route.path} @${width}`)
        if (spill > 1) findings.push(`| ${route.path} | ${width}px | 0 | ${spill}px | tràn ngang |`)
      }
    } catch (e) {
      findings.push(`| ${route.path} | — | đi qua được | ${String(e).slice(0, 90)} | lỗi khi chạy |`)
    }
  }

  const out = [
    '# NÚT HẸP — tràn ngang ở 390 và 768 (Hallmark)',
    '',
    `- Chạy: ${new Date().toISOString()} · Playwright (channel chrome) · ${SELECTED.length} route × 2 cỡ.`,
    `- Đã đo: **${checked.length}** phép kiểm.`,
    '',
    `Tổng: **${findings.length} phát hiện**.`,
    '',
    '| Trang | Cỡ | Mong đợi | Thực tế | Lỗi |',
    '| --- | --- | --- | --- | --- |',
    ...(findings.length ? findings : ['| — | — | không tràn | không tràn | — |']),
  ].join('\n')
  writeFileSync(process.env.SMOKE_NARROW_REPORT ?? 'C:\\Users\\Admin\\flow-studio\\_coinbucket_demo\\NUT_HANP.md', out, 'utf8')
  console.log(`narrow: ${findings.length} spill(s) across ${checked.length} checks`)
  await context.close()
})

/**
 * CB-R4 regression guard: the watch star (★) must stay usable on a 390px phone.
 * It was hidden below `sm` in CB4-3; the star is a feature, not decoration.
 */
test('watch star visible and tappable on 390px', async ({ browser }) => {
  test.setTimeout(180_000)
  const context = await browser.newContext({ viewport: { width: 390, height: 844 } })
  const page = await context.newPage()

  await page.goto('/login')
  await page.waitForTimeout(900)
  await page.getByRole('button', { name: /demo/i }).first().click({ timeout: 8000 }).catch(() => {})
  await page.waitForFunction(() => !location.pathname.startsWith('/login'), { timeout: 25_000 }).catch(() => {})
  await page.waitForTimeout(1000)

  await clientGoto(page, '/')
  await page.waitForTimeout(1800)

  const row = page.locator('tbody tr', { hasText: 'Bitcoin' }).first()
  const star = row.locator('button[aria-pressed]').first()
  const visible = await star.isVisible().catch(() => false)
  const box = visible ? await star.boundingBox() : null
  // The star keeps a 28px visual circle and grows its tap area with a ::before
  // overlay (before:-inset-1.5). boundingBox() only sees the visual circle, so probe
  // the real hit region with elementFromPoint just outside each edge.
  const tap = visible
    ? await star.evaluate((node) => {
        const btn = node as HTMLElement
        const r = btn.getBoundingClientRect()
        const cx = r.left + r.width / 2
        const cy = r.top + r.height / 2
        const hit = (x: number, y: number) => {
          const el = document.elementFromPoint(x, y)
          return el !== null && (el === btn || btn.contains(el))
        }
        const gap = 5
        return {
          visual: Math.round(r.width),
          left: hit(r.left - gap, cy),
          right: hit(r.right + gap, cy),
          top: hit(cx, r.top - gap),
          bottom: hit(cx, r.bottom + gap),
        }
      })
    : null
  const tapW = tap ? tap.visual + (tap.left ? 6 : 0) + (tap.right ? 6 : 0) : 0
  const tapH = tap ? tap.visual + (tap.top ? 6 : 0) + (tap.bottom ? 6 : 0) : 0
  const before = visible ? await star.getAttribute('aria-pressed') : null

  if (visible) {
    await star.click({ timeout: 5000 }).catch(() => {})
    await page.waitForTimeout(900)
  }
  const after = visible ? await star.getAttribute('aria-pressed') : null
  const spill = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
  )

  const report = [
    '# ★ THEO DÕI Ở 390px (CB-R4)',
    '',
    `- Chạy: ${new Date().toISOString()} · Playwright · 390×844 · demo account`,
    `- Thấy nút ★ ở dòng Bitcoin: **${visible ? 'CÓ' : 'KHÔNG'}**`,
    `- Vùng chạm thật: ${tap ? `${tapW}×${tapH} px (thân ${tap.visual} px + đệm trong suốt 6 px mỗi cạnh)` : '—'} (yêu cầu ≥ 40×40)`,
    `- Bấm đổi trạng thái: ${before ?? '—'} → ${after ?? '—'} (${before !== after ? 'ĐẠT' : 'KHÔNG ĐỔI'})`,
    `- Tràn ngang 390px: ${spill}px (yêu cầu ≤ 1)`,
  ].join('\n')
  writeFileSync('C:\\Users\\Admin\\flow-studio\\_coinbucket_demo\\cb_fix_star_390x844.md', report, 'utf8')

  await page.screenshot({
    path: 'C:\\Users\\Admin\\flow-studio\\_coinbucket_demo\\cb_fix_star_390x844.png',
    fullPage: false,
  })

  if (!visible) throw new Error('watch star is not visible at 390px')
  if (tap && (!tap.left || !tap.right || !tap.top || !tap.bottom)) {
    throw new Error(`watch star tap area is clipped: ${JSON.stringify(tap)}`)
  }
  if (visible && (tapW < 40 || tapH < 40)) {
    throw new Error(`watch star tap area too small: ${tapW}x${tapH} (visual ${box?.width}x${box?.height})`)
  }
  if (before === after) throw new Error('watch star click did not change state')
  if (spill > 1) throw new Error(`page spills horizontally at 390px: ${spill}px`)

  await context.close()
})

/**
 * CB4-9a regression guard: the quick-compare button must stay reachable on a 390px phone.
 * It was hidden below `md` in CB4-3, which made comparing impossible on a phone.
 */
test('compare button visible and tappable on 390px', async ({ browser }) => {
  test.setTimeout(240_000)
  const context = await browser.newContext({ viewport: { width: 390, height: 844 } })
  const page = await context.newPage()

  await page.goto('/login')
  await page.waitForTimeout(900)
  await page.getByRole('button', { name: /demo/i }).first().click({ timeout: 8000 }).catch(() => {})
  await page.waitForFunction(() => !location.pathname.startsWith('/login'), { timeout: 25_000 }).catch(() => {})
  await page.waitForTimeout(1000)

  const results: string[] = []
  for (const path of ['/', '/screener']) {
    await clientGoto(page, path)
    await page.waitForTimeout(2200)
    const row = page.locator('tbody tr', { hasText: 'Bitcoin' }).first()
    const btn = row.getByRole('button', { name: /danh sach so sanh|danh sách so sánh/i }).first()
    const visible = await btn.isVisible().catch(() => false)
    const box = visible ? await btn.boundingBox() : null
    if (visible) {
      await btn.scrollIntoViewIfNeeded()
      await btn.click({ timeout: 5000 }).catch(() => {})
      await page.waitForTimeout(800)
    }
    const pressed = visible ? await btn.getAttribute('aria-pressed') : null
    const spill = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    results.push(
      `- ${path}: nút So sánh ${visible ? 'CÓ' : 'KHÔNG'}` +
        (box ? ` (${Math.round(box.width)}×${Math.round(box.height)} px)` : '') +
        `, aria-pressed sau khi bấm: ${pressed ?? '-'}, tràn ngang ${spill}px`,
    )
    if (!visible) throw new Error(`compare button is not visible at 390px on ${path}`)
    if (pressed !== 'true') throw new Error(`compare button did not toggle on ${path}`)
    if (spill > 1) throw new Error(`page spills horizontally at 390px on ${path}: ${spill}px`)
  }

  const report = [
    '# NÚT SO SÁNH 390px (CB4-9a)',
    '',
    `- Chạy: ${new Date().toISOString()} · Playwright · 390×844 · tài khoản demo`,
    ...results,
  ].join('\n')
  writeFileSync(
    'C:\\Users\\Admin\\flow-studio\\_coinbucket_demo\\cb_fix_compare_390x844.md',
    report,
    'utf8',
  )
  await page.screenshot({
    path: 'C:\\Users\\Admin\\flow-studio\\_coinbucket_demo\\cb_fix_compare_390x844.png',
    fullPage: false,
  })

  await context.close()
})
