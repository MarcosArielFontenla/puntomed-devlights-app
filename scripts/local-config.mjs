import { spawnSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'

const root = fileURLToPath(new URL('../', import.meta.url))
export const backend = fileURLToPath(new URL('../backend/', import.meta.url))
export const frontend = fileURLToPath(new URL('../frontend/', import.meta.url))
export const apiProject = 'src/API/PuntoMed.API.csproj'
export const dbKey = new URL('../.puntomed-dev-password.key', import.meta.url)
export const connectionKey = 'ConnectionStrings:DefaultConnection'

export function run(step, command, args, options = {}) {
  const result = spawnSync(command, args, {
    cwd: root, encoding: 'utf8', stdio: 'inherit', ...options,
  })
  if (result.error) throw new Error(`Falló ${step}: ${result.error.message}`)
  if (result.status !== 0) {
    throw new Error(`Falló ${step} (salida ${result.status ?? result.signal}).`)
  }
  return result.stdout
}

export function readApiSecrets() {
  const output = run('la lectura de User Secrets', 'dotnet', ['user-secrets', 'list', '--project', apiProject], {
    cwd: backend,
    stdio: ['ignore', 'pipe', 'inherit'],
  })
  const secrets = new Map()
  for (const line of output.split(/\r?\n/)) {
    const separator = line.indexOf(' = ')
    if (separator !== -1) secrets.set(line.slice(0, separator).toLowerCase(), line.slice(separator + 3))
  }
  return secrets
}

export function writeApiSecrets(values) {
  run('la configuración de User Secrets', 'dotnet', ['user-secrets', 'set', '--project', apiProject], {
    cwd: backend,
    input: JSON.stringify(values),
    stdio: ['pipe', 'inherit', 'inherit'],
  })
}

export function localConnection() {
  let password
  try {
    password = readFileSync(dbKey, 'utf8').trim()
  } catch (error) {
    if (error.code !== 'ENOENT') throw error
    throw new Error('Ejecutá npm run setup desde la raíz para preparar la base de desarrollo.')
  }
  if (!/^[a-f0-9]{64}$/.test(password)) {
    throw new Error('Revisá el archivo local .puntomed-dev-password.key antes de iniciar PostgreSQL.')
  }
  return `Host=127.0.0.1;Port=55432;Database=puntomed_dev;Username=puntomed_dev;Password=${password}`
}

export function developmentEnvironment(secrets) {
  const connection = localConnection()
  if (secrets.get(connectionKey.toLowerCase()) !== connection) {
    throw new Error('La conexión en User Secrets debe apuntar al PostgreSQL local. Revisá el README y ejecutá npm run setup desde la raíz.')
  }

  // Explicit child settings take precedence over configuration from the parent terminal.
  const local = {
    ConnectionStrings__DefaultConnection: connection,
    DOTNET_ENVIRONMENT: 'Development',
    ASPNETCORE_ENVIRONMENT: 'Development',
  }
  for (const key of ['Issuer', 'Audience', 'SigningKey']) {
    const value = secrets.get(`jwt:${key.toLowerCase()}`)
    if (!value?.trim()) {
      throw new Error(`Falta Jwt:${key}. Ejecutá npm run setup desde la raíz.`)
    }
    if (key === 'SigningKey') {
      const base64 = value.replace(/\s/g, '')
      if (!/^(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?$/.test(base64)
        || Buffer.from(base64, 'base64').length < 32) {
        throw new Error('Jwt:SigningKey debe contener al menos 32 bytes codificados en Base64. Revisá User Secrets.')
      }
    }
    local[`Jwt__${key}`] = value
  }
  const overridden = new Set([
    ...Object.keys(local).map(key => key.toLowerCase().replaceAll('__', ':')),
    'directory:seeddemodata',
    'professionals:seeddemodata',
  ])
  const env = Object.fromEntries(Object.entries(process.env).filter(([name]) => {
    const key = name.toLowerCase().replaceAll('__', ':')
    const configKey = key.replace(/^(?:aspnetcore_|dotnet_)/, '')
    return !overridden.has(key) && !overridden.has(configKey)
      && !/^(?:sqlconnstr|sqlazureconnstr|mysqlconnstr|customconnstr|postgresqlconnstr)_defaultconnection$/.test(configKey)
  }))
  return { ...env, ...local }
}
