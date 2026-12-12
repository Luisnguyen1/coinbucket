import { useTranslation } from 'react-i18next'

/**
 * Page-level pending state for the router (`defaultPendingComponent`): the brand
 * mark plus one thin amber bar, inside the content column so the header and footer
 * stay put. A 2px bar runs along the top edge of the viewport. Partial-data waits
 * keep their skeleton; this is only for a whole page that is not ready yet.
 */
export function BrandLoader() {
  const { t } = useTranslation()

  return (
    <>
      <div aria-hidden className="brand-loader-topline" />
      <div role="status" aria-label={t('common.loading')} className="brand-loader">
        <svg aria-hidden viewBox="0 0 48 48" className="brand-loader-mark">
          <circle cx="24" cy="24" r="21" fill="var(--primary)" />
          <circle cx="24" cy="24" r="14.5" fill="none" stroke="var(--background)" strokeWidth="3" />
          <rect x="17" y="21.5" width="14" height="5" rx="2.5" fill="var(--background)" />
        </svg>
        <span aria-hidden className="brand-loader-bar">
          <span />
        </span>
      </div>
    </>
  )
}
