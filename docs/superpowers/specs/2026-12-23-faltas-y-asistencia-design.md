# Faltas y asistencia: cerrar el hueco de las 72 h y registrar faltas

**Estado:** APROBADO por delegación de Pablo el 23-dic-2026 («haz lo que recomiendas»), con las
recomendaciones de abajo. Pendiente solo el plan de implementación, que vive en
`docs/superpowers/plans/2026-12-23-faltas-y-asistencia.md`.

**Rama de trabajo:** no definida. Este archivo está sin commit.

---

## 1. Problema

Hoy el sistema ya registra quién faltó (`QuienFalto`), acepta acusaciones de las dos partes
y bloquea la reseña cuando se contradicen. Pero hay un hueco real:

- A las 72 h, una cita que nadie marcó pasa a `realizada` (T11, decisión deliberada del
  11-nov, por la omisión del prestador).
- `AcusarInasistencia` solo acepta citas en `pendiente_asistencia` o `no_asistio`.
  En `realizada` el buscador **ya no puede acusar**.

Resultado: si el prestador no llegó y el buscador no reportó dentro de 72 h, la cita queda
como servicio realizado y el buscador puede dejar una reseña de **servicio** sobre algo que
no ocurrió. Ese es el caso que hay que cerrar. No se cambia la regla de 72 h para el
prestador.

Además: no hay contador de faltas, y la cola de disputa (`CitasEnDisputaAsync`) no tiene
quien la consuma.

## 2. Alcance

**Dentro:**
1. Ventana de acusación posterior para el buscador.
2. Reseña de servicio que espera a que cierre esa ventana.
3. Contador de faltas por persona, solo lectura.
4. Corrección de `estados-cita.md` y de la documentación de T10/T11, que dice que solo el
   prestador marca la falta (falso desde el 11-nov).

**Fuera:**
- Sanciones, bloqueos o suspensiones (política A).
- Panel interno de la cola de disputa. Queda como tarea aparte; hoy las disputas se revisan
  a mano.
- Cobros o compensaciones entre las partes (ZASS no cobra al cliente).
- Recordatorios y correos de citas (pendientes desde antes, otro tema).

## 3. Diseño propuesto

### 3.1 Ventana de acusación posterior (cambio de estado)

- Una cita en `realizada` con `QuienFalto = Nadie` puede recibir una acusación del
  **buscador** contra el prestador durante **7 días** desde `FinEn`.
- La acusación pasa la cita de `realizada` a `no_asistio` con `QuienFalto = Prestador`.
  Es la única transición nueva que sale de `realizada`.
- El prestador **no** puede acusar al buscador desde `realizada` (su falta se registra
  mientras la cita está en `pendiente_asistencia`, como hoy).
- Cuando vence la ventana, `realizada` vuelve a ser terminal y la acusación ya no es posible.
- Repetir la acusación no cambia nada (idempotente, como hoy).

**Decidido: 7 días desde `FinEn`** (recomendación aceptada). Alternativa descartada: 14 días.

### 3.2 Reseña de servicio espera a que cierre la ventana

- Hoy una cita `realizada` habilita la reseña de servicio de inmediato.
- Propuesta: habilitarla solo cuando vence la ventana de 3.1 **sin** acusación.
- Efecto: la reseña de servicio se retrasa 7 días respecto de hoy. A cambio, ninguna reseña
  de servicio se publica sobre un plantón que el buscador todavía puede reportar.

**Decidido: sí, se acepta el retraso de 7 días** en la reseña de servicio. Sin él, la ventana
no protege nada.

### 3.3 Contador de faltas (solo lectura)

- Por persona: número de citas donde esa persona fue `QuienFalto`, separado por tipo (cliente
  o prestador) y por si la cita fue `Discrepancia`, que no cuenta para ninguno de los dos.
- Vive en la consulta, no en una tabla nueva: se calcula desde `cita` con `quien_falto`.
- Se muestra en «mis citas» de cada persona, **solo a ella**.

**Decidido: solo para la persona y el equipo interno.** Mostrarlo en el perfil público cambia la
búsqueda y se decide aparte.

### 3.4 Corrección de documentación

- `estados-cita.md`: T10 y el cuadro de quién puede hacer qué deben decir que cualquiera de las
  dos partes acusa a la otra; añadir la transición nueva de 3.1.
- `subsistema-5` / CU-16: la regla de reseña de servicio cambia por 3.2.
- Regla nueva **RN-S4-13**: ventana de acusación de 7 días desde la hora de fin.
- Regla nueva **RN-S4-14**: el contador de faltas es solo de lectura y lo ve solo su dueña.

### 3.5 Pantalla, confirmación y respuesta (decisión de Pablo, 24-dic-2026)

- «Mis citas» ofrece **«El prestador no llegó»** (con confirmación) hasta 7 días desde `FinEn`.
- **«El servicio se hizo»**: solo el buscador y solo desde `realizada`. Habilita la reseña de
  inmediato y cierra la posibilidad de reportar. Cambia 3.2: los 7 días quedan para quien no confirma.
- El primer reporte avisa al prestador (correo y push, `FaltaReportada`), que tiene **7 días desde
  el reporte** para responder «Sí fui». La cita pasa a `Discrepancia`.
- La reseña de inasistencia espera a que venza ese plazo. Si el prestador responde, no hay reseña.
- Sin migración: la confirmación y la fecha del reporte se leen del historial (TBL-19).

## 4. Datos

- No hay migración: `quien_falto` ya existe (TBL-18, migración N3 del 11-nov).
- Si la transición de 3.1 necesita registrar el momento de la acusación, se añade
  `acusada_en` a TBL-18. **Pendiente de confirmar en el plan** si hace falta; mi lectura es que
  `cambios` (TBL-19, historial) ya guarda ese momento y no hace falta columna nueva.

## 5. Concurrencia

- La acusación de 3.1 corre dentro de la misma transacción con bloqueo de fila que las demás
  transiciones (CC-01). Dos acusaciones contrarias siguen llevando a `Discrepancia`.
- El planificador (A-09) que pasa a `realizada` y la acusación del buscador pueden coincidir.
  Se resuelve con el bloqueo de fila: quien llegue segundo ve el estado ya cambiado.

## 6. Pruebas (antes de escribir código de producción)

Cada prueba debe **fallar** antes de implementar, y el fallo debe ser por la regla, no por
un error de compilación.

1. Un buscador acusa al prestador en `realizada` dentro de 7 días → la cita pasa a
   `no_asistio` con `Prestador`.
2. El mismo caso al día 8 → rechazado, la cita sigue `realizada`.
3. Una cita `realizada` sin acusación dentro de la ventana → no habilita reseña de servicio
   hasta que la ventana vence.
4. El prestador no puede acusar desde `realizada`.
5. Dos acusaciones contrarias → `Discrepancia` y reseña bloqueada (ya existe; no regresar).
6. El contador cuenta solo las citas donde la persona fue `QuienFalto`, y no cuenta
   `Discrepancia`.

**Mutantes de evidencia:** para la regla de la ventana, comentar la línea que la aplica (no
borrarla) y comprobar que caen las pruebas 1 y 2. Para el retraso de la reseña, lo mismo con
la prueba 3.

## 7. Riesgos

- **Retraso de la reseña (3.2):** es un cambio visible para los usuarios. Debe mencionarse en
  la pantalla de reseñas, para que no parezca que la reseña se perdió.
- **Ventana abierta mientras el prestador espera:** un prestador puede quedar 7 días con una
  cita en disputa sin poder reseñar. Es el precio de proteger al buscador; hay que decirlo.
- **Cola de disputa sin panel:** las `Discrepancia` se acumulan hasta que alguien las revise a
  mano. Sin panel, el sistema tiene una cola que nadie mira.

## 8. Decisiones tomadas

1. Ventana de 7 días (3.1).
2. Retraso de 7 días en la reseña de servicio (3.2).
3. Contador visible solo para la persona y el equipo interno (3.3).

Nivel de PR: **N2** (lógica con el patrón existente, sin migración). Si al implementar aparece la
necesidad de `acusada_en` u otra migración, el nivel sube a **N3** y se para a preguntar.
