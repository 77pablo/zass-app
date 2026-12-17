import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { ErrorApi } from '../api/cliente'
import { Campo } from '../componentes/Campo'
import { liberarRut } from '../funciones/interno/servicio'
import * as T from '../funciones/interno/textos'
import { useTitulo } from '../marco/useTitulo'

const MOTIVO_MINIMO = 10

/**
 * API-92 (auditoría 17-dic-2026, hallazgo 3). Un administrador quita un RUT de la cuenta que lo
 * tiene, tras revisar el reclamo de su dueña (que llegó a somoszaschile@gmail.com). La API no borra la
 * cuenta ni toca su contraseña: solo el RUT, y le avisa por correo. Aquí se pide el RUT, el motivo
 * y una confirmación, igual que en «Quitar la verificación».
 */
export function LiberarRut() {
  useTitulo(T.SECCION_LIBERAR_RUT)
  const [rut, setRut] = useState('')
  const [motivo, setMotivo] = useState('')
  const [errorRut, setErrorRut] = useState<string>()
  const [errorMotivo, setErrorMotivo] = useState<string>()
  const [enviando, setEnviando] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [listo, setListo] = useState(false)

  async function alEnviar(e: FormEvent) {
    e.preventDefault()
    setError(null)
    setListo(false)
    setErrorRut(undefined)
    if (motivo.trim().length < MOTIVO_MINIMO) {
      setErrorMotivo(T.AYUDA_MOTIVO_LIBERAR)
      return
    }
    setErrorMotivo(undefined)
    if (!window.confirm(T.confirmarLiberarRut(rut.trim()))) return

    setEnviando(true)
    try {
      await liberarRut(rut.trim(), motivo.trim())
      setListo(true)
      setRut('')
      setMotivo('')
    } catch (e2) {
      if (e2 instanceof ErrorApi && (e2.campos.rut || e2.campos.motivo)) {
        // La API valida de nuevo: su mensaje va junto al campo que corresponde.
        setErrorRut(e2.campos.rut)
        setErrorMotivo(e2.campos.motivo)
      } else {
        setError(e2 instanceof ErrorApi ? e2.paraMostrar : 'No se pudo completar la operación.')
      }
    } finally {
      setEnviando(false)
    }
  }

  return (
    <div className="contenedor ficha-pagina">
      <h1 className="pagina-titulo">{T.SECCION_LIBERAR_RUT}</h1>
      <p className="bloque-texto"><Link className="enlace" to="/interno">{T.VOLVER_AL_PANEL}</Link></p>
      <p className="bloque-texto">{T.INTRO_LIBERAR_RUT}</p>
      {error && <p className="aviso aviso--malo" role="alert">{error}</p>}
      {listo && <p className="aviso" role="status">{T.RUT_LIBERADO}</p>}
      <form className="bloque" onSubmit={(e) => void alEnviar(e)} noValidate>
        <Campo id="rut-liberar" etiqueta={T.ETIQUETA_RUT_LIBERAR} autoComplete="off" maximo={20}
          valor={rut} alCambiar={setRut} error={errorRut} />
        <Campo id="motivo-liberar" etiqueta={T.ETIQUETA_MOTIVO_LIBERAR} maximo={500}
          valor={motivo} alCambiar={setMotivo} error={errorMotivo} ayuda={T.AYUDA_MOTIVO_LIBERAR} />
        <button className="boton boton--tinta" type="submit" disabled={enviando || rut.trim() === ''}>
          {enviando ? T.LIBERANDO_RUT : T.BOTON_LIBERAR_RUT}
        </button>
      </form>
    </div>
  )
}
