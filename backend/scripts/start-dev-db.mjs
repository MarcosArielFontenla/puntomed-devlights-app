import { randomBytes } from 'node:crypto'
import { readFileSync, writeFileSync } from 'node:fs'
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const root = fileURLToPath(new URL('../../', import.meta.url))
const key = new URL('../../.puntomed-dev-password.key', import.meta.url)
const project = 'backend/src/API/PuntoMed.API.csproj'
const setting = 'ConnectionStrings:DefaultConnection'

function run(command, args, options = {}) {
  const result = spawnSync(command, args, {
    cwd: root, encoding: 'utf8', stdio: 'inherit', ...options,
  })
  if (result.error) throw result.error
  if (result.status !== 0) throw new Error(`Falló ${command} ${args[0]} (salida ${result.status}).`)
  return result.stdout
}

try {
  writeFileSync(key, randomBytes(32).toString('hex'), { flag: 'wx', mode: 0o600 })
} catch (error) {
  if (error.code !== 'EEXIST') throw error
}
const password = readFileSync(key, 'utf8').trim()
if (!/^[a-f0-9]{64}$/.test(password)) {
  throw new Error('Revisá el archivo local .puntomed-dev-password.key antes de iniciar PostgreSQL.')
}
const connection = `Host=127.0.0.1;Port=55432;Database=puntomed_dev;Username=puntomed_dev;Password=${password}`

run('docker', ['compose', '-f', 'compose.yaml', 'up', '-d', '--wait', 'postgres'])

// Conservar la configuración que la integrante ya tenga para otro entorno.
const secrets = run('dotnet', ['user-secrets', 'list', '--project', project], {
  stdio: ['ignore', 'pipe', 'inherit'],
})
const existing = secrets.split(/\r?\n/).find(line => line.toLowerCase().startsWith(setting.toLowerCase() + ' = '))
if (existing && existing.slice(existing.indexOf(' = ') + 3) !== connection) {
  console.error(`PostgreSQL local está listo. La API ya tiene otra ${setting}; se conservó su valor. Revisá el README antes de migrar.`)
  process.exitCode = 1
} else {
  if (!existing) {
    run('dotnet', ['user-secrets', 'set', '--project', project], {
      input: JSON.stringify({ [setting]: connection }),
      stdio: ['pipe', 'inherit', 'inherit'],
    })
  }
  console.log('PostgreSQL de desarrollo listo en 127.0.0.1:55432/puntomed_dev. Conexión de la API configurada en user-secrets.')
}
