# JQ-23 · El panel interno en un navegador de verdad (3-dic-2026)

Pantallas: índice `/interno`, Mesa de verificación (JQ-11), Reseñas reportadas (JQ-12), Emitir tarjetas
y Auditoría (JQ-13), Indicadores (JQ-14). A **390 px** y a **1280 px**, cada una con el rol que pide su API.

## Cómo se revisó

`pruebas-navegador/revision-panel-simulado.mjs`: Chromium (Playwright) contra Vite, con las respuestas de
la API **simuladas en el navegador** (`page.route`). No toca ninguna base ni necesita la API.

Por qué simulado: dar el rol `verificador` / `administrador` a una cuenta de demostración exige escribir en
la base con psql y la clave local (lo hacen los guiones `*-interna.mjs`). Eso lo corre Joaquín, no Claude.
**Falta, entonces, la misma pasada con la API real y roles reales**: está anotado en el PR.

En cada pantalla el guion mira: captura de página completa, que no haya scroll horizontal, axe-core
(`axe.run`, inyectado desde jsDelivr; no es dependencia del proyecto), y un recorrido con Tab que tiene que
avanzar en el orden del documento y mostrar el anillo de foco en cada parada.

Lo mínimo que pedía el plan:

| Qué | Resultado |
|---|---|
| Mesa: tomar, ver documentos, resolver | OK: la tomada muestra sus 2 documentos con «Abrir»; rechazar sin motivo avisa; con motivo, vuelve a la cola con el aviso |
| Emitir una tarjeta: el código se ve una sola vez | OK: se ve al emitir; **al recargar ya no está** en la página, ni en localStorage, sessionStorage o la URL |
| Auditoría: buscar y paginar | OK: 50 filas, «Ver más antiguos» suma la página siguiente (57) |
| Indicadores: que los números cuadren | OK contra los datos simulados (3 · 33 % · 4 de 12 · 2,6 días · 2 · 2 · 7). **Contra los datos de demo reales, pendiente** (`indicadores-interna.mjs` lo hace, con psql) |

Resultado final: **83 comprobaciones OK, 0 MAL** (16 pantallas × axe, teclado, foco y desborde, más las de arriba).

## Defectos encontrados

| # | Pantalla | Defecto | Estado |
|---|---|---|---|
| D1 | Auditoría, 390 px | **axe `scrollable-region-focusable` (serio)**: la tabla se desliza de lado pero no se alcanzaba con el teclado | Arreglado: región con nombre y `tabIndex=0`; prueba nueva |
| D2 | Auditoría, 390 px | La tabla se apretaba al ancho de la pantalla: cada identificador se partía en 6 líneas y una fila medía 180 px | Arreglado: ancho mínimo de 900 px dentro de la región que se desliza; identificadores enteros |
| D3 | Indicadores | Las cifras tenían 24 px de sangría (la regla `.cifras` de la portada) y los números quedaban a distinta altura | Arreglado con subgrid: etiqueta, número y nota alineados |
| D4 | Indicadores | La fecha «la más antigua en cola» salía en 28 px, en tres líneas | Arreglado: va en tamaño de texto (`cifra-valor--texto`) |
| D5 | Reseñas reportadas | Los datos del reporte y la reseña con la sangría de 40 px del navegador (`dd`, `blockquote`) | Arreglado: lista en dos columnas (una en el celular) y la reseña como cita con borde |
| D6 | Mesa de verificación | «Sin documentos», «Vencimiento pasado» y «Entidad no reconocida» se veían igual que «2 documentos» | Arreglado: las alertas en rojo (`--malo` sobre `--malo-suave`) |
| D7 | Mesa y Auditoría, 1280 px | Los campos del formulario ocupaban 1100 px | Arreglado: 640 px como máximo |
| D8 | Pie de todo el sitio, 1280 px | «Oficios» y «Para profesionales» pegados (el margen negativo de cada lista se comía el espacio entre grupos) | Arreglado: 16 px entre grupos, lo mismo que entre enlaces |

Visto y **no** cambiado (para decidir):

- Mesa: cuando el nombre de la entidad es largo, la línea «Prestador · Entidad: …» tiene un interlineado
  alto (el enlace del prestador mide 44 px de alto para el dedo).
- El panel sigue con el estilo claro de antes; pasarlo al estilo oscuro de la portada es la tarea 5 de la cola.

## Capturas

En `informes/jq23/`: `antes-*` y `despues-*` de auditoría (390), indicadores (1280), reportes (390), la
mesa (1280, con las etiquetas de alerta y el pie) y la credencial tomada (1280); y la tarjeta emitida (390).
Las capturas de página completa muestran la barra inferior y el título compacto a media página: son
elementos fijos, en la pantalla real van abajo y arriba.
