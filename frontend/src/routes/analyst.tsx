import { createFileRoute } from '@tanstack/react-router'
import { BookOpen, ChevronDown, MessageSquare, Plus, Printer, Sparkles, Trash2 } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import {
  AiAnalystPanel,
  type AnalystThreadMessage,
} from '@/features/analysis/components/ai-analyst-panel'
import { MethodologyDialog } from '@/features/analysis/components/methodology-dialog'
import type { AnalysisInterval, AnalysisMethodology } from '@/features/analysis/types'
import { useFormat } from '@/lib/format'
import { seoMeta } from '@/lib/seo'
import { cn } from '@/lib/utils'

const THREADS_STORAGE_KEY = 'cb:analyst-threads'
const MAX_STORED_THREADS = 10

type AnalystSearch = {
  coins?: string
  methodology?: AnalysisMethodology
}

type AnalystThread = {
  id: string
  title: string
  focusSlugs: string[]
  methodology: AnalysisMethodology
  interval: Extract<AnalysisInterval, '1h' | '4h' | '1d'>
  model: string
  messages: AnalystThreadMessage[]
  updatedAt: string
}

function isValidMethodology(value: unknown): value is AnalysisMethodology {
  return (
    value === 'comprehensive' ||
    value === 'technical' ||
    value === 'fundamental' ||
    value === 'comparative' ||
    value === 'outlook'
  )
}

function parseInitialSlugs(coinsParam?: string): string[] {
  if (!coinsParam) return ['bitcoin']
  const parsed = Array.from(
    new Set(
      coinsParam
        .split(',')
        .map((s) => s.trim().toLowerCase())
        .filter(Boolean),
    ),
  ).slice(0, 4)
  return parsed.length > 0 ? parsed : ['bitcoin']
}

function createThread(
  focusSlugs: string[] = ['bitcoin'],
  methodology: AnalysisMethodology = 'comprehensive',
): AnalystThread {
  const id =
    typeof crypto !== 'undefined' && 'randomUUID' in crypto
      ? crypto.randomUUID()
      : `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`
  return {
    id,
    title: focusSlugs.map((s) => s.toUpperCase()).join(' · ') || 'BTC',
    focusSlugs,
    methodology,
    interval: '1h',
    model: '',
    messages: [],
    updatedAt: new Date().toISOString(),
  }
}

function loadThreads(): AnalystThread[] {
  try {
    const raw = localStorage.getItem(THREADS_STORAGE_KEY)
    if (!raw) return []
    const parsed = JSON.parse(raw)
    return Array.isArray(parsed) ? (parsed as AnalystThread[]).slice(0, MAX_STORED_THREADS) : []
  } catch {
    return []
  }
}

function saveThreads(threads: AnalystThread[]) {
  try {
    localStorage.setItem(
      THREADS_STORAGE_KEY,
      JSON.stringify(threads.slice(0, MAX_STORED_THREADS)),
    )
  } catch {
    // Ignore storage quota errors
  }
}

export const Route = createFileRoute('/analyst')({
  validateSearch: (search: Record<string, unknown>): AnalystSearch => {
    const coins = typeof search.coins === 'string' ? search.coins : undefined
    const methodology = isValidMethodology(search.methodology) ? search.methodology : undefined
    return {
      ...(coins ? { coins } : {}),
      ...(methodology ? { methodology } : {}),
    }
  },
  head: () =>
    seoMeta({
      title: 'Trợ lý Phân tích AI | CoinBucket',
      description:
        'Nghiên cứu thị trường tiền mã hóa cùng trợ lý AI sử dụng dữ liệu định lượng, chỉ báo kỹ thuật và tokenomics thời gian thực.',
    }),
  component: AnalystPage,
})

function AnalystPage() {
  const { t } = useTranslation()
  const search = Route.useSearch()
  const { relativeTime } = useFormat()

  const [threads, setThreads] = useState<AnalystThread[]>(() => {
    const stored = loadThreads()
    if (search.coins || search.methodology) {
      const fresh = createThread(
        parseInitialSlugs(search.coins),
        search.methodology ?? 'comprehensive',
      )
      return [fresh, ...stored].slice(0, MAX_STORED_THREADS)
    }
    return stored.length > 0 ? stored : [createThread()]
  })

  const [activeId, setActiveId] = useState<string>(() => threads[0]?.id ?? '')
  const [methodologyOpen, setMethodologyOpen] = useState(false)
  const searchKey = `${search.coins ?? ''}|${search.methodology ?? ''}`
  const [appliedSearchKey, setAppliedSearchKey] = useState<string>(searchKey)

  // Adjust-state-during-render when URL search changes while mounted (e.g. "Open full page" from drawer).
  if (searchKey !== appliedSearchKey) {
    setAppliedSearchKey(searchKey)
    if (search.coins || search.methodology) {
      const nextSlugs = parseInitialSlugs(search.coins)
      const nextMethod = search.methodology ?? 'comprehensive'
      const current = threads.find((th) => th.id === activeId)
      if (
        !current ||
        current.messages.length > 0 ||
        current.focusSlugs.join(',') !== nextSlugs.join(',') ||
        current.methodology !== nextMethod
      ) {
        const fresh = createThread(nextSlugs, nextMethod)
        setThreads((prev) => [fresh, ...prev].slice(0, MAX_STORED_THREADS))
        setActiveId(fresh.id)
      }
    }
  }

  // Persist up to 10 sessions whenever threads change.
  useEffect(() => {
    saveThreads(threads)
  }, [threads])

  const activeThread = threads.find((th) => th.id === activeId) ?? threads[0]

  const updateActiveThread = (updater: (current: AnalystThread) => AnalystThread) => {
    if (!activeThread) return
    setThreads((prev) => {
      const updated = prev.map((th) => (th.id === activeThread.id ? updater(th) : th))
      return [...updated].sort((a, b) => Date.parse(b.updatedAt) - Date.parse(a.updatedAt))
    })
  }

  const handleNewThread = () => {
    const fresh = createThread(
      activeThread?.focusSlugs ?? ['bitcoin'],
      activeThread?.methodology ?? 'comprehensive',
    )
    setThreads((prev) => [fresh, ...prev].slice(0, MAX_STORED_THREADS))
    setActiveId(fresh.id)
  }

  const handleDeleteThread = (id: string) => {
    setThreads((prev) => {
      const remaining = prev.filter((th) => th.id !== id)
      if (remaining.length === 0) {
        const fresh = createThread()
        setActiveId(fresh.id)
        return [fresh]
      }
      if (activeId === id) {
        setActiveId(remaining[0]?.id ?? '')
      }
      return remaining
    })
  }

  if (!activeThread) return null

  // An empty first session does not deserve a 260px column; collapse it to one line.
  const hasSessions = threads.some((thread) => thread.messages.length > 0)

  return (
    <div className="flex flex-col gap-5">
      <header className="enter-up flex flex-wrap items-end justify-between gap-3">
        <div className="flex flex-col gap-1">
          <h1 className="flex items-center gap-2 text-2xl font-semibold tracking-tight">
            <Sparkles aria-hidden className="size-6 text-link" />
            {t('analyst.title')}
          </h1>
          <p className="text-sm text-muted-foreground">{t('analyst.subtitle')}</p>
        </div>
        <div className="flex flex-wrap items-center gap-2 print:hidden">
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => setMethodologyOpen(true)}
          >
            <BookOpen aria-hidden className="size-4 text-link" />
            {t('analyst.methodologyGuide')}
          </Button>
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => window.print()}
          >
            <Printer aria-hidden className="size-4" />
            {t('analyst.printReport')}
          </Button>
        </div>
      </header>

      <div className={cn('grid gap-5', hasSessions && 'xl:grid-cols-[260px_1fr]')}>
        {/* Collapsed history: one line until a real session exists, and always below 1280px. */}
        <div
          className={cn(
            'flex items-center justify-between gap-2 rounded-lg border bg-card px-3 py-1.5 print:hidden',
            hasSessions && 'xl:hidden',
          )}
        >
          {hasSessions ? (
            <Popover>
              <PopoverTrigger asChild>
                <Button
                  type="button"
                  variant="ghost"
                  size="sm"
                  className="h-8 gap-1.5 px-2 text-xs font-medium text-muted-foreground hover:text-foreground"
                >
                  <MessageSquare aria-hidden className="size-3.5" />
                  {t('analyst.historyTitle')}
                  <span className="tabular-nums">
                    {threads.length}/{MAX_STORED_THREADS}
                  </span>
                  <ChevronDown aria-hidden className="size-3.5" />
                </Button>
              </PopoverTrigger>
              <PopoverContent align="start" className="w-72 p-1">
                <div className="flex flex-col">
                  {threads.map((thread) => (
                    <button
                      key={thread.id}
                      type="button"
                      onClick={() => setActiveId(thread.id)}
                      className={cn(
                        'flex items-center justify-between gap-2 rounded-sm px-2 py-1.5 text-left text-xs transition-colors hover:bg-accent',
                        thread.id === activeThread.id
                          ? 'bg-primary/10 text-foreground'
                          : 'text-muted-foreground',
                      )}
                    >
                      <span className="truncate">{thread.title}</span>
                      <span className="shrink-0 text-[11px] tabular-nums">
                        {relativeTime(thread.updatedAt)}
                      </span>
                    </button>
                  ))}
                </div>
              </PopoverContent>
            </Popover>
          ) : (
            <span className="flex items-center gap-1.5 px-1 text-xs font-medium text-muted-foreground">
              <MessageSquare aria-hidden className="size-3.5" />
              {t('analyst.historyTitle')}
            </span>
          )}
          <Button
            type="button"
            variant="ghost"
            size="sm"
            onClick={handleNewThread}
            className="h-8 gap-1 px-2 text-xs text-muted-foreground hover:text-foreground"
          >
            <Plus aria-hidden className="size-3.5" />
            {t('analyst.newChat')}
          </Button>
        </div>

        {hasSessions && (
          <aside className="hidden flex-col gap-2 rounded-lg border bg-card p-3 xl:flex xl:h-[calc(100dvh-13rem)] xl:min-h-[600px] xl:overflow-y-auto print:hidden">
            <div className="flex items-center justify-between gap-1 px-1 pb-1">
              <span className="text-xs font-semibold text-muted-foreground">
                {t('analyst.historyTitle')}
              </span>
              <div className="flex items-center gap-1">
                <Badge variant="outline" className="px-1.5 py-0 text-[10px] tabular-nums">
                  {threads.length}/{MAX_STORED_THREADS}
                </Badge>
                <Button
                  type="button"
                  variant="ghost"
                  size="icon"
                  onClick={handleNewThread}
                  aria-label={t('analyst.newChat')}
                  title={t('analyst.newChat')}
                  className="size-6 text-muted-foreground hover:text-foreground"
                >
                  <Plus aria-hidden className="size-3.5" />
                </Button>
              </div>
            </div>

            <div className="flex flex-col gap-1">
              {threads.map((thread) => {
                const isActive = thread.id === activeThread.id
                return (
                  <div
                    key={thread.id}
                    className={cn(
                      'group flex items-start gap-2 rounded-md border px-2.5 py-2 transition-colors',
                      isActive
                        ? 'border-primary/40 bg-primary/10'
                        : 'border-transparent hover:border-border hover:bg-muted/50',
                    )}
                  >
                    <button
                      type="button"
                      onClick={() => setActiveId(thread.id)}
                      className="flex min-w-0 flex-1 flex-col gap-1 text-left"
                    >
                      <div className="flex items-center gap-1.5">
                        <MessageSquare
                          aria-hidden
                          className={cn(
                            'size-3.5 shrink-0',
                            isActive ? 'text-link' : 'text-muted-foreground',
                          )}
                        />
                        <span className="truncate text-xs font-medium text-foreground">
                          {thread.title}
                        </span>
                      </div>
                      <div className="flex items-center justify-between gap-2 text-[11px] text-muted-foreground">
                        <span className="truncate">{thread.focusSlugs.join(', ') || 'BTC'}</span>
                        <span className="shrink-0 tabular-nums">
                          {relativeTime(thread.updatedAt)}
                        </span>
                      </div>
                    </button>

                    <button
                      type="button"
                      aria-label={t('analyst.deleteSession')}
                      onClick={() => handleDeleteThread(thread.id)}
                      className="rounded p-1 text-muted-foreground opacity-0 transition-opacity group-hover:opacity-100 hover:bg-background hover:text-destructive focus-visible:opacity-100"
                    >
                      <Trash2 aria-hidden className="size-3.5" />
                    </button>
                  </div>
                )
              })}
            </div>
          </aside>
        )}

        {/* Active AI Analyst Workspace */}
        <section className="flex min-h-[600px] min-w-0 flex-col xl:h-[calc(100dvh-13rem)] xl:min-h-[600px] print:h-auto print:min-h-0">
          <AiAnalystPanel
            focusSlugs={activeThread.focusSlugs}
            onFocusSlugsChange={(nextSlugs) =>
              updateActiveThread((curr) => ({
                ...curr,
                focusSlugs: nextSlugs,
                title:
                  curr.messages.length === 0
                    ? nextSlugs.map((s) => s.toUpperCase()).join(' · ') || 'BTC'
                    : curr.title,
                updatedAt: new Date().toISOString(),
              }))
            }
            methodology={activeThread.methodology}
            onMethodologyChange={(nextMethodology) =>
              updateActiveThread((curr) => ({
                ...curr,
                methodology: nextMethodology,
                updatedAt: new Date().toISOString(),
              }))
            }
            interval={activeThread.interval}
            onIntervalChange={(nextInterval) =>
              updateActiveThread((curr) => ({
                ...curr,
                interval: nextInterval,
                updatedAt: new Date().toISOString(),
              }))
            }
            model={activeThread.model}
            onModelChange={(nextModel) =>
              updateActiveThread((curr) => ({
                ...curr,
                model: nextModel,
                updatedAt: new Date().toISOString(),
              }))
            }
            messages={activeThread.messages}
            onMessagesChange={(nextMessages) =>
              updateActiveThread((curr) => {
                const firstUser = nextMessages.find((m) => m.role === 'user')
                return {
                  ...curr,
                  title: firstUser
                    ? firstUser.content.slice(0, 48)
                    : curr.focusSlugs.map((s) => s.toUpperCase()).join(' · ') || 'BTC',
                  messages: nextMessages,
                  updatedAt: new Date().toISOString(),
                }
              })
            }
          />
        </section>
      </div>

      <MethodologyDialog open={methodologyOpen} onOpenChange={setMethodologyOpen} />
    </div>
  )
}
