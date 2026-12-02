import type { ReactNode } from 'react'

/*
 * Los oficios de los bordes del Ecosistema: los de Servicios que el dibujo central no tenia. Van fuera
 * del viewBox (x < 0 y x > 1200), en los margenes que deja el SVG en pantallas anchas; el dibujo
 * central no se mueve ni cambia de tamano. Mismo trazo que el resto: lineas de 1,2 a 1,4, relleno
 * metalico o de superficie, acentos amarillos y una cota sin texto.
 */

const LINEA = 'oklch(var(--foreground-800) / 0.42)'
const SUAVE = 'oklch(var(--foreground-800) / 0.18)'
const AMARILLO = 'oklch(var(--primary-500) / 0.85)'
const METAL = 'url(#landing-eco-metal)'
const SUPERFICIE = 'url(#landing-eco-surface)'

/** La cota de cada oficio, como las del dibujo central pero sin texto. */
function Cota() {
  return (
    <g stroke={SUAVE} strokeWidth="0.9">
      <line x1="-22" y1="36" x2="22" y2="36" />
      <line x1="-22" y1="32" x2="-22" y2="40" />
      <line x1="22" y1="32" x2="22" y2="40" />
    </g>
  )
}

const OFICIOS_DEL_BORDE: { nombre: string; x: number; y: number; dibujo: ReactNode }[] = [
  {
    nombre: 'Pintura', x: -30, y: 70,
    dibujo: (
      <>
        <rect x="-24" y="-26" width="44" height="52" rx="3" fill={SUPERFICIE} stroke={SUAVE} strokeWidth="1" />
        <path className="landing-ofb-pintado" d="M-24 -10h44" stroke={AMARILLO} strokeWidth="6" opacity="0.35" />
        <g className="landing-ofb-rodillo">
          <rect x="-18" y="-15" width="28" height="10" rx="3" fill={METAL} stroke={LINEA} strokeWidth="1.2" />
          <path d="M10 -10h6v12H-4v8" fill="none" stroke={LINEA} strokeWidth="1.2" />
          <rect x="-7" y="10" width="6" height="14" rx="2" fill={METAL} stroke={LINEA} strokeWidth="1.2" />
        </g>
      </>
    ),
  },
  {
    nombre: 'Jardinería', x: -80, y: 136,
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
    nombre: 'Cerrajería', x: -30, y: 196,
    dibujo: (
      <>
        <path d="M-9 -6v-8a9 9 0 0 1 18 0v8" fill="none" stroke={LINEA} strokeWidth="1.3" />
        <rect x="-15" y="-6" width="30" height="26" rx="3" fill={METAL} stroke={LINEA} strokeWidth="1.3" />
        <g className="landing-ofb-llave">
          <circle cx="0" cy="5" r="3.2" fill={AMARILLO} stroke="none" />
          <path d="M0 8v6" stroke={AMARILLO} strokeWidth="1.6" />
        </g>
      </>
    ),
  },
  {
    nombre: 'Soldadura', x: 1230, y: 70,
    dibujo: (
      <>
        <rect x="-24" y="12" width="48" height="9" fill={METAL} stroke={LINEA} strokeWidth="1.2" />
        <path d="M-14 12h14" stroke={AMARILLO} strokeWidth="1.6" />
        <path d="M2 8L16 -12" stroke={LINEA} strokeWidth="3" strokeLinecap="round" />
        <path d="M16 -12l6 -8" stroke={LINEA} strokeWidth="1.2" />
        <g className="landing-ofb-chispas" stroke={AMARILLO} strokeWidth="1.1" strokeLinecap="round">
          <path d="M-2 8l-8 -6" />
          <path d="M0 6l-2 -10" />
          <path d="M3 9l9 -3" />
        </g>
      </>
    ),
  },
  {
    nombre: 'Techumbre', x: 1280, y: 136,
    dibujo: (
      <>
        <path d="M-18 8v16h36V8" fill={SUPERFICIE} stroke={SUAVE} strokeWidth="1" />
        <path d="M-26 8L0 -18l26 26" fill="none" stroke={LINEA} strokeWidth="1.3" />
        <path d="M-16 -1l16-14 16 14M-8 4l8-7 8 7" fill="none" stroke={SUAVE} strokeWidth="1" />
        <path d="M-28 10h56" stroke={AMARILLO} strokeWidth="1.4" />
      </>
    ),
  },
  {
    nombre: 'Limpieza', x: 1230, y: 196,
    dibujo: (
      <>
        <path d="M-20 2h20l-3 20h-14z" fill={METAL} stroke={LINEA} strokeWidth="1.2" />
        <path d="M-18 2a8 7 0 0 1 16 0" fill="none" stroke={LINEA} strokeWidth="1.2" />
        <path d="M12 -24v34" stroke={LINEA} strokeWidth="1.4" />
        <path d="M6 10l-2 12M10 10v12M14 10v12M18 10l2 12" stroke={AMARILLO} strokeWidth="1.1" />
        <g className="landing-ofb-burbujas" fill="none" stroke={SUAVE} strokeWidth="1">
          <circle cx="-6" cy="-6" r="2.6" />
          <circle cx="-14" cy="-13" r="1.8" />
          <circle cx="-4" cy="-17" r="1.4" />
        </g>
      </>
    ),
  },
]

/** Los seis oficios, cada uno en su grupo (para animarlos y resaltarlos por separado). */
export function OficiosDelBorde() {
  return (
    <g className="landing-ofb-grupo">
      {OFICIOS_DEL_BORDE.map((o) => (
        <g key={o.nombre} className="landing-ofb" transform={`translate(${o.x} ${o.y})`}>
          {o.dibujo}
          <Cota />
        </g>
      ))}
    </g>
  )
}
