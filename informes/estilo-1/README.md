# Estilo, parte 1: el estilo base de la portada en todo el sitio

Tarea 5 de plan-joaquin, parte 1 de 6. Base: `j/landing-fase1` (#247). Solo estilos: no cambia
ningún texto, ruta ni lógica.

## Qué cambia

- **Paleta en un solo lugar.** `src/index.css` abre con el bloque 1 (`--paleta-*`, en oklch, los
  colores de la portada) y el bloque 2, que los reparte en los nombres que ya usaba el sitio
  (`--blanco` es ahora la superficie de las tarjetas y `--pizarra`, el color de la letra). Fuera de
  `:root` no queda ningún color escrito a mano, y una prueba lo vigila. Viene del tema
  `j/tema-industrial` (f4317f0), **sin** el interruptor (`?tema=` ni `BotonTema`).
- **Letra.** Montserrat en los títulos e Inter en el texto, en todo el sitio. Las pide la app al
  montar (`marco/useFuentes.ts`, desde Google Fonts, como hacía la portada); `useFuentesLanding.ts`
  se va. `index.html` no las carga, para no frenar el primer pintado.
- **Marco.** La cabecera de escritorio y la barra inferior del teléfono (la cápsula de vidrio, con la
  pestaña «Guardados» de JQ-22), la hoja «Más» y el pie. La pestaña puesta va en amarillo con el
  ícono oscuro.
- **Formularios y /planes.** La tarjeta de los formularios en vidrio, como en la portada; campos con
  un halo de foco amarillo de 3 px. En /planes **solo estilos** (zona de Pablo).
- **Arranque.** `theme-color`, el manifiesto y `sin-conexion.html` pasan a `#0C1A22` (el fondo
  nuevo), así que al abrir no hay un destello de otro color.
- **Impresión.** La etiqueta imprimible de la tarjeta vuelve a negro sobre blanco.

## Cómo se revisó

`pruebas-navegador/revision-estilo.mjs` recorre 43 rutas a 390 y 1280 px, con API simulada y cuatro
perfiles (anónimo, cliente, prestador, interno). En cada pantalla revisa:
- desborde horizontal;
- axe;
- una segunda pasada de contraste sin la grilla del fondo (con la grilla, axe deja el contraste como
  «incompleto»);
- el teclado: «Saltar al contenido» primero, orden de documento y foco visible en cada parada.

Para que «antes» y «después» sean comparables, el mismo guion se corrió sobre `j/landing-fase1` sin
cambios.

| | Antes | Después |
|---|---|---|
| Comprobaciones MAL | 4 | 4 |
| Contraste medido bajo 4,5:1 | 0 | 0 |

Las 4 fallas son las mismas antes y después, en `ficha-resenas` y `mis-resenas`. Son de estructura y
**no son de esta parte**: se arreglan en el JSX, en la parte 5.
- `aria-prohibited-attr`: las estrellas son `<span aria-label="5 de 5">` y les falta `role="img"`.
- `heading-order`: la ficha salta a un `h4`.
- `landmark-complementary-is-top-level`: hay un `<aside>` dentro de otro landmark.

**Campos de hora y fecha (Mi agenda).** Chrome deja una parada de teclado más en el ícono del
selector. Ahí el anillo lo dibuja el propio Chrome (un cuadro claro alrededor del reloj), y desde la
página no se puede medir. Se comprobó a la vista y el guion la informa aparte.

## Pruebas

- `guia-v3.prueba.js` se reescribió para el estilo nuevo, con el mismo propósito. Mide en oklch los
  pares de contraste y verifica:
  - que la letra clara no vaya sobre el amarillo;
  - que la paleta esté en un solo lugar;
  - que las fuentes se pidan solo desde `useFuentes`;
  - que el único degradado sea la grilla del fondo;
  - que el vidrio quede en las barras y en la tarjeta, con 85 % de opacidad o más;
  - que la impresión salga en negro sobre blanco.
- `mantenimiento-guia-v3.prueba.js`: la página de mantenimiento vive en `functions/_middleware.js`
  (N3) y **no se cambió**. Su paleta v3 queda congelada dentro de la prueba.
- `manifiesto.prueba.js`: el arranque en `#0C1A22`, ahora también para `sin-conexion.html`.
- `useFuentes.prueba.tsx` (nueva): la app pide Montserrat (con el 700) e Inter en cualquier ruta, una
  sola vez, y las quita al desmontar.

Cada prueba nueva o reescrita cayó con su mutación: terciario a L .50, letra clara sobre la zona
amarilla, un oklch fuera de la paleta, el vidrio de la tarjeta al 60 %, la fuente sin el 700 y el
fondo de `sin-conexion.html` en blanco. Después de cada mutación, el hash del archivo volvió a ser
el original.

`npm run prueba`: 101 archivos, 1132 pruebas, todas pasan · `tsc -b` sin errores · `oxlint`: los
mismos 13 avisos que la base.

## Capturas

`antes/` y `despues/`: cabecera, hoja «Más» y pie, a 390 y 1280 px, en `/buscar?q=contadora` con
sesión de cliente. Las capturas de todas las rutas quedan fuera del repo.
