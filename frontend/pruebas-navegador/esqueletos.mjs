/**
 * JQ-24. Los esqueletos de carga en un navegador de verdad, a 390 y 1280 px, con la API SIMULADA en
 * el navegador (page.route): la respuesta que importa se retiene hasta haber mirado el esqueleto.
 * No toca ninguna base ni necesita la API.
 *
 * En cada pantalla: captura cargando y cargada, axe en 0 mientras carga (axe-core desde jsDelivr,
 * no es dependencia del proyecto) y, en la ficha, cuánto se mueven la foto y la caja de contacto al
 * llegar los datos.
 *
 * Necesita Vite arriba (sin la API):   npx vite --port 5191 --strictPort
 *   node pruebas-navegador/esqueletos.mjs [carpeta-de-capturas]     (desde frontend/)
 */
import { mkdirSync } from 'node:fs'
import { resolve } from 'node:path'
import { chromium } from 'playwright'

const BASE = process.env.ZASS_BASE ?? 'http://localhost:5191'
const carpeta = process.argv[2] ?? resolve(import.meta.dirname, '..', '..', 'registros', 'capturas', 'jq24')
mkdirSync(carpeta, { recursive: true })
const AXE = 'https://cdn.jsdelivr.net/npm/axe-core@4.10.2/axe.min.js'

function comprobar(texto, bien) {
  console.log(`${bien ? 'OK  ' : 'MAL '} ${texto}`)
  if (!bien) process.exitCode = 1
}

const FICHA = {
  id: 'p1', slug: 'marcela-soto', nombrePublico: 'Marcela Soto Riquelme', descripcion: 'Quince años instalando y reparando en el centro de Temuco.',
  urlFoto: null, rubro: { id: 1, codigo: 'electricidad', nombre: 'Electricidad', icono: null },
  zonas: [{ nombre: 'Centro', sector: 'centro', esPrincipal: true }],
  servicios: [{ id: 's1', nombre: 'Revisión de tablero', duracionMinutos: 60, precioReferencia: 25000, modoAgenda: 'Manual' }],
  credenciales: [], promedioCalificacion: 4.7, totalResenas: 9,
  contacto: { telefono: '+56 9 5550 0101', whatsapp: '+56 9 5550 0101', correo: 'marcela@ejemplo.cl', sitioWeb: null },
  publicadoEn: null, suscripcionVigente: true,
}
const RESULTADOS = {
  resultados: Array.from({ length: 3 }, (_, i) => ({
    perfilId: `p${i}`, slug: `persona-${i}`, nombrePublico: ['Marcela Soto', 'Luis Catrileo', 'Rosa Millán'][i], descripcion: null, urlFoto: null,
    rubro: 'Electricidad', zonaPrincipal: 'Centro', distancia: null, tieneCredencialVerificada: i === 0,
    promedioCalificacion: 4.5, totalResenas: 3, precioDesde: 20000,
  })),
  total: 3, pagina: 1, hayMas: false, ordenAplicado: 'Recomendados', conUbicacion: false, aviso: null,
}
const CITA = {
  id: 'c', codigo: 'ZS-0001', estado: 'Confirmada', modo: 'Automatico', inicioEn: new Date(Date.now() + 864e5).toISOString(),
  finEn: new Date(Date.now() + 864e5 + 18e5).toISOString(), servicio: 'Revisión de tablero', prestadorServicioId: 's',
  perfilPrestadorId: 'otro', prestador: 'Marcela Soto', prestadorSlug: 'marcela-soto', notaBuscador: null, expiraEn: null, nueva: false,
}

const PANTALLAS = [
  { nombre: 'buscar', ruta: '/buscar?q=electricidad', retener: '/api/buscar', cuerpo: RESULTADOS, esqueleto: '.tarjeta-persona--esqueleto', llego: '.tarjeta-persona:not(.tarjeta-persona--esqueleto)' },
  { nombre: 'ficha', ruta: '/prestadores/marcela-soto', retener: '/api/prestadores/marcela-soto', cuerpo: FICHA, esqueleto: '.ficha-rejilla--esqueleto', llego: '.persona h1', sesion: false },
  { nombre: 'mis-citas', ruta: '/mis-citas', retener: '/api/mi/citas', cuerpo: [CITA], esqueleto: '.lista-esqueleto', llego: '.citas' },
  { nombre: 'mesa', ruta: '/interno/verificacion', retener: '/api/interno/credenciales/cola', cuerpo: [], esqueleto: '.lista-esqueleto', llego: '.mesa-verificacion' },
]

const navegador = await chromium.launch()
const errores = []

for (const ancho of [390, 1280]) {
  for (const p of PANTALLAS) {
    const nombre = `${p.nombre}-${ancho}`
    const contexto = await navegador.newContext({ viewport: { width: ancho, height: ancho < 600 ? 844 : 900 } })
    const pagina = await contexto.newPage()
    pagina.on('pageerror', (e) => errores.push(`${nombre}: ${e.message}`))
    let soltar
    const llave = new Promise((r) => { soltar = r })
    await pagina.route((u) => u.pathname.startsWith('/api/'), async (ruta) => {
      const u = new URL(ruta.request().url())
      const json = (c, s = 200) => ruta.fulfill({ status: s, contentType: 'application/json', body: JSON.stringify(c) })
      if (u.pathname.startsWith(p.retener) && !u.pathname.includes('/bloques')) { await llave; return json(p.cuerpo) }
      if (u.pathname === '/api/auth/csrf') return json({ token: 't' })
      if (u.pathname === '/api/mi/cuenta') return json({ id: 'u', correo: 'a@b.cl', nombre: 'Andrea', correoVerificado: true, roles: ['buscador', 'verificador'], datosPendientes: [] })
      if (u.pathname === '/api/mi/mfa') return json({ activo: true, activadoEn: null, codigosDeRespaldoRestantes: 8, obligatorio: true })
      if (u.pathname === '/api/rubros' || u.pathname === '/api/zonas' || u.pathname === '/api/mi/favoritos') return json([])
      return json({ title: 'No' }, 404)
    })
    await pagina.addInitScript(() => localStorage.setItem('zass-sesion', '1'))
    await pagina.goto(`${BASE}${p.ruta}`)
    await pagina.locator(p.esqueleto).first().waitFor()
    await pagina.waitForTimeout(200)
    await pagina.screenshot({ path: resolve(carpeta, `${nombre}-cargando.png`) })

    try {
      await pagina.addScriptTag({ url: AXE })
      const v = await pagina.evaluate(async () => (await window.axe.run(document, { resultTypes: ['violations'] })).violations.map((x) => x.id))
      comprobar(`axe en 0 mientras carga ${nombre}${v.length ? ': ' + v.join(', ') : ''}`, v.length === 0)
    } catch { console.log(`OMITIDO axe en ${nombre}`) }

    const antes = p.nombre === 'ficha' ? await pagina.evaluate(() => ({
      foto: document.querySelector('.persona > .esqueleto')?.getBoundingClientRect().toJSON(),
      caja: document.querySelector('.lateral-caja')?.getBoundingClientRect().toJSON(),
    })) : null

    soltar()
    await pagina.locator(p.llego).first().waitFor()
    comprobar(`el esqueleto se va al llegar los datos en ${nombre}`, (await pagina.locator(p.esqueleto).count()) === 0)
    await pagina.waitForTimeout(200)
    await pagina.screenshot({ path: resolve(carpeta, `${nombre}-cargada.png`) })

    if (antes) {
      const despues = await pagina.evaluate(() => ({
        foto: document.querySelector('.persona > .monograma')?.getBoundingClientRect().toJSON(),
        caja: document.querySelector('.lateral-caja')?.getBoundingClientRect().toJSON(),
      }))
      const d = (a, b) => Math.round(Math.max(Math.abs(a.x - b.x), Math.abs(a.y - b.y), Math.abs(a.width - b.width)))
      console.log(`     ${nombre}: la foto se mueve ${d(antes.foto, despues.foto)} px y la caja de contacto ${d(antes.caja, despues.caja)} px al llegar`)
      comprobar(`la foto de la ficha cae donde estaba su esqueleto (${nombre})`, d(antes.foto, despues.foto) <= 2)
    }
    await contexto.close()
  }
}

comprobar(`sin errores en la página${errores.length ? ': ' + errores.join(' / ') : ''}`, errores.length === 0)
await navegador.close()
console.log(`Capturas en ${carpeta}`)
