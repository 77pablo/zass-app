// @vitest-environment node
//
// JQ-22: con sesion, «Guardados» es la quinta pestaña SOLO en el telefono. jsdom no aplica media
// queries, asi que se vigila la hoja. El efecto se midio en Chromium (ver el PR): a 360 px las cinco
// etiquetas caben; en la capsula de escritorio (472 px) «Guardados» se metia en la pestaña vecina.
// Y, visto de paso (ya pasaba en main con cuatro): en escritorio «Mis citas» bajaba a dos lineas.
// En JavaScript, como `BarraDeBusqueda.estilos.prueba.js`: leer un archivo necesita Node.
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

// Sin comentarios: una regla comentada no rige, y no debe contar como presente.
const css = readFileSync(resolve(import.meta.dirname, '..', 'index.css'), 'utf8').replace(/\/\*[\s\S]*?\*\//g, '')

/** El contenido de los bloques `@media` cuya condicion empieza asi. */
function bloques(condicion) {
  const escapada = condicion.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
  return [...css.matchAll(new RegExp(`@media\\s*${escapada}[^{]*\\{([\\s\\S]*?)\\n\\}`, 'g'))].map((m) => m[1]).join('\n')
}

function regla(dentroDe, selector) {
  const escapado = selector.replace(/[.*+?^${}()|[\]\\>]/g, '\\$&')
  const m = dentroDe.match(new RegExp(`(?:^|\\n)\\s*${escapado}\\s*\\{([^}]*)\\}`))
  return m ? m[1] : null
}

describe('la quinta pestaña: en el telefono si, en escritorio no', () => {
  it('en el telefono la barra con sesion tiene cinco columnas', () => {
    expect(regla(bloques('(max-width: 880px)'), '.barra-inferior--cinco'))
      .toMatch(/grid-template-columns:\s*repeat\(5,/)
  })

  it('en escritorio la pestaña solo del telefono no se pinta, y la capsula sigue con cuatro', () => {
    const escritorio = bloques('(min-width: 881px)')
    expect(regla(escritorio, '.pestana--solo-movil')).toMatch(/display:\s*none/)
    expect(regla(escritorio, '.barra-inferior')).toMatch(/grid-template-columns:\s*repeat\(4,/)
    expect(regla(escritorio, '.barra-inferior--cinco')).toBeNull()
  })

  it('en escritorio ninguna etiqueta se parte en dos lineas («Mis citas»)', () => {
    expect(regla(bloques('(min-width: 881px)'), '.pestana-texto')).toMatch(/white-space:\s*nowrap/)
  })
})
