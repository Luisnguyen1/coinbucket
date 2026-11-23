import { useMutation } from '@tanstack/react-query'

import { privacyApi } from '../api/account-api'

/** Downloads the account data export as a JSON file (the endpoint returns the DTO). */
export function useDataExport() {
  return useMutation({
    mutationFn: async () => {
      const export_ = await privacyApi.exportData()
      const blob = new Blob([JSON.stringify(export_, null, 2)], { type: 'application/json' })
      const url = URL.createObjectURL(blob)
      const anchor = document.createElement('a')
      anchor.href = url
      const date = new Date(export_.generatedAt)
      const stamp = Number.isNaN(date.getTime()) ? 'export' : date.toISOString().slice(0, 10)
      anchor.download = `coinbucket-data-export-${stamp}.json`
      document.body.append(anchor)
      anchor.click()
      anchor.remove()
      URL.revokeObjectURL(url)
      return export_
    },
  })
}

export function useCloseAccount() {
  return useMutation({
    mutationFn: ({ password, confirmation }: { password: string; confirmation: string }) =>
      privacyApi.closeAccount(password, confirmation),
  })
}
