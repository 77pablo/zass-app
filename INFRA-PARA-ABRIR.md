# Infraestructura pendiente para abrir zass.cl

Todo el código está construido. Estas son las configuraciones que solo Pablo puede hacer.

---

## 1. Generar claves VAPID (Push notifications)

```bash
# En cualquier terminal con Node.js:
npx web-push generate-vapid-keys
```

Eso imprime:
- **Public Key** (larga, base64url)
- **Private Key** (corta, base64url)

### Variables en Render (Environment → zass-api):

| Variable | Valor |
|---|---|
| `Zass__Push__ClavePublica` | La Public Key |
| `Zass__Push__ClavePrivada` | La Private Key (secret) |
| `Zass__Push__Sujeto` | `mailto:pdanielespinozavega@gmail.com` |

Sin estas variables, push queda apagado — el botón no aparece y nada falla.

---

## 2. Crear bucket R2 (Fotos y documentos)

### En Cloudflare Dashboard:
1. R2 Object Storage → Create bucket
2. Nombre: `zass-archivos` (o el que elijas)
3. Region: Auto
4. Ir a Manage R2 API tokens → Create token con permisos Object Read & Write

### Variables en Render (Environment → zass-api):

| Variable | Valor |
|---|---|
| `Zass__Archivos__Proveedor` | `r2` |
| `Zass__Archivos__R2CuentaId` | Tu Account ID de Cloudflare (está en la barra lateral de R2) |
| `Zass__Archivos__R2ClaveAcceso` | Access Key ID del token R2 |
| `Zass__Archivos__R2Secreto` | Secret Access Key del token R2 (secret) |
| `Zass__Archivos__R2Balde` | `zass-archivos` (el nombre del bucket) |

Sin estas variables, subir archivos responde "no está disponible" — el resto funciona.

---

## 3. Rotar secretos (P-6)

Los secretos que pasaron por el chat deben rotarse antes de abrir:

| Servicio | Qué hacer |
|---|---|
| **Neon** | Settings → Reset password → copiar la nueva → actualizar `Zass__BaseDeDatos` en Render |
| **Resend** | API Keys → Revoke la actual → Create new → actualizar `Zass__Correo__ClaveResend` en Render |
| **Cloudflare** | (si algún token pasó por el chat) Revocar y crear nuevo |

---

## 4. Desplegar

Después de mergear los 7 PRs y configurar las variables:

1. Render: Manual Deploy → "Clear build cache & deploy" (para que tome las variables nuevas)
2. Cloudflare Pages: se despliega automático al push a main
3. Verificar: `curl https://zass.cl/api/salud` → 200

---

## 5. Quitar mantenimiento (P-9)

Cloudflare Dashboard → Pages → zass-cl → Settings → Environment Variables → Production:
- `MANTENIMIENTO` → cambiar de `1` a `0`
- Trigger redeploy

---

## Checklist final

- [ ] Mergear 7 PRs (#271, #267, #268, #266, #263, #264, #265)
- [ ] Generar VAPID keys y poner 3 variables
- [ ] Crear bucket R2 y poner 5 variables
- [ ] Rotar secretos (Neon, Resend, Cloudflare si aplica)
- [ ] Desplegar API en Render
- [ ] Verificar /api/salud
- [ ] Correr PRUEBA-FINAL-P8.md (49 pasos × 2 dispositivos)
- [ ] Quitar mantenimiento
- [ ] Probar desde un celular que nunca visitó zass.cl
