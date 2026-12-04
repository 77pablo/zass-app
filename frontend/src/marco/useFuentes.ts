import { useEffect } from 'react'

const HOJA = 'https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&family=Montserrat:wght@600;700;800;900&display=swap'
const ORIGENES = ['https://fonts.googleapis.com', 'https://fonts.gstatic.com']

/**
 * Montserrat (titulos) e Inter (texto), las de la portada, para todo el sitio (estilo, parte 1).
 *
 * Antes solo las cargaba la portada y el resto usaba la letra del sistema. Ahora las pide la app al
 * montar (App.tsx): no van en index.html para no frenar el primer pintado; mientras llegan se ve
 * la letra del sistema (`display=swap`). La CSP de public/_headers ya permite fonts.googleapis.com
 * y fonts.gstatic.com.
 */
export function useFuentes(): void {
  useEffect(() => {
    const puestos: HTMLLinkElement[] = []
    const poner = (atributos: Record<string, string>) => {
      const link = document.createElement('link')
      for (const [k, v] of Object.entries(atributos)) link.setAttribute(k, v)
      document.head.appendChild(link)
      puestos.push(link)
    }
    for (const href of ORIGENES) {
      poner(href.includes('gstatic') ? { rel: 'preconnect', href, crossorigin: '' } : { rel: 'preconnect', href })
    }
    poner({ rel: 'stylesheet', href: HOJA })
    return () => { for (const link of puestos) link.remove() }
  }, [])
}
