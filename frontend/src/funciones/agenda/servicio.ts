import { enviar, obtener } from '../../api/cliente'
import { capitalizar } from '../../marco/texto'

/** Los enums viajan como texto (JsonStringEnumConverter), no como numero. */
export type EstadoDeCita =
  | 'Solicitada' | 'Confirmada' | 'Rechazada' | 'Cancelada'
  | 'Reprogramada' | 'PendienteAsistencia' | 'Realizada' | 'NoAsistio'

export type ModoDeAgenda = 'Automatico' | 'Manual'

/**
 * `libre`, `ocupado` o `bloqueado`. Nunca con quien esta ocupado: CU-12 paso 3 lo prohibe, y
 * el backend ni siquiera tiene el campo.
 */
export type EstadoDeBloque = 'libre' | 'ocupado' | 'bloqueado'

/** API-35. Los instantes vienen en UTC; se muestran en hora de Chile (ver `horaDeChile`). */
export interface Bloque {
  id: string
  inicioEn: string
  finEn: string
  estado: EstadoDeBloque
}

export interface Calendario {
  prestadorServicioId: string
  perfilPrestadorId: string
  servicio: string
  modoAgenda: ModoDeAgenda
  duracionMinutos: number
  /** RN-S4-02. Los bloques mas cercanos que esto ya vienen como `ocupado`. */
  anticipacionMinimaHoras: number
  bloques: Bloque[]
}

/** API-36 y API-37. */
export interface Cita {
  id: string
  codigo: string
  estado: EstadoDeCita
  modo: ModoDeAgenda
  inicioEn: string
  finEn: string
  servicio: string
  prestadorServicioId: string
  perfilPrestadorId: string
  prestador: string
  /** El calendario (API-35) solo se puede pedir por slug, y reprogramar necesita abrirlo. */
  prestadorSlug: string
  notaBuscador: string | null
  /** Solo en las manuales: si el prestador no responde antes, la hora se libera (RN-S4-03). */
  expiraEn: string | null
  /** False cuando la clave ya existia: el servidor devolvio la misma cita (flujo 4B). */
  nueva: boolean
  /** Quien falto, si la cita no ocurrio. `Discrepancia`: cada parte dice una cosa distinta. */
  quienFalto: 'Nadie' | 'Cliente' | 'Prestador' | 'Discrepancia'
  /** Hasta cuando quien pidio la hora puede decir que el prestador no llego. Null: ya no corresponde. */
  reportarHasta: string | null
  /** Hasta cuando el prestador reportado puede responder. Null: no hay nada que responder. */
  responderHasta: string | null
}

/**
 * Una clave por INTENCION: se genera al abrir el formulario y se reusa en cada intento del mismo
 * envio. Generarla en el clic haria que un doble clic fueran dos intenciones distintas, que es
 * justo lo que la clave existe para distinguir (CC-04).
 */
export function nuevaClaveDeIdempotencia(): string {
  return globalThis.crypto.randomUUID()
}

const IDEMPOTENCIA = 'Idempotency-Key'

/** API-35. Publica: elegir hora no exige cuenta. */
export function calendarioDe(slug: string, prestadorServicioId: string, dias = 56): Promise<Calendario> {
  const desde = new Date()
  const hasta = new Date(desde.getTime() + dias * 24 * 3600 * 1000)
  const q = new URLSearchParams({
    servicio: prestadorServicioId,
    desde: desde.toISOString(),
    hasta: hasta.toISOString(),
  })
  return obtener<Calendario>(`/api/prestadores/${encodeURIComponent(slug)}/bloques?${q}`)
}

/** API-36. La clave la pone quien llama, porque tiene que sobrevivir a los reintentos. */
export function agendar(bloqueId: string, clave: string, nota: string | null): Promise<Cita> {
  return enviar<Cita>(
    '/api/citas',
    { bloqueId, notaBuscador: nota && nota.trim() !== '' ? nota.trim() : null },
    'POST',
    { [IDEMPOTENCIA]: clave },
  )
}

/** API-37. Las que pedi y las que me pidieron, ordenadas por fecha. */
export function misCitas(): Promise<Cita[]> {
  return obtener<Cita[]>('/api/mi/citas')
}

/** API-38. Solo el prestador. */
export const confirmarCita = (id: string) => enviar<Cita>(`/api/citas/${id}/confirmar`)

/** API-39. Solo el prestador. El motivo es opcional. */
export const rechazarCita = (id: string, motivo: string | null) =>
  enviar<Cita>(`/api/citas/${id}/rechazar`, { motivo })

/** API-40. Con menos de 12 h el motivo es obligatorio (RN-S4-04). */
export const cancelarCita = (id: string, clave: string, motivo: string | null) =>
  enviar<Cita>(`/api/citas/${id}/cancelar`, { motivo }, 'POST', { [IDEMPOTENCIA]: clave })

/** API-41. Cancela y crea una nueva ligada a la primera de la cadena (RN-S4-05). */
export const reprogramarCita = (id: string, bloqueNuevoId: string, clave: string, motivo: string | null) =>
  enviar<Cita>(`/api/citas/${id}/reprogramar`, { bloqueNuevoId, motivo }, 'POST', { [IDEMPOTENCIA]: clave })

/** API-42b. Solo quien pidio la hora: el prestador no llego. */
export const reportarQueNoLlego = (id: string) => enviar<Cita>(`/api/citas/${id}/no-asistio-el-prestador`)

/** API-42c. Solo quien pidio la hora: el servicio se hizo. Permite reseñar de inmediato. */
export const confirmarServicio = (id: string) => enviar<Cita>(`/api/citas/${id}/servicio-confirmado`)

/** API-42. Solo el prestador, y solo despues de la hora. */
export const registrarAsistencia = (id: string, asistio: boolean) =>
  enviar<Cita>(`/api/citas/${id}/asistencia`, { asistio })

// ---------------------------------------------------------------- mi disponibilidad (prestador)

/** 1 lunes a 7 domingo, como TBL-16 y como lo valida el servidor. */
export const DIAS = [
  { valor: 1, nombre: 'Lunes' }, { valor: 2, nombre: 'Martes' }, { valor: 3, nombre: 'Miércoles' },
  { valor: 4, nombre: 'Jueves' }, { valor: 5, nombre: 'Viernes' }, { valor: 6, nombre: 'Sábado' },
  { valor: 7, nombre: 'Domingo' },
] as const

/**
 * Una franja recurrente. Las horas son LOCALES de Chile («lunes de 09:00 a 13:00»), no instantes: el servidor
 * las convierte al generar los bloques. Viajan como `HH:mm` en la pantalla y como `HH:mm:ss` en el cuerpo.
 */
export interface Franja {
  diaSemana: number
  horaInicio: string
  horaFin: string
  duracionBloqueMin: number
}

/** API-32. Un servicio mio con sus franjas; los que aun no tienen horas vienen con la lista vacia. */
export interface DisponibilidadDeServicio {
  prestadorServicioId: string
  servicio: string
  modoAgenda: string
  franjas: (Franja & { id: string })[]
}

/** API-34. */
export interface Bloqueo {
  id: string
  desdeEn: string
  hastaEn: string
  motivo: string | null
}

/** `09:00:00` (lo que manda el servidor) -> `09:00` (lo que entiende un campo de hora). */
export const horaCorta = (hora: string) => hora.slice(0, 5)

/** `09:00` -> `09:00:00`: un TimeOnly de .NET no acepta la forma sin segundos. */
const conSegundos = (hora: string) => (hora.length === 5 ? `${hora}:00` : hora)

/** API-32. */
export function miDisponibilidad(): Promise<DisponibilidadDeServicio[]> {
  return obtener<DisponibilidadDeServicio[]>('/api/mi/disponibilidad')
}

/**
 * API-33. Reemplaza TODAS las franjas de UN servicio y regenera sus bloques. Una lista vacia es valida y es
 * como se quitan las horas de un servicio. Devuelve cuantos bloques quedaron.
 */
export function guardarDisponibilidad(prestadorServicioId: string, franjas: Franja[]): Promise<{ bloquesGenerados: number }> {
  return enviar<{ bloquesGenerados: number }>('/api/mi/disponibilidad', {
    prestadorServicioId,
    franjas: franjas.map((f) => ({
      diaSemana: f.diaSemana,
      horaInicio: conSegundos(f.horaInicio),
      horaFin: conSegundos(f.horaFin),
      duracionBloqueMin: f.duracionBloqueMin,
    })),
  }, 'PUT')
}

/** API-34 (CS-11). Un feriado o una ausencia. El motivo es opcional: vacio viaja como null. */
export function crearBloqueo(desdeEn: string, hastaEn: string, motivo: string): Promise<Bloqueo> {
  return enviar<Bloqueo>('/api/mi/bloqueos', {
    desdeEn, hastaEn, motivo: motivo.trim() === '' ? null : motivo.trim(),
  }, 'POST')
}

/** API-34 (CS-11). Los bloqueos vigentes de mi agenda. */
export function listarBloqueos(): Promise<Bloqueo[]> {
  return obtener<Bloqueo[]>('/api/mi/bloqueos')
}

/** API-34 (CS-11). Quita un bloqueo mio. Un bloqueo ajeno responde 404 y no borra nada. */
export function quitarBloqueo(id: string): Promise<void> {
  return enviar<void>(`/api/mi/bloqueos/${encodeURIComponent(id)}`, undefined, 'DELETE')
}

// ---------------------------------------------------------------- hora de Chile

const ZONA = 'America/Santiago'

/**
 * Los instantes viajan en UTC y el prestador publico «lunes 09:00» en hora de pared de Chile
 * (TBL-16). Mostrarlos con la zona del NAVEGADOR le diria a alguien en otro pais una hora que no
 * es la del prestador, asi que se fija la zona.
 */
export function horaDeChile(iso: string): string {
  return new Intl.DateTimeFormat('es-CL', { timeZone: ZONA, hour: '2-digit', minute: '2-digit', hour12: false })
    .format(new Date(iso))
}

export function diaDeChile(iso: string): string {
  return new Intl.DateTimeFormat('es-CL', { timeZone: ZONA, weekday: 'long', day: 'numeric', month: 'long' })
    .format(new Date(iso))
}

/**
 * El dia como TITULO de un grupo: «Sábado, 21 de noviembre». En castellano solo va con mayuscula
 * la primera letra; el «de» y el mes van en minuscula. Antes lo hacia el CSS con
 * `text-transform: capitalize`, que sube TODAS las palabras («21 De Noviembre»). `diaDeChile`
 * sigue en minuscula porque tambien va a media frase («desde el sábado, 21 de noviembre»).
 */
export function tituloDeDia(iso: string): string {
  return capitalizar(diaDeChile(iso))
}

/** `2026-11-09`, el dia del calendario CHILENO: sirve de clave para agrupar bloques por dia. */
export function claveDeDia(iso: string): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: ZONA, year: 'numeric', month: '2-digit', day: '2-digit' })
    .format(new Date(iso))
}

/** Agrupa por dia chileno, en orden. Un bloque de las 22:00 de Chile cae en su dia aunque en UTC sea el siguiente. */
export function porDia(bloques: Bloque[]): { dia: string; titulo: string; bloques: Bloque[] }[] {
  const grupos = new Map<string, Bloque[]>()
  for (const b of [...bloques].sort((x, y) => x.inicioEn.localeCompare(y.inicioEn))) {
    const k = claveDeDia(b.inicioEn)
    grupos.set(k, [...(grupos.get(k) ?? []), b])
  }
  return [...grupos].map(([dia, bs]) => ({ dia, titulo: tituloDeDia(bs[0].inicioEn), bloques: bs }))
}

/** Cuantos ms hay que sumarle a un instante UTC para tener la hora de pared de Chile en ese momento. */
function desfaseDeChile(instante: number): number {
  const partes = new Intl.DateTimeFormat('en-CA', {
    timeZone: ZONA, hourCycle: 'h23', year: 'numeric', month: '2-digit', day: '2-digit',
    hour: '2-digit', minute: '2-digit', second: '2-digit',
  }).formatToParts(new Date(instante))
  const n = (tipo: string) => Number(partes.find((p) => p.type === tipo)?.value)
  return Date.UTC(n('year'), n('month') - 1, n('day'), n('hour'), n('minute'), n('second')) - instante
}

/**
 * `2026-12-24` -> el instante UTC en que ese dia EMPIEZA en Chile. Sirve para bloquear dias completos: se manda
 * desde el inicio del primero hasta el inicio del dia siguiente al ultimo. Se calcula con la zona de Chile y no
 * con la del navegador.
 *
 * El domingo del cambio de hora de septiembre la medianoche chilena NO EXISTE: el reloj salta de 00:00 a 01:00.
 * Corregir el desfase dos veces oscilaba entre -4 h y -3 h y se quedaba en el lado malo, devolviendo las 23:00
 * del dia anterior (bloquear desde ese domingo se llevaba la ultima hora del sabado). Asi que no se confia en la
 * convergencia: se juntan los candidatos y se elige el PRIMER INSTANTE que de verdad cae en el dia chileno
 * pedido, comprobandolo con `claveDeDia`. En un dia normal los candidatos coinciden y da lo mismo de siempre.
 */
export function inicioDeDiaEnChile(dia: string): string {
  const [a, m, d] = dia.split('-').map(Number)
  const medianoche = Date.UTC(a, m - 1, d)
  const candidatos: number[] = []
  let t = medianoche
  for (let i = 0; i < 3; i++) {
    t = medianoche - desfaseDeChile(t)
    candidatos.push(t)
  }
  const delDiaPedido = candidatos.filter((c) => claveDeDia(new Date(c).toISOString()) === dia)
  return new Date(Math.min(...(delDiaPedido.length > 0 ? delDiaPedido : candidatos))).toISOString()
}

/**
 * Agrupa por dia CHILENO cualquier cosa que tenga instante de inicio. `porDia` ya hace esto con
 * los bloques del calendario; las citas necesitan lo mismo y ademas poder ir del mas reciente al
 * mas viejo, que es como se lee un historial. Se deja aparte para no tocar `porDia`, que ya esta
 * probado contra el calendario.
 */
export function agruparPorDiaChileno<T extends { inicioEn: string }>(
  items: T[],
  orden: 'asc' | 'desc' = 'asc',
): { dia: string; titulo: string; items: T[] }[] {
  const grupos = new Map<string, T[]>()
  for (const it of [...items].sort((a, b) => a.inicioEn.localeCompare(b.inicioEn))) {
    const k = claveDeDia(it.inicioEn)
    grupos.set(k, [...(grupos.get(k) ?? []), it])
  }
  const dias = [...grupos].map(([dia, xs]) => ({ dia, titulo: tituloDeDia(xs[0].inicioEn), items: xs }))
  if (orden === 'asc') return dias
  return dias.reverse().map((d) => ({ ...d, items: [...d.items].reverse() }))
}

/**
 * Seccion 5 de estados-cita.md: el buscador solo puede mover una hora con mas de 2 horas de
 * anticipacion; el prestador siempre, porque es su agenda. El mismo numero que
 * `ServicioAgenda.AnticipacionMinimaHoras`.
 */
export const ANTICIPACION_MINIMA_HORAS = 2

/** Cuantas horas faltan para un instante. Negativo si ya paso. */
export function horasHasta(iso: string, ahora: number = Date.now()): number {
  return (new Date(iso).getTime() - ahora) / 3_600_000
}

/**
 * Quien puede mover ESTA hora. El prestador puede dentro de las 2 h; el buscador no (5B de
 * CU-14). Y solo desde `Confirmada`: el servidor rechaza cualquier otro estado.
 */
export function sePuedeReprogramar(
  cita: Pick<Cita, 'estado' | 'inicioEn'>,
  comoPrestador: boolean,
  ahora: number = Date.now(),
): boolean {
  if (cita.estado !== 'Confirmada') return false
  if (comoPrestador) return true
  return horasHasta(cita.inicioEn, ahora) > ANTICIPACION_MINIMA_HORAS
}
