# JQ-21 · Los guiones del panel con la verificación en dos pasos (3-dic-2026)

## Por qué

Desde el 22-nov-2026 el panel interno exige la verificación en dos pasos: con el rol pero sin MFA,
la API responde 403 `mfa_requerido` (`RolVigente.cs`). Los cuatro guiones con base del panel son
del 20-nov y no la activaban, y la siembra de demo tampoco lo hace. Por eso se quedaban en «activa
la verificación en dos pasos» antes de llegar a la pantalla que prueban.

| Guion | Pantalla | Cuenta del panel | Rol que pone y quita por base |
|---|---|---|---|
| `verificacion-interna.mjs` | Mesa de verificación (JQ-11) | `demo-andrea-quilodran` | `verificador` (3) |
| `moderacion-interna.mjs` | Reseñas reportadas (JQ-12) | `demo-andrea-quilodran` | `moderador` (4) |
| `tarjetas-auditoria-interna.mjs` | Emitir tarjetas y Auditoría (JQ-13) | `demo-andrea-quilodran` | `administrador` (5) |
| `indicadores-interna.mjs` | Indicadores (JQ-14) | `demo-andrea-quilodran` | `administrador` (5) |

## Qué cambió

`dos-pasos.mjs` (nuevo) y, en cada guion:

1. **Antes de empezar:** si Andrea ya tiene la verificación activa, el guion se detiene sin tocar
   nada. Eso pasa si quedó de una corrida cortada, y el guion no conoce ese secreto.
2. **Al empezar:** entra, activa la verificación (API-81 alta, API-82 confirmar) y comprueba en la
   base que quedó activa. La API corta esa sesión al confirmar.
3. **En cada entrada:** si `/entrar` pide el código, lo escribe, calculado con `node:crypto`
   (RFC 6238, como `Totp.cs`).
4. **Al terminar, siempre** (`finally`, también si algo falló): entra con el segundo paso, quita la
   verificación (API-83) y comprueba en la base que quedó quitada. Después, lo que ya hacía:
   quita el rol.
5. `ZASS_RAIZ`: la carpeta con `herramientas\pgsql` y la clave local (un worktree no las tiene).
   Si `PGPASSWORD` ya está en la ventana, se usa esa y no se abre el archivo de la clave.

La API no acepta dos veces el mismo paso de 30 s, así que cada código nuevo espera al paso
siguiente si hace falta: cada guion tarda hasta ~1,5 minutos más. Activar y quitar dejan un aviso
en la cola de correos (con `Zass__Correo__Proveedor=Ninguno` no sale) y su registro de auditoría.

## Cómo se probó (sin base)

- El cálculo TOTP contra los 6 vectores SHA1 del RFC 6238: los 6 dan bien.
- `dos-pasos-simulado.mjs`: Vite y una API de identidad simulada en el navegador, que verifica los
  códigos como la real (±1 paso y sin repetir paso). Recorre entrar → activar → entrar con el código
  por `/entrar` → quitar, más el caso de la verificación huérfana. Resultado: **todo OK** (~35–50 s).
- **Mutación:** quitar la espera al paso siguiente en `codigoNuevo` → la segunda entrada repite el
  código, la API simulada lo rechaza y el recorrido se cae. Se deshizo a mano; el hash del archivo
  volvió al original.
- `node --check` y `oxlint` en verde sobre los seis archivos.
- **Los cuatro guiones con base NO se corrieron**: los corre Joaquín (ver abajo).

### Primera corrida real (3-dic) y arreglo

Joaquín corrió `verificacion-interna.mjs` y `moderacion-interna.mjs`, y los dos cayeron igual: en la
**primera** entrada de Andrea, antes de activar nada, con `page.waitForURL: Timeout 30000ms`. En
el registro de la API: la sesión se abre directo y después `/api/mi/cuenta`. Que no pida el código
ahí es lo esperado, porque la verificación se activa *después* de esa entrada (el alta necesita
sesión). Lo que fallaba era el guion: solo reconocía dos salidas de `/entrar`, «se fue de la
página» o «pide el código». Con la API simulada se reprodujeron dos casos con ese mismo error,
después del mismo POST y GET:

- la cuenta con **datos pendientes** (ES-2): `Marco` pone «Completa los datos de tu cuenta» en lugar
  de la página y la URL sigue en `/entrar`;
- la cuenta que **no se pudo leer**: `/entrar` muestra «Tu contraseña era correcta, pero no pudimos
  cargar tu cuenta».

Cuál de los dos pasó en la corrida real **no está comprobado**. Ahora `segundoPasoSiLoPide` también
reconoce esas pantallas y cualquier aviso, y dice cuál es al momento en vez de esperar 30 s. Si no
reconoce nada, dice la URL y el título. `dos-pasos-simulado.mjs` suma los dos casos y deja explícito
el de la API que no pide el código (entra directo, en menos de 5 s). Todo OK. **Mutación:** con el
título de «Completa los datos» mal escrito en `dos-pasos.mjs`, ese caso cae a los 31 s. Se deshizo a
mano y el hash volvió al original.

## Comandos para correrlos (Joaquín, PowerShell)

La API y la interfaz se levantan desde el checkout principal (`C:\Users\joaqu\zass-app`, en `main`).
Ahí están la base, el certificado y los User Secrets. Los guiones se corren desde el worktree
`C:\Users\joaqu\zass-app-jq21`, con `ZASS_RAIZ` apuntando al principal.

**Ventana 1 — la base**

```powershell
cd C:\Users\joaqu\zass-app
.\iniciar-postgres.bat
```

**Ventana 2 — la API, sin efectos hacia afuera**

```powershell
cd C:\Users\joaqu\zass-app\backend\src\Zass.Api
$env:ASPNETCORE_URLS = 'https://localhost:7277'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Zass__Fondo__Activo = 'false'
$env:Zass__Correo__Proveedor = 'Ninguno'
$env:Zass__Push__ClavePublica = ' '
$env:Zass__Push__ClavePrivada = ' '
$env:Zass__Pasarela = 'simulada'
$env:Zass__Archivos__Proveedor = 'local'
$env:Zass__Archivos__CarpetaLocal = 'C:\Users\joaqu\zass-archivos-prueba'
$env:Zass__Tasa__A = '100'
dotnet run --no-launch-profile
```

Las claves de push van con **un espacio**, no vacías. En PowerShell, `$env:X = ''` **borra** la
variable, y entonces mandaría lo que haya en User Secrets. Con un espacio, `OpcionesPush.Activo`
da falso. `Zass__Tasa__A=100` hace falta porque cada guion hace unas diez peticiones del grupo de
autenticación, y el límite normal es 5 cada 15 minutos.

**Ventana 3 — la interfaz**

```powershell
cd C:\Users\joaqu\zass-app\frontend
npm run dev
```

**Ventana 4 — los guiones, de a uno** (todos usan a Andrea: nunca dos a la vez)

```powershell
cd C:\Users\joaqu\zass-app-jq21\frontend
$env:ZASS_RAIZ = 'C:\Users\joaqu\zass-app'
# La clave: o la pones tú en $env:PGPASSWORD en esta ventana, o el guion la lee de .clave-pg.txt en ZASS_RAIZ.
node pruebas-navegador/verificacion-interna.mjs
node pruebas-navegador/moderacion-interna.mjs
node pruebas-navegador/tarjetas-auditoria-interna.mjs
node pruebas-navegador/indicadores-interna.mjs
```

Las capturas quedan en `C:\Users\joaqu\zass-app\registros\capturas`. Cada guion termina con
`OK  la cuenta del panel quedó sin la verificación en dos pasos`. Si sale `MAL` ahí, mira la
sección siguiente antes de correr el próximo.

Al terminar: `.\cerrar-zass.bat` desde `C:\Users\joaqu\zass-app`.

## Si una corrida se corta

Si el proceso muere a la mitad (Ctrl+C, la API se cae), Andrea puede quedar con la verificación
activa y con un rol. El siguiente guion lo detecta y no empieza. Para dejarla como estaba, en tu
ventana con psql, sobre la base local `zass`:

```sql
UPDATE usuarios
   SET mfa_secreto_cifrado = NULL, mfa_secreto_pendiente_cifrado = NULL, mfa_activado_en = NULL,
       mfa_ultimo_paso = NULL, mfa_codigos_respaldo = NULL, mfa_desafio_hash = NULL,
       mfa_desafio_expira_en = NULL, mfa_revocacion_hash = NULL, mfa_revocacion_expira_en = NULL
 WHERE correo::text = 'demo-andrea-quilodran@zass.local';
DELETE FROM usuario_roles
 WHERE usuario_id = (SELECT id FROM usuarios WHERE correo::text = 'demo-andrea-quilodran@zass.local')
   AND rol_id IN (3, 4, 5);
```

Son las mismas columnas que limpia `Usuario.QuitarMfa()` en el dominio. Esto **no** lo corrí; es
para ti.

## Si la cuenta pide completar datos

Si el guion dice que a la cuenta le faltan datos (ES-2), mira cuáles faltan. La consulta solo lee y
no muestra los datos, solo si están:

```sql
SELECT correo, rut IS NULL AS sin_rut, telefono IS NULL AS sin_telefono,
       mayor_de_edad_confirmado_en IS NULL AS sin_mayoria
  FROM usuarios
 WHERE correo::text LIKE 'demo-%@zass.local'
   AND (rut IS NULL OR telefono IS NULL OR mayor_de_edad_confirmado_en IS NULL);
```

- Si falta el **RUT**: vuelve a correr el sembrado de demo (`datos/sembrar-demo.sql`). Les pone RUT,
  teléfono y mayoría de edad a las cuentas demo sin RUT.
- Si el RUT está pero falta otra cosa, el sembrado **no** la completa (solo toca las que no tienen
  RUT). Lo mismo que hace el sembrado, solo para esas:

```sql
UPDATE usuarios
   SET telefono = coalesce(telefono, '+56 9 1234 5678'),
       mayor_de_edad_confirmado_en = coalesce(mayor_de_edad_confirmado_en, now())
 WHERE correo::text LIKE 'demo-%@zass.local' AND rut IS NOT NULL;
```

Tampoco lo corrí; es para ti.
