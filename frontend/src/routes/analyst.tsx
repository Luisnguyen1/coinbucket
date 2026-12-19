import { createFileRoute } from '@tanstack/react-router'
import { History, SquarePen, Trash2 } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { useAgentStore } from '@/features/analysis/agent/agent-store'
import type { AgentConversation } from '@/features/analysis/agent/agent-types'
import { AgentChat } from '@/features/analysis/components/agent-chat'
import type { AnalysisMethodology } from '@/features/analysis/types'
import { useFormat } from '@/lib/format'
import { seoMeta } from '@/lib/seo'
import { cn } from '@/lib/utils'

type AnalystSearch = {
  coins?: string
  methodology?: AnalysisMethodology
}

const METHODOLOGIES: AnalysisMethodology[] = [
  'comprehensive',
  'technical',
  'fundamental',
  'comparative',
  'outlook',
]

export const Route = createFileRoute('/analyst')({
  validateSearch: (search: Record<string, unknown>): AnalystSearch => {
    const coins = typeof search.coins === 'string' ? search.coins : undefined
    const methodology = METHODOLOGIES.find((m) => m === search.methodology)
    return {
      ...(coins ? { coins } : {}),
      ...(methodology ? { methodology } : {}),
    }
  },
  head: () =>
    seoMeta({
      title: 'AI Copilot | CoinBucket',
      description:
        'Trợ lý AI nghiên cứu thị trường crypto: đọc giá trực tiếp, phân tích kỹ thuật, so sánh, lọc coin và quản lý cảnh báo giá cho bạn.',
    }),
  component: AnalystPage,
})

function ConversationList({
  conversations,
  activeId,
  runningId,
  onSelect,
  onDelete,
}: {
  conversations: AgentConversation[]
  activeId: string | null
  runningId: string | null
  onSelect: (id: string) => void
  onDelete: (id: string) => void
}) {
  const { t } = useTranslation()
  const { relativeTime } = useFormat()
  const visible = conversations.filter((c) => c.messages.length > 0 || c.id === activeId)

  if (visible.length === 0) {
    return (
      <p className="px-2 py-6 text-center text-xs text-muted-foreground">{t('agent.noHistory')}</p>
    )
  }

  return (
    <ul className="flex flex-col gap-0.5">
      {visible.map((c) => {
        const active = c.id === activeId
        return (
          <li key={c.id} className="group relative">
            <button
              type="button"
              onClick={() => onSelect(c.id)}
              aria-current={active ? 'true' : undefined}
              className={cn(
                'flex w-full flex-col gap-0.5 rounded-lg px-2.5 py-2 pr-8 text-left transition-colors',
                active
                  ? 'bg-accent text-foreground'
                  : 'text-muted-foreground hover:bg-accent/60 hover:text-foreground',
              )}
            >
              <span className="flex items-center gap-1.5 text-[13px] font-medium">
                {runningId === c.id ? (
                  <span
                    className="size-1.5 shrink-0 animate-pulse rounded-full bg-link"
                    aria-hidden
                  />
                ) : null}
                <span className="truncate">{c.title || t('agent.untitled')}</span>
              </span>
              <span className="truncate text-[11px] opacity-80">
                {relativeTime(c.updatedAt)}
                {c.focusSlugs.length > 0 && ` · ${c.focusSlugs.join(', ')}`}
              </span>
            </button>
            <button
              type="button"
              aria-label={t('agent.deleteChat')}
              title={t('agent.deleteChat')}
              onClick={() => onDelete(c.id)}
              className="absolute top-2 right-1.5 rounded-md p-1 text-muted-foreground transition-opacity hover:bg-background hover:text-destructive focus-visible:opacity-100 [@media(hover:hover)]:opacity-0 [@media(hover:hover)]:group-hover:opacity-100"
            >
              <Trash2 aria-hidden className="size-3.5" />
            </button>
          </li>
        )
      })}
    </ul>
  )
}

function AnalystPage() {
  const { t } = useTranslation()
  const search = Route.useSearch()
  const conversations = useAgentStore((s) => s.conversations)
  const activeId = useAgentStore((s) => s.activeId)
  const runningId = useAgentStore((s) => s.runningId)
  const setActive = useAgentStore((s) => s.setActive)
  const remove = useAgentStore((s) => s.removeConversation)
  const newConversation = useAgentStore((s) => s.newConversation)
  const focusOn = useAgentStore((s) => s.focusOn)
  const [historyOpen, setHistoryOpen] = useState(false)

  // Deep links like /analyst?coins=bitcoin,ethereum pin those coins.
  useEffect(() => {
    if (search.coins || search.methodology) {
      focusOn(search.coins?.split(','), search.methodology)
    }
  }, [search.coins, search.methodology, focusOn])

  const list = (
    <ConversationList
      conversations={conversations}
      activeId={activeId}
      runningId={runningId}
      onSelect={(id) => {
        setActive(id)
        setHistoryOpen(false)
      }}
      onDelete={remove}
    />
  )

  return (
    <div className="enter-up flex h-[calc(100dvh-6.5rem)] min-h-[520px] gap-4 sm:h-[calc(100dvh-7.5rem)]">
      {/* Conversations (desktop) */}
      <aside className="hidden w-64 shrink-0 flex-col gap-2 border-r pr-3 lg:flex">
        <Button
          type="button"
          variant="outline"
          className="justify-start gap-2"
          onClick={() => newConversation()}
        >
          <SquarePen aria-hidden className="size-4" />
          {t('agent.newChat')}
        </Button>
        <p className="mt-2 px-2.5 text-xs font-semibold text-muted-foreground">
          {t('agent.history')}
        </p>
        <div className="-mr-1 min-h-0 flex-1 overflow-y-auto pr-1">{list}</div>
      </aside>

      <section className="flex min-w-0 flex-1 flex-col gap-2">
        <div className="flex items-center gap-2">
          <h1 className="flex-1 truncate text-base font-semibold tracking-tight">
            {t('agent.title')}
          </h1>
          <Popover open={historyOpen} onOpenChange={setHistoryOpen}>
            <PopoverTrigger asChild>
              <Button type="button" variant="ghost" size="sm" className="gap-1.5 lg:hidden">
                <History aria-hidden className="size-4" />
                {t('agent.history')}
              </Button>
            </PopoverTrigger>
            <PopoverContent
              align="end"
              className="max-h-[60dvh] w-72 overflow-y-auto border-0 p-2 shadow-overlay"
            >
              {list}
            </PopoverContent>
          </Popover>
          <Button
            type="button"
            variant="ghost"
            size="sm"
            className="gap-1.5 lg:hidden"
            onClick={() => newConversation()}
          >
            <SquarePen aria-hidden className="size-4" />
            <span className="sr-only sm:not-sr-only">{t('agent.newChat')}</span>
          </Button>
        </div>
        <div className="min-h-0 flex-1">
          <AgentChat />
        </div>
      </section>
    </div>
  )
}
