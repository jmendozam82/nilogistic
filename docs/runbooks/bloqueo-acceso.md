# Runbook — Bloqueo temporal por cuenta e IP (HU-018 / FT-026)

Procedimiento operativo de diagnóstico y atención de bloqueos de acceso (`RF-AUT-05`). El estado vive en
PostgreSQL (`identidad.usuarios` e `identidad.limite_ip`); no hay contadores en memoria ni tarea de purga
(SUP-4). Los contadores se actualizan con una sola sentencia atómica para resistir intentos simultáneos.

## Umbrales y parámetros

| Clave | Valor semilla | Rango / cota | Uso |
|---|---:|---|---|
| `seguridad.bloqueo_cuenta_intentos` | 5 | `3..10`; máximo no relajable `10` | Fallos de una cuenta en 15 min |
| `seguridad.bloqueo_cuenta_ventana_min` | 15 | parámetro de duración | Ventana fija (no deslizante) de la cuenta y de la IP |
| `seguridad.bloqueo_cuenta_duracion_min` | 15 | parámetro de duración | Duración del bloqueo de cuenta |
| `seguridad.bloqueo_ip_desafio_intentos` | 10 | < `seguridad.bloqueo_ip_intentos` | Exige Turnstile antes de evaluar credenciales |
| `seguridad.bloqueo_ip_intentos` | 20 | > `seguridad.bloqueo_ip_desafio_intentos` | Bloqueo del origen de red |
| `seguridad.bloqueo_ip_duracion_min` | 15 | parámetro de duración | Duración del bloqueo de IP |

La relación `desafio < bloqueo` se valida en `ReglasRelacionales.MensajeDesafio`; si se rompe, el
servicio **falla cerrado** antes de escribir ningún contador. La cota superior de intentos de cuenta se
impone además en `LimitesNoRelajables` aunque un administrador cambie el parámetro. El procedimiento
para modificar parámetros está en `docs/runbooks/parametros.md`.

## Qué se cuenta

- **Cuenta:** solo si `activo`, `cuenta_activada_utc` no nulo y `bloqueo_habilitado`; no suma mientras
  existe un bloqueo vigente. Al llegar al umbral: `bloqueo_fin_utc`, asiento `cuenta_bloqueada` y correo
  `cuenta_bloqueada` (clave de idempotencia `cuenta_bloqueada:<Guid>:<fin>`).
- **IP:** siempre, incluidos correos inexistentes, cuentas inactivas y cuentas ya bloqueadas. Un bloqueo
  de IP vigente **no se extiende** con fallos posteriores. IPv4 se agrupa en `/32`; IPv6 en los primeros
  64 bits (`/64`); IPv4-mapeado se normaliza a IPv4.
- **Éxito:** `RegistrarUltimoAccesoAsync` reinicia `intentos_fallidos` y `intentos_ventana_inicio_utc` de
  la cuenta en la misma transacción que el asiento `login_exitoso`; no borra un bloqueo vigente.
- **CV-01:** cuenta o IP bloqueada devuelve el mismo mensaje y estado HTTP 200 que cualquier credencial
  errónea; con contraseña correcta tampoco se evalúa el hash ni se emite cookie.

## Diagnóstico (solo lectura)

Con `nilogistic_app` o rol propietario:

```sql
-- Estado de una cuenta
select id, email, activo, cuenta_activada_utc, bloqueo_habilitado,
       intentos_fallidos, intentos_ventana_inicio_utc, bloqueo_fin_utc
from identidad.usuarios
where email_normalizado = 'CLIENTE@EJEMPLO.COM';

-- Estado de un origen (usa la IP real, no la del balanceador; ver ADR-14)
select ip_grupo, ventana_inicio_utc, fallidos, desafio_requerido, bloqueo_hasta_utc
from identidad.limite_ip
where ip_grupo = '203.0.113.42/32';

-- Asientos de seguridad recientes (sin contraseñas ni tokens)
select ocurrio_utc, accion, usuario_id, ip, detalle, correlacion_id
from auditoria.registros
where tipo = 'seguridad'
  and accion in ('login_fallido', 'cuenta_bloqueada', 'cuenta_desbloqueada', 'login_exitoso')
order by ocurrio_utc desc
limit 50;
```

`ip` en `auditoria.registros` es `inet`: en HU-018 se guarda la **red agrupada** (`/32` o base `/64`),
nunca la IP completa del usuario. Si el visitante está detrás de IPv6, consultar por el prefijo `/64`.

## Atención de un bloqueo

1. Confirmar si el bloqueo es de **cuenta** (`bloqueo_fin_utc`), de **IP** (`bloqueo_hasta_utc`) o ambos.
2. Comprobar que la IP registrada es la real del cliente y no la de Render/Cloudflare: revisar la
   configuración de cabeceras reenviadas (ADR-14, HU-013). Si aparece una IP de infraestructura,
   corregir primero ese enrutamiento, no el parámetro de bloqueo.
3. Si el bloqueo ya venció, no hay acción: el siguiente inicio de sesión correcto reinicia el contador y
   el upsert de IP limpia la ventana vencida.
4. Si requiere levantamiento inmediato, usar la operación BLL `IServicioBloqueoAcceso.DesbloquearAsync`
   (la interfaz de Administración llega en **HU-023**; no existe DELETE ni se borran filas, RN-001).
   Escribe `bloqueo_fin_utc = null`, `intentos_fallidos = 0`, `intentos_ventana_inicio_utc = null` y el
   asiento `cuenta_desbloqueada` en la misma transacción.
5. **Solo si la BLL no está disponible** (incidente), el rol propietario puede ejecutar el mismo cambio
   en una transacción explícita e insertar a mano el asiento `cuenta_desbloqueada` con `tipo='seguridad'`,
   actor, `ip` agrupada, `correlacion_id` y ticket de soporte en `detalle`. Registrar el ticket en la
   bitácora de incidencias; nunca ejecutar `DELETE` sobre `identidad.limite_ip` ni `identidad.usuarios`.
6. Para un falso positivo por IP compartida (NAT corporativo o IPv6 /64), documentar el caso antes de
   ajustar umbrales. No desactivar `bloqueo_habilitado` ni relajar `LimitesNoRelajables` como workaround.

## Aviso por correo

La plantilla `cuenta_bloqueada` (`src/Nilogistic.BLL/Correo/Plantillas/cuenta_bloqueada.txt`) se encola
con `IServicioPlantillasCorreo.EncolarAsync` usando variables acotadas: `nombre`, `minutos_bloqueo`,
`fecha_hora` (hora de Nicaragua), `dispositivo` (`Acceso web`), `ubicacion_aproximada`
(`No determinada`) y `enlace_recuperacion`. La clave de idempotencia evita duplicados si dos procesos
concurrentes alcanzan el umbral a la vez; un fallo de encolado se registra en logs y **no** deshace el
bloqueo. Ver `docs/runbooks/plantillas-correo.md` y `docs/runbooks/correo-transaccional.md`.

## Verificación tras un cambio

- `dotnet build Nilogistic.slnx` y `dotnet test` (BLL, Aplicación, Arquitectura y DAL con Docker).
- Reaplicar `supabase/migrations/20261126120000_identidad_limite_ip_y_ventana_cuenta.sql`: debe ser
  idempotente y `scripts/ci/verificar_rls.sql` debe pasar sin tablas sin RLS ni permisos DELETE.
- Comprobar en `auditoria.registros` que no aparecen contraseñas, hashes, tokens ni `User-Agent` en
  `detalle` de los asientos de seguridad de HU-018.
