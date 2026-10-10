import { useState } from 'react'

import { cn } from '@/lib/utils'

type CoinIconProps = {
  src: string | null
  symbol: string
  className?: string
}

export function CoinIcon({ src, symbol, className }: CoinIconProps) {
  const [failed, setFailed] = useState(false)

  if (!src || failed) {
    return (
      <span
        aria-hidden
        className={cn(
          'inline-flex size-6 shrink-0 items-center justify-center rounded-full bg-muted text-[10px] font-semibold text-muted-foreground',
          className,
        )}
      >
        {symbol.slice(0, 3).toUpperCase()}
      </span>
    )
  }

  return (
    <img
      src={src}
      alt=""
      loading="lazy"
      onError={() => setFailed(true)}
      className={cn('size-6 shrink-0 rounded-full', className)}
    />
  )
}
