import { useRef } from 'react'
import { useMeta } from '../../marco/useMeta'
import { useTitulo } from '../../marco/useTitulo'
import { CabeceraLanding } from './CabeceraLanding'
import { ComoFunciona } from './ComoFunciona'
import { Ecosistema } from './Ecosistema'
import { Hero } from './Hero'
import { PieLanding } from './PieLanding'
import { PlanFundador } from './PlanFundador'
import { PreguntasFrecuentes } from './PreguntasFrecuentes'
import { RielProgreso } from './RielProgreso'
import { Servicios } from './Servicios'
import { TarjetaNfc } from './TarjetaNfc'
import { TuPerfil } from './TuPerfil'
import { useFuentesLanding } from './useFuentesLanding'
import { useProgresoScroll } from './useProgresoScroll'
import './landing.css'

/**
 * La portada del sitio (/), para trabajadores independientes (fase 1). Va fuera de Marco: trae su
 * propia cabecera y su propio pie. /nueva-portada, donde vivio mientras se revisaba, redirige aqui.
 * Sin noindex: ahora es la pagina principal y los buscadores tienen que verla.
 */
export function Landing() {
  useTitulo('Tu perfil profesional para ofrecer servicios')
  useMeta({
    descripcion: 'Crea tu perfil profesional en ZASS! y prepárate para conectar con clientes de tu ciudad. Plan Fundador para trabajadores independientes de La Araucanía.',
  })
  useFuentesLanding()
  const raiz = useRef<HTMLDivElement>(null)
  useProgresoScroll(raiz)

  return (
    <div className="landing" ref={raiz}>
      <a className="landing-saltar" href="#contenido">Saltar al contenido</a>
      <CabeceraLanding />
      <RielProgreso />
      <main id="contenido">
        <Hero />
        <Ecosistema />
        <ComoFunciona />
        <Servicios />
        <TuPerfil />
        <TarjetaNfc />
        <PlanFundador />
        <PreguntasFrecuentes />
      </main>
      <PieLanding />
    </div>
  )
}
