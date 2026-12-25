# Plan: faltas y asistencia (cerrar la ventana de 72 h)

**Spec:** `docs/superpowers/specs/2026-12-23-faltas-y-asistencia-design.md` (aprobado por delegación, 23-dic-2026).
**Nivel:** N2 (sin migración). Si aparece necesidad de migración, sube a N3 y se para.
**Rama:** crear desde `main` actualizado: `git checkout main && git pull origin main && git checkout -b faltas-ventana-acusacion`. No commit sin pedirlo.

## Antes de empezar

- [ ] Leer `CLAUDE.md` (hecho) y `CONTRIBUIR.md` (hecho).
- [ ] Levantar la base local (`.\iniciar-postgres.bat`) y comprobar `dotnet test` en verde. Referencia: backend 845 + 775 + 17; si el número es menor, parar y entender por qué.
- [ ] Revisar que las pruebas actuales de `AgendaPruebas.cs` (líneas ~655-675) y `CicloDeLaCitaPruebas.cs` (líneas ~860-880, T11) codifican el comportamiento viejo: `Realizada` + `Nadie` habilita reseña **hoy**. Ese caso cambia con la spec; las pruebas se actualizan a propósito, no se borran.

## Tarea 1 · Dominio: ventana de acusación (3.1)

Archivos: `backend/src/Zass.Dominio/Agenda/Entidades.cs` (`Cita.AcusarInasistencia`).

1. **Prueba roja primero** (en `Zass.Dominio` o `Aplicacion.Pruebas`):
   - Buscador acusa en `Realizada` + `Nadie` dentro de 7 días desde `FinEn` → `NoAsistio`, `QuienFalto = Prestador`.
   - Mismo caso al día 8 → falla con `Conflicto`, cita sigue `Realizada`.
   - Prestador no puede acusar desde `Realizada`.
   - Repetir la acusación: idempotente.
2. Implementar: `AcusarInasistencia` recibe `ahora` y `FinEn` del bloque (o el valor ya calculado), y acepta `Realizada` solo si `QuienFalto == Nadie`, quien acusa es el Cliente y `ahora <= FinEn + 7 días`. Quien acusa sigue deducido del papel, no parámetro.
3. Constante nueva: `VentanaParaAcusar = TimeSpan.FromDays(7)`, en un solo lugar (ver regla de candado con literal en memoria del proyecto: la prueba también debe fijar el 7 como literal).
4. **Mutante:** comentar la línea que aplica el tope de 7 días → cae la prueba del día 8. Anotarlo.

## Tarea 2 · Aplicación: servicio y registro (3.1)

Archivos: `backend/src/Zass.Aplicacion/Agenda/ServicioAgenda.Asistencia.cs`.

1. Prueba roja: `AcusarAusenciaDelPrestadorAsync` en `Realizada` dentro de ventana → crea `CambioCita` (`TipoCambio.Asistencia`) con el motivo nuevo.
2. Implementar: pasar `_reloj.Ahora` y el `FinEn` al dominio; el bloque se mantiene `Vencer()`.
3. Concurrencia: la transacción ya usa `CitaParaCambioAsync` (bloqueo de fila, CC-01). Prueba de regresión: dos acusaciones contrarias → `Discrepancia` (ya existe).

## Tarea 3 · Reseñas: espera de la ventana (3.2)

Archivos: `backend/src/Zass.Aplicacion/Resenas/ReglasDeResenas.cs` (`EvaluarContacto`, `PorInasistencia`).

1. Prueba roja: una cita `Realizada` + `Nadie` dentro de la ventana **no** habilita reseña de servicio, con motivo nuevo `VentanaDeAcusacionAbierta` y texto propuesto (el texto visible lo propongo, Pablo lo aprueba: regla 12 de CLAUDE.md).
2. Prueba: cuando vence la ventana sin acusación → sí habilita.
3. Implementar y añadir el motivo al enum `MotivoDeNoElegibilidad`. Verificar que no rompe el mapeo a la API ni el frontend (buscar el literal en `frontend/`).
4. **Mutante:** quitar la condición de ventana → cae la prueba de 1.

## Tarea 4 · Contador de faltas (3.3), solo lectura

Archivos: repositorio de agenda (consulta), `backend/src/Zass.Api/Endpoints/EndpointsAgenda.cs` (nuevo GET), frontend en «mis citas».

1. Consulta: contar citas donde `quien_falto` es la persona (cliente o prestador) y excluir `Discrepancia`. Sin tabla nueva.
2. Endpoint GET `/api/mi/agenda/faltas` (o el nombre que el documento de API fije): sesión obligatoria, solo devuelve el conteo propio. 403 y 404 iguales si no hay sesión (regla 8).
3. Prueba de integración: el contador no cuenta `Discrepancia` y no cuenta citas de otra persona.
4. Frontend: un bloque chico en «mis citas». Textos propuestos, Pablo aprueba (regla 12).
5. **Nivel:** endpoints y pruebas → N2. Cambio en `frontend\` → N2 como mínimo.

## Tarea 5 · Documentación

- `docs/04-procesos/estados-cita.md` (repo `zass-documentacion`): T10 dice que solo el prestador marca; corregir (cualquiera acusa a la otra) y añadir la transición de `realizada` → `no_asistio` de la ventana.
- `subsistema-4-agendamiento-y-notificaciones.md`: añadir **RN-S4-13** (ventana de 7 días desde el fin) y **RN-S4-14** (contador solo de lectura, solo lo ve su dueña).
- `CU-16` paso 4C / subsistema 5: la reseña de servicio espera a que cierre la ventana.
- Regenerar el sitio: `python sitio/construir.py`.

## Verificación final

- `dotnet test` (backend) y `npm run prueba; npx tsc -b; npx oxlint` (frontend) en verde.
- Pruebas que cambiaron de comportamiento están listadas en el PR con el motivo.
- Cada prueba nueva tiene su mutante anotado (regla 6 de CLAUDE.md). Sin mutante, no está verificada.
- Esperar CI verde en GitHub Actions antes de hablar de «listo»: el backend se valida allí (CONTRIBUIR.md).

## Fuera de este plan

- Panel de la cola de disputa.
- Recordatorios y correos de citas.
- Cambios en S7 (planes y precios): dependen de la decisión con Joaquín.
