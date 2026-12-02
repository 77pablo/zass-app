import { useEffect, useState, type CSSProperties } from 'react'
import { Link } from 'react-router-dom'
import { IconoRemix } from '../../marco/Icono'
import logotipo from '../../assets/landing/logotipo-zass.png'

/** Las secciones de la fase 1 que van en la barra. Sin «Más»: lo que escondia era Pulse y Workspace. */
const SECCIONES = [
  { ancla: '#como-funciona', texto: 'Cómo funciona' },
  { ancla: '#servicios', texto: 'Servicios' },
  { ancla: '#perfil', texto: 'Tu perfil' },
  { ancla: '#tarjeta', texto: 'Tarjeta' },
] as const

/**
 * La seccion que se esta leyendo, para subrayarla en la barra. Cuenta la que cruza la franja del
 * medio de la pantalla. Sin IntersectionObserver no se subraya ninguna.
 */
function useSeccionActiva(): string | null {
  const [activa, setActiva] = useState<string | null>(null)
  useEffect(() => {
    if (typeof IntersectionObserver === 'undefined') return
    const observador = new IntersectionObserver(
      (entradas) => {
        for (const e of entradas) {
          if (e.isIntersecting) setActiva(`#${e.target.id}`)
          else setActiva((a) => (a === `#${e.target.id}` ? null : a))
        }
      },
      { rootMargin: '-45% 0px -50% 0px' },
    )
    for (const s of SECCIONES) {
      const el = document.querySelector(s.ancla)
      if (el) observador.observe(el)
    }
    return () => observador.disconnect()
  }, [])
  return activa
}

export function Logotipo({ className }: { className: string }) {
  return (
    <span className={`landing-logo ${className}`}>
      <img src={logotipo} alt="ZASS!" draggable={false} width={1200} height={430} />
    </span>
  )
}

/**
 * La barra fija de la portada nueva. «Crear mi perfil» lleva a /ofrecer-servicios: esa pagina ya
 * resuelve los tres casos (sin cuenta, con cuenta de cliente y ya prestador).
 */
export function CabeceraLanding() {
  const [abierto, setAbierto] = useState(false)
  const activa = useSeccionActiva()

  // Escape cierra el menu del celular, como cualquier panel que se abre encima.
  useEffect(() => {
    if (!abierto) return
    const alTeclear = (e: KeyboardEvent) => { if (e.key === 'Escape') setAbierto(false) }
    window.addEventListener('keydown', alTeclear)
    return () => window.removeEventListener('keydown', alTeclear)
  }, [abierto])

  return (
    <header className="landing-cabecera landing-vidrio">
      <div className="landing-cabecera-fila">
        <a href="#inicio" aria-label="ZASS! — ir al inicio" className="landing-cabecera-marca">
          <Logotipo className="landing-logo--cabecera" />
        </a>
        <nav aria-label="Principal" className="landing-nav">
          <ul>
            {SECCIONES.map((s) => (
              <li key={s.ancla}>
                <a href={s.ancla} aria-current={activa === s.ancla ? 'location' : undefined}>{s.texto}</a>
              </li>
            ))}
          </ul>
        </nav>
        <div className="landing-cabecera-acciones">
          <Link to="/entrar" className="landing-entrar">Entrar</Link>
          <Link to="/ofrecer-servicios" className="landing-boton landing-boton--chico">
            <span className="landing-solo-movil">Crear perfil</span>
            <span className="landing-sin-movil">Crear mi perfil</span>
          </Link>
          <button
            type="button" className="landing-hamburguesa" aria-label={abierto ? 'Cerrar menú' : 'Abrir menú'}
            aria-expanded={abierto} aria-controls="landing-menu-movil" onClick={() => setAbierto((a) => !a)}
          >
            <IconoRemix nombre={abierto ? 'close-line' : 'menu-line'} />
          </button>
        </div>
      </div>
      {abierto && (
        <nav id="landing-menu-movil" aria-label="Menú" className="landing-menu-movil">
          <ul>
            {SECCIONES.map((s, i) => (
              <li key={s.ancla} className="landing-menu-item" style={{ '--d': `${i * 40}ms` } as CSSProperties}>
                <a href={s.ancla} onClick={() => setAbierto(false)}>{s.texto}</a>
              </li>
            ))}
            <li className="landing-menu-item" style={{ '--d': `${SECCIONES.length * 40}ms` } as CSSProperties}>
              <Link to="/entrar">Entrar</Link>
            </li>
          </ul>
        </nav>
      )}
      <div className="landing-progreso" aria-hidden="true"><div /></div>
    </header>
  )
}
