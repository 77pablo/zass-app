import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { olvidarCsrf } from '../api/cliente'
import type { Plan } from '../funciones/planes/servicio'
import { planSugerido } from '../funciones/perfil/fotosDeTrabajo'
import { FotosDeTrabajo } from './FotosDeTrabajo'

type Llamada = { ruta: string; metodo: string; cuerpo?: unknown; archivo?: string }
let llamadas: Llamada[]
let mias: { maximo: number; fotos: { id: string; url: string; orden: number }[] }
let alSubir: () => Response
let alOrdenar: () => Response

function json(cuerpo: unknown, estado = 200) {
  return new Response(JSON.stringify(cuerpo), { status: estado, headers: { 'content-type': 'application/json' } })
}
const vacio = () => new Response(null, { status: 204 })

const plan = (codigo: string, nombre: string, precioMensual: number, maxFotosTrabajos: number): Plan => ({
  id: precioMensual, codigo, nombre, descripcion: null, precioMensual, diasPrueba: 0, maxServicios: 5, maxTarjetas: 1,
  permiteCredenciales: true, maxFotosTrabajos, permiteEstadisticas: false, verificacionPrioritaria: false,
})
// El Fundador va a proposito: es MAS BARATO y tambien tiene fotos. Aun asi se sugiere el Profesional.
const CATALOGO = [
  plan('fundador', 'ZASS! Fundador', 5990, 12), plan('mensual', 'ZASS! Esencial', 7990, 0),
  plan('profesional', 'ZASS! Profesional', 12990, 12),
]

const foto = (bytes: number, nombre = 'obra.jpg') => new File([new Uint8Array(bytes)], nombre, { type: 'image/jpeg' })
const tres = () => ['a', 'b', 'c'].map((id, i) => ({ id, url: `/api/archivos/fotos/${id}.webp`, orden: i }))

beforeEach(() => {
  llamadas = []
  mias = { maximo: 12, fotos: tres() }
  alSubir = () => json({ id: 'n', url: '/api/archivos/fotos/n.webp', orden: 3 })
  alOrdenar = vacio
  olvidarCsrf()
  vi.stubGlobal('fetch', vi.fn(async (ruta: string, opciones?: RequestInit) => {
    if (ruta === '/api/auth/csrf') return json({ token: 't' })
    const metodo = opciones?.method ?? 'GET'
    const b = opciones?.body
    llamadas.push({
      ruta, metodo,
      archivo: b instanceof FormData ? (b.get('archivo') as File).name : undefined,
      cuerpo: typeof b === 'string' ? JSON.parse(b) : undefined,
    })
    if (ruta === '/api/planes') return json({ planes: CATALOGO, cuposFundadorDisponibles: 0 })
    if (ruta === '/api/mi/fotos-trabajo' && metodo === 'GET') return json(mias)
    if (ruta === '/api/mi/fotos-trabajo' && metodo === 'POST') return alSubir()
    if (ruta === '/api/mi/fotos-trabajo/orden') return alOrdenar()
    if (metodo === 'DELETE') return vacio()
    return json({}, 404)
  }))
})

function pintar() {
  render(<MemoryRouter><FotosDeTrabajo /></MemoryRouter>)
}
const escrituras = () => llamadas.filter((l) => l.metodo !== 'GET')
const lista = async () => within(await screen.findByRole('list', { name: /Tus fotos/ }))

describe('Las fotos de trabajos en «Mi ficha» (JQ-18)', () => {
  it('muestra las fotos en orden, cuántas van del tope, y ofrece agregar otra', async () => {
    pintar()
    const l = await lista()

    expect(l.getAllByRole('img').map((i) => i.getAttribute('src'))).toEqual([
      '/api/archivos/fotos/a.webp', '/api/archivos/fotos/b.webp', '/api/archivos/fotos/c.webp'])
    expect(screen.getByText('3 de 12')).toBeInTheDocument()
    expect(screen.getByLabelText(/Agregar una foto/)).toBeInTheDocument()
  })

  it('subir manda el archivo a /api/mi/fotos-trabajo y la foto nueva queda al final', async () => {
    const u = userEvent.setup()
    pintar()
    await lista()

    await u.upload(screen.getByLabelText(/Agregar una foto/), foto(4096))

    expect(await screen.findByText('4 de 12')).toBeInTheDocument()
    expect(escrituras()).toEqual([{ ruta: '/api/mi/fotos-trabajo', metodo: 'POST', archivo: 'obra.jpg', cuerpo: undefined }])
    const srcs = (await lista()).getAllByRole('img').map((i) => i.getAttribute('src'))
    expect(srcs.at(-1)).toBe('/api/archivos/fotos/n.webp')
  })

  it('los formatos y el tamaño se ven bajo el botón, y el campo los anuncia', async () => {
    pintar()
    await lista()

    const formatos = screen.getByText('JPG, PNG o WebP, hasta 10 MB')
    expect(formatos).toBeVisible()
    expect(screen.getByLabelText(/Agregar una foto/)).toHaveAccessibleDescription('JPG, PNG o WebP, hasta 10 MB')
  })

  it('una foto de más de 10 MB no sale del navegador (el mismo aviso que la foto de perfil)', async () => {
    const u = userEvent.setup()
    pintar()
    await lista()

    await u.upload(screen.getByLabelText(/Agregar una foto/), foto(10 * 1024 * 1024 + 1))

    expect(await screen.findByText('Esa foto pesa más de 10 MB. Prueba con otra.')).toBeInTheDocument()
    expect(escrituras()).toHaveLength(0)
  })

  it('si el servidor rechaza por el tope, se muestra SU mensaje: el tope no vive en la pantalla', async () => {
    // La pantalla cree que queda espacio (dato viejo, otra pestaña): la que decide es la API.
    alSubir = () => json({ title: 'Regla de negocio', detail: 'Ya tienes 12 fotos de trabajos, el máximo de tu plan. Quita una para subir otra.' }, 422)
    const u = userEvent.setup()
    pintar()
    await lista()

    await u.upload(screen.getByLabelText(/Agregar una foto/), foto(4096))

    expect(await screen.findByRole('alert')).toHaveTextContent('Ya tienes 12 fotos de trabajos, el máximo de tu plan.')
    expect(screen.getByText('3 de 12')).toBeInTheDocument()
  })

  it('al llegar al tope ya no ofrece subir, y dice qué plan permite más (leído de /api/planes)', async () => {
    mias = { maximo: 3, fotos: tres() }
    pintar()
    await lista()

    expect(screen.queryByLabelText(/Agregar una foto/)).toBeNull()
    expect(await screen.findByText(/Con el plan ZASS! Profesional puedes mostrar hasta 12\./)).toBeInTheDocument()
    expect(screen.queryByText(/Fundador/)).toBeNull()
    expect(screen.getByText(/Llegaste a las 3 fotos de tu plan\./)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Ver los planes' })).toHaveAttribute('href', '/planes')
  })

  it('con un plan sin fotos lo dice, en vez de ofrecer un botón que la API va a rechazar', async () => {
    mias = { maximo: 0, fotos: [] }
    pintar()

    expect(await screen.findByText(/Tu plan no incluye fotos de tus trabajos\./)).toBeInTheDocument()
    expect(screen.queryByLabelText(/Agregar una foto/)).toBeNull()
  })

  it('las que pasan del tope (tras bajar de plan) se marcan, y se pueden quitar', async () => {
    mias = { maximo: 2, fotos: tres() }
    pintar()
    const l = await lista()

    const items = l.getAllByRole('listitem')
    expect(within(items[2]).getByText('No se ve en tu ficha')).toBeInTheDocument()
    expect(within(items[0]).queryByText('No se ve en tu ficha')).toBeNull()
    expect(within(items[2]).getByRole('button', { name: /Quitar la foto 3/ })).toBeEnabled()
  })

  it('mover después manda TODAS las fotos en el orden nuevo', async () => {
    const u = userEvent.setup()
    pintar()
    const l = await lista()

    await u.click(l.getByRole('button', { name: 'Mover la foto 1 después' }))

    await vi.waitFor(() => expect(escrituras()).toEqual([
      { ruta: '/api/mi/fotos-trabajo/orden', metodo: 'PUT', cuerpo: { ids: ['b', 'a', 'c'] }, archivo: undefined }]))
    expect(l.getAllByRole('img').map((i) => i.getAttribute('src'))[1]).toBe('/api/archivos/fotos/a.webp')
    expect(screen.getByRole('status')).toHaveTextContent('La foto 1 quedó en el lugar 2.')
  })

  it('la primera no se mueve antes ni la última después', async () => {
    pintar()
    const l = await lista()

    expect(l.getByRole('button', { name: 'Mover la foto 1 antes' })).toBeDisabled()
    expect(l.getByRole('button', { name: 'Mover la foto 3 después' })).toBeDisabled()
  })

  it('si el servidor no acepta el orden, vuelve como estaba y lo dice', async () => {
    alOrdenar = () => json({ title: 'Solicitud inválida', detail: 'El orden tiene que traer todas tus fotos.' }, 400)
    const u = userEvent.setup()
    pintar()
    const l = await lista()

    await u.click(l.getByRole('button', { name: 'Mover la foto 2 antes' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('El orden tiene que traer todas tus fotos.')
    expect(l.getAllByRole('img').map((i) => i.getAttribute('src'))).toEqual([
      '/api/archivos/fotos/a.webp', '/api/archivos/fotos/b.webp', '/api/archivos/fotos/c.webp'])
  })

  it('quitar borra esa foto por su id y la saca de la lista', async () => {
    const u = userEvent.setup()
    pintar()
    const l = await lista()

    await u.click(l.getByRole('button', { name: /Quitar la foto 2/ }))

    await vi.waitFor(() => expect(l.getAllByRole('img')).toHaveLength(2))
    expect(escrituras()).toEqual([{ ruta: '/api/mi/fotos-trabajo/b', metodo: 'DELETE', archivo: undefined, cuerpo: undefined }])
    expect(screen.getByText('2 de 12')).toBeInTheDocument()
  })
})

describe('planSugerido', () => {
  it('es siempre el Profesional, elegido por su código y no por el precio ni el nombre', () => {
    expect(planSugerido(CATALOGO, 0)?.codigo).toBe('profesional')
    // Un plan que se LLAMA «Profesional» pero con otro codigo no cuenta.
    expect(planSugerido([plan('otro', 'Profesional', 100, 50)], 0)).toBeNull()
  })

  it('no sugiere nada si el Profesional no da más fotos que el plan actual, o si no viene', () => {
    expect(planSugerido(CATALOGO, 12)).toBeNull()
    expect(planSugerido(CATALOGO.filter((p) => p.codigo !== 'profesional'), 0)).toBeNull()
  })
})
