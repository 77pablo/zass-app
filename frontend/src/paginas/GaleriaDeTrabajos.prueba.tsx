import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { textoAlternativo } from '../funciones/perfil/fotosDeTrabajo'
import { GaleriaDeTrabajos } from './GaleriaDeTrabajos'

// jsdom no trae showModal ni close: se imitan aqui, como los hace el navegador (close avisa con
// el evento «close», que es el mismo que dispara Escape).
const original = { showModal: HTMLDialogElement.prototype.showModal, close: HTMLDialogElement.prototype.close }
beforeEach(() => {
  HTMLDialogElement.prototype.showModal = function (this: HTMLDialogElement) { this.setAttribute('open', '') }
  HTMLDialogElement.prototype.close = function (this: HTMLDialogElement) {
    if (!this.hasAttribute('open')) return
    this.removeAttribute('open')
    this.dispatchEvent(new Event('close'))
  }
})
afterEach(() => { Object.assign(HTMLDialogElement.prototype, original) })

const FOTOS = ['a', 'b', 'c'].map((id) => ({ url: `/api/archivos/fotos/${id}.webp` }))
const NOMBRE = 'Marcela Soto Rivas'

function visor() {
  return document.querySelector('dialog') as HTMLDialogElement
}

describe('La galería de trabajos en la ficha pública (JQ-18)', () => {
  it('sin fotos no hay sección', () => {
    render(<GaleriaDeTrabajos nombre={NOMBRE} fotos={[]} />)
    expect(screen.queryByRole('heading', { name: /Trabajos de/ })).toBeNull()
  })

  it('muestra las miniaturas en el orden del servidor, con un texto alternativo que dice de quién, su oficio y cuál', () => {
    render(<GaleriaDeTrabajos nombre={NOMBRE} oficio="Gasfitería" fotos={FOTOS} />)

    expect(screen.getByRole('heading', { name: 'Trabajos de Marcela' })).toBeInTheDocument()
    const imgs = within(screen.getByRole('list')).getAllByRole('img')
    expect(imgs.map((i) => i.getAttribute('src'))).toEqual(FOTOS.map((f) => f.url))
    expect(imgs.map((i) => i.getAttribute('alt'))).toEqual([
      'Trabajo de Marcela Soto Rivas, Gasfitería, foto 1 de 3',
      'Trabajo de Marcela Soto Rivas, Gasfitería, foto 2 de 3',
      'Trabajo de Marcela Soto Rivas, Gasfitería, foto 3 de 3',
    ])
    expect(screen.getByRole('button', { name: 'Trabajo de Marcela Soto Rivas, Gasfitería, foto 1 de 3 (ver en grande)' }))
      .toBeInTheDocument()
  })

  it('sin oficio, el texto alternativo no deja una coma de más', () => {
    render(<GaleriaDeTrabajos nombre={NOMBRE} fotos={FOTOS.slice(0, 1)} />)
    expect(screen.getByRole('img')).toHaveAttribute('alt', 'Trabajo de Marcela Soto Rivas, foto 1 de 1')
  })

  it('una miniatura abre ESA foto en grande', async () => {
    const u = userEvent.setup()
    render(<GaleriaDeTrabajos nombre={NOMBRE} fotos={FOTOS} />)
    expect(visor().open).toBe(false)

    await u.click(screen.getByRole('button', { name: /foto 2 de 3/ }))

    expect(visor().open).toBe(true)
    const grande = within(visor()).getByRole('img')
    expect(grande).toHaveAttribute('src', '/api/archivos/fotos/b.webp')
    expect(grande).toHaveAttribute('alt', textoAlternativo(NOMBRE, null, 1, 3))
    expect(within(visor()).getByText('2 de 3')).toBeInTheDocument()
  })

  it('Siguiente y Anterior pasan de foto, y dan la vuelta en los extremos', async () => {
    const u = userEvent.setup()
    render(<GaleriaDeTrabajos nombre={NOMBRE} fotos={FOTOS} />)
    await u.click(screen.getByRole('button', { name: /foto 3 de 3/ }))

    await u.click(within(visor()).getByRole('button', { name: 'Siguiente' }))
    expect(within(visor()).getByRole('img')).toHaveAttribute('src', '/api/archivos/fotos/a.webp')

    await u.click(within(visor()).getByRole('button', { name: 'Anterior' }))
    expect(within(visor()).getByRole('img')).toHaveAttribute('src', '/api/archivos/fotos/c.webp')
  })

  it('con las flechas del teclado también se pasa de foto', async () => {
    const u = userEvent.setup()
    render(<GaleriaDeTrabajos nombre={NOMBRE} fotos={FOTOS} />)
    await u.click(screen.getByRole('button', { name: /foto 1 de 3/ }))

    await u.keyboard('{ArrowRight}')
    expect(within(visor()).getByRole('img')).toHaveAttribute('src', '/api/archivos/fotos/b.webp')
    await u.keyboard('{ArrowLeft}{ArrowLeft}')
    expect(within(visor()).getByRole('img')).toHaveAttribute('src', '/api/archivos/fotos/c.webp')
  })

  it('Cerrar cierra el visor y el foco vuelve a la miniatura de la última foto vista', async () => {
    const u = userEvent.setup()
    render(<GaleriaDeTrabajos nombre={NOMBRE} fotos={FOTOS} />)
    await u.click(screen.getByRole('button', { name: /foto 1 de 3/ }))
    await u.click(within(visor()).getByRole('button', { name: 'Siguiente' }))

    await u.click(within(visor()).getByRole('button', { name: 'Cerrar' }))

    expect(visor().open).toBe(false)
    expect(screen.getByRole('button', { name: /foto 2 de 3/ })).toHaveFocus()
  })

  it('cerrar desde el navegador (Escape) deja el visor cerrado y el foco en la miniatura', async () => {
    const u = userEvent.setup()
    render(<GaleriaDeTrabajos nombre={NOMBRE} fotos={FOTOS} />)
    await u.click(screen.getByRole('button', { name: /foto 3 de 3/ }))

    visor().close() // lo que hace el navegador con Escape

    await vi.waitFor(() => expect(screen.getByRole('button', { name: /foto 3 de 3/ })).toHaveFocus())
    expect(within(visor()).queryByRole('img')).toBeNull()
  })

  it('con una sola foto no hay Anterior ni Siguiente', async () => {
    const u = userEvent.setup()
    render(<GaleriaDeTrabajos nombre={NOMBRE} fotos={FOTOS.slice(0, 1)} />)
    await u.click(screen.getByRole('button', { name: /foto 1 de 1/ }))

    expect(within(visor()).queryByRole('button', { name: 'Siguiente' })).toBeNull()
    expect(within(visor()).queryByRole('button', { name: 'Anterior' })).toBeNull()
  })
})
