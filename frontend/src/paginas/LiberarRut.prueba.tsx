import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { olvidarCsrf } from '../api/cliente'
import { LiberarRut } from './LiberarRut'

function json(cuerpo: unknown, estado = 200) {
  return new Response(JSON.stringify(cuerpo), { status: estado, headers: { 'content-type': 'application/json' } })
}

let pedidos: { cuerpo: unknown; csrf: string | null }[]
let respuesta: () => Response

beforeEach(() => {
  pedidos = []
  respuesta = () => new Response(null, { status: 204 })
  olvidarCsrf()
  vi.stubGlobal('fetch', vi.fn(async (ruta: string, opciones?: RequestInit) => {
    if (ruta === '/api/auth/csrf') return json({ token: 't' })
    if (ruta === '/api/interno/cuentas/liberar-rut' && opciones?.method === 'POST') {
      pedidos.push({
        cuerpo: JSON.parse(String(opciones.body)),
        csrf: new Headers(opciones.headers).get('X-CSRF-Token'),
      })
      return respuesta()
    }
    return json({}, 404)
  }))
})

afterEach(() => { vi.restoreAllMocks() })

const pintar = () => render(<MemoryRouter><LiberarRut /></MemoryRouter>)

const MOTIVO = 'La dueña mandó copia de su carnet y lo revisamos.'

async function llenar(rut: string, motivo: string) {
  await userEvent.type(screen.getByLabelText('RUT'), rut)
  await userEvent.type(screen.getByLabelText('Motivo'), motivo)
  await userEvent.click(screen.getByRole('button', { name: 'Liberar el RUT' }))
}

describe('liberar un RUT (API-92, auditoría 17-dic-2026, hallazgo 3)', () => {
  it('tiene su título', () => {
    pintar()
    expect(screen.getByRole('heading', { level: 1, name: 'Liberar RUT' })).toBeInTheDocument()
  })

  it('pide confirmación, manda RUT y motivo con CSRF y confirma que se avisó por correo', async () => {
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValue(true)
    pintar()

    await llenar('11.111.111-1', MOTIVO)

    expect(confirmar).toHaveBeenCalledWith(expect.stringContaining('11.111.111-1'))
    expect(await screen.findByRole('status')).toHaveTextContent('Se quitó el RUT de la cuenta y se le avisó por correo.')
    expect(pedidos).toEqual([{ cuerpo: { rut: '11.111.111-1', motivo: MOTIVO }, csrf: 't' }])
  })

  it('si no confirma, no manda nada', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(false)
    pintar()

    await llenar('11.111.111-1', MOTIVO)

    expect(pedidos).toHaveLength(0)
    expect(screen.queryByRole('status')).toBeNull()
  })

  it('un motivo corto no se manda ni pide confirmación', async () => {
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValue(true)
    pintar()

    await llenar('11.111.111-1', 'corto')

    expect(confirmar).not.toHaveBeenCalled()
    expect(pedidos).toHaveLength(0)
  })

  it('muestra el error de la API cuando no hay cuenta con ese RUT', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true)
    respuesta = () => json({ title: 'No encontrado', detail: 'No hay una cuenta con ese RUT.' }, 404)
    pintar()

    await llenar('22.222.222-2', MOTIVO)

    expect(await screen.findByRole('alert')).toHaveTextContent('No hay una cuenta con ese RUT.')
    expect(screen.queryByRole('status')).toBeNull()
  })

  it('muestra el error de validación de la API (RUT no válido)', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true)
    respuesta = () => json({
      title: 'Datos inválidos',
      errors: { rut: ['Ese RUT no es válido. Revisa el número y el dígito verificador.'] },
    }, 400)
    pintar()

    await llenar('11.111.111-2', MOTIVO)

    expect(await screen.findByText(/Ese RUT no es válido/)).toBeInTheDocument()
    expect(screen.queryByRole('status')).toBeNull()
  })
})
