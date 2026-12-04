import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it } from 'vitest'
import { App } from '../App'
import { ProveedorDeSesion } from '../sesion/Sesion'

afterEach(() => { document.head.innerHTML = '' })

const hoja = () => document.head.querySelector('link[rel="stylesheet"][href*="fonts.googleapis.com"]')
const montar = (ruta: string) => render(
  <MemoryRouter initialEntries={[ruta]}><ProveedorDeSesion><App /></ProveedorDeSesion></MemoryRouter>,
)

describe('las fuentes de la portada en todo el sitio (estilo, parte 1)', () => {
  it.each(['/terminos', '/'])('la app pide Montserrat (con el 700 de los h2) e Inter también en %s', (ruta) => {
    const { unmount } = montar(ruta)

    const href = hoja()?.getAttribute('href') ?? ''
    expect(href).toMatch(/family=Montserrat:wght@[\d;]*700/)
    expect(href).toMatch(/family=Inter/)
    expect(document.querySelectorAll('link[rel="stylesheet"][href*="fonts.googleapis.com"]')).toHaveLength(1)
    unmount()
    expect(hoja()).toBeNull()
  })
})
