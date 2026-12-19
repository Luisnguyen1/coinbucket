import { Link } from '@tanstack/react-router'
import {
  Activity,
  ArrowDown,
  ArrowUp,
  BellPlus,
  BookOpen,
  Calculator,
  Funnel,
  GitCompareArrows,
  Globe,
  Layers,
  LogIn,
  SlidersHorizontal,
  Sparkles,
  Square,
  Star,
  X,
  type LucideIcon,
} from 'lucide-react'
import { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { useAuth } from '@/features/auth/hooks/use-auth'
import { CoinIcon } from '@/features/market/components/coin-icon'
import { useVisitorWatchedSlugs } from '@/features/market/hooks/use-watchlist'
import { cn } from '@/lib/utils'

import { useActiveConversation, useAgentStore } from '../agent/agent-store'
import type { AgentInterval } from '../agent/agent-types'
import { useSendContext } from '../agent/use-send-context'
import type { AnalysisMethodology } from '../types'
import { useAiModels } from '../use-analysis-queries'
import { AssistantMessage, UserBubble } from './agent-message'
import { CoinSearchPopover } from './coin-search-popover'
import { MethodologyDialog } from './methodology-dialog'

const MAX_FOCUS = 4
const INTERVALS: AgentInterval[] = ['1h', '4h', '1d']
const STYLES: AnalysisMethodology[] = [
  'comprehensive',
  'technical',
  'fundamental',
  'comparative',
  'outlook',
]

type CapabilityKey =
  'market' | 'analyze' | 'compare' | 'screen' | 'sectors' | 'convert' | 'alert' | 'watchlist'

type Capability = { key: CapabilityKey; icon: LucideIcon; personal?: boolean }

const CAPABILITIES: Capability[] = [
  { key: 'market', icon: Globe },
  { key: 'analyze', icon: Activity },
  { key: 'compare', icon: GitCompareArrows },
  { key: 'screen', icon: Funnel },
  { key: 'sectors', icon: Layers },
  { key: 'convert', icon: Calculator },
  { key: 'alert', icon: BellPlus, personal: true },
  { key: 'watchlist', icon: Star, personal: true },
]

function EmptyState({
  compact,
  coin,
  isAuthenticated,
  onPick,
}: {
  compact: boolean
  coin: string
  isAuthenticated: boolean
  onPick: (prompt: string) => void
}) {
  const { t } = useTranslation()
  const items = CAPABILITIES.filter((c) => !c.personal || isAuthenticated).slice(0, compact ? 4 : 8)

  return (
    <div className="mx-auto flex w-full max-w-2xl flex-1 flex-col items-center justify-center gap-6 py-8 text-center">
      <div className="flex flex-col items-center gap-3">
        <span className="flex size-12 items-center justify-center rounded-2xl bg-gradient-to-br from-primary/30 to-primary/5 text-link ring-1 ring-primary/25">
          <Sparkles aria-hidden className="size-6" />
        </span>
        <div className="flex flex-col gap-1.5">
          <h2 className={cn('font-semibold tracking-tight', compact ? 'text-lg' : 'text-2xl')}>
            {t('agent.greeting')}
          </h2>
          <p className="mx-auto max-w-md text-sm text-muted-foreground">
            {t('agent.greetingDesc')}
          </p>
        </div>
      </div>

      <div
        className={cn('grid w-full gap-2', compact ? 'grid-cols-1' : 'grid-cols-1 sm:grid-cols-2')}
      >
        {items.map(({ key, icon: Icon }) => {
          const prompt = t(`agent.capabilities.${key}.prompt`, { coin })
          return (
            <button
              key={key}
              type="button"
              onClick={() => onPick(prompt)}
              className="group flex items-start gap-3 rounded-xl border bg-card/60 p-3 text-left transition-all hover:-translate-y-px hover:border-primary/40 hover:bg-accent motion-reduce:transition-none motion-reduce:hover:translate-y-0"
            >
              <span className="flex size-8 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-link">
                <Icon aria-hidden className="size-4" />
              </span>
              <span className="flex min-w-0 flex-col gap-0.5">
                <span className="text-sm font-medium">{t(`agent.capabilities.${key}.title`)}</span>
                <span className="line-clamp-2 text-xs text-muted-foreground">{prompt}</span>
              </span>
            </button>
          )
        })}
      </div>

      {!isAuthenticated && (
        <p className="flex flex-wrap items-center justify-center gap-1.5 text-xs text-muted-foreground">
          {t('agent.signInHint')}
          <Link
            to="/login"
            className="inline-flex items-center gap-1 font-medium text-link hover:underline"
          >
            <LogIn aria-hidden className="size-3.5" />
            {t('agent.signIn')}
          </Link>
        </p>
      )}
    </div>
  )
}

function OptionsPopover({
  methodology,
  interval,
  model,
  onChange,
  onOpenGuide,
}: {
  methodology: AnalysisMethodology
  interval: AgentInterval
  model: string
  onChange: (patch: {
    methodology?: AnalysisMethodology
    interval?: AgentInterval
    model?: string
  }) => void
  onOpenGuide: () => void
}) {
  const { t } = useTranslation()
  const models = useAiModels().data ?? []
  const AUTO = '__auto__'

  return (
    <Popover>
      <PopoverTrigger asChild>
        <Button
          type="button"
          variant="ghost"
          size="sm"
          className="h-7 gap-1.5 px-2 text-xs text-muted-foreground hover:text-foreground"
        >
          <SlidersHorizontal aria-hidden className="size-3.5" />
          <span className="hidden sm:inline">{t('agent.options')}</span>
        </Button>
      </PopoverTrigger>
      <PopoverContent align="end" className="flex w-80 flex-col gap-4 border-0 p-4 shadow-overlay">
        <div className="flex flex-col gap-2">
          <span className="text-xs font-medium text-muted-foreground">{t('agent.style')}</span>
          <div className="flex flex-wrap gap-1.5">
            {STYLES.map((style) => (
              <button
                key={style}
                type="button"
                aria-pressed={methodology === style}
                onClick={() => onChange({ methodology: style })}
                className={cn(
                  'rounded-full border px-2.5 py-1 text-xs transition-colors',
                  methodology === style
                    ? 'border-primary/50 bg-primary/15 text-foreground'
                    : 'text-muted-foreground hover:text-foreground',
                )}
              >
                {t(`analyst.methodologies.${style}`)}
              </button>
            ))}
          </div>
        </div>

        <div className="flex flex-col gap-2">
          <span className="text-xs font-medium text-muted-foreground">{t('agent.interval')}</span>
          <div className="flex w-fit gap-0.5 rounded-lg border bg-muted/40 p-0.5" role="group">
            {INTERVALS.map((iv) => (
              <button
                key={iv}
                type="button"
                aria-pressed={iv === interval}
                onClick={() => onChange({ interval: iv })}
                className={cn(
                  'h-7 rounded-md px-3 text-xs font-medium tabular-nums transition-colors',
                  iv === interval
                    ? 'bg-card text-foreground shadow-sm'
                    : 'text-muted-foreground hover:text-foreground',
                )}
              >
                {iv}
              </button>
            ))}
          </div>
        </div>

        {models.length > 0 && (
          <div className="flex flex-col gap-2">
            <span className="text-xs font-medium text-muted-foreground">{t('agent.model')}</span>
            <Select
              value={model || AUTO}
              onValueChange={(v) => onChange({ model: v === AUTO ? '' : v })}
            >
              <SelectTrigger className="h-8 w-full text-xs">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value={AUTO} className="text-xs">
                  {t('agent.modelAuto')}
                </SelectItem>
                {models.map((m) => (
                  <SelectItem key={m.id} value={m.id} className="text-xs">
                    {m.label}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        )}

        <Button
          type="button"
          variant="outline"
          size="sm"
          className="justify-start text-xs"
          onClick={onOpenGuide}
        >
          <BookOpen aria-hidden className="size-3.5 text-link" />
          {t('agent.guide')}
        </Button>
      </PopoverContent>
    </Popover>
  )
}

function Composer({
  compact,
  running,
  busy,
  hasMessages,
  onSend,
  onStop,
}: {
  compact: boolean
  /** This conversation is streaming: show the stop button. */
  running: boolean
  /** Another conversation is streaming: sending waits until it finishes. */
  busy: boolean
  hasMessages: boolean
  onSend: (text: string) => void
  onStop: () => void
}) {
  const { t } = useTranslation()
  const [draft, setDraft] = useState('')
  const ref = useRef<HTMLTextAreaElement>(null)

  // Auto-grow up to ~8 lines.
  useLayoutEffect(() => {
    const el = ref.current
    if (!el) return
    el.style.height = 'auto'
    el.style.height = `${Math.min(el.scrollHeight, 200)}px`
  }, [draft])

  useEffect(() => {
    if (!running) ref.current?.focus({ preventScroll: true })
  }, [running])

  const submit = () => {
    if (!draft.trim() || running || busy) return
    onSend(draft)
    setDraft('')
  }

  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        submit()
      }}
      className="flex items-end gap-2 rounded-2xl border bg-card p-2 pl-3.5 shadow-sm transition-[border-color,box-shadow] focus-within:border-ring focus-within:ring-[3px] focus-within:ring-ring/50"
    >
      <textarea
        ref={ref}
        value={draft}
        onChange={(e) => setDraft(e.target.value)}
        onKeyDown={(e) => {
          if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) {
            e.preventDefault()
            submit()
          }
        }}
        rows={1}
        maxLength={4000}
        data-focus-ring="parent"
        aria-label={t('agent.placeholder')}
        placeholder={hasMessages ? t('agent.placeholderFollowUp') : t('agent.placeholder')}
        className={cn(
          'max-h-[200px] min-h-9 flex-1 resize-none bg-transparent py-2 text-sm outline-none placeholder:text-muted-foreground',
          compact && 'text-[13px]',
        )}
      />
      {running ? (
        <Button
          type="button"
          size="icon"
          variant="secondary"
          onClick={onStop}
          aria-label={t('agent.stop')}
          title={t('agent.stop')}
          className="size-9 shrink-0 rounded-xl"
        >
          <Square aria-hidden className="size-3.5 fill-current" />
        </Button>
      ) : (
        <Button
          type="submit"
          size="icon"
          disabled={!draft.trim() || busy}
          aria-label={t('agent.send')}
          title={t('agent.send')}
          className="size-9 shrink-0 rounded-xl"
        >
          <ArrowUp aria-hidden className="size-4" />
        </Button>
      )}
    </form>
  )
}

export type AgentChatProps = {
  /** Drawer mode: tighter spacing, fewer starter cards. */
  compact?: boolean
  /** Called before the agent navigates (e.g. to close the drawer). */
  onNavigate?: () => void
}

/** The AI copilot conversation: context bar, streamed messages with tool activity, composer. */
export function AgentChat({ compact = false, onNavigate }: AgentChatProps) {
  const { t } = useTranslation()
  const { isAuthenticated } = useAuth()
  const watched = useVisitorWatchedSlugs()
  const ctx = useSendContext()

  const conversation = useActiveConversation()
  const running = useAgentStore((s) => s.runningId !== null)
  const runningHere = useAgentStore((s) => s.runningId !== null && s.runningId === s.activeId)
  const send = useAgentStore((s) => s.send)
  const regenerate = useAgentStore((s) => s.regenerate)
  const stop = useAgentStore((s) => s.stop)
  const patch = useAgentStore((s) => s.patchConversation)

  const [guideOpen, setGuideOpen] = useState(false)
  const scrollRef = useRef<HTMLDivElement>(null)
  const [atBottom, setAtBottom] = useState(true)

  useEffect(() => {
    if (!conversation) useAgentStore.getState().getActive()
  }, [conversation])

  const messages = useMemo(() => conversation?.messages ?? [], [conversation?.messages])
  const last = messages.at(-1)

  // Stick to the bottom while content streams, unless the user scrolled up to read.
  useLayoutEffect(() => {
    const el = scrollRef.current
    if (el && atBottom) el.scrollTop = el.scrollHeight
  }, [messages, atBottom])

  const onScroll = useCallback(() => {
    const el = scrollRef.current
    if (!el) return
    setAtBottom(el.scrollHeight - el.scrollTop - el.clientHeight < 80)
  }, [])

  if (!conversation) return null

  const focus = conversation.focusSlugs
  const sendText = (text: string) => {
    setAtBottom(true)
    void send(conversation.id, text, ctx)
  }

  return (
    <div className="flex h-full min-h-0 flex-col">
      {/* Context bar: pinned coins + options */}
      <div
        className={cn(
          'flex shrink-0 items-center gap-1.5 border-b pb-2',
          compact ? 'px-0' : 'px-1',
        )}
      >
        <span className="hidden text-[11px] font-medium text-muted-foreground sm:inline">
          {t('agent.pinned')}
        </span>
        <div className="flex min-w-0 flex-1 flex-wrap items-center gap-1">
          {focus.map((slug) => (
            <span
              key={slug}
              className="inline-flex items-center gap-1 rounded-full border bg-background/60 py-0.5 pr-1 pl-1 text-xs"
            >
              <CoinIcon src={null} symbol={slug} slug={slug} className="size-4" />
              <span className="max-w-24 truncate">{slug}</span>
              <button
                type="button"
                aria-label={t('compare.removeCoin', { name: slug })}
                onClick={() =>
                  patch(conversation.id, { focusSlugs: focus.filter((s) => s !== slug) })
                }
                className="rounded-full p-0.5 text-muted-foreground hover:bg-accent hover:text-foreground"
              >
                <X aria-hidden className="size-3" />
              </button>
            </span>
          ))}
          <CoinSearchPopover
            selectedSlugs={focus}
            maxCoins={MAX_FOCUS}
            buttonLabel={t('agent.addCoin')}
            triggerClassName="h-6 rounded-full border-dashed px-2 text-[11px] text-muted-foreground"
            onSelectSlug={(slug) =>
              focus.length < MAX_FOCUS && patch(conversation.id, { focusSlugs: [...focus, slug] })
            }
          />
          {watched.size > 0 && focus.length === 0 && (
            <button
              type="button"
              onClick={() =>
                patch(conversation.id, { focusSlugs: Array.from(watched).slice(0, MAX_FOCUS) })
              }
              className="inline-flex h-6 items-center gap-1 rounded-full px-2 text-[11px] text-muted-foreground hover:bg-accent hover:text-foreground"
            >
              <Star aria-hidden className="size-3 text-link" />
              {t('agent.fromWatchlist')}
            </button>
          )}
        </div>
        <OptionsPopover
          methodology={conversation.methodology}
          interval={conversation.interval}
          model={conversation.model}
          onChange={(p) => patch(conversation.id, p)}
          onOpenGuide={() => setGuideOpen(true)}
        />
      </div>

      {/* Conversation */}
      <div className="relative min-h-0 flex-1">
        <div
          ref={scrollRef}
          onScroll={onScroll}
          className={cn(
            'h-full overflow-y-auto overscroll-contain',
            compact ? 'px-0.5' : 'px-1 sm:px-2',
          )}
          aria-live="polite"
          aria-busy={runningHere}
        >
          {messages.length === 0 ? (
            <div className="flex min-h-full flex-col">
              <EmptyState
                compact={compact}
                coin={(focus[0] ?? 'bitcoin').toUpperCase()}
                isAuthenticated={isAuthenticated}
                onPick={sendText}
              />
            </div>
          ) : (
            <div
              className={cn(
                'mx-auto flex w-full flex-col py-5',
                compact ? 'gap-5' : 'max-w-3xl gap-6',
              )}
            >
              {messages.map((m) =>
                m.role === 'user' ? (
                  <UserBubble key={m.id} message={m} />
                ) : (
                  <AssistantMessage
                    key={m.id}
                    message={m}
                    isLast={m.id === last?.id}
                    onNavigate={onNavigate}
                    onRegenerate={running ? undefined : () => void regenerate(conversation.id, ctx)}
                  />
                ),
              )}

              {!running &&
                last?.role === 'assistant' &&
                last.status === 'done' &&
                (last.suggestions?.length ?? 0) > 0 && (
                  <div className="flex flex-wrap gap-1.5 pl-10">
                    {last.suggestions!.map((s) => (
                      <button
                        key={s}
                        type="button"
                        onClick={() => sendText(s)}
                        className="rounded-full border bg-background/60 px-3 py-1.5 text-left text-xs text-muted-foreground transition-colors hover:border-primary/40 hover:text-foreground"
                      >
                        {s}
                      </button>
                    ))}
                  </div>
                )}
            </div>
          )}
        </div>

        {!atBottom && messages.length > 0 && (
          <button
            type="button"
            onClick={() => {
              setAtBottom(true)
              scrollRef.current?.scrollTo({
                top: scrollRef.current.scrollHeight,
                behavior: 'smooth',
              })
            }}
            aria-label={t('agent.scrollDown')}
            className="absolute bottom-3 left-1/2 flex size-8 -translate-x-1/2 items-center justify-center rounded-full border bg-card text-muted-foreground shadow-overlay hover:text-foreground"
          >
            <ArrowDown aria-hidden className="size-4" />
          </button>
        )}
      </div>

      {/* Composer */}
      <div className={cn('shrink-0 pt-2', !compact && 'mx-auto w-full max-w-3xl')}>
        <Composer
          compact={compact}
          running={runningHere}
          busy={running && !runningHere}
          hasMessages={messages.length > 0}
          onSend={sendText}
          onStop={stop}
        />
        <p className="mt-1.5 text-center text-[11px] text-muted-foreground">
          {t('agent.disclaimer')}
        </p>
      </div>

      <MethodologyDialog open={guideOpen} onOpenChange={setGuideOpen} />
    </div>
  )
}
