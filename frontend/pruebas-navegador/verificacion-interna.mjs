/**
 * JQ-11. La mesa del Verificador en un navegador de verdad, contra la API y PostgreSQL locales:
 * cola → tomar → abrir un documento → verificar, y comprobar EN LA BASE que la credencial quedó
 * verificada. También mira la puerta: sin el rol, /interno es una página que no existe.
 *
 * Dos cuentas de demostración: una prestadora que envía una credencial a revisión, y otra a la que
 * este guion le pone el rol `verificador` por base (RN-S2-09: nadie revisa lo propio). Al terminar
 * le quita el rol. La credencial creada queda (con nombre único por corrida), porque ya tiene
 * historial de verificación; así se puede correr dos veces.
 *
 * El paso del documento necesita JQ-9 (API-74 y la subida). Sin JQ-9 en la rama, la credencial se
 * envía sin documentos (`PermitirSinDocumentos` vale true en Development), el paso del documento
 * se informa como OMITIDO y se verifica con el detalle de 20 caracteres.
 *
 * Necesita arriba la API y Vite (`ver-zass.bat`) y el sembrado de demo. La API limita a 5
 * intentos de autenticación cada 15 minutos por IP: para correrlo seguido, `Zass__Tasa__A=100`.
 *
 *   node pruebas-navegador/verificacion-interna.mjs          (desde frontend/)
 *
 * JQ-21: el panel exige la verificación en dos pasos desde el 22-nov-2026. El guion se la activa a
 * la cuenta del panel al empezar y se la quita al terminar, aunque algo falle (dos-pasos.mjs). Si la
 * cuenta ya la tiene activa de una corrida que se cortó, no empieza. Cada corrida hace unas diez
 * peticiones del grupo de autenticación: levanta la API con `Zass__Tasa__A=100`.
 */
import { execFileSync } from 'node:child_process'
import { mkdirSync, readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { chromium } from 'playwright'
import { DosPasos, exigirSinDosPasos } from './dos-pasos.mjs'

const BASE = 'https://localhost:5173'
// JQ-21: ZASS_RAIZ es el checkout con herramientas\pgsql y la clave local (un worktree no los
// tiene); sin ella, la raíz de este checkout. Ahí van también las capturas.
const raiz = process.env.ZASS_RAIZ ?? resolve(import.meta.dirname, '..', '..')
const carpeta = process.argv[2] ?? resolve(raiz, 'registros', 'capturas')
mkdirSync(carpeta, { recursive: true })

const CLAVE_DEMO = 'demo-zass-2026'
const PRESTADORA = 'demo-camila-painemal@zass.local'
const VERIFICADORA = 'demo-andrea-quilodran@zass.local'
const NOMBRE_CREDENCIAL = `Curso de prueba JQ-11 ${Date.now()}`
const ROL_VERIFICADOR = 3   // roles.id de 'verificador' (migración RolesDeCatalogo)

/** La clave la lee el guion en el momento; nunca se imprime ni se pasa por argumentos. */
function sql(consulta) {
  return execFileSync(
    resolve(raiz, 'herramientas/pgsql/bin/psql.exe'),
    ['-h', '127.0.0.1', '-p', '5433', '-U', 'zass', '-d', 'zass', '-At', '-c', consulta],
    // JQ-21: si la clave ya está en la ventana (PGPASSWORD), se usa esa y no se abre el archivo.
    { env: { ...process.env, PGPASSWORD: process.env.PGPASSWORD ?? readFileSync(resolve(raiz, '.clave-pg.txt'), 'utf8').trim() } },
  ).toString().trim()
}

function comprobar(texto, bien) {
  console.log(`${bien ? 'OK  ' : 'MAL '} ${texto}`)
  if (!bien) process.exitCode = 1
}

const idDe = (correo) => sql(`SELECT id FROM usuarios WHERE correo::text = '${correo}'`)
const verificadora = idDe(VERIFICADORA)
if (verificadora === '' || idDe(PRESTADORA) === '') {
  console.error('MAL  faltan las cuentas de demostración. Corre el sembrado de demo.')
  process.exit(1)
}

// JQ-21: si la cuenta ya tiene la verificación en dos pasos (de una corrida cortada), no se empieza.
exigirSinDosPasos(sql, verificadora)
const dosPasos = new DosPasos()

const navegador = await chromium.launch()
const errores = []

async function entrar(correo) {
  const contexto = await navegador.newContext({ viewport: { width: 1100, height: 900 }, ignoreHTTPSErrors: true })
  const pagina = await contexto.newPage()
  pagina.on('pageerror', (e) => errores.push(e.message))
  await pagina.goto(`${BASE}/entrar`, { waitUntil: 'networkidle' })
  await pagina.getByLabel('Correo').fill(correo)
  await pagina.getByLabel('Contraseña').fill(CLAVE_DEMO)
  await pagina.getByRole('button', { name: /^entrar$/i }).click()
  await dosPasos.segundoPasoSiLoPide(pagina)   // JQ-21: con la verificación activa, escribe el código
  return pagina
}

/** Una llamada a la API desde la página, con su cookie y su token CSRF. */
const api = (pagina, ruta, cuerpo) => pagina.evaluate(async ({ ruta, cuerpo }) => {
  const { token } = await (await fetch('/api/auth/csrf', { credentials: 'include' })).json()
  const r = await fetch(ruta, {
    method: 'POST', credentials: 'include',
    headers: { 'Content-Type': 'application/json', 'X-CSRF-Token': token },
    body: cuerpo === undefined ? undefined : JSON.stringify(cuerpo),
  })
  return { estado: r.status, texto: await r.text() }
}, { ruta, cuerpo })

let credencialId = ''
try {
  // JQ-21: activar la verificación en dos pasos (alta + confirmar). La API corta esa sesión al
  // confirmar, así que desde aquí cada entrada de esta cuenta pasa por el segundo paso.
  const alta = await entrar(VERIFICADORA)
  await dosPasos.activar(alta, CLAVE_DEMO)
  await alta.context().close()
  comprobar('la cuenta del panel tiene la verificación en dos pasos activa',
    sql(`SELECT mfa_activado_en IS NOT NULL FROM usuarios WHERE id = '${verificadora}'`) === 't')

  // 0. La puerta, sin el rol: la misma página que una dirección inventada.
  sql(`DELETE FROM usuario_roles WHERE usuario_id = '${verificadora}' AND rol_id = ${ROL_VERIFICADOR}`)
  const sinRol = await entrar(VERIFICADORA)
  await sinRol.goto(`${BASE}/interno/verificacion`, { waitUntil: 'networkidle' })
  comprobar('sin el rol, /interno/verificacion dice que la página no existe',
    await sinRol.getByRole('heading', { level: 1, name: 'Esta página no existe.' }).isVisible())
  await sinRol.screenshot({ path: resolve(carpeta, 'jq11-sin-rol.png'), fullPage: true })
  await sinRol.getByRole('button', { name: 'Más' }).click()
  await sinRol.waitForTimeout(800)   // el menú se abre con una transición
  await sinRol.screenshot({ path: resolve(carpeta, 'jq11-sin-rol-mas.png') })
  comprobar('sin el rol, «Más» no tiene «Panel interno»',
    (await sinRol.getByRole('link', { name: /Panel interno/ }).count()) === 0)
  await sinRol.context().close()

  // 1. La prestadora crea una credencial y la envía a revisión.
  const prestadora = await entrar(PRESTADORA)
  const creada = await api(prestadora, '/api/mi/credenciales', {
    tipo: 'Curso', nombre: NOMBRE_CREDENCIAL, entidadNombre: 'Instituto de prueba', entidadId: null,
    obtenidaEn: '2025-06-01', venceEn: null,
  })
  comprobar(`la prestadora crea la credencial (${creada.estado})`, creada.estado === 201 || creada.estado === 200)
  credencialId = sql(`SELECT id FROM credenciales WHERE nombre = '${NOMBRE_CREDENCIAL}'`)
  // Con JQ-9 aquí se sube un documento (API-26). Sin JQ-9, la ruta no existe y se sigue sin él.
  const pdf = '%PDF-1.4\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF\n'
  const subido = await prestadora.evaluate(async ({ id, pdf }) => {
    const { token } = await (await fetch('/api/auth/csrf', { credentials: 'include' })).json()
    const datos = new FormData()
    datos.append('archivo', new File([pdf], 'certificado.pdf', { type: 'application/pdf' }))
    const r = await fetch(`/api/mi/credenciales/${id}/documentos`, {
      method: 'POST', credentials: 'include', headers: { 'X-CSRF-Token': token }, body: datos,
    })
    return r.status
  }, { id: credencialId, pdf })
  const conDocumento = subido === 201
  console.log(conDocumento ? 'OK   documento subido (JQ-9 presente)' : `INFO sin JQ-9: la subida respondió ${subido}; se sigue sin documento`)
  const enviada = await api(prestadora, `/api/mi/credenciales/${credencialId}/enviar`)
  comprobar(`la credencial pasa a revisión (${enviada.estado})`, enviada.estado < 300)
  await prestadora.context().close()

  // 2. Con el rol puesto por base, la verificadora ve el enlace y la cola.
  sql(`INSERT INTO usuario_roles (usuario_id, rol_id, asignado_en) VALUES ('${verificadora}', ${ROL_VERIFICADOR}, now())
       ON CONFLICT DO NOTHING`)
  const mesa = await entrar(VERIFICADORA)
  await mesa.getByRole('button', { name: 'Más' }).click()
  await mesa.waitForTimeout(800)   // el menú se abre con una transición
  await mesa.screenshot({ path: resolve(carpeta, 'jq11-con-rol-mas.png') })
  await mesa.getByRole('link', { name: /Panel interno/ }).click()
  await mesa.getByRole('link', { name: /Verificación de credenciales/ }).click()
  await mesa.waitForURL('**/interno/verificacion')
  const fila = mesa.getByRole('listitem').filter({ hasText: NOMBRE_CREDENCIAL })
  await fila.waitFor()
  comprobar('la credencial está en la cola', await fila.isVisible())
  await mesa.screenshot({ path: resolve(carpeta, 'jq11-cola.png'), fullPage: true })

  // 3. Tomar: la reserva de 30 minutos se ve.
  await fila.getByRole('button', { name: /^Tomar/ }).click()
  const reloj = mesa.getByRole('timer')
  await reloj.waitFor()
  comprobar(`muestra la reserva: «${await reloj.textContent()}»`, /Te quedan (29|30) minutos/.test(await reloj.textContent()))

  // 4. Abrir el documento en una pestaña nueva (solo con JQ-9).
  if (conDocumento) {
    // La respuesta se espera en el contexto y ANTES del clic: si se espera en la pestaña nueva,
    // el PDF puede haber llegado antes de que exista el oyente y la espera no termina nunca.
    const [pestana, respuesta] = await Promise.all([
      mesa.context().waitForEvent('page'),
      mesa.context().waitForEvent('response', (r) => r.url().includes('/documentos/')),
      mesa.getByRole('link', { name: /Abrir certificado\.pdf/ }).click(),
    ])
    comprobar(`el documento se abre en otra pestaña (${respuesta.status()})`, respuesta.status() === 200)
    await pestana.close()
  } else {
    console.log('OMITIDO abrir el documento: necesita JQ-9 (API-74) en la rama')
  }
  await mesa.screenshot({ path: resolve(carpeta, 'jq11-tomada.png'), fullPage: true })

  // 5. Verificar.
  await mesa.getByRole('radio', { name: 'Verificar' }).check()
  await mesa.getByLabel('Detalle').fill('Comprobado por teléfono con el instituto emisor.')
  await mesa.getByRole('button', { name: 'Guardar resolución' }).click()
  await mesa.getByRole('status').filter({ hasText: 'quedó verificada' }).waitFor()
  comprobar('la pantalla dice que quedó verificada', true)
  comprobar('sale de la cola', (await mesa.getByRole('listitem').filter({ hasText: NOMBRE_CREDENCIAL }).count()) === 0)
  comprobar('en la base quedó Verificada',
    sql(`SELECT estado FROM credenciales WHERE id = '${credencialId}'`) === 'Verificada')
  await mesa.screenshot({ path: resolve(carpeta, 'jq11-resuelta.png'), fullPage: true })
  await mesa.context().close()
} finally {
  // JQ-21: la verificación en dos pasos se quita siempre, también si algo de arriba falló.
  if (dosPasos.activa) {
    try {
      const salida = await entrar(VERIFICADORA)
      await dosPasos.quitar(salida, CLAVE_DEMO)
      await salida.context().close()
    } catch (e) {
      console.log(`MAL  no se pudo quitar la verificación en dos pasos: ${e.message}`)
      process.exitCode = 1
    }
  }
  comprobar('la cuenta del panel quedó sin la verificación en dos pasos',
    sql(`SELECT mfa_activado_en IS NULL FROM usuarios WHERE id = '${verificadora}'`) === 't')
  sql(`DELETE FROM usuario_roles WHERE usuario_id = '${verificadora}' AND rol_id = ${ROL_VERIFICADOR}`)
  if (credencialId) {
    console.log('INFO la credencial de prueba queda en la base (tiene historial de verificación); nombre:', NOMBRE_CREDENCIAL)
  }
  await navegador.close()
  comprobar('sin errores de JavaScript en la página', errores.length === 0)
  for (const e of errores) console.log('     ', e)
}
