import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { olvidarCsrf } from '../../api/cliente'
import { CambiarContrasena } from './CambiarContrasena'
import * as T from './textosDeCuenta'

/*
 * JQ-26. Cambiar la contraseña desde Mi cuenta (CS-02b). Se prueba con el cliente HTTP de verdad y
 * solo `fetch` simulado: así se ve cuántas veces sale la petición, que es justo lo que fallaba (el
 * 401 de «la actual no es esa» se renovaba y se repetía, y contaba dos intentos para el bloqueo).
 */

function json(cuerpo: unknown, estado = 200) {
  return new Response(JSON.stringify(cuerpo), { status: estado, headers: { 'content-type': 'application/problem+json' } })
}

let llamadas: { ruta: string; metodo: string; cuerpo: unknown }[]
let alCambiar: () => Response

beforeEach(() => {
  llamadas = []
  alCambiar = () => new Response(null, { status: 204 })
  olvidarCsrf()
  vi.stubGlobal('fetch', vi.fn(async (ruta: string, opciones?: RequestInit) => {
    if (ruta === '/api/auth/csrf') return json({ token: 't' })
    const metodo = opciones?.method ?? 'GET'
    llamadas.push({ ruta, metodo, cuerpo: opciones?.body ? JSON.parse(String(opciones.body)) : undefined })
    if (ruta === '/api/mi/contrasena') return alCambiar()
    if (ruta === '/api/auth/sesion/renovar') return new Response(null, { status: 204 })
    return json({}, 404)
  }))
})

const aLaApi = () => llamadas.filter((l) => l.ruta === '/api/mi/contrasena')

function pintar() {
  render(<MemoryRouter><CambiarContrasena /></MemoryRouter>)
  return {
    actual: screen.getByLabelText(T.ETIQUETA_CONTRASENA_ACTUAL),
    nueva: screen.getByLabelText(T.ETIQUETA_CONTRASENA_NUEVA),
    repetir: screen.getByLabelText(T.ETIQUETA_CONTRASENA_REPETIR),
    boton: screen.getByRole('button', { name: T.BOTON_CAMBIAR_CONTRASENA }),
  }
}

describe('Mi cuenta: cambiar la contraseña', () => {
  it('sin la contraseña actual no manda nada, lo dice junto al campo y deja el foco ahí', async () => {
    const u = userEvent.setup()
    const c = pintar()

    await u.type(c.nueva, 'una-clave-nueva-2026')
    await u.type(c.repetir, 'una-clave-nueva-2026')
    await u.click(c.boton)

    expect(await screen.findByText(T.FALTA_CONTRASENA_ACTUAL)).toBeVisible()
    expect(c.actual).toHaveAttribute('aria-invalid', 'true')
    expect(c.actual).toHaveFocus()
    expect(aLaApi()).toHaveLength(0)
  })

  it('si la repetida no es igual a la nueva no manda nada y el foco va a la repetida', async () => {
    const u = userEvent.setup()
    const c = pintar()

    await u.type(c.actual, 'la-de-siempre-2026')
    await u.type(c.nueva, 'una-clave-nueva-2026')
    await u.type(c.repetir, 'una-clave-nueva-2025')
    await u.click(c.boton)

    expect(await screen.findByText(T.CONTRASENAS_DISTINTAS)).toBeVisible()
    expect(c.repetir).toHaveFocus()
    expect(aLaApi()).toHaveLength(0)
  })

  it('manda la actual y la nueva, avisa que cambió y limpia los campos', async () => {
    const u = userEvent.setup()
    const c = pintar()

    await u.type(c.actual, 'la-de-siempre-2026')
    await u.type(c.nueva, 'una-clave-nueva-2026')
    await u.type(c.repetir, 'una-clave-nueva-2026')
    await u.click(c.boton)

    expect(await screen.findByText(T.CONTRASENA_CAMBIADA)).toBeVisible()
    expect(aLaApi()).toEqual([{
      ruta: '/api/mi/contrasena', metodo: 'POST',
      cuerpo: { contrasenaActual: 'la-de-siempre-2026', contrasenaNueva: 'una-clave-nueva-2026' },
    }])
    expect(c.actual).toHaveValue('')
    expect(c.nueva).toHaveValue('')
    expect(c.repetir).toHaveValue('')
  })

  it('con la actual equivocada muestra el texto de la API junto a la actual, y la pide UNA sola vez', async () => {
    const u = userEvent.setup()
    alCambiar = () => json({ title: 'No autorizado', status: 401, detail: 'La contraseña actual no es esa.' }, 401)
    const c = pintar()

    await u.type(c.actual, 'no-era-esta-2026')
    await u.type(c.nueva, 'una-clave-nueva-2026')
    await u.type(c.repetir, 'una-clave-nueva-2026')
    await u.click(c.boton)

    expect(await screen.findByText('La contraseña actual no es esa.')).toBeVisible()
    expect(c.actual).toHaveFocus()
    // Lo que se vio en el navegador (7-dic-2026): POST, renovar, POST. Dos fallos para el bloqueo.
    expect(aLaApi()).toHaveLength(1)
    expect(llamadas.some((l) => l.ruta === '/api/auth/sesion/renovar')).toBe(false)
  })

  it('los errores por campo de la API van tal cual junto a su campo, con el foco en el primero', async () => {
    const u = userEvent.setup()
    alCambiar = () => json({
      title: 'Datos inválidos', status: 400,
      errors: { ContrasenaNueva: ['La contraseña nueva tiene que ser distinta de la actual.'] },
    }, 400)
    const c = pintar()

    await u.type(c.actual, 'la-de-siempre-2026')
    await u.type(c.nueva, 'la-de-siempre-2026')
    await u.type(c.repetir, 'la-de-siempre-2026')
    await u.click(c.boton)

    expect(await screen.findByText('La contraseña nueva tiene que ser distinta de la actual.')).toBeVisible()
    expect(c.nueva).toHaveAttribute('aria-invalid', 'true')
    expect(c.nueva).toHaveFocus()
  })

  it('un error que no es de ningún campo sale en un aviso, con el foco en él', async () => {
    const u = userEvent.setup()
    alCambiar = () => json({
      title: 'Datos inválidos', status: 400,
      detail: 'Esa contraseña aparece en filtraciones de datos conocidas. Elige otra.', idPeticion: 'abc123',
    }, 400)
    const c = pintar()

    await u.type(c.actual, 'la-de-siempre-2026')
    await u.type(c.nueva, 'contrasena123')
    await u.type(c.repetir, 'contrasena123')
    await u.click(c.boton)

    const aviso = await screen.findByRole('alert')
    expect(aviso).toHaveTextContent('Esa contraseña aparece en filtraciones de datos conocidas. Elige otra.')
    expect(aviso.parentElement).toHaveFocus()
  })

  it('lleva a la verificación en dos pasos', () => {
    pintar()
    expect(screen.getByRole('link', { name: T.ENLACE_SEGURIDAD })).toHaveAttribute('href', '/mi-cuenta/seguridad')
  })
})
