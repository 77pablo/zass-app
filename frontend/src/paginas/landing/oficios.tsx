import type { ReactNode } from 'react'

/**
 * Los oficios de la seccion Servicios, con sus iconos de linea (dibujados para este diseno; no son
 * de Remix). Las piezas con clase landing-ic-* se animan al pasar el puntero por la tarjeta.
 */
export const OFICIOS: { nombre: string; descripcion: string; icono: ReactNode }[] = [
  {
    nombre: 'Gasfitería',
    descripcion: 'Fugas, cañerías, grifería e instalaciones sanitarias.',
    icono: <><path d="M5 29h9a6 6 0 0 0 6-6v-9" /><path d="M5 26v6M20 11v3" className="landing-ic landing-ic-flow" /><path d="M31 9c2.4 2.9 3.6 4.6 3.6 6.1a3.6 3.6 0 1 1-7.2 0c0-1.5 1.2-3.2 3.6-6.1Z" /><path d="M25 22h7" className="landing-ic" /></>,
  },
  {
    nombre: 'Electricidad',
    descripcion: 'Enchufes, iluminación e instalaciones.',
    icono: <><path d="M23 5 12 22h7l-2 13 11-17h-7l2-13Z" /><circle cx="7" cy="11" r="2" className="landing-ic landing-ic-pop" /><circle cx="33" cy="30" r="2" className="landing-ic landing-ic-pop" /></>,
  },
  {
    nombre: 'Carpintería',
    descripcion: 'Muebles, puertas y estructuras de madera.',
    icono: <><path d="M8 13h12v7H8z" /><path d="M8 17H5M20 20l2 3" /><path d="M22 23v13" className="landing-ic landing-ic-flow" /><path d="M18 33h8" /></>,
  },
  {
    nombre: 'Jardinería',
    descripcion: 'Poda, mantención y áreas verdes.',
    icono: <><path d="M30 8c-11 0-18 6-18 16 10 0 18-6 18-16Z" /><path d="M12 24c4-4 9-7 14-11" className="landing-ic landing-ic-flow" /><path d="M12 24v10" /><path d="M25 30c4 0 7-2 7-6" className="landing-ic" /></>,
  },
  {
    nombre: 'Pintura',
    descripcion: 'Interior, exterior y terminaciones.',
    icono: <><path d="M8 8h15v8H8z" /><path d="M23 11h8v9h-8" /><path d="M27 20v5" className="landing-ic landing-ic-flow" /><path d="M24 25h6v10h-6z" /></>,
  },
  {
    nombre: 'Construcción',
    descripcion: 'Remodelaciones, albañilería y obras menores.',
    icono: <><path d="M20 6l9 8H11z" /><path d="M20 14v5" /><path d="M6 24h28v11H6z" /><path d="M6 28.5h28M20 24v11M13 24v4.5M27 24v4.5M13 28.5V35M27 28.5V35" className="landing-ic" /></>,
  },
  {
    nombre: 'Limpieza',
    descripcion: 'Hogares, oficinas y espacios.',
    icono: <><path d="M13 14h9v20h-9z" /><path d="M22 18h6V9h-6M18 14V8h5" /><path d="M28 24l2 2M31 20l1 1M30 29l2 2" className="landing-ic landing-ic-pop" /><path d="M15 20h5" className="landing-ic landing-ic-flow" /></>,
  },
  {
    nombre: 'Cerrajería',
    descripcion: 'Cerraduras, puertas y accesorios.',
    icono: <><path d="M12 20h16v14H12z" /><path d="M16 20v-5a4 4 0 0 1 8 0v5" /><circle cx="20" cy="25" r="2" className="landing-ic landing-ic-pop" /><path d="M20 27v3" /></>,
  },
  {
    nombre: 'Soldadura',
    descripcion: 'Estructuras y reparaciones metálicas.',
    icono: <><path d="M8 30l9-9 6 6-9 9z" /><path d="M17 21l5-6" className="landing-ic landing-ic-flow" /><path d="M26 7l4 2M28 13l4-1M21 8l1-4" className="landing-ic landing-ic-spark" /><circle cx="27" cy="15" r="1" /></>,
  },
  {
    nombre: 'Techumbre',
    descripcion: 'Reparación y mantenimiento de techos.',
    icono: <><path d="M5 22 20 8l15 14" /><path d="M11 22l9-8 9 8" /><path d="M12 28h5M19 28h5M26 28h3" className="landing-ic landing-ic-flow" /><path d="M8 34h24" /></>,
  },
  {
    nombre: 'Reparaciones',
    descripcion: 'Arreglos y mantenimiento general.',
    icono: <><path d="M8 32l12-12" className="landing-ic landing-ic-flow" /><path d="M6 34l4-1 1-4-4 1z" /><path d="M28 8a7 7 0 0 0-6 11l-2 2 4 4 2-2a7 7 0 0 0-1-13l-3 3 5 5" /></>,
  },
  {
    nombre: 'Instalaciones',
    descripcion: 'Montaje de elementos del hogar.',
    icono: <><path d="M10 12h22v14H10z" /><path d="M21 26v7M14 34h14" /><path d="M6 12v14M6 18h4M6 22h4" className="landing-ic landing-ic-flow" /></>,
  },
]
