import type { CSSProperties } from 'react'

/*
 * Esqueletos: bloques con la forma de lo que va a llegar, en vez de «Cargando…».
 *
 * Por que: un «Cargando…» solo dice «espera»; un esqueleto dice QUE viene y DONDE, y como mide
 * lo mismo que el contenido, la pantalla no salta cuando llega. El brillo es una respiracion
 * suave (opacidad), no un barrido con degradado: la guia v3 prohibe los degradados. Con
 * «reducir movimiento» se queda quieto (regla global en index.css).
 *
 * Son SOLO para la vista (aria-hidden). Lo que oye un lector de pantalla lo pone quien los usa,
 * con un `role="status"` y su texto («Buscando…», «Cargando tus citas…»).
 */

/**
 * Un bloque gris. `ancho` y `alto` en cualquier unidad CSS; `forma="circulo"` es el redondo de un
 * avatar. JQ-24: `clase` suma clases del contenido real (p. ej. `monograma--g`), para que el hueso
 * tome su medida de la hoja, con sus media queries, en vez de repetirla aquí; sin `ancho` ni `alto`
 * explícitos, manda la hoja.
 */
export function Hueso({ ancho, alto, forma = 'linea', clase }: {
  ancho?: string; alto?: string; forma?: 'linea' | 'circulo' | 'pildora'; clase?: string
}) {
  const estilo: CSSProperties = clase
    ? { width: ancho, height: alto }
    : { width: ancho ?? '100%', height: alto ?? '1em' }
  return <span className={`esqueleto esqueleto--${forma}${clase ? ` ${clase}` : ''}`} style={estilo} aria-hidden="true" />
}

/**
 * La tarjeta de una persona mientras se busca. Usa las MISMAS clases que TarjetaPersona
 * (tarjeta-cabeza, fila-etiquetas, tarjeta-ver): asi mide lo mismo y no hay salto al llegar.
 */
export function TarjetaPersonaEsqueleto() {
  return (
    <div className="tarjeta-persona tarjeta-persona--esqueleto" aria-hidden="true">
      <div className="tarjeta-cabeza">
        <Hueso forma="circulo" ancho="60px" alto="60px" />
        <div className="esqueleto-columna">
          <Hueso ancho="9.5rem" alto="1.35rem" />
          <Hueso ancho="7rem" alto="0.95rem" />
        </div>
      </div>
      {/* Tres etiquetas, como la tarjeta tipica (verificado, zona y reputacion): en un telefono
          bajan a una segunda fila, igual que las de verdad. Medido el 18-nov: 243 px las dos. */}
      <div className="fila-etiquetas">
        <Hueso forma="pildora" ancho="6.4rem" alto="1.95rem" />
        <Hueso forma="pildora" ancho="5.6rem" alto="1.95rem" />
        <Hueso forma="pildora" ancho="9.6rem" alto="1.95rem" />
      </div>
      <span className="tarjeta-ver">
        <Hueso ancho="6.5rem" alto="1.7rem" />
        <Hueso ancho="5rem" alto="1.1rem" />
      </span>
    </div>
  )
}

/**
 * Los resultados de una busqueda: el recuento de arriba («corredora · 3 personas · …», que en un
 * telefono ocupa dos lineas) y las tarjetas, en la misma rejilla y con el mismo espacio entre
 * ellos (`.resultados-cuenta + .tarjetas-rejilla`). Asi, al llegar, las tarjetas caen donde ya
 * estaban sus esqueletos.
 */
export function ResultadosEsqueleto({ cuantas = 3 }: { cuantas?: number }) {
  return (
    <>
      <div className="resultados-cuenta resultados-cuenta--esqueleto" aria-hidden="true">
        <Hueso ancho="min(100%, 22rem)" alto="1.2rem" />
        <Hueso ancho="9rem" alto="1.2rem" />
      </div>
      <ul className="tarjetas-rejilla tarjetas-rejilla--esqueleto" aria-hidden="true">
        {Array.from({ length: cuantas }, (_, i) => <li key={i}><TarjetaPersonaEsqueleto /></li>)}
      </ul>
    </>
  )
}

/**
 * Para las pantallas del panel (mis citas, mi agenda, mi ficha…): bloques con forma de
 * tarjeta de lista. No sabe que pantalla es, asi que es una forma general: un titulo de
 * seccion y tres tarjetas de dos lineas.
 */
export function ListaEsqueleto({ filas = 3 }: { filas?: number }) {
  return (
    <div className="lista-esqueleto" aria-hidden="true">
      <Hueso ancho="11rem" alto="1.6rem" />
      {Array.from({ length: filas }, (_, i) => (
        <div key={i} className="lista-esqueleto-fila">
          <Hueso ancho="65%" alto="1.1rem" />
          <Hueso ancho="40%" alto="0.95rem" />
        </div>
      ))}
    </div>
  )
}

/**
 * JQ-24. La ficha pública de un prestador mientras llega: la MISMA rejilla y las mismas clases que
 * Ficha.tsx (`ficha-rejilla` con `persona`, `lateral` y `ficha-cuerpo`), así que en el teléfono
 * va en una columna y en escritorio el contacto queda a la derecha, donde va a aparecer. El círculo
 * usa `monograma--g`: 96 px en escritorio y 88 en el teléfono, como la foto de verdad.
 */
export function FichaEsqueleto() {
  return (
    <div className="ficha-rejilla ficha-rejilla--esqueleto" aria-hidden="true">
      <div className="persona">
        <Hueso forma="circulo" clase="monograma--g" />
        <div className="esqueleto-columna persona-esqueleto">
          <Hueso ancho="min(100%, 18rem)" alto="clamp(2rem, 5.3vw, 3.45rem)" />
          <Hueso ancho="10rem" alto="1.1rem" />
          <Hueso forma="pildora" ancho="8rem" alto="1.6rem" />
          <Hueso forma="pildora" ancho="8rem" alto="44px" />
        </div>
      </div>
      <div className="lateral">
        <div className="lateral-caja esqueleto-columna">
          <Hueso ancho="11rem" alto="1.5rem" />
          <Hueso alto="50px" />
          <Hueso alto="50px" />
          <Hueso alto="50px" />
        </div>
      </div>
      <div className="ficha-cuerpo">
        {[0, 1].map((i) => (
          <div key={i} className="bloque esqueleto-columna">
            <Hueso ancho="9rem" alto="1.5rem" />
            <Hueso ancho="95%" />
            <Hueso ancho="80%" />
            <Hueso ancho="60%" />
          </div>
        ))}
      </div>
    </div>
  )
}
