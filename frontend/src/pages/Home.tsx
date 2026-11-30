import { useEffect, useState } from 'react'
import { checkHealth } from '../lib/api'

const messages = {
  loading: 'Comprobando conexión…',
  connected: 'API conectada',
  unavailable: 'API no disponible',
}

export function Home() {
  const [status, setStatus] = useState<keyof typeof messages>('loading')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    checkHealth(controller.signal).then(
      () => { if (!controller.signal.aborted) setStatus('connected') },
      () => { if (!controller.signal.aborted) setStatus('unavailable') },
    )
    return () => controller.abort()
  }, [attempt])

  function retry() {
    setStatus('loading')
    setAttempt(value => value + 1)
  }

  return (
    <section>
      <h1>Estado de conexión</h1>
      <div className="mt-8 flex flex-wrap items-center gap-5">
        <p role="status" className="flex items-center gap-3">
          <span aria-hidden="true" className={`indicator ${status}`} />
          {messages[status]}
        </p>
        {status === 'unavailable' && <button onClick={retry}>Reintentar</button>}
      </div>
    </section>
  )
}
