import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import * as T from '../identidad/textosDeCuenta'
import type { Suscripcion } from './servicio'
import { TuPlan } from './TuPlan'

/*
 * JQ-26. «Tu plan» en Mi cuenta: lee GET /api/mi/suscripcion y lleva a /planes. Los casos son los
 * que pidió Joaquín: con plan, sin plan, vencido o cancelado (lo dice claro y enlaza), y error de API.
 */

function json(cuerpo: unknown, estado = 200) {
  return new Response(JSON.stringify(cuerpo), { status: estado, headers: { 'content-type': 'application/json' } })
}

const ACTIVA: Suscripcion = {
  plan: 'Profesional', estado: 'Activa', vigente: true, enPrueba: false,
  vigenteHasta: '2027-01-15T15:00:00Z', diasRestantes: 39, renovacionAutomatica: true,
}
const SIN_PLAN: Suscripcion = {
  plan: 'ninguno', estado: 'sin suscripcion', vigente: false, enPrueba: false,
  vigenteHasta: null, diasRestantes: 0, renovacionAutomatica: false,
}

let respuestas: (() => Response)[]
let pedidas: number

beforeEach(() => {
  respuestas = []
  pedidas = 0
  vi.stubGlobal('fetch', vi.fn(async (ruta: string) => {
    if (ruta !== '/api/mi/suscripcion') return json({}, 404)
    pedidas += 1
    return (respuestas.shift() ?? (() => json(ACTIVA)))()
  }))
})

function pintar(...r: (() => Response)[]) {
  respuestas = r
  return render(<MemoryRouter><TuPlan /></MemoryRouter>)
}

const enlaceAPlanes = (nombre: string) => screen.getByRole('link', { name: nombre })

describe('Mi cuenta: tu plan', () => {
  it('con plan activo muestra el nombre, el estado, cuándo vence y el enlace para cambiarse', async () => {
    pintar(() => json(ACTIVA))

    expect(await screen.findByText('Profesional')).toBeVisible()
    expect(screen.getByText(T.ESTADO_ACTIVA)).toBeVisible()
    expect(screen.getByText(T.ETIQUETA_VENCE)).toBeVisible()
    expect(screen.getByText('15 de enero de 2027')).toBeVisible()
    expect(enlaceAPlanes(T.ENLACE_CAMBIAR_PLAN)).toHaveAttribute('href', '/planes')
    expect(screen.queryByText(T.PLAN_VENCIDO)).not.toBeInTheDocument()
  })

  it('en prueba lo dice como estado', async () => {
    pintar(() => json({ ...ACTIVA, plan: 'Esencial', estado: 'Prueba', enPrueba: true }))

    expect(await screen.findByText('Esencial')).toBeVisible()
    expect(screen.getByText(T.ESTADO_PRUEBA)).toBeVisible()
    expect(enlaceAPlanes(T.ENLACE_CAMBIAR_PLAN)).toHaveAttribute('href', '/planes')
  })

  it('sin plan invita a /planes y no inventa estado ni fecha', async () => {
    pintar(() => json(SIN_PLAN))

    expect(await screen.findByText(T.SIN_PLAN)).toBeVisible()
    expect(enlaceAPlanes(T.ENLACE_ELEGIR_PLAN)).toHaveAttribute('href', '/planes')
    expect(screen.queryByText('ninguno')).not.toBeInTheDocument()
    expect(screen.queryByText(T.ETIQUETA_ESTADO)).not.toBeInTheDocument()
  })

  it('vencido: lo dice claro, con la fecha en que venció, y lleva a /planes', async () => {
    pintar(() => json({ ...ACTIVA, estado: 'Vencida', vigente: false, vigenteHasta: '2026-11-30T15:00:00Z' }))

    expect(await screen.findByText(T.PLAN_VENCIDO)).toBeVisible()
    expect(screen.getByText(T.ESTADO_VENCIDA)).toBeVisible()
    expect(screen.getByText(T.ETIQUETA_VENCIO)).toBeVisible()
    expect(screen.getByText('30 de noviembre de 2026')).toBeVisible()
    expect(enlaceAPlanes(T.ENLACE_RENOVAR_PLAN)).toHaveAttribute('href', '/planes')
  })

  it('una «Activa» que ya no está vigente se muestra como vencida', async () => {
    pintar(() => json({ ...ACTIVA, vigente: false }))

    expect(await screen.findByText(T.PLAN_VENCIDO)).toBeVisible()
    expect(screen.queryByText(T.ESTADO_ACTIVA)).not.toBeInTheDocument()
  })

  it('cancelado: lo dice claro y lleva a /planes, aunque todavía le queden días', async () => {
    pintar(() => json({ ...ACTIVA, estado: 'Cancelada', vigente: true }))

    expect(await screen.findByText(T.PLAN_CANCELADO)).toBeVisible()
    expect(screen.getByText(T.ESTADO_CANCELADA)).toBeVisible()
    expect(enlaceAPlanes(T.ENLACE_RENOVAR_PLAN)).toHaveAttribute('href', '/planes')
  })

  it('si la API falla lo dice, y al reintentar muestra el plan', async () => {
    const u = userEvent.setup()
    pintar(() => json({ title: 'Error', status: 500 }, 500), () => json(ACTIVA))

    expect(await screen.findByRole('alert')).toHaveTextContent(T.ERROR_PLAN)
    expect(screen.queryByRole('link')).not.toBeInTheDocument()

    await u.click(screen.getByRole('button', { name: T.REINTENTAR_PLAN }))

    expect(await screen.findByText('Profesional')).toBeVisible()
    expect(pedidas).toBe(2)
  })

  it('si la cuenta no tiene ficha de prestador (404), el bloque no aparece', async () => {
    const { container } = pintar(() => json({ title: 'No encontrado', status: 404 }, 404))

    await vi.waitFor(() => expect(pedidas).toBe(1))
    await vi.waitFor(() => expect(container).toBeEmptyDOMElement())
  })
})
