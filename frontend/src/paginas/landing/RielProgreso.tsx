/**
 * El riel del costado izquierdo (solo desde 1440 px, como en el diseno): una linea con marcas cada 25 %
 * que se llena y un punto que baja con el scroll. Decorativo: lee --landing-progreso.
 */
export function RielProgreso() {
  return (
    <div className="landing-riel" aria-hidden="true">
      <div className="landing-riel-linea">
        <span className="landing-riel-lleno" />
        {[0, 25, 50, 75, 100].map((p) => <span key={p} className="landing-riel-marca" style={{ top: `${p}%` }} />)}
        <span className="landing-riel-punto" />
      </div>
    </div>
  )
}
