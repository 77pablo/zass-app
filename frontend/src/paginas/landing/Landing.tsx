import { useMeta } from '../../marco/useMeta'
import { useTitulo } from '../../marco/useTitulo'
import { CabeceraLanding } from './CabeceraLanding'
import { ComoFunciona } from './ComoFunciona'
import { Hero } from './Hero'
import { PieLanding } from './PieLanding'
import { PlanFundador } from './PlanFundador'
import { PreguntasFrecuentes } from './PreguntasFrecuentes'
import { Servicios } from './Servicios'
import { TarjetaNfc } from './TarjetaNfc'
import { TuPerfil } from './TuPerfil'
import { useFuentesLanding } from './useFuentesLanding'
import './landing.css'

/**
 * La portada nueva, para trabajadores independientes (fase 1). Vive en /nueva-portada, fuera de
 * Marco: trae su propia cabecera y su propio pie. No reemplaza a / todavia; por eso va con noindex,
 * para que los buscadores no vean dos portadas.
 */
export function Landing() {
  useTitulo('Tu perfil profesional para ofrecer servicios')
  useMeta({
    descripcion: 'Crea tu perfil profesional en ZASS! y prepárate para conectar con clientes de tu ciudad. Plan Fundador para trabajadores independientes de La Araucanía.',
    noindex: true,
  })
  useFuentesLanding()

  return (
    <div className="landing">
      <a className="landing-saltar" href="#contenido">Saltar al contenido</a>
      <CabeceraLanding />
      <main id="contenido">
        <Hero />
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
