import { useNavigate } from '@tanstack/react-router'
import { Maximize2, SquarePen, Sparkles, X } from 'lucide-react'
import { Dialog as DialogPrimitive } from 'radix-ui'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Dialog, DialogOverlay, DialogPortal } from '@/components/ui/dialog'

import { useAgentStore } from '../agent/agent-store'
import { useAiDrawer } from '../use-ai-drawer'
import { AgentChat } from './agent-chat'

/**
 * Global slide-over AI copilot (floating surface: shadow only, no border). Opened from coin pages, compare,
 * screener, watchlist, insights or the header. Shares its conversation with the full /analyst page.
 */
export function AiAnalystDrawer() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const isOpen = useAiDrawer((s) => s.isOpen)
  const setOpen = useAiDrawer((s) => s.setOpen)
  const close = useAiDrawer((s) => s.close)
  const newConversation = useAgentStore((s) => s.newConversation)
  const running = useAgentStore((s) => s.runningId !== null)

  const openFullPage = () => {
    close()
    void navigate({ to: '/analyst' })
  }

  return (
    <Dialog open={isOpen} onOpenChange={setOpen}>
      <DialogPortal>
        <DialogOverlay />
        <DialogPrimitive.Content
          data-slot="ai-analyst-drawer"
          className="fixed inset-y-0 right-0 z-50 flex h-dvh w-full max-w-xl flex-col bg-popover text-popover-foreground shadow-overlay duration-200 outline-none data-[state=closed]:animate-out data-[state=closed]:slide-out-to-right data-[state=open]:animate-in data-[state=open]:slide-in-from-right"
        >
          <div className="flex items-center justify-between gap-3 px-4 pt-3 pb-2">
            <div className="flex min-w-0 items-center gap-2.5">
              <span className="flex size-8 shrink-0 items-center justify-center rounded-xl bg-gradient-to-br from-primary/30 to-primary/5 text-link ring-1 ring-primary/25">
                <Sparkles aria-hidden className="size-4" />
              </span>
              <div className="min-w-0">
                <DialogPrimitive.Title className="truncate text-sm font-semibold">
                  {t('agent.drawerTitle')}
                </DialogPrimitive.Title>
                <DialogPrimitive.Description className="truncate text-xs text-muted-foreground">
                  {t('agent.drawerSubtitle')}
                </DialogPrimitive.Description>
              </div>
            </div>

            <div className="flex shrink-0 items-center gap-0.5">
              <Button
                type="button"
                variant="ghost"
                size="icon"
                className="size-8 text-muted-foreground hover:text-foreground"
                disabled={running}
                onClick={() => newConversation()}
                aria-label={t('agent.newChat')}
                title={t('agent.newChat')}
              >
                <SquarePen aria-hidden className="size-4" />
              </Button>
              <Button
                type="button"
                variant="ghost"
                size="icon"
                className="size-8 text-muted-foreground hover:text-foreground"
                onClick={openFullPage}
                aria-label={t('agent.openFull')}
                title={t('agent.openFull')}
              >
                <Maximize2 aria-hidden className="size-4" />
              </Button>
              <DialogPrimitive.Close asChild>
                <Button
                  type="button"
                  variant="ghost"
                  size="icon"
                  aria-label={t('agent.close')}
                  className="size-8"
                >
                  <X aria-hidden className="size-4" />
                </Button>
              </DialogPrimitive.Close>
            </div>
          </div>

          <div className="min-h-0 flex-1 px-4 pb-3">
            <AgentChat compact onNavigate={close} />
          </div>
        </DialogPrimitive.Content>
      </DialogPortal>
    </Dialog>
  )
}
