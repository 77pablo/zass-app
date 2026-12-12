/** Lo que Mi cuenta deja en el historial al eliminar la cuenta (CS-04) para que la portada se despida. */
export const ESTADO_DESPEDIDA = { despedida: true } as const

export function traeDespedida(estado: unknown): boolean {
  return typeof estado === 'object' && estado !== null && (estado as { despedida?: unknown }).despedida === true
}
