import { cn } from '@/lib/utils'

/**
 * Uniform panel chrome for the trading terminal: 32px header row, optional
 * lucide glyph + title left, controls right. Every panel (book, trades,
 * chart, orders, pairs) uses it so the grid reads as one instrument.
 */
export function PanelHeader({
  title,
  icon,
  actions,
  className,
}: {
  title: string
  icon?: React.ReactNode
  actions?: React.ReactNode
  className?: string
}) {
  return (
    <header
      className={cn(
        'flex h-8 shrink-0 items-center gap-1.5 border-b px-2.5 text-xs leading-none font-medium',
        className,
      )}
    >
      {icon}
      <span>{title}</span>
      {actions ? <div className="ml-auto flex items-center gap-1">{actions}</div> : null}
    </header>
  )
}
