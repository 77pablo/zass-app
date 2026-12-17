import { enviar, obtener, subirArchivo } from '../../api/cliente'
import type { MotivoDeRechazo } from '../interno/servicio'

/** Los enums viajan como texto (JsonStringEnumConverter), no como numero. */
export type EstadoPerfil = 'Borrador' | 'Publicado' | 'Despublicado'

/**
 * API-18. El perfil de quien esta dentro, como lo ve su dueno: con la zona principal y SIN
 * la ubicacion exacta (RN-S3-02: el tipo no tiene campos de coordenadas a proposito).
 */
export interface MiPerfil {
  id: string
  slug: string
  nombrePublico: string
  descripcion: string | null
  rubroId: number | null
  estado: EstadoPerfil
  zonaPrincipal: string | null
  tieneDireccion: boolean
  telefonoPublico: string | null
  correoPublico: string | null
  whatsapp: string | null
  sitioWeb: string | null
  totalResenas: number
  /** Nulo con menos de 3 resenas (RN-S5-11). */
  promedioCalificacion: number | null
  /** Token de concurrencia (CC-02): se devuelve tal cual al guardar. */
  version: number
  publicadoEn: string | null
  /** Lo que falta para publicar, en palabras: "el rubro", "al menos un servicio"... */
  faltaParaPublicar: string[]
  /** JQ-9. La foto, si subió una: una ruta de la propia API. */
  urlFoto?: string | null
}

/** Lo que se edita. Los vacios se mandan como nulos: "" se guardaria como un dato de cero caracteres. */
export interface DatosDelPerfil {
  nombrePublico: string
  descripcion: string
  rubroId: number | null
  telefonoPublico: string
  correoPublico: string
  whatsapp: string
  sitioWeb: string
}

/** API-20, lo que devuelve el GET. Incluye los desactivados: son filas que se conservan. */
export interface ServicioOfrecido {
  id: string
  servicioId: number
  nombre: string
  esCatalogo: boolean
  duracionMinutos: number
  modoAgenda: 'Automatico' | 'Manual'
  precioReferencia: number | null
  activo: boolean
}

/** API-20, lo que se manda: o se elige del catalogo (servicioId) o se escribe uno nuevo. */
export interface ServicioParaGuardar {
  servicioId?: number
  nombreNuevo?: string
  duracionMinutos: number
  modoAgenda: 'automatico' | 'manual'
  precioReferencia?: number | null
}

/** API-21. */
export interface ZonaCubierta {
  zonaId: number
  nombre: string
  sector: string
  esPrincipal: boolean
  desdeEn: string
}

export interface Suscripcion {
  plan: string
  estado: string
  vigente: boolean
  enPrueba: boolean
  vigenteHasta: string | null
  diasRestantes: number
  renovacionAutomatica: boolean
  /** Cupo sin tarjeta (20-nov-2026). Opcionales: una API vieja no los manda. */
  esFundador?: boolean
  tarjetaInscrita?: boolean
  /**
   * ES-1. Días que le quedan al fundador cuyo cobro fue rechazado para que se le pueda cobrar
   * antes de perder el cupo. Nulo (o ausente, en una API vieja) si no está en gracia.
   */
  diasDeGracia?: number | null
}

const PERFIL = '/api/mi/perfil-prestador'

export const miPerfil = () => obtener<MiPerfil>(PERFIL)
export const misServicios = () => obtener<ServicioOfrecido[]>(`${PERFIL}/servicios`)
export const miCobertura = () => obtener<ZonaCubierta[]>(`${PERFIL}/cobertura`)
export const miSuscripcion = () => obtener<Suscripcion>('/api/mi/suscripcion')

const nulo = (texto: string): string | null => (texto.trim() === '' ? null : texto.trim())

/**
 * API-19. `direccion` viaja en nulo a proposito: es lo que le dice a la API "no toques la
 * ubicacion". El formulario no la edita (el geocodificador no existe todavia), y si el campo
 * faltara, guardar el nombre podria borrar lo que otra pantalla ponga mas adelante.
 * Latitud y longitud NO van: desde el PR #293 el cliente no fija el punto del prestador.
 */
export function guardarDatos(datos: DatosDelPerfil, version: number): Promise<void> {
  return enviar<void>(PERFIL, {
    nombrePublico: datos.nombrePublico.trim(),
    descripcion: nulo(datos.descripcion),
    rubroId: datos.rubroId,
    telefonoPublico: nulo(datos.telefonoPublico),
    correoPublico: nulo(datos.correoPublico),
    whatsapp: nulo(datos.whatsapp),
    sitioWeb: nulo(datos.sitioWeb),
    direccion: null,
    version,
  }, 'PUT')
}

/** API-20. Reemplaza la lista completa de lo que se ofrece, no un parche. */
export function guardarServicios(servicios: ServicioParaGuardar[]): Promise<void> {
  return enviar<void>(`${PERFIL}/servicios`, { servicios }, 'PUT')
}

/** API-21. Reemplaza la lista completa de zonas, con exactamente una principal. */
export function guardarCobertura(
  zonas: { zonaId: number; esPrincipal: boolean }[],
): Promise<void> {
  return enviar<void>(`${PERFIL}/cobertura`, { zonas }, 'PUT')
}

/** API-22. Publica y arranca la suscripcion de prueba. */
export const publicar = () => enviar<void>(`${PERFIL}/publicar`)
export const despublicar = () => enviar<void>(`${PERFIL}/despublicar`)

/** Los enums viajan como texto. Son los cuatro de TipoCredencial. */
export type TipoDeCredencial = 'Titulo' | 'Certificacion' | 'Curso' | 'Colegiatura'
export type EstadoDeCredencial = 'Borrador' | 'EnRevision' | 'Verificada' | 'Rechazada' | 'Vencida'

/** API-24. Lo que el DUENO ve de su credencial, con el estado interno. */
export interface MiCredencial {
  id: string
  tipo: TipoDeCredencial
  nombre: string
  entidad: string | null
  /** Falso si la escribio el propio prestador y ZASS! aun no la reconoce. */
  entidadReconocida: boolean | null
  obtenidaEn: string
  venceEn: string | null
  estado: EstadoDeCredencial
  tieneRespaldo: boolean
  documentos: number
  /** JQ-9. Los documentos de respaldo, del más antiguo al más nuevo. */
  respaldo?: MiDocumento[]
  /**
   * Solo si está rechazada: el motivo tipificado del último rechazo. Desde el 21-nov-2026 una
   * rechazada no sale en la ficha pública, así que aquí se dice por qué.
   */
  motivoDelRechazo?: MotivoDeRechazo | null
}

/** JQ-9. Un documento de respaldo como lo ve su dueño: nunca dónde está guardado. */
export interface MiDocumento {
  id: string
  /** El nombre con que lo subió, solo para reconocerlo. */
  nombre: string
  tipoMime: string
  tamanoBytes: number
  estado: 'Subiendo' | 'EnAnalisis' | 'Disponible' | 'RechazadoSeguridad'
  subidoEn: string
}

export interface DatosDeCredencial {
  tipo: TipoDeCredencial
  nombre: string
  entidadNombre: string | null
  obtenidaEn: string
  venceEn: string | null
}

export const misCredenciales = () => obtener<MiCredencial[]>('/api/mi/credenciales')

/** API-25. La crea en borrador: solo su dueno la ve. */
export async function crearCredencial(datos: DatosDeCredencial): Promise<void> {
  await enviar('/api/mi/credenciales', { ...datos, entidadId: null })
}

/**
 * API-27. Manda a revision una credencial propia. No lleva cuerpo: la credencial se dice en la
 * ruta y la persona se decide con la sesion.
 *
 * La API contesta 204 y NO devuelve la credencial, asi que quien llama tiene que volver a pedir
 * la lista con `misCredenciales()` para ver el estado nuevo.
 *
 * Si la bandera de lanzamiento `Zass:Verificacion:PermitirSinDocumentos` esta apagada, una
 * credencial sin respaldo se rechaza con 422 (RN-S2-01) en vez de pasar a revision.
 */
export async function enviarCredencialARevision(id: string): Promise<void> {
  await enviar(`/api/mi/credenciales/${encodeURIComponent(id)}/enviar`)
}

/** API-28. Elimina la credencial y sus archivos. */
export async function eliminarCredencial(id: string): Promise<void> {
  await enviar(`/api/mi/credenciales/${encodeURIComponent(id)}`, undefined, 'DELETE')
}

/** JQ-9 (API-72). Sube o reemplaza la foto del perfil; devuelve la ruta nueva. */
export async function subirFoto(archivo: File): Promise<string> {
  const r = await subirArchivo<{ urlFoto: string }>('/api/mi/foto', archivo)
  return r.urlFoto
}

/** JQ-9 (API-72-quitar). Quita la foto: la ficha vuelve a mostrar las iniciales. */
export async function quitarFoto(): Promise<void> {
  await enviar('/api/mi/foto', undefined, 'DELETE')
}

/** API-77-listar. Una foto de trabajos propia: el `id` sirve para ordenarla y quitarla. */
export interface FotoDeTrabajo {
  id: string
  url: string
  orden: number
}

/**
 * API-77-listar. TODAS las fotos propias (aunque pasen del tope tras bajar de plan, para poder
 * quitarlas) y `maximo`, cuantas permite el plan vigente. La ficha publica muestra solo hasta ahi.
 */
export interface MisFotosDeTrabajo {
  maximo: number
  fotos: FotoDeTrabajo[]
}

/** JQ-18 (API-77-listar). */
export function misFotosDeTrabajo(): Promise<MisFotosDeTrabajo> {
  return obtener<MisFotosDeTrabajo>('/api/mi/fotos-trabajo')
}

/**
 * JQ-18 (API-77). Sube UNA foto. El tope del plan lo hace cumplir el servidor: si ya se llego, la
 * API responde con su mensaje y la pantalla lo muestra tal cual.
 */
export function subirFotoDeTrabajo(archivo: File): Promise<FotoDeTrabajo> {
  return subirArchivo<FotoDeTrabajo>('/api/mi/fotos-trabajo', archivo)
}

/** JQ-18 (API-77-ordenar). Lleva TODAS las propias, una vez cada una, en el orden nuevo. */
export async function ordenarFotosDeTrabajo(ids: string[]): Promise<void> {
  await enviar('/api/mi/fotos-trabajo/orden', { ids }, 'PUT')
}

/** JQ-18 (API-77-quitar). Una ajena responde 404, igual que una que no existe. */
export async function quitarFotoDeTrabajo(id: string): Promise<void> {
  await enviar(`/api/mi/fotos-trabajo/${encodeURIComponent(id)}`, undefined, 'DELETE')
}

/** JQ-9 (API-26). Adjunta un documento de respaldo a una credencial propia. */
export function subirDocumento(credencialId: string, archivo: File): Promise<MiDocumento> {
  return subirArchivo<MiDocumento>(
    `/api/mi/credenciales/${encodeURIComponent(credencialId)}/documentos`, archivo)
}

/** JQ-9 (API-26-quitar). */
export async function quitarDocumento(credencialId: string, documentoId: string): Promise<void> {
  await enviar(
    `/api/mi/credenciales/${encodeURIComponent(credencialId)}/documentos/${encodeURIComponent(documentoId)}`,
    undefined, 'DELETE')
}

/**
 * JQ-9 (API-26-ver). La dirección para ABRIR un documento propio en una pestaña nueva. Es un
 * enlace y no una descarga hecha con fetch: la API lo sirve con la sesión de la cookie y con su
 * propia CSP aislada, y el navegador lo muestra en su visor.
 */
export const urlDeDocumento = (credencialId: string, documentoId: string): string =>
  `/api/mi/credenciales/${encodeURIComponent(credencialId)}/documentos/${encodeURIComponent(documentoId)}`

/** Lo que aceptan los selectores de archivo. El servidor vuelve a mirar el tipo por dentro. */
export const ACEPTA_FOTO = 'image/jpeg,image/png,image/webp'
export const ACEPTA_DOCUMENTO = 'application/pdf,image/jpeg,image/png'
/** Lo mismo que el servidor (10 MB): así se avisa antes de gastar la subida. */
export const TAMANO_MAXIMO = 10 * 1024 * 1024
