import { lazy, Suspense, type ReactNode } from 'react'
import { Navigate, Route, Routes } from 'react-router-dom'
import { Marco } from './marco/Marco'
import { PaginaCargando } from './marco/PaginaCargando'
import { useFuentes } from './marco/useFuentes'
import { Comunas } from './paginas/Comunas'
import { CrearCuenta } from './paginas/CrearCuenta'
import { DejarResena } from './paginas/DejarResena'
import { Entrar } from './paginas/Entrar'
import { Ficha } from './paginas/Ficha'
import { MisCitas } from './paginas/MisCitas'
import { MisGuardados } from './paginas/MisGuardados'
import { Avisos } from './paginas/Avisos'
import { NoEncontrada } from './paginas/NoEncontrada'
import { Oficios } from './paginas/Oficios'
import { PaginaBuscar } from './paginas/PaginaBuscar'
import { Privacidad } from './paginas/Privacidad'
import { Profesionales } from './paginas/Profesionales'
import { PagoSimulado } from './paginas/PagoSimulado'
import { Planes, PlanesListo } from './paginas/Planes'
import { ResenasDelPrestador } from './paginas/ResenasDelPrestador'
import { Terminos } from './paginas/Terminos'
import { RecuperarContrasena, RestablecerContrasena, VerificarCorreo } from './paginas/Recuperacion'
import { AvisoDeTarjeta, TarjetaEnMayusculas } from './paginas/AvisoDeTarjeta'

/*
 * JQ-25. Lo que no necesita quien entra por primera vez se baja recién cuando se abre: el panel
 * interno, la cuenta y la verificación en dos pasos, las tarjetas y el panel del prestador. Cada `lazy` es un archivo
 * aparte en el build (`npm run build` lo lista), y el bundle principal deja de cargar con ellos.
 *
 * Las páginas exportan con nombre, no `default`: el `.then` lo adapta a lo que pide `lazy`.
 */
const PuertaInterna = lazy(() => import('./paginas/PanelInterno').then((m) => ({ default: m.PuertaInterna })))
const IndiceInterno = lazy(() => import('./paginas/PanelInterno').then((m) => ({ default: m.IndiceInterno })))
const SoloSeccion = lazy(() => import('./paginas/PanelInterno').then((m) => ({ default: m.SoloSeccion })))
const MesaDeVerificacion = lazy(() => import('./paginas/MesaDeVerificacion').then((m) => ({ default: m.MesaDeVerificacion })))
const ReportesDeResenas = lazy(() => import('./paginas/ReportesDeResenas').then((m) => ({ default: m.ReportesDeResenas })))
const Indicadores = lazy(() => import('./paginas/Indicadores').then((m) => ({ default: m.Indicadores })))
const EmitirTarjetas = lazy(() => import('./paginas/EmitirTarjetas').then((m) => ({ default: m.EmitirTarjetas })))
const Cupones = lazy(() => import('./paginas/Cupones').then((m) => ({ default: m.Cupones })))
const Auditoria = lazy(() => import('./paginas/Auditoria').then((m) => ({ default: m.Auditoria })))
const QuitarVerificacion = lazy(() => import('./paginas/QuitarVerificacion').then((m) => ({ default: m.QuitarVerificacion })))
const LiberarRut = lazy(() => import('./paginas/LiberarRut').then((m) => ({ default: m.LiberarRut })))
const MiCuenta = lazy(() => import('./paginas/MiCuenta').then((m) => ({ default: m.MiCuenta })))
const MiSeguridad = lazy(() => import('./paginas/MiSeguridad').then((m) => ({ default: m.MiSeguridad })))
const NoFuiYo = lazy(() => import('./paginas/NoFuiYo').then((m) => ({ default: m.NoFuiYo })))
const MisTarjetas = lazy(() => import('./paginas/MisTarjetas').then((m) => ({ default: m.MisTarjetas })))
const ActivarTarjeta = lazy(() => import('./paginas/ActivarTarjeta').then((m) => ({ default: m.ActivarTarjeta })))
const MiFicha = lazy(() => import('./paginas/MiFicha').then((m) => ({ default: m.MiFicha })))
const MiAgenda = lazy(() => import('./paginas/MiAgenda').then((m) => ({ default: m.MiAgenda })))
const MiActividad = lazy(() => import('./paginas/MiActividad').then((m) => ({ default: m.MiActividad })))
const MisResenas = lazy(() => import('./paginas/MisResenas').then((m) => ({ default: m.MisResenas })))
const OfrecerServicios = lazy(() => import('./paginas/OfrecerServicios').then((m) => ({ default: m.OfrecerServicios })))

/*
 * Mientras baja el archivo de la página, el mismo «Cargando…» con esqueleto de cualquier
 * pantalla (cuando exista JQ-24, su esqueleto). El título es genérico a propósito: es el mismo que
 * usa PuertaInterna, que no puede nombrar al panel antes de saber quién eres. Va POR RUTA, no
 * alrededor de <Routes>, para que la cabecera del Marco no desaparezca mientras tanto.
 */
function Perezosa({ children }: { children: ReactNode }) {
  return <Suspense fallback={<PaginaCargando titulo="Cargando…" />}>{children}</Suspense>
}

const Landing = lazy(() => import('./paginas/landing/Landing').then((m) => ({ default: m.Landing })))

function CargandoLanding() {
  return <div className="landing-cargando" aria-busy="true" style={{ position: 'fixed', inset: 0, background: 'oklch(.21 .025 235)' }} />
}

/**
 * Un sitio de varias paginas, no una pagina larga: cada seccion vive en su propia ruta y se
 * abre desde las demas. Las rutas son las direcciones que alguien puede compartir.
 */
export function App() {
  // Montserrat e Inter, las de la portada, en todo el sitio.
  useFuentes()
  return (
    <Routes>
      <Route index element={<Suspense fallback={<CargandoLanding />}><Landing /></Suspense>} />
      <Route path="nueva-portada" element={<Navigate to="/" replace />} />
      <Route element={<Marco />}>
        <Route path="buscar" element={<PaginaBuscar />} />
        <Route path="prestadores/:slug" element={<Ficha />} />
        {/* S5: leer lo que dicen es publico; escribir una reseña pide cuenta y elegibilidad (CU-16). */}
        <Route path="prestadores/:slug/resenas" element={<ResenasDelPrestador />} />
        <Route path="prestadores/:slug/resena" element={<DejarResena />} />
        <Route path="comunas" element={<Comunas />} />
        {/* La pagina se llamaba «barrios» cuando solo existia Temuco: los enlaces viejos siguen funcionando. */}
        <Route path="barrios" element={<Navigate to="/comunas" replace />} />
        <Route path="oficios" element={<Oficios />} />
        <Route path="profesionales" element={<Profesionales />} />
        <Route path="planes" element={<Planes />} />
        <Route path="planes/listo" element={<PlanesListo />} />
        <Route path="pago/inscripcion" element={<PagoSimulado />} />
        <Route path="terminos" element={<Terminos />} />
        <Route path="privacidad" element={<Privacidad />} />
        <Route path="entrar" element={<Entrar />} />
        <Route path="crear-cuenta" element={<CrearCuenta />} />
        <Route path="mi-ficha" element={<Perezosa><MiFicha /></Perezosa>} />
        <Route path="mi-agenda" element={<Perezosa><MiAgenda /></Perezosa>} />
        <Route path="mis-citas" element={<MisCitas />} />
        {/* CS-16: sin esta ruta, la ventana de 72 h para editar una reseña no se puede alcanzar. */}
        <Route path="mis-resenas" element={<Perezosa><MisResenas /></Perezosa>} />
        <Route path="mis-tarjetas" element={<Perezosa><MisTarjetas /></Perezosa>} />
        <Route path="mi-actividad" element={<Perezosa><MiActividad /></Perezosa>} />
        {/* CS-04: eliminar la cuenta. La API existia; la pantalla no (Ley 21.719, derecho de supresion). */}
        <Route path="mi-cuenta" element={<Perezosa><MiCuenta /></Perezosa>} />
        {/* CS-08 y CU-04: la gente guardada y lo que la persona suele buscar. */}
        <Route path="mis-guardados" element={<MisGuardados />} />
        {/* ES-3: activar los avisos push en este navegador. En ES-4 pasa a «Mi cuenta». */}
        <Route path="avisos" element={<Avisos />} />
        <Route path="mi-cuenta/seguridad" element={<Perezosa><MiSeguridad /></Perezosa>} />
        <Route path="ofrecer-servicios" element={<Perezosa><OfrecerServicios /></Perezosa>} />
        <Route path="verificar-correo" element={<VerificarCorreo />} />
        <Route path="recuperar-contrasena" element={<RecuperarContrasena />} />
        <Route path="restablecer-contrasena" element={<RestablecerContrasena />} />
        {/* API-85 (25-nov-2026): el enlace «No fui yo» del correo de activación de la verificación. */}
        <Route path="no-fui-yo" element={<Perezosa><NoFuiYo /></Perezosa>} />
        <Route path="tarjeta/no-valida" element={<AvisoDeTarjeta aviso="no-valida" />} />
        <Route path="tarjeta/no-disponible" element={<AvisoDeTarjeta aviso="no-disponible" />} />
        <Route path="tarjeta/sin-activar" element={<AvisoDeTarjeta aviso="sin-activar" />} />
        {/* CU-19: API-54 trae aqui una tarjeta emitida, con su segmento, para activarla. */}
        <Route path="tarjeta/sin-activar/:segmento" element={<Perezosa><ActivarTarjeta /></Perezosa>} />
        <Route path="t/:segmento" element={<TarjetaEnMayusculas />} />
        {/* JQ-11/12: sin un rol interno, todo /interno responde como una página que no existe; y cada
            sección, sin el rol que pide su API. */}
        <Route path="interno" element={<Perezosa><PuertaInterna /></Perezosa>}>
          <Route index element={<Perezosa><IndiceInterno /></Perezosa>} />
          <Route path="verificacion" element={<Perezosa><SoloSeccion seccion="verificacion"><MesaDeVerificacion /></SoloSeccion></Perezosa>} />
          <Route path="reportes" element={<Perezosa><SoloSeccion seccion="moderacion"><ReportesDeResenas /></SoloSeccion></Perezosa>} />
          <Route path="indicadores" element={<Perezosa><SoloSeccion seccion="administracion"><Indicadores /></SoloSeccion></Perezosa>} />
          <Route path="tarjetas" element={<Perezosa><SoloSeccion seccion="administracion"><EmitirTarjetas /></SoloSeccion></Perezosa>} />
          <Route path="auditoria" element={<Perezosa><SoloSeccion seccion="administracion"><Auditoria /></SoloSeccion></Perezosa>} />
          <Route path="cupones" element={<Perezosa><SoloSeccion seccion="administracion"><Cupones /></SoloSeccion></Perezosa>} />
          <Route path="quitar-verificacion" element={<Perezosa><SoloSeccion seccion="administracion"><QuitarVerificacion /></SoloSeccion></Perezosa>} />
          <Route path="liberar-rut" element={<Perezosa><SoloSeccion seccion="administracion"><LiberarRut /></SoloSeccion></Perezosa>} />
          <Route path="*" element={<NoEncontrada />} />
        </Route>
        <Route path="*" element={<NoEncontrada />} />
      </Route>
    </Routes>
  )
}
