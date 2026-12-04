import { useEffect } from 'react'

/** Actualiza el título de la pestaña del navegador según la pantalla. */
export function usePageTitle(title: string) {
  useEffect(() => {
    document.title = `${title} — PuntoMed`
  }, [title])
}