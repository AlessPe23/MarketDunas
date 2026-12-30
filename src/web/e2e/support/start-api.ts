/** Vuelve a crear la base de pruebas con las migraciones reales y deja la API en ejecución. */
import { spawn, spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'
import { API_URL, CONNECTION } from './environment.ts'

const cwd = fileURLToPath(new URL('../../../api', import.meta.url))
const env = { ...process.env, ConnectionStrings__MarketDunas: CONNECTION, ASPNETCORE_ENVIRONMENT: 'Testing', ASPNETCORE_URLS: API_URL }
const project = ['--project', 'MarketDunas.Api']

function run(...args: string[]) {
  const { status } = spawnSync('dotnet', args, { cwd, env, stdio: 'inherit' })
  if (status !== 0) throw new Error(`Falló «dotnet ${args.join(' ')}». Si la API de desarrollo está abierta, ciérrala e inténtalo de nuevo.`)
}

run('tool', 'restore')
run('build', 'MarketDunas.Api', '--nologo', '-v', 'q')
run('ef', 'database', 'drop', '--force', '--no-build', ...project)
run('ef', 'database', 'update', '--no-build', ...project)

const api = spawn('dotnet', ['run', '--no-build', '--no-launch-profile', ...project], { cwd, env, stdio: 'inherit' })
api.on('exit', (code) => process.exit(code ?? 0))
for (const signal of ['SIGINT', 'SIGTERM'] as const) process.on(signal, () => api.kill(signal))
