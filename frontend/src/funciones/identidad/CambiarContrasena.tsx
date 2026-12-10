import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { ErrorApi } from '../../api/cliente'
import { Aviso } from '../../componentes/Aviso'
import { Campo } from '../../componentes/Campo'
import { cambiarContrasena } from './servicio'
import * as T from './textosDeCuenta'

type Errores = { actual?: string; nueva?: string; repetir?: string }

const IDS = { actual: 'contrasena-actual', nueva: 'contrasena-nueva', repetir: 'contrasena-repetir' } as const
const ORDEN = ['actual', 'nueva', 'repetir'] as const
/** La misma que RUTA_SEGURIDAD. Escrita aquí para no arrastrar MiSeguridad (y su QR) al trozo de Mi cuenta (JQ-25). */
const RUTA_SEGURIDAD = '/mi-cuenta/seguridad'

/**
 * JQ-26. Cambiar la contraseña desde «Mi cuenta» (CS-02b, RN-S1-04).
 *
 * La contraseña actual se exige AQUÍ antes de llamar, no solo en la API: sin ella no sale ninguna
 * petición (la mutación de JQ-26 vigila justo esto). Lo que la API diga se muestra tal cual, junto al
 * campo que corresponde (`err.campos`); el 401 «La contraseña actual no es esa.» va junto a la actual.
 * Tras un error, el foco va al primer campo con problema, o al aviso si no es de ningún campo.
 */
export function CambiarContrasena() {
  const [actual, setActual] = useState('')
  const [nueva, setNueva] = useState('')
  const [repetir, setRepetir] = useState('')
  const [errores, setErrores] = useState<Errores>({})
  const [general, setGeneral] = useState<string>()
  const [listo, setListo] = useState(false)
  const [enviando, setEnviando] = useState(false)
  // Cada envío fallido sube el contador: así el foco vuelve al error aunque sea el mismo de antes.
  const [intento, setIntento] = useState(0)
  const avisoRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (intento === 0) return
    const primero = ORDEN.find((c) => errores[c] !== undefined)
    if (primero) document.getElementById(IDS[primero])?.focus()
    else if (general) avisoRef.current?.focus()
  }, [intento, errores, general])

  function fallar(e: Errores, g?: string) {
    setErrores(e)
    setGeneral(g)
    setIntento((n) => n + 1)
  }

  async function alEnviar(e: FormEvent) {
    e.preventDefault()
    setListo(false)

    const malos: Errores = {}
    if (actual === '') malos.actual = T.FALTA_CONTRASENA_ACTUAL
    if (nueva === '') malos.nueva = T.FALTA_CONTRASENA_NUEVA
    else if (repetir !== nueva) malos.repetir = T.CONTRASENAS_DISTINTAS
    if (Object.keys(malos).length > 0) { fallar(malos); return }

    setEnviando(true)
    try {
      await cambiarContrasena(actual, nueva)
      setActual(''); setNueva(''); setRepetir('')
      setErrores({}); setGeneral(undefined)
      setListo(true)
    } catch (err) {
      if (!(err instanceof ErrorApi)) { fallar({}, T.ERROR_CONTRASENA_GENERICO); return }
      const porCampo: Errores = {
        actual: err.campos.contrasenaactual ?? (err.estado === 401 ? err.mensaje : undefined),
        nueva: err.campos.contrasenanueva,
      }
      const hayCampo = porCampo.actual !== undefined || porCampo.nueva !== undefined
      fallar(porCampo, hayCampo ? undefined : err.paraMostrar)
    } finally {
      setEnviando(false)
    }
  }

  return (
    <section className="bloque cuenta-bloque" aria-labelledby="contrasena-titulo">
      <h2 id="contrasena-titulo">{T.CONTRASENA_TITULO}</h2>
      <p className="bloque-texto bloque-vacio">{T.CONTRASENA_BAJADA}</p>

      <form className="cuenta-formulario" onSubmit={(e) => void alEnviar(e)} noValidate>
        <div ref={avisoRef} tabIndex={-1} className="cuenta-aviso">
          {general && <Aviso>{general}</Aviso>}
          {listo && <Aviso tono="bueno">{T.CONTRASENA_CAMBIADA}</Aviso>}
        </div>
        <Campo
          id={IDS.actual} etiqueta={T.ETIQUETA_CONTRASENA_ACTUAL} tipo="password"
          valor={actual} alCambiar={setActual} error={errores.actual} autoComplete="current-password"
        />
        <Campo
          id={IDS.nueva} etiqueta={T.ETIQUETA_CONTRASENA_NUEVA} tipo="password" ayuda={T.AYUDA_CONTRASENA_NUEVA}
          valor={nueva} alCambiar={setNueva} error={errores.nueva} autoComplete="new-password"
        />
        <Campo
          id={IDS.repetir} etiqueta={T.ETIQUETA_CONTRASENA_REPETIR} tipo="password"
          valor={repetir} alCambiar={setRepetir} error={errores.repetir} autoComplete="new-password"
        />
        <button type="submit" className="boton boton--tinta" disabled={enviando}>
          {enviando ? T.CAMBIANDO_CONTRASENA : T.BOTON_CAMBIAR_CONTRASENA}
        </button>
      </form>

      <p className="bloque-texto">
        <Link className="enlace" to={RUTA_SEGURIDAD}>{T.ENLACE_SEGURIDAD}</Link>
      </p>
    </section>
  )
}
