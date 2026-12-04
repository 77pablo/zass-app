import { useRef, type PointerEvent, type ReactNode } from 'react'

const FUERZA = 0.25
const TOPE = 10

/**
 * El boton «magnetico» del diseno: se corre unos pixeles hacia el puntero y vuelve al salir. Solo
 * con mouse; con «reducir movimiento» el CSS lo deja quieto.
 */
export function Magnetico({ children, className = '' }: { children: ReactNode; className?: string }) {
  const interior = useRef<HTMLSpanElement>(null)

  const mover = (e: PointerEvent<HTMLSpanElement>) => {
    const el = interior.current
    if (!el || e.pointerType !== 'mouse') return
    const r = e.currentTarget.getBoundingClientRect()
    const limitar = (v: number) => Math.max(-TOPE, Math.min(TOPE, v))
    const x = limitar((e.clientX - (r.left + r.width / 2)) * FUERZA)
    const y = limitar((e.clientY - (r.top + r.height / 2)) * FUERZA)
    el.style.transform = `translate(${x.toFixed(1)}px, ${y.toFixed(1)}px)`
  }
  const soltar = () => { if (interior.current) interior.current.style.transform = '' }

  return (
    <span className={`landing-magnetico ${className}`.trim()} onPointerMove={mover} onPointerLeave={soltar}>
      <span ref={interior} className="landing-magnetico-interior">{children}</span>
    </span>
  )
}
