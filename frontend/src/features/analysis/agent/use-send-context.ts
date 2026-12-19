import { useQueryClient } from '@tanstack/react-query'
import { useMemo } from 'react'
import { useTranslation } from 'react-i18next'

import { alertKeys } from '@/features/alerts/api/alerts-api'
import { marketKeys } from '@/features/market/api/market-api'
import { normalizeLanguage } from '@/lib/i18n'

import type { SendContext } from './agent-store'

/** Language, cache refresh and error texts handed to the store when sending. */
export function useSendContext(): SendContext {
  const { t, i18n } = useTranslation()
  const queryClient = useQueryClient()
  const language = normalizeLanguage(i18n.language)
  return useMemo(
    () => ({
      language,
      onMutated: (kind) => {
        void queryClient.invalidateQueries({
          queryKey: kind === 'watchlist' ? marketKeys.watchlist() : alertKeys.all,
        })
      },
      messages: { network: t('agent.networkError'), rateLimited: t('agent.rateLimited') },
    }),
    [language, queryClient, t],
  )
}
