import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useLocation, useNavigate } from 'react-router'
import { usePageTitle } from '../../lib/usePageTitle'
import { IdentityError, registerPatient, roleNavigation, type Field } from './api'
import { useSession } from './SessionContext'

const inputClass = 'w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-2 text-body-md text-light-on-surface focus:border-light-secondary focus-visible:ring-2 focus-visible:ring-light-secondary focus:outline-none'

function getSafeReturnTo(state: unknown, search: string): string | null {
  const fromState =
    state && typeof state === 'object' && 'returnTo' in state
      ? (state as { returnTo?: unknown }).returnTo
      : undefined
  const candidate = typeof fromState === 'string' ? fromState : new URLSearchParams(search).get('returnTo')
  if (typeof candidate !== 'string' || !candidate.startsWith('/') || candidate.startsWith('//')) {
    return null
  }
  return candidate
}

export function AuthPage({ mode }: { mode: 'register' | 'login' }) {
  const isRegistration = mode === 'register'
  const title = isRegistration ? 'Crear cuenta de paciente' : 'Ingresar'
  usePageTitle(title)
  const { session, user } = useSession()
  const navigate = useNavigate()
  const location = useLocation()
  const request = useRef<AbortController | null>(null)
  const errorSummary = useRef<HTMLDivElement>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<IdentityError | null>(null)
  const [retryAt, setRetryAt] = useState<number>()
  const registered = !isRegistration && location.state?.registered === true
  const returnTo = getSafeReturnTo(location.state, location.search)

  useEffect(() => () => request.current?.abort(), [])
  useEffect(() => { if (error) errorSummary.current?.focus() }, [error])
  useEffect(() => {
    if (retryAt === undefined) return
    const deadline = retryAt
    let timer: ReturnType<typeof setTimeout>
    function releaseWhenReady() {
      const remaining = deadline - Date.now()
      if (remaining <= 0) {
        setRetryAt(undefined)
      } else {
        timer = setTimeout(releaseWhenReady, Math.min(remaining, 2_147_483_647))
      }
    }
    releaseWhenReady()
    return () => clearTimeout(timer)
  }, [retryAt])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (request.current || (retryAt && retryAt > Date.now())) return
    const values = new FormData(event.currentTarget)
    const displayName = String(values.get('displayName') ?? '').trim()
    const email = String(values.get('email') ?? '').trim()
    const password = String(values.get('password') ?? '')
    const fields: Partial<Record<Field, string>> = {}
    if (isRegistration && (!displayName.length || displayName.length > 100)) {
      fields.displayName = 'Ingresá un nombre de hasta 100 caracteres.'
    }
    if (!/^[^\s@]+@[^\s@]+$/.test(email) || email.length > 256) {
      fields.email = 'Ingresá un correo electrónico válido de hasta 256 caracteres.'
    }
    if (password.length < (isRegistration ? 15 : 1) || password.length > 128) {
      fields.password = isRegistration ? 'Usá entre 15 y 128 caracteres.' : 'Ingresá una contraseña de hasta 128 caracteres.'
    }
    if (Object.keys(fields).length) {
      setError(new IdentityError('Revisá los datos ingresados.', 400, fields))
      return
    }

    const controller = new AbortController()
    request.current = controller
    setBusy(true)
    setError(null)
    try {
      if (isRegistration) {
        await registerPatient({ displayName, email, password }, controller.signal)
        if (!controller.signal.aborted) {
          navigate('/ingresar', {
            replace: true,
            state: returnTo ? { registered: true, returnTo } : { registered: true },
          })
        }
      } else {
        const account = await session.signIn({ email, password }, controller.signal)
        if (!controller.signal.aborted) {
          const destination =
            account.role === 'Patient' && returnTo
              ? returnTo
              : roleNavigation[account.role].destination
          navigate(destination, { replace: true })
        }
      }
    } catch (cause) {
      if (!controller.signal.aborted && !(cause instanceof DOMException && cause.name === 'AbortError')) {
        const issue = cause instanceof IdentityError ? cause : new IdentityError('No pudimos completar la solicitud.')
        setError(issue)
        setRetryAt(issue.retryAt !== undefined && issue.retryAt > Date.now() ? issue.retryAt : undefined)
      }
    } finally {
      request.current = null
      if (!controller.signal.aborted) setBusy(false)
    }
  }

  function field(name: Field, label: string, type: string, autoComplete: string, maxLength: number) {
    const message = error?.fields[name]
    const description = message ? `${name}-error` : name === 'password' && isRegistration ? 'password-hint' : undefined
    return (
      <div className="flex flex-col gap-1">
        <label htmlFor={name} className="font-label text-label-md">{label}</label>
        <input id={name} name={name} type={type} autoComplete={autoComplete} maxLength={maxLength}
          required aria-invalid={message ? true : undefined} aria-describedby={description} className={`${inputClass} aria-invalid:border-light-error`} />
        {name === 'password' && isRegistration && !message && <p id="password-hint" className="text-body-sm text-light-on-surface-variant">Usá entre 15 y 128 caracteres.</p>}
        {message && <p id={`${name}-error`} className="text-body-sm text-light-error">{message}</p>}
      </div>
    )
  }

  return (
    <main className="flex-1 w-full max-w-lg mx-auto px-page-margin py-gutter-xl">
      <section className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-lg">
        <h1 className="font-headline text-headline-md text-light-primary mb-gutter-md">{title}</h1>
        {user ? (
          <Link
            className="text-light-secondary underline"
            to={user.role === 'Patient' && returnTo ? returnTo : roleNavigation[user.role].destination}
          >
            Continuar con mi sesión
          </Link>
        ) : (
          <>
            {registered && <p role="status" className="mb-4">Tu cuenta se creó. Ya podés ingresar.</p>}
            <form noValidate onSubmit={submit} aria-busy={busy} className="flex flex-col gap-4">
              {error && <div role="alert" ref={errorSummary} tabIndex={-1} className="text-light-error">{error.message}</div>}
              <fieldset disabled={busy} className="flex flex-col gap-4 min-w-0">
                {isRegistration && field('displayName', 'Nombre', 'text', 'name', 100)}
                {field('email', 'Correo electrónico', 'email', 'username', 256)}
                {field('password', 'Contraseña', 'password', isRegistration ? 'new-password' : 'current-password', 128)}
                <button type="submit" disabled={retryAt !== undefined}
                  className="rounded bg-light-primary text-light-on-primary px-4 py-2 font-label text-label-lg hover:bg-light-primary-container focus-visible:ring-2 focus-visible:ring-light-secondary focus-visible:ring-offset-2 disabled:opacity-60">
                  {busy ? 'Enviando…' : isRegistration ? 'Crear cuenta' : 'Ingresar'}
                </button>
              </fieldset>
            </form>
            <p className="mt-4 text-body-md">
              <Link
                className="text-light-secondary underline"
                to={isRegistration ? '/ingresar' : '/registro'}
                state={returnTo ? { returnTo } : undefined}
              >
                {isRegistration ? 'Ya tengo una cuenta' : 'Crear una cuenta de paciente'}
              </Link>
            </p>
          </>
        )}
      </section>
    </main>
  )
}
