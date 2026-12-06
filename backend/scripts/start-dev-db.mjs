import { randomBytes } from 'node:crypto'
import { writeFileSync } from 'node:fs'
import { connectionKey, dbKey, localConnection, readApiSecrets, run, writeApiSecrets } from '../../scripts/local-config.mjs'

try {
  writeFileSync(dbKey, randomBytes(32).toString('hex'), { flag: 'wx', mode: 0o600 })
} catch (error) {
  if (error.code !== 'EEXIST') throw error
}
const connection = localConnection()

run('el arranque de PostgreSQL', 'docker', ['compose', '-f', 'compose.yaml', 'up', '-d', '--wait', 'postgres'])

// Conservar la configuración que la integrante ya tenga para otro entorno.
const existing = readApiSecrets().get(connectionKey.toLowerCase())
if (existing && existing !== connection) {
  console.error(`PostgreSQL local está listo. La API ya tiene otra ${connectionKey}; se conservó su valor. Revisá el README antes de migrar.`)
  process.exitCode = 1
} else {
  if (!existing) {
    writeApiSecrets({ [connectionKey]: connection })
  }
  console.log('PostgreSQL de desarrollo listo en 127.0.0.1:55432/puntomed_dev. Conexión de la API configurada en user-secrets.')
}
