# Estilo, parte 2: la cuenta

Tarea 5 de plan-joaquin, parte 2 de 6. Base: `j/estilo-1-base` (#253). Solo CSS (`src/index.css`):
no cambia ningún texto, ruta ni lógica, y **no se tocaron `MiCuenta.tsx` ni `MiSeguridad.tsx`**.

## Pantallas

Entrar (con el código de dos pasos), Crear cuenta, Completar datos (ES-2), Verificar correo,
Recuperar y Restablecer contraseña, No fui yo, Mi cuenta, Seguridad de mi cuenta, Avisos y
Mi actividad.

## Qué cambia

- **Títulos dentro de una tarjeta** (`.tarjeta .titulo`): un escalón bajo el título de página. A
  390 px, «Verificación en dos pasos» ocupaba media pantalla. También se ve en las tarjetas de
  Activar tarjeta y Ofrecer servicios, que usan la misma clase.
- **Botones de texto largo dentro de una tarjeta:** parten en líneas parejas.
- **Campos con error:** borde y halo rojos sobre la misma superficie. Antes, el velo rojo encima
  de la tarjeta dejaba el campo de un gris rojizo turbio.
- **Casillas:** dibujadas con la paleta. La nativa, con el esquema oscuro, era un gris ajeno al
  sitio.
  - Vacía: borde de campo.
  - Marcada: amarillo con el visto oscuro.
  - Marcada y fija («siempre por correo»): gris con el visto suave.
  - Los radios siguen siendo nativos.
  - El editor de zonas (Mi ficha, parte 3) también usa esta casilla.
- **Mi cuenta:**
  - Nombre y correo como filas de una lista agrupada. Antes era la lista por defecto del navegador,
    con sangría.
  - Las consecuencias de eliminar llevan viñetas rojas y hay aire antes del campo.
  - El botón «Eliminar mi cuenta para siempre» va en rojo. No tenía estilo propio.
- **Seguridad:**
  - Los códigos de respaldo, en celdas.
  - La clave para escribir a mano, en un recuadro que corta si no cabe.
  - El QR sigue con su fondo blanco propio.
- **Avisos:** «Qué avisos quieres recibir» baja a título de sección, con aire sobre el bloque de
  arriba. «Correo» y «Push» quedan separados.

## «seguridad» en minúscula, en Avisos

No era un texto del sitio. Salía de los datos simulados del guion de revisión, que inventaban un
grupo `seguridad` que la API no manda. Los grupos reales (`PreferenciasAviso.Grupos`: citas,
recordatorios, reseñas, perfil, cobros) tienen todos su título en `Avisos.tsx`. Se corrigió la
simulación. No hay texto que cambiar.

## Cómo se revisó

`pruebas-navegador/revision-estilo.mjs` ahora revisa también **estados** a los que no se llega solo
con abrir la ruta:
- Entrar con los campos vacíos y con la contraseña mala.
- El código de dos pasos al entrar, y ese código equivocado.
- Crear cuenta con los campos vacíos.
- Completar datos, vacío y con errores.
- Verificar correo: bien y con el enlace vencido.
- Recuperar contraseña ya enviada.
- Restablecer contraseña con enlace.
- Activar la verificación en dos pasos (el QR) y los códigos de respaldo.
- La verificación en dos pasos activa y el formulario para desactivarla.
- Mi cuenta con la contraseña escrita.

Los mensajes de error que se muestran son los reales de la API (`ServicioSesion`, `ServicioMfa`,
`ServicioCuenta`).

Cada estado se revisa a 390 y 1280 px con axe, el contraste sin la grilla, el desborde y el
teclado. «Antes» es el mismo guion contra `j/estilo-1-base` sin cambios. «Después» revisa todo el
sitio, no solo la cuenta.

| | Antes | Después |
|---|---|---|
| Capturas (rutas y estados, a 390 y 1280 px) | 118 | 118 |
| Comprobaciones MAL | 4 | 4 |
| Contraste medido bajo 4,5:1 | 0 | 0 |

Las 4 son las fallas conocidas de axe en `ficha-resenas` y `mis-resenas` (estructura, JSX), y van en
la parte 5. Ninguna pantalla ni estado de la cuenta tiene fallas, ni antes ni después.

Además, el guion ahora cuenta como falla una página que no llega a abrir. Antes, ese error cortaba
la corrida y el resumen salía como si hubiera terminado. Pasó en la primera corrida del «antes», que
se completó después con los estados que faltaban.

## Pruebas

En `guia-v3.prueba.js` se agregaron:
- La casilla se dibuja con la paleta: borde de campo, amarilla al marcarla y con el visto oscuro.
  Marcada y fija, el visto suave llega a 3:1.
- El botón de peligro va en rojo; con el mouse encima, rojo lleno con letra oscura (par de
  contraste nuevo).
- Un campo con error no cambia de superficie.

Cada una cayó con su mutación, y el hash del archivo volvió a ser el original:
- el visto en letra clara;
- la letra clara sobre el rojo del botón;
- el velo rojo de vuelta en el campo;
- un rojo más oscuro en la paleta, que hizo caer cuatro pares de contraste.

`npm run prueba`: 101 archivos, 1136 pruebas, todas pasan · `tsc -b` sin errores · `oxlint`: los
mismos 13 avisos que la base.

## Capturas

`antes/` y `despues/`:
- Mi cuenta a 1280 px.
- A 390 px: Seguridad, sus códigos de respaldo, Avisos, Completar datos con errores y Crear cuenta.

Las capturas de todas las rutas y estados quedan fuera del repo.
