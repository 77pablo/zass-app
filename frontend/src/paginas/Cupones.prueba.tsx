import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { olvidarCsrf } from '../api/cliente'
import { Cupones } from './Cupones'

function json(cuerpo: unknown, estado = 200) {
  return new Response(JSON.stringify(cuerpo), { status: estado, headers: { 'content-type': 'application/json' } })
}

const LANZAMIENTO = {
  codigo: 'LANZAMIENTO30', descripcion: null, porcentaje: 30, venceEn: '2027-03-31T23:59:59Z', activo: true, vigente: true,
}

let creados: unknown[]
let cambios: { ruta: string; cuerpo: unknown }[]

beforeEach(() => {
  creados = []
  cambios = []
  olvidarCsrf()
  vi.stubGlobal('fetch', vi.fn(async (ruta: string, opciones?: RequestInit) => {
    if (ruta === '/api/auth/csrf') return json({ token: 't' })
    if (ruta === '/api/interno/cupones' && (opciones?.method ?? 'GET') === 'GET') return json([LANZAMIENTO])
    if (ruta === '/api/interno/cupones' && opciones?.method === 'POST') {
      const cuerpo = JSON.parse(String(opciones.body)) as { codigo: string; porcentaje: number; venceEn: string }
      creados.push(cuerpo)
      return json({ ...cuerpo, descripcion: null, activo: true, vigente: true }, 201)
    }
    if (ruta.endsWith('/activo') && opciones?.method === 'POST') {
      const cuerpo = JSON.parse(String(opciones.body)) as { activo: boolean }
      cambios.push({ ruta, cuerpo })
      return json({ ...LANZAMIENTO, activo: cuerpo.activo, vigente: cuerpo.activo })
    }
    return json({}, 404)
  }))
})

afterEach(() => { vi.restoreAllMocks() })

const pintar = () => render(<MemoryRouter><Cupones /></MemoryRouter>)

describe('JQ-28 · Cupones del panel interno', () => {
  it('lista los cupones con código, porcentaje, vencimiento y estado', async () => {
    pintar()
    const fila = (await screen.findByRole('rowheader', { name: /LANZAMIENTO30/ })).closest('tr')!
    expect(within(fila).getByText('30 %')).toBeInTheDocument()
    expect(within(fila).getByText(/31 de marzo de 2027/)).toBeInTheDocument()
    expect(within(fila).getByText('Activo')).toBeInTheDocument()
  })

  it.each(['0', '101'])('no manda a la API un porcentaje de %s', async (pct) => {
    const u = userEvent.setup()
    pintar()
    await screen.findByRole('rowheader', { name: /LANZAMIENTO30/ })
    await u.type(screen.getByLabelText('Código'), 'VERANO')
    await u.type(screen.getByLabelText('Descuento (%)'), pct)
    await u.type(screen.getByLabelText('Vence el'), '2027-02-28')
    await u.click(screen.getByRole('button', { name: 'Crear cupón' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('entre 1 y 100')
    expect(creados).toHaveLength(0)
  })

  it('crea un cupón en mayúsculas, con vencimiento, y lo agrega a la lista', async () => {
    const u = userEvent.setup()
    pintar()
    await screen.findByRole('rowheader', { name: /LANZAMIENTO30/ })
    await u.type(screen.getByLabelText('Código'), 'verano15')
    await u.type(screen.getByLabelText('Descuento (%)'), '15')
    await u.type(screen.getByLabelText('Vence el'), '2027-02-28')
    await u.click(screen.getByRole('button', { name: 'Crear cupón' }))

    expect(await screen.findByRole('status')).toHaveTextContent('Cupón VERANO15 creado.')
    expect(creados).toEqual([expect.objectContaining({ codigo: 'VERANO15', porcentaje: 15 })])
    expect((creados[0] as { venceEn: string }).venceEn).toMatch(/^2027-0[23]-/)
    expect(screen.getByRole('rowheader', { name: /VERANO15/ })).toBeInTheDocument()
  })

  it('desactivar pide confirmación y no hay botón de borrar', async () => {
    const u = userEvent.setup()
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValue(true)
    pintar()
    await u.click(await screen.findByRole('button', { name: 'Desactivar LANZAMIENTO30' }))

    expect(confirmar).toHaveBeenCalled()
    expect(cambios).toEqual([{ ruta: '/api/interno/cupones/LANZAMIENTO30/activo', cuerpo: { activo: false } }])
    expect(await screen.findByText('Desactivado')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /borrar|eliminar/i })).not.toBeInTheDocument()
  })
})
