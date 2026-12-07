import { spawn, spawnSync } from 'node:child_process'
import { existsSync } from 'node:fs'
import { createServer } from 'node:net'
import { join } from 'node:path'
import { once } from 'node:events'
import { setTimeout as delay } from 'node:timers/promises'
import { apiProject, backend, developmentEnvironment, frontend, readApiSecrets, run } from './local-config.mjs'

const windows = process.platform === 'win32'
const children = []
let stopping = false

async function checkPort(port) {
  for (const host of ['127.0.0.1', '::1']) {
    const server = createServer().listen({ port, host })
    try {
      await once(server, 'listening')
    } catch (error) {
      if (host === '::1' && ['EAFNOSUPPORT', 'EADDRNOTAVAIL'].includes(error.code)) continue
      if (error.code === 'EADDRINUSE') {
        throw new Error(`El puerto ${port} está ocupado. Cerrá el servicio que lo usa.`)
      }
      throw error
    }
    await new Promise(resolve => server.close(resolve))
  }
}

function stopGroup(child, signal) {
  try {
    process.kill(-child.pid, signal)
  } catch (error) {
    if (error.code !== 'ESRCH') throw error
  }
}

async function stop(code) {
  if (stopping) return
  stopping = true
  process.exitCode = code

  const started = children.filter(child => child.pid)
  if (windows) {
    for (const child of started) {
      spawnSync('taskkill.exe', ['/PID', String(child.pid), '/T', '/F'], { stdio: 'ignore', windowsHide: true })
    }
  } else {
    for (const child of started) stopGroup(child, 'SIGTERM')
    await delay(1500)
    for (const child of started) stopGroup(child, 'SIGKILL')
  }
}

function start(name, command, args, cwd, env) {
  // On Windows npm and its children share the console's Ctrl+C event.
  const child = spawn(command, args, {
    cwd, env, stdio: ['ignore', 'pipe', 'pipe'], detached: !windows,
  })
  child.stdout.pipe(process.stdout, { end: false })
  child.stderr.pipe(process.stderr, { end: false })
  children.push(child)
  child.once('error', error => {
    console.error(`No se pudo iniciar ${name}: ${error.message}`)
    void stop(1)
  })
  child.once('exit', () => {
    if (stopping) return
    console.error(`${name} se cerró. Si falta preparación, ejecutá npm run setup desde la raíz.`)
    void stop(1)
  })
}

try {
  const vite = join(frontend, 'node_modules', 'vite', 'bin', 'vite.js')
  if (!existsSync(vite)) {
    throw new Error('Faltan las dependencias del frontend. Ejecutá npm run setup desde la raíz.')
  }
  const env = developmentEnvironment(readApiSecrets())
  await Promise.all([checkPort(5080), checkPort(5173)])
  run('el arranque de PostgreSQL', 'docker', ['compose', '-f', 'compose.yaml', 'up', '-d', '--no-recreate', '--wait', 'postgres'])

  process.on('SIGINT', () => void stop(0))
  process.on('SIGTERM', () => void stop(0))
  console.log('API: http://localhost:5080 | Frontend: http://localhost:5173 | Ctrl+C para detener ambos')
  start('la API', 'dotnet', ['run', '--project', apiProject, '--launch-profile', 'http', '--no-restore'], backend, {
    ...env, Directory__SeedDemoData: 'true', Professionals__SeedDemoData: 'true',
  })
  start('Vite', process.execPath, [vite], frontend, { ...process.env, VITE_API_BASE_URL: 'http://localhost:5080' })
} catch (error) {
  console.error(error.message)
  await stop(1)
}
