import { useNavigate } from '@tanstack/react-router'
import {
  Activity,
  ArrowLeftRight,
  ArrowRight,
  Bell,
  BellOff,
  BellPlus,
  Calculator,
  ChartLine,
  Check,
  ChevronRight,
  CircleAlert,
  Copy,
  Download,
  ExternalLink,
  Funnel,
  GitCompareArrows,
  Globe,
  Info,
  Layers,
  Lightbulb,
  ListOrdered,
  LoaderCircle,
  MessageSquareText,
  RotateCcw,
  Search,
  Sparkles,
  Star,
  Wrench,
  type LucideIcon,
} from 'lucide-react'
import { memo, useEffect, useState } from 'react'
import type { TFunction } from 'i18next'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Button } from '@/components/ui/button'
import { CoinIcon } from '@/features/market/components/coin-icon'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import { activityOf } from '../agent/agent-reducer'
import type {
  AgentActivity,
  AgentCoinCard,
  AgentLink,
  AgentMessage,
} from '../agent/agent-types'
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

function formatDuration(ms: number, t: TFunction): string {
  const total = Math.max(1, Math.round(ms / 1000))
  const m = Math.floor(total / 60)
  const s = total % 60
  return m > 0 ? t('agent.durationMinutes', { m, s }) : t('agent.durationSeconds', { s })
}

/** Ticks once a second while `live`, so the header can show how long the agent has been working. */
function useElapsed(fromIso: string, live: boolean): number {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    if (!live) return
    const id = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(id)
  }, [live])
  return Math.max(0, now - new Date(fromIso).getTime())
}

/** Last line of what the model is currently thinking or saying, for the collapsed live preview. */
function livePreview(items: AgentActivity[]): string | null {
  const last = items.at(-1)
  if (!last) return null
  if (last.kind === 'tool') return last.summary ?? null
  const lines = last.text.trim().split('\n').filter(Boolean)
  return lines.at(-1)?.slice(-240) ?? null
}

function TimelineIcon({ item }: { item: AgentActivity }) {
  if (item.kind === 'tool') {
    if (item.status === 'running') {
      return (
        <LoaderCircle aria-hidden className="size-3 animate-spin text-link motion-reduce:animate-none" />
      )
    }
    if (item.status === 'error') return <CircleAlert aria-hidden className="size-3 text-down" />
    const Icon = TOOL_ICONS[item.name] ?? Wrench
    return <Icon aria-hidden className="size-3 text-foreground/70" />
  }
  return item.kind === 'thinking' ? (
    <Lightbulb aria-hidden className="size-3 text-muted-foreground" />
  ) : (
    <MessageSquareText aria-hidden className="size-3 text-muted-foreground" />
  )
}

/** The expanded work log: reasoning, narration and tool calls in the order they happened. */
function ActivityTimeline({ items }: { items: AgentActivity[] }) {
  return (
    <ol className="relative mt-1 mb-1 ml-[9px] border-l pl-5">
      {items.map((item) => (
        <li key={item.id} className="relative py-1.5">
          <span className="absolute top-2 -left-[30px] flex size-5 items-center justify-center rounded-full bg-background ring-1 ring-border">
            <TimelineIcon item={item} />
          </span>
          {item.kind === 'tool' ? (
            <div className="flex items-start gap-2">
              <div className="min-w-0 flex-1">
                <p className="text-[13px] leading-snug font-medium text-foreground/90">
                  {item.label}
                </p>
                {item.summary && (
                  <p
                    className={cn(
                      'mt-0.5 text-xs leading-snug',
                      item.status === 'error' ? 'text-down' : 'text-muted-foreground',
                    )}
                  >
                    {item.summary}
                  </p>
                )}
              </div>
              {item.durationMs != null && (
                <span className="shrink-0 pt-0.5 text-[11px] text-muted-foreground tabular-nums">
                  {item.durationMs < 1000
                    ? `${item.durationMs}ms`
                    : `${(item.durationMs / 1000).toFixed(1)}s`}
                </span>
              )}
            </div>
          ) : (
            <p
              className={cn(
                'text-[13px] leading-relaxed whitespace-pre-wrap',
                item.kind === 'thinking' ? 'text-muted-foreground' : 'text-foreground/80',
              )}
            >
              {item.text.trim()}
            </p>
          )}
        </li>
      ))}
    </ol>
  )
}

/**
 * Claude.ai-style "thinking" block. While the agent works it is one shimmering status line
 * ("Screening market…", with a live timer and a faint preview of the latest thought); once the
 * answer starts it folds into "Worked for 12s · 3 tools". Click to see the full timeline.
 */
function ThinkingBlock({ message, live }: { message: AgentMessage; live: boolean }) {
  const { t } = useTranslation()
  const [open, setOpen] = useState(false)
  const items = activityOf(message)
  const elapsed = useElapsed(message.createdAt, live)
  const toolCount = items.filter((i) => i.kind === 'tool').length
  const current = items.at(-1)

  let title: string
  if (live) {
    title =
      current?.kind === 'tool' && current.status === 'running'
        ? `${current.label}…`
        : t('agent.thinking')
  } else if (message.workMs == null) {
    title = t('agent.thoughtProcess')
  } else {
    const duration = formatDuration(message.workMs, t)
    title =
      toolCount > 0 ? t('agent.workedFor', { duration }) : t('agent.thoughtFor', { duration })
  }

  const preview = live && !open ? livePreview(items) : null
  const expandable = items.length > 0

  return (
    <div className="min-w-0">
      <button
        type="button"
        onClick={() => expandable && setOpen((v) => !v)}
        aria-expanded={expandable ? open : undefined}
        aria-label={expandable ? undefined : title}
        disabled={!expandable}
        className="group/think inline-flex max-w-full items-center gap-1.5 rounded-md py-0.5 text-left text-[13px] text-muted-foreground transition-colors enabled:hover:text-foreground disabled:cursor-default"
      >
        {live ? (
          <Sparkles
            aria-hidden
            className="size-3.5 shrink-0 animate-pulse text-link motion-reduce:animate-none"
          />
        ) : (
          <Lightbulb aria-hidden className="size-3.5 shrink-0" />
        )}
        <span className={cn('truncate', live && 'text-shimmer')} role={live ? 'status' : undefined}>
          {title}
        </span>
        {live && elapsed >= 2000 && (
          <span className="shrink-0 text-xs tabular-nums opacity-70">
            {formatDuration(elapsed, t)}
          </span>
        )}
        {!live && toolCount > 0 && (
          <span className="shrink-0 text-xs opacity-70">
            · {t('agent.toolCount', { count: toolCount })}
          </span>
        )}
        {expandable && (
          <ChevronRight
            aria-hidden
            className={cn(
              'size-3.5 shrink-0 transition-transform duration-200',
              open && 'rotate-90',
            )}
          />
        )}
      </button>

      {preview && (
        <p className="mt-0.5 ml-5 line-clamp-2 text-xs leading-relaxed text-muted-foreground/75">
          {preview}
        </p>
      )}

      {open && <ActivityTimeline items={items} />}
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
  const hasContent = message.content.trim().length > 0
  // "Thinking" lasts until the first answer text arrives.
  const thinking = streaming && !hasContent
  const hasActivity = activityOf(message).length > 0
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
        {(thinking || hasActivity) && <ThinkingBlock message={message} live={thinking} />}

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
