-- Huella de la gente de DEMOSTRACION (JQ-6): una fila por tabla con cuantas filas demo hay y un md5
-- de su contenido estable. La usa probar-sembrado.ps1: si dos corridas seguidas de sembrar-demo.sql
-- dejan huellas distintas, el sembrado NO es idempotente (duplica o cambia algo que no debia).
--
-- Fuera de la huella, a proposito, lo que el sembrado mueve en cada corrida y esta bien que mueva:
-- `actualizado_en`, `version` del perfil, `vigente_hasta` de la suscripcion (se extiende 30 dias) y
-- los bloques de horas (la ventana se corre a 8 semanas desde ahora). De los bloques se cuentan los
-- de las proximas 4 semanas, que dos corridas seguidas no pueden cambiar.
--
-- Solo lee. Uso: psql ... -d zass -X -A -t -f huella-demo.sql
\set ON_ERROR_STOP on
SET client_encoding = 'UTF8';

WITH u AS (SELECT id, correo::text AS correo FROM usuarios WHERE correo::text LIKE 'demo-%@zass.local'),
     p AS (SELECT pp.* FROM perfiles_prestador pp JOIN u ON u.id = pp.usuario_id)
SELECT tabla || ' ' || n || ' ' || coalesce(h, '-') FROM (
  SELECT 1 AS o, 'usuarios' AS tabla, count(*) AS n,
         md5(string_agg(x.correo || '|' || x.nombre || '|' || coalesce(x.rut, ''), ';' ORDER BY x.correo)) AS h
    FROM usuarios x JOIN u ON u.id = x.id
  UNION ALL
  SELECT 2, 'usuario_roles', count(*), md5(string_agg(u.correo || '|' || r.rol_id, ';' ORDER BY u.correo, r.rol_id))
    FROM usuario_roles r JOIN u ON u.id = r.usuario_id
  UNION ALL
  SELECT 3, 'perfiles_buscador', count(*), md5(string_agg(u.correo, ';' ORDER BY u.correo))
    FROM perfiles_buscador b JOIN u ON u.id = b.usuario_id
  UNION ALL
  SELECT 4, 'perfiles_prestador', count(*),
         md5(string_agg(p.slug || '|' || p.rubro_id || '|' || p.estado || '|' || p.nombre_publico || '|' ||
                        coalesce(p.descripcion, '') || '|' || p.total_resenas || '|' ||
                        coalesce(p.promedio_calificacion::text, ''), ';' ORDER BY p.slug))
    FROM p
  UNION ALL
  SELECT 5, 'coberturas', count(*), md5(string_agg(p.slug || '|' || c.zona_id || '|' || c.es_principal, ';' ORDER BY p.slug, c.zona_id))
    FROM coberturas c JOIN p ON p.id = c.perfil_prestador_id
  UNION ALL
  SELECT 6, 'prestador_servicios', count(*),
         md5(string_agg(p.slug || '|' || s.servicio_id || '|' || s.duracion_minutos || '|' || s.modo_agenda || '|' ||
                        coalesce(s.precio_referencia::text, '') || '|' || s.activo, ';' ORDER BY p.slug, s.servicio_id))
    FROM prestador_servicios s JOIN p ON p.id = s.perfil_prestador_id
  UNION ALL
  SELECT 7, 'suscripciones', count(*), md5(string_agg(p.slug || '|' || s.plan_id || '|' || s.estado, ';' ORDER BY p.slug, s.plan_id, s.estado))
    FROM suscripciones s JOIN p ON p.id = s.perfil_prestador_id
  UNION ALL
  SELECT 8, 'credenciales', count(*), md5(string_agg(c.id::text || '|' || c.nombre || '|' || c.estado, ';' ORDER BY c.id))
    FROM credenciales c JOIN p ON p.id = c.perfil_prestador_id
  UNION ALL
  SELECT 9, 'contactos', count(*), md5(string_agg(c.id::text, ';' ORDER BY c.id))
    FROM contactos c JOIN p ON p.id = c.perfil_prestador_id
  UNION ALL
  SELECT 10, 'resenas', count(*), md5(string_agg(r.id::text || '|' || r.calificacion || '|' || r.comentario || '|' || r.estado, ';' ORDER BY r.id))
    FROM resenas r JOIN p ON p.id = r.perfil_prestador_id
  UNION ALL
  SELECT 11, 'disponibilidades', count(*), md5(string_agg(d.id::text || '|' || d.activa, ';' ORDER BY d.id))
    FROM disponibilidades d JOIN p ON p.id = d.perfil_prestador_id
  UNION ALL
  SELECT 12, 'bloques_4_semanas', count(*), md5(string_agg(b.prestador_servicio_id::text || '|' || b.inicio_en::text, ';' ORDER BY b.prestador_servicio_id, b.inicio_en))
    FROM bloques b JOIN p ON p.id = b.perfil_prestador_id
   WHERE b.inicio_en > now() + interval '1 hour' AND b.inicio_en < now() + interval '28 days'
) t
ORDER BY o;
