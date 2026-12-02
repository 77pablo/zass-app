import { useEffect, useState, type CSSProperties } from 'react'
import { IconoRemix, type NombreDeIconoRemix } from '../../marco/Icono'
import isotipo from '../../assets/landing/isotipo-zass.png'
import { Logotipo } from './CabeceraLanding'
import { Plano } from './Planos'

type Modo = 'nfc' | 'qr'

/** Los 7 pasos. Los nombres vienen del diseno; en modo QR el quinto cambia (propuesta nueva). */
const PASOS = ['En reposo', 'Aparece la tarjeta', 'Giro de la tarjeta', 'Acercamiento del celular', 'Ondas NFC', 'Lectura', 'Perfil abierto']
const pasoDe = (i: number, modo: Modo) => (i === 4 && modo === 'qr' ? 'Escaneo del código QR' : PASOS[i])

/**
 * Donde esta cada pieza en cada paso. El diseno original solo traia el primero (el reposo); el resto
 * lo calculaba su JavaScript, que no vino con el HTML, y aqui se reconstruye siguiendo los nombres.
 */
const TARJETA = [
  'translate(-50%, -50%) rotateY(-6deg) rotateX(18deg) rotate(-8deg)',
  'translate(-50%, -54%) rotateY(-2deg) rotateX(8deg) rotate(-4deg)',
  'translate(-50%, -54%) rotateY(-22deg) rotateX(10deg) rotate(-2deg)',
  'translate(-56%, -54%) rotateY(-14deg) rotateX(8deg) rotate(-4deg)',
]
const CELULAR = ['translate(74px, 56px) rotate(12deg)', 'translate(74px, 56px) rotate(12deg)', 'translate(60px, 40px) rotate(10deg)', 'translate(-28px, -36px) rotate(-6deg)']
const ultimo = <T,>(lista: T[], i: number) => lista[Math.min(i, lista.length - 1)]

const QR = [
  '1111111010111', '1000001001001', '1011101011101', '1011101000101', '1011101011001',
  '1000001010111', '1111111010101', '0000000011000', '1101011100111', '0110100101010',
  '1011011010011', '0100110011101', '1110101101011',
].join('')

const PUNTOS: { icono: NombreDeIconoRemix; texto: string }[] = [
  { icono: 'wifi-line', texto: 'Acercas la tarjeta y se abre tu perfil.' },
  { icono: 'qr-scan-2-line', texto: 'También puedes escanear el código QR.' },
  { icono: 'share-forward-line', texto: 'Comparte el mismo enlace desde cualquier lugar.' },
]

const sinMovimiento = () => typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches

export function TarjetaNfc() {
  const [paso, setPaso] = useState(0)
  const [modo, setModo] = useState<Modo>('nfc')
  const [corriendo, setCorriendo] = useState(false)

  // La demostracion avanza sola un paso cada 1,1 s hasta el final. Con «reducir movimiento» salta al final.
  const avanzando = corriendo && paso < PASOS.length - 1
  useEffect(() => {
    if (!avanzando) return
    const t = window.setTimeout(() => setPaso((p) => p + 1), 1100)
    return () => window.clearTimeout(t)
  }, [avanzando, paso])

  const reproducir = () => {
    if (sinMovimiento()) { setPaso(PASOS.length - 1); return }
    setPaso(0)
    setCorriendo(true)
  }
  const irA = (i: number) => { setCorriendo(false); setPaso(i) }

  const ondas = paso >= 4
  const leyendo = paso >= 5
  const abierto = paso >= 6

  return (
    <section id="tarjeta" aria-labelledby="landing-tarjeta-titulo" className="landing-seccion">
      <Plano motivo="tarjeta" lado="derecha" altura="arriba" />

      <div className="landing-contenedor landing-nfc">
        <div>
          <p className="landing-antetitulo"><span aria-hidden="true" />Tarjeta NFC/QR</p>
          <h2 id="landing-tarjeta-titulo" className="landing-titulo landing-titulo--nfc">Comparte tu trabajo<br /> con un toque</h2>
          <p className="landing-bajada">
            Acerca la tarjeta a un celular y tu perfil se abre al instante.{' '}
            <strong>Sin necesidad de instalar una aplicación para abrir tu perfil.</strong>
          </p>
          <ul className="landing-nfc-puntos">
            {PUNTOS.map((p) => (
              <li key={p.texto}><span><IconoRemix nombre={p.icono} /></span><p>{p.texto}</p></li>
            ))}
          </ul>
          <div className="landing-nfc-controles">
            <button type="button" className="landing-boton landing-boton--medio landing-boton--auto" onClick={reproducir}>
              <IconoRemix nombre="play-fill" /> Ver demostración
            </button>
            <div className="landing-nfc-modo" role="group" aria-label="Modo de demostración">
              {(['nfc', 'qr'] as const).map((m) => (
                <button key={m} type="button" aria-pressed={modo === m} onClick={() => setModo(m)}>{m.toUpperCase()}</button>
              ))}
            </div>
          </div>
          <div className="landing-nfc-pasos" role="group" aria-label="Pasos de la demostración">
            {PASOS.map((_, i) => (
              <button
                key={i} type="button" aria-pressed={paso === i}
                aria-label={`Paso ${i + 1} de ${PASOS.length}: ${pasoDe(i, modo).toLowerCase()}`} onClick={() => irA(i)}
              >
                <span className={i <= paso ? 'landing-nfc-paso-hecho' : undefined} />
              </button>
            ))}
          </div>
          <div className="landing-nfc-nota">
            <p>Tarjeta NFC/QR opcional · se vende aparte</p>
            <p>No es necesario comprar la tarjeta para tener un perfil ZASS! La demostración no simula lecturas reales ni compras.</p>
          </div>
        </div>

        <div className="landing-nfc-escena" aria-hidden="true">
          <div className="landing-nfc-grilla landing-grilla-tecnica" />
          <div className="landing-nfc-arriba">
            <p>Secuencia demostrativa</p>
            <p className="landing-nfc-estado">
              <span className={paso > 0 ? 'landing-nfc-estado-activo' : undefined} /> {pasoDe(paso, modo)}
            </p>
          </div>

          <div className="landing-nfc-tarjeta" style={{ transform: ultimo(TARJETA, paso) }}>
            <div className="landing-metal landing-nfc-tarjeta-cara">
              <div className="landing-nfc-reflejo" />
              <div className="landing-fila-entre landing-fila-entre--arriba">
                <Logotipo className="landing-logo--tarjeta" />
                <IconoRemix nombre="wifi-line" className="landing-acento landing-nfc-wifi" />
              </div>
              <div className="landing-nfc-chip"><span /></div>
              <div className="landing-nfc-tarjeta-pie">
                <p>Perfil profesional</p>
                <p>ZASS!</p>
              </div>
              <div className="landing-qr landing-qr--nfc">
                {[...QR].map((c, i) => <span key={i} className={c === '1' ? 'landing-qr-lleno' : undefined} />)}
              </div>
            </div>
            <div className="landing-sombra landing-sombra--nfc" />
          </div>

          <div className={`landing-nfc-ondas${ondas ? ' landing-nfc-ondas--activas' : ''}`}>
            {[34, 60, 86].map((d, i) => (
              <span key={d} style={{ width: d, height: d, '--i': i } as CSSProperties} />
            ))}
          </div>

          <div className="landing-nfc-celular" style={{ transform: ultimo(CELULAR, paso) }}>
            <div className="landing-metal landing-nfc-celular-marco">
              <div className="landing-nfc-celular-pantalla">
                <div className="landing-nfc-celular-isla" />
                <div className="landing-nfc-celular-sitio">
                  <img src={isotipo} alt="" width={16} height={16} />
                  <p>zass.cl</p>
                </div>
                <div className="landing-nfc-celular-perfil">
                  <p>Perfil</p>
                  <p>Electricista · Ejemplo</p>
                  <div className="landing-nfc-celular-trabajos">
                    {[0, 1, 2, 3].map((i) => <span key={i}><IconoRemix nombre="flashlight-line" className="landing-acento" /></span>)}
                  </div>
                </div>
                <div className={`landing-nfc-celular-contactar${abierto ? ' landing-nfc-celular-contactar--listo' : ''}`}>Contactar</div>
              </div>
            </div>
          </div>

          <div className={`landing-nfc-lectura${leyendo ? ' landing-nfc-lectura--visible' : ''}`}>
            <p>Lectura</p>
            <p>{modo === 'nfc' ? 'NFC' : 'QR'} · Demostración</p>
            <p>Se abre el perfil profesional en el navegador.</p>
            <div><span style={{ width: leyendo ? '100%' : 0 }} /></div>
          </div>

          <div className={`landing-nfc-abierto${abierto ? ' landing-nfc-abierto--visible' : ''}`}>
            <IconoRemix nombre="check-line" className="landing-acento" />
            <span>Perfil abierto</span>
          </div>

          <p className="landing-nfc-aviso">Secuencia simulada · no realiza lecturas NFC reales</p>
        </div>
      </div>
    </section>
  )
}
