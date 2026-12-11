import { createFileRoute } from '@tanstack/react-router'

import { ComplianceRedirectNotice } from '@/features/market/components/compliance-redirect-notice'
import { seoMeta } from '@/lib/seo'

export const Route = createFileRoute('/trade/$pair')({
  head: () =>
    seoMeta({
      title: 'Thông báo tuân thủ | CoinBucket',
      description: 'CoinBucket vận hành như nền tảng tra cứu dữ liệu và nghiên cứu thị trường tiền mã hóa phi lưu ký.',
      noIndex: true,
    }),
  component: TradePairCompliancePage,
})

function TradePairCompliancePage() {
  return <ComplianceRedirectNotice />
}
