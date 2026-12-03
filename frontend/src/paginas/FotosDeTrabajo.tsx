import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { ErrorApi } from '../api/cliente'
import {
  ACEPTA_FOTO, TAMANO_MAXIMO, misFotosDeTrabajo, ordenarFotosDeTrabajo, quitarFotoDeTrabajo,
  subirFotoDeTrabajo, type FotoDeTrabajo,
} from '../funciones/perfil/servicio'
import { planSugerido } from '../funciones/perfil/fotosDeTrabajo'
import { planes, type Plan } from '../funciones/planes/servicio'
import { Icono } from '../marco/Icono'

function mensajeDe(e: unknown, porDefecto: string): string {
  return e instanceof ErrorApi && e.estado !== 0 && e.estado < 500 ? e.mensaje : porDefecto
}

/**
 * JQ-18. Las fotos de trabajos en «Mi ficha»: subir, ordenar y quitar (API-77). Igual que
 * FotoDePerfil.tsx: una foto a la vez, el mismo aviso de 10 MB antes de mandar, y el mensaje del
 * servidor tal cual. Una a la vez tambien porque subir usa el limite de peticiones «Sensible».
 *
 * El tope lo pone el plan y lo hace cumplir el SERVIDOR: aqui solo se deja de ofrecer el boton al
 * llegar, y se dice que plan permite mas. Ordenar es con botones (antes / despues) y no
 * arrastrando: funciona igual con el dedo, el teclado y el lector de pantalla.
 * (Textos PROPUESTOS: los aprueba Joaquin.)
 */
export function FotosDeTrabajo() {
  const [fotos, setFotos] = useState<FotoDeTrabajo[] | null>(null)
  const [maximo, setMaximo] = useState(0)
  const [catalogo, setCatalogo] = useState<Plan[] | null>(null)
  const [errorCarga, setErrorCarga] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [aviso, setAviso] = useState('')
  /** 'subiendo', 'ordenando' o el id de la foto que se esta quitando. */
  const [trabajando, setTrabajando] = useState<string | null>(null)
  const [intento, setIntento] = useState(0)

  useEffect(() => {
    let vigente = true
    misFotosDeTrabajo()
      .then((r) => { if (vigente) { setFotos(r.fotos); setMaximo(r.maximo); setErrorCarga(null) } })
      .catch((e: unknown) => { if (vigente) setErrorCarga(mensajeDe(e, 'No pudimos cargar tus fotos.')) })
    return () => { vigente = false }
  }, [intento])

  const lleno = fotos !== null && fotos.length >= maximo

  // El catalogo solo hace falta para decir que plan permite mas, y eso solo se dice al tope.
  useEffect(() => {
    if (!lleno || catalogo !== null) return
    let vigente = true
    planes().then((c) => { if (vigente) setCatalogo(c.planes) }).catch(() => { /* sin sugerencia */ })
    return () => { vigente = false }
  }, [lleno, catalogo])

  async function subir(archivo: File | undefined) {
    if (!archivo || fotos === null) return
    setError(null)
    setAviso('')
    if (archivo.size > TAMANO_MAXIMO) {
      setError('Esa foto pesa más de 10 MB. Prueba con otra.')
      return
    }
    setTrabajando('subiendo')
    try {
      const nueva = await subirFotoDeTrabajo(archivo)
      setFotos([...fotos, nueva])
      setAviso('Listo: la foto ya está en tu ficha.')
    } catch (e) {
      setError(mensajeDe(e, 'No pudimos subir la foto. Intenta de nuevo.'))
    } finally {
      setTrabajando(null)
    }
  }

  async function mover(indice: number, hacia: -1 | 1) {
    if (fotos === null) return
    const destino = indice + hacia
    if (destino < 0 || destino >= fotos.length) return
    const antes = fotos
    const nuevas = [...fotos]
    ;[nuevas[indice], nuevas[destino]] = [nuevas[destino], nuevas[indice]]
    setError(null)
    setFotos(nuevas) // al instante; si el servidor no acepta, vuelve como estaba
    setTrabajando('ordenando')
    try {
      await ordenarFotosDeTrabajo(nuevas.map((f) => f.id))
      setAviso(`La foto ${indice + 1} quedó en el lugar ${destino + 1}.`)
    } catch (e) {
      setFotos(antes)
      setError(mensajeDe(e, 'No pudimos cambiar el orden. Intenta de nuevo.'))
    } finally {
      setTrabajando(null)
    }
  }

  async function quitar(foto: FotoDeTrabajo, indice: number) {
    if (fotos === null) return
    setError(null)
    setAviso('')
    setTrabajando(foto.id)
    try {
      await quitarFotoDeTrabajo(foto.id)
      setFotos(fotos.filter((f) => f.id !== foto.id))
      setAviso(`Quitaste la foto ${indice + 1}.`)
    } catch (e) {
      setError(mensajeDe(e, 'No pudimos quitar la foto. Intenta de nuevo.'))
    } finally {
      setTrabajando(null)
    }
  }

  const sugerido = catalogo ? planSugerido(catalogo, maximo) : null
  const ocupado = trabajando !== null

  return (
    <section className="bloque" aria-labelledby="fotos-trabajo-titulo">
      <div className="bloque-cabeza">
        <h2 id="fotos-trabajo-titulo">Fotos de tus trabajos</h2>
        {fotos !== null && maximo > 0 && <span className="letra-chica">{fotos.length} de {maximo}</span>}
      </div>

      {errorCarga !== null && fotos === null && (
        <p className="aviso-linea" role="alert">
          {errorCarga}{' '}
          <button type="button" className="enlace" onClick={() => { setErrorCarga(null); setIntento((n) => n + 1) }}>
            Reintentar
          </button>
        </p>
      )}
      {errorCarga === null && fotos === null && <p className="bloque-texto">Cargando tus fotos…</p>}

      {fotos !== null && (
        <>
          {fotos.length === 0 && maximo > 0 && (
            <p className="bloque-texto">
              Muestra lo que haces: una foto vale más que la mejor descripción. Puedes subir hasta {maximo}.
            </p>
          )}

          {fotos.length > 0 && (
            <ol className="fotos-trabajo" aria-label="Tus fotos, en el orden en que se ven en tu ficha">
              {fotos.map((f, i) => (
                <li key={f.id} className={i >= maximo ? 'foto-trabajo foto-trabajo--oculta' : 'foto-trabajo'}>
                  <img src={f.url} alt={`Foto ${i + 1} de tus trabajos`} loading="lazy" />
                  {i >= maximo && <span className="foto-trabajo-nota">No se ve en tu ficha</span>}
                  <div className="foto-trabajo-acciones">
                    <button
                      type="button" className="editar" disabled={ocupado || i === 0}
                      aria-label={`Mover la foto ${i + 1} antes`} onClick={() => void mover(i, -1)}
                    >
                      <span aria-hidden="true">←</span>
                    </button>
                    <button
                      type="button" className="editar" disabled={ocupado || i === fotos.length - 1}
                      aria-label={`Mover la foto ${i + 1} después`} onClick={() => void mover(i, 1)}
                    >
                      <span aria-hidden="true">→</span>
                    </button>
                    <button
                      type="button" className="editar" disabled={ocupado}
                      onClick={() => void quitar(f, i)}
                    >
                      {/* El espacio va FUERA del texto oculto: si no, el nombre queda «Quitarla foto 2». */}
                      {trabajando === f.id ? 'Quitando…' : 'Quitar'}{' '}
                      <span className="solo-lector">la foto {i + 1}</span>
                    </button>
                  </div>
                </li>
              ))}
            </ol>
          )}

          {fotos.length > maximo && maximo > 0 && (
            <p className="letra-chica">
              Tu plan muestra {maximo} fotos en tu ficha. Las demás siguen guardadas: ordénalas o quítalas.
            </p>
          )}

          {!lleno ? (
            <div className="fotos-trabajo-subir">
              <label className={trabajando === 'subiendo' ? 'editar adjuntar adjuntar--ocupado' : 'editar adjuntar'}>
                <Icono nombre="mas" />
                {trabajando === 'subiendo' ? 'Subiendo…' : 'Agregar una foto'}
                <input
                  type="file" className="solo-lector" accept={ACEPTA_FOTO} disabled={ocupado}
                  aria-describedby="fotos-trabajo-formatos"
                  onChange={(e) => { void subir(e.target.files?.[0]); e.target.value = '' }}
                />
              </label>
              {/* A la vista y no solo para el lector (Joaquin): se sabe que se puede subir antes de elegir. */}
              <p className="letra-chica" id="fotos-trabajo-formatos">JPG, PNG o WebP, hasta 10 MB</p>
            </div>
          ) : (
            <p className="bloque-texto fotos-trabajo-tope">
              {maximo === 0 ? 'Tu plan no incluye fotos de tus trabajos.' : `Llegaste a las ${maximo} fotos de tu plan.`}
              {sugerido && (
                <>
                  {' '}Con el plan {sugerido.nombre} puedes mostrar hasta {sugerido.maxFotosTrabajos}.{' '}
                  <Link to="/planes" className="enlace">Ver los planes</Link>
                </>
              )}
            </p>
          )}

          {error && <p className="campo-error" role="alert">{error}</p>}
          <p className="solo-lector" role="status">{aviso}</p>
        </>
      )}
    </section>
  )
}
