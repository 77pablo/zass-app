import { useEffect, useState } from 'react'
import { buscarCatalogo, type ResultadoBusquedaCatalogo, type ServicioBuscado } from './catalogo'
import { buscarTexto, type PaginaDeTexto } from '../funciones/busqueda/servicio'

const ESPERA_MS = 280
const MINIMO = 2

// Lo ya preguntado en esta carga: volver a escribir lo mismo, o borrar una letra y ponerla de nuevo,
// no vuelve a la API. El limite publico es de 100 peticiones por 15 minutos por IP, y escribir es la
// forma mas facil de gastarlas.
const guardadoPersonas = new Map<string, PaginaDeTexto>()
const guardadoCatalogo = new Map<string, ResultadoBusquedaCatalogo>()
const MAXIMO_GUARDADO = 60

/** Para las pruebas: cada una parte sin lo que dejo la anterior. */
export function olvidarSugerencias(): void {
  guardadoPersonas.clear()
  guardadoCatalogo.clear()
}

export interface Sugerencias {
  /** Las primeras personas que coinciden con lo escrito. */
  personas: PaginaDeTexto['resultados']
  /** Cuantas coinciden en total. */
  total: number
  /** Servicios del catalogo que coinciden con lo escrito. */
  servicios: ServicioBuscado[]
  /** Hay texto suficiente y todavia no llega la respuesta de ESE texto. */
  cargando: boolean
  error: boolean
}

interface Estado {
  q: string
  pagina: PaginaDeTexto | null
  catalogo: ResultadoBusquedaCatalogo | null
}

/**
 * Las sugerencias de la barra mientras se escribe. Espera un instante a que la persona deje de
 * teclear, y descarta la respuesta de lo que ya no es lo escrito: sin eso, la respuesta lenta de
 * «abo» pisaria a la de «abogado».
 *
 * Busca personas (API-63) y catalogo de servicios/rubros (API-88) en paralelo.
 */
export function useSugerencias(texto: string, cuantas = 5): Sugerencias {
  const q = texto.trim()
  const [estado, setEstado] = useState<Estado | null>(null)

  useEffect(() => {
    if (q.length < MINIMO) return
    const clave = q.toLowerCase()

    const previoPersonas = guardadoPersonas.get(clave)
    const previoCatalogo = guardadoCatalogo.get(clave)
    if (previoPersonas && previoCatalogo) {
      const t = setTimeout(() => setEstado({ q, pagina: previoPersonas, catalogo: previoCatalogo }), 0)
      return () => clearTimeout(t)
    }

    let vigente = true
    const t = setTimeout(() => {
      Promise.all([
        previoPersonas ?? buscarTexto({ q }),
        previoCatalogo ?? buscarCatalogo(q),
      ])
        .then(([pagina, catalogo]) => {
          if (guardadoPersonas.size >= MAXIMO_GUARDADO) guardadoPersonas.clear()
          if (guardadoCatalogo.size >= MAXIMO_GUARDADO) guardadoCatalogo.clear()
          guardadoPersonas.set(clave, pagina)
          guardadoCatalogo.set(clave, catalogo)
          if (vigente) setEstado({ q, pagina, catalogo })
        })
        .catch(() => { if (vigente) setEstado({ q, pagina: null, catalogo: null }) })
    }, ESPERA_MS)
    return () => { vigente = false; clearTimeout(t) }
  }, [q])

  const listo = estado !== null && estado.q === q
  return {
    personas: listo && estado.pagina ? estado.pagina.resultados.slice(0, cuantas) : [],
    total: listo && estado.pagina ? estado.pagina.total : 0,
    servicios: listo && estado.catalogo ? estado.catalogo.servicios : [],
    cargando: q.length >= MINIMO && !listo,
    error: listo && estado.pagina === null,
  }
}
