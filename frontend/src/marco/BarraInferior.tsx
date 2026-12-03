import { useEffect, useRef } from 'react'
import { NavLink } from 'react-router-dom'
import { useSesion } from '../sesion/contexto'
import { Icono, type NombreDeIcono } from './Icono'
import { useMenuMovil } from './menuMovil'

/**
 * La barra de pestañas, como en una app: lo mas usado al alcance del pulgar. Es la UNICA
 * navegacion del sitio: en el telefono flota abajo; en escritorio (y el iPad), arriba al centro
 * (CSS, 19-nov-2026). Por eso no hay un ancho con dos barras ni sin ninguna.
 *
 *   fuera de la sesion:  Inicio · Buscar · Entrar    · Mas
 *   dentro:              Inicio · Buscar · Mis citas · Guardados · Mas   (en escritorio, sin «Guardados»)
 *
 * «Mas» abre la hoja del menu (Cabecera.tsx, estado en menuMovil.ts): ahi esta todo
 * lo demas (comunas, oficios, la ficha del prestador, salir).
 * JQ-22 (2-dic-2026): con sesion, «Guardados» es la quinta pestaña SOLO en el telefono. Medido
 * en Chromium: a 360 px las cinco etiquetas caben en una linea («Guardados», 55 px en una pestaña
 * de 63); en la capsula de escritorio (472 px) no: «Guardados» se metia en la pestaña vecina
 * (con icono y texto en fila necesita unos 132 px, y cada una tendria 91). Ahi la capsula sigue
 * con cuatro y «Mis guardados» esta en la hoja «Mas».
 */
export function BarraInferior() {
  const { estado } = useSesion()
  const { abierto, alternar, cerrar } = useMenuMovil()
  const boton = useRef<HTMLButtonElement>(null)

  // Con la hoja abierta: Escape la cierra y devuelve el foco a «Mas» (si no, el foco queda en un
  // enlace que ya no existe); un toque fuera de la hoja y de «Mas» la cierra, como un popover.
  useEffect(() => {
    if (!abierto) return
    const alTeclear = (e: KeyboardEvent) => {
      if (e.key !== 'Escape') return
      cerrar()
      boton.current?.focus()
    }
    const alTocar = (e: PointerEvent) => {
      const donde = e.target as Node
      if (boton.current?.contains(donde) || document.getElementById('menu-movil')?.contains(donde)) return
      cerrar()
    }
    document.addEventListener('keydown', alTeclear)
    document.addEventListener('pointerdown', alTocar)
    return () => {
      document.removeEventListener('keydown', alTeclear)
      document.removeEventListener('pointerdown', alTocar)
    }
  }, [abierto, cerrar])

  const tercera: { a: string; texto: string; icono: NombreDeIcono } = estado === 'dentro'
    ? { a: '/mis-citas', texto: 'Mis citas', icono: 'calendario' }
    : { a: '/entrar', texto: 'Entrar', icono: 'usuario' }

  return (
    <nav className={estado === 'dentro' ? 'barra-inferior barra-inferior--cinco' : 'barra-inferior'} aria-label="Accesos rápidos">
      <Pestana a="/" texto="Inicio" icono="casa" />
      <Pestana a="/buscar" texto="Buscar" icono="lupa" />
      {/* Mientras la sesion se carga no se sabe cual va: se guarda el lugar para que nada salte. */}
      {estado === 'cargando' ? <span className="pestana pestana--hueco" aria-hidden="true" /> : <Pestana {...tercera} />}
      {estado === 'dentro' && <Pestana a="/mis-guardados" texto="Guardados" icono="corazon" soloMovil />}
      <button
        ref={boton} type="button" className="pestana" aria-expanded={abierto} aria-controls="menu-movil"
        onClick={alternar}
      >
        <span className="pestana-icono"><Icono nombre={abierto ? 'cerrar' : 'menu'} /></span>
        <span className="pestana-texto">{abierto ? 'Cerrar' : 'Más'}</span>
      </button>
    </nav>
  )
}

/** React Router no marca «/» como activa en otras rutas: «Inicio» solo se enciende en la portada. */
function Pestana({ a, texto, icono, soloMovil = false }: {
  a: string
  texto: string
  icono: NombreDeIcono
  /** La esconde el estilo en la capsula de escritorio (ver arriba). */
  soloMovil?: boolean
}) {
  return (
    <NavLink to={a} className={soloMovil ? 'pestana pestana--solo-movil' : 'pestana'}>
      <span className="pestana-icono"><Icono nombre={icono} /></span>
      <span className="pestana-texto">{texto}</span>
    </NavLink>
  )
}
