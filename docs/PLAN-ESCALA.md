# ZASS! — plan de escala y disponibilidad

**Estado:** borrador para decisión de Pablo. Nada de esto está hecho ni medido.
**Fecha:** 23-dic-2026. **Fuentes:** `ESTADO.md` (22-dic), `docs/07-fisica/diagrama-de-despliegue.md`, `docs/07-fisica/nodos-y-protocolos.md`, `docs/07-fisica/decisiones-tecnologicas.md`.

## 0. Cifras de decisión (vigentes desde el 23-dic)

| Tipo | Cifra | Uso |
|---|---|---|
| **Visión de largo plazo** | 5 millones de cuentas y 5 millones de personas activas a la vez (D-5, dicha por Pablo) | Dirección del producto. **No** dimensiona el diseño hoy |
| **Planificación** | **50.000 personas activas a la vez** como primer hito medido | Lo que se diseña, mide y presupuesta ahora |
| **Hitos siguientes** | 500.000 activos a la vez, y después se decide | Cada hito solo se activa al cumplir el anterior con medición |

Motivo: 5 millones activos a la vez equivalen a una cuarta parte de la población chilena conectada al mismo tiempo; diseñar para esa cifra hoy gasta tiempo en problemas que quizá no aparezcan. El primer hito se decide con usuarios y mediciones reales.

## 1. Punto de partida (lo que hay hoy)

| Pieza | Situación real | Riesgo |
|---|---|---|
| API (`zass-api`, Render, Oregón) | **1 réplica**, plan gratis, se duerme a los 15 min | Caída total ante un reinicio; latencia del primer golpe tras dormir |
| Base (Neon, PostgreSQL 18.7 + PostGIS, EE.UU. Este) | Plan Launch con autoescalado | Sin pruebas de carga: no sabemos el techo |
| Límite de peticiones (`Tasa.*`) | En memoria de cada instancia | Con N réplicas el límite se multiplica por N |
| Planificador (cobros, avisos, recordatorios) | **Dentro de la API** | Con varias réplicas, corre varias veces; el diseño prevé N-04, no desplegado |
| Fotos y documentos | Código listo (R2), **sin bucket ni variables** | Pendiente de Pablo |
| Push (VAPID) | Código listo, **sin variables en Render** | Pendiente de Pablo |
| Pruebas de carga | **No existen** | No hay cifra de capacidad |
| Región | Todo en EE.UU. | Latencia para Chile; transferencia internacional sin declarar en la política de privacidad |

Lo que ya juega a favor: la concurrencia vive en la base (índice único parcial R-1, `SKIP LOCKED`, bloqueos consultivos), así que varias réplicas de la API no se pisan en la lógica de negocio. El cuello real es el límite de peticiones y el planificador, no el estado.

## 2. Qué NO hacer todavía

- **Sharding por usuario.** Con cientos de prestadores el primer año no hay problema que resolver.
- **Feed precalculado en Redis.** ZASS no tiene feed; su lectura principal es búsqueda por cercanía con PostGIS.
- **Particionar la base en varias bases.** Solo si una medición muestra que la base única es el cuello.
- **Redis "por si acaso".** Se añade cuando el límite compartido lo exija, no antes.

## 3. Fases

Cada fase tiene una condición de salida. Si la condición no se cumple, no se pasa a la siguiente.

### Fase 0 — Medir (sin cambios de producción)

- Entorno de pruebas con datos sintéticos a escala del año 1 (800 prestadores, 5.000 cuentas) y luego a 10× esa cifra.
- Herramienta de carga: **decisión pendiente** (ver §5, D-3).
- Escenarios: búsqueda por cercanía, agendar cita (la pieza con concurrencia), login, carga de foto.
- Medir: p95 de latencia, errores 5xx, conexiones abiertas a Neon, CPU y memoria de la API.
- **Salida:** una tabla con el primer cuello que aparece y a cuántos usuarios concurrentes.

### Fase 1 — Disponibilidad mínima (lo más urgente por riesgo, no por carga)

- Segunda réplica de la API en Render (requiere plan de pago; ver D-1).
- Verificar que el health check (`/api/salud`) refleja el estado real, incluido PostGIS (ya lo hace `/api/salud/lista`).
- **Salida:** un reinicio de una réplica no tumba el servicio; se comprueba matando una réplica en pruebas.

### Fase 2 — Sacar los trabajos de la API

- Desplegar el **worker de trabajos** (N-04) con la misma imagen y otro punto de entrada, en Render como *background worker*.
- Mover el planificador fuera de la API. Mientras tanto, dejar un candado en base de datos para que una sola instancia ejecute cada tarea.
- Las claves de idempotencia ya existentes (RN-S7-12) siguen siendo la red de seguridad.
- **Salida:** con dos réplicas de la API, cada cobro y cada aviso se ejecuta exactamente una vez; se prueba con una prueba de integración y una corrida real.
- **Nota:** toca cobros y avisos → N3, se pregunta antes de escribir código.

### Fase 3 — Límite de peticiones compartido

- Opción A: contadores en PostgreSQL (sin servicio nuevo, más carga en la base).
- Opción B: Redis gestionado (servicio nuevo, otra cuenta, otro punto de fallo).
- **Salida:** el límite por IP se aplica igual con dos réplicas; se prueba con peticiones repartidas entre ambas.
- **Decisión:** D-2.

### Fase 4 — Fotos y documentos en producción

- Crear el bucket R2 y poner las variables en Render (`Zass__Archivos__*`).
- Servir las fotos desde la CDN de Cloudflare.
- **Salida:** subir y ver una foto desde producción; comprobar que la API no sirve el binario.

### Fase 5 — Lectura y región (solo si la medición lo pide)

- Réplica de lectura en Neon para la búsqueda.
- Evaluar una región más cercana a Chile si la latencia medida lo justifica. Antes, declarar la transferencia en la política de privacidad (pendiente del abogado).
- **Salida:** la búsqueda p95 cumple la meta de D-4 con carga real.

## 4. Lo que queda fuera de este plan

- Pagos, correo y verificación de identidad: no cambian de diseño, solo se prueban bajo carga.
- Reorganizar el código en microservicios: no hay motivo medido.

## 5. Decisiones para Pablo

| # | Decisión | Opciones | Mi recomendación | Por qué importa |
|---|---|---|---|---|
| D-1 | Plan de Render para la API | Seguir en gratis (1 réplica, se duerme) · plan de pago con 2+ réplicas | **Pago, desde la Fase 1** | Es el único riesgo de disponibilidad hoy. Costo: **verificar el precio actual en Render**; no lo he comprobado |
| D-2 | Límite de peticiones compartido | PostgreSQL · Redis gestionado | **PostgreSQL primero** (Fase 3), Redis solo si la carga lo muestra | Evita un servicio y una cuenta nueva; cuesta más escrituras en la base |
| D-3 | Herramienta de carga | k6 · Artillery · scripts propios | **k6** (escenarios claros, salida fácil de comparar) | Es la base de toda decisión de escala |
| D-4 | Meta de latencia de búsqueda | p95 en qué milisegundos y con cuántos usuarios concurrentes | **Definirla antes de la Fase 0**; no la invento | Sin meta, no hay criterio de salida |
| D-5 | Cifra objetivo de usuarios | 5 M registrados · 5 M activos a la vez · otra | **RESUELTA por Pablo (23-dic): 5 millones registrados y 5 millones activos a la vez.** Ver §8 | Cambia el plan de fondo: no es una mejora de la arquitectura actual, es otra arquitectura |
| D-6 | Región | Quedarse en EE.UU. · Sudamérica, si Render o Neon la ofrecen (no lo he verificado) | **Quedarse hasta medir la latencia** | Mover la base es el cambio más caro; la transferencia internacional debe declararse de todos modos |
| D-7 | Presupuesto mensual | Monto máximo | **Definirlo** | Cada fase tiene costo; sin tope no se puede priorizar |

## 6. Orden recomendado

1. D-4 y D-5 (las dos cifras que faltan).
2. Fase 0 (medir). Sin esto, todo lo demás son suposiciones.
3. D-1: plan de pago y segunda réplica (Fase 1). Es el riesgo más barato de cerrar.
4. Fase 2 (worker de trabajos), con su revisión N3.
5. Fases 3 a 5 según lo que muestre la medición.

## 8. Implicaciones de D-5 (5 millones registrados y 5 millones activos a la vez)

Pablo fijó la meta el 23-dic: **5 millones de cuentas y 5 millones de personas activas al mismo tiempo.** Eso no es una mejora del plan de §3; cambia el punto de partida.

> **Estado de esta sección:** es el análisis de la visión de 5 millones. Para planificar, ver §0: el hito de diseño es 50.000 activos a la vez.

**Lo que significa, en orden de magnitud:**

- Con 5 millones activos a la vez, incluso si solo una fracción de ellos hace una petición por segundo, la API recibe cientos de miles de peticiones por segundo en los picos. La arquitectura actual (una réplica en Render, una base en Neon en una sola región) está varios órdenes de magnitud por debajo.
- La base de datos deja de ser un solo servidor: hacen falta réplicas de lectura, conexiones agrupadas (pool), y casi seguro particionar o repartir datos. Lo que en §2 dije que no hacía falta ahora sí aparece en la lista: el sharding deja de ser "no todavía".
- El límite de peticiones y la caché pasan a ser un servicio compartido de alto rendimiento (Redis o equivalente), no una tabla en la base.
- Los trabajos (cobros, avisos, recordatorios) necesitan una cola de mensajes, no un planificador con candado.
- La búsqueda por cercanía con PostGIS puede necesitar una capa de lectura separada o un índice geográfico replicado, medido con carga real.
- Las fotos y documentos sirven desde CDN y almacenamiento de objetos; eso ya está en el diseño.
- Hay que decidir si el sistema se opera en una sola región o en varias (distribuido por geografía). Para Chile, la región y la latencia pasan de ser "pendientes" a ser un requisito de diseño.

**Qué cambia en las fases:**

1. **Fase 0 deja de ser opcional y pasa a ser la primera decisión de arquitectura.** Sin una medición del coste por usuario activo, cualquier cifra de infraestructura es una suposición. Hay que medir con escenarios a escala de millones (simulados), no a escala del año 1.
2. **La revisión de arquitectura pasa a ser N3 completa.** Antes de escribir código, un documento de arquitectura objetivo que Pablo apruebe.
3. **El presupuesto (D-7) pasa a ser el condicionante principal.** A esta escala el coste mensual es de otro orden que el de la tabla de `nodos-y-protocolos.md` §6 (que cubre 800 prestadores y 5.000 cuentas). No he calculado una cifra: no tengo las tarifas de cada proveedor a esa escala y no las voy a inventar.
4. **Crecimiento por etapas.** Es razonable diseñar para 5 millones y construir por etapas medidas. El orden de §3 sigue valiendo como base, pero cada etapa debe llevar un objetivo intermedio (por ejemplo, 50.000 y luego 500.000 activos) para que las decisiones se verifiquen antes de escalar más.

**Lo que hay que decidir antes de seguir (nuevas decisiones para Pablo):**

| # | Decisión | Por qué |
|---|---|---|
| D-8 | Plazo para llegar a 5 millones (año, o "cuando llegue") | Define cuánto se invierte en cada etapa |
| D-9 | Presupuesto mensual máximo a esa escala | Sin tope no se puede elegir entre opciones (D-7 sigue abierta) |
| D-10 | Alcance geográfico: solo Chile, o Latinoamérica | Decide si hace falta más de una región |
| D-11 | Aprobar la revisión de arquitectura objetivo antes de construir nada nuevo | Es un cambio grande; no conviene tomarlo de a poco sin diseño |

**Lo que sigue abierto aunque D-5 esté resuelta:** D-4 (meta de latencia de búsqueda) sigue siendo necesaria; con 5 millones activos, la meta de latencia define casi todo el diseño de la búsqueda.

## 7. Qué no sabemos todavía

- Cuánto aguanta hoy la API y la base: no hay ninguna medición.
- Cuánto cuesta cada fase en la tarifa actual de Render y Neon: no lo verifiqué.
- Si la base de Neon en EE.UU. da latencia aceptable a Chile: no está medido.
