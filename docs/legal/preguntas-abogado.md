# ZASS! — Revisión legal: privacidad y términos de uso

**Para:** abogado/a de Pablo Espinoza
**Plataforma:** ZASS! (plataforma web que conecta a quien ofrece un servicio con quien lo busca cerca, en Chile)
**Qué se revisa:** `/privacidad` y `/terminos`. Los textos propuestos están en el PR #129 de `77pablo/zass-app`.
**Estado:** borrador. Nada está publicado ni aprobado. Mientras no se apruebe, zass.cl no debe abrirse al público.

Este documento separa tres cosas: **hechos técnicos comprobados**, **cuestiones que están pendientes** y **decisiones que debe tomar el abogado**.

---

## A. Hechos técnicos comprobados

| Tema | Qué está comprobado |
|---|---|
| **PR #98** (almacenamiento local `zass-busquedas`) | **Fusionado en `main` el 22-nov-2026.** Ya no está pendiente. |
| **PR #129** (textos legales) | Borrador (*draft*). Es `MERGEABLE`, sin conflictos de fusión. Tiene el check de Gitleaks en rojo. No está aprobado. |
| **Zona y radio de preferencia** | Se guardan para recordarlos. |
| **Contactos con un prestador** | Se guarda quién contactó, a quién, cuándo y por qué medio. No se guarda el contenido de la conversación ni el teléfono. |
| **Reseñas** | Se guardan la calificación, el comentario y los aspectos marcados. La reseña pública no muestra el autor. |
| **Citas** | Se guardan el servicio, el día, la hora, la nota del buscador y los cambios de la cita. |
| **Proveedores de correo** | Resend está activo. El código también admite Brevo, que hoy no está activo. |
| **Transferencias** | Neon (base de datos) y Render (API) en Estados Unidos. Resend en Brasil. Cloudflare atiende desde varios países. |
| **Almacenamiento en el navegador** | `zass-busquedas` (búsquedas recientes), la sesión y los archivos del sitio (service worker). |

### `zass-busquedas`: tres hechos distintos

1. **Fusión simulada (`git merge-tree`, sin escribir en ninguna rama):** al fusionar el PR #129 con `main`, la declaración de `zass-busquedas` **se conserva** en `Privacidad.tsx`. La fusión no la elimina.
2. **Archivo de la rama del PR #129, visto aislado:** su `Privacidad.tsx` **no** declara directamente `zass-busquedas`. Revisada sola, esa versión está incompleta. La declaración de `main` (línea 103, llegada con el PR #98) es la que se conserva en la fusión.
3. **Resultado real de la integración:** no debe afirmarse que fusionar el PR #129 elimine esa declaración. Una lectura anterior, que lo daba por borrado, venía de comparar la rama directamente contra `main`, y esa comparación no refleja lo que hace la fusión.

**Conclusión:** la fusión no borra `zass-busquedas`, así que no hay motivo para bloquear el PR #129 por ese punto. La revisión jurídica sigue pendiente, y el PR no se fusiona por esta razón. Esta corrección documental no autoriza fusionar el PR #129.

---

## B. Términos de uso: contradicciones

Los términos afirman algo que el producto contradice en parte.

1. **`frontend/src/paginas/Terminos.tsx`, línea 30:** «Hoy ZASS! no procesa pagos entre personas ni administra agendas o citas».
2. **Misma página, línea 43:** dice que «tus citas y tus reseñas siguen guardados» si la cuenta se da de baja.
3. **`/planes` (página de precios):** ofrece «Agenda en línea» como parte del plan Profesional.
4. **El código** tiene el módulo de agenda y citas (MOD-06).

**Lo que falta comprobar antes de decidir el texto:** si la agenda está activa en producción. Eso no está verificado. Hasta que se compruebe, no se puede saber cuál de las dos frases es la falsa. Los términos no deben publicarse mientras la contradicción siga.

---

## C. Cuestiones contractuales pendientes (términos de uso)

1. **Responsabilidad de ZASS! frente a prestadores y clientes.** El borrador separa a ZASS! de los acuerdos entre usuarios, pero no dice qué responsabilidades propias tiene la plataforma. Es el punto de mayor riesgo jurídico.
2. **Renovación automática y cobros recurrentes.** Hoy no está explicado cómo se renueva la suscripción, con qué aviso y cómo se cobra.
3. **Procedimiento de cancelación.** No está escrito cómo se da de baja un usuario.
4. **Consecuencias de la baja** sobre la ficha, los datos, las citas y las reseñas. Los términos dicen que las citas y reseñas siguen guardadas, pero no dicen por cuánto tiempo ni en qué condiciones.

---

## D. Cuestiones de privacidad pendientes (decisiones del abogado)

1. **Responsable del tratamiento:** razón social y RUT. Hoy dice `[Razón social y RUT por completar]`.
2. **Transferencias internacionales:** qué garantías se usan según la Ley 21.719. Hoy dice `[garantías por completar]`.
3. **Plazo de conservación** de contactos, reseñas, citas, registros de auditoría y registros de seguridad. El sistema no borra datos viejos, y el texto no lo dice.
4. **Ejercicio de derechos:** acceso, rectificación, supresión, oposición, portabilidad y bloqueo. Hay que confirmar que el procedimiento para ejercerlos sea completo y efectivo.
5. **Brevo:** ¿se nombra en la política como posible proveedor, o se quita hasta que esté activo? El país de Brevo también está sin confirmar.
6. **Frase sobre contactar desde la ficha:** depende de una función que aún no está publicada (WhatsApp, llamada o correo desde la ficha). ¿Se deja o se quita?
7. **Sección 5 («Para qué usamos tus datos»):** dice que los correos son para confirmar el correo y recuperar la contraseña. El sistema también envía avisos de citas y de cobro. ¿Se amplía la lista?
8. **Almacenamiento en el navegador:** ¿hay que nombrar `zass-busquedas` y el service worker en la sección 4? Ver el hallazgo de la sección A.
9. **Consulta a HIBP** (contraseñas filtradas): si se menciona en la política y cómo se describe.

---

## E. Qué hará Pablo después de tu revisión

1. Recibe tus respuestas y las incorpora a los textos.
2. Completa los datos que faltan (responsable, plazos, garantías, procedimiento de derechos).
3. Corrige la contradicción de los términos. La declaración de `zass-busquedas` se conserva al fusionar (ver sección A); el archivo aislado de la rama del PR #129 sí conviene completarlo antes de cualquier decisión de fusión.
4. Comprueba si la agenda está activa en producción.
5. Vuelve a probar y, solo entonces, decide si fusiona el PR #129.
6. Recién después se quita el modo de mantenimiento y se abre zass.cl.

---

## F. Lo que este documento NO es

- No es una asesoría legal.
- No es la aprobación jurídica del lanzamiento. Esa la da un abogado humano habilitado.
- No declara que la agenda esté operativa en producción: eso no está comprobado.
