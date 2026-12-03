/**
 * JQ-23. Las pantallas del panel interno (JQ-11 a JQ-14) en un navegador de verdad, a 390 px y a
 * 1280 px, con la API SIMULADA en el navegador (page.route). No toca ninguna base ni necesita la
 * API: sirve para mirar diseño, accesibilidad (axe) y teclado sin dar roles por SQL.
 *
 * Lo que NO cubre: que la API real responda lo que aquí se simula. Eso lo miran los guiones con
 * base (`verificacion-interna.mjs`, `moderacion-interna.mjs`, `tarjetas-auditoria-interna.mjs`,
 * `indicadores-interna.mjs`), que necesitan dar el rol por psql.
 *
 * axe-core se inyecta en la página desde jsDelivr (no es una dependencia del proyecto). Sin red,
 * el paso de axe se informa como OMITIDO.
 *
 * Necesita Vite arriba (sin la API):   npx vite --port 5190 --strictPort
 *   node pruebas-navegador/revision-panel-simulado.mjs [carpeta-de-capturas]     (desde frontend/)
 */
import { mkdirSync } from 'node:fs'
import { resolve } from 'node:path'
import { chromium } from 'playwright'

const BASE = process.env.ZASS_BASE ?? 'http://localhost:5190'
const raiz = resolve(import.meta.dirname, '..', '..')
const carpeta = process.argv[2] ?? resolve(raiz, 'registros', 'capturas', 'jq23')
mkdirSync(carpeta, { recursive: true })
const AXE = 'https://cdn.jsdelivr.net/npm/axe-core@4.10.2/axe.min.js'

function comprobar(texto, bien) {
  console.log(`${bien ? 'OK  ' : 'MAL '} ${texto}`)
  if (!bien) process.exitCode = 1
}

// ------------------------------------------------------------------ datos simulados

const hace = (min) => new Date(Date.now() - min * 60_000).toISOString()
const en = (min) => new Date(Date.now() + min * 60_000).toISOString()

const COLA = [
  {
    id: '0b6f8a8e-1111-4b8e-9c55-000000000001', prestador: 'Camila Painemal', prestadorSlug: 'camila-painemal',
    tipo: 'Titulo', nombre: 'Técnico de Nivel Superior en Electricidad Industrial',
    entidad: 'Instituto Profesional INACAP', entidadReconocida: true, obtenidaEn: '2019-12-01',
    venceEn: null, vencimientoPasado: false, documentos: 2, sinDocumentos: false,
    enColaDesde: hace(60 * 50), reservadaPorMi: false, reservadaHasta: null,
  },
  {
    id: '0b6f8a8e-1111-4b8e-9c55-000000000002', prestador: 'Marcela Soto Riquelme', prestadorSlug: 'marcela-soto',
    tipo: 'Certificacion', nombre: 'Instalador eléctrico clase D (SEC)',
    entidad: 'Superintendencia de Electricidad y Combustibles con un nombre muy largo para ver el corte',
    entidadReconocida: false, obtenidaEn: '2021-03-10', venceEn: '2024-03-10', vencimientoPasado: true,
    documentos: 0, sinDocumentos: true, enColaDesde: hace(60 * 5), reservadaPorMi: true, reservadaHasta: en(12),
  },
  {
    id: '0b6f8a8e-1111-4b8e-9c55-000000000003', prestador: 'Jo', prestadorSlug: 'jo',
    tipo: 'Curso', nombre: 'Gasfitería', entidad: null, entidadReconocida: null, obtenidaEn: '2023-01-01',
    venceEn: null, vencimientoPasado: false, documentos: 1, sinDocumentos: false,
    enColaDesde: hace(30), reservadaPorMi: false, reservadaHasta: null,
  },
]

const REPORTES = [
  {
    reporteId: 'r-1', resenaId: 's-1', motivo: 'Ofensiva', detalle: 'Insulta al prestador en la segunda frase.',
    estado: 'Abierto', creadoEn: hace(60 * 26), calificacion: 1,
    comentario: 'Pésimo, nunca llegó y cuando llegó dejó todo sucio. No lo recomiendo para nada, es un ...',
    estadoResena: 'OcultaEnModeracion', perfilNombre: 'Camila Painemal',
  },
  {
    reporteId: 'r-2', resenaId: 's-2', motivo: 'Spam', detalle: null, estado: 'Abierto', creadoEn: hace(90),
    calificacion: 5, comentario: 'Visita www.ejemplo-de-spam.cl para descuentos increíbles en todo tipo de servicios del hogar',
    estadoResena: 'Publicada', perfilNombre: 'Andrea Quilodrán',
  },
]

const INDICADORES = {
  verificacion: { enCola: 3, masAntiguaDesde: hace(60 * 50), resueltas: 12, rechazadas: 4, tasaDeRechazo: 4 / 12, horasPromedioDesdeCreacion: 61.5 },
  avisos: { correosFallidos: 2 }, reportesAbiertos: 2, tarjetasEmitidasSinActivar: 7, calculadoEn: hace(1),
}

const filaAud = (i) => ({
  id: 1000 - i, accion: i % 3 === 0 ? 'tarjeta.emitida' : i % 3 === 1 ? 'credencial.verificada' : 'sesion.iniciada',
  entidad: 'Tarjeta', entidadId: '7d3c1b2a-0000-4000-8000-00000000000' + (i % 10), actorId: '9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d',
  contexto: i % 2 ? '{"segmento":"AB12CD34","venceEn":"2027-12-03T00:00:00Z","detalle":"un contexto largo para ver cómo se corta en el celular"}' : null,
  ipOrigen: i % 4 ? '200.27.114.' + i : null, ocurridoEn: hace(i * 37),
})

function usuario(roles) {
  return { id: '9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d', correo: 'demo-andrea-quilodran@zass.local', nombre: 'Andrea Quilodrán', correoVerificado: true, roles, datosPendientes: [] }
}

const desconocidas = new Set()

async function simular(pagina, roles) {
  let emitidas = 0
  await pagina.route((url) => url.pathname.startsWith('/api/'), async (ruta) => {
    const u = new URL(ruta.request().url())
    const p = u.pathname
    const m = ruta.request().method()
    const json = (cuerpo, status = 200) => ruta.fulfill({ status, contentType: 'application/json', body: JSON.stringify(cuerpo) })
    if (p === '/api/auth/csrf') return json({ token: 'simulado' })
    if (p === '/api/mi/cuenta') return json(usuario(roles))
    if (p === '/api/mi/mfa') return json({ activo: true, activadoEn: hace(60 * 24 * 3), codigosDeRespaldoRestantes: 8, obligatorio: true })
    if (p === '/api/interno/credenciales/cola') return json(COLA)
    const tomar = p.match(/^\/api\/interno\/credenciales\/([^/]+)\/tomar$/)
    if (tomar && m === 'POST') {
      const c = COLA.find((x) => x.id === tomar[1])
      return json({
        ...c, reservadaPorMi: true, reservadaHasta: en(30),
        respaldo: c.sinDocumentos ? [] : [
          { id: 'd-1', nombre: 'titulo-escaneado.pdf', tipoMime: 'application/pdf', tamanoBytes: 482113, estado: 'Disponible', subidoEn: hace(60 * 51) },
          { id: 'd-2', nombre: 'certificado-de-notas-con-un-nombre-de-archivo-bastante-largo.jpg', tipoMime: 'image/jpeg', tamanoBytes: 1203311, estado: 'Disponible', subidoEn: hace(60 * 51) },
        ],
      })
    }
    if (/\/resolver$/.test(p) && m === 'POST') {
      if (p.includes('/reportes/')) return ruta.fulfill({ status: 204 })
      return json({ id: 'x', estado: 'Verificada', esperandoPrestador: false })
    }
    if (p === '/api/interno/reportes/cola') return json(REPORTES)
    if (p === '/api/interno/indicadores') return json(INDICADORES)
    if (p === '/api/interno/tarjetas' && m === 'POST') {
      emitidas++
      return json({ segmento: `AB12CD3${emitidas}`, codigo: `ZASS-7Q4K-9M2P-${emitidas}X8R`, venceEn: en(60 * 24 * 365) })
    }
    if (p === '/api/interno/auditoria') {
      const cursor = u.searchParams.get('cursor')
      if (!cursor) return json({ items: Array.from({ length: 50 }, (_, i) => filaAud(i)), siguiente: 'c1' })
      return json({ items: Array.from({ length: 7 }, (_, i) => filaAud(50 + i)), siguiente: null })
    }
    desconocidas.add(`${m} ${p}`)
    return json({ title: 'No simulado' }, 404)
  })
}

// ------------------------------------------------------------------ comprobaciones

async function axe(pagina, nombre) {
  try {
    await pagina.addScriptTag({ url: AXE })
  } catch {
    console.log(`OMITIDO axe en ${nombre}: no se pudo cargar axe-core`)
    return
  }
  const r = await pagina.evaluate(async () => {
    const res = await window.axe.run(document, { resultTypes: ['violations'] })
    return res.violations.map((v) => ({ id: v.id, impacto: v.impact, nodos: v.nodes.map((n) => n.target.join(' ')).slice(0, 4) }))
  })
  comprobar(`axe en 0 en ${nombre}${r.length ? ': ' + JSON.stringify(r) : ''}`, r.length === 0)
}

/** Recorre con Tab y revisa que el foco avance en el orden del documento y siempre se vea. */
async function teclado(pagina, nombre) {
  await pagina.evaluate(() => { document.activeElement?.blur(); window.scrollTo(0, 0) })
  await pagina.locator('body').focus()
  const pasos = []
  for (let i = 0; i < 60; i++) {
    await pagina.keyboard.press('Tab')
    const info = await pagina.evaluate(() => {
      const el = document.activeElement
      if (!el || el === document.body) return null
      const todos = [...document.querySelectorAll('*')]
      const cs = getComputedStyle(el)
      const visible = cs.outlineStyle !== 'none' && parseFloat(cs.outlineWidth) > 0 || cs.boxShadow !== 'none'
      const r = el.getBoundingClientRect()
      return {
        orden: todos.indexOf(el), texto: (el.getAttribute('aria-label') || el.textContent || el.getAttribute('name') || el.tagName).trim().slice(0, 40),
        anillo: visible, dentro: r.width > 0 && r.height > 0,
      }
    })
    if (!info) break
    if (pasos.length && info.orden === pasos[0].orden) break
    pasos.push(info)
  }
  let enOrden = true
  for (let i = 1; i < pasos.length; i++) if (pasos[i].orden < pasos[i - 1].orden) enOrden = false
  const sinAnillo = pasos.filter((p) => !p.anillo).map((p) => p.texto)
  comprobar(`teclado en orden en ${nombre} (${pasos.length} paradas)`, enOrden)
  comprobar(`foco visible en cada parada en ${nombre}${sinAnillo.length ? ': sin anillo en ' + JSON.stringify(sinAnillo) : ''}`, sinAnillo.length === 0)
}

async function desborde(pagina, nombre) {
  const d = await pagina.evaluate(() => {
    const ancho = document.documentElement.clientWidth
    const fuera = [...document.querySelectorAll('main *')].filter((el) => {
      const r = el.getBoundingClientRect()
      if (r.width === 0) return false
      // Lo que está dentro de un contenedor con scroll propio (la tabla) no cuenta.
      for (let p = el.parentElement; p; p = p.parentElement) {
        const o = getComputedStyle(p).overflowX
        if (o === 'auto' || o === 'scroll') return false
      }
      return r.right > ancho + 1
    }).slice(0, 5).map((el) => `${el.tagName.toLowerCase()}.${[...el.classList].join('.')}`)
    return { scroll: document.documentElement.scrollWidth > ancho, fuera }
  })
  comprobar(`sin scroll horizontal en ${nombre}${d.fuera.length ? ': ' + d.fuera.join(', ') : ''}`, !d.scroll && d.fuera.length === 0)
}

async function revisar(pagina, nombre) {
  await pagina.waitForTimeout(300)
  await pagina.screenshot({ path: resolve(carpeta, `${nombre}.png`), fullPage: true })
  await desborde(pagina, nombre)
  await axe(pagina, nombre)
  await teclado(pagina, nombre)
}

// ------------------------------------------------------------------ recorrido

const navegador = await chromium.launch()
const errores = []

async function abrir(ancho, roles, ruta) {
  const contexto = await navegador.newContext({ viewport: { width: ancho, height: ancho < 600 ? 844 : 900 }, deviceScaleFactor: 1 })
  const pagina = await contexto.newPage()
  pagina.on('pageerror', (e) => errores.push(e.message))
  pagina.on('console', (m) => { if (m.type() === 'error' && !/404|No simulado/.test(m.text())) errores.push(m.text()) })
  await simular(pagina, roles)
  // La marca que deja la app al entrar (sesion/marca.ts): sin ella no pregunta por la cuenta.
  await pagina.addInitScript(() => localStorage.setItem('zass-sesion', '1'))
  await pagina.goto(`${BASE}${ruta}`, { waitUntil: 'networkidle' })
  return pagina
}

const TODOS = ['verificador', 'moderador', 'administrador']

for (const ancho of [390, 1280]) {
  const s = `-${ancho}`

  // Índice: con los tres roles se ven las seis secciones; solo verificador, solo la suya.
  let p = await abrir(ancho, TODOS, '/interno')
  comprobar(`índice con los tres roles muestra 6 secciones${s}`, (await p.locator('.panel-interno-secciones li').count()) === 6)
  await revisar(p, `01-indice${s}`)
  await p.context().close()
  p = await abrir(ancho, ['verificador'], '/interno')
  comprobar(`índice de verificador muestra 1 sección${s}`, (await p.locator('.panel-interno-secciones li').count()) === 1)
  await p.context().close()

  // Mesa de verificación: cola → tomar → documentos → resolver (rechazo pide motivo).
  p = await abrir(ancho, ['verificador'], '/interno/verificacion')
  await p.getByRole('heading', { level: 1 }).waitFor()
  await revisar(p, `02-mesa-cola${s}`)
  await p.getByRole('button', { name: /Técnico de Nivel Superior/ }).click()
  await p.getByRole('heading', { name: 'Resolver' }).or(p.locator('form.editor h2')).first().waitFor()
  comprobar(`la credencial tomada muestra 2 documentos${s}`, (await p.locator('.documentos-respaldo li').count()) === 2)
  await p.getByRole('radio', { name: /Rechaz/ }).check()
  await revisar(p, `03-mesa-tomada${s}`)
  await p.locator('form.editor button[type=submit]').click()
  comprobar(`rechazar sin motivo avisa${s}`, await p.getByRole('alert').filter({ hasText: /motivo/i }).isVisible())
  await p.locator('#v-motivo').selectOption({ index: 1 })
  await p.locator('#v-detalle').fill('El documento no se lee en la parte de la firma.')
  await p.locator('form.editor button[type=submit]').click()
  await p.getByRole('status').first().waitFor()
  await revisar(p, `04-mesa-resuelta${s}`)
  await p.context().close()

  // Reportes de reseñas.
  p = await abrir(ancho, ['moderador'], '/interno/reportes')
  await p.getByRole('heading', { level: 1 }).waitFor()
  await revisar(p, `05-reportes${s}`)
  await p.context().close()

  // Indicadores: las cifras simuladas tienen que verse tal cual.
  p = await abrir(ancho, ['administrador'], '/interno/indicadores')
  await p.locator('.cifra-valor').first().waitFor()
  const cifras = await p.locator('.cifra-valor').allTextContents()
  comprobar(`indicadores muestran 3 en cola, 33 %, 2 fallidos, 2 reportes y 7 tarjetas${s} (${cifras.join(' | ')})`,
    cifras[0] === '3' && cifras.includes('33 %') && cifras.slice(-3).join() === '2,2,7')
  await revisar(p, `06-indicadores${s}`)
  await p.context().close()

  // Emitir tarjetas: el código se ve una vez; al recargar ya no está (la mutación de JQ-23).
  p = await abrir(ancho, ['administrador'], '/interno/tarjetas')
  await p.getByRole('button', { name: /emitir/i }).click()
  const codigo = (await p.locator('.codigo-activacion').textContent())?.trim()
  comprobar(`el código se muestra al emitir${s} (${codigo})`, !!codigo)
  await revisar(p, `07-tarjeta-emitida${s}`)
  p.on('dialog', (d) => d.accept())
  await p.reload({ waitUntil: 'networkidle' })
  const sigue = await p.getByText(codigo).count()
  const enAlmacen = await p.evaluate((c) => JSON.stringify({ ...localStorage }).includes(c) || JSON.stringify({ ...sessionStorage }).includes(c) || location.href.includes(c), codigo)
  comprobar(`al recargar el código ya no se ve ni queda guardado${s}`, sigue === 0 && !enAlmacen)
  await p.context().close()

  // Auditoría: buscar por entidad y paginar.
  p = await abrir(ancho, ['administrador'], '/interno/auditoria')
  await p.locator('#a-entidad').fill('Tarjeta')
  await p.locator('#a-entidad-id').fill('7d3c1b2a-0000-4000-8000-000000000001')
  await p.locator('form[role=search] button[type=submit]').click()
  await p.locator('.tabla-auditoria tbody tr').first().waitFor()
  comprobar(`auditoría trae 50 filas${s}`, (await p.locator('.tabla-auditoria tbody tr').count()) === 50)
  await p.getByRole('button', { name: /antiguos/i }).click()
  await p.getByText(/fin|no hay más/i).first().waitFor().catch(() => {})
  comprobar(`«Ver más antiguos» suma la página siguiente (57 filas)${s}`, (await p.locator('.tabla-auditoria tbody tr').count()) === 57)
  await revisar(p, `08-auditoria${s}`)
  await p.context().close()
}

if (desconocidas.size) console.log('Rutas de la API no simuladas:', [...desconocidas].join(', '))
comprobar(`sin errores en la página${errores.length ? ': ' + [...new Set(errores)].join(' / ') : ''}`, errores.length === 0)
await navegador.close()
console.log(`Capturas en ${carpeta}`)
