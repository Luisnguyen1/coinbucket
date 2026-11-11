import { Check, Copy } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Button, type ButtonProps } from '@/components/ui/button'

type CopyButtonProps = Omit<ButtonProps, 'onClick' | 'children'> & {
  value: string
  /** Visually distinct label for screen readers when there is no visible text. */
  label?: string
  children?: React.ReactNode
}

/** Copies `value` to the clipboard and confirms with a check mark for two seconds. */
export function CopyButton({
  value,
  label,
  children,
  variant = 'outline',
  size,
  ...props
}: CopyButtonProps) {
  const { t } = useTranslation()
  const [copied, setCopied] = useState(false)

  useEffect(() => {
    if (!copied) return
    const timer = window.setTimeout(() => setCopied(false), 2_000)
    return () => window.clearTimeout(timer)
  }, [copied])

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(value)
      setCopied(true)
    } catch {
      // Clipboard unavailable (insecure context) — the value stays selectable as text.
    }
  }

  return (
    <Button
      type="button"
      variant={copied ? 'secondary' : variant}
      size={size}
      // Icon-only buttons need a stable accessible name; text buttons name themselves.
      aria-label={!children && label ? t('account.common.copyLabel', { label }) : undefined}
      onClick={() => void copy()}
      {...props}
    >
      {copied ? <Check aria-hidden className="size-4" /> : <Copy aria-hidden className="size-4" />}
      {children}
    </Button>
  )
}
