import { useState, type CSSProperties } from 'react'
import { CHILE_CONTORNO, CHILE_GRILLA, VECINDAD_ARGENTINA, VECINDAD_CHILE, VECINDAD_GRILLA } from './trazadosAraucania'

/**
 * Las seis comunas iniciales, en las coordenadas del acercamiento (las mismas del diseno original:
 * ya estaban bien ubicadas, solo faltaba encuadrar la vista sobre ellas).
 */
const COMUNAS = [
  { nombre: 'Angol', x: 71.52780000002033, y: 147.253280299928 },
  { nombre: 'Lautaro', x: 71.71073333335357, y: 147.87573888376815 },
  { nombre: 'Temuco', x: 71.60106666668696, y: 148.05411156615364 },
  { nombre: 'Padre Las Casas', x: 71.60166666668695, y: 148.0764234226377 },
  { nombre: 'Villarrica', x: 71.84853333335352, y: 148.5176708738323 },
  { nombre: 'Pucón', x: 72.01506666668678, y: 148.51112566590595 },
] as const

type NombreDeComuna = (typeof COMUNAS)[number]['nombre']

// El encuadre del acercamiento: un cuadrado de 2,9 unidades centrado en la grilla de la region
// (x 70,67–72,67; y 146,59–149,14), llevado a un lienzo de 240 x 240.
const LADO = 240
const X0 = 70.22
const Y0 = 146.42
const ESCALA = LADO / 2.9
const aLienzo = (x: number, y: number) => ({ x: (x - X0) * ESCALA, y: (y - Y0) * ESCALA })

/** La zona fundadora: Chile angosto con La Araucania marcada y el acercamiento con las comunas. */
export function MapaAraucania({ className = '', style }: { className?: string; style?: CSSProperties }) {
  const [elegida, setElegida] = useState<NombreDeComuna>('Temuco')
  const comuna = COMUNAS.find((c) => c.nombre === elegida) ?? COMUNAS[2]
  const centro = aLienzo(comuna.x, comuna.y)
  // La etiqueta va a la izquierda del punto; en el borde oeste del lienzo no cabria, y se pasa a la derecha.
  const etiquetaALaDerecha = centro.x < 90

  return (
    <div className={`landing-mapa landing-vidrio ${className}`.trim()} style={style}>
      <div className="landing-mapa-titulo">
        <p>Zona fundadora</p>
        <span className="landing-pildora">La Araucanía</span>
      </div>
      <figure>
        <div className="landing-mapa-lienzos">
          <svg
            viewBox="0 0 92 420" preserveAspectRatio="xMidYMid meet" className="landing-mapa-chile"
            role="img" aria-label="Mapa de Chile continental con La Araucanía destacada"
          >
            <path d={CHILE_GRILLA} fill="none" stroke="oklch(var(--accent-300) / 0.18)" strokeWidth="0.5" />
            <path d={CHILE_CONTORNO} fill="oklch(var(--accent-500))" stroke="oklch(var(--foreground-800) / 0.7)" strokeWidth="0.5" />
            <rect
              x="22.126482715703688" y="217.9934485141132" width="18.638658625645988" height="24.134603958094942"
              fill="oklch(var(--primary-500) / 0.25)" stroke="oklch(var(--primary-500))" strokeWidth="1"
            />
            <line
              x1="40.765141341349675" y1="230.06075049316067" x2="92" y2="230.06075049316067"
              stroke="oklch(var(--primary-500))" strokeWidth="0.75" className="landing-trazo-corre"
            />
          </svg>
          <svg
            viewBox={`0 0 ${LADO} ${LADO}`} preserveAspectRatio="xMidYMid meet" className="landing-mapa-region"
            role="img" aria-label="Vista ampliada de La Araucanía con las comunas iniciales"
          >
            <defs>
              <clipPath id="landing-recorte-region"><rect width={LADO} height={LADO} rx="12" /></clipPath>
            </defs>
            <g clipPath="url(#landing-recorte-region)">
              {[52, 91, 130, 169].map((rx, i) => (
                <ellipse
                  key={rx} cx="170" cy="190" rx={rx} ry={[40, 70, 100, 130][i]}
                  fill="none" stroke="oklch(var(--accent-300) / 0.08)" strokeWidth="0.6"
                />
              ))}
              <g transform={`scale(${ESCALA}) translate(${-X0} ${-Y0})`}>
                <path
                  d={VECINDAD_ARGENTINA} fill="oklch(var(--background-800))" stroke="oklch(var(--foreground-800) / 0.25)"
                  strokeWidth="0.5" vectorEffect="non-scaling-stroke"
                />
                <path
                  d={VECINDAD_CHILE} fill="oklch(var(--accent-500))" stroke="oklch(var(--foreground-800) / 0.6)"
                  strokeWidth="0.6" vectorEffect="non-scaling-stroke"
                />
                <path
                  d={VECINDAD_GRILLA} fill="none" stroke="oklch(var(--foreground-950) / 0.08)"
                  strokeWidth="0.5" vectorEffect="non-scaling-stroke"
                />
              </g>
              {COMUNAS.filter((c) => c.nombre !== elegida).map((c) => {
                const p = aLienzo(c.x, c.y)
                return (
                  <line
                    key={`l-${c.nombre}`} x1={centro.x} y1={centro.y} x2={p.x} y2={p.y}
                    stroke="oklch(var(--primary-500) / 0.6)" strokeWidth="0.8" className="landing-trazo-corre"
                  />
                )
              })}
              {COMUNAS.filter((c) => c.nombre !== elegida).map((c) => {
                const p = aLienzo(c.x, c.y)
                return (
                  <circle
                    key={c.nombre} cx={p.x} cy={p.y} r="3" fill="oklch(var(--primary-500))"
                    stroke="oklch(var(--background-950))" strokeWidth="1"
                  />
                )
              })}
              <circle cx={centro.x} cy={centro.y} r="5" fill="none" stroke="oklch(var(--primary-500))" className="landing-onda" />
              <circle
                cx={centro.x} cy={centro.y} r="4" fill="oklch(var(--primary-500))"
                stroke="oklch(var(--background-950))" strokeWidth="1"
              />
              <text
                x={etiquetaALaDerecha ? centro.x + 8 : centro.x - 8} y={centro.y - 4}
                textAnchor={etiquetaALaDerecha ? 'start' : 'end'} fontSize="10" fontWeight="700"
                fill="oklch(var(--foreground-950))" stroke="oklch(var(--background-950))" strokeWidth="3"
                style={{ paintOrder: 'stroke' }}
              >
                {elegida}
              </text>
            </g>
          </svg>
        </div>
        <figcaption className="landing-solo-lector" aria-live="polite">Comuna seleccionada: {elegida}</figcaption>
        <div className="landing-mapa-comunas" role="group" aria-label="Comunas iniciales">
          {COMUNAS.map((c) => (
            <button
              key={c.nombre} type="button" aria-pressed={c.nombre === elegida}
              onClick={() => setElegida(c.nombre)}
            >
              {c.nombre}
            </button>
          ))}
        </div>
      </figure>
    </div>
  )
}
