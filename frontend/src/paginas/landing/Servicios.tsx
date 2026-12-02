import { Link } from 'react-router-dom'
import { Aparece } from '../../marco/Aparece'
import { IconoRemix } from '../../marco/Icono'
import { OFICIOS } from './oficios'
import { Plano } from './Planos'

/**
 * Los oficios que podran estar en ZASS! Las tarjetas son informativas: en el diseno original cada
 * una abria un dialogo y habia filtros por categoria, pero ni el contenido del dialogo ni que oficio
 * va en que categoria venian en el HTML, y no se inventan (queda pendiente de decidir).
 */
export function Servicios() {
  return (
    <section id="servicios" aria-labelledby="landing-servicios-titulo" className="landing-seccion">
      <Plano motivo="canerias" lado="izquierda" altura="arriba" />
      <Plano motivo="cableado" lado="derecha" altura="abajo" />

      <div className="landing-contenedor">
        <p className="landing-antetitulo"><span aria-hidden="true" />Servicios y categorías</p>
        <h2 id="landing-servicios-titulo" className="landing-titulo">
          Todo tipo de servicios,<br className="landing-salto-sm" /> en un solo lugar
        </h2>
        <p className="landing-bajada">Conoce los oficios y servicios que podrán formar parte de ZASS!</p>

        <ul className="landing-oficios">
          {OFICIOS.map((o, i) => (
            <li key={o.nombre} className="landing-oficio">
              <span className="landing-oficio-numero" aria-hidden="true">{String(i + 1).padStart(2, '0')}</span>
              <span className="landing-oficio-icono" aria-hidden="true">
                <span className="landing-oficio-esquina landing-oficio-esquina--a" />
                <span className="landing-oficio-esquina landing-oficio-esquina--b" />
                <svg
                  viewBox="0 0 40 40" fill="none" stroke="currentColor" strokeWidth="1.6"
                  strokeLinecap="round" strokeLinejoin="round"
                >
                  {o.icono}
                </svg>
              </span>
              <h3>{o.nombre}</h3>
              <p>{o.descripcion}</p>
              <span className="landing-oficio-linea" aria-hidden="true" />
            </li>
          ))}
        </ul>

        <Aparece className="landing-cierre-envoltura">
          <div className="landing-cierre">
            <div>
              <p className="landing-cierre-titulo">¿Ofreces alguno de estos servicios?</p>
              <p className="landing-cierre-texto">
                Postula al Plan Fundador para trabajadores de La Araucanía.{' '}
                <Link to="/planes" className="landing-enlace">Ver planes</Link>
              </p>
            </div>
            <Link to="/ofrecer-servicios" className="landing-boton landing-boton--medio">
              Crear mi perfil <IconoRemix nombre="arrow-right-line" className="landing-flecha" />
            </Link>
          </div>
        </Aparece>
      </div>
    </section>
  )
}
