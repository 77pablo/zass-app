import { lazy, Suspense, type ReactNode } from 'react'
import { Navigate, Route, Routes } from 'react-router-dom'
import { Marco } from './marco/Marco'
import { PaginaCargando } from './marco/PaginaCargando'
import { useFuentes } from './marco/useFuentes'
import { NoEncontrada } from './paginas/NoEncontrada'
import { AvisoDeTarjeta, TarjetaEnMayusculas } from './paginas/AvisoDeTarjeta'

/*
 * JQ-25. Cada página se carga cuando se abre, no al arrancar. El bundle principal queda con React,
 * react-router, el Marco y poco más; todo lo demás baja bajo demanda. `lazy` necesita un `default
 * export`, y las páginas exportan con nombre: el `.then` hace el puente.
 */
const L = <T,>(load: () => Promise<{ [k: string]: T }>, name: string) =>
  lazy(() => load().then((m) => ({ default: (m as Record<string, T>)[name] as T })))

// Páginas públicas
const PaginaBuscar = L(() => import('./paginas/PaginaBuscar'), 'PaginaBuscar')
const Ficha = L(() => import('./paginas/Ficha'), 'Ficha')
const ResenasDelPrestador = L(() => import('./paginas/ResenasDelPrestador'), 'ResenasDelPrestador')
const DejarResena = L(() => import('./paginas/DejarResena'), 'DejarResena')
const Comunas = L(() => import('./paginas/Comunas'), 'Comunas')
const Oficios = L(() => import('./paginas/Oficios'), 'Oficios')
const Profesionales = L(() => import('./paginas/Profesionales'), 'Profesionales')
const Planes = L(() => import('./paginas/Planes'), 'Planes')
const PlanesListo = L(() => import('./paginas/Planes'), 'PlanesListo')
const PagoSimulado = L(() => import('./paginas/PagoSimulado'), 'PagoSimulado')
const Terminos = L(() => import('./paginas/Terminos'), 'Terminos')
const Privacidad = L(() => import('./paginas/Privacidad'), 'Privacidad')

// Sesión y cuenta
const Entrar = L(() => import('./paginas/Entrar'), 'Entrar')
const CrearCuenta = L(() => import('./paginas/CrearCuenta'), 'CrearCuenta')
const RecuperarContrasena = L(() => import('./paginas/Recuperacion'), 'RecuperarContrasena')
const RestablecerContrasena = L(() => import('./paginas/Recuperacion'), 'RestablecerContrasena')
const VerificarCorreo = L(() => import('./paginas/Recuperacion'), 'VerificarCorreo')
const MiCuenta = L(() => import('./paginas/MiCuenta'), 'MiCuenta')
const MiSeguridad = L(() => import('./paginas/MiSeguridad'), 'MiSeguridad')
const NoFuiYo = L(() => import('./paginas/NoFuiYo'), 'NoFuiYo')

// Área del usuario
const MisCitas = L(() => import('./paginas/MisCitas'), 'MisCitas')
const MisGuardados = L(() => import('./paginas/MisGuardados'), 'MisGuardados')
const Avisos = L(() => import('./paginas/Avisos'), 'Avisos')
const MisResenas = L(() => import('./paginas/MisResenas'), 'MisResenas')
const MisTarjetas = L(() => import('./paginas/MisTarjetas'), 'MisTarjetas')
const MiActividad = L(() => import('./paginas/MiActividad'), 'MiActividad')
const ActivarTarjeta = L(() => import('./paginas/ActivarTarjeta'), 'ActivarTarjeta')

// Prestador
const MiFicha = L(() => import('./paginas/MiFicha'), 'MiFicha')
const MiAgenda = L(() => import('./paginas/MiAgenda'), 'MiAgenda')
const OfrecerServicios = L(() => import('./paginas/OfrecerServicios'), 'OfrecerServicios')

// Panel interno
const PuertaInterna = L(() => import('./paginas/PanelInterno'), 'PuertaInterna')
const IndiceInterno = L(() => import('./paginas/PanelInterno'), 'IndiceInterno')
const SoloSeccion = L(() => import('./paginas/PanelInterno'), 'SoloSeccion')
const MesaDeVerificacion = L(() => import('./paginas/MesaDeVerificacion'), 'MesaDeVerificacion')
const ReportesDeResenas = L(() => import('./paginas/ReportesDeResenas'), 'ReportesDeResenas')
const Indicadores = L(() => import('./paginas/Indicadores'), 'Indicadores')
const EmitirTarjetas = L(() => import('./paginas/EmitirTarjetas'), 'EmitirTarjetas')
const Auditoria = L(() => import('./paginas/Auditoria'), 'Auditoria')
const QuitarVerificacion = L(() => import('./paginas/QuitarVerificacion'), 'QuitarVerificacion')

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
        <Route path="buscar" element={<Perezosa><PaginaBuscar /></Perezosa>} />
        <Route path="prestadores/:slug" element={<Perezosa><Ficha /></Perezosa>} />
        {/* S5: leer lo que dicen es publico; escribir una reseña pide cuenta y elegibilidad (CU-16). */}
        <Route path="prestadores/:slug/resenas" element={<Perezosa><ResenasDelPrestador /></Perezosa>} />
        <Route path="prestadores/:slug/resena" element={<Perezosa><DejarResena /></Perezosa>} />
        <Route path="comunas" element={<Perezosa><Comunas /></Perezosa>} />
        {/* La pagina se llamaba «barrios» cuando solo existia Temuco: los enlaces viejos siguen funcionando. */}
        <Route path="barrios" element={<Navigate to="/comunas" replace />} />
        <Route path="oficios" element={<Perezosa><Oficios /></Perezosa>} />
        <Route path="profesionales" element={<Perezosa><Profesionales /></Perezosa>} />
        <Route path="planes" element={<Perezosa><Planes /></Perezosa>} />
        <Route path="planes/listo" element={<Perezosa><PlanesListo /></Perezosa>} />
        <Route path="pago/inscripcion" element={<Perezosa><PagoSimulado /></Perezosa>} />
        <Route path="terminos" element={<Perezosa><Terminos /></Perezosa>} />
        <Route path="privacidad" element={<Perezosa><Privacidad /></Perezosa>} />
        <Route path="entrar" element={<Perezosa><Entrar /></Perezosa>} />
        <Route path="crear-cuenta" element={<Perezosa><CrearCuenta /></Perezosa>} />
        <Route path="mi-ficha" element={<Perezosa><MiFicha /></Perezosa>} />
        <Route path="mi-agenda" element={<Perezosa><MiAgenda /></Perezosa>} />
        <Route path="mis-citas" element={<Perezosa><MisCitas /></Perezosa>} />
        {/* CS-16: sin esta ruta, la ventana de 72 h para editar una reseña no se puede alcanzar. */}
        <Route path="mis-resenas" element={<Perezosa><MisResenas /></Perezosa>} />
        <Route path="mis-tarjetas" element={<Perezosa><MisTarjetas /></Perezosa>} />
        <Route path="mi-actividad" element={<Perezosa><MiActividad /></Perezosa>} />
        {/* CS-04: eliminar la cuenta. La API existia; la pantalla no (Ley 21.719, derecho de supresion). */}
        <Route path="mi-cuenta" element={<Perezosa><MiCuenta /></Perezosa>} />
        {/* CS-08 y CU-04: la gente guardada y lo que la persona suele buscar. */}
        <Route path="mis-guardados" element={<Perezosa><MisGuardados /></Perezosa>} />
        {/* ES-3: activar los avisos push en este navegador. En ES-4 pasa a «Mi cuenta». */}
        <Route path="avisos" element={<Perezosa><Avisos /></Perezosa>} />
        <Route path="mi-cuenta/seguridad" element={<Perezosa><MiSeguridad /></Perezosa>} />
        <Route path="ofrecer-servicios" element={<Perezosa><OfrecerServicios /></Perezosa>} />
        <Route path="verificar-correo" element={<Perezosa><VerificarCorreo /></Perezosa>} />
        <Route path="recuperar-contrasena" element={<Perezosa><RecuperarContrasena /></Perezosa>} />
        <Route path="restablecer-contrasena" element={<Perezosa><RestablecerContrasena /></Perezosa>} />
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
          <Route path="quitar-verificacion" element={<Perezosa><SoloSeccion seccion="administracion"><QuitarVerificacion /></SoloSeccion></Perezosa>} />
          <Route path="*" element={<NoEncontrada />} />
        </Route>
        <Route path="*" element={<NoEncontrada />} />
      </Route>
    </Routes>
  )
}
