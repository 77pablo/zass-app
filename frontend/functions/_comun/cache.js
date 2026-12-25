/*
 * Lo publico que es igual para todo el mundo y cambia poco: se guarda en el borde de Cloudflare
 * para que cada visita no llegue a la API ni a la base.
 *
 * Es una LISTA CERRADA de rutas exactas y SIN consulta. Nada con sesion, nada personal. Lo que no
 * este aqui pasa de largo. /api/planes queda fuera a proposito: trae los cupos de fundador que
 * quedan, y un numero viejo ahi seria una promesa falsa.
 *
 * Ademas es un respaldo: si la API falla, se sirve la ultima copia (hasta RESPALDO) en vez del
 * error. La copia vive en cada centro de datos de Cloudflare, y puede desaparecer antes.
 */
const MINUTO = 60

/** Segundos que una copia se da por buena sin volver a preguntar. */
const FRESCURA = [
  [/^\/api\/rubros$/, 10 * MINUTO],
  [/^\/api\/rubros\/\d{1,5}\/servicios$/, 10 * MINUTO],
  [/^\/api\/zonas$/, 10 * MINUTO],
  // Los conteos de la portada y los recien llegados. Quien despublica su ficha puede seguir
  // viendose aqui este rato.
  [/^\/api\/comunidad$/, 5 * MINUTO],
]

/** Segundos que se conserva una copia vencida, solo para cuando la API no responde. */
const RESPALDO = 24 * 60 * MINUTO
/** Lo que la guarda el navegador. Corto: su copia no se puede corregir desde aqui. */
const EN_EL_NAVEGADOR = MINUTO
const GUARDADA_EN = 'X-Zass-Guardada-En'

/** Los segundos de frescura de esta peticion, o 0 si no se guarda. */
export function frescuraDe(peticion) {
  if (peticion.method !== 'GET') return 0
  const url = new URL(peticion.url)
  if (url.search !== '') return 0
  return FRESCURA.find(([ruta]) => ruta.test(url.pathname))?.[1] ?? 0
}

function paraElVisitante(respuesta, origen) {
  const copia = new Response(respuesta.body, respuesta)
  copia.headers.delete(GUARDADA_EN)
  copia.headers.set('Cache-Control', `public, max-age=${origen === 'respaldo' ? 0 : EN_EL_NAVEGADOR}`)
  copia.headers.set('X-Zass-Cache', origen)
  return copia
}

/**
 * Responde con la copia guardada si esta fresca; si no, llama a `pedir` (la API) y guarda lo que
 * conteste. Solo se guardan respuestas 200: un error no se le reparte a nadie mas.
 */
export async function conCache({ request, waitUntil }, frescura, pedir, ahora = Date.now) {
  const almacen = globalThis.caches?.default
  if (!almacen) return pedir()

  const url = new URL(request.url)
  const clave = new Request(url.origin + url.pathname)
  // La cache es una ayuda: si falla, la visita sigue como si no existiera.
  const guardada = await almacen.match(clave).catch(() => undefined)
  if (guardada) {
    const edad = (ahora() - Number(guardada.headers.get(GUARDADA_EN))) / 1000
    if (edad >= 0 && edad < frescura) return paraElVisitante(guardada, 'guardada')
  }

  let respuesta
  try {
    respuesta = await pedir()
  } catch (error) {
    if (guardada) return paraElVisitante(guardada, 'respaldo')
    throw error
  }
  if (respuesta.status >= 500 && guardada) return paraElVisitante(guardada, 'respaldo')
  if (respuesta.status !== 200) return respuesta

  const limpia = new Response(respuesta.body, respuesta)
  limpia.headers.delete('Set-Cookie')
  const paraGuardar = limpia.clone()
  paraGuardar.headers.set('Cache-Control', `public, max-age=${RESPALDO}`)
  paraGuardar.headers.set(GUARDADA_EN, String(ahora()))
  waitUntil(almacen.put(clave, paraGuardar).catch(() => {}))
  return paraElVisitante(limpia, 'nueva')
}
