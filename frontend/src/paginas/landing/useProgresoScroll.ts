import { useEffect, type RefObject } from 'react'

/**
 * Cuanto se ha bajado en la pagina (0 a 1), en la variable CSS --landing-progreso del elemento. La
 * usan el riel lateral y, donde el navegador no sabe atar animaciones al scroll, la barra de la
 * cabecera. Se actualiza a lo mas una vez por cuadro.
 */
export function useProgresoScroll(ref: RefObject<HTMLElement | null>): void {
  useEffect(() => {
    const el = ref.current
    if (!el) return
    let cuadro = 0
    const medir = () => {
      cuadro = 0
      const alto = document.documentElement.scrollHeight - window.innerHeight
      const p = alto > 0 ? Math.min(1, Math.max(0, window.scrollY / alto)) : 0
      el.style.setProperty('--landing-progreso', p.toFixed(4))
    }
    const alScroll = () => { if (cuadro === 0) cuadro = requestAnimationFrame(medir) }
    medir()
    window.addEventListener('scroll', alScroll, { passive: true })
    window.addEventListener('resize', alScroll)
    return () => {
      window.removeEventListener('scroll', alScroll)
      window.removeEventListener('resize', alScroll)
      if (cuadro !== 0) cancelAnimationFrame(cuadro)
    }
  }, [ref])
}
