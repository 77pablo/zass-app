// @vitest-environment node
//
// Defecto D1 (JQ-22): el boton que va junto a la tarjeta («Guardar» en /buscar, «Quitar» en
// /mis-guardados) quedaba tapado por la fila siguiente y no se podia tocar. jsdom no calcula
// layout, asi que se vigila la hoja de estilos; el efecto se midio en Chromium con
// `elementFromPoint` a 390 y 1280 px (ver el PR: 16 botones tapados antes, 0 despues).
// En JavaScript, como `BarraDeBusqueda.estilos.prueba.js`: leer un archivo necesita Node.
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

// Sin comentarios: una regla comentada no rige, y no debe contar como presente.
const css = readFileSync(resolve(import.meta.dirname, '..', 'index.css'), 'utf8').replace(/\/\*[\s\S]*?\*\//g, '')

/** Las declaraciones de todas las reglas fuera de `@media` con exactamente ese selector. */
function reglaBase(selector) {
  const sinMedia = css.replace(/@media[^{]*\{(?:[^{}]*\{[^}]*\})*[^{}]*\}/g, '')
  const escapado = selector.replace(/[.*+?^${}()|[\]\\>]/g, '\\$&')
  return [...sinMedia.matchAll(new RegExp(`(?:^|[\\n}])\\s*${escapado}\\s*\\{([^}]*)\\}`, 'g'))].map((m) => m[1]).join(';')
}

describe('D1: el boton junto a la tarjeta se puede tocar', () => {
  it('el li de la rejilla es una columna, asi el boton queda dentro de el', () => {
    const li = reglaBase('.tarjetas-rejilla > li')
    expect(li).toMatch(/display:\s*flex/)
    expect(li).toMatch(/flex-direction:\s*column/)
  })

  it('la tarjeta crece para igualar la fila en vez de ocupar el 100 % del li', () => {
    const tarjeta = reglaBase('.tarjetas-rejilla > li > .tarjeta-persona')
    expect(tarjeta).toMatch(/flex:\s*1 0 auto/)
    // Con `height: 100%` (lo de .tarjeta-persona) el boton hermano se sale del li por abajo.
    expect(tarjeta).toMatch(/height:\s*auto/)
  })
})
