import type { CSSProperties, ReactNode } from 'react'

/*
 * Lo que se suma al dibujo del Ecosistema: los oficios de los bordes, el envoltorio interactivo de
 * cada oficio y las conexiones al logo. Todo lo que se anima usa solo transform y opacity.
 *
 * Los oficios de los bordes son los de Servicios que el dibujo central no tenia. Van fuera del viewBox
 * (x < 0 y x > 1200), en los margenes que deja el SVG en pantallas anchas: el dibujo central no se
 * mueve ni cambia de tamano.
 *
 * Ojo con los nombres de clase: aqui ninguno contiene «landing-eco-». La regla de «reducir
 * movimiento» del dibujo central pone transform: none a esas clases, y eso borraria la posicion.
 */

const LINEA = 'oklch(var(--foreground-800) / 0.42)'
const SUAVE = 'oklch(var(--foreground-800) / 0.18)'
const AMARILLO = 'oklch(var(--primary-500) / 0.85)'
const METAL = 'url(#landing-eco-metal)'
const SUPERFICIE = 'url(#landing-eco-surface)'

/** Centro del logo y radio del anillo punteado que lo rodea: ahi llegan las conexiones. */
const CENTRO = { x: 600, y: 128 }
const ANILLO = 46

export interface Interaccion { activo: string | null; alTocar: (nombre: string) => void }

/**
 * Un oficio del dibujo: al pasar el mouse (o al tocarlo en el celular) se ilumina en amarillo, crece
 * un poco y muestra su nombre. `caja` es el area que recibe el puntero (x, y, ancho, alto) y
 * `etiqueta` donde va el nombre, en las coordenadas del dibujo.
 */
export function Oficio({ nombre, caja, etiqueta, className = '', activo, alTocar, children }: Interaccion & {
  nombre: string; caja: [number, number, number, number]; etiqueta: [number, number]; className?: string; children: ReactNode
}) {
  return (
    <g
      className={`landing-of${activo === nombre ? ' landing-of--activo' : ''}${className ? ` ${className}` : ''}`} data-oficio={nombre}
      onClick={() => alTocar(nombre)}
    >
      <rect x={caja[0]} y={caja[1]} width={caja[2]} height={caja[3]} fill="transparent" stroke="none" />
      {children}
      <text
        className="landing-of-nombre" x={etiqueta[0]} y={etiqueta[1]} textAnchor="middle" fontSize="9" fontWeight="600"
        letterSpacing="1.2" fill="oklch(var(--primary-500))" stroke="none"
      >
        {nombre}
      </text>
    </g>
  )
}

/** La cota de cada oficio del borde, como las del dibujo central pero sin texto. */
function Cota() {
  return (
    <g stroke={SUAVE} strokeWidth="0.9">
      <line x1="-22" y1="36" x2="22" y2="36" />
      <line x1="-22" y1="32" x2="-22" y2="40" />
      <line x1="22" y1="32" x2="22" y2="40" />
    </g>
  )
}

const retraso = (s: number) => ({ '--d': `${s}s` }) as CSSProperties

const OFICIOS_DEL_BORDE: { nombre: string; x: number; y: number; deriva: number; dibujo: ReactNode }[] = [
  {
    nombre: 'Pintura', x: -30, y: 70, deriva: -2,
    dibujo: (
      <>
        <rect x="-24" y="-26" width="44" height="52" rx="3" fill={SUPERFICIE} stroke={SUAVE} strokeWidth="1" />
        {/* La franja que va quedando pintada detras del rodillo. */}
        <rect className="landing-ofb-pintado" x="-23" y="-24" width="42" height="40" fill={AMARILLO} opacity="0.22" stroke="none" />
        <g className="landing-ofb-rodillo">
          <rect x="-18" y="-15" width="28" height="10" rx="3" fill={METAL} stroke={LINEA} strokeWidth="1.2" />
          <path d="M10 -10h6v12H-4v6" fill="none" stroke={LINEA} strokeWidth="1.2" />
          <rect x="-7" y="8" width="6" height="10" rx="2" fill={METAL} stroke={LINEA} strokeWidth="1.2" />
        </g>
      </>
    ),
  },
  {
    nombre: 'Jardinería', x: -80, y: 136, deriva: -8,
    dibujo: (
      <>
        <path d="M-22 24h44" stroke={AMARILLO} strokeWidth="1.4" />
        <path d="M-9 24l-3-14h24l-3 14z" fill={METAL} stroke={LINEA} strokeWidth="1.2" />
        <path d="M0 10V-20" stroke={LINEA} strokeWidth="1.2" />
        <path className="landing-ofb-hoja" d="M0 -2c-10 0-15-6-15-14 9 0 15 5 15 14z" fill={SUPERFICIE} stroke={LINEA} strokeWidth="1.2" />
        <path className="landing-ofb-hoja landing-ofb-hoja--b" d="M0 -10c10 0 15-6 15-14-9 0-15 5-15 14z" fill={SUPERFICIE} stroke={LINEA} strokeWidth="1.2" />
        <circle cx="0" cy="-22" r="2" fill={AMARILLO} stroke="none" />
      </>
    ),
  },
  {
    nombre: 'Cerrajería', x: -30, y: 196, deriva: -14,
    dibujo: (
      <>
        <path d="M-9 -6v-8a9 9 0 0 1 18 0v8" fill="none" stroke={LINEA} strokeWidth="1.3" />
        <rect x="-15" y="-6" width="30" height="26" rx="3" fill={METAL} stroke={LINEA} strokeWidth="1.3" />
        {/* La llave en la cerradura: simetrica respecto del ojo (0, 5) para girar sobre su centro. */}
        <g className="landing-ofb-llave">
          <circle cx="0" cy="5" r="3.2" fill={AMARILLO} stroke="none" />
          <path d="M0 -1v12" stroke={AMARILLO} strokeWidth="1.6" />
        </g>
      </>
    ),
  },
  {
    nombre: 'Soldadura', x: 1230, y: 70, deriva: -5,
    dibujo: (
      <>
        <rect x="-24" y="12" width="48" height="9" fill={METAL} stroke={LINEA} strokeWidth="1.2" />
        <path d="M-14 12h14" stroke={AMARILLO} strokeWidth="1.6" />
        <circle className="landing-ofb-brillo" cx="1" cy="10" r="3.5" fill={AMARILLO} stroke="none" opacity="0.35" />
        <path d="M2 8L16 -12" stroke={LINEA} strokeWidth="3" strokeLinecap="round" />
        <path d="M16 -12l6 -8" stroke={LINEA} strokeWidth="1.2" />
        <g stroke={AMARILLO} strokeWidth="1.1" strokeLinecap="round">
          <path className="landing-ofb-chispa" d="M-2 8l-8 -6" style={retraso(0)} />
          <path className="landing-ofb-chispa" d="M0 6l-2 -10" style={retraso(0.3)} />
          <path className="landing-ofb-chispa" d="M3 9l9 -3" style={retraso(0.55)} />
        </g>
      </>
    ),
  },
  {
    nombre: 'Techumbre', x: 1280, y: 136, deriva: -11,
    dibujo: (
      <>
        <path d="M-18 8v16h36V8" fill={SUPERFICIE} stroke={SUAVE} strokeWidth="1" />
        <path d="M-26 8L0 -18l26 26" fill="none" stroke={LINEA} strokeWidth="1.3" />
        <path d="M-16 -1l16-14 16 14M-8 4l8-7 8 7" fill="none" stroke={SUAVE} strokeWidth="1" />
        <path d="M-28 10h56" stroke={AMARILLO} strokeWidth="1.4" />
        <circle className="landing-ofb-gota" cx="27" cy="12" r="1.8" fill={AMARILLO} stroke="none" />
      </>
    ),
  },
  {
    nombre: 'Limpieza', x: 1230, y: 196, deriva: -16,
    dibujo: (
      <>
        <path d="M-20 2h20l-3 20h-14z" fill={METAL} stroke={LINEA} strokeWidth="1.2" />
        <path d="M-18 2a8 7 0 0 1 16 0" fill="none" stroke={LINEA} strokeWidth="1.2" />
        <path d="M12 -24v34" stroke={LINEA} strokeWidth="1.4" />
        <path d="M6 10l-2 12M10 10v12M14 10v12M18 10l2 12" stroke={AMARILLO} strokeWidth="1.1" />
        <g fill="none" stroke={SUAVE} strokeWidth="1">
          <circle className="landing-ofb-burbuja" cx="-6" cy="-6" r="2.6" style={retraso(0)} />
          <circle className="landing-ofb-burbuja" cx="-14" cy="-13" r="1.8" style={retraso(0.9)} />
          <circle className="landing-ofb-burbuja" cx="-4" cy="-17" r="1.4" style={retraso(1.8)} />
        </g>
      </>
    ),
  },
]

/** De donde sale la conexion de cada oficio del dibujo central (el borde que mira al logo). */
const ANCLAS_CENTRALES = [
  { nombre: 'Gasfitería', x: 156, y: 104 },
  { nombre: 'Electricidad', x: 452, y: 132 },
  { nombre: 'Carpintería', x: 806, y: 109 },
  { nombre: 'Construcción', x: 998, y: 150 },
]

/** Una linea tenue del oficio al anillo del logo, y un punto de luz que viaja por ella hacia el centro. */
function Conexion({ x, y, demora, deriva }: { x: number; y: number; demora: number; deriva?: number }) {
  const dx = CENTRO.x - x
  const dy = CENTRO.y - y
  const largo = Math.hypot(dx, dy)
  const fin = { x: CENTRO.x - (dx / largo) * ANILLO, y: CENTRO.y - (dy / largo) * ANILLO }
  const viaje = { '--tx': `${(fin.x - x).toFixed(1)}px`, '--ty': `${(fin.y - y).toFixed(1)}px`, '--d': `${demora}s` } as CSSProperties
  return (
    <g
      className={deriva === undefined ? undefined : 'landing-ofb-deriva-linea'}
      style={deriva === undefined ? undefined : ({ '--d': `${deriva}s` } as CSSProperties)}
    >
      <line x1={x} y1={y} x2={fin.x} y2={fin.y} stroke="oklch(var(--primary-500) / 0.28)" strokeWidth="0.8" strokeDasharray="2 6" />
      <circle className="landing-of-luz" cx={x} cy={y} r="1.8" fill="oklch(var(--primary-500))" stroke="none" style={viaje} />
    </g>
  )
}

/** Las conexiones de los oficios centrales (siempre) y de los del borde (solo en pantallas anchas). */
export function Conexiones() {
  return (
    <g className="landing-capa-svg" style={{ '--depth': 5 } as CSSProperties}>
      {ANCLAS_CENTRALES.map((a, i) => <Conexion key={a.nombre} x={a.x} y={a.y} demora={i * 0.7} />)}
      <g className="landing-ofb-grupo">
        {OFICIOS_DEL_BORDE.map((o, i) => (
          <Conexion key={o.nombre} x={o.x + (o.x < 0 ? 26 : -26)} y={o.y} demora={0.35 + i * 0.6} deriva={o.deriva} />
        ))}
      </g>
    </g>
  )
}

/**
 * Los seis oficios del borde. Cada uno entra lento por su costado, se queda, y vuelve a salir
 * (en bucle, desfasados). La capa entera se mueve un poco mas que el resto con el mouse.
 */
export function OficiosDelBorde(interaccion: Interaccion) {
  return (
    <g className="landing-ofb-grupo landing-capa-svg" style={{ '--depth': 9 } as CSSProperties}>
      {OFICIOS_DEL_BORDE.map((o) => (
        <g key={o.nombre} transform={`translate(${o.x} ${o.y})`}>
          <g
            className="landing-ofb-deriva"
            style={{ '--d': `${o.deriva}s`, '--sale': o.x < 0 ? '-40px' : '40px' } as CSSProperties}
          >
            <Oficio nombre={o.nombre} caja={[-30, -32, 60, 72]} etiqueta={[0, -36]} {...interaccion}>
              {o.dibujo}
              <Cota />
            </Oficio>
          </g>
        </g>
      ))}
    </g>
  )
}
