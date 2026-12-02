import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Aparece } from '../../marco/Aparece'
import { IconoRemix, type NombreDeIconoRemix } from '../../marco/Icono'
import { Plano } from './Planos'
import { PreparaTuPerfil } from './PreparaTuPerfil'

const TRABAJOS: NombreDeIconoRemix[] = ['flashlight-line', 'lightbulb-flash-line', 'plug-line']

/** La linea punteada que une una tarjeta de paso con la siguiente. */
function Conector() {
  return (
    <svg className="landing-paso-conector" viewBox="0 0 40 16" aria-hidden="true">
      <path d="M2 0v8h26" fill="none" stroke="oklch(var(--primary-500) / 0.5)" strokeDasharray="2 4" className="landing-trazo-corre" />
    </svg>
  )
}

export function ComoFunciona() {
  const [marcados, setMarcados] = useState<boolean[]>([])
  const alternar = (i: number) => setMarcados((m) => { const c = [...m]; c[i] = !c[i]; return c })

  return (
    <section id="como-funciona" aria-labelledby="landing-como-titulo" className="landing-seccion">
      <div className="landing-seccion-eje" aria-hidden="true" />
      <Plano motivo="casa" lado="izquierda" altura="arriba" />
      <Plano motivo="tablero" lado="derecha" altura="abajo" />

      <div className="landing-contenedor landing-como">
        <div className="landing-como-lado">
          <p className="landing-antetitulo"><span aria-hidden="true" />Cómo funciona</p>
          <h2 id="landing-como-titulo" className="landing-titulo">Tres pasos para<br /> tener tu perfil andando</h2>
          <p className="landing-bajada">Un perfil profesional, claro y listo para mostrar tu trabajo.</p>
          <div className="landing-aviso-plan">
            <p>Conoce el Plan Fundador para trabajadores de La Araucanía.</p>
            <Link to="/planes" className="landing-enlace-flecha">
              Ver planes <IconoRemix nombre="arrow-right-line" />
            </Link>
          </div>
          <PreparaTuPerfil marcados={marcados} alCambiar={alternar} className="landing-prepara--escritorio" id="prepara-e" />
          <svg viewBox="0 0 240 60" className="landing-como-curva" aria-hidden="true">
            <path
              d="M2 58C60 58 60 4 120 4s58 54 118 54" fill="none" stroke="oklch(var(--foreground-700) / 0.35)"
              strokeDasharray="3 5" className="landing-trazo-corre"
            />
            <circle cx="120" cy="4" r="3" fill="oklch(var(--primary-500))" />
          </svg>
        </div>

        <ol className="landing-pasos">
          <li>
            <Aparece orden={0}>
              <div className="landing-paso">
                <span className="landing-paso-numero">01</span>
                <div className="landing-paso-cuerpo">
                  <h3>Crea tu perfil</h3>
                  <p>Regístrate y presenta tu oficio, especialidades y zona de atención.</p>
                  <div className="landing-maqueta" aria-hidden="true">
                    <div className="landing-fila-entre">
                      <p className="landing-maqueta-rotulo">Perfil · Ejemplo</p>
                      <span className="landing-pildora landing-pildora--cuadrada">3 campos</span>
                    </div>
                    <div className="landing-maqueta-campos">
                      <div className="landing-maqueta-campo"><IconoRemix nombre="user-line" /> Oficio</div>
                      <div className="landing-maqueta-campo"><IconoRemix nombre="map-pin-line" /> Comuna</div>
                    </div>
                    <div className="landing-maqueta-campo landing-maqueta-campo--entre">
                      Zona de atención
                      <span className="landing-acento"><IconoRemix nombre="checkbox-circle-fill" /> Listo</span>
                    </div>
                    <div className="landing-maqueta-continuar">Continuar</div>
                    <div className="landing-maqueta-barra"><span /></div>
                  </div>
                </div>
              </div>
            </Aparece>
            <Conector />
          </li>
          <li>
            <Aparece orden={1}>
              <div className="landing-paso">
                <span className="landing-paso-numero">02</span>
                <div className="landing-paso-cuerpo">
                  <h3>Muestra tus trabajos</h3>
                  <p>Tu perfil será el espacio para presentar tus servicios y demostrar la calidad de tu trabajo.</p>
                  <div className="landing-maqueta" aria-hidden="true">
                    <div className="landing-fila-entre">
                      <p className="landing-maqueta-rotulo">Trabajos · Ejemplo</p>
                      <span className="landing-maqueta-cuenta">3 de 6</span>
                    </div>
                    <div className="landing-maqueta-trabajos">
                      {TRABAJOS.map((icono, i) => (
                        <div key={icono}>
                          <IconoRemix nombre={icono} />
                          <span className="landing-maqueta-trabajo-linea" />
                          <span className="landing-maqueta-trabajo-numero">0{i + 1}</span>
                        </div>
                      ))}
                    </div>
                    <div className="landing-maqueta-etiquetas">
                      <span>Tableros</span><span>Iluminación</span><span>Enchufes</span>
                    </div>
                  </div>
                </div>
              </div>
            </Aparece>
            <Conector />
          </li>
          <li>
            <Aparece orden={2}>
              <div className="landing-paso">
                <span className="landing-paso-numero">03</span>
                <div className="landing-paso-cuerpo">
                  <h3>Te encuentran y te contactan</h3>
                  <p>Cuando ZASS! abra a clientes, podrán buscar servicios cerca de ellos y contactar a trabajadores.</p>
                  {/* El dibujo se oculta al lector de pantalla, pero no la nota: «Muy pronto» si informa. */}
                  <div className="landing-maqueta">
                    <div className="landing-maqueta-busqueda" aria-hidden="true">
                      <IconoRemix nombre="search-line" />
                      <span>Electricista en Temuco</span>
                      <span className="landing-maqueta-cursor" />
                    </div>
                    <div className="landing-maqueta-resultado" aria-hidden="true">
                      <svg viewBox="0 0 120 74" className="landing-maqueta-mapita">
                        <path d="M8 60c12-6 18-20 30-24s22 4 34-2 18-18 30-20" fill="none" stroke="oklch(var(--foreground-700) / 0.3)" strokeWidth="1" />
                        <path d="M12 20c14 4 20 14 34 16s26-10 40-6" fill="none" stroke="oklch(var(--foreground-700) / 0.18)" strokeWidth="1" />
                        {[[36, 36], [72, 26], [92, 50]].map(([cx, cy]) => (
                          <g key={cx}>
                            <circle cx={cx} cy={cy} r="2.5" fill="oklch(var(--primary-500))" />
                            <circle cx={cx} cy={cy} r="5" fill="none" stroke="oklch(var(--primary-500) / 0.5)" className="landing-onda" />
                          </g>
                        ))}
                      </svg>
                      <div className="landing-maqueta-ficha">
                        <div className="landing-maqueta-ficha-quien">
                          <span>T</span>
                          <div>
                            <p>Perfil de ejemplo</p>
                            <p>Electricista · Ejemplo</p>
                          </div>
                        </div>
                        <div className="landing-maqueta-ficha-contactar"><IconoRemix nombre="chat-3-line" /> Contactar</div>
                      </div>
                    </div>
                    <p className="landing-maqueta-nota">Demostración · Muy pronto en ZASS!</p>
                  </div>
                </div>
              </div>
            </Aparece>
          </li>
        </ol>
        <PreparaTuPerfil marcados={marcados} alCambiar={alternar} className="landing-prepara--movil" id="prepara-m" />
      </div>
    </section>
  )
}
