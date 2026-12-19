import { useQuery } from '@tanstack/react-query'
import { Check, Plus } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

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
import { Skeleton } from '@/components/ui/skeleton'
import { marketKeys } from '@/features/market/api/market-api'
import { CoinIcon } from '@/features/market/components/coin-icon'
import { api, unwrap } from '@/lib/api/client'
import { useDebouncedValue } from '@/lib/use-debounced-value'
import { cn } from '@/lib/utils'

const MAX_FOCUS_COINS = 4

/** Reusable searchable coin picker popover (shared between AI Analyst and /compare). */
export function CoinSearchPopover({
  selectedSlugs,
  maxCoins = MAX_FOCUS_COINS,
  onSelectSlug,
  buttonLabel,
  disabled,
  triggerClassName,
  align = 'start',
}: {
  selectedSlugs: string[]
  maxCoins?: number
  onSelectSlug: (slug: string) => void
  buttonLabel: string
  disabled?: boolean
  triggerClassName?: string
  align?: 'start' | 'center' | 'end'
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
          className={cn('h-7 gap-1 px-2.5 text-xs', triggerClassName)}
        >
          <Plus aria-hidden className="size-3.5" />
          {buttonLabel}
        </Button>
      </PopoverTrigger>
      <PopoverContent className="w-72 border-0 p-0 shadow-overlay" align={align}>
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
                      <span className="ml-auto text-[11px] text-muted-foreground uppercase">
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
