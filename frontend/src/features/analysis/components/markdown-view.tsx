import { Fragment, type ReactNode } from 'react'

import { cn } from '@/lib/utils'

type Block =
  | { type: 'heading'; level: 1 | 2 | 3 | 4; text: string }
  | { type: 'paragraph'; text: string }
  | { type: 'code'; lang: string; lines: string[] }
  | { type: 'blockquote'; lines: string[] }
  | { type: 'hr' }
  | { type: 'list'; ordered: boolean; items: string[] }
  | {
      type: 'table'
      headers: string[]
      alignments: Array<'left' | 'center' | 'right'>
      rows: string[][]
    }

function isTableSeparator(line: string): boolean {
  const trimmed = line.trim()
  if (!trimmed.includes('|')) return false
  const cells = splitTableRow(trimmed)
  return cells.length > 0 && cells.every((c) => /^:?-{3,}:?$/.test(c.trim()))
}

function splitTableRow(line: string): string[] {
  const trimmed = line.trim().replace(/^\|/, '').replace(/\|$/, '')
  return trimmed.split('|').map((cell) => cell.trim())
}

function parseAlignments(separatorLine: string): Array<'left' | 'center' | 'right'> {
  return splitTableRow(separatorLine).map((cell) => {
    const t = cell.trim()
    if (t.startsWith(':') && t.endsWith(':')) return 'center'
    if (t.endsWith(':')) return 'right'
    return 'left'
  })
}

function parseBlocks(markdown: string): Block[] {
  const lines = markdown.replace(/\r\n/g, '\n').split('\n')
  const blocks: Block[] = []
  let i = 0

  while (i < lines.length) {
    const line = lines[i] ?? ''
    const trimmed = line.trim()

    if (trimmed === '') {
      i++
      continue
    }

    // Fenced code block
    if (trimmed.startsWith('```')) {
      const lang = trimmed.slice(3).trim()
      const codeLines: string[] = []
      i++
      while (i < lines.length && !(lines[i] ?? '').trim().startsWith('```')) {
        codeLines.push(lines[i] ?? '')
        i++
      }
      if (i < lines.length) i++
      blocks.push({ type: 'code', lang, lines: codeLines })
      continue
    }

    // Horizontal rule
    if (/^(-{3,}|\*{3,}|_{3,})$/.test(trimmed)) {
      blocks.push({ type: 'hr' })
      i++
      continue
    }

    // Heading (# .. ####)
    const headingMatch = /^(#{1,4})\s+(.+)$/.exec(trimmed)
    if (headingMatch && headingMatch[1] && headingMatch[2]) {
      const level = Math.min(4, headingMatch[1].length) as 1 | 2 | 3 | 4
      blocks.push({ type: 'heading', level, text: headingMatch[2].trim() })
      i++
      continue
    }

    // Table (header + separator row)
    if (trimmed.includes('|') && i + 1 < lines.length && isTableSeparator(lines[i + 1] ?? '')) {
      const headers = splitTableRow(trimmed)
      const alignments = parseAlignments(lines[i + 1] ?? '')
      i += 2
      const rows: string[][] = []
      while (i < lines.length) {
        const rowLine = (lines[i] ?? '').trim()
        if (!rowLine || !rowLine.includes('|')) break
        rows.push(splitTableRow(rowLine))
        i++
      }
      blocks.push({ type: 'table', headers, alignments, rows })
      continue
    }

    // Blockquote
    if (trimmed.startsWith('>')) {
      const quoteLines: string[] = []
      while (i < lines.length && (lines[i] ?? '').trim().startsWith('>')) {
        quoteLines.push((lines[i] ?? '').trim().replace(/^>\s?/, ''))
        i++
      }
      blocks.push({ type: 'blockquote', lines: quoteLines })
      continue
    }

    // Unordered or ordered list
    const ulMatch = /^[-*+]\s+(.+)$/.exec(trimmed)
    const olMatch = /^\d+\.\s+(.+)$/.exec(trimmed)
    if (ulMatch || olMatch) {
      const ordered = Boolean(olMatch)
      const items: string[] = []
      while (i < lines.length) {
        const current = (lines[i] ?? '').trim()
        const match = ordered ? /^\d+\.\s+(.+)$/.exec(current) : /^[-*+]\s+(.+)$/.exec(current)
        if (!match?.[1]) break
        items.push(match[1])
        i++
      }
      blocks.push({ type: 'list', ordered, items })
      continue
    }

    // Paragraph (consume contiguous plain lines)
    const paraLines: string[] = []
    while (i < lines.length) {
      const nextLine = lines[i] ?? ''
      const nextTrimmed = nextLine.trim()
      if (
        nextTrimmed === '' ||
        nextTrimmed.startsWith('```') ||
        nextTrimmed.startsWith('>') ||
        /^(#{1,4})\s+/.test(nextTrimmed) ||
        /^(-{3,}|\*{3,}|_{3,})$/.test(nextTrimmed) ||
        /^[-*+]\s+/.test(nextTrimmed) ||
        /^\d+\.\s+/.test(nextTrimmed) ||
        (nextTrimmed.includes('|') && i + 1 < lines.length && isTableSeparator(lines[i + 1] ?? ''))
      ) {
        break
      }
      paraLines.push(nextTrimmed)
      i++
    }
    if (paraLines.length > 0) {
      blocks.push({ type: 'paragraph', text: paraLines.join(' ') })
    }
  }

  return blocks
}

/** Only in-app paths are clickable: model output must not be able to send users to arbitrary sites. */
function isInternalHref(url: string): boolean {
  return url.startsWith('/') && !url.startsWith('//') && !url.startsWith('/\\')
}

function externalHost(url: string): string | null {
  try {
    const parsed = new URL(url)
    return parsed.protocol === 'http:' || parsed.protocol === 'https:' ? parsed.host : null
  } catch {
    return null
  }
}

/** Inline parser for **bold**, *italic*, `code`, and [label](url). */
function renderInline(text: string): ReactNode[] {
  const tokens: ReactNode[] = []
  const pattern = /(\*\*[^*]+\*\*|\*[^*]+\*|`[^`]+`|\[[^\]]+\]\([^)]+\))/g
  let lastIndex = 0
  let match: RegExpExecArray | null
  let key = 0

  while ((match = pattern.exec(text)) !== null) {
    if (match.index > lastIndex) {
      tokens.push(text.slice(lastIndex, match.index))
    }
    const token = match[0]
    if (token.startsWith('**') && token.endsWith('**')) {
      tokens.push(
        <strong key={key++} className="font-semibold text-foreground">
          {renderInline(token.slice(2, -2))}
        </strong>,
      )
    } else if (token.startsWith('*') && token.endsWith('*')) {
      tokens.push(
        <em key={key++} className="italic">
          {renderInline(token.slice(1, -1))}
        </em>,
      )
    } else if (token.startsWith('`') && token.endsWith('`')) {
      tokens.push(
        <code
          key={key++}
          className="rounded bg-muted px-1 py-0.5 font-mono text-[0.85em] text-foreground tabular-nums"
        >
          {token.slice(1, -1)}
        </code>,
      )
    } else if (token.startsWith('[')) {
      const linkMatch = /^\[([^\]]+)\]\(([^)]+)\)$/.exec(token)
      const host = linkMatch?.[2] ? externalHost(linkMatch[2]) : null
      if (linkMatch?.[1] && linkMatch[2] && isInternalHref(linkMatch[2])) {
        tokens.push(
          <a
            key={key++}
            href={linkMatch[2]}
            className="text-link underline underline-offset-2 hover:brightness-110"
          >
            {linkMatch[1]}
          </a>,
        )
      } else if (linkMatch?.[1] && host) {
        // External: show the label and the real domain as plain text, never as a clickable link.
        tokens.push(`${linkMatch[1]} (${host})`)
      } else {
        tokens.push(token)
      }
    }
    lastIndex = pattern.lastIndex
  }

  if (lastIndex < text.length) {
    tokens.push(text.slice(lastIndex))
  }
  return tokens
}

/** XSS-safe pure React Markdown renderer tuned for CoinBucket financial reports. */
export function MarkdownView({ content, className }: { content: string; className?: string }) {
  const blocks = parseBlocks(content)

  return (
    <div
      className={cn('flex flex-col gap-2.5 text-sm leading-relaxed text-foreground/90', className)}
    >
      {blocks.map((block, index) => {
        switch (block.type) {
          case 'heading': {
            const headingClasses = {
              1: 'mt-1 text-base font-semibold tracking-tight text-foreground',
              2: 'mt-1 text-[15px] font-semibold tracking-tight text-foreground',
              3: 'mt-0.5 text-sm font-semibold text-foreground',
              4: 'text-xs font-semibold uppercase tracking-wide text-muted-foreground',
            }[block.level]
            return (
              <div key={index} role="heading" aria-level={block.level} className={headingClasses}>
                {renderInline(block.text)}
              </div>
            )
          }
          case 'paragraph':
            return (
              <p key={index} className="leading-relaxed">
                {renderInline(block.text)}
              </p>
            )
          case 'hr':
            return <hr key={index} className="my-1 border-border" />
          case 'blockquote':
            return (
              <blockquote
                key={index}
                className="rounded-md border bg-muted/40 px-3 py-2 text-xs text-muted-foreground"
              >
                {block.lines.map((line, lineIdx) => (
                  <p key={lineIdx}>{renderInline(line)}</p>
                ))}
              </blockquote>
            )
          case 'code':
            return (
              <pre
                key={index}
                className="overflow-x-auto rounded-md border bg-muted/60 p-3 font-mono text-xs text-foreground"
              >
                <code>{block.lines.join('\n')}</code>
              </pre>
            )
          case 'list': {
            const ListTag = block.ordered ? 'ol' : 'ul'
            return (
              <ListTag
                key={index}
                className={cn(
                  'flex flex-col gap-1 pl-5',
                  block.ordered ? 'list-decimal' : 'list-disc marker:text-muted-foreground',
                )}
              >
                {block.items.map((item, itemIdx) => (
                  <li key={itemIdx} className="leading-relaxed">
                    {renderInline(item)}
                  </li>
                ))}
              </ListTag>
            )
          }
          case 'table':
            return (
              <div key={index} className="overflow-x-auto rounded-md border">
                <table className="w-full border-collapse text-xs tabular-nums">
                  <thead>
                    <tr className="border-b bg-muted/50">
                      {block.headers.map((header, cellIdx) => {
                        const align = block.alignments[cellIdx] ?? 'left'
                        return (
                          <th
                            key={cellIdx}
                            className={cn(
                              'px-2.5 py-2 font-medium text-muted-foreground',
                              align === 'right' && 'text-right',
                              align === 'center' && 'text-center',
                              align === 'left' && 'text-left',
                            )}
                          >
                            {renderInline(header)}
                          </th>
                        )
                      })}
                    </tr>
                  </thead>
                  <tbody>
                    {block.rows.map((row, rowIdx) => (
                      <tr key={rowIdx} className="border-b last:border-0 hover:bg-muted/30">
                        {block.headers.map((_, cellIdx) => {
                          const align = block.alignments[cellIdx] ?? 'left'
                          return (
                            <td
                              key={cellIdx}
                              className={cn(
                                'px-2.5 py-1.5',
                                align === 'right' && 'text-right',
                                align === 'center' && 'text-center',
                                align === 'left' && 'text-left',
                              )}
                            >
                              <Fragment>{renderInline(row[cellIdx] ?? '')}</Fragment>
                            </td>
                          )
                        })}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )
        }
      })}
    </div>
  )
}
