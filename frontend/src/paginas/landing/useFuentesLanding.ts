import { useEffect } from 'react'

const HOJA = 'https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&family=Montserrat:wght@600;800;900&display=swap'
const ORIGENES = ['https://fonts.googleapis.com', 'https://fonts.gstatic.com']

/**
 * Montserrat (titulos) e Inter (texto), solo mientras se ve la portada nueva.
 *
 * No va en index.html a proposito: el resto del sitio usa la letra del sistema y no descarga
 * ninguna fuente (ver el comentario de index.html). Asi, quien no abre /nueva-portada no paga
 * la descarga. La CSP de public/_headers ya permite fonts.googleapis.com y fonts.gstatic.com.
 */
export function useFuentesLanding(): void {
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
