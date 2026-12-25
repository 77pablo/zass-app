// @vitest-environment node
//
// La cache de lo publico (functions/_comun/cache.js) a traves del proxy de /api/*, con un
// caches.default simulado. NO prueba Cloudflare: prueba que se guarda, que no, y por cuanto.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { onRequest } from '../../functions/api/[[ruta]].js'

const env = { API_ORIGEN: 'https://api.ejemplo.test' }
let recibidas, guardado, responder

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-24T12:00:00Z'))
  recibidas = []
  guardado = new Map()
  responder = () => new Response('["uno"]', { status: 200, headers: { 'Set-Cookie': 'zass_csrf=x', 'Cache-Control': 'private, no-store' } })
  vi.stubGlobal('fetch', vi.fn(async (p) => { recibidas.push(p); return responder() }))
  vi.stubGlobal('caches', { default: {
    match: async (clave) => guardado.get(clave.url)?.clone(),
    put: async (clave, r) => { guardado.set(clave.url, r) },
  } })
})
afterEach(() => { vi.unstubAllGlobals(); vi.useRealTimers() })

async function pedir(ruta, opciones = {}) {
  const pendientes = []
  const r = await onRequest({
    request: new Request(`https://zass.cl${ruta}`, opciones), env, waitUntil: (p) => pendientes.push(p),
  })
  await Promise.all(pendientes)
  return r
}
const pasan = (minutos) => vi.setSystemTime(Date.now() + minutos * 60_000)

describe('cache de lo publico', () => {
  it.each(['/api/rubros', '/api/zonas', '/api/comunidad', '/api/rubros/7/servicios'])(
    '%s: la segunda visita no llega a la API', async (ruta) => {
      await pedir(ruta)
      const r = await pedir(ruta)

      expect(recibidas).toHaveLength(1)
      expect(await r.text()).toBe('["uno"]')
      expect(r.headers.get('Cache-Control')).toBe('public, max-age=60')
    })

  it.each([
    '/api/planes', '/api/mi/cuenta', '/api/auth/csrf', '/api/rubros?q=derecho', '/api/zonas?sector=x',
    '/api/buscar', '/api/prestadores/ana', '/api/rubros/', '/api/comunidad/otra',
  ])('%s: siempre va a la API y no se guarda', async (ruta) => {
    await pedir(ruta)
    await pedir(ruta)

    expect(recibidas).toHaveLength(2)
    expect(guardado.size).toBe(0)
  })

  it('un POST a una ruta de la lista no se guarda', async () => {
    await pedir('/api/rubros', { method: 'POST', body: '{}' })
    expect(guardado.size).toBe(0)
  })

  it('no lleva la sesion de nadie a la API ni guarda cookies', async () => {
    const r = await pedir('/api/rubros', { headers: { Cookie: 'zass_sesion=secreta', Authorization: 'x' } })

    expect(recibidas[0].headers.get('Cookie')).toBeNull()
    expect(recibidas[0].headers.get('Authorization')).toBeNull()
    expect(r.headers.get('Set-Cookie')).toBeNull()
    expect([...guardado.values()][0].headers.get('Set-Cookie')).toBeNull()
  })

  it('la portada se refresca a los 5 minutos', async () => {
    await pedir('/api/comunidad')
    pasan(4)
    await pedir('/api/comunidad')
    expect(recibidas).toHaveLength(1)

    pasan(1)
    responder = () => new Response('["dos"]', { status: 200 })
    expect(await (await pedir('/api/comunidad')).text()).toBe('["dos"]')
  })

  it.each([
    ['responde 502', () => new Response('error', { status: 502 })],
    ['no contesta', () => { throw new Error('sin conexion') }],
  ])('si la API %s se sirve la ultima copia', async (_, falla) => {
    await pedir('/api/rubros')
    pasan(120)
    responder = falla
    const r = await pedir('/api/rubros')

    expect(r.status).toBe(200)
    expect(await r.text()).toBe('["uno"]')
    expect(r.headers.get('X-Zass-Cache')).toBe('respaldo')
  })

  it.each([429, 500, 503])('un %i sin copia previa se entrega tal cual y no se guarda', async (estado) => {
    responder = () => new Response('error', { status: estado })
    expect((await pedir('/api/rubros')).status).toBe(estado)
    expect(guardado.size).toBe(0)
  })

  it('si la cache falla, la visita sigue contra la API', async () => {
    caches.default.match = async () => { throw new Error('cache caida') }
    caches.default.put = async () => { throw new Error('cache caida') }
    expect((await pedir('/api/rubros')).status).toBe(200)
  })
})
