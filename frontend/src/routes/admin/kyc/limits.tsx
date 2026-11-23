import { createFileRoute } from '@tanstack/react-router'

import { LimitsEditorPage } from '@/features/admin/components/kyc/limits-editor'

export const Route = createFileRoute('/admin/kyc/limits')({
  component: LimitsEditorPage,
})
