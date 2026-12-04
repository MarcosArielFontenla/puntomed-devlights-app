import { useState } from 'react'

interface ImageWithFallbackProps {
  src: string
  alt: string
  className?: string
  fallbackIcon?: string
  fallbackLabel?: string
}

/** Muestra la imagen; si no hay URL o falla la carga, muestra un panel con un ícono. */
export function ImageWithFallback({
  src,
  alt,
  className = '',
  fallbackIcon = 'local_hospital',
  fallbackLabel,
}: ImageWithFallbackProps) {
  const [hasError, setHasError] = useState(false)

  if (hasError || !src) {
    return (
      <div
        role="img"
        aria-label={alt}
        className={`bg-soft-blue text-light-primary flex flex-col items-center justify-center gap-1.5 select-none ${className}`}
      >
        <span className="material-symbols-outlined text-[28px]" aria-hidden="true">
          {fallbackIcon}
        </span>
        {fallbackLabel && (
          <span className="font-label text-label-sm text-center px-2 truncate max-w-full">
            {fallbackLabel}
          </span>
        )}
      </div>
    )
  }

  return (
    <img
      src={src}
      alt={alt}
      referrerPolicy="no-referrer"
      onError={() => setHasError(true)}
      className={className}
    />
  )
}