# Plan de trabajo de Joaquín — al 28 de noviembre de 2026

El plan del equipo entero está en `PLAN-TERMINAR-LA-WEB.md`. Este archivo es tu cola y tu permiso para avanzar. Manda sobre
cualquier lista anterior (`TRASPASO.md`, `TRASPASO-12-NOV.md`, la versión vieja de este archivo en
la rama `plan-joaquin`): esas tienen cosas que ya están hechas.

**Si retomas desde cero, dile a Claude: «sigue con plan-joaquin de zass».** Él lee esto,
`ESTADO.md` y `CONTRIBUIR.md`, y sigue por la primera tanda sin terminar.

---

## ⚡ Actualización del 28-nov — TU COLA NUEVA (lee esta sección primero)

**Casi todo lo que tenías está fusionado.** JQ-1 a JQ-17, todos los borradores heredados (#171, #130, #106, #107, #98, #103, #128) y JQ-6 están en `main`. **Buen trabajo.** Lo que sigue es terminar lo que queda y las tareas nuevas.

**Tu cola, en este orden** (lo de arriba bloquea a lo de abajo):

| Orden | ID | Qué | Urgencia |
|---|---|---|---|
| 1 | **JQ-22** | Guardados en la navegación + **defecto D1** (botones tapados en el celular) | **Alta**: D1 es un defecto real que impide tocar los botones bajo las tarjetas |
| 2 | **JQ-18** | Fotos de trabajos, **la pantalla** (T69 ya está en `main`, así que arranca) | Alta: sin ella el prestador no puede subir fotos |
| 3 | **JQ-19a** | Estilo iPhone: las pantallas de la cuenta (Entrar, Crear cuenta, Recuperar, Verificar, No fui yo, Quitar MFA) | Alta: primera impresión del usuario |
| 4 | **JQ-23** ⭐ NUEVA | **Revisar en navegador las pantallas del panel interno** (JQ-11 a JQ-14, que las construyeron agentes). A 390 px y a 1280 px. Reportar defectos y arreglarlos. Ver detalle abajo | Media: en este proyecto, mirar por primera vez encuentra defectos siempre |
| 5 | **JQ-19b** | Estilo iPhone: el prestador (Ofrecer servicios, Mi ficha, Mi agenda, Mis tarjetas, Mis reseñas, Mis credenciales) | Media |
| 6 | **JQ-19c** | Estilo iPhone: reseñas, tarjetas y legal | Media |
| 7 | **JQ-24** ⭐ NUEVA | **Esqueletos de carga** en las pantallas que traen datos (Buscar, Ficha, Mis citas, Planes, Panel interno). Ver detalle abajo | Media: se nota mucho en el celular |
| 8 | **JQ-19d** | Estilo iPhone: el panel interno (escritorio, estilo iPad) | Media |
| 9 | **JQ-25** ⭐ NUEVA | **Lazy loading de rutas**: partir el bundle por ruta con `React.lazy`. Hoy pesa 545 kB; el panel interno, el MFA y las páginas de administración no tienen por qué cargar en la portada. Ver detalle abajo | Baja: mejora de rendimiento, no bloquea abrir |
| 10 | **JQ-21** | Correr `verificacion-interna.mjs` del #159 y dejar el resultado en un PR | Baja |

**Lo que NO es tuyo (no lo toques):**
- Pablo: seguridad (ya cerrada), producción (migraciones, Render, Cloudflare), el secreto X-Origen (P-11), la prueba final (P-8)
- Esteban: ES-4 «Mi cuenta» (ya existe `MiCuenta.tsx` y `MiSeguridad.tsx`), ES-5 eliminar la cuenta, ES-6 Flow en producción, ES-7 boleta, ES-8 cupones

---

### JQ-23 — Revisar en navegador las pantallas del panel interno · N2 · NUEVA

Las pantallas del panel (JQ-11 a JQ-14: `MesaDeVerificacion`, `ReportesDeResenas`, `EmitirTarjetas`, `Auditoria`, `Indicadores`) las construyeron agentes y se fusionaron sin que nadie las viera en un navegador de verdad. En este proyecto, eso siempre encuentra defectos.

Qué tiene que quedar:
- Recorrer **cada pantalla** con el rol correcto (`verificador` para la mesa y los reportes; `administrador` para emitir tarjetas, auditoría e indicadores).
- Capturas a **390 px** (celular) y a **1280 px** (escritorio).
- Listar los defectos que encuentres en un PR, con captura. Arreglar los que puedas; los que no, dejarlos anotados.
- **Mínimo que probar**: la mesa de verificación (tomar, ver documentos, resolver); emitir una tarjeta (que el código se muestre una sola vez); la auditoría (buscar y paginar); los indicadores (que los números cuadren con los datos de demostración).

**Mutación:** emitir una tarjeta y recargar la página: el código NO debe seguir visible.

### JQ-24 — Esqueletos de carga (loading skeletons) · N2 · NUEVA

Hoy cuando una página espera datos de la API, se ve en blanco o con un «Cargando…». En el celular eso se nota mucho. Esqueletos de carga (rectángulos grises que imitan la forma del contenido) hacen que la app se sienta rápida.

Qué tiene que quedar:
- Componente reutilizable `Esqueleto` en `frontend/src/componentes/` (rectángulos con animación de pulso, respeta `prefers-reduced-motion`).
- Usado en al menos: **Buscar** (tarjetas de persona), **Ficha** (datos del prestador), **Mis citas** (lista), **Planes** (las tres columnas) y **Panel interno** (la mesa).
- **Sin JavaScript extra**: solo CSS + el mismo layout que el contenido real. `Esqueleto` recibe `alto`, `ancho` y `redondo` (para avatares).
- Prueba: que el esqueleto aparezca mientras `cargando` es `true` y desaparezca cuando llegan los datos. **Mutación:** quitar el esqueleto de Buscar y la prueba cae.

### JQ-25 — Lazy loading de rutas · N2 · NUEVA

El bundle principal pesa **545 kB** (minificado). Las rutas del panel interno, MFA, emitir tarjetas y auditoría no las necesita alguien que entra por primera vez. Partirlas con `React.lazy` + `Suspense` reduce la carga inicial.

Qué tiene que quedar:
- Cada grupo de rutas (panel interno, cuenta, MFA, tarjetas) se importa con `React.lazy`.
- El `Suspense` muestra el esqueleto de JQ-24 (o el de la ruta, si JQ-24 ya está).
- El bundle principal baja de **500 kB** (medir con `npx vite-bundle-visualizer` o con el reporte de `npm run build`).
- Prueba de navegador: que cargar `/interno/verificacion` no descargue el código de `/planes`, y viceversa.
- **Mutación:** quitar el `lazy` de una ruta y el tamaño del chunk principal sube.

---

## 00. Plan para terminar la web (Pablo, 21-nov) — LÉELA PRIMERO

Pablo pidió un plan para que los tres terminemos la web. Está entero en **`PLAN-TERMINAR-LA-WEB.md`**,
en la raíz del repositorio. **Tu carril es la interfaz**, y desde hoy hay una regla nueva:

> **`frontend/src/index.css`, `frontend/src/marco/` y los componentes compartidos (`frontend/src/componentes/`)
> son solo tuyos.** Pablo, Esteban y Claude usan las clases que ya existen; si les falta un estilo, te lo
> piden en su PR. Así nadie pisa el CSS de otro al unir.

**Tu cola, en este orden** (lo de arriba bloquea a lo de abajo):

| Orden | ID | Qué | Por qué en ese lugar |
|---|---|---|---|
| 1 | **#171** | Las pantallas del pago con estilo (sección 0a) | JQ-17 se apoya en él |
| 2 | **JQ-17** | La pantalla de los tres planes (sección 0b) | **Bloquea la publicación**: sin ella Pablo no puede desplegar los planes nuevos |
| 3 | **#167** | Mis estadísticas (JQ-8), solo con `permiteEstadisticas` | Le faltan 4 choques con `main` |
| 4 | **#163** | Indicadores del panel (JQ-14, API-60) | Le faltan 6 choques con `main` |
| 5 | **JQ-18** | Fotos de trabajos, la pantalla | Espera que el servidor (la T69 de Claude) esté en `main` |
| 6 | **#168 · #169** | La foto en la portada (JQ-15) · borradores abandonados (JQ-16) | Ya están hechos en borrador |
| 7 | **JQ-19a → d** | El estilo iPhone en todas las pantallas que faltan | La tanda más larga |
| 8 | **JQ-20** | Los borradores heredados que quedan | |
| 9 | **JQ-21** | Correr `verificacion-interna.mjs` del #159 | Chica |
| 10 | **JQ-22** | «Guardados» en la cabecera y la barra inferior, y el corazón (22-nov) | Chica, pero sin ella nadie encuentra sus guardados |

**El #76 (eliminar mi cuenta) ya no es tuyo:** pasa a Esteban como ES-5, junto con la nueva pantalla «Mi cuenta».

### JQ-18 — Fotos de trabajos, la pantalla · N2 · después de la T69

El servidor lo hace Claude (rama `archivos/fotos-trabajos`). Cuando esté en `main`:

- En **«Mi ficha»**: subir, ordenar y quitar fotos de trabajos. El tope lo da el plan (`maxFotosTrabajos`):
  al llegar al tope, el botón de subir se cambia por qué plan permite más.
- En la **ficha pública**: una galería que abre cada foto en grande, con su texto alternativo.
- Reutiliza lo de la foto de perfil (`FotoDePerfil.tsx`): mismas validaciones y mismos mensajes.
- **Mutación:** subir una foto más allá del tope tiene que fallar en la API, no solo esconderse en la pantalla.

### JQ-19 — El estilo iPhone en todas las pantallas · N2 · cuatro PR

Hoy solo lo tienen Inicio, Buscar, Ficha y Mis citas (#131). La guía es `DISENO-ESTILO-IPHONE.md` (te la pasa
Pablo): fondo agrupado `#F2F2F7`, tarjetas blancas en listas agrupadas, letra del sistema, el celeste y el ámbar
solo como acento, título grande que se compacta al bajar. **Un PR por grupo**, con capturas antes y después a
390 px y a 1280 px:

| PR | Pantallas |
|---|---|
| **JQ-19a** · la cuenta | Entrar, crear cuenta, recuperar y restablecer contraseña, verificar correo |
| **JQ-19b** · el prestador | Ofrecer servicios, Mi ficha, Mi agenda, Mis tarjetas, Mis reseñas, Mis credenciales |
| **JQ-19c** · reseñas, tarjetas y legal | Escribir reseña, todas las reseñas, `t/:segmento` y los tres estados de tarjeta, términos, privacidad, profesionales |
| **JQ-19d** · el panel interno | Verificador, reportes, tarjetas, auditoría, indicadores (en el escritorio, estilo iPad) |

Accesibilidad igual que en el #131: `axe` en 0 y el teclado en orden (la navegación no puede quedar al final del Tab).

### JQ-20 — Los borradores heredados que quedan · N2

Actualizar con `main` y fusionar **#130, #106, #107 y #98**. **Rehacer o cerrar** el #103 (choca con `index.css`)
y el #128 (la página de mantenimiento sigue en el estilo v3). Al terminar no queda ningún borrador tuyo abierto.

### JQ-22 — «Guardados» en la navegación · N2 · chica (agregada el 22-nov)

Los favoritos ya están en `main` (#195): botón «Guardar» en la ficha y en `/buscar`, y la pantalla
`/mis-guardados`. Pero **solo se llega a ella desde la ficha («Ver tus guardados») y desde la
portada («Cambiar»)**. Falta:

- El enlace «Guardados» en la `Cabecera` y en la barra inferior (son tuyas: `marco/`).
- El ícono de corazón en `marco/Icono.tsx` (hoy el botón usa `estrella` porque no había corazón).
- **Defecto D1, visto en un navegador real el 21-nov (gravedad alta en el celular): los botones bajo
  las tarjetas quedan TAPADOS por la tarjeta siguiente y no se pueden tocar.** En `/buscar` con sesión, a
  390 px, de 4 «Guardar» solo el último se puede tocar (`elementFromPoint` devuelve el monograma de la
  otra persona); en escritorio pasa con el primero de la fila de arriba cuando hay segunda fila; en
  `/mis-guardados` a 390 px queda tapado el «Quitar» del primero. **Causa probable:** en `index.css`
  (~406-408) `.tarjeta-persona { height: 100% }` llena el `li` y el botón, hermano de la tarjeta dentro del
  mismo `li`, se sale por abajo; en el celular empeora con `.tarjetas-rejilla { gap: 0; overflow: hidden }`
  (~1257). Los botones están en `PaginaBuscar.tsx` (~374) y en el `li` de `ListaDeGuardados` en
  `MisGuardados.tsx`. Capturas en `zass-tareas/navegador-noche/capturas` (las tiene Pablo).
- De paso, mirar en el celular la pantalla nueva de **activar la tarjeta** (`/tarjeta/sin-activar/{segmento}`, #199), que se hizo con las clases existentes.

### JQ-21 — Verificar el panel interno · N1

Correr `verificacion-interna.mjs` del #159 y dejar el resultado en el PR.

---

## 0b. JQ-17 — La pantalla de los tres planes (Pablo, 20-nov) · N2

**Decisión de Pablo:** ZASS! tiene tres planes. **El del medio, el Profesional, tiene que ser la elección obvia.**
Detalle completo en `zass-tareas/postulacion/07-planes-de-cobro.md` (te lo pasa Pablo en PDF).

| | Esencial | **Profesional** ⭐ | Equipo |
|---|---|---|---|
| Precio (IVA incluido) | $7.990 | **$12.990** | $24.990 |
| Servicios / tarjetas activas | 5 / 1 | 15 / 3 | 15 por profesional / 10 |
| Estadísticas, fotos de trabajos, verificación prioritaria | — | ✅ | ✅ |
| Estado | Activo | Activo | **Inactivo: «Próximamente»** |

**Espera a que esté en `main` la T67** (la hacen los modelos gratis): crea el plan `profesional`, deja `mensual` como «ZASS! Esencial»,
crea `equipo` inactivo y agrega a cada plan `maxFotosTrabajos`, `permiteEstadisticas` y `verificacionPrioritaria`. Hasta entonces
puedes adelantar el diseño, pero no lo fusiones antes.

**Qué tiene que quedar en `/planes`:**

- **Tres columnas**: Esencial, Profesional y Equipo, en ese orden. **El Profesional al centro, destacado** (más alto o con borde)
  y con la etiqueta **«El más elegido»**. En el celular, el Profesional va primero.
- Lo que incluye cada uno, **leído de la API** (`/api/planes`), no escrito a mano en la pantalla. Lo que el plan no tiene se
  marca como que no lo tiene, para que se note la diferencia.
- **El Equipo como «Próximamente»**: se ve, pero sin botón de contratar (la API no lo devuelve porque es inactivo; muéstralo con
  datos fijos solo para ese caso y escribe en el PR por qué).
- **El Fundador**, mientras queden cupos: un aviso arriba, *«El plan de $12.990, a $5.990 para siempre. Quedan N de 50»*.
- Debajo de todo: *«Ningún plan compra un mejor lugar en la búsqueda.»*
- Funciona con tu **#171** (pantallas del pago con estilo): hazlo sobre él o después de fusionarlo.

**Después, en tu JQ-8 (#167):** las estadísticas se muestran solo si el plan tiene `permiteEstadisticas`. A quien no lo tiene,
muéstrale qué se pierde y un botón para pasarse al Profesional.

**Y cuando la T69 esté en `main`:** la pantalla para subir y ordenar las fotos de trabajos en «Mi ficha», y mostrarlas en la
ficha pública. Eso será la JQ-18.

---

## 0a. Los borradores de interfaz que heredas (Pablo, 20-nov) — LÉELA PRIMERO

Desde el 20-nov **la interfaz es tuya**, y Pablo decidió que heredes los 8 borradores de interfaz que tenía Claude.
Todos tenían el CI en verde el 20-nov, pero se escribieron antes de varias fusiones grandes: **actualiza cada uno con `main`
antes de tocarlo**, porque pueden traer choques. Trabajas **en la misma rama del PR** (eres colaborador: puedes hacer push ahí).

| Orden | PR | Qué trae | Ojo |
|---|---|---|---|
| 1 | **#171** | Las pantallas del pago con estilo: `/planes`, `/pago/inscripcion`, `/planes/listo` (defectos 4 y 5 de tu JQ-7) | Es lo que más se ve: hoy `/planes` sale sin estilo. Solo `index.css` |
| 2 | **#130** | Fechas en castellano: «21 de noviembre», no «21 De Noviembre» | Chico |
| 3 | **#106** | «Mis citas» enlaza la ficha y la reseña; la tarjeta muestra comuna y distancia; `/buscar` con descripción propia | |
| 4 | **#107** | Menú del teléfono: Escape lo cierra y devuelve el foco; un oficio vacío invita a ofrecerlo | Accesibilidad |
| 5 | **#98** | Compartir una ficha y búsquedas recientes | |
| 6 | **#103** | Guías de interfaz de Vercel aplicadas a ZASS! | Toca muchos archivos: déjalo para cuando los demás estén fusionados |
| 7 | **#128** | La página de mantenimiento con la guía v3 | Es la página que hoy se ve en `zass.cl`: pruébala bien |
| ~~8~~ | ~~**#76**~~ | ~~Eliminar mi cuenta (CS-04)~~ | **Desde el 21-nov es de Esteban (ES-5).** No lo toques |

**Cómo se cierra cada uno:** actualízalo con `main`, revísalo en el navegador a 390 px y a 1280 px, quita el estado de borrador
(«Ready for review») y anota en el PR qué cambiaste. Claude lo revisa y lo fusiona (regla del 20-nov). Si un borrador ya no
tiene sentido, ciérralo y explica por qué en el PR.

---

## 0. Actualización del 20 de noviembre — LÉELA PRIMERO

**JQ-9 ya no es tuya: la está programando Claude** (rama `archivos/jq9-fotos-documentos`). No la
empieces. Tu **JQ-7** está en el **PR #151**: si te piden cambios ahí, eso va antes que lo nuevo.

**Lo que hoy tiene dueño, y no tienes que tocar:**

| Qué | Quién |
|---|---|
| JQ-9: fotos y documentos (`IAlmacenDeArchivos`, `EndpointsArchivos.cs`, `FotoDePerfil.tsx`, la sección de documentos de `MisCredenciales.tsx`) | Claude |
| La pasarela Flow (`Pagos/`, `Pasarela.cs`) | Claude |
| El bloqueo de tarjetas tras 5 intentos (PR #149, `ServicioTarjetas.ActivarAsync`) | Otra IA |
| La limpieza de la prueba del día de Chile (`ApiAgendaPruebas.cs`) | Otra IA |
| ~~Los borradores de interfaz #98, #103, #106, #107, #128, #130 y el #76~~ **Ahora son tuyos** (ver «Los borradores de interfaz que heredas», abajo) | ~~Claude~~ **Joaquín** |
| **Desde el 20-nov, Esteban (`lazyctm`)**: la gracia de 7 días del cobro fundador, completar los datos de las cuentas antiguas, y las notificaciones push con API-43 y API-45. Ver `PLAN-ESTEBAN.md` | Esteban |

**Por qué esta cola:** el backend de todo lo INTERNO ya existe y está probado: la cola del
Verificador (API-29, 30, 31), la moderación de reseñas (API-52, 53), emitir tarjetas (API-59) y la
auditoría (API-61). **Pero ninguna pantalla usa `/api/interno`.** Hoy, para verificar un título o
retirar una reseña ofensiva, alguien tendría que tocar la base a mano. Sin estas pantallas, ZASS!
no se puede operar el día que abra.

Las reglas de siempre siguen valiendo (sección 2 y sección 4): mutación anotada en cada PR, CI en
verde, una migración a la vez y avisada. Un PR por tarea.

### JQ-11 — El panel interno y la mesa del Verificador · N3 · la base de las demás

1. **La puerta:** una sección `/interno` en el frontend, que solo se ve con el rol `verificador` o
   `administrador` (`usuario.roles`, igual que `MiFicha` mira `prestador`). Sin el rol, la ruta
   responde como una página que no existe, no como «prohibido»: no se anuncia que hay un panel. Con
   el rol, un enlace en el menú «Más». Fuera del índice de Google (`useMeta({ noindex: true })`).
2. **La mesa de verificación** (`/interno/verificacion`), con lo que ya existe:
   - la cola (API-29), la más antigua primero, con el prestador, la credencial, la entidad, si la
     entidad no está reconocida y si viene **sin documentos**;
   - **tomar** (API-30): muestra cuánto queda de la reserva de 30 minutos. Si otro la tomó, dilo
     claro (409);
   - los **documentos de respaldo**: la lista viene en `respaldo` de la credencial tomada, y cada
     uno se abre en una pestaña nueva con `GET /api/interno/credenciales/{id}/documentos/{doc}`
     (API-74). **API-74 llega con JQ-9**: construye contra ese contrato, y si JQ-9 no está en
     `main` cuando abras el PR, dilo en el PR;
   - **resolver** (API-31): verificar, rechazar (el motivo es obligatorio: los del enum
     `MotivoRechazo`, más el texto) o pedir antecedentes. Si viene sin documentos y se verifica,
     el texto mínimo es de 20 caracteres (lo exige la API: muestra su mensaje tal cual).
3. Pruebas de interfaz de todo lo anterior, y **una de navegador** (`frontend/pruebas-navegador/`)
   que recorra cola → tomar → abrir un documento → verificar, con un usuario con el rol puesto por
   base.

**Mutación mínima:** mostrar el panel sin el rol, y resolver un rechazo sin motivo.

### JQ-12 — Moderación de reseñas · N2

En el mismo panel, `/interno/reportes`: la cola de reportes abiertos (API-52, «sin los propios») y
resolver cada uno (API-53): **mantener o retirar, con motivo**. Muestra la reseña completa, quién
reportó (sin su correo) y el motivo del reporte. Después de resolver, sale de la cola sin recargar
la página. Pruebas, y la mutación: que se pueda mandar sin motivo.

### JQ-13 — Emitir tarjetas y consultar la auditoría · N3

Dos pantallas del panel, solo para `administrador`:

1. **Emitir tarjetas** (API-59): emite una tarjeta y **muestra el código de activación UNA sola
   vez**, con su QR y un botón para imprimir la etiqueta que va en el sobre. Una recarga NO lo
   vuelve a mostrar: la API no lo devuelve dos veces, y la pantalla tiene que dejarlo claro antes
   de cerrar («anótalo o imprímelo ahora»). Para el QR ya existe `componentes/tarjetas/matrizQr.ts`
   (sobre `qrcode-generator`): reúsalo, no agregues otra biblioteca.
2. **Auditoría** (API-61): buscar el rastro por entidad o por actor, paginado hacia atrás con el
   cursor que ya da la API. Solo se muestra lo que la API devuelve: nada de pedir columnas que no
   están.

**Mutación mínima:** que la pantalla de emitir guarde el código en `localStorage` (no tiene que
estar en ningún lado después de cerrar), y que un `verificador` sin `administrador` vea estas
pantallas.

### JQ-14 — Indicadores de la operación (API-60) · N2 · backend + pantalla

`GET /api/interno/indicadores` **no existe**: está en `api-rest.md` («tiempos de revisión, tasa de
rechazo, avisos fallidos»). Constrúyelo **sin migración**: todo sale de tablas que ya existen
(los `DbSet` `Verificaciones`, `Credenciales`, `Notificaciones`, `ReportesResena` y `Tarjetas`
de `ZassDbContext`).

- Mínimo: credenciales en cola y la más antigua; tiempo medio entre enviar a revisión y resolver
  en los últimos 30 días; tasa de rechazo; avisos (correos) fallidos en los últimos 7 días;
  reportes abiertos; tarjetas emitidas sin activar.
- Grupo de tasa **S**, solo para `administrador`, y su nombre en el inventario
  (`El_inventario_de_endpoints_es_el_que_esta_documentado`) y en `api-rest.md`.
- Pantalla `/interno/indicadores` con esos números: cifras, no gráficos.
- Pruebas de integración con datos armados a mano, donde cada cifra se pueda calcular de cabeza.
  **Mutación:** contar los rechazos de más de 30 días.

### JQ-15 — La foto en toda la web · N2 · chica · DESPUÉS de que JQ-9 esté en `main`

JQ-9 pone la foto en la ficha, en la búsqueda y en «Mi ficha». Quedan sin foto:

- **«Recién llegados» de la portada:** `/api/comunidad` no trae `urlFoto`. Agrégalo al DTO y pásalo
  a `<Monograma foto=…>`.
- **Las sugerencias de la barra de búsqueda** (`BarraDeBusqueda.tsx`, el `Monograma` de tamaño `p`).

Pruebas, y mirarlo en un navegador con una persona con foto y otra sin foto.

### JQ-16 — Borradores de credenciales abandonados (CU-05 4D.3) · N2 · DESPUÉS de JQ-9

«Un borrador sin actividad por 90 días se elimina junto con sus archivos, tras un aviso a los 83
días.» Hoy nadie lo hace, y con JQ-9 un borrador ya puede tener documentos guardados.

- Un trabajo del planificador (`Zass.Infraestructura/Fondo/`, mira cómo corren los que ya existen):
  a los 83 días encola el aviso (idempotente por clave: el mismo borrador no se avisa dos veces);
  a los 90 borra la credencial **y sus archivos** con `IAlmacenDeArchivos.BorrarAsync`, después
  de que la base confirmó (igual que `ServicioCredenciales.EliminarAsync`).
- «Actividad» = creación o último documento subido. Si eso no alcanza para decidirlo bien sin
  migración, **dilo en el PR y espera**.
- Pruebas con el reloj de prueba (día 82: nada; 83: un aviso; 84: el mismo aviso, no otro; 90:
  borrada y sin archivos en disco). **Mutación:** borrar sin pasar por el aviso.

Después de estas seis sigue **JQ-8** (métricas del prestador), como estaba.

---

## 1. Lo primero: lo que ya NO tienes que hacer

Tu cola vieja (cupo fundador, mes gratis, cupón, cobro) **está cerrada y fusionada en `main`**.
No la vuelvas a abrir. El camino del dinero existe entero: `/planes`, los 50 cupos, el mes gratis
de 30 días (RN-S7-03), el cupón y el cobro automático que dispara el planificador 7 días antes
del vencimiento.

La pasarela de verdad ya está: es **Flow** (#162). Ponerla en producción es de Esteban (ES-6).

---

## 2. Tu carril, y de qué no tienes que pedir permiso

**Mientras estés en tu carril, decides, escribes, commiteas, pusheas y abres tu PR.** Para que tu PR se
fusione no tienes que pedirle nada a nadie: ver «Quién fusiona», abajo.

**Quién fusiona (Pablo, 20-nov-2026):** cuando tu PR tenga el CI en verde y esté listo (no en borrador), **Claude lo revisa y lo fusiona**. No tienes que avisarle a Pablo ni pedirle nada. Si la revisión encuentra algo, Claude lo comenta en el PR y lo corriges. Claude solo le consulta a Pablo si el PR cambia precios o cobros de forma distinta a lo ya decidido, toca temas legales o necesita algo de producción. **Publicar en producción** sigue siendo de Pablo.

| Es tuyo | No lo toques |
|---|---|
| Agenda y citas, reseñas, tarjetas NFC, perfiles, búsqueda, datos de demostración | Suscripciones, planes, pagos y pasarela del servidor (`Zass.*/Suscripciones/`, `Pagos/`, `EndpointsSuscripciones.cs`). **La pantalla `/planes` sí es tuya** (JQ-17) |
| Las pantallas de todo eso | Neon, Render, los secretos y los textos legales: son de Pablo |
| Tus propias pruebas, incluidas las de navegador | `ESTADO.md` (lo lleva la sesión principal) |

**Hay otra IA trabajando en paralelo.** Ahora mismo tiene estas seis cosas, así que déjalas
quietas: la frecuencia del workflow `despertar-api`, probar la restauración de la copia de la
base, las cabeceras de `frontend/public/_headers`, el barrido de textos en inglés que llegan al
usuario, las rutas estáticas del `sitemap.xml`, y el identificador de petición en el registro.

### Cómo decidir sin esperar a Pablo (agregado el 20-nov)

Lo mismo que vale para Esteban (`PLAN-ESTEBAN.md`, sección 1). En corto:

1. **Si ya hay una decisión escrita, manda esa.** Si dos fuentes se contradicen, gana la decisión de Pablo escrita en el código o en la documentación, no el plan (lo escribe Claude y se puede equivocar). Dilo en el PR.
2. **Si no hay nada escrito, decide tú** lo más prudente y explícalo en el PR.
3. **La documentación técnica está fuera del repositorio:** si tu cambio contradice un documento, anótalo en el PR bajo **«Documento que cambia»** y Claude lo actualiza.
4. **Textos y pantallas:** los propones tú en el PR y los revisa Claude. Desde el 20-nov **la interfaz también es tuya** (Pablo).
5. **Solo es de Pablo** (y te lo consulta Claude, no tú): precios y cobros, temas legales, secretos y todo lo de producción.

### Dos reglas duras

1. **Migraciones de EF: una a la vez, y avisas antes.** Hay **tres sin aplicar en producción**
   (`CuposFundadorA50`, `NoAsistioQuienFalto`, `CobroIntentosYCupones`). Si tu tanda necesita una,
   dilo en el PR y espera: aplicarlas en Neon es de Pablo.
2. **Una prueba que nunca se vio roja no prueba nada.** Antes de decir que algo funciona, rompe a
   propósito el código que acabas de escribir, comprueba que la prueba **cae**, deshazlo y anota
   en el PR qué mutación la tumbó. En este proyecto ya hubo pruebas verdes sobre pantallas rotas.

---

## 3. Tu cola nueva, en orden

### JQ-3 — Recordatorios de cita (24 h y 2 h) · N2

`TipoNotificacion` declara `Recordatorio24h` y `Recordatorio2h` desde hace días. **Nadie los
encola y no tienen plantilla**: `Plantillas.TienePlantilla` devuelve `false` para los dos, y hay
una prueba que lo fija a conciencia. Hoy la gente llega a su hora sin que nadie le recuerde nada,
y el prestador tampoco.

Qué tiene que quedar:

- El planificador A-09 los encola en la tanda diaria, junto a lo que ya hace.
- Plantillas para los dos, al cliente y al prestador, con el enlace a `/mis-citas`.
- **Que no se repitan**: la clave de cada aviso tiene que ser determinista, como ya se hizo con el
  cobro automático (`cobro-automatico:<id>:<fecha>`). Dos corridas el mismo día no pueden mandar
  dos veces el mismo recordatorio.
- **Reprogramar o cancelar tiene que apagar el recordatorio viejo.** Es el caso que se escapa
  siempre: avisar de una hora que ya no existe.
- Si descubres que hace falta una columna para marcar lo enviado, **párate y dilo en el PR** antes
  de escribir la migración.

Mira cómo lo hace el cobro automático en `ServicioSuscripciones` y `Planificador` antes de
inventar nada: el patrón ya está resuelto ahí.

### JQ-4 — Tarjetas NFC: el resto de S6 · N2, y es la tanda más grande

De todo el subsistema 6 solo existe **`GET /t/{segmento}`** (API-54), que abre la ficha. Falta el
resto: **API-55 a API-59**. El modelo ya está entero (`Tarjeta`, `EscaneoTarjeta`, las tablas
`tarjetas` y `escaneos` vienen desde la migración inicial), así que **esta tanda no necesita
ninguna migración**.

Qué tiene que quedar:

- Crear o asociar una tarjeta a tu perfil, listar las tuyas, darla de baja.
- **Registrar el escaneo** cuando alguien la usa, con su origen.
- El tope de tarjetas del plan (`MaxTarjetas`) respetado **en el servidor**, no solo en pantalla.
- La pantalla «Mis tarjetas» en el panel del prestador, con el enlace `zass.cl/t/XXXX-XXXX` y su
  QR de respaldo.
- **RN-S6-10 vigente**: si la suscripción venció, la tarjeta **abre la ficha con un aviso** pero
  **sin contactar ni agendar**. Ya está decidido; que tu código no lo contradiga.

Es la tanda que más se nota del producto: es lo que el prestador tiene en la mano.

### JQ-5 — Que contactar quede registrado de verdad · N2

El endpoint de contacto y la entidad `Contacto` **ya existen en el backend**, con
`OrigenContacto` (Ficha, Tarjeta, Búsqueda, Cita) y su canal. Pero **la ficha no los llama**:
cuando alguien toca WhatsApp, el teléfono o el correo, no se registra nada. Consecuencia concreta
y ya escrita en `ESTADO.md`: **contactar por WhatsApp no habilita reseña**; solo agendar lo hace.

Qué tiene que quedar:

- La ficha registra el contacto al tocar cada canal, con el origen correcto.
- La elegibilidad para reseñar lo tiene en cuenta **respetando la pieza que manda**:
  `ReglasDeResenas.EvaluarContacto`. Ojo, que la elegibilidad estuvo escrita en cuatro sitios y
  solo uno estaba vivo: no revivas los otros.
- Comprobado **en un navegador de verdad**, no solo en jsdom.

### JQ-6 — Datos de demostración creíbles y reproducibles · N1

Para abrir, la búsqueda no puede verse vacía ni de juguete. Hoy hay dos sembrados
(`sembrar-demo.sql` y `sembrar-visual.sql`) que no cuentan la misma historia.

Qué tiene que quedar: un sembrado **idempotente** (se puede correr dos veces sin ensuciar), con
prestadores chilenos creíbles repartidos por comuna y oficio, con reseñas, horarios y fotos
coherentes, y que los dos archivos no se contradigan. Nada que se note de prueba («Juan Pérez 1»,
«asdf»). Y que sirva para mirar la búsqueda, la ficha y la agenda sin crear nada a mano.

### JQ-7 — El camino del pago, visto en un navegador · N2

El cupo fundador y el cobro están fusionados y probados, **pero casi nadie los ha mirado en
pantalla**. Hay un guion `frontend/pruebas-navegador/cupo-fundador.mjs`: amplíalo hasta recorrer
el camino completo con la pasarela simulada — `/planes`, el contador «quedan N de 50», tomar el
cupo, el cupón, inscribir el medio de pago, y los cuatro estados de la pantalla (incluidos el cupo
agotado y la reserva vencida a los 25 minutos).

Informa de lo que veas aunque no lo arregles tú: en este proyecto mirar las pantallas por primera
vez ha encontrado nueve defectos de una sentada.

### JQ-9 — Subir fotos y documentos · N3 (es la que más vale de todas)

> **TOMADA POR CLAUDE (Pablo, 20-nov).** No la hagas: ver la sección 0.

Hoy **no se puede subir ni un archivo**. `MiFicha` lo dice con todas sus letras: «Por ahora no
puedes subir tu foto, tus títulos ni tu dirección», y `UrlFoto` **nunca se escribe en ninguna
capa**. Dos consecuencias: un directorio de profesionales sin caras se ve abandonado, y la
verificación de credenciales existe en el backend (`POST /mi/credenciales`, `/enviar`) pero
**nadie puede adjuntar el título** que habría que verificar.

**No esperes a Pablo para empezar.** Constrúyelo detrás de un puerto (`IAlmacenDeArchivos` en
`Zass.Aplicacion/Puertos/`, igual que se hizo con la pasarela), con dos implementaciones: una
local para desarrollo y pruebas, y otra contra almacenamiento compatible con S3 — el destino
previsto es **R2 de Cloudflare**, y las credenciales las pone Pablo cuando la pieza esté. Así el
código entero se escribe, se prueba y se mergea sin depender de que exista la cuenta.

Qué tiene que quedar:

- Subir y reemplazar la **foto de perfil**, con redimensionado en el servidor: nadie sube una foto
  de 8 MB desde el celular, y el navegador no es quien debe decidir eso.
- Adjuntar **documentos a una credencial**, que es lo que desbloquea S2 entero.
- **Validación en el servidor, no en el formulario**: tipo real del archivo leyendo sus primeros
  bytes (no la extensión ni el `Content-Type` que manda el cliente), tope de tamaño, y nombre de
  archivo generado por nosotros — jamás el que venía puesto.
- **La foto es pública; el título NO.** Un documento de credencial es dato personal sensible: va
  en almacenamiento privado, se sirve con enlace firmado y de corta vida, y no aparece en el
  sitemap ni en ninguna respuesta pública. Si esto queda mal es una filtración, no un defecto.
- Borrar la foto, y que borrar la cuenta se lleve los archivos.

Es **N3** por seguridad e infraestructura: describe el PR entero para que Pablo lo revise
completo. Si necesitas una migración, **dilo en el PR y espera**.

**Agregado el 17-nov: el botón «Enviar a revisión» ya está empezado, y va CON esta tanda.**
Un agente lo dejó a medias el 13-nov en la rama `web/panel-prestador` (commit `2ab306c`):
`enviarCredencialARevision` (API-27) en `funciones/perfil/servicio.ts` y el botón, con su error
junto a la credencial, en `MisCredenciales.tsx`, más 116 líneas de pruebas sin terminar.
**Pablo decidió el 17-nov que no se publica sola: espera a JQ-9.** El motivo, medido:

- En producción `Zass:Verificacion:PermitirSinDocumentos` **no está definida**, así que vale
  `false`. En `appsettings.Development.json` vale `true`, y por eso en local funciona.
- Con la bandera apagada, API-27 responde **422** a toda credencial sin documento (RN-S2-01).
  Publicado hoy, el botón respondería siempre «todavía no podemos revisarla».
- Con JQ-9, la persona sube el documento y **entonces** el botón sirve, sin tocar la bandera.

Al hacerlo: `git cherry-pick 2ab306c` sobre tu rama de JQ-9. El texto del 422 que escribió el
agente («subir archivos aún no está disponible») **deja de ser cierto** con JQ-9: cámbialo por
uno que mande a subir el documento. Y la nota del pie («Subir documentos todavía no está
disponible») también. Los textos nuevos los aprueba Pablo.

### Si acabas todo eso — JQ-8, métricas del prestador · N2

Cuántas veces vieron su ficha, cuántos escaneos tuvo su tarjeta y cuántos contactos recibió. Va
**después** de JQ-4 y JQ-5, porque vive de lo que esas dos registran.

### JQ-10 — Rescate: la comuna que desaparece cuando hay distancia · N2 · chica (agregada el 17-nov)

> **✅ CUBIERTA, no la hagas (Pablo, 18-nov).** El mismo arreglo entró en el **PR #106**
> (`web/buscador-citas`, cambio «B3»): la comuna se ve siempre y primero, y la distancia al lado. Tiene su
> prueba en `TarjetaPersona.prueba.tsx` y su mutación (volver a `p.zona && !p.distancia`) cae. No hagas el
> `cherry-pick` de `b0e7b8d`: chocaría con el #106. Si al revisar el #106 ves algo distinto de lo que
> pedía esta tarea (por ejemplo, el pin repetido), coméntalo en ese PR.

**Ya está hecho y con pruebas, pero nunca llegó a `main`.** Lo dejó un agente el 13-nov y quedó en
una rama que nadie fusionó. Pablo decidió el 17-nov que va a tu carril, porque es búsqueda.

**El defecto:** en la tarjeta de un prestador (`frontend/src/marco/TarjetaPersona.tsx`), cuando
la persona compartió su ubicación se muestra «a 3 km» y **se esconde la comuna**. En `main`:
```tsx
{p.zona && !p.distancia && <span className="dato"><Icono nombre="pin" />{p.zona}</span>}
```
«a 3 km» dice cuánto, no dónde, y en Chile la comuna es el dato con el que se decide.

**El arreglo:** commit **`b0e7b8d`** («Mostrar la comuna tambien cuando hay distancia»), en la
rama `web/busqueda-accesibilidad`:
- `TarjetaPersona.tsx`: +4 / −1. La comuna se ve siempre, y el pin solo en la primera etiqueta.
- `TarjetaPersona.prueba.tsx`: +48, un archivo nuevo.

**Qué hacer:**
1. Rama desde `main` y `git cherry-pick b0e7b8d`. **Solo ese commit**: el otro de esa rama
   (`e2c8ffc`, «WIP RESCATE», el título al compartir) lo termina la sesión principal.
2. `npm run prueba`, y la mutación de siempre: vuelve a poner `!p.distancia` y la prueba nueva tiene que caer.
3. Mírala en un navegador con distancia **y** sin distancia, en celular: que no se repita el pin.

---

## 4. Cómo se cierra cada tanda

1. Rama corta desde `main` actualizado. Un PR por tanda; si trae dos cosas, se parte.
2. Título con el nivel: `[N1]`, `[N2]`. **N3 solo si toca migraciones, seguridad, `Program.cs`,
   correo, infraestructura, secretos o pagos** — y entonces lo dices y esperas.
3. Plantilla del PR completa, con la mutación anotada.
4. CI en verde. **Nada se mergea en rojo.** Si ves un rojo raro en integración, lo primero es
   comprobar que no haya otra suite corriendo a la vez.
5. Números de referencia al 14-nov (si los tuyos son menores, falta algo): aplicación **848**,
   arquitectura **20**, integración **777**, interfaz **528** en 39 archivos.
