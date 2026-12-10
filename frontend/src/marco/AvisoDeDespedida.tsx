import { useEffect, useState } from 'react'
import { useLocation, useNavigate } from 'react-router-dom'
import * as T from '../funciones/identidad/textosDeCuenta'
import { traeDespedida } from './despedida'

/**
 * JQ-27: después de eliminar la cuenta se vuelve a la portada y ahí se dice que se eliminó.
 * El aviso se lee una vez y se borra del historial: al recargar o volver atrás no reaparece.
 */
export function AvisoDeDespedida() {
  const { state, pathname } = useLocation()
  const navegar = useNavigate()
  const [mostrar] = useState(() => traeDespedida(state))

  useEffect(() => {
    if (traeDespedida(state)) navegar(pathname, { replace: true, state: null })
  }, [state, pathname, navegar])

  if (!mostrar) return null
  return (
    <div className="contenedor">
      <div className="aviso aviso--bueno" role="status">
        <strong>{T.ELIMINADA_TITULO}.</strong> {T.ELIMINADA_TEXTO}
      </div>
    </div>
  )
}
