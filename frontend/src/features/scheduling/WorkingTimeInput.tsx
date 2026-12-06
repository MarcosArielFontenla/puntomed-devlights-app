import { useState } from 'react'
import { isWorkingTime, timeFormatMessage } from './schedule'

const field = 'min-w-0 w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-2 pr-9 text-body-md text-light-on-surface focus:border-light-secondary focus-visible:ring-2 focus-visible:ring-light-secondary focus:outline-none aria-invalid:border-light-error'

type Props = {
  id: string
  label: string
  value: string
  intervalErrorId?: string
  onChange: (value: string) => void
}

export function WorkingTimeInput({ id, label, value, intervalErrorId, onChange }: Props) {
  const [showFormatError, setShowFormatError] = useState(false)
  const formatError = showFormatError && !isWorkingTime(value)
  const errorId = formatError ? `${id}-format` : intervalErrorId

  return (
    <div className="relative mt-1">
      <div className="relative">
        <input type="text" inputMode="numeric" autoComplete="off" spellCheck={false}
          value={value} placeholder="HH:mm" aria-label={label} aria-invalid={!!errorId}
          aria-describedby={errorId} className={field}
          onFocus={() => setShowFormatError(false)}
          onBlur={() => setShowFormatError(true)}
          onChange={(event) => {
            const next = event.target.value
            onChange(/^\d{4}$/.test(next) ? `${next.slice(0, 2)}:${next.slice(2)}` : next)
          }} />
        <span aria-hidden="true" className="pointer-events-none absolute inset-y-0 right-3 flex items-center text-light-on-surface">
          <span className="material-symbols-outlined text-[14px]! font-normal">schedule</span>
        </span>
      </div>
      {formatError && <span id={errorId} className="mt-1 block text-body-sm text-light-error">{timeFormatMessage}</span>}
    </div>
  )
}
