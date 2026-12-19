import { useNavigate } from '@tanstack/react-router'
import {
  Activity,
  ArrowLeftRight,
  ArrowRight,
  Bell,
  BellOff,
  BellPlus,
  Brain,
  Calculator,
  ChartLine,
  Check,
  ChevronDown,
  CircleAlert,
  Copy,
  Download,
  ExternalLink,
  Funnel,
  GitCompareArrows,
  Globe,
  Info,
  Layers,
  ListOrdered,
  LoaderCircle,
  RotateCcw,
  Search,
  Sparkles,
  Star,
  Wrench,
  type LucideIcon,
} from 'lucide-react'
import { memo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Button } from '@/components/ui/button'
import { CoinIcon } from '@/features/market/components/coin-icon'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import type { AgentCoinCard, AgentLink, AgentMessage, AgentToolStep } from '../agent/agent-types'
import { MarkdownView } from './markdown-view'

const TOOL_ICONS: Record<string, LucideIcon> = {
  search_coins: Search,
  get_coin_overview: Info,
  analyze_coin: Activity,
  compare_coins: GitCompareArrows,
  get_price_history: ChartLine,
  get_market_overview: Globe,
  get_market_sentiment: Activity,
  screen_coins: Funnel,
  list_coins: ListOrdered,
  get_categories: Layers,
  convert_amount: ArrowLeftRight,
  calculate_profit_loss: Calculator,
  open_page: ExternalLink,
  get_my_watchlist: Star,
  update_watchlist: Star,
  list_my_price_alerts: Bell,
  create_price_alert: BellPlus,
  delete_price_alert: BellOff,
}

export function UserBubble({ message }: { message: AgentMessage }) {
  return (
    <div className="flex justify-end">
      <div className="max-w-[85%] rounded-2xl rounded-br-md bg-primary/12 px-4 py-2.5 text-sm leading-relaxed whitespace-pre-wrap text-foreground ring-1 ring-primary/20">
        {message.content}
      </div>
    </div>
  )
}

function StepRow({ step }: { step: AgentToolStep }) {
  const Icon = TOOL_ICONS[step.name] ?? Wrench
  return (
    <li className="flex items-start gap-2.5 py-1">
      <span
        className={cn(
          'mt-0.5 flex size-5 shrink-0 items-center justify-center rounded-full',
          step.status === 'running' && 'bg-primary/15 text-link',
          step.status === 'done' && 'bg-up/15 text-up',
          step.status === 'error' && 'bg-down/15 text-down',
        )}
      >
        {step.status === 'running' ? (
          <LoaderCircle aria-hidden className="size-3 animate-spin motion-reduce:animate-none" />
        ) : step.status === 'error' ? (
          <CircleAlert aria-hidden className="size-3" />
        ) : (
          <Icon aria-hidden className="size-3" />
        )}
      </span>
      <div className="min-w-0 flex-1">
        <p className="truncate text-xs font-medium text-foreground/90">{step.label}</p>
        {step.summary && (
          <p
            className={cn(
              'truncate text-[11px]',
              step.status === 'error' ? 'text-down' : 'text-muted-foreground',
            )}
          >
            {step.summary}
          </p>
        )}
      </div>
      {step.durationMs != null && (
        <span className="shrink-0 pt-0.5 text-[10px] text-muted-foreground tabular-nums">
          {step.durationMs < 1000
            ? `${step.durationMs}ms`
            : `${(step.durationMs / 1000).toFixed(1)}s`}
        </span>
      )}
    </li>
  )
}

/** Collapsible "work log" of tool calls: open while the agent works, folded once it answers. */
function WorkLog({ steps, streaming }: { steps: AgentToolStep[]; streaming: boolean }) {
  const { t } = useTranslation()
  const [override, setOverride] = useState<boolean | null>(null)
  const open = override ?? streaming
  const running = steps.some((s) => s.status === 'running')

  return (
    <div className="rounded-xl border bg-muted/25">
      <button
        type="button"
        onClick={() => setOverride(!open)}
        aria-expanded={open}
        className="flex w-full items-center gap-2 px-3 py-2 text-left text-xs text-muted-foreground transition-colors hover:text-foreground"
      >
        {running ? (
          <LoaderCircle
            aria-hidden
            className="size-3.5 animate-spin text-link motion-reduce:animate-none"
          />
        ) : (
          <Wrench aria-hidden className="size-3.5 text-link" />
        )}
        <span className="font-medium">
          {running ? t('agent.working') : t('agent.usedTools', { count: steps.length })}
        </span>
        {!open && (
          <span className="min-w-0 flex-1 truncate text-[11px] opacity-80">
            {steps.map((s) => s.label).join(' · ')}
          </span>
        )}
        <ChevronDown
          aria-hidden
          className={cn('ml-auto size-3.5 shrink-0 transition-transform', open && 'rotate-180')}
        />
      </button>
      {open && (
        <ol className="border-t px-3 py-1.5">
          {steps.map((step) => (
            <StepRow key={step.id} step={step} />
          ))}
        </ol>
      )}
    </div>
  )
}

function Reasoning({ text, live }: { text: string; live: boolean }) {
  const { t } = useTranslation()
  const [open, setOpen] = useState(false)
  if (live) {
    return (
      <div className="flex items-start gap-2 text-xs text-muted-foreground">
        <Brain
          aria-hidden
          className="mt-0.5 size-3.5 shrink-0 animate-pulse text-link motion-reduce:animate-none"
        />
        <p className="line-clamp-2 italic">{text.slice(-280)}</p>
      </div>
    )
  }
  return (
    <div className="text-xs text-muted-foreground">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
        className="inline-flex items-center gap-1.5 hover:text-foreground"
      >
        <Brain aria-hidden className="size-3.5" />
        {t('agent.thoughtProcess')}
        <ChevronDown
          aria-hidden
          className={cn('size-3 transition-transform', open && 'rotate-180')}
        />
      </button>
      {open && (
        <p className="mt-1.5 max-h-48 overflow-y-auto border-l-2 pl-3 whitespace-pre-wrap italic">
          {text}
        </p>
      )}
    </div>
  )
}

function CoinChips({
  coins,
  onNavigate,
}: {
  coins: AgentCoinCard[]
  onNavigate: (href: string) => void
}) {
  const { price, percent } = useFormat()
  return (
    <div className="flex flex-wrap gap-1.5">
      {coins.slice(0, 8).map((coin) => (
        <button
          key={coin.slug}
          type="button"
          onClick={() => onNavigate(`/coins/${coin.slug}`)}
          className="group inline-flex items-center gap-1.5 rounded-full border bg-background/60 py-1 pr-2.5 pl-1 text-xs transition-colors hover:border-primary/40 hover:bg-accent"
        >
          <CoinIcon
            src={coin.imageUrl ?? null}
            symbol={coin.symbol}
            slug={coin.slug}
            className="size-5"
          />
          <span className="font-semibold">{coin.symbol.toUpperCase()}</span>
          {coin.price != null && (
            <span className="text-muted-foreground tabular-nums">{price(coin.price)}</span>
          )}
          {coin.change24hPct != null && (
            <span
              className={cn(
                'tabular-nums',
                coin.change24hPct > 0
                  ? 'text-up'
                  : coin.change24hPct < 0
                    ? 'text-down'
                    : 'text-muted-foreground',
              )}
            >
              {percent(coin.change24hPct)}
            </span>
          )}
        </button>
      ))}
    </div>
  )
}

function LinkButtons({
  links,
  onNavigate,
}: {
  links: AgentLink[]
  onNavigate: (href: string) => void
}) {
  return (
    <div className="flex flex-wrap gap-1.5">
      {links.map((link) => (
        <Button
          key={link.href}
          type="button"
          variant="outline"
          size="sm"
          onClick={() => onNavigate(link.href)}
          className="h-7 gap-1.5 rounded-full px-3 text-xs"
        >
          {link.label}
          <ArrowRight aria-hidden className="size-3" />
        </Button>
      ))}
    </div>
  )
}

function exportMarkdown(message: AgentMessage) {
  const stamp = message.createdAt.slice(0, 10)
  const lines = [
    '# CoinBucket AI Copilot',
    '',
    `- Generated: ${message.createdAt}`,
    ...(message.model ? [`- Model: ${message.model}`] : []),
    '',
    message.content,
    '',
  ]
  const blob = new Blob([lines.join('\n')], { type: 'text/markdown;charset=utf-8' })
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = `coinbucket-copilot-${stamp}.md`
  document.body.appendChild(link)
  link.click()
  link.remove()
  URL.revokeObjectURL(url)
}

export type AssistantMessageProps = {
  message: AgentMessage
  isLast: boolean
  onRegenerate?: () => void
  onNavigate?: () => void
}

export const AssistantMessage = memo(function AssistantMessage({
  message,
  isLast,
  onRegenerate,
  onNavigate,
}: AssistantMessageProps) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const [copied, setCopied] = useState(false)

  const streaming = message.status === 'streaming'
  const steps = message.steps ?? []
  const hasContent = message.content.trim().length > 0
  const go = (href: string) => {
    onNavigate?.()
    void navigate({ href })
  }

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(message.content)
      setCopied(true)
      toast.success(t('agent.copied'))
      setTimeout(() => setCopied(false), 1800)
    } catch {
      // Clipboard can be blocked (insecure context); nothing else to do.
    }
  }

  return (
    <div className="group/msg flex gap-3">
      <span className="mt-0.5 flex size-7 shrink-0 items-center justify-center rounded-full bg-gradient-to-br from-primary/25 to-primary/5 text-link ring-1 ring-primary/20">
        <Sparkles aria-hidden className="size-3.5" />
      </span>

      <div className="flex min-w-0 flex-1 flex-col gap-2.5">
        {steps.length > 0 && <WorkLog steps={steps} streaming={streaming && !hasContent} />}

        {message.reasoning && (!hasContent || !streaming) && (
          <Reasoning text={message.reasoning} live={streaming && !hasContent} />
        )}

        {streaming &&
          !hasContent &&
          steps.every((s) => s.status !== 'running') &&
          !message.reasoning && (
            <div
              className="flex items-center gap-2 py-1 text-sm text-muted-foreground"
              role="status"
            >
              <span className="flex gap-1">
                <span className="size-1.5 animate-bounce rounded-full bg-current [animation-delay:-0.3s]" />
                <span className="size-1.5 animate-bounce rounded-full bg-current [animation-delay:-0.15s]" />
                <span className="size-1.5 animate-bounce rounded-full bg-current" />
              </span>
              {t('agent.thinking')}
            </div>
          )}

        {hasContent && (
          <div className={cn(streaming && 'agent-streaming')}>
            <MarkdownView content={message.content} />
          </div>
        )}

        {message.status === 'error' && (
          <div className="flex flex-wrap items-center gap-2 rounded-lg border border-down/30 bg-down/5 px-3 py-2 text-xs text-down">
            <CircleAlert aria-hidden className="size-3.5 shrink-0" />
            <span className="flex-1">{message.error}</span>
            {isLast && onRegenerate && (
              <Button
                type="button"
                variant="outline"
                size="sm"
                className="h-7 text-xs"
                onClick={onRegenerate}
              >
                <RotateCcw aria-hidden className="size-3.5" />
                {t('agent.retry')}
              </Button>
            )}
          </div>
        )}

        {!streaming && message.coins && message.coins.length > 0 && (
          <CoinChips coins={message.coins} onNavigate={go} />
        )}
        {!streaming && message.links && message.links.length > 0 && (
          <LinkButtons links={message.links} onNavigate={go} />
        )}

        {message.usedFallback && !streaming && (
          <p className="rounded-lg bg-warning/10 px-3 py-2 text-[11px] text-muted-foreground">
            <strong className="font-medium text-foreground">{t('agent.fallback')}.</strong>{' '}
            {t('agent.fallbackHint')}
          </p>
        )}

        {!streaming && hasContent && (
          <div
            className={cn(
              'flex flex-wrap items-center gap-0.5 text-muted-foreground transition-opacity print:hidden',
              !isLast && 'opacity-0 group-hover/msg:opacity-100 focus-within:opacity-100',
            )}
          >
            <Button
              type="button"
              variant="ghost"
              size="icon"
              className="size-7"
              aria-label={t('agent.copy')}
              title={t('agent.copy')}
              onClick={() => void copy()}
            >
              {copied ? (
                <Check aria-hidden className="size-3.5 text-up" />
              ) : (
                <Copy aria-hidden className="size-3.5" />
              )}
            </Button>
            {isLast && onRegenerate && (
              <Button
                type="button"
                variant="ghost"
                size="icon"
                className="size-7"
                aria-label={t('agent.regenerate')}
                title={t('agent.regenerate')}
                onClick={onRegenerate}
              >
                <RotateCcw aria-hidden className="size-3.5" />
              </Button>
            )}
            <Button
              type="button"
              variant="ghost"
              size="icon"
              className="size-7"
              aria-label={t('agent.export')}
              title={t('agent.export')}
              onClick={() => exportMarkdown(message)}
            >
              <Download aria-hidden className="size-3.5" />
            </Button>
            {message.status === 'stopped' && (
              <span className="ml-1 text-[11px]">{t('agent.stopped')}</span>
            )}
            {message.model && (
              <span className="ml-auto truncate text-[10px] opacity-70">
                {t('agent.via', { model: message.model })}
              </span>
            )}
          </div>
        )}
      </div>
    </div>
  )
})
