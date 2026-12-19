import { chromium } from '@playwright/test'
import { mkdirSync, readFileSync, readdirSync, existsSync, writeFileSync } from 'node:fs'
import { pathToFileURL } from 'node:url'

/**
 * Side-by-side "before | after" sheets for one package.
 *   $env:AFTER_DIR='...\after\cb41'; $env:COMPARE_DIR='...\compare'; $env:TAG='cb41'
 *   node e2e/compose.mjs
 */

const BEFORE = process.env.BEFORE_DIR ?? 'C:\\Users\\Admin\\flow-studio\\_coinbucket_demo\\before'
const AFTER = process.env.AFTER_DIR ?? 'C:\\Users\\Admin\\flow-studio\\_coinbucket_demo\\after\\cb41'
const OUT = process.env.COMPARE_DIR ?? 'C:\\Users\\Admin\\flow-studio\\_coinbucket_demo\\compare'
const TAG = process.env.TAG ?? 'cb41'

const b64 = (file) => `data:image/png;base64,${readFileSync(file).toString('base64')}`

const shots = readdirSync(AFTER).filter((f) => f.endsWith('.png') && !f.startsWith('_'))
const pairs = []
for (const name of shots) {
  const before = `${BEFORE}\\${name}`
  if (!existsSync(before)) continue
  pairs.push({ name: name.replace(/\.png$/, ''), before, after: `${AFTER}\\${name}` })
}

const html = (p) => `<!doctype html><meta charset="utf-8">
<body style="margin:0;background:#0b0c0e;color:#e7e8ea;font:600 13px/1.2 'Segoe UI',sans-serif">
  <div style="display:flex;gap:8px;padding:8px;width:max-content">
    <figure style="margin:0"><figcaption style="padding:4px 2px">TRƯỚC — ${p.name}</figcaption>
      <img src="${b64(p.before)}" style="display:block;width:960px"></figure>
    <figure style="margin:0"><figcaption style="padding:4px 2px">SAU — ${TAG}</figcaption>
      <img src="${b64(p.after)}" style="display:block;width:960px"></figure>
  </div>`

mkdirSync(OUT, { recursive: true })
// setContent() inherits the blank document's encoding and mangles "TRƯỚC"; a UTF-8 file keeps it.
const sheet = `${OUT}\\._sheet_${TAG}.html`
const browser = await chromium.launch({ channel: 'chrome' })
const context = await browser.newContext({ viewport: { width: 1960, height: 800 } })
const page = await context.newPage()
for (const p of pairs) {
  writeFileSync(sheet, html(p), 'utf8')
  await page.goto(pathToFileURL(sheet).href, { waitUntil: 'load' })
  await page.waitForTimeout(120)
  await page.screenshot({ path: `${OUT}\\${TAG}_${p.name}.png`, fullPage: true })
  console.log(`compare ${TAG}_${p.name}`)
}
await context.close()
await browser.close()
if (existsSync(sheet)) writeFileSync(sheet, '')
console.log(`compose done: ${pairs.length} pairs -> ${OUT}`)
