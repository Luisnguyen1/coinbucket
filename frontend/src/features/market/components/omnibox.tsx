import { useQuery } from '@tanstack/react-query'
import { useNavigate } from '@tanstack/react-router'
import { Search, SearchX } from 'lucide-react'
import { useCallback, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'

import {
  Command,
  CommandEmpty,
  CommandGroup,
  CommandInput,
  CommandItem,
  CommandList,
} from '@/components/ui/command'
import { Dialog, DialogContent, DialogTitle } from '@/components/ui/dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { api, unwrap } from '@/lib/api/client'
import { useDebouncedValue } from '@/lib/use-debounced-value'

import { marketKeys } from '../api/market-api'
import { CoinIcon } from './coin-icon'
import {
  clearRecentSearches,
  rememberRecentSearch,
  useRecentSearches,
  type RecentSearch,
} from '../hooks/use-recent-searches'

const SEARCH_DEBOUNCE_MS = 300
const RESULT_LIMIT = 8

/**
 * ⌘K/Ctrl+K omnibox (LST-005). Header trigger + global hotkey open a cmdk palette
 * that searches coins through the market API (debounced 300ms), keeps the last 5
 * picks in localStorage (cb:recent-searches) and navigates on Enter. Arrow-key
 * navigation and Enter selection come from cmdk itself. Matches are highlighted
 * in the brand amber; recents lead with the coin's brand mark.
 */
export function Omnibox() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const [open, setOpen] = useState(false)
  const [query, setQuery] = useState('')
  // The API only sees the debounced text: no half-typed flash of stale results.
  const debouncedQuery = useDebouncedValue(query.trim(), SEARCH_DEBOUNCE_MS).trim()

  // Global hotkey: Cmd/Ctrl+K anywhere in the app.
  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === 'k') {
        event.preventDefault()
        setOpen((prev) => !prev)
      }
    }
    window.addEventListener('keydown', onKeyDown)
    return () => window.removeEventListener('keydown', onKeyDown)
  }, [])

  const go = useCallback(
    (entry: RecentSearch) => {
      rememberRecentSearch(entry)
      setOpen(false)
      setQuery('')
      void navigate({ to: '/coins/$slug', params: { slug: entry.slug } })
    },
    [navigate],
  )

  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        className="inline-flex h-8 w-8 shrink-0 items-center justify-center gap-2 whitespace-nowrap rounded-md border border-border bg-background/60 text-xs text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none xl:w-40 xl:justify-start xl:px-2.5"
        aria-label={t('palette.open')}
      >
        <Search aria-hidden className="size-3.5 shrink-0" />
        <span className="hidden truncate xl:inline">{t('palette.label')}</span>
        <kbd className="ml-auto hidden rounded border bg-muted px-1 py-0.5 font-sans text-[10px] text-muted-foreground xl:inline">
          {t('palette.hint')}
        </kbd>
      </button>

      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent
          className="max-w-md gap-0 overflow-hidden p-0 sm:max-w-lg"
          showCloseButton={false}
        >
          <DialogTitle className="sr-only">{t('palette.label')}</DialogTitle>
          <Command shouldFilter={false} className="rounded-xl">
            <CommandInput
              value={query}
              onValueChange={setQuery}
              placeholder={t('palette.placeholder')}
              aria-label={t('palette.label')}
            />
            <CommandList className="p-1.5">
              {debouncedQuery === '' ? (
                <RecentGroup onSelect={go} />
              ) : (
                <ResultsGroup query={debouncedQuery} onSelect={go} />
              )}
            </CommandList>
          </Command>
          {/* Keyboard hints: key caps only — the gestures are universal. */}
          <div
            aria-hidden
            className="flex items-center gap-4 border-t px-3 py-2 text-[11px] text-muted-foreground"
          >
            <Hint keys={['↑', '↓']} />
            <Hint keys={['↵']} />
            <Hint keys={['esc']} />
          </div>
        </DialogContent>
      </Dialog>
    </>
  )
}

function Hint({ keys }: { keys: string[] }) {
  return (
    <span className="inline-flex items-center gap-1">
      {keys.map((key) => (
        <kbd
          key={key}
          className="inline-flex h-5 min-w-5 items-center justify-center rounded border bg-muted px-1 font-sans text-[10px] tabular-nums"
        >
          {key}
        </kbd>
      ))}
    </span>
  )
}

function Row({
  entry,
  query,
  onSelect,
}: {
  entry: RecentSearch
  query?: string
  onSelect: () => void
}) {
  return (
    <CommandItem value={entry.slug} onSelect={onSelect} className="gap-2.5 py-2">
      <CoinIcon src={null} symbol={entry.symbol} slug={entry.slug} className="size-6" />
      <span className="truncate text-sm">
        <Highlight text={entry.name} query={query} />
      </span>
      <span className="ml-auto text-xs text-muted-foreground uppercase">{entry.symbol}</span>
    </CommandItem>
  )
}

/** Highlights the first case-insensitive occurrence of `query` inside `text` in brand amber. */
export function Highlight({ text, query }: { text: string; query?: string }) {
  if (!query) return <>{text}</>
  const index = text.toLowerCase().indexOf(query.toLowerCase())
  if (index === -1) return <>{text}</>
  return (
    <>
      {text.slice(0, index)}
      <mark className="rounded-[3px] bg-primary/15 px-0.5 text-link">
        {text.slice(index, index + query.length)}
      </mark>
      {text.slice(index + query.length)}
    </>
  )
}

function RecentGroup({ onSelect }: { onSelect: (entry: RecentSearch) => void }) {
  const { t } = useTranslation()
  const recents = useRecentSearches()
  if (recents.length === 0) return null
  return (
    <CommandGroup heading={t('palette.recent')}>
      {recents.map((entry) => (
        <Row key={entry.slug} entry={entry} onSelect={() => onSelect(entry)} />
      ))}
      <CommandItem
        value="__clear_recent__"
        onSelect={() => clearRecentSearches()}
        className="text-xs text-muted-foreground"
      >
        {t('palette.clearRecent')}
      </CommandItem>
    </CommandGroup>
  )
}

function ResultsGroup({
  query,
  onSelect,
}: {
  query: string
  onSelect: (entry: RecentSearch) => void
}) {
  const { t } = useTranslation()

  const results = useQuery({
    queryKey: [...marketKeys.all, 'omnibox', query],
    queryFn: () =>
      unwrap(
        api.GET('/api/market/coins', {
          params: { query: { page: 1, pageSize: RESULT_LIMIT, sort: 'rank', search: query } },
        }),
      ),
    staleTime: 60_000,
    placeholderData: (previous) => previous,
  })

  const coins = results.data?.items ?? []

  if (results.isLoading && coins.length === 0) {
    return (
      <div aria-hidden className="flex flex-col gap-1 p-1">
        {Array.from({ length: 4 }, (_, i) => (
          <div key={i} className="flex items-center gap-2.5 px-2 py-2">
            <Skeleton className="size-6 rounded-full" />
            <Skeleton className="h-4" style={{ width: `${72 + ((i * 37) % 56)}px` }} />
          </div>
        ))}
      </div>
    )
  }

  if (coins.length === 0) {
    return (
      <CommandEmpty className="flex flex-col items-center gap-2 py-8">
        <span className="flex size-10 items-center justify-center rounded-full bg-muted">
          <SearchX aria-hidden className="size-5 text-muted-foreground" />
        </span>
        <span>{t('palette.noResults')}</span>
      </CommandEmpty>
    )
  }

  return (
    <CommandGroup heading={t('palette.results')}>
      {coins.map((coin) => (
        <Row
          key={coin.id}
          entry={{ slug: coin.slug, name: coin.name, symbol: coin.symbol }}
          query={query}
          onSelect={() => onSelect({ slug: coin.slug, name: coin.name, symbol: coin.symbol })}
        />
      ))}
    </CommandGroup>
  )
}
