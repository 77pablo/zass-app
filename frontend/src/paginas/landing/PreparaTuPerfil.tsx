import { Link } from 'react-router-dom'
import { IconoRemix } from '../../marco/Icono'

/** Lo que conviene tener listo antes de crear el perfil. Textos pendientes de aprobacion de Joaquin. */
const ITEMS_PREPARA = [
  'Fotos de trabajos que hayas hecho',
  'Tus especialidades',
  'Las comunas donde atiendes',
  'Un teléfono o WhatsApp de contacto',
] as const

/**
 * Checklist «Prepara tu perfil». No guarda nada: es una ayuda para la persona, en su navegador.
 * Se dibuja dos veces en «Como funciona» (en la columna fija en escritorio y despues de los pasos en
 * el celular); el estado vive arriba para que las dos muestren lo mismo.
 */
export function PreparaTuPerfil({ marcados, alCambiar, className, id }: {
  marcados: readonly boolean[]; alCambiar: (i: number) => void; className: string; id: string
}) {
  const listo = ITEMS_PREPARA.every((_, i) => marcados[i] === true)
  return (
    <fieldset className={`landing-prepara ${className}`}>
      <legend className="landing-prepara-titulo">Prepara tu perfil</legend>
      <p className="landing-prepara-bajada">Marca lo que ya tienes listo.</p>
      <ul>
        {ITEMS_PREPARA.map((item, i) => (
          <li key={item}>
            <label>
              <input type="checkbox" checked={marcados[i] === true} onChange={() => alCambiar(i)} id={`${id}-${i}`} />
              <span className="landing-prepara-caja" aria-hidden="true"><IconoRemix nombre="check-line" /></span>
              <span>{item}</span>
            </label>
          </li>
        ))}
      </ul>
      <div className="landing-prepara-final" aria-live="polite">
        {listo && (
          <>
            <p><IconoRemix nombre="checkbox-circle-fill" className="landing-acento" /> Tienes lo necesario.</p>
            <Link to="/ofrecer-servicios" className="landing-boton landing-boton--chico">
              Crear mi perfil <IconoRemix nombre="arrow-right-line" className="landing-flecha" />
            </Link>
          </>
        )}
      </div>
    </fieldset>
  )
}
