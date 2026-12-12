import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { AvisoDeDespedida } from './AvisoDeDespedida'
import { ESTADO_DESPEDIDA } from './despedida'

/* JQ-27: la portada se despide de quien acaba de eliminar su cuenta, una sola vez. */

function EstadoActual() {
  const { state } = useLocation()
  return <p data-testid="estado">{JSON.stringify(state)}</p>
}

function pintar(estado: unknown) {
  render(
    <MemoryRouter initialEntries={[{ pathname: '/', state: estado }]}>
      <Routes>
        <Route path="/" element={<><AvisoDeDespedida /><EstadoActual /></>} />
      </Routes>
    </MemoryRouter>,
  )
}

describe('Aviso de despedida', () => {
  it('al llegar desde la baja dice que la cuenta se elimino', () => {
    pintar(ESTADO_DESPEDIDA)
    // El texto que aprobó Joaquín el 10-dic, entero y literal.
    expect(screen.getByRole('status')).toHaveTextContent(
      /^Tu cuenta fue eliminada\. Si algún día quieres volver, puedes crear una cuenta nueva en ZASS!$/,
    )
  })

  it('borra la marca del historial para que al recargar no vuelva a salir', () => {
    pintar(ESTADO_DESPEDIDA)
    expect(screen.getByTestId('estado')).toHaveTextContent('null')
    // Y el aviso sigue a la vista hasta que la persona se vaya.
    expect(screen.getByRole('status')).toBeInTheDocument()
  })

  it('en una visita normal a la portada no aparece', () => {
    pintar(null)
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('no se deja engañar por otro estado del historial', () => {
    pintar({ despedida: 'si' })
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })
})
