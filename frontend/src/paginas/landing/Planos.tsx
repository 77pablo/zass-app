import { useEffect, useRef, type ReactNode } from 'react'
import { useVisto } from '../../marco/useVisto'

/**
 * Los planos decorativos de fondo que asoman por los costados de las secciones (una casa, un
 * tablero, canerias...). Copiados del diseno original sin las cotas de texto («24,0 m», «480 mm»):
 * son etiquetas tecnicas que no le dicen nada a quien lee la pagina.
 */
function Reticula() {
  return (
    <g stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.4">
      <path d="M0 60h240M0 120h240M0 180h240M60 0v240M120 0v240M180 0v240" opacity="0.55" />
      <circle cx="120" cy="120" r="96" fill="none" strokeDasharray="2 8" opacity="0.7" />
    </g>
  )
}

function Esquinas() {
  return (
    <g stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.2" fill="none" opacity="0.8">
      <path d="M232 232h-22M232 232v-22" />
      <path d="M232 8h-22M232 8v22" />
    </g>
  )
}

const MOTIVOS = {
  // como-funciona: top-10 left-0 -translate-x-[78%]
  casa: <><g fill="none" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="1.6"><path d="M40 208V96h68v112M108 96l32-26 32 26v112M172 208V96" /><path d="M40 128h68M40 160h68M40 192h68M172 128h56M172 160h56" /><path d="M108 96v112M140 70v138" stroke="oklch(var(--foreground-700) / 0.22)" strokeDasharray="3 5" /><rect x="56" y="176" width="22" height="32" fill="oklch(var(--accent-500) / 0.16)" stroke="oklch(var(--primary-500) / 0.75)" /><rect x="196" y="176" width="22" height="32" fill="oklch(var(--accent-500) / 0.16)" stroke="oklch(var(--primary-500) / 0.75)" /><path d="M28 208h200" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="2" /><path d="M60 90V44h84" stroke="oklch(var(--foreground-700) / 0.22)" strokeDasharray="4 6" /><g stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.8"><line x1="40" y1="224" x2="228" y2="224" /><line x1="40" y1="221" x2="40" y2="227" /><line x1="228" y1="221" x2="228" y2="227" /></g><circle cx="108" cy="96" r="2.5" fill="oklch(var(--primary-500) / 0.75)" stroke="none" /><circle cx="172" cy="96" r="2.5" fill="oklch(var(--primary-500) / 0.75)" stroke="none" /></g></>,
  // como-funciona: bottom-10 right-0 translate-x-[78%]
  tablero: <><g fill="none"><g stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="1.6"><rect x="24" y="86" width="82" height="34" fill="oklch(var(--accent-500) / 0.16)" /><rect x="134" y="120" width="82" height="34" fill="oklch(var(--accent-500) / 0.16)" /><path d="M60 86v-14M60 120v14M106 103h28" strokeDasharray="2 4" /></g><path d="M106 86h14v17h14" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.6" /><path d="M120 137v-14l14-3" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.6" /><g stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.8"><line x1="24" y1="68" x2="106" y2="68" /><line x1="24" y1="65" x2="24" y2="71" /><line x1="106" y1="65" x2="106" y2="71" /></g><g stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.8"><line x1="232" y1="86" x2="232" y2="171" /><line x1="232" y1="83" x2="232" y2="89" /><line x1="232" y1="168" x2="232" y2="174" /></g><circle cx="65" cy="103" r="3" fill="oklch(var(--primary-500) / 0.75)" /><circle cx="175" cy="137" r="3" fill="oklch(var(--primary-500) / 0.75)" /><path d="M24 190h192" stroke="oklch(var(--foreground-700) / 0.22)" strokeDasharray="3 6" /></g></>,
  // servicios: top-10 left-0 -translate-x-[78%]
  canerias: <><g fill="none"><path d="M6 84h58v52h48" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="9" strokeLinecap="square" opacity="0.55" /><path d="M6 84h58v52h48" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.4" strokeDasharray="5 9" className="landing-trazo-corre" /><path d="M234 136h-56" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="9" strokeLinecap="square" opacity="0.55" /><path d="M234 136h-56" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.4" strokeDasharray="5 9" className="landing-trazo-corre" /><circle cx="112" cy="84" r="17" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.6" /><circle cx="112" cy="84" r="5" fill="oklch(var(--primary-500) / 0.75)" /><path d="M112 67v-13M112 101v13M95 84H82M129 84h13" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="1.4" /><circle cx="112" cy="54" r="6" stroke="oklch(var(--foreground-700) / 0.22)" /><rect x="150" y="160" width="34" height="34" stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="1" fill="oklch(var(--accent-500) / 0.16)" /><path d="M150 194l34-34" stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.8" /><g stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.8"><line x1="6" y1="200" x2="112" y2="200" /><line x1="6" y1="197" x2="6" y2="203" /><line x1="112" y1="197" x2="112" y2="203" /></g></g></>,
  // servicios: bottom-10 right-0 translate-x-[78%]
  cableado: <><g fill="none"><path d="M12 60h50v56h64" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="2" /><path d="M12 60h50v56h64" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="2" strokeDasharray="3 7" className="landing-trazo-corre" /><path d="M228 60h-58v56h-44" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="2" /><rect x="62" y="116" width="18" height="26" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.4" fill="oklch(var(--accent-500) / 0.16)" /><circle cx="126" cy="116" r="4" fill="oklch(var(--primary-500) / 0.75)" /><path d="M126 116v42h48" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="1.6" /><path d="M174 158l14-14 14 14" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="1.6" /><path d="M188 144v-30" stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="1" strokeDasharray="2 4" /><path d="M20 200h44l10-16 12 32 10-16h34" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.6" strokeLinejoin="round" /><circle cx="150" cy="200" r="3.5" fill="oklch(var(--primary-500) / 0.75)" /><g stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.8"><line x1="12" y1="36" x2="228" y2="36" /><line x1="12" y1="33" x2="12" y2="39" /><line x1="228" y1="33" x2="228" y2="39" /></g></g></>,
  // perfil: top-10 right-0 translate-x-[78%]
  perfil: <><g fill="none"><rect x="40" y="54" width="160" height="132" rx="8" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="1.6" fill="oklch(var(--accent-500) / 0.16)" /><path d="M40 82h160" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="1.2" /><circle cx="54" cy="68" r="2.5" fill="oklch(var(--primary-500) / 0.75)" stroke="none" /><circle cx="64" cy="68" r="2.5" fill="oklch(var(--foreground-700) / 0.22)" stroke="none" /><circle cx="74" cy="68" r="2.5" fill="oklch(var(--foreground-700) / 0.22)" stroke="none" /><circle cx="72" cy="110" r="14" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.4" /><path d="M96 104h72M96 118h48" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="2.2" strokeLinecap="round" /><rect x="56" y="138" width="128" height="16" rx="3" stroke="oklch(var(--foreground-700) / 0.22)" /><rect x="56" y="162" width="52" height="12" rx="3" fill="oklch(var(--primary-500) / 0.75)" stroke="none" opacity="0.7" /><path d="M200 186l6 16 4-6 6 1z" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.2" fill="oklch(var(--primary-500) / 0.3)" /><path d="M40 54l-16-16M200 54l16-16" stroke="oklch(var(--foreground-700) / 0.22)" strokeDasharray="2 5" /><g stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.8"><line x1="40" y1="210" x2="200" y2="210" /><line x1="40" y1="207" x2="40" y2="213" /><line x1="200" y1="207" x2="200" y2="213" /></g></g></>,
  // tarjeta: top-10 right-0 translate-x-[78%]
  tarjeta: <><g fill="none"><rect x="88" y="118" width="64" height="64" rx="6" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="1.6" fill="oklch(var(--accent-500) / 0.16)" /><path d="M100 132h28M100 146h40M100 160h22" stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="1" strokeDasharray="3 4" /><line x1="104" y1="116" x2="104" y2="110" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.6" /><line x1="120" y1="116" x2="120" y2="110" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.6" /><line x1="136" y1="116" x2="136" y2="110" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.6" /><path d="M98 92a30 30 0 0 1 44 0" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.4" className="landing-onda-a" /><path d="M76 84a60 60 0 0 1 88 0" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.4" className="landing-onda-b" /><path d="M54 76a90 90 0 0 1 132 0" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.4" className="landing-onda-a" /><circle cx="120" cy="150" r="4" fill="oklch(var(--primary-500) / 0.75)" stroke="none" /><g stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.8"><line x1="88" y1="202" x2="152" y2="202" /><line x1="88" y1="199" x2="88" y2="205" /><line x1="152" y1="199" x2="152" y2="205" /></g></g></>,
  // precio: bottom-10 left-0 -translate-x-[78%]
  precio: <><g fill="none"><circle cx="120" cy="120" r="74" stroke="oklch(var(--foreground-700) / 0.22)" strokeDasharray="2 8" /><circle cx="120" cy="120" r="48" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="0.9" /><path d="M120 34v172M34 120h172" stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.7" /><path d="M120 72l34 48-34 48-34-48z" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.4" fill="oklch(var(--accent-500) / 0.16)" /><circle cx="120" cy="120" r="3" fill="oklch(var(--primary-500) / 0.75)" stroke="none" /><path d="M86 120a34 34 0 0 1 34-34" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.6" /><g stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.8"><line x1="46" y1="206" x2="194" y2="206" /><line x1="46" y1="203" x2="46" y2="209" /><line x1="194" y1="203" x2="194" y2="209" /></g></g></>,
  // preguntas: top-1/2 -translate-y-1/2 right-0 translate-x-[78%]
  preguntas: <><g fill="none" stroke="oklch(var(--foreground-700) / 0.5)" strokeWidth="1.5"><path d="M28 190L120 66l92 124" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.8" /><path d="M28 190h184" strokeWidth="2" /><path d="M74 190l46-62 46 62M120 128v62M74 190l46-124 46 124" stroke="oklch(var(--foreground-700) / 0.22)" strokeDasharray="3 5" /><path d="M120 66v-18" strokeDasharray="2 4" /><circle cx="120" cy="60" r="2.5" fill="oklch(var(--primary-500) / 0.75)" stroke="none" /><path d="M120 106l24 32" strokeDasharray="1.5 3" /><g stroke="oklch(var(--foreground-700) / 0.22)" strokeWidth="0.8"><line x1="28" y1="208" x2="212" y2="208" /><line x1="28" y1="205" x2="28" y2="211" /><line x1="212" y1="205" x2="212" y2="211" /></g><path d="M144 138a24 24 0 0 0-6-14" stroke="oklch(var(--primary-500) / 0.75)" strokeWidth="1.2" /></g></>,
} satisfies Record<string, ReactNode>

export type MotivoDePlano = keyof typeof MOTIVOS

function Dibujo({ motivo, className }: { motivo: MotivoDePlano; className: string }) {
  return (
    <svg viewBox="0 0 240 240" className={className} aria-hidden="true" focusable="false">
      <Reticula />
      {MOTIVOS[motivo]}
      <Esquinas />
    </svg>
  )
}

/**
 * Un plano en un costado: grande y cortado por el borde en pantallas anchas, chico y tenue en una
 * esquina en las angostas.
 *
 * Al entrar en pantalla sube y aparece (como en el diseno) y sus trazos continuos se dibujan (agregado
 * pedido, no estaba en el HTML). Para dibujar, cada trazo continuo lleva pathLength=1: asi la animacion
 * no depende del largo real. Los punteados quedan fuera; si no, sus guiones se deformarian.
 */
export function Plano({ motivo, lado, altura }: {
  motivo: MotivoDePlano; lado: 'izquierda' | 'derecha'; altura: 'arriba' | 'centro' | 'abajo'
}) {
  const ref = useRef<HTMLDivElement>(null)
  const visto = useVisto(ref)

  useEffect(() => {
    const trazos = ref.current?.querySelectorAll<SVGGeometryElement>('path, line, rect, circle, ellipse, polyline') ?? []
    for (const t of trazos) {
      const estilo = getComputedStyle(t)
      if (estilo.strokeDasharray === 'none' && estilo.stroke !== 'none') {
        t.setAttribute('pathLength', '1')
        t.classList.add('landing-plano-trazo')
      }
    }
  }, [])

  return (
    <div
      ref={ref} aria-hidden="true"
      className={`landing-plano landing-plano--${lado} landing-plano--${altura}${visto ? ' landing-plano--visto' : ''}`}
    >
      <Dibujo motivo={motivo} className="landing-plano-ancho" />
      <Dibujo motivo={motivo} className="landing-plano-chico" />
    </div>
  )
}
