/**
 * Estilo, parte 1. TODAS las rutas del sitio en un navegador de verdad, a 390 px y a 1280 px, con la
 * API SIMULADA en el navegador (page.route): axe, teclado, desborde horizontal y una captura de cada
 * una. Sirve para comparar el sitio antes y después de un cambio de estilo que toca todo.
 *
 * No toca ninguna base ni necesita la API. Lo que NO cubre: que la API real responda lo que aquí se
 * simula (los datos son de mentira, con nombres y textos largos a propósito para ver cortes).
 *
 * axe-core se inyecta en la página desde jsDelivr (no es una dependencia del proyecto). Sin red, el
 * paso de axe se informa como OMITIDO.
 *
 * Necesita Vite arriba (sin la API):   npx vite --port 5195 --strictPort
 *   node pruebas-navegador/revision-estilo.mjs <carpeta-de-capturas> [filtro]     (desde frontend/)
 *
 * Además de las rutas tal como abren, revisa ESTADOS (parte 2): errores de formulario, el segundo
 * paso al entrar, Completar datos, los pasos de la verificación en dos pasos, etc.
 *
 * El filtro (opcional) es un texto: solo se revisan las rutas y estados cuyo nombre lo contiene.
 * Además de una captura por ruta y ancho, deja en <carpeta>/marco/ la cabecera, la hoja «Más» y el
 * pie, que son las que van en el PR.
 */
import { mkdirSync, writeFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { chromium } from 'playwright'

const BASE = process.env.ZASS_BASE ?? 'http://localhost:5195'
const carpeta = process.argv[2]
const filtro = process.argv[3] ?? ''
if (!carpeta) {
  console.error('Uso: node pruebas-navegador/revision-estilo.mjs <carpeta-de-capturas> [filtro]')
  process.exit(2)
}
mkdirSync(resolve(carpeta, 'marco'), { recursive: true })
const AXE = 'https://cdn.jsdelivr.net/npm/axe-core@4.10.2/axe.min.js'
const ANCHOS = [390, 1280]

const fallas = []
function comprobar(texto, bien) {
  console.log(`${bien ? 'OK  ' : 'MAL '} ${texto}`)
  if (!bien) { process.exitCode = 1; fallas.push(texto) }
}

// ------------------------------------------------------------------ datos simulados

const hace = (min) => new Date(Date.now() - min * 60_000).toISOString()
const en = (min) => new Date(Date.now() + min * 60_000).toISOString()
const dia = (d, h = 10) => { const f = new Date(); f.setDate(f.getDate() + d); f.setHours(h, 0, 0, 0); return f.toISOString() }

const RUBROS = [
  { id: 1, codigo: 'gasfiteria', nombre: 'Gasfitería', icono: null },
  { id: 2, codigo: 'electricidad', nombre: 'Electricidad', icono: null },
  { id: 3, codigo: 'derecho', nombre: 'Derecho', icono: null },
  { id: 4, codigo: 'contabilidad', nombre: 'Contabilidad y auditoría de empresas', icono: null },
]
const ZONAS = [
  { id: 1, nombre: 'Temuco', sector: 'Centro', comuna: 'Temuco', centroLatitud: -38.73, centroLongitud: -72.6, tipo: 'Comuna', region: 'La Araucanía', padreId: null },
  { id: 2, nombre: 'Padre Las Casas', sector: 'Padre Las Casas', comuna: 'Padre Las Casas', centroLatitud: -38.76, centroLongitud: -72.6, tipo: 'Comuna', region: 'La Araucanía', padreId: null },
  { id: 3, nombre: 'Pueblo Nuevo', sector: 'Pueblo Nuevo', comuna: 'Temuco', centroLatitud: -38.72, centroLongitud: -72.58, tipo: 'Barrio', region: 'La Araucanía', padreId: 1 },
]
const PERSONAS = [
  ['camila-painemal', 'Camila Painemal', 'Contabilidad y auditoría de empresas', true, 4.8, 23],
  ['marcela-soto', 'Marcela Soto Riquelme de la Fuente', 'Gasfitería', false, null, 0],
  ['luis-catrileo', 'Luis Catrileo', 'Electricidad', true, 4.2, 7],
  ['jo', 'Jo', 'Derecho', false, 3, 1],
]
const RESULTADO_TEXTO = PERSONAS.map(([slug, nombre, rubro, verif, prom, total], i) => ({
  perfilId: `p-${i}`, slug, nombrePublico: nombre, urlFoto: null, rubro, zonaPrincipal: 'Temuco',
  descripcion: 'Atiendo urgencias y trabajos programados. Presupuesto sin costo dentro de Temuco y alrededores.',
  distancia: i ? `${i * 2},5 km` : null, tieneCredencialVerificada: verif, promedioCalificacion: prom,
  totalResenas: total, precioDesde: i % 2 ? null : 25000 + i * 5000,
}))
const RESULTADO_RUBRO = PERSONAS.map(([slug, nombre, , verif, prom, total], i) => ({
  perfilId: `p-${i}`, slug, nombrePublico: nombre, urlFoto: null, rubroId: (i % 4) + 1, zonaPrincipal: 'Temuco',
  descripcion: 'Atiendo urgencias y trabajos programados.', distancia: null, tieneCredencialVerificada: verif,
  promedioCalificacion: prom, totalResenas: total, esTuPerfil: false,
}))
const FICHA = {
  id: 'p-0', slug: 'camila-painemal', nombrePublico: 'Camila Painemal', urlFoto: null,
  descripcion: 'Contadora auditora con 9 años de experiencia. Llevo la contabilidad de pymes y personas, declaraciones de renta, IVA mensual y regularizaciones ante el SII.\n\nTrabajo en Temuco y Padre Las Casas, y por videollamada en todo Chile.',
  rubro: RUBROS[3],
  zonas: [{ nombre: 'Temuco', sector: 'Centro', esPrincipal: true }, { nombre: 'Padre Las Casas', sector: 'Padre Las Casas', esPrincipal: false }],
  servicios: [
    { id: 's-1', nombre: 'Declaración de renta', duracionMinutos: 60, precioReferencia: 35000, modoAgenda: 'Automatico' },
    { id: 's-2', nombre: 'Contabilidad mensual de pyme con un nombre de servicio largo', duracionMinutos: 90, precioReferencia: null, modoAgenda: 'Manual' },
  ],
  credenciales: [
    { tipo: 'Titulo', nombre: 'Contadora auditora', entidad: 'Universidad de La Frontera', obtenidaEn: '2016-01-22', etiqueta: 'Título', verificada: true },
    { tipo: 'Curso', nombre: 'Tributación para pymes', entidad: null, obtenidaEn: '2020-05-01', etiqueta: 'Curso', verificada: false },
  ],
  promedioCalificacion: 4.8, totalResenas: 23,
  contacto: { telefono: '+56 9 0000 0000', whatsapp: '+56 9 0000 0000', correo: 'camila@ejemplo.cl', sitioWeb: 'https://ejemplo.cl' },
  publicadoEn: hace(60 * 24 * 40), suscripcionVigente: true,
}
const RESENAS_PUBLICAS = [
  { id: 'r-1', calificacion: 5, comentario: 'Muy ordenada y clara. Me explicó todo lo de la renta y quedó lista en una tarde.', aspectos: ['Puntualidad', 'Claridad'], tipo: 'Servicio', origen: 'Cita', editada: false, publicadaEn: hace(60 * 24 * 3), respuesta: { texto: '¡Gracias por la confianza!', publicadaEn: hace(60 * 24 * 2), editadaEn: null } },
  { id: 'r-2', calificacion: 3, comentario: 'Bien, pero tardó más de lo que dijo.', aspectos: [], tipo: 'Servicio', origen: 'Directo', editada: true, publicadaEn: hace(60 * 24 * 20), respuesta: null },
  { id: 'r-3', calificacion: 1, comentario: 'No llegó a la cita y no avisó.', aspectos: [], tipo: 'Inasistencia', origen: 'Cita', editada: false, publicadaEn: hace(60 * 24 * 50), respuesta: null },
]
const bloques = () => {
  const lista = []
  for (let d = 1; d <= 6; d++) for (const h of [9, 10, 11, 15, 16]) {
    lista.push({ id: `b-${d}-${h}`, inicioEn: dia(d, h), finEn: dia(d, h + 1), estado: (d + h) % 4 === 0 ? 'ocupado' : (d + h) % 7 === 0 ? 'bloqueado' : 'libre' })
  }
  return lista
}
const CITAS = ['Solicitada', 'Confirmada', 'Realizada', 'Cancelada', 'PendienteAsistencia'].map((estado, i) => ({
  id: `c-${i}`, codigo: `ZS-${4821 + i}`, estado, modo: i % 2 ? 'Manual' : 'Automatico',
  inicioEn: dia(i - 2, 10 + i), finEn: dia(i - 2, 11 + i), servicio: i % 2 ? 'Declaración de renta' : 'Contabilidad mensual de pyme',
  prestadorServicioId: 's-1', perfilPrestadorId: 'p-0', prestador: i % 2 ? 'Camila Painemal' : 'Marcela Soto Riquelme de la Fuente',
  prestadorSlug: 'camila-painemal', notaBuscador: i === 0 ? 'Necesito ayuda con la renta de dos años atrasados.' : null,
  expiraEn: estado === 'Solicitada' ? en(60 * 20) : null, nueva: i === 0,
}))
const MI_PERFIL = {
  id: 'p-0', slug: 'camila-painemal', nombrePublico: 'Camila Painemal', descripcion: FICHA.descripcion, rubroId: 4,
  estado: 'Publicado', zonaPrincipal: 'Temuco', tieneDireccion: true, telefonoPublico: '+56 9 0000 0000',
  correoPublico: 'camila@ejemplo.cl', whatsapp: null, sitioWeb: null, totalResenas: 23, promedioCalificacion: 4.8,
  version: 3, publicadoEn: hace(60 * 24 * 40), faltaParaPublicar: [], urlFoto: null,
}
const MIS_SERVICIOS = [
  { id: 's-1', servicioId: 41, nombre: 'Declaración de renta', esCatalogo: true, duracionMinutos: 60, modoAgenda: 'Automatico', precioReferencia: 35000, activo: true },
  { id: 's-2', servicioId: 42, nombre: 'Contabilidad mensual de pyme con un nombre de servicio largo', esCatalogo: false, duracionMinutos: 90, modoAgenda: 'Manual', precioReferencia: null, activo: true },
]
const COBERTURA = [
  { zonaId: 1, nombre: 'Temuco', sector: 'Centro', esPrincipal: true, desdeEn: hace(60 * 24 * 90) },
  { zonaId: 2, nombre: 'Padre Las Casas', sector: 'Padre Las Casas', esPrincipal: false, desdeEn: hace(60 * 24 * 30) },
]
const SUSCRIPCION = { plan: 'Profesional', estado: 'Activa', vigente: true, enPrueba: false, vigenteHasta: en(60 * 24 * 20), diasRestantes: 20, renovacionAutomatica: true, esFundador: true, tarjetaInscrita: true, diasDeGracia: null }
const CREDENCIALES = [
  { id: 'k-1', tipo: 'Titulo', nombre: 'Contadora auditora', entidad: 'Universidad de La Frontera', entidadReconocida: true, obtenidaEn: '2016-01-22', venceEn: null, estado: 'Verificada', tieneRespaldo: true, documentos: 1 },
  { id: 'k-2', tipo: 'Curso', nombre: 'Tributación para pymes', entidad: null, entidadReconocida: null, obtenidaEn: '2020-05-01', venceEn: null, estado: 'EnRevision', tieneRespaldo: true, documentos: 2 },
  { id: 'k-3', tipo: 'Certificacion', nombre: 'Certificación con un nombre bastante largo para ver el corte', entidad: 'Entidad certificadora', entidadReconocida: false, obtenidaEn: '2019-03-10', venceEn: '2023-03-10', estado: 'Rechazada', tieneRespaldo: false, documentos: 0, motivoDelRechazo: 'DocumentoIlegible' },
]
const PLANES = {
  cuposFundadorDisponibles: 17,
  planes: [
    { id: 1, codigo: 'esencial', nombre: 'Esencial', descripcion: 'Para empezar', precioMensual: 4990, diasPrueba: 30, maxServicios: 3, maxTarjetas: 1, permiteCredenciales: true, maxFotosTrabajos: 6, permiteEstadisticas: false, verificacionPrioritaria: false },
    { id: 2, codigo: 'profesional', nombre: 'Profesional', descripcion: 'El más elegido', precioMensual: 9990, diasPrueba: 30, maxServicios: 10, maxTarjetas: 3, permiteCredenciales: true, maxFotosTrabajos: 24, permiteEstadisticas: true, verificacionPrioritaria: true },
    { id: 3, codigo: 'equipo', nombre: 'Equipo', descripcion: 'Para estudios y empresas', precioMensual: 24990, diasPrueba: 30, maxServicios: 50, maxTarjetas: 10, permiteCredenciales: true, maxFotosTrabajos: 100, permiteEstadisticas: true, verificacionPrioritaria: true },
  ],
}
const COMUNIDAD = {
  total: 1284, porZona: [{ zonaId: 1, personas: 940 }, { zonaId: 2, personas: 210 }],
  porRubro: RUBROS.map((r) => ({ rubroId: r.id, personas: 40 * r.id })),
  recienLlegados: PERSONAS.slice(0, 3).map(([slug, nombre, rubro, verif]) => ({ slug, nombrePublico: nombre, rubro, zona: 'Temuco', verificada: verif, urlFoto: null })),
  porRegion: [{ region: 'La Araucanía', personas: 1150 }, { region: 'Biobío', personas: 134 }],
}
const MIS_RESENAS = RESENAS_PUBLICAS.map((r, i) => ({
  id: r.id, perfilNombre: PERSONAS[i][1], perfilSlug: PERSONAS[i][0], calificacion: r.calificacion, comentario: r.comentario,
  aspectos: r.aspectos, tipo: r.tipo, origen: r.origen, estado: i === 2 ? 'OcultaEnModeracion' : 'Publicada', editada: r.editada,
  publicadaEn: r.publicadaEn, editableHasta: en(60 * 24 * (i ? -1 : 5)),
}))
const FAVORITOS = PERSONAS.map(([slug, nombre, rubro, verif, prom, total], i) => ({ perfilId: `p-${i}`, slug, nombrePublico: nombre, urlFoto: null, rubro, zonaPrincipal: 'Temuco', tieneCredencialVerificada: verif, promedioCalificacion: prom, totalResenas: total }))
const TARJETAS = [
  { id: 't-1', urlEstable: 'ABCD-EFGH', estado: 'Activa', activadaEn: hace(60 * 24 * 60), desactivadaEn: null },
  { id: 't-2', urlEstable: 'JKMN-PQRS', estado: 'Desactivada', activadaEn: hace(60 * 24 * 200), desactivadaEn: hace(60 * 24 * 10) },
]
const conteo = (n) => ({ nfc: n, qr: n * 2, total: n * 3 })
const METRICAS = { contactos: { ultimos7Dias: 4, ultimos30Dias: 19, total: 211 }, contactosPorCanal30Dias: { whatsapp: 11, telefono: 5, correo: 2, formulario: 1 }, escaneos: { ultimos7Dias: 3, ultimos30Dias: 12, total: 98 }, calculadoEn: hace(2) }
const PREFERENCIAS = { preferencias: [
  // Los grupos de verdad (backend: PreferenciasAviso.Grupos). Antes habia un grupo «seguridad»
  // inventado aqui, que la API no manda: salia en pantalla con su clave en minuscula.
  { tipo: 'CitaSolicitada', grupo: 'citas', correo: true, push: true, correoFijo: true },
  { tipo: 'Recordatorio24h', grupo: 'recordatorios', correo: true, push: false, correoFijo: false },
  { tipo: 'ResenaNueva', grupo: 'resenas', correo: false, push: true, correoFijo: false },
  { tipo: 'CredencialResuelta', grupo: 'perfil', correo: true, push: false, correoFijo: false },
  { tipo: 'CobroRechazado', grupo: 'cobros', correo: true, push: true, correoFijo: true },
] }
const COLA = [
  { id: 'q-1', prestador: 'Camila Painemal', prestadorSlug: 'camila-painemal', tipo: 'Titulo', nombre: 'Técnico de Nivel Superior en Electricidad Industrial', entidad: 'Instituto Profesional INACAP', entidadReconocida: true, obtenidaEn: '2019-12-01', venceEn: null, vencimientoPasado: false, documentos: 2, sinDocumentos: false, enColaDesde: hace(60 * 50), reservadaPorMi: false, reservadaHasta: null },
  { id: 'q-2', prestador: 'Marcela Soto Riquelme', prestadorSlug: 'marcela-soto', tipo: 'Certificacion', nombre: 'Instalador eléctrico clase D (SEC)', entidad: 'Superintendencia de Electricidad y Combustibles', entidadReconocida: false, obtenidaEn: '2021-03-10', venceEn: '2024-03-10', vencimientoPasado: true, documentos: 0, sinDocumentos: true, enColaDesde: hace(60 * 5), reservadaPorMi: true, reservadaHasta: en(12) },
]
const REPORTES = [
  { reporteId: 'x-1', resenaId: 'r-3', motivo: 'Ofensiva', detalle: 'Insulta al prestador en la segunda frase.', estado: 'Abierto', creadoEn: hace(60 * 26), calificacion: 1, comentario: 'Pésimo, nunca llegó y cuando llegó dejó todo sucio.', estadoResena: 'OcultaEnModeracion', perfilNombre: 'Camila Painemal' },
]
const INDICADORES = { verificacion: { enCola: 3, masAntiguaDesde: hace(60 * 50), resueltas: 12, rechazadas: 4, tasaDeRechazo: 4 / 12, horasPromedioDesdeCreacion: 61.5 }, avisos: { correosFallidos: 2 }, reportesAbiertos: 1, tarjetasEmitidasSinActivar: 7, calculadoEn: hace(1) }
const filaAud = (i) => ({ id: 1000 - i, accion: ['tarjeta.emitida', 'credencial.verificada', 'sesion.iniciada'][i % 3], entidad: 'Tarjeta', entidadId: `7d3c1b2a-0000-4000-8000-00000000000${i % 10}`, actorId: '9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d', contexto: i % 2 ? '{"segmento":"AB12CD34","detalle":"un contexto largo para ver cómo se corta"}' : null, ipOrigen: i % 4 ? `200.27.114.${i}` : null, ocurridoEn: hace(i * 37) })

const PERFILES = {
  cliente: ['buscador'],
  prestador: ['buscador', 'prestador'],
  interno: ['buscador', 'prestador', 'verificador', 'moderador', 'administrador'],
}
const usuario = (roles) => ({ id: '9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d', correo: 'demo-andrea-quilodran@zass.local', nombre: 'Andrea', correoVerificado: true, roles, datosPendientes: [] })

const desconocidas = new Set()

/** GET simulados: ruta exacta o expresión → respuesta. */
function respuestaGet(p, u, roles) {
  const fijas = {
    '/api/mi/cuenta': roles ? usuario(roles) : null,
    '/api/mi/mfa': { activo: Boolean(roles?.includes('administrador')), activadoEn: roles?.includes('administrador') ? hace(60 * 24 * 3) : null, codigosDeRespaldoRestantes: 8, obligatorio: Boolean(roles?.includes('administrador')) },
    '/api/rubros': RUBROS, '/api/zonas': ZONAS, '/api/comunidad': COMUNIDAD, '/api/planes': PLANES,
    '/api/mi/perfil-prestador': MI_PERFIL, '/api/mi/perfil-prestador/servicios': MIS_SERVICIOS,
    '/api/mi/perfil-prestador/cobertura': COBERTURA, '/api/mi/suscripcion': SUSCRIPCION,
    '/api/mi/credenciales': CREDENCIALES, '/api/mi/citas': CITAS, '/api/citas': CITAS,
    '/api/mi/disponibilidad': [{ prestadorServicioId: 's-1', servicio: 'Declaración de renta', modoAgenda: 'Automatico', franjas: [{ id: 'f-1', diaSemana: 1, horaInicio: '09:00', horaFin: '13:00', duracionBloqueMin: 60 }, { id: 'f-2', diaSemana: 3, horaInicio: '15:00', horaFin: '18:00', duracionBloqueMin: 60 }] }],
    '/api/mi/bloqueos': [{ id: 'bl-1', desdeEn: dia(3, 0), hastaEn: dia(5, 0), motivo: 'Vacaciones' }],
    '/api/mi/resenas': MIS_RESENAS, '/api/mi/favoritos': FAVORITOS, '/api/mi/tarjetas': TARJETAS,
    '/api/mi/metricas': METRICAS, '/api/mi/notificaciones/preferencias': PREFERENCIAS,
    '/api/mi/perfil-buscador': { zonaInteresId: 1, radioPreferidoKm: 10, aceptaAvisos: true, canalCorreo: true, canalPush: false, rubrosInteres: [1, 2], favoritos: ['p-0'] },
    '/api/notificaciones/push/clave': { clave: 'BEl62iUYgUivxIkv69yViEuiBIa-Ib9-SkvMeAtA3LFgDzkrxZJjSgSnfckjBJuBkr3qBUYIHBQFLXYp5Nksh8U' },
    '/api/interno/credenciales/cola': COLA, '/api/interno/reportes/cola': REPORTES, '/api/interno/indicadores': INDICADORES,
  }
  if (p in fijas) return fijas[p]
  if (p === '/api/buscar') return { resultados: RESULTADO_TEXTO, total: 4, pagina: 1, hayMas: false, ordenAplicado: 'Recomendados', conUbicacion: false, aviso: null, radioAplicadoKm: null }
  if (p === '/api/busqueda') return { resultados: RESULTADO_RUBRO, cursorSiguiente: null, ordenadoPorDistancia: false, zonaBuscada: null, aviso: null }
  if (/^\/api\/rubros\/\d+\/servicios$/.test(p)) return [{ id: 41, nombre: 'Declaración de renta', descripcion: null, esCatalogo: true }, { id: 42, nombre: 'Contabilidad mensual', descripcion: null, esCatalogo: true }]
  if (/^\/api\/prestadores\/[^/]+\/resenas$/.test(p)) return { resenas: RESENAS_PUBLICAS, siguienteCursor: null }
  if (/^\/api\/prestadores\/[^/]+\/bloques$/.test(p)) return { prestadorServicioId: 's-1', perfilPrestadorId: 'p-0', servicio: 'Declaración de renta', modoAgenda: 'Automatico', duracionMinutos: 60, anticipacionMinimaHoras: 2, bloques: bloques() }
  if (/^\/api\/prestadores\/[^/]+$/.test(p)) return FICHA
  if (/^\/api\/mi\/tarjetas\/[^/]+\/estadisticas$/.test(p)) return { ultimos7Dias: conteo(1), ultimos30Dias: conteo(4), total: conteo(30) }
  if (p === '/api/mi/elegibilidad') return { elegible: true, contactoId: 'ct-1', motivo: 'Ninguno', mensaje: null, puedeDesde: null }
  if (p === '/api/interno/auditoria') return u.searchParams.get('cursor') ? { items: Array.from({ length: 7 }, (_, i) => filaAud(50 + i)), siguiente: null } : { items: Array.from({ length: 50 }, (_, i) => filaAud(i)), siguiente: 'c1' }
  return undefined
}

/**
 * `extra` (de un estado): `cuenta` se mezcla con la cuenta de /api/mi/cuenta, y `api` responde
 * peticiones puntuales: { 'POST /api/auth/sesion': [status, cuerpo] } (cuerpo null = sin cuerpo).
 */
async function simular(contexto, perfil, extra = {}) {
  const roles = perfil === 'anonimo' ? null : PERFILES[perfil]
  if (roles) await contexto.addInitScript(() => localStorage.setItem('zass-sesion', '1'))
  await contexto.route((url) => url.pathname.startsWith('/api/'), async (ruta) => {
    const u = new URL(ruta.request().url())
    const p = u.pathname
    const m = ruta.request().method()
    const json = (cuerpo, status = 200) => ruta.fulfill({ status, contentType: 'application/json', body: JSON.stringify(cuerpo) })
    if (p === '/api/auth/csrf') return json({ token: 'simulado' })
    const puntual = extra.api?.[`${m} ${p}`]
    if (puntual) {
      const [status, cuerpo] = puntual
      return cuerpo === null ? ruta.fulfill({ status }) : json(cuerpo, status)
    }
    if (m === 'GET' && p === '/api/mi/cuenta' && roles && extra.cuenta) return json({ ...usuario(roles), ...extra.cuenta })
    if (m === 'GET') {
      const r = respuestaGet(p, u, roles)
      if (r === null) return json({ title: 'No autorizado' }, 401)
      if (r !== undefined) return json(r)
    }
    desconocidas.add(`${m} ${p}`)
    return json({ title: 'No simulado' }, 404)
  })
}

// ------------------------------------------------------------------ las rutas

const SLUG = 'camila-painemal'
const RUTAS = [
  ['portada', '/', 'anonimo'],
  ['buscar', '/buscar', 'anonimo'],
  ['buscar-texto', '/buscar?q=contadora', 'anonimo'],
  ['ficha', `/prestadores/${SLUG}`, 'anonimo'],
  ['ficha-resenas', `/prestadores/${SLUG}/resenas`, 'anonimo'],
  ['dejar-resena', `/prestadores/${SLUG}/resena`, 'cliente'],
  ['comunas', '/comunas', 'anonimo'],
  ['oficios', '/oficios', 'anonimo'],
  ['profesionales', '/profesionales', 'anonimo'],
  ['planes', '/planes', 'anonimo'],
  ['planes-listo', '/planes/listo', 'prestador'],
  ['pago-inscripcion', '/pago/inscripcion', 'prestador'],
  ['terminos', '/terminos', 'anonimo'],
  ['privacidad', '/privacidad', 'anonimo'],
  ['entrar', '/entrar', 'anonimo'],
  ['crear-cuenta', '/crear-cuenta', 'anonimo'],
  ['verificar-correo', '/verificar-correo', 'anonimo'],
  ['recuperar-contrasena', '/recuperar-contrasena', 'anonimo'],
  ['restablecer-contrasena', '/restablecer-contrasena', 'anonimo'],
  ['no-fui-yo', '/no-fui-yo', 'anonimo'],
  ['tarjeta-no-valida', '/tarjeta/no-valida', 'anonimo'],
  ['tarjeta-no-disponible', '/tarjeta/no-disponible', 'anonimo'],
  ['tarjeta-sin-activar', '/tarjeta/sin-activar', 'anonimo'],
  ['activar-tarjeta', '/tarjeta/sin-activar/ABCD-EFGH', 'prestador'],
  ['no-encontrada', '/esta-no-existe', 'anonimo'],
  ['mis-citas', '/mis-citas', 'cliente'],
  ['mis-resenas', '/mis-resenas', 'cliente'],
  ['mis-guardados', '/mis-guardados', 'cliente'],
  ['avisos', '/avisos', 'cliente'],
  ['mi-cuenta', '/mi-cuenta', 'cliente'],
  ['mi-seguridad', '/mi-cuenta/seguridad', 'cliente'],
  ['ofrecer-servicios', '/ofrecer-servicios', 'cliente'],
  ['mi-ficha', '/mi-ficha', 'prestador'],
  ['mi-agenda', '/mi-agenda', 'prestador'],
  ['mis-tarjetas', '/mis-tarjetas', 'prestador'],
  ['mi-actividad', '/mi-actividad', 'prestador'],
  ['interno', '/interno', 'interno'],
  ['interno-verificacion', '/interno/verificacion', 'interno'],
  ['interno-reportes', '/interno/reportes', 'interno'],
  ['interno-indicadores', '/interno/indicadores', 'interno'],
  ['interno-tarjetas', '/interno/tarjetas', 'interno'],
  ['interno-auditoria', '/interno/auditoria', 'interno'],
  ['interno-quitar-verificacion', '/interno/quitar-verificacion', 'interno'],
]

// Estados que no se ven al abrir la ruta (estilo, parte 2): un error, un segundo paso, un paso de
// un flujo. [nombre, ruta, perfil, extra para simular(), pasos para llegar]. Los mensajes de error
// son los reales de la API (ServicioSesion, ServicioMfa, ServicioCuenta).
const NO_CORRESPONDEN = 'El correo o la contraseña no corresponden.'
const CODIGO_MALO = 'El código no es válido o el tiempo para ingresarlo terminó. Vuelve a intentarlo.'
const SECRETO = 'JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP'
const CODIGOS = ['4F7K-9QX2', 'H3M8-PL6W', 'C2V9-RT4N', 'Z8B5-KD3J', 'W6E2-YH9M', 'N4Q7-SA8F', 'T9L3-GU5C', 'B5R8-XE2V', 'J7D4-MP6K', 'Q2H9-FW3T']
const llenarEntrar = async (p) => {
  await p.getByLabel('Correo').fill('andrea@ejemplo.cl')
  await p.getByLabel('Contraseña', { exact: true }).fill('una contraseña larga')
  await p.getByRole('button', { name: 'Entrar', exact: true }).last().click()
}
const ESTADOS = [
  ['entrar-vacio', '/entrar', 'anonimo', {}, async (p) => { await p.getByRole('button', { name: 'Entrar', exact: true }).last().click() }],
  ['entrar-error', '/entrar', 'anonimo', { api: { 'POST /api/auth/sesion': [401, { title: NO_CORRESPONDEN, status: 401 }] } }, llenarEntrar],
  ['entrar-dos-pasos', '/entrar', 'anonimo', { api: { 'POST /api/auth/sesion': [200, { mfaRequerido: true, desafio: 'd-1' }] } }, llenarEntrar],
  ['entrar-dos-pasos-error', '/entrar', 'anonimo', {
    api: { 'POST /api/auth/sesion': [200, { mfaRequerido: true, desafio: 'd-1' }], 'POST /api/auth/sesion/mfa': [400, { title: CODIGO_MALO, status: 400 }] },
  }, async (p) => {
    await llenarEntrar(p)
    await p.getByLabel('Código', { exact: true }).fill('123456')
    await p.getByRole('button', { name: 'Verificar y entrar' }).click()
  }],
  ['crear-cuenta-vacio', '/crear-cuenta', 'anonimo', {}, async (p) => { await p.getByRole('button', { name: 'Crear cuenta' }).last().click() }],
  ['completar-datos', '/mis-citas', 'cliente', { cuenta: { datosPendientes: ['rut', 'telefono', 'mayorDeEdad'] } }, null],
  ['completar-datos-vacio', '/mis-citas', 'cliente', { cuenta: { datosPendientes: ['rut', 'telefono', 'mayorDeEdad'] } }, async (p) => {
    await p.locator('main button[type="submit"]').first().click()
  }],
  ['verificar-correo-ok', '/verificar-correo?token=abc', 'anonimo', { api: { 'POST /api/auth/correo/verificar': [204, null] } }, null],
  ['verificar-correo-malo', '/verificar-correo?token=abc', 'anonimo', {
    api: { 'POST /api/auth/correo/verificar': [400, { title: 'Ese enlace de verificación no sirve. Pide uno nuevo.', status: 400 }] },
  }, null],
  ['recuperar-enviado', '/recuperar-contrasena', 'anonimo', { api: { 'POST /api/auth/contrasena/recuperar': [204, null] } }, async (p) => {
    await p.getByLabel('Correo').fill('andrea@ejemplo.cl')
    await p.locator('main button[type="submit"]').first().click()
  }],
  ['restablecer-con-enlace', '/restablecer-contrasena?token=abc', 'anonimo', {}, null],
  ['mi-seguridad-alta', '/mi-cuenta/seguridad', 'cliente', {
    api: { 'POST /api/mi/mfa/alta': [200, { secreto: SECRETO, uriOtpauth: `otpauth://totp/ZASS!:andrea?secret=${SECRETO}&issuer=ZASS!` }] },
  }, async (p) => { await p.getByRole('button', { name: 'Activar la verificación en dos pasos' }).click() }],
  ['mi-seguridad-codigos', '/mi-cuenta/seguridad', 'cliente', {
    api: {
      'POST /api/mi/mfa/alta': [200, { secreto: SECRETO, uriOtpauth: `otpauth://totp/ZASS!:andrea?secret=${SECRETO}&issuer=ZASS!` }],
      'POST /api/mi/mfa/confirmar': [200, { codigos: CODIGOS }],
    },
  }, async (p) => {
    await p.getByRole('button', { name: 'Activar la verificación en dos pasos' }).click()
    await p.getByLabel('Contraseña', { exact: true }).fill('una contraseña larga')
    await p.getByLabel('Código', { exact: true }).fill('123456')
    await p.locator('main button[type="submit"]').first().click()
  }],
  ['mi-seguridad-activa', '/mi-cuenta/seguridad', 'interno', {}, null],
  ['mi-seguridad-desactivar', '/mi-cuenta/seguridad', 'interno', {}, async (p) => {
    await p.locator('main button.boton--tinta').first().click()
  }],
  ['mi-cuenta-escrita', '/mi-cuenta', 'cliente', {}, async (p) => { await p.getByLabel('Escribe tu contraseña para confirmar').fill('una contraseña larga') }],
]

// ------------------------------------------------------------------ comprobaciones

async function axe(pagina, nombre) {
  try {
    await pagina.addScriptTag({ url: AXE })
  } catch {
    console.log(`OMITIDO axe en ${nombre}: no se pudo cargar axe-core`)
    return
  }
  const r = await pagina.evaluate(async () => {
    const res = await window.axe.run(document)
    return {
      violaciones: res.violations.map((v) => ({ id: v.id, impacto: v.impact, nodos: v.nodes.map((n) => n.target.join(' ')).slice(0, 4) })),
      contrasteIncompleto: res.incomplete.find((v) => v.id === 'color-contrast')?.nodes.length ?? 0,
    }
  })
  comprobar(`axe en 0 en ${nombre}${r.violaciones.length ? ': ' + JSON.stringify(r.violaciones) : ''}`, r.violaciones.length === 0)
  // Con una imagen de fondo (la grilla de cuadrados del body), axe no mide el contraste: lo deja
  // «incompleto» y no falla. Segunda pasada solo de contraste con la grilla apagada (son lineas
  // blancas al 5 %: no cambian la medicion).
  const c = await pagina.evaluate(async () => {
    const estilo = document.createElement('style')
    estilo.textContent = 'body { background-image: none !important; }'
    document.head.appendChild(estilo)
    const res = await window.axe.run(document, { runOnly: ['color-contrast'] })
    estilo.remove()
    return {
      malos: res.violations.flatMap((v) => v.nodes.map((n) => `${n.target.join(' ')} (${n.any[0]?.data?.contrastRatio ?? '?'}:1)`)).slice(0, 8),
      incompletos: res.incomplete.flatMap((v) => v.nodes.map((n) => n.target.join(' '))).slice(0, 8),
    }
  })
  comprobar(`contraste medido (grilla apagada) en ${nombre}${c.malos.length ? ': ' + JSON.stringify(c.malos) : ''}`, c.malos.length === 0)
  if (c.incompletos.length) console.log(`INFO contraste que axe no pudo medir en ${nombre}: ${JSON.stringify(c.incompletos)}`)
  if (r.contrasteIncompleto) console.log(`INFO con la grilla puesta, axe dejó ${r.contrasteIncompleto} contrastes sin medir en ${nombre}`)
}

/** Recorre con Tab: «Saltar al contenido» primero, el foco avanza en el orden del documento y siempre se ve. */
async function teclado(pagina, nombre) {
  await pagina.evaluate(() => { document.activeElement?.blur(); window.scrollTo(0, 0) })
  // Despues de llenar un formulario (los estados), Chrome sigue el Tab desde el ultimo control
  // tocado aunque se le quite el foco. Darle el foco un instante al body lo devuelve al inicio.
  await pagina.evaluate(() => {
    document.body.setAttribute('tabindex', '-1')
    document.body.focus()
    document.body.removeAttribute('tabindex')
  })
  // El anillo puede dibujarlo el propio control o su contenedor (:focus-within, como la barra de
  // busqueda). Se guarda como se ve cada control y sus tres contenedores SIN foco, y en cada parada
  // se compara: si nada cambia, el foco no se ve.
  await pagina.evaluate(() => {
    const huella = (el) => {
      const partes = []
      for (let n = el, i = 0; n && i < 4; n = n.parentElement, i++) {
        const cs = getComputedStyle(n)
        partes.push([cs.outlineStyle, cs.outlineWidth, cs.outlineColor, cs.boxShadow, cs.borderColor, cs.backgroundColor].join('|'))
      }
      return partes.join('/')
    }
    window.__huella = huella
    window.__sinFoco = new Map()
    for (const el of document.querySelectorAll('a[href], button, input, select, textarea, summary, [tabindex]')) window.__sinFoco.set(el, huella(el))
  })
  const pasos = []
  for (let i = 0; i < 40; i++) {
    await pagina.keyboard.press('Tab')
    const info = await pagina.evaluate(() => {
      const el = document.activeElement
      if (!el || el === document.body) return null
      const todos = [...document.querySelectorAll('*')]
      // En un campo de hora o fecha, Chrome deja una parada mas: el icono del selector (reloj o
      // calendario). Ahi el campo ya no cuenta como enfocado y el anillo lo dibuja Chrome dentro del
      // control, donde no se puede medir: se informa aparte (visto: un cuadro claro alrededor del icono).
      const indicador = ['time', 'date'].includes(el.type) && !el.matches(':focus')
      const antes = window.__sinFoco.get(el)
      const anillo = indicador || antes === undefined ? true : antes !== window.__huella(el)
      return { orden: todos.indexOf(el), clase: el.className?.toString() ?? '', texto: (el.getAttribute('aria-label') || el.textContent || el.tagName).trim().slice(0, 40), anillo }
    })
    if (!info) break
    if (pasos.length && info.orden === pasos[0].orden) break
    pasos.push(info)
  }
  // La portada (/) tiene su propio orden: su cabecera no es la del marco.
  if (nombre.startsWith('portada') === false) {
    comprobar(`«Saltar al contenido» es la primera parada en ${nombre}`, pasos[0]?.clase.includes('saltar') ?? false)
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
      for (let p = el.parentElement; p; p = p.parentElement) {
        const o = getComputedStyle(p).overflowX
        if (o === 'auto' || o === 'scroll' || o === 'hidden' || o === 'clip') return false
      }
      return r.right > ancho + 1
    }).slice(0, 5).map((el) => `${el.tagName.toLowerCase()}.${[...el.classList].join('.')}`)
    return { scroll: document.documentElement.scrollWidth > ancho, fuera }
  })
  comprobar(`sin scroll horizontal en ${nombre}${d.fuera.length ? ': ' + d.fuera.join(', ') : ''}`, !d.scroll && d.fuera.length === 0)
}

const navegador = await chromium.launch()
const errores = []

async function abrir(ruta, perfil, ancho, extra) {
  const contexto = await navegador.newContext({ viewport: { width: ancho, height: ancho < 600 ? 844 : 900 }, reducedMotion: 'reduce' })
  await simular(contexto, perfil, extra)
  const pagina = await contexto.newPage()
  pagina.on('pageerror', (e) => errores.push(`${ruta}: ${e.message}`))
  await pagina.goto(`${BASE}${ruta}`, { waitUntil: 'networkidle' })
  // Las fuentes, si las hay, ya cargadas: si no, la captura sale con la letra de respaldo.
  await pagina.evaluate(() => document.fonts.ready)
  await pagina.waitForTimeout(400)
  return pagina
}

try {
  const todas = [...RUTAS.map(([n, r, p]) => [n, r, p, {}, null]), ...ESTADOS]
  for (const [nombre, ruta, perfil, extra, pasos] of todas.filter(([n]) => n.includes(filtro))) {
    for (const ancho of ANCHOS) {
      const id = `${nombre}-${ancho}`
      let pagina
      try {
        pagina = await abrir(ruta, perfil, ancho, extra)
      } catch (e) {
        // Que una pagina que no abre cuente como falla y no corte el resto (antes, el error cortaba
        // la corrida y el resumen salia como si hubiera terminado).
        comprobar(`se abre ${id}: ${e.message.split('\n')[0]}`, false)
        continue
      }
      if (pasos) {
        try {
          await pasos(pagina)
          await pagina.waitForLoadState('networkidle')
          await pagina.waitForTimeout(500)
        } catch (e) {
          comprobar(`se llega al estado ${id}: ${e.message.split('\n')[0]}`, false)
          await pagina.context().close()
          continue
        }
      }
      await pagina.screenshot({ path: resolve(carpeta, `${id}.png`), fullPage: true })
      await desborde(pagina, id)
      await axe(pagina, id)
      await teclado(pagina, id)
      await pagina.context().close()
    }
  }

  // El marco para el PR: cabecera y cápsula (con «Guardados», que sale con sesión), la hoja «Más» y el pie.
  if ('marco'.includes(filtro) || filtro === '') {
    for (const ancho of ANCHOS) {
      const pagina = await abrir('/buscar?q=contadora', 'cliente', ancho)
      await pagina.screenshot({ path: resolve(carpeta, 'marco', `cabecera-${ancho}.png`) })
      await pagina.locator('.pie-sitio').screenshot({ path: resolve(carpeta, 'marco', `pie-${ancho}.png`) })
      await pagina.getByRole('button', { name: 'Más' }).first().click()
      await pagina.waitForTimeout(600)
      await pagina.screenshot({ path: resolve(carpeta, 'marco', `mas-${ancho}.png`) })
      await axe(pagina, `hoja-mas-${ancho}`)
      await pagina.context().close()
    }
  }
} finally {
  await navegador.close()
  if (desconocidas.size) console.log('INFO rutas de la API no simuladas (404):', [...desconocidas].sort().join(', '))
  comprobar(`sin errores de JavaScript${errores.length ? ': ' + errores.join(' / ') : ''}`, errores.length === 0)
  writeFileSync(resolve(carpeta, 'resumen.txt'), fallas.length ? fallas.join('\n') + '\n' : 'todo OK\n')
  console.log(`\n${fallas.length} comprobaciones MAL. Resumen en ${resolve(carpeta, 'resumen.txt')}`)
}
