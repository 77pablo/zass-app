import { useRef, type CSSProperties, type PointerEvent } from 'react'
import { Link } from 'react-router-dom'
import { IconoRemix, type NombreDeIconoRemix } from '../../marco/Icono'
import isotipo from '../../assets/landing/isotipo-zass.png'
import { Logotipo } from './CabeceraLanding'
import { MapaAraucania } from './MapaAraucania'

/** El dibujo del QR de la tarjeta: 13 x 13, decorativo (no se puede escanear, y no lo pretende). */
const QR = [
  '1111111010111', '1000001001001', '1011101011101', '1011101000101', '1011101011001',
  '1000001010111', '1111111010101', '0000000011000', '1101011100111', '0110100101010',
  '1011011010011', '0100110011101', '1110101101011',
].join('')

const TRABAJOS: { icono: NombreDeIconoRemix; texto: string }[] = [
  { icono: 'flashlight-line', texto: 'Tablero' },
  { icono: 'lightbulb-flash-line', texto: 'Iluminación' },
  { icono: 'plug-line', texto: 'Enchufes' },
]

const OFICIOS: NombreDeIconoRemix[] = ['hammer-line', 'paint-brush-line', 'drop-line', 'flashlight-line']

/** Retraso de una animacion de entrada, en la variable que leen las clases landing-entra-*. */
const retraso = (ms: number) => ({ '--d': `${ms}ms` }) as CSSProperties

export function Hero() {
  const escena = useRef<HTMLDivElement>(null)

  // La escena se inclina apenas siguiendo el puntero (solo con mouse; el CSS lo apaga con «reducir movimiento»).
  const alMover = (e: PointerEvent<HTMLDivElement>) => {
    const el = escena.current
    if (!el || e.pointerType !== 'mouse') return
    const r = el.getBoundingClientRect()
    el.style.setProperty('--mx', (((e.clientX - r.left) / r.width) * 2 - 1).toFixed(3))
    el.style.setProperty('--my', (((e.clientY - r.top) / r.height) * 2 - 1).toFixed(3))
  }

  return (
    <section id="inicio" aria-labelledby="landing-hero-titulo" className="landing-hero">
      <div className="landing-hero-fondo" aria-hidden="true">
        <div className="landing-brillo landing-brillo--azul" />
        <div className="landing-brillo landing-brillo--amarillo" />
        <div className="landing-grilla-tecnica" />
      </div>

      <div className="landing-hero-contenedor">
        <div>
          <p className="landing-etiqueta landing-entra" style={retraso(0)}>
            <span className="landing-punto" /> Incorporando trabajadores fundadores
          </p>
          <h1 id="landing-hero-titulo" className="landing-hero-titulo">
            <span className="landing-linea"><span style={retraso(60)}>Tu trabajo</span></span>
            <span className="landing-linea"><span style={retraso(140)}>merece una</span></span>
            <span className="landing-linea">
              <span style={retraso(220)}>página <span className="landing-acento">propia</span></span>
            </span>
          </h1>
          <p className="landing-hero-bajada landing-entra" style={retraso(320)}>
            Crea tu perfil profesional, muestra tus trabajos y prepárate para conectar con clientes de tu ciudad.
          </p>
          <p className="landing-hero-plan landing-entra" style={retraso(400)}>
            <span className="landing-hero-plan-icono"><IconoRemix nombre="gift-line" /></span>
            <span>
              Plan Fundador para trabajadores de La Araucanía.{' '}
              <Link to="/planes" className="landing-enlace">Ver planes</Link>
            </span>
          </p>
          <div className="landing-hero-acciones landing-entra" style={retraso(480)}>
            <Link to="/ofrecer-servicios" className="landing-boton landing-boton--grande">
              Crear mi perfil <IconoRemix nombre="arrow-right-line" className="landing-flecha" />
            </Link>
            <a href="#perfil" className="landing-boton-texto">
              <IconoRemix nombre="smartphone-line" className="landing-acento" /> Ver un perfil de ejemplo
            </a>
          </div>
        </div>

        <div className="landing-hero-escenario landing-entra-escena" style={retraso(200)} ref={escena} onPointerMove={alMover}>
          <div className="landing-hero-escena">
            <svg className="landing-capa landing-hero-guias" aria-hidden="true" style={{ '--depth': -6 } as CSSProperties}>
              <line x1="8%" y1="94%" x2="92%" y2="94%" stroke="oklch(var(--foreground-700) / 0.35)" strokeDasharray="2 6" />
              <line x1="96%" y1="6%" x2="96%" y2="86%" stroke="oklch(var(--foreground-700) / 0.35)" strokeDasharray="2 6" />
              <circle cx="60%" cy="44%" r="150" fill="none" stroke="oklch(var(--primary-500) / 0.12)" />
              <circle cx="60%" cy="44%" r="230" fill="none" stroke="oklch(var(--accent-300) / 0.1)" />
            </svg>

            <div className="landing-capa landing-hero-telefono" style={{ '--depth': 14 } as CSSProperties} aria-hidden="true">
              <div className="landing-telefono-giro">
                <div className="landing-telefono">
                  <div className="landing-sombra landing-sombra--telefono" />
                  <div className="landing-metal landing-telefono-marco">
                    <div className="landing-telefono-pantalla">
                      <div className="landing-telefono-isla" />
                      <div className="landing-telefono-contenido">
                        <div className="landing-fila-entre">
                          <span className="landing-pildora landing-pildora--mini">Ejemplo</span>
                          <img src={isotipo} alt="" width={20} height={20} />
                        </div>
                        <div className="landing-telefono-quien">
                          <div className="landing-telefono-avatar"><IconoRemix nombre="tools-line" /></div>
                          <div>
                            <p className="landing-telefono-nombre">Rodrigo M.</p>
                            <p className="landing-telefono-oficio">Electricista · Temuco</p>
                          </div>
                        </div>
                        <p className="landing-telefono-experiencia">
                          <IconoRemix nombre="medal-line" className="landing-acento" /> 12 años de experiencia
                        </p>
                        <div className="landing-telefono-etiquetas">
                          <span>Tableros</span><span>Iluminación LED</span><span>Certificación SEC</span>
                        </div>
                        <p className="landing-telefono-rotulo">Trabajos</p>
                        <div className="landing-telefono-trabajos">
                          {TRABAJOS.map((t) => (
                            <div key={t.texto}>
                              <IconoRemix nombre={t.icono} className="landing-acento" />
                              <span>{t.texto}</span>
                            </div>
                          ))}
                        </div>
                        <div className="landing-telefono-zona">
                          <p>Zona de atención</p>
                          <p>Temuco · Padre Las Casas</p>
                        </div>
                        <div className="landing-telefono-botones">
                          <span className="landing-telefono-contactar"><IconoRemix nombre="whatsapp-line" />Contactar</span>
                          <span className="landing-telefono-compartir"><IconoRemix nombre="share-line" />Compartir</span>
                        </div>
                      </div>
                    </div>
                  </div>
                </div>
              </div>
            </div>

            <div className="landing-capa landing-hero-tarjeta" style={{ '--depth': 26 } as CSSProperties} aria-hidden="true">
              <div className="landing-flota">
                <div className="landing-tarjeta-giro">
                  <div className="landing-sombra landing-sombra--tarjeta" />
                  <div className="landing-metal landing-tarjeta">
                    <div className="landing-fila-entre">
                      <Logotipo className="landing-logo--tarjeta" />
                      <svg viewBox="0 0 24 24" className="landing-ondas" aria-hidden="true">
                        <path d="M8 6a8 8 0 0 1 0 12" className="landing-onda-a" />
                        <path d="M12 3a12 12 0 0 1 0 18" className="landing-onda-b" />
                        <path d="M16 1a15 15 0 0 1 0 22" className="landing-onda-c" />
                      </svg>
                    </div>
                    <div className="landing-fila-entre landing-fila-entre--abajo">
                      <div>
                        <p className="landing-tarjeta-rotulo">Demostración</p>
                        <p className="landing-tarjeta-accion">Acerca · Escanea</p>
                      </div>
                      <div className="landing-qr">
                        {[...QR].map((c, i) => <span key={i} className={c === '1' ? 'landing-qr-lleno' : undefined} />)}
                      </div>
                    </div>
                  </div>
                </div>
              </div>
            </div>

            <div className="landing-capa landing-vidrio landing-hero-compartido" style={{ '--depth': 20 } as CSSProperties} aria-hidden="true">
              <p>Perfil compartido</p>
              <p><span className="landing-punto" /> NFC · QR · enlace</p>
            </div>

            <div className="landing-capa landing-vidrio landing-hero-oficios" style={{ '--depth': 10 } as CSSProperties} aria-hidden="true">
              {OFICIOS.map((o) => <span key={o}><IconoRemix nombre={o} /></span>)}
            </div>
          </div>

          <MapaAraucania className="landing-hero-mapa landing-capa" style={{ '--depth': 6 } as CSSProperties} />
        </div>
      </div>
    </section>
  )
}
