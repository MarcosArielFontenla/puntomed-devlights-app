import { randomBytes } from 'node:crypto'
import { apiProject, backend, developmentEnvironment, frontend, readApiSecrets, run, writeApiSecrets } from './local-config.mjs'

try {
  run('el arranque de PostgreSQL', process.execPath, ['backend/scripts/start-dev-db.mjs'])

  const secrets = readApiSecrets()
  const missing = {}
  for (const [key, value] of Object.entries({
    'Jwt:Issuer': 'PuntoMed.Local',
    'Jwt:Audience': 'PuntoMed.Api.Local',
    'Jwt:SigningKey': randomBytes(32).toString('base64'),
  })) {
    if (!secrets.get(key.toLowerCase())?.trim()) {
      missing[key] = value
      secrets.set(key.toLowerCase(), value)
    }
  }
  const env = developmentEnvironment(secrets)
  if (Object.keys(missing).length) writeApiSecrets(missing)

  run('dotnet tool restore', 'dotnet', ['tool', 'restore'], { cwd: backend })
  run('dotnet restore', 'dotnet', ['restore', 'PuntoMed.sln', '--locked-mode'], { cwd: backend })
  run('la compilación de la API', 'dotnet', ['build', apiProject, '--no-restore'], { cwd: backend, env })
  const efOptions = ['--no-build', '--project', apiProject, '--startup-project', apiProject, '--', '--environment', 'Development']
  const contextList = run('la detección de contextos de EF Core', 'dotnet', [
    'ef', 'dbcontext', 'list', '--json', ...efOptions,
  ], { cwd: backend, env, stdio: ['ignore', 'pipe', 'inherit'] })
  const contexts = JSON.parse(contextList)
  if (!contexts.length) throw new Error('EF Core no encontró contextos registrados en la API.')
  for (const { name, fullName } of contexts) {
    console.log(`Aplicando migraciones de ${name}…`)
    run(`la migración de ${name}`, 'dotnet', [
      'ef', 'database', 'update', '--context', fullName, ...efOptions,
    ], { cwd: backend, env })
  }
  run('el aprovisionamiento de roles', 'dotnet', [
    'run', '--no-build', '--project', apiProject, '--launch-profile', 'http', '--', 'provision-identity',
  ], { cwd: backend, env })

  const windows = process.platform === 'win32'
  run('npm ci', windows ? 'cmd.exe' : 'npm', windows ? ['/d', '/c', 'npm.cmd', 'ci'] : ['ci'], {
    cwd: frontend,
  })
  console.log('Entorno listo. Ejecutá npm run dev para levantar PuntoMed.')
} catch (error) {
  console.error(error.message)
  process.exitCode = 1
}
