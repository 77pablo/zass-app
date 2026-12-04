/**
 * JQ-21. La verificación en dos pasos para los guiones del panel interno (`*-interna.mjs`).
 *
 * Desde el 22-nov-2026 el panel exige MFA: con el rol pero sin MFA, la API responde 403
 * `mfa_requerido` (RolVigente.cs) y la pantalla manda a activarlo. Las cuentas de demostración no lo
 * traen, así que cada guion lo activa al empezar y lo quita al terminar, por la API de verdad:
 *
 *   alta (API-81) → confirmar con contraseña y código (API-82; corta la sesión) → entrar con el
 *   segundo paso (API-79, desde la pantalla /entrar) → … → desactivar con contraseña y código (API-83).
 *
 * El código TOTP se calcula aquí con node:crypto (RFC 6238: HMAC-SHA1, 6 dígitos, 30 s), igual que
 * Zass.Aplicacion/Identidad/Totp.cs. La API no acepta dos veces el mismo paso de 30 s
 * (`GastarPasoTotpAsync`), así que cada código nuevo espera, si hace falta, al paso siguiente: una
 * corrida suma hasta ~1,5 minutos de esperas.
 *
 * El secreto vive solo en memoria y nunca se imprime. Activar y desactivar dejan un aviso por correo
 * en la cola (con `Zass__Correo__Proveedor=Ninguno` no sale) y su registro de auditoría: es historial.
 */
import { createHmac } from 'node:crypto'

const ALFABETO = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'
const SEGUNDOS = 30

function desdeBase32(texto) {
  let bits = 0
  let valor = 0
  const salida = []
  for (const letra of texto.replace(/=+$/, '').toUpperCase()) {
    const i = ALFABETO.indexOf(letra)
    if (i < 0) throw new Error('El secreto no es base32.')
    valor = (valor << 5) | i
    bits += 5
    if (bits >= 8) {
      salida.push((valor >>> (bits - 8)) & 0xff)
      bits -= 8
    }
  }
  return Buffer.from(salida)
}

/** El código de 6 dígitos de un paso (RFC 6238), como `Totp.Codigo` de la API. */
export function codigoTotp(secretoBase32, paso) {
  const contador = Buffer.alloc(8)
  contador.writeBigUInt64BE(BigInt(paso))
  const hash = createHmac('sha1', desdeBase32(secretoBase32)).update(contador).digest()
  const d = hash[hash.length - 1] & 0x0f
  const binario = ((hash[d] & 0x7f) << 24) | (hash[d + 1] << 16) | (hash[d + 2] << 8) | hash[d + 3]
  return String(binario % 1_000_000).padStart(6, '0')
}

export const pasoActual = () => Math.floor(Date.now() / 1000 / SEGUNDOS)
const esperar = (ms) => new Promise((r) => setTimeout(r, ms))

/** Una petición a la API desde la página, con su cookie y su token CSRF. */
function pedir(pagina, ruta, cuerpo) {
  return pagina.evaluate(async ({ ruta, cuerpo }) => {
    const { token } = await (await fetch('/api/auth/csrf', { credentials: 'include' })).json()
    const r = await fetch(ruta, {
      method: 'POST', credentials: 'include',
      headers: { 'Content-Type': 'application/json', 'X-CSRF-Token': token },
      body: cuerpo === undefined ? undefined : JSON.stringify(cuerpo),
    })
    return { estado: r.status, texto: await r.text() }
  }, { ruta, cuerpo })
}

export class DosPasos {
  #secreto = null
  #ultimoPaso = -1

  get activa() { return this.#secreto !== null }

  /** Un código de un paso que la API todavía no vio: si el de ahora ya se usó, espera al siguiente. */
  async codigoNuevo() {
    while (pasoActual() <= this.#ultimoPaso) await esperar(500)
    this.#ultimoPaso = pasoActual()
    return codigoTotp(this.#secreto, this.#ultimoPaso)
  }

  /**
   * Activa la verificación en la cuenta con la que `pagina` tiene sesión. La API corta esa sesión
   * al confirmar (sello de seguridad): después hay que volver a entrar, con el segundo paso.
   */
  async activar(pagina, contrasena) {
    const alta = await pedir(pagina, '/api/mi/mfa/alta')
    if (alta.estado !== 200) throw new Error(`No se pudo empezar el alta de la verificación en dos pasos (${alta.estado}): ${alta.texto}`)
    this.#secreto = JSON.parse(alta.texto).secreto
    const confirmada = await pedir(pagina, '/api/mi/mfa/confirmar', { contrasena, codigo: await this.codigoNuevo() })
    if (confirmada.estado !== 200) {
      this.#secreto = null
      throw new Error(`No se pudo confirmar la verificación en dos pasos (${confirmada.estado}): ${confirmada.texto}`)
    }
  }

  /** Quita la verificación de la cuenta con la que `pagina` tiene sesión (entró con el segundo paso). */
  async quitar(pagina, contrasena) {
    const r = await pedir(pagina, '/api/mi/mfa/desactivar', { contrasena, codigo: await this.codigoNuevo() })
    if (r.estado !== 200 && r.estado !== 204) throw new Error(`No se pudo quitar la verificación en dos pasos (${r.estado}): ${r.texto}`)
    this.#secreto = null
  }

  /**
   * Después de «Entrar» en /entrar: si la pantalla pide el código, lo escribe. Sin secreto (la cuenta
   * quedó con la verificación activa de una corrida que se cortó), se detiene con qué hacer.
   *
   * Si la API no pide el código, la sesión queda abierta y la pantalla se va de /entrar: eso es lo
   * normal antes de activar la verificación. Cualquier otra pantalla (datos pendientes, un aviso, nada)
   * se informa por su nombre en vez de esperar 30 s a una navegación que no va a llegar.
   */
  async segundoPasoSiLoPide(pagina) {
    const primero = await enQueQuedo(pagina, { conCodigo: true })
    if (primero.tipo === 'dentro') return
    if (primero.tipo !== 'codigo') throw new Error(await explicar(primero, pagina))
    if (!this.activa) throw new Error(CUENTA_CON_MFA_HUERFANO)
    await pagina.getByLabel('Código').fill(await this.codigoNuevo())
    await pagina.getByRole('button', { name: 'Verificar y entrar' }).click()
    const despues = await enQueQuedo(pagina, { conCodigo: false })
    if (despues.tipo !== 'dentro') throw new Error(await explicar(despues, pagina))
  }
}

/**
 * Lo primero que pasa en /entrar después de enviar: se fue de /entrar, pide el código, pide completar
 * los datos de la cuenta (ES-2: la URL no cambia, `Marco` pone esa pantalla en lugar de la página) o
 * muestra un aviso (contraseña, límite de intentos, «no pudimos cargar tu cuenta», código malo).
 */
async function enQueQuedo(pagina, { conCodigo, timeout = 30_000 }) {
  const principal = pagina.locator('main')
  const aviso = principal.getByRole('alert').first()
  const senales = [
    pagina.waitForURL((u) => !u.pathname.startsWith('/entrar'), { timeout }).then(() => ({ tipo: 'dentro' })),
    principal.getByRole('heading', { name: 'Completa los datos de tu cuenta' }).waitFor({ timeout })
      .then(() => ({ tipo: 'datos' })),
    aviso.waitFor({ timeout }).then(async () => ({ tipo: 'aviso', texto: (await aviso.textContent())?.trim() })),
  ]
  if (conCodigo) {
    senales.push(principal.getByRole('heading', { name: 'Verificación en dos pasos' }).waitFor({ timeout })
      .then(() => ({ tipo: 'codigo' })))
  }
  // Las señales que pierden siguen esperando hasta su plazo y terminan rechazadas: Promise.any las atiende.
  try { return await Promise.any(senales) } catch { return { tipo: 'nada' } }
}

async function explicar(estado, pagina) {
  if (estado.tipo === 'datos') return CUENTA_CON_DATOS_PENDIENTES
  if (estado.tipo === 'aviso') return `La pantalla de entrar se quedó con el aviso «${estado.texto}».`
  const titulo = (await pagina.locator('main h1').first().textContent({ timeout: 2_000 }).catch(() => null))?.trim()
  return `Después de enviar, en 30 s la página no se fue de ${new URL(pagina.url()).pathname} `
    + `ni mostró nada reconocible (título: «${titulo ?? 'sin título'}»).`
}

export const CUENTA_CON_DATOS_PENDIENTES =
  'La contraseña entró, pero a la cuenta le faltan datos (ES-2: RUT, teléfono o mayoría de edad) y la '
  + 'pantalla pide completarlos en vez de seguir. Revísala con la consulta de '
  + 'frontend/pruebas-navegador/informes/JQ-21-guiones-dos-pasos.md, «Si la cuenta pide completar datos».'

export const CUENTA_CON_MFA_HUERFANO =
  'La cuenta de demostración ya tiene la verificación en dos pasos activa (seguramente de una corrida '
  + 'que se cortó) y este guion no conoce su secreto. Quítasela antes de volver a correrlo: está en '
  + 'frontend/pruebas-navegador/informes/JQ-21-guiones-dos-pasos.md, «Si una corrida se corta».'

/**
 * La comprobación de antes de empezar, con el `sql` de cada guion: si la cuenta ya tiene la
 * verificación activa, no se sigue (el guion no conoce ese secreto y no podría entrar ni quitarla).
 */
export function exigirSinDosPasos(sql, usuarioId) {
  if (sql(`SELECT mfa_activado_en IS NOT NULL FROM usuarios WHERE id = '${usuarioId}'`) === 't') {
    console.error(`MAL  ${CUENTA_CON_MFA_HUERFANO}`)
    process.exit(1)
  }
}
