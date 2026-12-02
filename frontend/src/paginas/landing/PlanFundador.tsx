import { Link } from 'react-router-dom'
import { Aparece } from '../../marco/Aparece'
import { IconoRemix } from '../../marco/Icono'
import { Magnetico } from './Magnetico'
import { Plano } from './Planos'

const COMUNAS = ['Angol', 'Lautaro', 'Temuco', 'Padre Las Casas', 'Villarrica', 'Pucón']

const INCLUYE = [
  'Perfil profesional digital',
  'Presentación de servicios',
  'Zona de atención',
  'Espacio para mostrar trabajos',
  'Información de contacto',
]

/**
 * El Plan Fundador, SIN cifras (ni precio, ni meses gratis, ni cupos): esas condiciones viven en
 * /planes, que las lee del servidor. Esta seccion solo invita a verlas. Tampoco repite las frases del
 * diseno sobre el precio («congelado mientras sigas suscrito», «no hay planes adicionales»): no
 * coinciden con lo que dice /planes.
 */
export function PlanFundador() {
  return (
    <section id="precio" aria-labelledby="landing-precio-titulo" className="landing-seccion">
      <Plano motivo="precio" lado="izquierda" altura="abajo" />

      <div className="landing-contenedor landing-fundador">
        <div>
          <p className="landing-antetitulo"><span aria-hidden="true" />Fundadores</p>
          <h2 id="landing-precio-titulo" className="landing-titulo">Sé parte de los<br /> primeros en ZASS!</h2>
          <p className="landing-fundador-cupos">
            <IconoRemix nombre="user-add-line" /> Cupos de fundador en La Araucanía
          </p>
          <p className="landing-fundador-rotulo">Comunas iniciales</p>
          <ul className="landing-fundador-comunas">
            {COMUNAS.map((c) => (
              <li key={c}><IconoRemix nombre="map-pin-line" className="landing-acento" /> {c}</li>
            ))}
          </ul>
          <p className="landing-fundador-condiciones">
            El precio y las condiciones del Plan Fundador están en{' '}
            <Link to="/planes" className="landing-enlace">Planes</Link>.
          </p>
        </div>

        <Aparece>
          <div className="landing-plan">
            <div className="landing-plan-brillo" aria-hidden="true" />
            <div className="landing-plan-puntos" aria-hidden="true" />
            <div className="landing-plan-contenido">
              <div className="landing-fila-entre landing-fila-entre--arriba">
                <h3>Plan Fundador</h3>
                <span className="landing-plan-insignia"><IconoRemix nombre="vip-crown-line" /> Fundador</span>
              </div>
              <Link to="/planes" className="landing-plan-precio">
                Ver precio y condiciones <IconoRemix nombre="arrow-right-line" />
              </Link>
              <ul className="landing-plan-incluye">
                {INCLUYE.map((i) => (
                  <li key={i}><span><IconoRemix nombre="check-line" /></span>{i}</li>
                ))}
                <li>
                  <span><IconoRemix nombre="time-line" /></span>
                  Reseñas y búsqueda por cercanía<em>Muy pronto</em>
                </li>
              </ul>
              <Magnetico className="landing-plan-magnetico">
                <Link to="/ofrecer-servicios" className="landing-boton landing-plan-boton">
                  Crear mi perfil <IconoRemix nombre="arrow-right-line" className="landing-flecha" />
                </Link>
              </Magnetico>
              <p className="landing-plan-nota">La tarjeta NFC/QR es opcional y se vende por separado.</p>
            </div>
          </div>
        </Aparece>
      </div>
    </section>
  )
}
