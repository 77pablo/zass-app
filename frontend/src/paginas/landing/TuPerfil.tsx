import { useRef, useState, type KeyboardEvent } from 'react'
import { IconoRemix, type NombreDeIconoRemix } from '../../marco/Icono'
import isotipo from '../../assets/landing/isotipo-zass.png'
import { Plano } from './Planos'

/**
 * Las partes del perfil, con su punto sobre la demostracion. La explicacion de 01 viene del diseno;
 * las de 02 a 05 no venian en el HTML (las armaba el JavaScript de Readdy) y son propuestas nuevas.
 */
const PARTES = [
  { titulo: 'Nombre y oficio', x: '20%', y: '12%', texto: 'Tu nombre, tu oficio principal y una foto o iniciales. Es lo primero que ve un cliente.' },
  { titulo: 'Sello de verificación', x: '80%', y: '12%', texto: 'Un sello para los perfiles revisados por ZASS! Muy pronto.' },
  { titulo: 'Servicios y trabajos', x: '50%', y: '52%', texto: 'Lo que ofreces y los trabajos que ya hiciste, para que el cliente vea la calidad de tu trabajo.' },
  { titulo: 'Zona de atención', x: '22%', y: '90%', texto: 'Las comunas donde atiendes, para que el cliente sepa si llegas hasta donde está.' },
  { titulo: 'Contacto', x: '80%', y: '84%', texto: 'Un botón para que el cliente te contacte directamente cuando ZASS! abra a clientes.' },
] as const

const PESTANAS = [
  { id: 'informacion', texto: 'Información' },
  { id: 'servicios', texto: 'Servicios' },
  { id: 'trabajos', texto: 'Trabajos' },
  { id: 'resenas', texto: 'Reseñas' },
] as const

type Pestana = (typeof PESTANAS)[number]['id']

const ESPECIALIDADES = ['Tableros', 'Iluminación LED', 'Enchufes y circuitos']
const TRABAJOS: { icono: NombreDeIconoRemix; texto: string }[] = [
  { icono: 'flashlight-line', texto: 'Tablero' },
  { icono: 'lightbulb-flash-line', texto: 'Iluminación' },
  { icono: 'plug-line', texto: 'Enchufes' },
]

const numero = (i: number) => String(i + 1).padStart(2, '0')

function Panel({ pestana }: { pestana: Pestana }) {
  if (pestana === 'servicios') {
    return (
      <ul className="landing-demo-lista">
        {ESPECIALIDADES.map((e) => <li key={e}><IconoRemix nombre="checkbox-circle-fill" className="landing-acento" /> {e}</li>)}
      </ul>
    )
  }
  if (pestana === 'trabajos') {
    return (
      <div className="landing-demo-trabajos">
        {TRABAJOS.map((t) => (
          <div key={t.texto}><IconoRemix nombre={t.icono} className="landing-acento" /><span>{t.texto}</span></div>
        ))}
      </div>
    )
  }
  if (pestana === 'resenas') {
    return <p className="landing-demo-pronto">Muy pronto</p>
  }
  return (
    <div className="landing-demo-info">
      <p>
        Instalaciones y mantenciones eléctricas en viviendas y locales. Trabajo ordenado, explico cada paso
        antes de comenzar y dejo el espacio limpio al terminar.
      </p>
      <div className="landing-demo-caja">
        <p className="landing-demo-rotulo">Zona de atención</p>
        <p className="landing-demo-zona"><IconoRemix nombre="map-pin-2-line" className="landing-acento" /> Temuco · Padre Las Casas</p>
      </div>
      <div className="landing-demo-dos">
        <div className="landing-demo-caja">
          <p className="landing-demo-rotulo">Trabajos</p>
          <p className="landing-demo-cifra">06</p>
        </div>
        <div className="landing-demo-caja">
          <p className="landing-demo-rotulo">Reseñas</p>
          <p className="landing-demo-pronto-chico">Muy pronto</p>
        </div>
      </div>
    </div>
  )
}

export function TuPerfil() {
  const [parte, setParte] = useState(0)
  const [pestana, setPestana] = useState<Pestana>('informacion')
  const botones = useRef<(HTMLButtonElement | null)[]>([])

  // Las pestanas se recorren con las flechas, como pide el patron de ARIA para tablist.
  const alTeclear = (e: KeyboardEvent<HTMLButtonElement>, i: number) => {
    const paso = e.key === 'ArrowRight' ? 1 : e.key === 'ArrowLeft' ? -1 : 0
    if (paso === 0) return
    e.preventDefault()
    const siguiente = (i + paso + PESTANAS.length) % PESTANAS.length
    setPestana(PESTANAS[siguiente].id)
    botones.current[siguiente]?.focus()
  }

  return (
    <section id="perfil" aria-labelledby="landing-perfil-titulo" className="landing-seccion">
      <Plano motivo="perfil" lado="derecha" altura="arriba" />

      <div className="landing-contenedor">
        <p className="landing-antetitulo"><span aria-hidden="true" />Tu perfil profesional</p>
        <h2 id="landing-perfil-titulo" className="landing-titulo">
          Tu experiencia,<br className="landing-salto-sm" /> en un perfil profesional
        </h2>
        <p className="landing-bajada">
          Un enlace propio donde tus clientes ven quién eres, qué haces y dónde trabajas. Explora la demostración
          y toca los puntos para entender cada parte.
        </p>

        <div className="landing-perfil">
          <div className="landing-demo-envoltura">
            <article className="landing-demo" aria-label="Perfil profesional de ejemplo">
              <div className="landing-demo-brillo" aria-hidden="true" />
              <header className="landing-demo-cabecera">
                <div className="landing-demo-avatar">
                  <span>RM</span>
                  <span className="landing-demo-avatar-sello"><img src={isotipo} alt="" width={12} height={12} /></span>
                </div>
                <div className="landing-demo-quien">
                  <div className="landing-demo-nombre">
                    <h3>Rodrigo M.</h3>
                    <span className="landing-demo-ejemplo">Ejemplo</span>
                  </div>
                  <p className="landing-demo-oficio">Electricista · Temuco</p>
                  <p className="landing-demo-experiencia"><IconoRemix nombre="medal-line" className="landing-acento" /> 12 años de experiencia</p>
                </div>
                <span className="landing-demo-sello" title="Sello demostrativo">
                  <IconoRemix nombre="shield-check-line" /> Verificado
                </span>
              </header>
              <div className="landing-demo-etiquetas">
                {ESPECIALIDADES.map((e) => <span key={e}>{e}</span>)}
              </div>
              <div role="tablist" aria-label="Secciones del perfil" className="landing-demo-pestanas">
                {PESTANAS.map((p, i) => (
                  <button
                    key={p.id} ref={(el) => { botones.current[i] = el }} role="tab" type="button"
                    id={`landing-tab-${p.id}`} aria-selected={pestana === p.id} aria-controls="landing-panel-perfil"
                    tabIndex={pestana === p.id ? 0 : -1} onClick={() => setPestana(p.id)} onKeyDown={(e) => alTeclear(e, i)}
                  >
                    {p.texto}
                  </button>
                ))}
              </div>
              <div role="tabpanel" id="landing-panel-perfil" aria-labelledby={`landing-tab-${pestana}`} className="landing-demo-panel">
                <Panel pestana={pestana} />
              </div>
              <div className="landing-demo-pie">
                <div>
                  <p className="landing-demo-rotulo">Zona de atención</p>
                  <p className="landing-demo-pie-zona">Temuco · Padre Las Casas</p>
                </div>
                <span className="landing-demo-contactar"><IconoRemix nombre="whatsapp-line" /> Contactar</span>
              </div>
            </article>
            {PARTES.map((p, i) => (
              <button
                key={p.titulo} type="button" aria-label={`${numero(i)}. ${p.titulo}`} aria-pressed={parte === i}
                className="landing-demo-punto" style={{ left: p.x, top: p.y }} onClick={() => setParte(i)}
              >
                <span>{numero(i)}</span>
                {parte !== i && <span className="landing-demo-punto-onda" aria-hidden="true" />}
              </button>
            ))}
            <p className="landing-demo-pista"><IconoRemix nombre="cursor-line" /> Toca los puntos numerados del perfil</p>
          </div>

          <div className="landing-partes">
            <p className="landing-partes-rotulo">Partes del perfil</p>
            {PARTES.map((p, i) => (
              <button key={p.titulo} type="button" aria-pressed={parte === i} onClick={() => setParte(i)}>
                <span className="landing-partes-numero">{numero(i)}</span>
                <span className="landing-partes-texto">
                  <span>{p.titulo}</span>
                  <span>Ver explicación</span>
                </span>
              </button>
            ))}
            <div aria-live="polite" className="landing-partes-explicacion">
              <p>{PARTES[parte].texto}</p>
            </div>
          </div>
        </div>
      </div>
    </section>
  )
}
