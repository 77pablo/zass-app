import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { IconoRemix } from '../../marco/Icono'
import { Plano } from './Planos'

/**
 * Preguntas frecuentes de la fase 1. Fuera del diseno original: la de las herramientas (Workspace no
 * se porta) y la de cancelar la suscripcion (zona de suscripciones). Sin cifras de precio ni de cupos:
 * esas respuestas mandan a /planes.
 */
const PREGUNTAS: { pregunta: string; respuesta: ReactNode }[] = [
  {
    pregunta: '¿Qué es ZASS!?',
    respuesta: 'Una plataforma web diseñada para que trabajadores independientes tengan un perfil profesional y puedan conectarse con clientes de su ciudad.',
  },
  {
    pregunta: '¿Cuánto cuesta?',
    respuesta: <>El precio y las condiciones del Plan Fundador están en <Link to="/planes" className="landing-enlace">Planes</Link>.</>,
  },
  {
    pregunta: '¿Necesito comprar la tarjeta NFC?',
    respuesta: 'No. La tarjeta es opcional y se vende por separado.',
  },
  {
    pregunta: '¿Quién puede acceder al Plan Fundador?',
    respuesta: <>Trabajadores independientes de La Araucanía. Los cupos disponibles están en <Link to="/planes" className="landing-enlace">Planes</Link>.</>,
  },
  {
    pregunta: '¿Cuándo podrán encontrarme los clientes?',
    respuesta: 'Muy pronto en ZASS! Actualmente estamos incorporando trabajadores fundadores.',
  },
  {
    pregunta: '¿Puedo registrarme si soy de otra región?',
    respuesta: 'ZASS! está pensada para todo Chile. Las condiciones de incorporación de otras regiones están pendientes de confirmación.',
  },
  {
    pregunta: '¿Qué significa tener un perfil verificado?',
    respuesta: 'La verificación de perfiles llegará muy pronto a ZASS!',
  },
]

export function PreguntasFrecuentes() {
  return (
    <section id="preguntas" aria-labelledby="landing-preguntas-titulo" className="landing-seccion">
      <Plano motivo="preguntas" lado="derecha" altura="centro" />

      <div className="landing-contenedor landing-faq">
        <div>
          <p className="landing-antetitulo"><span aria-hidden="true" />Preguntas frecuentes</p>
          <h2 id="landing-preguntas-titulo" className="landing-titulo">Lo que necesitas<br className="landing-salto-sm" /> saber antes</h2>
          <p className="landing-bajada">Si algo está pendiente de confirmación, lo decimos tal cual.</p>
          <div className="landing-faq-otra">
            <p>¿Tienes otra duda? Escríbenos por Instagram y la respondemos cuando esté confirmada.</p>
            <a href="https://www.instagram.com/zass.cl/" target="_blank" rel="noopener noreferrer" className="landing-enlace-flecha">
              <IconoRemix nombre="instagram-line" /> @zass.cl
            </a>
          </div>
        </div>

        <div className="landing-faq-lista">
          {PREGUNTAS.map((p, i) => (
            <details key={p.pregunta} open={i === 0}>
              <summary>
                <h3>{p.pregunta}</h3>
                <span className="landing-faq-mas" aria-hidden="true"><IconoRemix nombre="add-line" /></span>
              </summary>
              <p>{p.respuesta}</p>
            </details>
          ))}
        </div>
      </div>
    </section>
  )
}
