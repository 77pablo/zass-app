// @vitest-environment node
//
// El estilo de ZASS!, vigilado. Empezo como la guia v3 (aprobada por Pablo el 17-nov-2026), el
// 18-nov-2026 paso a «estilo iPhone» (estructura de iOS: titulos grandes, listas agrupadas, la
// capsula de pestañas de vidrio) y en dic-2026 tomo los COLORES y la LETRA de la portada nueva:
// fondo azul petroleo oscuro con grilla, superficies un poco mas claras, el amarillo de acento,
// Montserrat en los titulos e Inter en el texto. La estructura de iOS sigue, y las reglas de
// contraste de la v3 tambien. Lo que se rompe sin que nadie lo vea: una variable que ya no existe
// (el color cae al del navegador sin avisar), una pareja de colores que pierde contraste, letra
// clara sobre el amarillo, un degradado que no es la grilla, o un vidrio que se come la lectura.
// axe lo mide en un navegador; esto lo mide en cada `npm run prueba`.
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

const SRC = resolve(import.meta.dirname, '..')
const css = readFileSync(resolve(SRC, 'index.css'), 'utf8')
const legal = readFileSync(resolve(SRC, 'legal.css'), 'utf8')
const html = readFileSync(resolve(SRC, '..', 'index.html'), 'utf8')
const fuentes = readFileSync(resolve(SRC, 'marco', 'useFuentes.ts'), 'utf8')
const cabecera = readFileSync(resolve(SRC, 'marco', 'Cabecera.tsx'), 'utf8')
const marco = readFileSync(resolve(SRC, 'marco', 'Marco.tsx'), 'utf8')
const pie = readFileSync(resolve(SRC, 'marco', 'Pie.tsx'), 'utf8')
const sinComentarios = (t) => t.replace(/\/\*[\s\S]*?\*\//g, '')
const sinComentariosHtml = (t) => t.replace(/<!--[\s\S]*?-->/g, '')

/** Las variables definidas en :root, con su valor. */
const tokens = Object.fromEntries(
  [...sinComentarios(css).matchAll(/^\s*(--[a-z0-9-]+):\s*([^;]+);/gm)].map((m) => [m[1], m[2].trim()]),
)
/** El valor final de una variable, siguiendo los var(--otra) hasta un color. */
function valor(nombre) {
  let v = tokens[nombre]
  expect(v, `${nombre} no esta definida en :root`).toBeDefined()
  for (let i = 0; i < 10 && /^var\(--[a-z0-9-]+\)$/.test(v); i++) {
    const otra = v.slice(4, -1)
    expect(tokens[otra], `${nombre} apunta a ${otra}, que no esta definida`).toBeDefined()
    v = tokens[otra]
  }
  return v
}

/** Las reglas de la hoja (selector y cuerpo). Las de dentro de un @media salen con su selector. */
const reglas = [...sinComentarios(css).matchAll(/([^{}]+)\{([^{}]*)\}/g)]
  .map(([, selector, cuerpo]) => ({ selector: selector.trim(), cuerpo }))
/** El primer bloque @media cuya condicion es `condicion`, entero (con sus reglas adentro). */
function bloqueMedia(condicion) {
  const t = sinComentarios(css)
  const inicio = t.indexOf(`@media (${condicion})`)
  if (inicio === -1) return null
  let nivel = 0
  for (let i = t.indexOf('{', inicio); i < t.length; i++) {
    if (t[i] === '{') nivel++
    else if (t[i] === '}' && --nivel === 0) return t.slice(inicio, i + 1)
  }
  return null
}

// Un color de la hoja (hex u oklch, con o sin transparencia) en sRGB de 0 a 1, mas su alfa.
// oklch -> sRGB con las matrices de Bjorn Ottosson (las mismas de los navegadores), recortado a sRGB.
const aSrgb = (x) => (x <= 0.0031308 ? 12.92 * x : 1.055 * x ** (1 / 2.4) - 0.055)
function color(texto) {
  const h = texto.match(/^#([0-9a-f]{6})$/i)
  if (h) return { rgb: [0, 2, 4].map((i) => parseInt(h[1].slice(i, i + 2), 16) / 255), alfa: 1 }
  const m = texto.match(/^oklch\(\s*([\d.]+)\s+([\d.]+)\s+([\d.]+)\s*(?:\/\s*([\d.]+)\s*)?\)$/)
  expect(m, `«${texto}» no es un hex ni un oklch`).not.toBeNull()
  const [L, C, H] = [1, 2, 3].map((i) => Number(m[i]))
  const a = C * Math.cos((H * Math.PI) / 180)
  const b = C * Math.sin((H * Math.PI) / 180)
  const l = (L + 0.3963377774 * a + 0.2158037573 * b) ** 3
  const mm = (L - 0.1055613458 * a - 0.0638541728 * b) ** 3
  const s = (L - 0.0894841775 * a - 1.291485548 * b) ** 3
  const lineal = [
    4.0767416621 * l - 3.3077115913 * mm + 0.2309699292 * s,
    -1.2684380046 * l + 2.6097574011 * mm - 0.3413193965 * s,
    -0.0041960863 * l - 0.7034186147 * mm + 1.707614701 * s,
  ]
  return { rgb: lineal.map((x) => aSrgb(Math.min(1, Math.max(0, x)))), alfa: m[4] === undefined ? 1 : Number(m[4]) }
}
/** El color de una variable ya pintado sobre `debajo` (si es translucido; si no, el mismo). */
function pintado(nombre, debajo = '--fondo-agrupado') {
  const c = color(valor(nombre))
  if (c.alfa === 1) return c.rgb
  const fondo = pintado(debajo)
  return c.rgb.map((v, i) => c.alfa * v + (1 - c.alfa) * fondo[i])
}

// WCAG 2.x: luminancia relativa y razon de contraste.
function luminancia(rgb) {
  const [r, g, b] = rgb.map((c) => (c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4))
  return 0.2126 * r + 0.7152 * g + 0.0722 * b
}
function contraste(a, b) {
  const [x, y] = [luminancia(a), luminancia(b)].sort((p, q) => q - p)
  return (x + 0.05) / (y + 0.05)
}
/** Contraste entre dos variables; la de fondo, si es translucida, sobre `debajo`. */
const entre = (texto, fondo, debajo) => contraste(pintado(texto), pintado(fondo, debajo))

describe('estilo de la portada: la paleta', () => {
  it('todas las variables de color salen del bloque de la paleta (un solo lugar)', () => {
    // Fuera de :root, ningun color escrito a mano: solo var(--...). Excepciones a sabiendas: el
    // halo verde del punto que late (de antes), y lo transparente o el negro/blanco de la impresion.
    const fuera = sinComentarios(css).replace(/:root\s*\{[^}]*\}/, '')
      .replace(/@media print\s*\{[\s\S]*?\n\}/, '')
      .replace(/rgba\(16, 185, 129, 0(\.45)?\)/g, '')
    expect(fuera.match(/oklch\([^)]*\)|#[0-9a-f]{6}\b|rgba?\([^)]*\)/gi) ?? []).toEqual([])
    // Y dentro de :root, los colores con valor propio son los de la paleta (--paleta-*) y el logo.
    const conValor = Object.entries(tokens)
      .filter(([, v]) => /^(oklch\(|#[0-9a-f]{6}$)/i.test(v))
      .map(([n]) => n)
      .filter((n) => !n.startsWith('--paleta-'))
    expect(conValor).toEqual(['--logo'])
  })

  it('trae los colores de la portada y el amarillo del logo, con su valor exacto', () => {
    expect(valor('--fondo-agrupado')).toBe('oklch(.21 .025 235)')
    expect(valor('--blanco')).toBe('oklch(.255 .03 230)')
    expect(valor('--pizarra')).toBe('oklch(.96 .005 190)')
    expect(valor('--ambar')).toBe('oklch(.82 .17 80)')
    expect(valor('--celeste')).toBe(valor('--ambar'))
    // Pablo, 26-nov-2026: «el logo de zass es amarillo, eso no se cambia por nada».
    expect(valor('--logo').toLowerCase()).toBe('#f6c81e')
  })

  it('el fondo de toda pantalla es el de la portada, con la grilla encima', () => {
    const body = reglas.find((r) => r.selector === 'body')
    expect(body, 'no esta la regla body').toBeDefined()
    expect(body.cuerpo).toMatch(/background-color:\s*var\(--fondo-agrupado\)/)
    expect(body.cuerpo).toMatch(/background-image:\s*linear-gradient\(var\(--paleta-cuadricula\)/)
  })

  // Cada pareja que la hoja de estilos usa para TEXTO. 4,5:1 es el minimo de WCAG AA para texto normal.
  it.each([
    ['--pizarra', '--fondo-agrupado'],
    ['--pizarra', '--blanco'],
    ['--pizarra', '--relleno'],
    ['--pizarra', '--relleno-pasar'],
    ['--pizarra', '--paleta-superficie-hoja'],
    ['--pizarra', '--fondo-hondo'],
    ['--suave', '--fondo-agrupado'],
    ['--suave', '--blanco'],
    ['--suave', '--gris'],
    ['--suave', '--relleno'],
    ['--suave', '--fondo-hondo'],
    ['--terciaria', '--fondo-agrupado'],
    ['--terciaria', '--blanco'],
    ['--celeste', '--fondo-agrupado'],
    ['--celeste', '--blanco'],
    ['--sobre-amarillo', '--ambar'],
    ['--sobre-amarillo', '--ambar-hondo'],
    ['--sobre-amarillo', '--esmeralda'],
    ['--sobre-amarillo', '--esmeralda-hondo'],
    ['--malo', '--fondo-agrupado'],
    ['--malo', '--blanco'],
    ['--sobre-amarillo', '--malo'], // el boton de peligro con el mouse encima (parte 2)
    ['--esmeralda-texto', '--fondo-agrupado'],
    ['--esmeralda-texto', '--blanco'],
  ])('texto %s sobre %s llega a 4,5:1', (texto, fondo) => {
    expect(entre(texto, fondo)).toBeGreaterThanOrEqual(4.5)
  })

  // Los velos (fondos translucidos de avisos y etiquetas) van sobre una tarjeta.
  it.each([
    ['--esmeralda-texto', '--esmeralda-suave'],
    ['--malo', '--malo-suave'],
    ['--pizarra', '--ambar-suave'],
  ])('texto %s sobre el velo %s (en una tarjeta) llega a 4,5:1', (texto, velo) => {
    expect(entre(texto, velo, '--blanco')).toBeGreaterThanOrEqual(4.5)
  })

  // WCAG 1.4.11: el borde de un campo tiene que verse (3:1) para saber donde se escribe, sobre la
  // tarjeta y sobre el fondo (el campo de busqueda va directo sobre el fondo).
  it.each([['--blanco'], ['--fondo-agrupado']])('el borde de los campos se ve sobre %s (3:1)', (fondo) => {
    expect(entre('--borde-campo', fondo)).toBeGreaterThanOrEqual(3)
  })

  // Lo que NO se lee: la letra clara sobre el amarillo. Todo lo que se pinta de amarillo lleva
  // encima la letra oscura (--sobre-amarillo).
  it('la letra clara no se lee sobre el amarillo, y por eso lo amarillo lleva la letra oscura', () => {
    expect(entre('--pizarra', '--ambar')).toBeLessThan(3)
    const FONDO = /background(-color)?:\s*var\(--(ambar|ambar-hondo|celeste|esmeralda|esmeralda-hondo)\)/
    const COLOR = /(?<![-\w])color:\s*var\((--[a-z-]+)\)/
    const malas = reglas
      .filter(({ cuerpo }) => FONDO.test(cuerpo) && COLOR.test(cuerpo))
      .filter(({ cuerpo }) => cuerpo.match(COLOR)[1] !== '--sobre-amarillo')
      .map((r) => r.selector)
    expect(malas).toEqual([])
  })
})

// Estilo, parte 2 (la cuenta).
describe('estilo de la portada: la cuenta', () => {
  const regla = (selector) => reglas.find((r) => r.selector === selector)?.cuerpo ?? ''

  // La casilla nativa, con el esquema oscuro, es un gris que no es de la paleta: se dibuja. Vacia,
  // su borde tiene que verse (3:1, como el de un campo); marcada, amarillo con el visto oscuro.
  it('la casilla se dibuja con la paleta: borde de campo, y marcada en amarillo con el visto oscuro', () => {
    const base = regla(".casilla input[type='checkbox']")
    expect(base).toMatch(/appearance:\s*none/)
    expect(base).toMatch(/border:\s*2px solid var\(--borde-campo\)/)
    expect(base).toMatch(/background:\s*var\(--fondo-agrupado\)/)
    expect(regla(".casilla input[type='checkbox']:checked")).toMatch(/background:\s*var\(--ambar\)/)
    expect(regla(".casilla input[type='checkbox']::before")).toMatch(/background:\s*var\(--sobre-amarillo\)/)
    // Marcada y fija: el visto suave sobre el relleno se ve (3:1, es un grafico que informa).
    expect(regla(".casilla input[type='checkbox']:checked:disabled::before")).toMatch(/background:\s*var\(--suave\)/)
    expect(entre('--suave', '--relleno')).toBeGreaterThanOrEqual(3)
  })

  // Eliminar la cuenta: el unico boton rojo. Letra roja sobre su velo, y al pasar el mouse, letra
  // oscura sobre rojo lleno (los dos pares, medidos arriba).
  it('el boton de peligro va en rojo, y con el mouse encima, rojo lleno con letra oscura', () => {
    expect(regla('.boton--peligro')).toMatch(/background:\s*var\(--malo-suave\)[^}]*border-color:\s*var\(--malo\)[^}]*(?<![-\w])color:\s*var\(--malo\)/)
    expect(regla('.boton--peligro:not([disabled]):hover')).toMatch(/background:\s*var\(--malo\);\s*color:\s*var\(--sobre-amarillo\)/)
  })

  it('un campo con error no cambia de superficie: borde y halo rojos', () => {
    expect(regla('.campo-entrada--mal')).toMatch(/border-color:\s*var\(--malo\);\s*background:\s*var\(--blanco\);\s*box-shadow:\s*0 0 0 1px var\(--malo\)/)
  })
})

describe('estilo de la portada: la letra', () => {
  it('Inter en el texto y Montserrat en los titulos, con la del sistema de respaldo', () => {
    const raiz = reglas.find((r) => r.selector === ':root')
    expect(raiz.cuerpo).toMatch(/font-family:\s*var\(--paleta-fuente-texto\)/)
    expect(tokens['--paleta-fuente-texto']).toMatch(/^'Inter',\s*system-ui,\s*sans-serif$/)
    expect(tokens['--paleta-fuente-titulos']).toMatch(/^'Montserrat',\s*system-ui,\s*sans-serif$/)
    const titulos = reglas.find((r) => r.selector.startsWith(':is(h1, .titulo, .pagina-titulo, .titular)'))
    expect(titulos?.cuerpo).toMatch(/font-family:\s*var\(--paleta-fuente-titulos\)/)
  })

  // Las fuentes las pide la app al montar (marco/useFuentes.ts), no index.html: asi no frenan el
  // primer pintado. Y de un solo lugar: ni @font-face ni otra hoja que las cargue.
  it('las fuentes se piden solo desde useFuentes, a Google Fonts', () => {
    expect(fuentes).toMatch(/fonts\.googleapis\.com\/css2\?family=Inter[^']*family=Montserrat/)
    expect(sinComentariosHtml(html)).not.toMatch(/fonts\.googleapis|fonts\.gstatic/i)
    expect(sinComentarios(css)).not.toMatch(/@font-face|@import/)
    expect(sinComentarios(legal)).not.toMatch(/@font-face|@import|Montserrat|Inter/)
  })

  // Apple: el tracking depende del tamaño. Los titulos grandes lo llevan negativo; un valor
  // positivo (o ninguno) los deja con las letras separadas.
  it.each([['.titular'], ['.pagina-titulo']])('el titulo grande %s lleva tracking negativo', (selector) => {
    const r = reglas.find((x) => x.selector === selector)
    expect(r, `no esta la regla ${selector}`).toBeDefined()
    const m = r.cuerpo.match(/letter-spacing:\s*(-?[\d.]+)em/)
    expect(m, `${selector} sin letter-spacing en em`).not.toBeNull()
    expect(Number(m[1])).toBeLessThan(0)
  })
})

describe('estilo de la portada: sin adornos que estorben', () => {
  it('el unico degradado de index.css es la grilla del fondo', () => {
    const degradados = sinComentarios(css).match(/[a-z-]*gradient\([^;]*/g) ?? []
    expect(degradados).toEqual([
      'linear-gradient(var(--paleta-cuadricula) 1px, transparent 1px),\n    linear-gradient(90deg, var(--paleta-cuadricula) 1px, transparent 1px)',
    ])
  })

  it('legal.css no tiene degradados', () => {
    expect(sinComentarios(legal)).not.toMatch(/gradient\(/)
  })

  it('no carga ni usa la fuente de codigo', () => {
    expect(sinComentarios(css)).not.toMatch(/JetBrains|var\(--mono\)/)
    expect(html).not.toMatch(/JetBrains/)
  })

  // El vidrio va en las barras (la de escritorio, el titulo compacto del telefono y la de abajo) y,
  // como en la portada, en la tarjeta de los formularios. En ningun otro lado: sobre un texto largo,
  // un material translucido se come la lectura. Y siempre casi opaco: 85 % o mas.
  it('el vidrio solo va en las barras y en la tarjeta de los formularios, casi opaco', () => {
    const conVidrio = reglas
      // `[^;\s]` y no `\s*(?!none)`: con este ultimo, el `\s*` cede el espacio y « none» pasaba por vidrio.
      .filter(({ cuerpo }) => /(?<!-webkit-)backdrop-filter:\s*(?!none\b)[^;\s]/.test(cuerpo))
    // La capsula de pestañas dos veces: abajo (telefono) y arriba al centro (escritorio).
    expect(conVidrio.map((r) => r.selector)).toEqual(['.titulo-compacto', '.tarjeta', '.barra-inferior', '.barra-inferior'])
    for (const { selector, cuerpo } of conVidrio) {
      const fondo = cuerpo.match(/background:\s*var\((--[a-z-]+)\)/)
      expect(fondo, `${selector}: el fondo del vidrio no es una variable`).not.toBeNull()
      expect(color(valor(fondo[1])).alfa, `${selector} demasiado transparente`).toBeGreaterThanOrEqual(0.85)
    }
  })

  it('con «reducir transparencia», las barras y las tarjetas quedan solidas y sin desenfoque', () => {
    const bloque = bloqueMedia('prefers-reduced-transparency: reduce')
    expect(bloque, 'falta @media (prefers-reduced-transparency: reduce)').not.toBeNull()
    expect(bloque).toMatch(/\.barra-inferior,\s*\.titulo-compacto,\s*\.tarjeta,\s*\.plan-columna\s*\{[^}]*background:\s*var\(--blanco\)[^}]*(?<!-webkit-)backdrop-filter:\s*none/)
  })

  // Al imprimir, el tema oscuro daria letra clara sobre papel blanco: la etiqueta imprimible de la
  // tarjeta vuelve a negro sobre blanco.
  it('al imprimir, la etiqueta queda en negro sobre blanco', () => {
    const bloque = sinComentarios(css).match(/@media print\s*\{[\s\S]*?\n\}/)?.[0]
    expect(bloque, 'falta @media print').toBeDefined()
    expect(bloque).toMatch(/:root\s*\{\s*color-scheme:\s*light/)
    expect(bloque).toMatch(/\.etiqueta-imprimible,\s*\.etiqueta-imprimible \*\s*\{[^}]*color:\s*#000[^}]*background:\s*#fff/)
  })

  it.each([['index.css', css], ['legal.css', legal]])('%s solo usa variables que existen', (_n, hoja) => {
    const usadas = [...sinComentarios(hoja).matchAll(/var\((--[a-z0-9-]+)/g)].map((m) => m[1])
    // Las que se ponen desde el codigo (style={{ '--d': ... }}) y llevan valor por omision en el var().
    const delCodigo = new Set(['--d', '--orden', '--x', '--y', '--mx', '--my'])
    const faltan = [...new Set(usadas)].filter((v) => !(v in tokens) && !delCodigo.has(v))
    expect(faltan).toEqual([])
  })
})

// Pablo, 18-nov-2026: «saca la parte superior que dice zass». Cada pantalla abre con su titulo
// grande; al bajar, el titulo pasa a una barra fina de vidrio; en el telefono no hay barra arriba.
describe('estilo iPhone: sin la barra de la marca, con el titulo grande', () => {
  it('la cabecera ya no pinta el logo, ni el boton «Menú», ni una barra propia', () => {
    expect(cabecera).not.toMatch(/<Logo\s*\/>/)
    expect(cabecera).not.toMatch(/menu-boton/)
    expect(cabecera).not.toMatch(/cabecera-fila|nav-escritorio/)
    // El sitio conserva su nombre para el lector de pantalla.
    expect(cabecera).toMatch(/<header className="cabecera" aria-label="ZASS!">/)
  })

  // Una sola barra en todos los anchos: la misma capsula, abajo hasta 880 px y arriba desde 881.
  // Si los dos limites no se tocan, hay anchos con dos barras o con ninguna.
  it('la capsula de pestañas va abajo hasta 880 px y arriba al centro desde 881, sin hueco', () => {
    const t = sinComentarios(css)
    expect(t).toMatch(/@media \(max-width: 880px\)\s*\{[^@]*?\.barra-inferior\s*\{[^}]*position:\s*fixed[^}]*bottom:\s*var\(--barra-abajo\)/)
    expect(t).toMatch(/@media \(min-width: 881px\), \(width > 880px\)\s*\{[^@]*?\.barra-inferior\s*\{[^}]*position:\s*fixed[^}]*top:\s*var\(--capsula-arriba\)/)
    // La base la esconde: solo los dos @media la muestran, y entre los dos cubren todo ancho
    // (`width > 880px` cierra el hueco de los anchos fraccionarios entre 880 y 881, con zoom).
    expect(reglas.find((r) => r.selector === '.barra-inferior').cuerpo).toMatch(/display:\s*none/)
    expect(t).not.toMatch(/\.cabecera-fila/)
  })

  it('en escritorio «Más» es un popover bajo la capsula, no una hoja escondida', () => {
    const t = sinComentarios(css)
    expect(t).toMatch(/@media \(min-width: 881px\), \(width > 880px\)\s*\{[^@]*?\.menu-movil\s*\{[^}]*position:\s*fixed[^}]*top:\s*calc\(var\(--capsula-arriba\)/)
    expect(t).not.toMatch(/\.menu-movil\s*\{\s*display:\s*none/)
  })

  // Pablo (19-nov): en buscar-pantalla2 se leia «Contabi…» mezclado con el titulo. El titulo compacto
  // tiene que leerse limpio aunque el desenfoque no funcione: fondo de al menos 95 % de opacidad.
  it('el titulo compacto es casi opaco (95 % o mas)', () => {
    const tel = reglas.filter((r) => r.selector === '.titulo-compacto').find((r) => /position:\s*fixed/.test(r.cuerpo))
    const m = tel.cuerpo.match(/background:\s*var\((--[a-z-]+)\)/)
    expect(m, 'el titulo compacto sin fondo de variable').not.toBeNull()
    expect(color(valor(m[1])).alfa).toBeGreaterThanOrEqual(0.95)
  })

  it('el titulo compacto existe, es de vidrio y solo aparece con data-visible', () => {
    const base = reglas.filter((r) => r.selector === '.titulo-compacto')
    const telefono = base.find((r) => /position:\s*fixed/.test(r.cuerpo))
    expect(telefono, 'falta la barra fija del titulo compacto').toBeDefined()
    expect(telefono.cuerpo).toMatch(/opacity:\s*0/)
    expect(telefono.cuerpo).toMatch(/env\(safe-area-inset-top/)
    const visible = reglas.find((r) => r.selector === ".titulo-compacto[data-visible='true']")
    expect(visible?.cuerpo).toMatch(/opacity:\s*1/)
    expect(marco).toMatch(/<TituloCompacto \/>/)
  })
})

describe('estilo iPhone: el movimiento y el tacto', () => {
  it('respeta «reducir movimiento»: todo quieto, y la hoja solo con un fundido', () => {
    const bloque = bloqueMedia('prefers-reduced-motion: reduce')
    expect(bloque, 'falta @media (prefers-reduced-motion: reduce)').not.toBeNull()
    expect(bloque).toMatch(/animation:\s*none\s*!important/)
    expect(bloque).toMatch(/transition:\s*none\s*!important/)
    expect(bloque).toMatch(/\.menu-movil\s*\{\s*animation:\s*fundido\b/)
    // La transicion entre pantallas (JS) tambien pregunta.
    expect(marco).toMatch(/matchMedia\('\(prefers-reduced-motion: reduce\)'\)/)
  })

  it('las animaciones nuevas solo mueven transform y opacity', () => {
    for (const nombre of ['sube', 'cae', 'fundido']) {
      const m = sinComentarios(css).match(new RegExp(`@keyframes ${nombre}\\s*\\{([\\s\\S]*?\\})\\s*\\}`))
      expect(m, `falta @keyframes ${nombre}`).not.toBeNull()
      const props = [...m[1].matchAll(/([a-z-]+)\s*:/g)].map((x) => x[1])
      expect(props.filter((x) => x !== 'opacity' && x !== 'transform')).toEqual([])
    }
    const claves = marco.match(/\.animate\(\s*\[([^\]]*)\]/)
    expect(claves, 'Marco ya no anima la entrada de la pantalla').not.toBeNull()
    const props = [...claves[1].matchAll(/([a-zA-Z]+)\s*:/g)].map((x) => x[1])
    expect(props.filter((x) => x !== 'opacity' && x !== 'transform')).toEqual([])
  })

  // En un telefono no hay «pasar el puntero»: el primer toque deja el :hover pegado.
  it('todo :hover vive dentro de (hover: hover) and (pointer: fine)', () => {
    for (const [nombre, hoja] of [['index.css', css], ['legal.css', legal]]) {
      const fuera = sinComentarios(hoja)
        .replace(/@media \(hover: hover\) and \(pointer: fine\) \{[^{}]*\{[^{}]*\}\s*\}/g, '')
      expect(fuera.match(/[^\n]*:hover[^\n]*/g) ?? [], nombre).toEqual([])
    }
  })

  it('lo que se toca en las barras mide 44 px o mas', () => {
    for (const selector of ['.pestana', '.menu-enlace']) {
      const r = reglas.find((x) => x.selector === selector)
      const alto = r?.cuerpo.match(/min-height:\s*(\d+)px/)
      expect(alto, `${selector} sin min-height`).not.toBeNull()
      expect(Number(alto[1])).toBeGreaterThanOrEqual(44)
    }
  })

  it('la hoja no arrastra la pagina y la barra respeta la barra de inicio del iPhone', () => {
    const bloque = bloqueMedia('max-width: 880px')
    const t = sinComentarios(css)
    expect(t).toMatch(/\.menu-movil\s*\{[^}]*overscroll-behavior:\s*contain/)
    expect(t).toMatch(/--barra-abajo:\s*max\(10px,\s*calc\(env\(safe-area-inset-bottom/)
    expect(t).toMatch(/\.barra-inferior\s*\{[^}]*bottom:\s*var\(--barra-abajo\)/)
    expect(bloque).not.toBeNull()
  })
})

// Pablo (19-nov): el pie compacto, de app. Sin el logo grande, y sin perder ningun enlace.
describe('estilo iPhone: el pie', () => {
  it('no repite la marca', () => {
    expect(pie).not.toMatch(/<Logo\b/)
    expect(sinComentarios(css)).not.toMatch(/\.logo\b/)
  })

  it('el credito de OpenStreetMap (obligacion de la licencia) sigue en el pie, a la vista', () => {
    expect(pie).toMatch(/href="https:\/\/www\.openstreetmap\.org\/copyright"/)
    expect(pie).toMatch(/OpenStreetMap contributors/)
    const final = reglas.filter((r) => /^\.pie-final(\s+a)?$/.test(r.selector))
    expect(final.length).toBe(2)
    for (const r of final) expect(r.cuerpo).not.toMatch(/display:\s*none|visibility:\s*hidden|opacity:\s*0[;\s]/)
  })
})
