import type { Plan } from '../planes/servicio'

/**
 * El codigo con que /api/planes manda el plan Profesional. Es el mismo que usa `Planes.tsx`
 * (`CODIGO_PROFESIONAL`); se elige por codigo y no por nombre, porque el nombre visible puede cambiar.
 */
export const CODIGO_PLAN_PROFESIONAL = 'profesional'

/**
 * JQ-18. El plan que se sugiere para tener mas fotos: SIEMPRE el Profesional (decision de Joaquin,
 * 2-dic-2026, para que Pablo la confirme). No el mas barato: ese hoy seria el Fundador, que tiene
 * cupos contados y ya se ofrece en /planes mientras queden. Si el Profesional no permite mas
 * fotos que el plan actual (o no viene en el catalogo), no se sugiere nada.
 */
export function planSugerido(catalogo: Plan[], maximo: number): Plan | null {
  return catalogo.find((p) => p.codigo === CODIGO_PLAN_PROFESIONAL && p.maxFotosTrabajos > maximo) ?? null
}

/**
 * JQ-18. Lo que el servidor no guarda: un texto por foto. Mientras no exista (se le pregunto a
 * Pablo por un campo de descripcion, que necesita migracion), se arma con lo que hay: el nombre,
 * el oficio si lo tiene, y que foto es.
 */
export function textoAlternativo(nombre: string, oficio: string | null, indice: number, total: number): string {
  return [`Trabajo de ${nombre}`, oficio, `foto ${indice + 1} de ${total}`].filter(Boolean).join(', ')
}
