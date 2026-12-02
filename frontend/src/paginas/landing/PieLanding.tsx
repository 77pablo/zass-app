import { Link } from 'react-router-dom'
import { IconoRemix } from '../../marco/Icono'
import { Logotipo } from './CabeceraLanding'

/** Anclas dentro de la pagina y, para «Precio», la pagina de planes (las cifras viven ahi). */
const SECCIONES = [
  { a: '#como-funciona', texto: 'Cómo funciona' },
  { a: '#servicios', texto: 'Servicios' },
  { a: '#perfil', texto: 'Tu perfil' },
  { a: '#tarjeta', texto: 'Tarjeta NFC' },
  { a: '/planes', texto: 'Precio' },
  { a: '#preguntas', texto: 'Preguntas' },
] as const

export function PieLanding() {
  return (
    <footer className="landing-pie">
      <div className="landing-pie-brillo" aria-hidden="true" />
      <div className="landing-pie-columnas">
        <div>
          <a href="#inicio" aria-label="ZASS! — ir al inicio" className="landing-cabecera-marca">
            <Logotipo className="landing-logo--cabecera" />
          </a>
          <p className="landing-pie-lema">Perfiles profesionales para trabajadores independientes de Chile. Comenzamos en La Araucanía.</p>
          <div className="landing-pie-redes">
            <a href="https://zass.cl/"><IconoRemix nombre="global-line" /> zass.cl</a>
            <a href="https://www.instagram.com/zass.cl/" target="_blank" rel="noopener noreferrer"><IconoRemix nombre="instagram-line" /> Instagram</a>
          </div>
        </div>
        <nav aria-label="Secciones del sitio">
          <p className="landing-pie-rotulo">Secciones</p>
          <ul>
            {SECCIONES.map((s) => (
              <li key={s.a}>{s.a.startsWith('/') ? <Link to={s.a}>{s.texto}</Link> : <a href={s.a}>{s.texto}</a>}</li>
            ))}
          </ul>
        </nav>
        <nav aria-label="Cuenta">
          <p className="landing-pie-rotulo">Cuenta</p>
          <ul>
            <li><Link to="/ofrecer-servicios">Crear mi perfil</Link></li>
            <li><Link to="/entrar">Entrar</Link></li>
          </ul>
        </nav>
        <nav aria-label="Legal">
          <p className="landing-pie-rotulo">Legal</p>
          <ul>
            <li><Link to="/terminos">Términos</Link></li>
            <li><Link to="/privacidad">Privacidad</Link></li>
          </ul>
        </nav>
      </div>
      <div className="landing-pie-base">
        <div>
          <p>© 2026 ZASS! · zass.cl</p>
          <p>Hecho en Chile <span aria-hidden="true" /> Temuco, La Araucanía</p>
        </div>
      </div>
    </footer>
  )
}
