import { useQuery } from '@tanstack/react-query'
import {
  Activity,
  AlertCircle,
  BookOpen,
  Check,
  ChevronDown,
  ChevronUp,
  Compass,
  Copy,
  Database,
  Download,
  GitCompareArrows,
  Landmark,
  Plus,
  Printer,
  RotateCcw,
  SendHorizontal,
  SlidersHorizontal,
  Sparkles,
  Star,
  X,
} from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import {
  Command,
  CommandEmpty,
  CommandGroup,
  CommandInput,
  CommandItem,
  CommandList,
} from '@/components/ui/command'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { Skeleton } from '@/components/ui/skeleton'
import { marketKeys } from '@/features/market/api/market-api'
import { CoinIcon } from '@/features/market/components/coin-icon'
import { useVisitorWatchedSlugs } from '@/features/market/hooks/use-watchlist'
import { api, unwrap } from '@/lib/api/client'
import { EMPTY, useFormat, formatDecimal } from '@/lib/format'
import { normalizeLanguage } from '@/lib/i18n'
import { useDebouncedValue } from '@/lib/use-debounced-value'
import { cn } from '@/lib/utils'

import type {
  AnalysisInterval,
  AnalysisMethodology,
  CoinAnalysisDto,
} from '../types'
import {
  useAiAnalysisChat,
  useAiModels,
  useCoinAnalysis,
  useCoinComparison,
} from '../use-analysis-queries'
import { TrendSignalBadge } from './indicator-panel'
import { MarkdownView } from './markdown-view'
import { MethodologyDialog } from './methodology-dialog'
import { RadarScoreChart } from './radar-score-chart'

export type AnalystThreadMessage = {
  id: string
  role: 'user' | 'assistant'
  content: string
  modelUsed?: string
  usedFallback?: boolean
  methodology?: string
  analyzedCoins?: CoinAnalysisDto[]
  suggestedPrompts?: string[]
  generatedAt?: string
}

const MAX_FOCUS_COINS = 4
const ANALYST_INTERVALS: Array<Extract<AnalysisInterval, '1h' | '4h' | '1d'>> = ['1h', '4h', '1d']

const METHODOLOGIES: Array<{
  id: AnalysisMethodology
  icon: typeof Sparkles
}> = [
  { id: 'comprehensive', icon: Sparkles },
  { id: 'technical', icon: Activity },
  { id: 'fundamental', icon: Landmark },
  { id: 'comparative', icon: GitCompareArrows },
  { id: 'outlook', icon: Compass },
]

function createMessageId(): string {
  return typeof crypto !== 'undefined' && 'randomUUID' in crypto
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`
}

/** Reusable searchable coin picker popover (shared between AI Analyst and /compare). */
export function CoinSearchPopover({
  selectedSlugs,
  maxCoins = MAX_FOCUS_COINS,
  onSelectSlug,
  buttonLabel,
  disabled,
}: {
  selectedSlugs: string[]
  maxCoins?: number
  onSelectSlug: (slug: string) => void
  buttonLabel: string
  disabled?: boolean
}) {
  const { t } = useTranslation()
  const [open, setOpen] = useState(false)
  const [query, setQuery] = useState('')
  const debounced = useDebouncedValue(query.trim(), 250)

  const searchQuery = useQuery({
    queryKey: [...marketKeys.all, 'analysis-coin-picker', debounced],
    queryFn: () =>
      unwrap(
        api.GET('/api/market/coins', {
          params: {
            query: {
              page: 1,
              pageSize: 12,
              sort: 'rank',
              search: debounced || undefined,
            },
          },
        }),
      ),
    enabled: open,
    staleTime: 60_000,
  })

  const items = searchQuery.data?.items ?? []
  const selectedSet = new Set(selectedSlugs)
  const atLimit = selectedSlugs.length >= maxCoins

  return (
    <Popover open={open} onOpenChange={setOpen}>
      <PopoverTrigger asChild>
        <Button
          type="button"
          variant="outline"
          size="sm"
          disabled={disabled || atLimit}
          className="h-8 gap-1 px-2.5 text-xs"
        >
          <Plus aria-hidden className="size-3.5" />
          {buttonLabel}
        </Button>
      </PopoverTrigger>
      <PopoverContent className="w-72 p-0 shadow-overlay border-0" align="start">
        <Command shouldFilter={false}>
          <CommandInput
            value={query}
            onValueChange={setQuery}
            placeholder={t('palette.placeholder')}
          />
          <CommandList className="max-h-60">
            {searchQuery.isLoading ? (
              <div className="flex flex-col gap-1.5 p-2">
                <Skeleton className="h-7 w-full" />
                <Skeleton className="h-7 w-full" />
                <Skeleton className="h-7 w-full" />
              </div>
            ) : items.length === 0 ? (
              <CommandEmpty>{t('palette.noResults')}</CommandEmpty>
            ) : (
              <CommandGroup>
                {items.map((coin) => {
                  const alreadyAdded = selectedSet.has(coin.slug)
                  return (
                    <CommandItem
                      key={coin.slug}
                      value={coin.slug}
                      disabled={alreadyAdded}
                      onSelect={() => {
                        if (!alreadyAdded) {
                          onSelectSlug(coin.slug)
                          setOpen(false)
                          setQuery('')
                        }
                      }}
                      className="gap-2 py-1.5"
                    >
                      <CoinIcon
                        src={coin.imageUrl}
                        symbol={coin.symbol}
                        slug={coin.slug}
                        className="size-5"
                      />
                      <span className="truncate text-xs font-medium">{coin.name}</span>
                      <span className="ml-auto text-[11px] text-muted-foreground">
                        {coin.symbol}
                      </span>
                      {alreadyAdded && <Check aria-hidden className="size-3.5 text-link" />}
                    </CommandItem>
                  )
                })}
              </CommandGroup>
            )}
          </CommandList>
        </Command>
      </PopoverContent>
    </Popover>
  )
}

/** Raw API enum tokens map to translation keys (CB-R3 #8). */
type MacdStateKey =
  | 'market.analysis.notEnoughData'
  | 'market.analysis.macdBullish'
  | 'market.analysis.macdBearish'
  | 'market.analysis.macdNeutral'

function macdStateKey(state: string): MacdStateKey {
  if (state === 'insufficient_data') return 'market.analysis.notEnoughData'
  const lower = state.toLowerCase()
  if (lower.includes('bull')) return 'market.analysis.macdBullish'
  if (lower.includes('bear')) return 'market.analysis.macdBearish'
  return 'market.analysis.macdNeutral'
}

function GroundedDataStrip({
  coins,
  isLoading,
  expanded,
  onToggle,
}: {
  coins: CoinAnalysisDto[]
  isLoading: boolean
  expanded: boolean
  onToggle: () => void
}) {
  const { t } = useTranslation()
  const { price, percent } = useFormat()

  if (coins.length === 0 && !isLoading) return null

  return (
    <div className="shrink-0 rounded-lg border bg-background/50">
      <button
        type="button"
        onClick={onToggle}
        className="flex w-full items-center justify-between gap-2 px-3 py-2 text-left text-xs font-medium text-muted-foreground transition-colors hover:text-foreground"
      >
        <span className="flex items-center gap-1.5">
          <Database aria-hidden className="size-3.5 text-link" />
          {t('analyst.groundedTitle')}
          {coins.length > 0 && (
            <Badge variant="outline" className="px-1.5 py-0 text-[10px] tabular-nums">
              {coins.length}
            </Badge>
          )}
        </span>
        {expanded ? (
          <ChevronUp aria-hidden className="size-3.5" />
        ) : (
          <ChevronDown aria-hidden className="size-3.5" />
        )}
      </button>

      {expanded && (
        <div className="max-h-56 overflow-y-auto border-t px-3 py-2.5">
          {isLoading && coins.length === 0 ? (
            <div className="grid gap-2 sm:grid-cols-2">
              <Skeleton className="h-14 rounded-md" />
              <Skeleton className="h-14 rounded-md" />
            </div>
          ) : (
            <div className="flex flex-col gap-2.5">
              <div className={cn('grid gap-2', coins.length > 1 ? 'sm:grid-cols-2' : 'grid-cols-1')}>
                {coins.map((c) => (
                  <div
                    key={c.slug}
                    className="flex flex-col gap-1 rounded-md border bg-card px-2.5 py-2 text-xs"
                  >
                    <div className="flex items-center justify-between gap-2">
                      <div className="flex items-center gap-1.5 font-semibold">
                        <CoinIcon src={null} symbol={c.symbol} slug={c.slug} className="size-4" />
                        <span>{c.symbol.toUpperCase()}</span>
                        <span className="font-normal text-muted-foreground tabular-nums">
                          {price(c.price)}
                        </span>
                      </div>
                      <TrendSignalBadge signal={c.trendSignal} />
                    </div>
                    <div className="flex flex-wrap items-center gap-x-3 gap-y-0.5 text-[11px] text-muted-foreground tabular-nums">
                      <span>
                        24h:{' '}
                        <strong
                          className={cn(
                            'font-medium',
                            (c.change24hPct ?? 0) > 0
                              ? 'text-up'
                              : (c.change24hPct ?? 0) < 0
                                ? 'text-down'
                                : 'text-foreground',
                          )}
                        >
                          {percent(c.change24hPct)}
                        </strong>
                      </span>
                      <span>
                        RSI: <strong className="font-medium text-foreground">{c.technical.rsi14 != null ? formatDecimal(c.technical.rsi14, 1) : EMPTY}</strong>
                      </span>
                      <span>
                        MACD:{' '}
                        <strong className="font-medium text-foreground">
                          {c.technical.macdState ? t(macdStateKey(c.technical.macdState)) : EMPTY}
                        </strong>
                      </span>
                      <span>
                        {t('analyst.metricVol')}:{' '}
                        <strong className="font-medium text-foreground">
                          {c.quantitative.annualizedVolatilityPct != null
                            ? `${formatDecimal(c.quantitative.annualizedVolatilityPct, 1)}%`
                            : EMPTY}
                        </strong>
                      </span>
                      <span>
                        {t('analyst.metricLiq')}:{' '}
                        <strong className="font-medium text-foreground">
                          {c.fundamental.liquidityRatioPct != null
                            ? `${formatDecimal(c.fundamental.liquidityRatioPct, 2)}%`
                            : EMPTY}
                        </strong>
                      </span>
                      <span>
                        {t('analyst.metricScore')}:{' '}
                        <strong className="font-medium text-foreground">
                          {c.compositeScore > 0 ? `+${c.compositeScore}` : c.compositeScore}
                        </strong>
                      </span>
                    </div>
                  </div>
                ))}
              </div>

              {coins.length >= 2 && (
                <div className="border-t pt-2.5">
                  <RadarScoreChart coins={coins} compact />
                </div>
              )}
            </div>
          )}
        </div>
      )}
    </div>
  )
}

function ReferencedCoinsDrawer({ coins }: { coins: CoinAnalysisDto[] }) {
  const { t } = useTranslation()
  const { price } = useFormat()
  const [open, setOpen] = useState(false)

  if (coins.length === 0) return null

  return (
    <div className="mt-2 rounded-md border bg-background/50">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        className="flex w-full items-center justify-between px-2.5 py-1.5 text-xs font-medium text-muted-foreground hover:text-foreground"
      >
        <span className="flex items-center gap-1.5">
          <Database aria-hidden className="size-3.5 text-link" />
          {t('analyst.evidenceTitle')} ({coins.length})
        </span>
        {open ? <ChevronUp aria-hidden className="size-3.5" /> : <ChevronDown aria-hidden className="size-3.5" />}
      </button>
      {open && (
        <div className="flex flex-col gap-2.5 border-t p-2.5">
          <div className="grid gap-2 sm:grid-cols-2">
            {coins.map((coin) => (
              <div key={coin.slug} className="rounded-md border bg-card p-2 text-xs tabular-nums">
                <div className="mb-1 flex items-center justify-between gap-2">
                  <span className="font-semibold">
                    {coin.name} ({coin.symbol.toUpperCase()})
                  </span>
                  <TrendSignalBadge signal={coin.trendSignal} />
                </div>
                <div className="grid grid-cols-2 gap-x-2 gap-y-0.5 text-[11px] text-muted-foreground">
                  <span>
                    {t('market.columns.price')}: <strong className="text-foreground">{price(coin.price)}</strong>
                  </span>
                  <span>
                    {t('analyst.metricScore')}:{' '}
                    <strong className="text-foreground">
                      {coin.compositeScore > 0 ? `+${coin.compositeScore}` : coin.compositeScore}
                    </strong>
                  </span>
                  <span>
                    RSI(14): <strong className="text-foreground">{coin.technical.rsi14 != null ? formatDecimal(coin.technical.rsi14, 1) : EMPTY}</strong>
                  </span>
                  <span>
                    MACD:{' '}
                    <strong className="text-foreground">
                      {coin.technical.macdState ? t(macdStateKey(coin.technical.macdState)) : EMPTY}
                    </strong>
                  </span>
                  <span>
                    {t('analyst.metricSupport')}:{' '}
                    <strong className="text-foreground">{price(coin.technical.supportLevel)}</strong>
                  </span>
                  <span>
                    {t('analyst.metricResistance')}:{' '}
                    <strong className="text-foreground">{price(coin.technical.resistanceLevel)}</strong>
                  </span>
                </div>
              </div>
            ))}
          </div>

          {coins.length >= 2 && (
            <div className="border-t pt-2.5">
              <RadarScoreChart coins={coins} compact />
            </div>
          )}
        </div>
      )}
    </div>
  )
}

export type AiAnalystPanelProps = {
  focusSlugs: string[]
  onFocusSlugsChange: (slugs: string[]) => void
  methodology: AnalysisMethodology
  onMethodologyChange: (methodology: AnalysisMethodology) => void
  interval?: Extract<AnalysisInterval, '1h' | '4h' | '1d'>
  onIntervalChange?: (interval: Extract<AnalysisInterval, '1h' | '4h' | '1d'>) => void
  model?: string
  onModelChange?: (model: string) => void
  messages: AnalystThreadMessage[]
  onMessagesChange: (messages: AnalystThreadMessage[]) => void
  compact?: boolean
}

export function AiAnalystPanel({
  focusSlugs,
  onFocusSlugsChange,
  methodology,
  onMethodologyChange,
  interval: controlledInterval,
  onIntervalChange,
  model: controlledModel,
  onModelChange,
  messages,
  onMessagesChange,
  compact = false,
}: AiAnalystPanelProps) {
  const { t, i18n } = useTranslation()
  const language = normalizeLanguage(i18n.language)
  const { dateTime, time } = useFormat()
  const watchedSlugs = useVisitorWatchedSlugs()

  const [localInterval, setLocalInterval] = useState<Extract<AnalysisInterval, '1h' | '4h' | '1d'>>('1h')
  const interval = controlledInterval ?? localInterval
  const setInterval = onIntervalChange ?? setLocalInterval

  const modelsQuery = useAiModels()
  const models = useMemo(() => modelsQuery.data ?? [], [modelsQuery.data])
  const defaultModel = useMemo(
    () => models.find((m) => m.isDefault)?.id ?? models[0]?.id ?? '',
    [models],
  )
  const [localModel, setLocalModel] = useState<string>('')
  const activeModel = controlledModel || localModel || defaultModel
  const setModel = onModelChange ?? setLocalModel

  const [draft, setDraft] = useState('')
  const [copiedId, setCopiedId] = useState<string | null>(null)
  const [methodologyOpen, setMethodologyOpen] = useState(false)
  const [stripExpandedOverride, setStripExpandedOverride] = useState<boolean | null>(null)
  const chatContainerRef = useRef<HTMLDivElement>(null)
  const latestAssistantRef = useRef<HTMLDivElement>(null)
  const prevScrollStateRef = useRef<{ lastId: string | undefined; pending: boolean }>({
    lastId: messages[messages.length - 1]?.id,
    pending: false,
  })

  const singleSlug = focusSlugs.length === 1 ? (focusSlugs[0] ?? '') : ''
  const singleQuery = useCoinAnalysis(singleSlug, interval)
  const compareQuery = useCoinComparison(focusSlugs.length >= 2 ? focusSlugs : [], interval)
  const groundedCoins = useMemo(() => {
    if (focusSlugs.length === 1) {
      return singleQuery.data ? [singleQuery.data] : []
    }
    return compareQuery.data?.coins ?? []
  }, [focusSlugs.length, singleQuery.data, compareQuery.data])
  const groundedLoading =
    focusSlugs.length === 1 ? singleQuery.isFetching : compareQuery.isFetching
  // Chips name the coin the way the rest of the app does; the slug is only a key.
  const coinNameBySlug = useMemo(
    () => new Map(groundedCoins.map((coin) => [coin.slug, coin.name])),
    [groundedCoins],
  )
  const chatMutation = useAiAnalysisChat()
  const isStripExpanded = stripExpandedOverride ?? (!compact && messages.length === 0)

  const latestAssistant = useMemo(
    () => [...messages].reverse().find((m) => m.role === 'assistant'),
    [messages],
  )

  useEffect(() => {
    const container = chatContainerRef.current
    if (!container) return

    const lastMsg = messages[messages.length - 1]
    const prev = prevScrollStateRef.current
    const lastIdChanged = lastMsg?.id !== prev.lastId
    const startedPending = chatMutation.isPending && !prev.pending
    prevScrollStateRef.current = { lastId: lastMsg?.id, pending: chatMutation.isPending }

    if (!lastIdChanged && !startedPending) return

    if (lastIdChanged && lastMsg?.role === 'assistant' && latestAssistantRef.current) {
      const containerRect = container.getBoundingClientRect()
      const msgRect = latestAssistantRef.current.getBoundingClientRect()
      const targetTop = container.scrollTop + (msgRect.top - containerRect.top) - 12
      container.scrollTo({ top: Math.max(0, targetTop), behavior: 'smooth' })
      return
    }

    container.scrollTo({ top: container.scrollHeight, behavior: 'smooth' })
  }, [messages, chatMutation.isPending])

  const starterPrompts = useMemo(() => {
    const names = groundedCoins.map((c) => c.name)
    const coinsLabel = names.length > 0 ? names.join(', ') : 'Bitcoin'
    if (language === 'en') {
      return [
        `Give a comprehensive quantitative & technical breakdown of ${coinsLabel} on the ${interval} timeframe.`,
        `Evaluate RSI(14), MACD, Bollinger Bands, and key support/resistance levels for ${coinsLabel}.`,
        `Assess tokenomics, FDV/MCap dilution risk, and liquidity quality for ${coinsLabel}.`,
        focusSlugs.length >= 2
          ? `Compare risk-adjusted return (Sharpe-like), max drawdown, and correlation across ${coinsLabel}.`
          : `Outline bullish vs bearish scenarios and key risk triggers for ${coinsLabel}.`,
      ]
    }
    return [
      `Phân tích toàn diện định lượng và kỹ thuật cho ${coinsLabel} trên khung ${interval}.`,
      `Đánh giá RSI(14), MACD, dải Bollinger và vùng hỗ trợ / kháng cự chính của ${coinsLabel}.`,
      `Đánh giá tokenomics, rủi ro pha loãng FDV/MCap và thanh khoản của ${coinsLabel}.`,
      focusSlugs.length >= 2
        ? `So sánh hiệu suất điều chỉnh rủi ro (Sharpe), sụt giảm tối đa và mức độ tương quan giữa ${coinsLabel}.`
        : `Xây dựng kịch bản tăng/giảm và các mốc rủi ro cần theo dõi cho ${coinsLabel}.`,
    ]
  }, [groundedCoins, interval, language])

  const sendMessage = async (promptText: string) => {
    const content = promptText.trim()
    if (!content || chatMutation.isPending) return

    const userMsg: AnalystThreadMessage = {
      id: createMessageId(),
      role: 'user',
      content,
    }
    const nextHistory = [...messages, userMsg]
    onMessagesChange(nextHistory)
    setDraft('')

    try {
      const response = await chatMutation.mutateAsync({
        messages: nextHistory.map((m) => ({ role: m.role, content: m.content })),
        focusSlugs: focusSlugs.length > 0 ? focusSlugs : undefined,
        methodology,
        language,
        interval,
        model: activeModel || undefined,
      })

      const assistantMsg: AnalystThreadMessage = {
        id: createMessageId(),
        role: 'assistant',
        content: response.reply,
        modelUsed: response.modelUsed,
        usedFallback: response.usedFallback,
        methodology: response.methodology,
        analyzedCoins: response.analyzedCoins,
        suggestedPrompts: response.suggestedPrompts,
        generatedAt: response.generatedAt,
      }
      onMessagesChange([...nextHistory, assistantMsg])
    } catch {
      // Error surfaced via chatMutation.error below; keep user message so user can retry.
    }
  }

  const handleImportWatchlist = () => {
    const slugs = Array.from(watchedSlugs).slice(0, MAX_FOCUS_COINS)
    if (slugs.length === 0) {
      toast.info(t('watchlist.emptyTitle'))
      return
    }
    onFocusSlugsChange(slugs)
  }

  const handleCopy = async (id: string, content: string) => {
    try {
      await navigator.clipboard.writeText(content)
      setCopiedId(id)
      toast.success(t('analyst.copiedToast'))
      setTimeout(() => setCopiedId((curr) => (curr === id ? null : curr)), 2000)
    } catch {
      // Ignore clipboard failure
    }
  }

  const handleExportMarkdown = (msg: AnalystThreadMessage) => {
    const timestamp = msg.generatedAt || new Date().toISOString()
    const focusLabel =
      msg.analyzedCoins && msg.analyzedCoins.length > 0
        ? msg.analyzedCoins.map((c) => c.symbol.toUpperCase()).join('-')
        : focusSlugs.map((s) => s.toUpperCase()).join('-') || 'market'

    const lines: string[] = [
      '# CoinBucket AI Research Report',
      '',
      `- **Timestamp (UTC):** ${timestamp}`,
      `- **Methodology:** ${msg.methodology ?? methodology}`,
      `- **Interval:** ${interval}`,
      ...(msg.modelUsed ? [`- **Model:** ${msg.modelUsed}`] : []),
      '',
    ]

    if (msg.analyzedCoins && msg.analyzedCoins.length > 0) {
      lines.push('## Grounded Metrics', '')
      lines.push('| Coin | Price (USD) | 24h % | RSI(14) | MACD | Composite Score |')
      lines.push('| --- | ---: | ---: | ---: | --- | ---: |')
      for (const coin of msg.analyzedCoins) {
        lines.push(
          `| ${coin.symbol.toUpperCase()} | ${coin.price} | ${
            coin.change24hPct != null ? `${formatDecimal(coin.change24hPct, 2)}%` : EMPTY
          } | ${coin.technical.rsi14 != null ? formatDecimal(coin.technical.rsi14, 1) : EMPTY} | ${
            coin.technical.macdState ? t(macdStateKey(coin.technical.macdState)) : EMPTY
          } | ${coin.compositeScore > 0 ? `+${coin.compositeScore}` : coin.compositeScore} |`,
        )
      }
      lines.push('')
    }

    lines.push('## Analysis', '', msg.content, '', '---', '', `> ${t('analyst.disclaimer')}`, '')

    const blob = new Blob([lines.join('\n')], { type: 'text/markdown;charset=utf-8' })
    const url = URL.createObjectURL(blob)
    const link = document.createElement('a')
    link.href = url
    const datePart = timestamp.slice(0, 10)
    link.download = `coinbucket-report-${focusLabel.toLowerCase()}-${datePart}.md`
    document.body.appendChild(link)
    link.click()
    document.body.removeChild(link)
    URL.revokeObjectURL(url)
  }

  const handlePrintReport = () => {
    window.print()
  }

  const retryLastPrompt = () => {
    const lastUser = [...messages].reverse().find((m) => m.role === 'user')
    if (!lastUser || chatMutation.isPending) return
    const withoutTrailingUser =
      messages[messages.length - 1]?.role === 'user' ? messages.slice(0, -1) : messages
    onMessagesChange(withoutTrailingUser)
    void sendMessage(lastUser.content)
  }

  return (
    <div className="flex h-full min-h-0 flex-col gap-3">
      {/* One compact toolbar instead of three stacked control rows */}
      <div className="flex shrink-0 flex-wrap items-center gap-x-2 gap-y-1.5 rounded-lg border bg-card px-2.5 py-2 print:hidden">
        <Select
          value={methodology}
          onValueChange={(value) => onMethodologyChange(value as AnalysisMethodology)}
        >
          <SelectTrigger
            className="h-8 w-auto min-w-[9.5rem] gap-1.5 border-0 bg-transparent px-2 text-xs font-medium"
            aria-label={t('analyst.methodologyLabel')}
          >
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {METHODOLOGIES.map(({ id, icon: Icon }) => (
              <SelectItem key={id} value={id} className="text-xs">
                <span className="flex items-center gap-2">
                  <Icon aria-hidden className="size-3.5 text-link" />
                  {t(`analyst.methodologies.${id}`)}
                </span>
              </SelectItem>
            ))}
          </SelectContent>
        </Select>

        <span aria-hidden className="hidden h-4 w-px bg-border sm:block" />

        <div className="flex flex-wrap items-center gap-1.5">
          {focusSlugs.map((slug) => (
            <Badge key={slug} variant="secondary" className="gap-1.5 py-1 pr-1 pl-2 text-xs">
              <CoinIcon src={null} symbol={slug} slug={slug} className="size-3.5" />
              <span>{coinNameBySlug.get(slug) ?? slug.toUpperCase()}</span>
              <button
                type="button"
                aria-label={t('compare.removeCoin', {
                  name: coinNameBySlug.get(slug) ?? slug.toUpperCase(),
                })}
                onClick={() => onFocusSlugsChange(focusSlugs.filter((s) => s !== slug))}
                className="rounded-sm p-0.5 text-muted-foreground transition-colors hover:bg-background hover:text-foreground"
              >
                <X aria-hidden className="size-3" />
              </button>
            </Badge>
          ))}

          <CoinSearchPopover
            selectedSlugs={focusSlugs}
            onSelectSlug={(slug) => {
              if (!focusSlugs.includes(slug) && focusSlugs.length < MAX_FOCUS_COINS) {
                onFocusSlugsChange([...focusSlugs, slug])
              }
            }}
            buttonLabel={t('analyst.addCoin')}
          />

          <Button
            type="button"
            variant="ghost"
            size="sm"
            onClick={handleImportWatchlist}
            aria-label={t('analyst.importWatchlist')}
            title={t('analyst.importWatchlist')}
            className="h-8 gap-1 px-2 text-xs text-muted-foreground hover:text-foreground"
          >
            <Star aria-hidden className="size-3.5 text-link" />
            <span className="hidden sm:inline">{t('analyst.importWatchlist')}</span>
          </Button>
        </div>

        <div
          className="ml-auto flex gap-0.5 rounded-md border bg-muted/40 p-0.5"
          role="group"
          aria-label={t('market.coin.intervalLabel')}
        >
          {ANALYST_INTERVALS.map((iv) => (
            <button
              key={iv}
              type="button"
              aria-pressed={iv === interval}
              onClick={() => setInterval(iv)}
              className={cn(
                'h-8 rounded px-2 text-xs font-medium tabular-nums transition-colors',
                iv === interval
                  ? 'bg-background text-foreground shadow-xs'
                  : 'text-muted-foreground hover:text-foreground',
              )}
            >
              {iv}
            </button>
          ))}
        </div>

        {/* The full page keeps one guide link in its header; the drawer needs its own. */}
        {compact && (
          <Button
            type="button"
            variant="ghost"
            size="icon"
            onClick={() => setMethodologyOpen(true)}
            aria-label={t('analyst.methodologyGuide')}
            title={t('analyst.methodologyGuide')}
            className="size-7 text-muted-foreground hover:text-foreground"
          >
            <BookOpen aria-hidden className="size-3.5" />
          </Button>
        )}
      </div>

      {/* Live Grounded Data Preview Strip */}
      <GroundedDataStrip
        coins={groundedCoins}
        isLoading={groundedLoading}
        expanded={isStripExpanded}
        onToggle={() => setStripExpandedOverride(!isStripExpanded)}
      />

      {/* Chat Thread */}
      <div
        ref={chatContainerRef}
        className={cn(
          'flex flex-1 flex-col gap-3 overflow-y-auto rounded-lg border bg-card p-3 sm:p-4 print:overflow-visible',
          compact ? 'min-h-0' : 'min-h-[360px] lg:min-h-0',
        )}
      >
        {messages.length === 0 ? (
          <div className="flex flex-1 flex-col items-center justify-center gap-4 py-6 text-center">
            <span className="flex size-11 items-center justify-center rounded-full bg-primary/15 text-link">
              <Sparkles aria-hidden className="size-5" />
            </span>
            <div className="flex max-w-md flex-col gap-1">
              <h3 className="text-sm font-semibold">{t('analyst.welcomeTitle')}</h3>
              <p className="text-xs leading-relaxed text-muted-foreground">
                {t('analyst.welcomeDesc')}
              </p>
            </div>
            <div className="flex w-full flex-wrap justify-center gap-2">
              {starterPrompts.slice(0, 3).map((prompt) => (
                <button
                  key={prompt}
                  type="button"
                  title={prompt}
                  onClick={() => void sendMessage(prompt)}
                  className="max-w-full rounded-lg border bg-background/60 px-3 py-2 text-left text-xs leading-relaxed break-words text-foreground/90 transition-colors hover:border-primary/40 hover:bg-accent"
                >
                  {prompt}
                </button>
              ))}
            </div>
          </div>
        ) : (
          <div className="flex flex-col gap-3.5">
            {messages.map((msg) => {
              if (msg.role === 'user') {
                return (
                  <div key={msg.id} className="flex justify-end">
                    <div className="max-w-[85%] rounded-lg border border-primary/25 bg-primary/10 px-3.5 py-2.5 text-sm leading-relaxed text-foreground">
                      {msg.content}
                    </div>
                  </div>
                )
              }

              const stamp = msg.analyzedCoins?.[0]?.computedAt ?? msg.generatedAt
              const sourceSymbols =
                msg.analyzedCoins && msg.analyzedCoins.length > 0
                  ? msg.analyzedCoins.map((coin) => coin.symbol.toUpperCase()).join(', ')
                  : focusSlugs.map((slug) => slug.toUpperCase()).join(', ')

              return (
                <div
                  key={msg.id}
                  ref={msg.id === latestAssistant?.id ? latestAssistantRef : undefined}
                  className="group flex flex-col gap-2 rounded-lg border bg-background/50 p-3.5"
                >
                  {/* A readable measure: 72 characters regardless of panel width. */}
                  <div className="max-w-[72ch]">
                    <MarkdownView content={msg.content} />
                  </div>

                  {msg.analyzedCoins && msg.analyzedCoins.length > 0 && (
                    <ReferencedCoinsDrawer coins={msg.analyzedCoins} />
                  )}

                  <div className="flex flex-wrap items-center gap-x-3 gap-y-1 border-t pt-2 text-[11px] text-muted-foreground">
                    <span className="flex items-center gap-1.5">
                      <Database aria-hidden className="size-3 text-link" />
                      {t('analyst.dataSource')}
                      {sourceSymbols && <span className="tabular-nums">· {sourceSymbols}</span>}
                    </span>
                    {stamp && (
                      <span title={dateTime(stamp)} className="tabular-nums">
                        {t('analyst.dataUpdated', { time: time(stamp) })}
                      </span>
                    )}
                    {msg.usedFallback && (
                      <Badge variant="warning" className="text-[10px]">
                        {t('analyst.fallbackBadge')}
                      </Badge>
                    )}

                    <div className="ml-auto flex items-center gap-0.5 print:hidden [@media(hover:hover)]:opacity-0 [@media(hover:hover)]:transition-opacity [@media(hover:hover)]:group-hover:opacity-100 [@media(hover:hover)]:group-focus-within:opacity-100">
                      <Button
                        type="button"
                        variant="ghost"
                        size="icon"
                        onClick={() => void handleCopy(msg.id, msg.content)}
                        aria-label={t('analyst.copyReport')}
                        title={t('analyst.copyReport')}
                        className="size-7 text-muted-foreground hover:text-foreground"
                      >
                        {copiedId === msg.id ? (
                          <Check aria-hidden className="size-3.5 text-up" />
                        ) : (
                          <Copy aria-hidden className="size-3.5" />
                        )}
                      </Button>

                      <Button
                        type="button"
                        variant="ghost"
                        size="icon"
                        onClick={() => handleExportMarkdown(msg)}
                        aria-label={t('analyst.exportMd')}
                        title={t('analyst.exportMd')}
                        className="size-7 text-muted-foreground hover:text-foreground"
                      >
                        <Download aria-hidden className="size-3.5" />
                      </Button>

                      <Button
                        type="button"
                        variant="ghost"
                        size="icon"
                        onClick={handlePrintReport}
                        aria-label={t('analyst.printReport')}
                        title={t('analyst.printReport')}
                        className="size-7 text-muted-foreground hover:text-foreground"
                      >
                        <Printer aria-hidden className="size-3.5" />
                      </Button>
                    </div>
                  </div>
                </div>
              )
            })}

            {chatMutation.isPending && (
              <div
                role="status"
                aria-live="polite"
                className="flex items-center gap-2 rounded-lg border bg-background/50 px-3.5 py-3 text-xs text-muted-foreground"
              >
                <span aria-hidden className="flex items-center gap-1">
                  <span className="size-1.5 animate-pulse rounded-full bg-link/70" />
                  <span className="size-1.5 animate-pulse rounded-full bg-link/70 [animation-delay:150ms]" />
                  <span className="size-1.5 animate-pulse rounded-full bg-link/70 [animation-delay:300ms]" />
                </span>
                <span>{t('analyst.thinking')}</span>
              </div>
            )}

            {chatMutation.isError && (
              <Alert variant="destructive">
                <AlertCircle aria-hidden className="size-4" />
                <AlertDescription className="flex flex-wrap items-center justify-between gap-2">
                  <span>{t('analyst.errorReply')}</span>
                  <Button type="button" variant="outline" size="sm" onClick={retryLastPrompt}>
                    {t('market.errorRetry')}
                  </Button>
                </AlertDescription>
              </Alert>
            )}
          </div>
        )}
      </div>

      {/* Composer */}
      <form
        onSubmit={(event) => {
          event.preventDefault()
          void sendMessage(draft)
        }}
        className="flex shrink-0 flex-col gap-2 rounded-lg border border-input bg-card p-2.5 print:hidden"
      >
        <div className="flex items-end gap-2">
          <textarea
            value={draft}
            onChange={(event) => setDraft(event.target.value)}
            onKeyDown={(event) => {
              if (event.key === 'Enter' && !event.shiftKey && !event.nativeEvent.isComposing) {
                event.preventDefault()
                void sendMessage(draft)
              }
            }}
            rows={2}
            aria-label={t('analyst.inputPlaceholder')}
            placeholder={t('analyst.inputPlaceholder')}
            className="min-h-[42px] flex-1 resize-none bg-transparent px-1.5 py-1 text-sm outline-none placeholder:text-muted-foreground"
          />
          <div className="flex items-center gap-1.5">
            {/* Model choice lives beside the composer, not as a full toolbar row. */}
            {models.length > 0 && (
              <Popover>
                <PopoverTrigger asChild>
                  <Button
                    type="button"
                    variant="ghost"
                    size="icon"
                    aria-label={t('analyst.modelMenu')}
                    title={t('analyst.modelMenu')}
                  >
                    <SlidersHorizontal aria-hidden className="size-4" />
                  </Button>
                </PopoverTrigger>
                <PopoverContent align="end" className="w-64 p-1">
                  <p className="px-2 py-1.5 text-[11px] font-medium text-muted-foreground">
                    {t('analyst.modelLabel')}
                  </p>
                  <div className="flex flex-col">
                    {models.map((m) => (
                      <button
                        key={m.id}
                        type="button"
                        aria-pressed={m.id === activeModel}
                        onClick={() => setModel(m.id)}
                        className={cn(
                          'flex items-center justify-between gap-2 rounded-sm px-2 py-1.5 text-left text-xs transition-colors hover:bg-accent',
                          m.id === activeModel ? 'text-foreground' : 'text-muted-foreground',
                        )}
                      >
                        <span className="truncate">{m.label}</span>
                        {m.id === activeModel && <Check aria-hidden className="size-3.5 text-link" />}
                      </button>
                    ))}
                  </div>
                </PopoverContent>
              </Popover>
            )}
            {messages.length > 0 && (
              <Button
                type="button"
                variant="ghost"
                size="icon"
                title={t('analyst.newChat')}
                aria-label={t('analyst.newChat')}
                onClick={() => onMessagesChange([])}
                disabled={chatMutation.isPending}
              >
                <RotateCcw aria-hidden className="size-4" />
              </Button>
            )}
            <Button
              type="submit"
              size="sm"
              loading={chatMutation.isPending}
              disabled={!draft.trim()}
            >
              <SendHorizontal aria-hidden className="size-4" />
              {t('analyst.send')}
            </Button>
          </div>
        </div>
        <p className="px-1 text-xs text-muted-foreground">{t('analyst.disclaimer')}</p>
      </form>

      <MethodologyDialog open={methodologyOpen} onOpenChange={setMethodologyOpen} />
    </div>
  )
}
