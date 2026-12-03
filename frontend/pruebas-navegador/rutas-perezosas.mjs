/**
 * JQ-25. Qué archivos de código baja el navegador en cada ruta, sobre el build de verdad.
 *
 * Las páginas del panel interno, la cuenta y la verificación en dos pasos, las tarjetas y el panel
 * del prestador se cargan con `React.lazy` (App.tsx): quien entra por la portada no tiene por qué
 * bajarlas. Esto lo comprueba en Chromium, mirando las peticiones a /assets/*.js:
 *   - la portada y /planes NO bajan ninguna de las páginas de PEREZOSAS;
 *   - /interno/verificacion SÍ baja PanelInterno (la puerta del panel).
 *
 * No necesita la API ni la base: sirve `dist/` con `vite preview`. Las llamadas a /api fallan
 * (no hay API) y la puerta del panel responde «no existe», que es justo lo que pasa sin sesión:
 * igual tiene que bajar el archivo de la puerta para decidirlo, y no el de la mesa.
 *
 *   npm run build
 *   node pruebas-navegador/rutas-perezosas.mjs          (desde frontend/)
 */
import { spawn } from 'node:child_process'
import { readdirSync } from 'node:fs'
import { resolve } from 'node:path'
import { chromium } from 'playwright'

const frontend = resolve(import.meta.dirname, '..')
const PUERTO = 4179
const BASE = `http://localhost:${PUERTO}`

const PEREZOSAS = [
  'PanelInterno', 'MesaDeVerificacion', 'MiCuenta', 'MiSeguridad', 'MisTarjetas',
  'MiFicha', 'MiAgenda', 'MiActividad', 'MisResenas', 'OfrecerServicios',
]

function comprobar(texto, bien) {
  console.log(`${bien ? 'OK  ' : 'MAL '} ${texto}`)
  if (!bien) process.exitCode = 1
}

const vista = spawn(process.execPath,
  [resolve(frontend, 'node_modules/vite/bin/vite.js'), 'preview', '--port', String(PUERTO), '--strictPort'],
  { cwd: frontend, stdio: 'ignore' })

async function esperarServidor() {
  for (let i = 0; i < 50; i++) {
    try { if ((await fetch(BASE)).ok) return } catch { /* todavía no levanta */ }
    await new Promise((r) => setTimeout(r, 200))
  }
  throw new Error(`vite preview no respondió en ${BASE}. ¿Corriste npm run build?`)
}

const navegador = await (async () => { await esperarServidor(); return chromium.launch() })()

/** Los nombres de los .js de /assets que pidió la página al abrir `ruta` en una pestaña limpia. */
async function archivosDe(ruta) {
  const pagina = await navegador.newPage()
  const pedidos = []
  pagina.on('request', (p) => {
    const url = new URL(p.url())
    if (url.pathname.startsWith('/assets/') && url.pathname.endsWith('.js')) pedidos.push(url.pathname.slice(8))
  })
  await pagina.goto(BASE + ruta, { waitUntil: 'networkidle' })
  await pagina.close()
  return pedidos
}

const baja = (archivos, nombre) => archivos.some((a) => a.startsWith(`${nombre}-`))

try {
  // Sin esto, «no baja MiCuenta» pasaría también si MiCuenta volviera al bundle principal: no habría
  // archivo aparte que pedir. Cada página perezosa tiene que existir como archivo propio.
  const enDist = readdirSync(resolve(frontend, 'dist', 'assets'))
  for (const nombre of PEREZOSAS) comprobar(`${nombre} es un archivo aparte en dist/assets`, baja(enDist, nombre))

  for (const ruta of ['/', '/planes']) {
    const archivos = await archivosDe(ruta)
    console.log(`     ${ruta}: ${archivos.join(', ')}`)
    for (const nombre of PEREZOSAS) comprobar(`${ruta} no baja ${nombre}`, !baja(archivos, nombre))
  }

  const interno = await archivosDe('/interno/verificacion')
  console.log(`     /interno/verificacion: ${interno.join(', ')}`)
  comprobar('/interno/verificacion baja PanelInterno', baja(interno, 'PanelInterno'))
  comprobar('/interno/verificacion, sin sesión, no baja la mesa', !baja(interno, 'MesaDeVerificacion'))
} finally {
  await navegador.close()
  vista.kill()
}
