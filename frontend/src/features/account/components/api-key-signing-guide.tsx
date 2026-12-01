import { ChevronDown } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { CopyButton } from './copy-button'

/**
 * Compact request-signing instructions mirroring docs/api-keys.md (SEC-005): the canonical
 * string, the three headers and a short example. The canonical string is code, not copy —
 * mono is the reserved voice for exactly this (DESIGN.md).
 */
export function ApiKeySigningGuide() {
  const { t } = useTranslation()

  const example = ['<timestamp>', 'GET', '/api/market/coins?page=1', 'e3b0c442…b7852b855'].join(
    '\\n',
  )

  const canonical = '{timestamp}\\n{METHOD}\\n{pathAndQuery}\\n{sha256Hex(body)}'

  return (
    <details className="group rounded-xl border bg-card">
      <summary className="flex cursor-pointer list-none items-center justify-between gap-2 px-5 py-4 text-sm font-medium [&::-webkit-details-marker]:hidden">
        {t('account.apiKeys.signing.title')}
        <ChevronDown
          aria-hidden
          className="size-4 shrink-0 text-muted-foreground transition-transform group-open:rotate-180"
        />
      </summary>
      <div className="flex flex-col gap-4 border-t px-5 py-4 text-sm">
        <p className="text-muted-foreground">{t('account.apiKeys.signing.description')}</p>
        <div className="flex flex-col gap-1.5">
          <div className="flex items-center justify-between gap-2">
            <span className="font-medium">{t('account.apiKeys.signing.canonical')}</span>
            <CopyButton
              size="sm"
              value={canonical.replaceAll('\\n', '\n')}
              label={t('account.apiKeys.signing.canonical')}
            >
              {t('account.common.copy')}
            </CopyButton>
          </div>
          <pre className="overflow-x-auto rounded-lg bg-muted p-3 font-mono text-xs whitespace-pre">
            {canonical}
          </pre>
        </div>
        <div className="flex flex-col gap-1.5">
          <span className="font-medium">{t('account.apiKeys.signing.example')}</span>
          <pre className="overflow-x-auto rounded-lg bg-muted p-3 font-mono text-xs whitespace-pre">
            {example}
          </pre>
        </div>
        <p className="text-xs text-muted-foreground">
          <a href="/docs/api-keys.md" target="_blank" rel="noreferrer" className="underline underline-offset-4">
            {t('account.apiKeys.signing.docsLink')}
          </a>
        </p>
      </div>
    </details>
  )
}
