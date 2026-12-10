import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { ErrorApi } from '../../api/cliente'
import * as T from '../identidad/textosDeCuenta'
import { fechaLarga } from './estadoSuscripcion'
import { miSuscripcion, type Suscripcion } from './servicio'

/** Lo que la API devuelve (200) cuando el perfil todavía no tiene suscripción. */
const SIN_SUSCRIPCION = 'sin suscripcion'

type Carga =
  | { tipo: 'cargando' }
  | { tipo: 'listo'; s: Suscripcion }
  | { tipo: 'sin-perfil' }
  | { tipo: 'error' }

type Situacion = 'sin-plan' | 'prueba' | 'activa' | 'vencida' | 'cancelada'

/**
 * Cancelada manda sobre todo lo demás, igual que en Mi ficha (describirSuscripcion): una cancelada
 * deja la ficha fuera de la búsqueda. Una «Activa» que ya no está vigente es una vencida a la que el
 * planificador todavía no le cambió el estado.
 */
function situacionDe(s: Suscripcion): Situacion {
  if (s.estado === SIN_SUSCRIPCION) return 'sin-plan'
  if (s.estado === 'Cancelada') return 'cancelada'
  if (!s.vigente) return 'vencida'
  return s.enPrueba ? 'prueba' : 'activa'
}

const ESTADO_VISIBLE: Record<Exclude<Situacion, 'sin-plan'>, string> = {
  prueba: T.ESTADO_PRUEBA, activa: T.ESTADO_ACTIVA, vencida: T.ESTADO_VENCIDA, cancelada: T.ESTADO_CANCELADA,
}

/** Pide la suscripción y la traduce a lo que el bloque necesita. Un 404 es «no tiene ficha de prestador». */
async function pedir(): Promise<Carga> {
  try {
    return { tipo: 'listo', s: await miSuscripcion() }
  } catch (e) {
    return e instanceof ErrorApi && e.estado === 404 ? { tipo: 'sin-perfil' } : { tipo: 'error' }
  }
}

/**
 * JQ-26. «Tu plan» en Mi cuenta: nombre, estado y vencimiento desde GET /api/mi/suscripcion, y el
 * camino a /planes. Solo lee: no cambia nada de la suscripción. Lo muestra Mi cuenta SOLO a quien
 * ofrece servicios; si aun así la API dice 404 (cuenta sin ficha de prestador), el bloque no aparece:
 * mandarla a /planes sin ficha sería un callejón.
 */
export function TuPlan() {
  const [carga, setCarga] = useState<Carga>({ tipo: 'cargando' })

  useEffect(() => {
    let vigente = true
    void pedir().then((c) => { if (vigente) setCarga(c) })
    return () => { vigente = false }
  }, [])

  function reintentar() {
    setCarga({ tipo: 'cargando' })
    void pedir().then(setCarga)
  }

  if (carga.tipo === 'sin-perfil') return null

  return (
    <section className="bloque cuenta-bloque" aria-labelledby="plan-titulo" aria-busy={carga.tipo === 'cargando'}>
      <h2 id="plan-titulo">{T.PLAN_TITULO}</h2>
      {carga.tipo === 'cargando' && <p className="bloque-texto bloque-vacio">{T.PLAN_CARGANDO}</p>}
      {carga.tipo === 'error' && (
        <>
          <p className="bloque-texto" role="alert">{T.ERROR_PLAN}</p>
          <button type="button" className="boton boton--chico cuenta-accion" onClick={reintentar}>
            {T.REINTENTAR_PLAN}
          </button>
        </>
      )}
      {carga.tipo === 'listo' && <Detalle s={carga.s} />}
    </section>
  )
}

function Detalle({ s }: { s: Suscripcion }) {
  const situacion = situacionDe(s)

  if (situacion === 'sin-plan') {
    return (
      <>
        <p className="bloque-texto">{T.SIN_PLAN}</p>
        <Link className="boton boton--tinta boton--chico cuenta-accion" to="/planes">{T.ENLACE_ELEGIR_PLAN}</Link>
      </>
    )
  }

  const fecha = fechaLarga(s.vigenteHasta)
  const caido = situacion === 'vencida' || situacion === 'cancelada'

  return (
    <>
      <dl className="datos-cuenta">
        <dt>{T.ETIQUETA_PLAN}</dt><dd>{s.plan}</dd>
        <dt>{T.ETIQUETA_ESTADO}</dt>
        <dd><span className={`estado-plan estado-plan--${situacion}`}>{ESTADO_VISIBLE[situacion]}</span></dd>
        {fecha && <><dt>{situacion === 'vencida' ? T.ETIQUETA_VENCIO : T.ETIQUETA_VENCE}</dt><dd>{fecha}</dd></>}
      </dl>
      {caido && (
        <p className="bloque-texto aviso-plan">{situacion === 'cancelada' ? T.PLAN_CANCELADO : T.PLAN_VENCIDO}</p>
      )}
      <Link className={`boton boton--chico cuenta-accion${caido ? ' boton--tinta' : ''}`} to="/planes">
        {caido ? T.ENLACE_RENOVAR_PLAN : T.ENLACE_CAMBIAR_PLAN}
      </Link>
    </>
  )
}
