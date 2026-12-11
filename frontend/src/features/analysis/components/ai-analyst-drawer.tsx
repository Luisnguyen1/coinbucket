import { useNavigate } from '@tanstack/react-router'
import { Maximize2, Sparkles, X } from 'lucide-react'
import { Dialog as DialogPrimitive } from 'radix-ui'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Dialog, DialogOverlay, DialogPortal } from '@/components/ui/dialog'
import type { AnalysisMethodology } from '../types'
import { useAiDrawer } from '../use-ai-drawer'
import { AiAnalystPanel, type AnalystThreadMessage } from './ai-analyst-panel'

/**
 * Global slide-over AI Research Analyst drawer (floating surface: shadow only, no border).
 * Triggered from any coin page, comparison workbench, or header "Hỏi AI" action.
 */
export function AiAnalystDrawer() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const isOpen = useAiDrawer((s) => s.isOpen)
  const focusSlugs = useAiDrawer((s) => s.focusSlugs)
  const methodology = useAiDrawer((s) => s.methodology)
  const setOpen = useAiDrawer((s) => s.setOpen)
  const close = useAiDrawer((s) => s.close)

  const [messages, setMessages] = useState<AnalystThreadMessage[]>([])

  const setFocusSlugs = (slugs: string[]) => {
    useAiDrawer.setState({ focusSlugs: slugs })
  }

  const setMethodology = (next: AnalysisMethodology) => {
    useAiDrawer.setState({ methodology: next })
  }

  const handleOpenFullPage = () => {
    close()
    void navigate({
      to: '/analyst',
      search: {
        coins: focusSlugs.length > 0 ? focusSlugs.join(',') : undefined,
        methodology,
      },
    })
  }

  return (
    <Dialog open={isOpen} onOpenChange={setOpen}>
      <DialogPortal>
        <DialogOverlay />
        <DialogPrimitive.Content
          data-slot="ai-analyst-drawer"
          className="fixed inset-y-0 right-0 z-50 flex h-dvh w-full max-w-xl flex-col bg-popover text-popover-foreground shadow-overlay outline-none duration-200 data-[state=closed]:animate-out data-[state=closed]:slide-out-to-right data-[state=open]:animate-in data-[state=open]:slide-in-from-right"
        >
          {/* Drawer Header */}
          <div className="flex items-center justify-between gap-3 border-b px-4 py-3">
            <div className="flex min-w-0 items-center gap-2">
              <span className="flex size-7 shrink-0 items-center justify-center rounded-md bg-primary/15 text-link">
                <Sparkles aria-hidden className="size-4" />
              </span>
              <div className="min-w-0">
                <DialogPrimitive.Title className="truncate text-sm font-semibold">
                  {t('analyst.drawerTitle')}
                </DialogPrimitive.Title>
                <DialogPrimitive.Description className="truncate text-xs text-muted-foreground">
                  {t('analyst.drawerSubtitle')}
                </DialogPrimitive.Description>
              </div>
            </div>

            <div className="flex shrink-0 items-center gap-1">
              <Button
                type="button"
                variant="ghost"
                size="sm"
                onClick={handleOpenFullPage}
                className="h-8 gap-1.5 px-2.5 text-xs text-muted-foreground hover:text-foreground"
              >
                <Maximize2 aria-hidden className="size-3.5" />
                {t('analyst.openFullWorkspace')}
              </Button>
              <DialogPrimitive.Close asChild>
                <Button
                  type="button"
                  variant="ghost"
                  size="icon"
                  aria-label={t('nav.closeMenu')}
                  className="size-8"
                >
                  <X aria-hidden className="size-4" />
                </Button>
              </DialogPrimitive.Close>
            </div>
          </div>

          {/* Drawer Body */}
          <div className="min-h-0 flex-1 overflow-hidden p-3 sm:p-4">
            <AiAnalystPanel
              compact
              focusSlugs={focusSlugs}
              onFocusSlugsChange={setFocusSlugs}
              methodology={methodology}
              onMethodologyChange={setMethodology}
              messages={messages}
              onMessagesChange={setMessages}
            />
          </div>
        </DialogPrimitive.Content>
      </DialogPortal>
    </Dialog>
  )
}
