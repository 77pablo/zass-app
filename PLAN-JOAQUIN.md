# Plan de trabajo de Joaquín — al 25 de diciembre de 2026

> **Estado al 25-dic:** la cola vigente está en «Actualización del 25-dic». La del 14-dic conserva el detalle de JQ-30 a JQ-40.
>
> **Estado al 13-dic:** toda la cola del 6-dic está fusionada en `main` (#263 a #268). Los defectos 11 a 14 del pago se corrigieron en #270. Pendiente: defecto 8 del informe del 20-nov, y los defectos 1, 2 y 10 sin volver a mirar (necesitan los bloques SQL). Issue #243 cerrada con este resumen.

El plan del equipo entero está en `PLAN-TERMINAR-LA-WEB.md`. Este archivo es tu cola y tu permiso para avanzar. Manda sobre
cualquier lista anterior (`TRASPASO.md`, `TRASPASO-12-NOV.md`, versiones viejas de este archivo):
esas tienen cosas que ya están hechas.

**Si retomas desde cero, dile a Claude: «sigue con plan-joaquin de zass».** Él lee esto,
`ESTADO.md` y `CONTRIBUIR.md`, y sigue por la primera tarea sin terminar.

---

## 🆕 Actualización del 25-dic — TU COLA (lee esta sección primero)

Reemplaza el orden de la del 14-dic. Las tareas JQ-30 a JQ-40 siguen siendo tuyas y su detalle está más abajo;
aquí cambian la prioridad y lo que quedó viejo.

**Antes de empezar, tres avisos:**

- **La API de producción está caída** (cuota de la base agotada). No es tu error ni lo arreglas tú: lo ve Pablo.
  Trabaja en local o con la API simulada (`page.route`, como en `revision-estilo.mjs`).
- **Actualiza `main`.** El 24-dic entraron #316 (citas), #317 (búsqueda), #318 (límites) y #319 (caché). Nadie ha visto
  esas pantallas en un navegador. Tu base local necesita las migraciones nuevas.
- **Un PR por tarea, CI en verde, mutación anotada.** No fusiones: `main` pide revisión.

| Orden | ID | Qué | Nivel | Entrega |
|---|---|---|---|---|
| 1 | **JQ-43** · nueva | **«Mis citas» después del #316**, a 390 y 1280 px (detalle abajo) | N2 | PR con capturas y defectos de interfaz arreglados |
| 2 | **JQ-37** · ampliada | **Estados vacíos y de error**, sumando API caída (502) y demasiadas peticiones (429) | N2 | PR con captura de cada estado |
| 3 | **JQ-33** | Cerrar **#277** (comunas en celular): actualizar con `main` y verificar a 390 px | N2 | Captura y decisión en el PR |
| 4 | **JQ-32** · cambia | El #279 ya se fusionó. Ahora revisa **#309** (7 dependencias npm): `npm run prueba`, `npx tsc -b`, build, y Buscar, Ficha y Planes a 390 px | N1 | Comentario en el PR con lo visto |
| 5 | **JQ-38** | Alta de prestador de punta a punta, en local | N2 | Lista de fricciones; arregla las de interfaz |
| 6 | **JQ-34** | Accesibilidad de las páginas públicas (`axe` en 0) | N1 | Tabla de hallazgos |
| 7 | **JQ-30** y **JQ-31** | Guiones del panel interno y de navegador. **`humo-produccion.mjs` espera** a que vuelva producción | N1 | Tabla pasa/falla |
| 8 | **JQ-35** | Rendimiento en celular y peso del bundle | N1 | Números antes y después |
| 9 | **JQ-36**, **JQ-39**, **JQ-40** | Revisión visual, mutaciones de interfaz y estilo libre | N1/N2 | Como dice la tabla del 14-dic |

Los resultados que antes iban al #243 (cerrado) van al issue nuevo de esta cola.

### JQ-43 — «Mis citas» después del #316 · N2

La pantalla cambió y solo tiene pruebas con datos simulados. Recorre, como buscador y como prestador:

- **«El servicio se hizo»**: solo lo ve el buscador, en una cita realizada. Al confirmar se puede dejar la reseña de inmediato.
- **«El prestador no llegó»**: pide confirmación y se ofrece hasta 7 días después del término de la cita.
- **«Sí fui»**: la respuesta del prestador, con 7 días desde el reporte. La cita pasa a **«En revisión»**.
- **«No realizada»**: lo que se lee cuando el prestador no respondió.
- **«Dejar una reseña»**: el aviso cuando todavía no se puede opinar tiene que entenderse.

Revisa nombres largos, botones que no se amontonen a 390 px, foco al abrir y cerrar la confirmación, y `axe` en 0.
Puedes simular los estados con `page.route`; di en el PR qué viste simulado y qué con la API real.
**Los textos los decide Pablo:** si uno confunde, propón el cambio en el PR, no lo cambies. Las reglas de los 7 días
y todo el servidor tampoco se tocan. **Mutación:** ofrecer «El servicio se hizo» al prestador tiene que hacer caer una prueba.

### JQ-37 — qué se agrega

- **API caída (502)** en Portada, Buscar, Ficha y Mis citas: mensaje claro y botón para reintentar, nunca pantalla en blanco.
- **Demasiadas peticiones (429)**: decir que espere un momento, sin culpar a la persona ni borrar lo que escribió.

**Siguen esperando el OK de Pablo, no los empieces:** JQ-41 (#276, textos) y JQ-42 (precio de los planes).
**No son tuyos:** migraciones, Neon, Render, despliegues, pagos, correo, `Program.cs`, #129, #310, #312 y #315.

---

## Actualización del 14-dic — detalle de JQ-30 a JQ-42

**Lo que ya está en `main` (no lo repitas).** Lo comprobé contra `origin/main` el 14-dic:

- Todo lo de los planes del 6, 20 y 21-nov: JQ-3 a JQ-9, JQ-11 a JQ-18, JQ-20, JQ-22 a JQ-28.
- Los borradores heredados: #171, #130, #106, #107, #98, #103, #128. El #76 (eliminar cuenta) lo cerró Esteban.
- Paneles y pantallas: #159 (panel interno), #163 (indicadores), #167 (métricas), #149 (bloqueo de tarjetas).
- **JQ-10 ya está en `main`.** `TarjetaPersona.tsx` muestra la comuna siempre y los kilómetros al lado. **No uses** la rama `web/busqueda-accesibilidad` ni el commit `b0e7b8d` para eso.
- **JQ-15 ya está en `main`.** `Portada.tsx` pasa `urlFoto` a `Monograma` y `BarraDeBusqueda.tsx` también.
- **JQ-16 ya está en `main`.** Existe `ServicioBorradoresAbandonados`, y lo corre el planificador.
- **JQ-25 ya está en `main`.** `App.tsx` usa `lazy`. Falta medir el peso (tarea JQ-35).

**Pendientes reales que tienen dueño tuyo.** Trabaja en orden. Un PR por tarea, con mutación anotada y CI en verde.

| Orden | ID | Qué | Nivel | Entrega |
|---|---|---|---|---|
| 1 | **JQ-30** | Correr `frontend/pruebas-navegador/verificacion-interna.mjs` contra el panel interno (JQ-21 de antes). Recorrer cola → tomar → abrir documento → verificar | N1 | Resultado pegado en un comentario del issue #243 |
| 2 | **JQ-31** | Correr las pruebas de navegador que hay: `esqueletos.mjs`, `camino-del-pago.mjs`, `cupo-fundador.mjs`, `humo-produccion.mjs`. Ojo: `humo-produccion.mjs` solo lectura; no escribas en producción | N1 | Tabla pasa/falla. Lo que falle, con captura |
| 3 | **JQ-32** | Revisar **#279** (dependencias npm del frontend, CI en verde): `npm run prueba`, `npx tsc -b`, build, y las pantallas Buscar, Ficha y Planes a 390 px. **No lo fusiones**: avísame cuando esté revisado | N1 | Comentario en el PR con lo visto |
| 4 | **JQ-33** | Cerrar **#277** (comunas en celular): verificar «Aún nadie» en una línea a 390 px. Si está bien, quita el borrador con captura; si no, anota qué falla | N2 | Captura y decisión en el PR |
| 5 | **JQ-34** | **Accesibilidad** de las páginas públicas: Portada, Buscar, Ficha, Planes, Oficios, Comunas, Favoritos, Mis citas, Entrar, Crear cuenta, 404 y mantenimiento. `axe` en 0 errores, teclado en orden, foco visible, contraste AA | N1 | Tabla de hallazgos con captura. Arreglar lo que sea CSS o componente compartido |
| 6 | **JQ-35** | **Rendimiento en celular**: Lighthouse (móvil) en Portada, Buscar y Ficha, y el tamaño del bundle inicial después de JQ-25 (meta: bajo 500 kB) | N1 | Números antes y después |
| 7 | **JQ-36** | **Revisión visual** a 390 y 1280 px de lo que aún no se ha visto en navegador: Mi cuenta (JQ-26), la pantalla de eliminar cuenta (JQ-27; solo recorrer la confirmación, **no borrar** cuentas reales), Cupones (JQ-28), Mis tarjetas, Galería de trabajos (JQ-18), Avisos y preferencias (`/avisos`, ES-3, de Esteban) | N2 | Capturas y lista de defectos. Arreglar los de tu carril |
| 8 | **JQ-37** | **Estados vacíos y de error**: Mis citas vacío, Favoritos vacío, búsqueda sin resultados, error de red y sesión caducada. Cada uno con mensaje y una acción clara, nunca una pantalla en blanco. Usa `Esqueleto` donde haya carga | N2 | PR con capturas de cada estado |
| 9 | **JQ-38** | **Alta de prestador de punta a punta** en navegador: crear cuenta → ofrecer un oficio → subir foto y credencial → ver el estado. Anota cada fricción (texto confuso, paso sin salida, error sin explicación) | N2 | Lista de fricciones con captura. Arregla las de interfaz |
| 10 | **JQ-39** | **Pruebas de interfaz**: revisar que cada `.prueba.tsx` de las pantallas que tocaste tenga su mutación anotada. Donde falte, agrégala y muestra que cae | N1 | PR con la lista de mutaciones |
| 11 | **JQ-40** | **Estilo libre** en Portada y Ficha: jerarquía, espaciado, foco visible. Tu criterio, pero dentro de los requisitos de siempre (390 y 1280 px, accesible) | N2 | Captura antes y después |

**Condicionales: no los empieces sin el OK de Pablo.**

- **JQ-41 · #276** (textos de portada y planes). Cuando Pablo lo apruebe: actualízalo con `main` y ajusta los textos. Hasta entonces, no lo toques. Los textos los propone Claude y los decide Pablo.
- **JQ-42 · Precio de planes** ($3.990 normal / $2.990 fundador). Pablo aún no decide el precio. Cuando lo decida, **no escribas cifras a mano en la pantalla**: `/planes` lee la API. El cambio de precio es N3 (migración y cobros), y eso lo hace Claude con Pablo.

**Pendientes que NO son tuyos (no los toques):**

- Defectos 1, 2 y 8 del informe del 20-nov: no encuentro el informe en el repo. Si lo tienes, pégalo en el issue #243 antes de tocar nada. Si no, pregúntale a Pablo.
- #129 (textos legales): congelado. #278 (estado al cierre): de Pablo. #280 (dependencias NuGet): de Claude.
- Todo lo de N3: migraciones, pagos, secretos, `Program.cs`, correo e infraestructura.

**Reglas de siempre:** rama corta desde `main`; el nivel en el título (`[N1]`, `[N2]`); mutación anotada; CI en verde, sin fusionar en rojo; y si una tarea toca N3, para y pregunta.

---

## ⚡ Actualización del 6-dic — TU COLA (lee esta sección primero)

**Todo lo del 2-dic está hecho.** JQ-18, JQ-21, JQ-22, JQ-23, JQ-24, JQ-25, portada nueva, estilo parte 1 y 2: todo fusionado. Buen trabajo.

### Cambio importante: Esteban ya no trabaja en ZASS

Pablo decidió el 6-dic que **Esteban sale del proyecto**. Las tareas que eran de Esteban (ES-4, ES-5, ES-8) ahora son tuyas.
ES-6 (Flow en producción) y ES-7 (boleta) siguen siendo de Pablo.

### Tu diseño sigue siendo el estándar del sitio (Pablo, 2-dic)

Libertad total para el diseño de todas las pantallas. Requisitos mínimos: profesional, celular (390 px), escritorio (1280 px),
accesibilidad (`axe` en 0, teclado en orden).

### Tu cola nueva, en este orden

| Orden | ID | Qué | Estado | Origen |
|---|---|---|---|---|
| 1 | **JQ-26** | **«Mi cuenta»** | ✅ PR #263, fusionado | Era ES-4 |
| 2 | **JQ-27** | **Eliminar mi cuenta** | ✅ PR #264, fusionado | Era ES-5 |
| 3 | **JQ-5** | **Que contactar quede registrado** | ✅ Ya en main (Ficha.tsx:133 llama registrarContacto) | Pendiente |
| 4 | **JQ-6** | **Datos de demostración creíbles** | ✅ PR #266, fusionado | Pendiente |
| 5 | **JQ-28** | **Cupones desde el panel interno** | ✅ PR #265, fusionado | Era ES-8 |
| 6 | **JQ-3** | **Recordatorios de cita** (24 h y 2 h) | ✅ Ya en main (RecordatoriosDeCita.cs) | Pendiente |
| 7 | **JQ-4** | **Tarjetas NFC el resto** | ✅ PR #267, fusionado | Pendiente |
| 8 | **JQ-7** | **El camino del pago en navegador** | ✅ PR #268, fusionado; defectos 11 a 14 corregidos en #270 | Pendiente |
| 9 | — | **Mejorar el estilo** | A criterio de Joaquín | — |

**Joaquín terminó toda su cola.** Los seis PRs están fusionados. Queda pendiente, para Joaquín o para Pablo: el defecto 8 del informe del 20-nov, y volver a mirar los defectos 1, 2 y 10 cuando estén los bloques SQL. Además, la reserva del pago dura 30 min en el código y 25 min en RN-S7-02: la decisión de documentación es de Pablo.

### Lo que ya está hecho (no repetir)

- ✅ JQ-1 a JQ-18 — todos fusionados
- ✅ JQ-20 a JQ-25 — todos fusionados (portada nueva incluida)
- ✅ Estilo parte 1 y 2 — fusionados
- ✅ JQ-26 a JQ-28 — PRs abiertos, revisados, listos
- ✅ JQ-3, JQ-5 — ya en main

### Lo que NO es tuyo (no lo toques)

- Pablo: seguridad (ya cerrada), producción (migraciones, Render, Cloudflare), el secreto X-Origen (P-11), la prueba final (P-8), Flow en producción (ES-6), boleta (ES-7)

---

### JQ-26 — «Mi cuenta» (era ES-4) · N2

Ya existen `MiCuenta.tsx` y `MiSeguridad.tsx`. Lo que falta:

- **Revisar en navegador** a 390 px y 1280 px. Aplicar tu lenguaje visual (oscuro pizarra, ámbar de acento).
- Que funcione: cambiar correo (con verificación), cambiar contraseña, ver datos del plan activo.
- **Enlace al plan**: desde «Mi cuenta» se ve qué plan tiene, cuándo vence, y un enlace a `/planes` para cambiarse.
- Pruebas de interfaz. **Mutación:** cambiar la contraseña sin escribir la actual tiene que fallar.

### JQ-27 — Eliminar mi cuenta (era ES-5, CS-04) · N2

El usuario tiene derecho a borrar su cuenta y todos sus datos. Existía el PR #76 como borrador.

Qué tiene que quedar:
- Pantalla de confirmación: pide la contraseña y muestra qué se va a borrar (perfil, credenciales, archivos, reseñas propias, citas futuras).
- **En el servidor**: borrar archivos de R2 con `IAlmacenDeArchivos.BorrarAsync`, borrar credenciales, cancelar suscripción activa, marcar la cuenta como eliminada (soft delete, no borrar la fila: por auditoría).
- Las reseñas que **otros** le escribieron al prestador se anonimizan, no se borran (la reseña se queda, el autor dice «Usuario eliminado»).
- Las citas futuras se cancelan con aviso al otro lado.
- **Después de borrar**: cierra la sesión y redirige a la portada con un mensaje de despedida.
- Pruebas de integración. **Mutación:** eliminar sin contraseña tiene que fallar.

### JQ-28 — Cupones desde el panel interno (era ES-8) · N2

El cupón `LANZAMIENTO30` ya existe en la base (seed). Lo que falta es que un administrador pueda gestionarlos.

Qué tiene que quedar:
- Pantalla `/interno/cupones` (solo rol `administrador`).
- **Listar** cupones: código, porcentaje, usos/límite, activo/inactivo.
- **Crear** un cupón: código, porcentaje (1-100), límite de usos (opcional), fecha de expiración (opcional).
- **Activar/desactivar** un cupón existente.
- No se borran cupones (por trazabilidad): solo se desactivan.
- Pruebas. **Mutación:** crear un cupón con porcentaje 0 o mayor a 100 tiene que fallar en la API.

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

| Orden | ID | Qué | Estado |
|---|---|---|---|
| ~~1~~ | ~~#171~~ | ~~Las pantallas del pago con estilo~~ | ✅ Hecho |
| ~~2~~ | ~~JQ-17~~ | ~~La pantalla de los tres planes~~ | ✅ Hecho |
| ~~3~~ | ~~#167~~ | ~~Mis estadísticas (JQ-8)~~ | ✅ Hecho |
| ~~4~~ | ~~#163~~ | ~~Indicadores del panel (JQ-14)~~ | ✅ Hecho |
| 5 | **JQ-18** | Fotos de trabajos, la pantalla | Pendiente |
| ~~6~~ | ~~#168 · #169~~ | ~~La foto en la portada · borradores abandonados~~ | ✅ Hecho |
| ~~7~~ | ~~JQ-19a → d~~ | ~~Estilo iPhone~~ | ❌ Eliminada (2-dic): libre albedrío |
| ~~8~~ | ~~JQ-20~~ | ~~Los borradores heredados~~ | ✅ Hecho |
| 9 | **JQ-21** | Correr `verificacion-interna.mjs` del #159 | Pendiente |
| ~~10~~ | ~~JQ-22~~ | ~~Guardados en la navegación~~ | ✅ Hecho (2-dic) |

**El #76 (eliminar mi cuenta) ya no es tuyo:** pasa a Esteban como ES-5, junto con la nueva pantalla «Mi cuenta».

### JQ-18 — Fotos de trabajos, la pantalla · N2 · después de la T69

El servidor lo hace Claude (rama `archivos/fotos-trabajos`). Cuando esté en `main`:

- En **«Mi ficha»**: subir, ordenar y quitar fotos de trabajos. El tope lo da el plan (`maxFotosTrabajos`):
  al llegar al tope, el botón de subir se cambia por qué plan permite más.
- En la **ficha pública**: una galería que abre cada foto en grande, con su texto alternativo.
- Reutiliza lo de la foto de perfil (`FotoDePerfil.tsx`): mismas validaciones y mismos mensajes.
- **Mutación:** subir una foto más allá del tope tiene que fallar en la API, no solo esconderse en la pantalla.

### ~~JQ-19 — ELIMINADA (2-dic)~~ Libre albedrío en la interfaz

Pablo decidió que Joaquín tiene libertad total para el diseño. Las 4 tandas de estilo iPhone (JQ-19a a JQ-19d)
quedan eliminadas. Joaquín puede mejorar las pantallas con el estilo que considere mejor, a su ritmo,
sin seguir la guía `DISENO-ESTILO-IPHONE.md`. Requisitos mínimos: que se vea profesional, funcione en
celular (390 px) y escritorio (1280 px), y pase accesibilidad (`axe` en 0, teclado en orden).

### ~~JQ-20~~ — HECHA · ~~JQ-22~~ — HECHA (fusionada 2-dic) · ~~JQ-25~~ — HECHA (fusionada 2-dic)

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
