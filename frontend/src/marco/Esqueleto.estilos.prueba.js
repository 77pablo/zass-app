// @vitest-environment node
//
// JQ-24: el pulso de los esqueletos se apaga con «reducir movimiento». jsdom no aplica media
// queries, así que se vigila la hoja, como en BarraInferior.estilos.prueba.js.
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

// Sin comentarios: una regla comentada no rige, y no debe contar como presente.
const css = readFileSync(resolve(import.meta.dirname, '..', 'index.css'), 'utf8').replace(/\/\*[\s\S]*?\*\//g, '')

/** El contenido de los bloques `@media` cuya condición empieza así. */
function bloques(condicion) {
  const escapada = condicion.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
  return [...css.matchAll(new RegExp(`@media\\s*${escapada}[^{]*\\{([\\s\\S]*?)\\n\\}`, 'g'))].map((m) => m[1]).join('\n')
}

describe('el pulso de los esqueletos', () => {
  it('respira: el esqueleto tiene una animación', () => {
    expect(css).toMatch(/(?:^|\n)\.esqueleto\s*\{[^}]*animation:\s*respira/)
  })

  it('con «reducir movimiento» toda animación se apaga, la del esqueleto incluida', () => {
    expect(bloques('(prefers-reduced-motion: reduce)'))
      .toMatch(/\*\s*,\s*\*::before\s*,\s*\*::after\s*\{[^}]*animation:\s*none\s*!important/)
  })
})
