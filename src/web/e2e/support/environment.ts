export const API_URL = 'http://localhost:5081'
export const WEB_URL = 'http://localhost:5174'
/** Sesión de la cuenta de prueba. No se versiona. */
export const STORAGE_STATE = 'test-results/session.json'
/** Segunda cuenta: solo autoriza ajustes. Nadie autoriza lo que solicita. */
export const AUTHORIZER_STATE = 'test-results/authorizer.json'

/** Nombre fijo: las pruebas borran esta base, así que nunca debe apuntar a otra. */
export const DATABASE = 'MarketDunas_E2E'
export const CONNECTION = `Server=${process.env.MARKETDUNAS_E2E_SERVER ?? 'localhost'};Database=${DATABASE};Integrated Security=true;Encrypt=true;TrustServerCertificate=true`

/** Cuenta que solo existe en la base de pruebas. */
export const ADMIN = { userName: 'e2e.admin', displayName: 'Cuenta de prueba', password: 'solo para pruebas locales' }
export const AUTHORIZER = { userName: 'e2e.autoriza', displayName: 'Cuenta que autoriza', password: 'solo para pruebas locales' }
