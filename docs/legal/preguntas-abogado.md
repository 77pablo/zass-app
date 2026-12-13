# ZASS! — Revisión legal de la política de privacidad

**Para:** abogado/a de Pablo Espinoza
**Plataforma:** ZASS! (plataforma web que conecta a quien ofrece un servicio con quien lo busca cerca, en Chile)
**Qué se revisa:** los textos de `/privacidad` y `/terminos` propuestos en el PR #129 del repositorio `77pablo/zass-app`
**Estado:** borrador. Nada de esto está publicado ni aprobado. Mientras no se apruebe, zass.cl no debe abrirse al público.

---

## 1. Lo que hay que decidir (con tu criterio legal)

| # | Tema | Qué dice hoy el borrador | Qué necesitamos |
|---|---|---|---|
| 1 | **Transferencia internacional de datos** (sección 6) | Neon (base de datos) y Render (API) en Estados Unidos; Resend (correo) en Brasil; Cloudflare atiende desde varios países | Que definas las garantías de la transferencia según la Ley 21.719. Hoy el texto dice `[garantías por completar]` |
| 2 | **Plazo de conservación** | No está fijado. El sistema no borra contactos, reseñas ni citas viejas | Un plazo por tipo de dato (contactos, reseñas, citas, registros de auditoría, registros de seguridad) |
| 3 | **Responsable del tratamiento** | `[Razón social y RUT por completar]` | Los datos legales de quien responde por la plataforma |
| 4 | **Brevo** (proveedor de correo) | El texto lo menciona como posible proveedor, pero hoy no está activo | ¿Se nombra o se quita? El país de Brevo también está sin confirmar |
| 5 | **Frase sobre contactar desde la ficha** | Depende de una función que aún no está publicada (WhatsApp, llamar o correo desde la ficha) | Confirmar si la frase se deja o se quita hasta que la función esté publicada |
| 6 | **Sección 5, «Para qué usamos tus datos»** | Dice que los correos son para confirmar el correo y recuperar la contraseña | El sistema también envía avisos de citas y de cobro. ¿Se amplía la lista? |
| 7 | **Almacenamiento en el navegador** | El sitio guarda en el navegador sus archivos (service worker) y, en algunos casos, búsquedas recientes y la sesión | Si hay que nombrarlo en la sección 4 (cookies y almacenamiento local) |
| 8 | **Consulta a HIBP** (base de datos de contraseñas filtradas) | El sistema consulta de forma anónima si una contraseña aparece en filtraciones conocidas | Si se menciona en la política y cómo se describe |

---

## 2. Qué dice el borrador sobre contactos, reseñas y citas (fila «Quien busca»)

El texto propuesto describe lo siguiente, comprobado contra el código:

- **Zona y radio de preferencia:** se guardan para recordarlos.
- **Contacto con un prestador** (llamar, escribir o similar): se guarda quién contactó, a quién, cuándo y por qué medio. **No** se guarda el contenido de la conversación ni el teléfono.
- **Reseñas:** se guardan la calificación, el comentario y los aspectos marcados. La reseña se publica sin el nombre de quien la escribió.
- **Citas:** se guardan el servicio, el día, la hora, la nota del buscador y los cambios de la cita.

**Pregunta:** ¿la descripción es suficiente y exacta para cumplir con el deber de informar?

---

## 3. Anexos

- **PR #129** (textos propuestos, con el detalle antes/después y la comprobación contra el código): https://github.com/77pablo/zass-app/pull/129
- **Auditoría de los textos legales** (análisis interno del 18-nov, lo que estaba falso o incompleto): `AUDITORIA-TEXTOS-LEGALES.md` en el repositorio de trabajo.
- Textos completos: `frontend/src/paginas/legal.ts` y `frontend/src/paginas/Privacidad.tsx` en la rama del PR #129.

---

## 4. Qué se hará después de tu revisión

1. Pablo recibe tus respuestas y las incorpora a los textos.
2. Se completan los datos que faltan (responsable, plazos, garantías).
3. Se corrige lo que la auditoría encontró (son cuatro afirmaciones falsas o incompletas ya identificadas).
4. Se prueba de nuevo y se fusiona el PR #129.
5. Recién entonces se quita el modo de mantenimiento y se abre zass.cl.

---

## 5. Lo que este documento NO es

- No es una asesoría legal.
- No reemplaza la revisión de un abogado: es la lista de lo que necesita revisar.
