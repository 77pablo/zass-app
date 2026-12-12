/**
 * Los textos de «Mi cuenta», juntos para revisarlos de una vez.
 * PENDIENTES DE QUE PABLO LOS APRUEBE (17-nov-2026): los escribió la sesión principal.
 */

export const TITULO = 'Mi cuenta'

export const ETIQUETA_NOMBRE = 'Nombre'
export const ETIQUETA_CORREO = 'Correo'

export const ELIMINAR_TITULO = 'Eliminar mi cuenta'
export const ELIMINAR_ADVERTENCIA = 'Esto no se puede deshacer. Al eliminar tu cuenta:'
export const CONSECUENCIA_DATOS =
  'Borramos tus datos personales. Las reseñas que escribiste se quedan, pero sin tu nombre.'
/** Solo para quien ofrece servicios: lo que de verdad se borra de su ficha (CS-04, Ley 21.719). */
export const CONSECUENCIA_FICHA =
  'Se borran tu foto, las fotos de tus trabajos, los documentos de tus credenciales y los datos de tu ficha: descripción, teléfono, correo, dirección y ubicación.'
export const CONSECUENCIA_CITAS =
  'Se cancelan tus horas que todavía no ocurren, y le avisamos a la otra persona.'
/** Solo para quien ofrece servicios. */
export const CONSECUENCIA_PRESTADOR =
  'Tu ficha deja de existir en ZASS! y tu suscripción se cancela. Lo que ya pagaste no se devuelve.'

export const ETIQUETA_CONTRASENA = 'Escribe tu contraseña para confirmar'
/** Solo si la cuenta tiene la verificación en dos pasos activa. */
export const ETIQUETA_CODIGO = 'Código de la app de verificación o de respaldo'
export const AYUDA_CODIGO = 'Tu cuenta tiene la verificación en dos pasos: para eliminarla también pedimos un código.'
export const BOTON_ELIMINAR = 'Eliminar mi cuenta para siempre'
export const ELIMINANDO = 'Eliminando…'

export const ERROR_GENERICO = 'No pudimos eliminar tu cuenta. Intenta de nuevo.'

export const ELIMINADA_TITULO = 'Tu cuenta fue eliminada'
export const ELIMINADA_TEXTO = 'Ya no hay una cuenta tuya en ZASS!. Si algún día quieres volver, puedes crear una nueva.'
export const VOLVER_AL_INICIO = 'Volver al inicio'

// ------------------------------------------------------------------ JQ-26
// PENDIENTES DE QUE JOAQUÍN Y PABLO LOS APRUEBEN (7-dic-2026): van en «Textos nuevos» del PR.

/** El correo se muestra solo como dato: cambiarlo no existe todavía (N3, propuesta en el PR). */
export const SECCION_DATOS = 'Tus datos'

export const CONTRASENA_TITULO = 'Contraseña'
/** Verificado en ServicioSesion.RevocarTodasAsync: perdona la sesión que hizo el cambio. */
export const CONTRASENA_BAJADA = 'Al cambiarla, cerramos tu sesión en tus otros aparatos. En este sigues dentro.'
export const ETIQUETA_CONTRASENA_ACTUAL = 'Contraseña actual'
export const ETIQUETA_CONTRASENA_NUEVA = 'Contraseña nueva'
/** El mismo mínimo y la misma frase que el registro (Registrarse.tsx). */
export const CONTRASENA_MINIMA = 10
export const AYUDA_CONTRASENA_NUEVA = `Al menos ${CONTRASENA_MINIMA} caracteres.`
export const ETIQUETA_CONTRASENA_REPETIR = 'Repite la contraseña nueva'
export const FALTA_CONTRASENA_ACTUAL = 'Escribe tu contraseña actual.'
export const FALTA_CONTRASENA_NUEVA = 'Escribe la contraseña nueva.'
export const CONTRASENAS_DISTINTAS = 'No es igual a la contraseña nueva.'
export const BOTON_CAMBIAR_CONTRASENA = 'Cambiar la contraseña'
export const CAMBIANDO_CONTRASENA = 'Cambiando…'
export const CONTRASENA_CAMBIADA = 'Listo: cambiamos tu contraseña y cerramos tu sesión en tus otros aparatos.'
export const ERROR_CONTRASENA_GENERICO = 'No pudimos cambiar tu contraseña. Intenta de nuevo.'
export const ENLACE_SEGURIDAD = 'Verificación en dos pasos'

export const PLAN_TITULO = 'Tu plan'
export const ETIQUETA_PLAN = 'Plan'
export const ETIQUETA_ESTADO = 'Estado'
export const ETIQUETA_VENCE = 'Vence'
export const ETIQUETA_VENCIO = 'Venció'
export const ESTADO_PRUEBA = 'En prueba'
export const ESTADO_ACTIVA = 'Activo'
export const ESTADO_VENCIDA = 'Vencido'
export const ESTADO_CANCELADA = 'Cancelado'
export const PLAN_CARGANDO = 'Cargando tu plan…'
export const SIN_PLAN = 'Todavía no tienes un plan. Elige uno para que tu ficha aparezca en las búsquedas.'
export const PLAN_VENCIDO = 'Tu plan venció: tu ficha no aparece en las búsquedas hasta que lo renueves.'
export const PLAN_CANCELADO = 'Tu plan está cancelado: tu ficha no aparece en las búsquedas.'
export const ENLACE_ELEGIR_PLAN = 'Ver los planes'
export const ENLACE_CAMBIAR_PLAN = 'Cambiar de plan'
export const ENLACE_RENOVAR_PLAN = 'Elegir un plan'
export const ERROR_PLAN = 'No pudimos cargar tu plan.'
export const REINTENTAR_PLAN = 'Intentar de nuevo'
