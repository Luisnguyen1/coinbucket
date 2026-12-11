import {
  Activity,
  BarChart3,
  BookOpen,
  Gauge,
  Layers,
  ShieldAlert,
} from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'

type MethodologySection = {
  id: string
  icon: typeof Activity
  titleKey:
    | 'analyst.methodologyModal.rsiTitle'
    | 'analyst.methodologyModal.macdTitle'
    | 'analyst.methodologyModal.bbTitle'
    | 'analyst.methodologyModal.riskTitle'
    | 'analyst.methodologyModal.tokenomicsTitle'
  formula: string
  descKey:
    | 'analyst.methodologyModal.rsiDesc'
    | 'analyst.methodologyModal.macdDesc'
    | 'analyst.methodologyModal.bbDesc'
    | 'analyst.methodologyModal.riskDesc'
    | 'analyst.methodologyModal.tokenomicsDesc'
}

const METHODOLOGY_SECTIONS: MethodologySection[] = [
  {
    id: 'rsi',
    icon: Gauge,
    titleKey: 'analyst.methodologyModal.rsiTitle',
    formula: 'RSI(14) = 100 - 100 / (1 + RS), RS = AvgGain(14) / AvgLoss(14)',
    descKey: 'analyst.methodologyModal.rsiDesc',
  },
  {
    id: 'macd',
    icon: Activity,
    titleKey: 'analyst.methodologyModal.macdTitle',
    formula: 'MACD = EMA(12) - EMA(26) · Signal = EMA(9, MACD) · Hist = MACD - Signal',
    descKey: 'analyst.methodologyModal.macdDesc',
  },
  {
    id: 'bollinger',
    icon: Layers,
    titleKey: 'analyst.methodologyModal.bbTitle',
    formula: 'Upper/Lower = SMA(20) ± 2σ · %B = (Price - Lower) / (Upper - Lower)',
    descKey: 'analyst.methodologyModal.bbDesc',
  },
  {
    id: 'risk',
    icon: ShieldAlert,
    titleKey: 'analyst.methodologyModal.riskTitle',
    formula: 'σ_ann = σ_period × √N · MaxDD = min((P - Peak) / Peak) · Sharpe ≈ R_ann / σ_ann',
    descKey: 'analyst.methodologyModal.riskDesc',
  },
  {
    id: 'tokenomics',
    icon: BarChart3,
    titleKey: 'analyst.methodologyModal.tokenomicsTitle',
    formula: 'Liquidity = Vol(24h) / MCap × 100% · Dilution = FDV / MCap',
    descKey: 'analyst.methodologyModal.tokenomicsDesc',
  },
]

/**
 * Floating methodology reference dialog explaining the 5 quantitative & fundamental
 * models powering CoinBucket indicators and AI research context.
 */
export function MethodologyDialog({
  open,
  onOpenChange,
}: {
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { t } = useTranslation()

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <BookOpen aria-hidden className="size-5 text-link" />
            {t('analyst.methodologyModal.title')}
          </DialogTitle>
          <DialogDescription>{t('analyst.methodologyModal.subtitle')}</DialogDescription>
        </DialogHeader>

        <div className="flex max-h-[60vh] flex-col gap-3 overflow-y-auto pr-1">
          {METHODOLOGY_SECTIONS.map((section) => {
            const Icon = section.icon
            return (
              <section
                key={section.id}
                className="flex flex-col gap-1.5 rounded-lg border bg-card p-3.5"
              >
                <h3 className="flex items-center gap-2 text-sm font-semibold text-foreground">
                  <Icon aria-hidden className="size-4 text-link" />
                  <span>{t(section.titleKey)}</span>
                </h3>
                <code className="rounded-md border bg-background/60 px-2.5 py-1.5 font-mono text-xs text-link tabular-nums">
                  {section.formula}
                </code>
                <p className="text-xs leading-relaxed text-muted-foreground">
                  {t(section.descKey)}
                </p>
              </section>
            )
          })}
        </div>

        <DialogFooter className="items-center justify-between gap-3 border-t pt-3 sm:justify-between">
          <p className="text-[11px] leading-snug text-muted-foreground">
            {t('analyst.disclaimer')}
          </p>
          <DialogClose asChild>
            <Button type="button" variant="outline" size="sm">
              {t('analyst.methodologyModal.close')}
            </Button>
          </DialogClose>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
