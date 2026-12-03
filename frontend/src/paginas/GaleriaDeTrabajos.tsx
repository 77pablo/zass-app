import { useEffect, useRef, useState, type KeyboardEvent } from 'react'
import { textoAlternativo } from '../funciones/perfil/fotosDeTrabajo'
import { Icono } from '../marco/Icono'

/**
 * JQ-18. Las fotos de trabajos en la ficha publica. Vienen ya ordenadas y cortadas en el tope del
 * plan por el servidor (API-77): aqui no se cuenta nada. Cada miniatura es un boton que abre la
 * foto en grande en un <dialog> nativo: el foco entra en «Cerrar», el navegador lo atrapa adentro y
 * Escape lo cierra; al cerrar, el foco vuelve a la miniatura. Con las flechas se pasa a la
 * anterior o la siguiente.
 * (Textos PROPUESTOS: los aprueba Joaquin.)
 */
export function GaleriaDeTrabajos({ nombre, oficio = null, fotos }: {
  nombre: string
  /** El oficio como se ve en la cabecera de la ficha («Gasfitería»), si la persona tiene uno. */
  oficio?: string | null
  fotos: { url: string }[]
}) {
  const [abierta, setAbierta] = useState<number | null>(null)
  const dialogo = useRef<HTMLDialogElement>(null)
  const miniaturas = useRef<(HTMLButtonElement | null)[]>([])
  const ultima = useRef<number>(0)
  const cerrar = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    const d = dialogo.current
    if (!d) return
    // El foco se pone aqui y no con autoFocus: autoFocus corre al montar, cuando el <dialog>
    // todavia esta cerrado, y el foco no entraria. Sin foco adentro, las flechas no llegan.
    if (abierta !== null && !d.open) { d.showModal(); cerrar.current?.focus() }
    if (abierta === null && d.open) d.close()
  }, [abierta])

  if (fotos.length === 0) return null
  const total = fotos.length

  function abrir(i: number) {
    ultima.current = i
    setAbierta(i)
  }

  function alCerrar() {
    setAbierta(null)
    miniaturas.current[ultima.current]?.focus()
  }

  function pasar(hacia: -1 | 1) {
    setAbierta((i) => {
      if (i === null) return i
      const siguiente = (i + hacia + total) % total
      ultima.current = siguiente
      return siguiente
    })
  }

  function teclas(e: KeyboardEvent<HTMLDialogElement>) {
    if (total < 2) return
    if (e.key === 'ArrowLeft') { e.preventDefault(); pasar(-1) }
    if (e.key === 'ArrowRight') { e.preventDefault(); pasar(1) }
  }

  const primera = nombre.split(' ')[0]

  return (
    <section className="bloque" aria-labelledby="trabajos-titulo">
      <h2 id="trabajos-titulo">Trabajos de {primera}</h2>
      <ul className="galeria-trabajos">
        {fotos.map((f, i) => (
          <li key={f.url}>
            <button
              type="button" className="galeria-miniatura" onClick={() => abrir(i)}
              ref={(el) => { miniaturas.current[i] = el }}
            >
              <img src={f.url} alt={textoAlternativo(nombre, oficio, i, total)} loading="lazy" />
              {/* El espacio FUERA del texto oculto: dentro, el nombre quedaba «…foto 1 de 3(ver en grande)». */}
              {' '}<span className="solo-lector">(ver en grande)</span>
            </button>
          </li>
        ))}
      </ul>

      <dialog
        ref={dialogo} className="galeria-visor" aria-label={`Trabajos de ${nombre}`}
        onClose={alCerrar} onKeyDown={teclas}
      >
        {abierta !== null && (
          <>
            <img src={fotos[abierta].url} alt={textoAlternativo(nombre, oficio, abierta, total)} />
            <div className="galeria-visor-barra">
              {total > 1 && (
                <button type="button" className="boton boton--chico" onClick={() => pasar(-1)}>
                  Anterior
                </button>
              )}
              <span className="letra-chica" aria-live="polite">{abierta + 1} de {total}</span>
              {total > 1 && (
                <button type="button" className="boton boton--chico" onClick={() => pasar(1)}>
                  Siguiente
                </button>
              )}
              <button ref={cerrar} type="button" className="boton boton--chico" onClick={() => setAbierta(null)}>
                <Icono nombre="cerrar" />Cerrar
              </button>
            </div>
          </>
        )}
      </dialog>
    </section>
  )
}
