/**
 * JQ-21. Prueba de `dos-pasos.mjs` SIN base ni API: Vite y una API de identidad simulada en el
 * navegador (page.route) que verifica los códigos como la de verdad (Totp.cs: ±1 paso de 30 s, y
 * un paso ya usado no vuelve a servir, como `GastarPasoTotpAsync`).
 *
 * Recorre lo mismo que hacen los guiones `*-interna.mjs` con la cuenta del panel: entrar sin la
 * verificación → activarla (alta + confirmar, que corta la sesión) → entrar por /entrar con el
 * segundo paso → quitarla. Y el caso de la corrida cortada: la cuenta con la verificación activa y
 * un guion que no conoce el secreto se detiene con el aviso, no se queda colgado.
 *
 * Y las entradas que no llegan ni a la página ni al código (vistas el 3-dic con la API real: el
 * guion esperaba 30 s y caía en `waitForURL`): la cuenta con datos pendientes (ES-2) y la cuenta que
 * no se pudo leer. Las dos tienen que decir qué pasó, y enseguida.
 *
 * Tarda ~1 a 2 minutos: cada código nuevo espera, si hace falta, al paso siguiente.
 *
 * Necesita Vite arriba (sin la API):   npx vite --port 5192 --strictPort
 *   node pruebas-navegador/dos-pasos-simulado.mjs     (desde frontend/)
 */
import { chromium } from 'playwright'
import { codigoTotp, CUENTA_CON_DATOS_PENDIENTES, CUENTA_CON_MFA_HUERFANO, DosPasos, pasoActual } from './dos-pasos.mjs'

const BASE = process.env.ZASS_BASE ?? 'http://localhost:5192'
const CORREO = 'demo-andrea-quilodran@zass.local'
const CLAVE = 'demo-zass-2026'

function comprobar(texto, bien) {
  console.log(`${bien ? 'OK  ' : 'MAL '} ${texto}`)
  if (!bien) process.exitCode = 1
}

/** La cuenta del lado de la API simulada. */
const cuenta = {
  secretoPendiente: null, secreto: null, ultimoPaso: -1, dentro: false, rechazos: 0,
  datosPendientes: [], cuentaCaida: false,
}

/** Como Totp.PasoDelCodigo + GastarPasoTotpAsync: ±1 paso, y solo un paso posterior al último usado. */
function gastar(secreto, codigo) {
  const ahora = pasoActual()
  for (let d = -1; d <= 1; d++) {
    const paso = ahora + d
    if (codigoTotp(secreto, paso) === codigo && paso > cuenta.ultimoPaso) {
      cuenta.ultimoPaso = paso
      return true
    }
  }
  cuenta.rechazos++
  return false
}

async function simular(contexto) {
  await contexto.route((u) => u.pathname.startsWith('/api/'), async (ruta) => {
    const p = new URL(ruta.request().url()).pathname
    const cuerpo = ruta.request().postDataJSON?.() ?? null
    const json = (c, s = 200) => ruta.fulfill({ status: s, contentType: 'application/json', body: JSON.stringify(c) })
    const malo = () => json({ title: 'No se pudo', detail: 'El código no es válido.' }, 400)
    const usuario = {
      id: 'u', correo: CORREO, nombre: 'Andrea', correoVerificado: true, roles: ['prestador'],
      datosPendientes: cuenta.datosPendientes,
    }

    if (p === '/api/auth/csrf') return json({ token: 't' })
    if (p === '/api/mi/cuenta') {
      if (cuenta.dentro && cuenta.cuentaCaida) return json({ title: 'Error inesperado' }, 500)
      return cuenta.dentro ? json(usuario) : json({ title: 'No autorizado' }, 401)
    }
    if (p === '/api/auth/sesion') {
      if (cuerpo?.contrasena !== CLAVE) return json({ title: 'No' }, 401)
      if (cuenta.secreto) return json({ mfaRequerido: true, desafio: 'd-1', expiraEn: new Date(Date.now() + 3e5).toISOString() })
      cuenta.dentro = true
      return json({ usuarioId: 'u', roles: usuario.roles, correoVerificado: true })
    }
    if (p === '/api/auth/sesion/mfa') {
      if (!cuenta.secreto || cuerpo?.desafio !== 'd-1' || !gastar(cuenta.secreto, cuerpo?.codigo)) return malo()
      cuenta.dentro = true
      return json({ usuarioId: 'u', roles: usuario.roles, correoVerificado: true })
    }
    if (!cuenta.dentro) return json({ title: 'No autorizado' }, 401)
    if (p === '/api/mi/mfa/alta') {
      cuenta.secretoPendiente = 'JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP'
      return json({ secreto: cuenta.secretoPendiente, uriOtpauth: 'otpauth://totp/x' })
    }
    if (p === '/api/mi/mfa/confirmar') {
      if (cuerpo?.contrasena !== CLAVE || !gastar(cuenta.secretoPendiente, cuerpo?.codigo)) return malo()
      cuenta.secreto = cuenta.secretoPendiente
      cuenta.secretoPendiente = null
      cuenta.dentro = false   // la API corta la sesión al confirmar
      return json({ codigos: [] })
    }
    if (p === '/api/mi/mfa/desactivar') {
      if (cuerpo?.contrasena !== CLAVE || !gastar(cuenta.secreto, cuerpo?.codigo)) return malo()
      cuenta.secreto = null
      cuenta.dentro = false
      return ruta.fulfill({ status: 204 })
    }
    noSimuladas.add(p)
    return json({ title: 'No simulado' }, 404)
  })
}

const noSimuladas = new Set()
const navegador = await chromium.launch()
const errores = []

async function entrar(dosPasos) {
  const contexto = await navegador.newContext({ viewport: { width: 1100, height: 900 } })
  await simular(contexto)
  const pagina = await contexto.newPage()
  pagina.on('pageerror', (e) => errores.push(e.message))
  await pagina.goto(`${BASE}/entrar`, { waitUntil: 'networkidle' })
  await pagina.getByLabel('Correo').fill(CORREO)
  await pagina.getByLabel('Contraseña').fill(CLAVE)
  await pagina.getByRole('button', { name: /^entrar$/i }).click()
  await dosPasos.segundoPasoSiLoPide(pagina)
  return pagina
}

const dosPasos = new DosPasos()
try {
  const inicio = Date.now()
  const p1 = await entrar(dosPasos)
  const directo = Date.now() - inicio
  comprobar(`sin la verificación la API no pide el código: entra directo, sin esperar al código (${directo} ms)`,
    !new URL(p1.url()).pathname.startsWith('/entrar') && directo < 5_000)
  await dosPasos.activar(p1, CLAVE)
  comprobar('activar: la cuenta queda con la verificación', cuenta.secreto !== null && dosPasos.activa)
  comprobar('activar: la sesión quedó cortada', cuenta.dentro === false)
  await p1.context().close()

  const p2 = await entrar(dosPasos)
  comprobar('con la verificación, entra por /entrar escribiendo el código', !new URL(p2.url()).pathname.startsWith('/entrar') && cuenta.dentro)
  await dosPasos.quitar(p2, CLAVE)
  comprobar('quitar: la cuenta queda sin la verificación', cuenta.secreto === null && !dosPasos.activa)
  await p2.context().close()
  comprobar(`ningún código rechazado (${cuenta.rechazos}); cada uso esperó a un paso nuevo`, cuenta.rechazos === 0)
  console.log(`INFO el recorrido tardó ${Math.round((Date.now() - inicio) / 1000)} s`)

  // La corrida cortada: la cuenta quedó con la verificación y este guion no conoce el secreto.
  cuenta.secreto = 'JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP'
  let aviso = ''
  try { await entrar(new DosPasos()) } catch (e) { aviso = e.message }
  comprobar('con la verificación huérfana, se detiene con el aviso', aviso === CUENTA_CON_MFA_HUERFANO)
  cuenta.secreto = null

  /** Entra con un guion nuevo y devuelve el error y cuánto tardó en darlo. */
  async function fallaAlEntrar() {
    cuenta.dentro = false
    const t = Date.now()
    try { await entrar(new DosPasos()); return { mensaje: '', ms: Date.now() - t } } catch (e) { return { mensaje: e.message, ms: Date.now() - t } }
  }

  // Datos pendientes (ES-2): la sesión se abre, pero la pantalla pide completar y la URL no cambia.
  cuenta.datosPendientes = ['telefono']
  const datos = await fallaAlEntrar()
  comprobar(`con datos pendientes, dice que faltan datos y no espera (${datos.ms} ms)`,
    datos.mensaje === CUENTA_CON_DATOS_PENDIENTES && datos.ms < 5_000)
  cuenta.datosPendientes = []

  // La cuenta no se pudo leer: /entrar queda con «no pudimos cargar tu cuenta».
  cuenta.cuentaCaida = true
  const caida = await fallaAlEntrar()
  comprobar(`con la cuenta sin poder leerse, cita el aviso de la pantalla y no espera (${caida.ms} ms)`,
    caida.mensaje.startsWith('La pantalla de entrar se quedó con el aviso «Tu contraseña era correcta')
    && caida.ms < 5_000)
  cuenta.cuentaCaida = false
} finally {
  await navegador.close()
  if (noSimuladas.size) console.log('INFO rutas no simuladas (404):', [...noSimuladas].join(', '))
  comprobar(`sin errores de JavaScript en la página${errores.length ? ': ' + errores.join(' / ') : ''}`, errores.length === 0)
}
