import { render, screen, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { App } from '../App'
import { olvidarCsrf } from '../api/cliente'
import { olvidarCaches } from '../api/useCargado'
import { olvidarSugerencias } from '../api/useSugerencias'
import { olvidarUbicacion } from '../marco/ubicacion'
import { Contexto, type Usuario } from '../sesion/contexto'
import { ProveedorDeSesion } from '../sesion/Sesion'
import { Ficha } from './Ficha'
import { MesaDeVerificacion } from './MesaDeVerificacion'
import { MisCitas } from './MisCitas'

/*
 * JQ-24. En cada pantalla que trae datos, mientras la API no responde se VE un esqueleto con la
 * forma del contenido; cuando responde, el esqueleto se va y queda el contenido. La respuesta se
 * retiene a mano (`soltar`) para poder mirar la pantalla en los dos momentos.
 */

function json(cuerpo: unknown, estado = 200) {
  return new Response(JSON.stringify(cuerpo), { status: estado, headers: { 'content-type': 'application/json' } })
}

/** La ruta que se retiene, su respuesta y la llave para soltarla. */
let retenida: { prefijo: string; cuerpo: unknown }
let soltar: () => void
let otras: (ruta: string) => Response

beforeEach(() => {
  olvidarCsrf()
  olvidarCaches()
  olvidarSugerencias()
  olvidarUbicacion()
  localStorage.clear()
  otras = () => json({ title: 'No autorizado' }, 401)
  let abrir: () => void = () => {}
  const llave = new Promise<void>((r) => { abrir = r })
  soltar = () => abrir()
  vi.stubGlobal('fetch', vi.fn(async (ruta: string) => {
    if (ruta === '/api/auth/csrf') return json({ token: 't' })
    if (ruta.startsWith(retenida.prefijo)) {
      await llave
      return json(retenida.cuerpo)
    }
    return otras(ruta)
  }))
})
afterEach(() => vi.unstubAllGlobals())

const USUARIO: Usuario = { id: 'u', correo: 'a@b.cl', nombre: 'Ana', correoVerificado: true, roles: ['buscador', 'verificador'] }

function conSesion(ruta: string, patron: string, pantalla: ReactNode) {
  return render(
    <MemoryRouter initialEntries={[ruta]}>
      <Contexto.Provider value={{ estado: 'dentro', usuario: USUARIO, recargar: async () => {}, salir: async () => {} }}>
        <Routes><Route path={patron} element={pantalla} /></Routes>
      </Contexto.Provider>
    </MemoryRouter>,
  )
}

/** Mientras carga hay esqueleto (y no le habla al lector); al llegar, se va y queda `llego`. */
async function vigilar(contenedor: HTMLElement, selector: string, llego: () => Promise<unknown>) {
  await waitFor(() => expect(contenedor.querySelector(selector)).not.toBeNull())
  expect(contenedor.querySelector(selector)!.closest('[aria-hidden="true"]')).not.toBeNull()
  soltar()
  await llego()
  expect(contenedor.querySelector(selector)).toBeNull()
}

describe('JQ-24: esqueletos de carga', () => {
  it('Buscar: tarjetas-esqueleto mientras busca, tarjetas reales al llegar', async () => {
    retenida = {
      prefijo: '/api/buscar',
      cuerpo: {
        resultados: [{
          perfilId: 'p1', slug: 'marcela-soto', nombrePublico: 'Marcela Soto', descripcion: null, urlFoto: null,
          rubro: 'Corretaje de propiedades', zonaPrincipal: 'Centro', distancia: null, tieneCredencialVerificada: true,
          promedioCalificacion: 4.8, totalResenas: 12, precioDesde: 60000,
        }],
        total: 1, pagina: 1, hayMas: false, ordenAplicado: 'Recomendados', conUbicacion: false, aviso: null,
      },
    }
    otras = (ruta) => {
      if (ruta === '/api/rubros' || ruta === '/api/zonas') return json([])
      if (ruta === '/api/comunidad') return json({ total: 1, porZona: [], porRegion: [], porRubro: [], recienLlegados: [] })
      if (ruta.startsWith('/api/catalogo/buscar')) return json({ rubros: [], servicios: [] })
      return json({ title: 'No autorizado' }, 401)
    }
    const { container } = render(
      <MemoryRouter initialEntries={['/buscar?q=marcela']}>
        <ProveedorDeSesion><App /></ProveedorDeSesion>
      </MemoryRouter>,
    )
    await vigilar(container, '.tarjeta-persona--esqueleto', () => screen.findAllByRole('link', { name: /Marcela Soto/ }))
  })

  it('Ficha: la forma de la ficha mientras llega, la ficha al llegar', async () => {
    retenida = {
      prefijo: '/api/prestadores/marcela-soto',
      cuerpo: {
        id: 'p1', slug: 'marcela-soto', nombrePublico: 'Marcela Soto', descripcion: null, urlFoto: null,
        rubro: null, zonas: [], servicios: [], credenciales: [], promedioCalificacion: null, totalResenas: 0,
        contacto: { telefono: null, whatsapp: null, correo: null, sitioWeb: null }, publicadoEn: null,
        suscripcionVigente: true,
      },
    }
    const { container } = conSesion('/prestadores/marcela-soto', '/prestadores/:slug', <Ficha />)
    expect(await screen.findByRole('status')).toHaveTextContent('Cargando la ficha…')
    await vigilar(container, '.ficha-rejilla--esqueleto', () => screen.findByRole('heading', { level: 1, name: 'Marcela Soto' }))
  })

  it('Mis citas: lista-esqueleto mientras llegan, la lista al llegar', async () => {
    retenida = { prefijo: '/api/mi/citas', cuerpo: [] }
    otras = (ruta) => ruta === '/api/mi/perfil-prestador' ? json({ title: 'No' }, 404) : json({ title: 'No autorizado' }, 401)
    const { container } = conSesion('/mis-citas', '/mis-citas', <MisCitas />)
    await vigilar(container, '.lista-esqueleto', () => waitFor(() => expect(container.querySelector('.citas')).not.toBeNull()))
  })

  it('Panel interno, la mesa: lista-esqueleto mientras llega la cola, la cola al llegar', async () => {
    retenida = { prefijo: '/api/interno/credenciales/cola', cuerpo: [] }
    const { container } = conSesion('/interno/verificacion', '/interno/verificacion', <MesaDeVerificacion />)
    await vigilar(container, '.lista-esqueleto', () => waitFor(() => expect(container.querySelector('.mesa-verificacion')).not.toBeNull()))
  })
})
