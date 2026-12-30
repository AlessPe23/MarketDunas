import { defineConfig } from '@playwright/test'
import { API_URL, STORAGE_STATE, WEB_URL } from './e2e/support/environment.ts'

/**
 * Pruebas sobre el sistema completo: navegador, API y SQL Server, con la base exclusiva `MarketDunas_E2E`, que se vuelve
 * a crear en cada ejecución. No usa ni modifica la base de desarrollo, y sus puertos no chocan con los de `npm run dev`.
 *
 * Usa Microsoft Edge instalado en el equipo (channel "msedge") para no descargar navegadores.
 */
export default defineConfig({
  testDir: './e2e',
  fullyParallel: true,
  workers: 4,
  reporter: [['list']],
  use: { baseURL: WEB_URL, channel: 'msedge', trace: 'off' },
  projects: [
    { name: 'setup', testMatch: /setup\.ts$/ },
    // Las consultas cuentan con cifras fijas: van antes que los flujos que registran datos.
    { name: 'views', testMatch: /views\/.*\.spec\.ts$/, dependencies: ['setup'], use: { storageState: STORAGE_STATE } },
    { name: 'flows', testMatch: /flows\/.*\.spec\.ts$/, dependencies: ['views'], use: { storageState: STORAGE_STATE } },
  ],
  webServer: [
    { command: 'node --experimental-strip-types e2e/support/start-api.ts', url: `${API_URL}/api/v1/auth/session`, reuseExistingServer: false, timeout: 180_000 },
    { command: `npm run dev -- --port ${new URL(WEB_URL).port}`, url: WEB_URL, env: { MARKETDUNAS_API: API_URL }, reuseExistingServer: false, timeout: 60_000 },
  ],
})
