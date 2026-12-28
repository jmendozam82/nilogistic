# NILOGISTIC — Cierre formal del Sprint 4 (27/12/2026)

> Estado: **cerrado el 27/12/2026** con **G1** en verde (run `52228763262`, cobertura `Nilogistic.BLL` **90,7 %** ≥ 70 %, §2) y validación visual y funcional (**G2** / §12) completada por Jorge en Staging. Sprint 4 — Acceso; planificado del 04/01/2027 al 15/01/2027 (26 SP) y entregado por adelanto entre el 21/11 y el 27/12/2026 (`D-072`).

## 1. Resultado
- **6 de 6 HUs del plan de Sprint 4 cerradas, 30 SP** frente a 26 planificados:
  - `HU-013` (5 SP) — CSRF, rate limiting y anti-bot reutilizables (PR #93, `ac22542`)
  - `HU-014` (**9 SP**, reestimada por `D-161` desde 5 SP) — Inicio de sesión, anillo Data Protection en PostgreSQL y certificado X.509 (PR #96, `6c1c7d3`)
  - `HU-018` (3 SP) — Bloqueo temporal por cuenta e IP (PR #105 `f300e5a`, cierre PR #108 `8333a1b`)
  - `HU-025` (5 SP) — Solicitud de alta de Cliente-Profesional (PR #110 `5ee37a6`, cierre PR #111 `73b96cd`)
  - `HU-026` (3 SP) — Solicitud de alta de Cliente-Empresa (PR #112 `a0ef591`, cierre PR #113 `ef0db38`)
  - `HU-071` (5 SP) — Guardado automático de borradores (PR #114 `a0fda3c`, cierre PR #115 `6ce5e05`)
  La diferencia de +4 SP proviene exclusivamente de la reestimación aprobada de `HU-014` (`D-161`, opción C) y queda absorbida por el adelanto del calendario (`D-072`).
- **Entregable demostrable cumplido:** formularios protegidos con CSRF, limitación de frecuencia por `/64` detrás de Render (`Proxy__LimiteReenvio = 3`) y Cloudflare Turnstile (`HU-013`); login Identity con cookie segura, llaves de Data Protection cifradas en `identidad.claves_proteccion_datos` con certificado X.509 y tarea `vigilar_certificado` (`HU-014`); bloqueo temporal por cuenta/IP (`identidad.limite_ip`) y aviso `cuenta_bloqueada` (`HU-018`); solicitud pública de alta Profesional (`/solicitar-alta/profesional`) y Empresa (`/solicitar-alta/empresa`) con evidencia legal dual, catálogos/planes de `HU-039a`, RUC laxo sin verificar y envío Resend con logo oficial corregido (`Correo__UrlBaseSitio`) (`HU-025`, `HU-026`); guardado automático de borradores en `app.borradores`, recuperación tras `401`, comparación ante conflicto (`E3`), limpieza sin `DELETE` vía funciones `SECURITY DEFINER` (`DB-1`) y tarea diaria `limpiar_borradores` (`HU-071`).
- **Pruebas y verificación (`52228763262` sobre `develop` `6ce5e05`):** Arquitectura **28/28**, BLL **492/492**, Aplicación **526/526**, DAL **176/176** (Testcontainers PostgreSQL 17), Scripts Python **123/123**, job `accesibilidad` (Playwright + Axe WCAG 2.2 AA), job `sql` (21 migraciones idempotentes ×2 + guardia RLS), `secretos` y `conventional-commits` en verde. Trazabilidad (`S0`–`S4`): **0 escenario(s) sin prueba en 5 archivo(s)**.
- **Mantenimiento y plataforma ejecutados en paralelo:** restauración de los archivos locales del harness (`chore/rsc-5.1.6`, PR #109 `ebe7d19`), actualización de paquetes NuGet (Dependabot PR #95 `2a01aaa` y PR #107 `2068eec`) y corrección del reloj en `vigilar_certificado` (PR #106 `54eea2f`).

## 2. Puertas de cierre
| Puerta | Criterio | Estado | Evidencia / acción |
|---|---|---|---|
| **G1** | Cobertura de `Nilogistic.BLL` ≥ 70 % y todos los jobs en verde | ✅ | Run **`52228763262`** (`workflow_dispatch` sobre `develop` en `6ce5e05`, 28/12/2026 UTC): todos los jobs en `success`; cobertura de líneas (`Nilogistic.BLL`) **90,7 %** (mínimo 70,0 %) |
| **G2** | Validación visual y funcional de las pantallas del sprint | ✅ | `HU-013` (`/diseno/formulario-protegido`), `HU-014` (`/cuenta/iniciar-sesion`, `/cuenta`, `/admin`), `HU-018` (intentos fallidos/bloqueo y mensaje genérico CV-01 en Staging), `HU-025` (`/solicitar-alta`, `/solicitar-alta/profesional`, `/solicitar-alta/gracias` y correo en Staging), `HU-026` (`/solicitar-alta/empresa` y correo con logo en Staging), `HU-071` (`/admin/borrador-demo`: E1 autoguardado, E3 conflicto y E5 descarte en Staging) |
| **Trazabilidad** | `docs/hu/S0.txt` a `docs/hu/S4.txt` sin escenarios huérfanos | ✅ | `0 escenario(s) sin prueba en 5 archivo(s)` verificado en `52228763262` |
| **BD y RLS** | Migraciones idempotentes, RLS deny-by-default y `nilogistic_app` sin `DELETE` | ✅ | 21 migraciones aplicadas en Supabase Staging (`gpribzfgwvlzxcpdzezs`); `app.borradores` usa funciones `SECURITY DEFINER` (`DB-1`) |

## 3. Decisiones y deuda registrada en Sprint 4
- **Decisiones consolidadas (`D-162` a `D-168` en `ESTADO_PROYECTO.md`):**
  - `D-162` (`HU-013`): CSRF global, límites en parámetros, Turnstile gestionado con fallback cerrado.
  - `D-163` (`HU-014`): Identity con almacén propio + cookie web, certificado X.509, verbos CLI de respaldo/rotación y separación de PFX/contraseña.
  - `D-164` (pendiente en S5/S6): reemplazar `IActorActual` (`ActorSistema`) por `ActorSesion` basado en claims al implementar `HU-015`/`HU-019`.
  - `D-165` / `D-166` (`HU-018`): contador por ventana en `identidad.usuarios`, `identidad.limite_ip` (`/64`), `Proxy__LimiteReenvio = 3` en Render + Cloudflare, y nombres estándar `Turnstile__SiteKey` / `Turnstile__SecretKey`.
  - `D-167` (`HU-025` / `HU-026`): esquema unificado `app.solicitudes_alta`, catálogos provisionales de `HU-039a`, tolerancia a `nuevas_solicitudes` vacía y host Staging en Turnstile `Nilogistic-Dev`; en Staging también quedó configurada `Correo__UrlBaseSitio = https://nilogistic-staging.onrender.com`.
  - `D-168` (**deuda menor nueva**, pendiente antes de cierre R1 / `HU-027`): exigir TLD válido sin punto final en `SitioWeb` (`HU-026`), dado que `Uri.CheckHostName` admite punto final estilo FQDN.
- **Velocidad observada (`D-06`):** `30 SP` entregados con cobertura BLL en `90,7 %`; el calendario sigue adelantado respecto al inicio nominal del plan (04/01/2027), por lo que se mantiene el tope de planificación de **26 SP** para Sprint 5 sin asumir sobrecarga.

## 4. Retrospectiva breve
**Qué funcionó**
- La verificación real en Staging + Supabase tras cada merge destapó configuraciones de entorno que las pruebas locales con dobles no podían detectar: los 3 saltos de proxy en Render (`D-166`), las claves de Turnstile y lista de hostnames en Cloudflare, y la ausencia de `Correo__UrlBaseSitio` que rompía la imagen del logotipo en los correos transaccionales.
- Aplicar `DB-1` con funciones `SECURITY DEFINER` acotadas (`app.descartar_borrador` y `app.limpiar_borradores_expirados`) resolvió `HU-071 E5` manteniendo cero permisos `DELETE` para `nilogistic_app` y el cumplimiento estricto de `Arquitectura.Tests` y `verificar_rls.sql`.
- `gh run watch` + validación por capa redujeron los ciclos de corrección a ajustes puntuales y verificados en CI real con PostgreSQL 17 (Testcontainers).

**Qué no funcionó / qué mejorar**
- Una variable de prueba basada en tiempo (`TimeSpan.FromSeconds(1)` con `HandleCookies = true`) produjo una carrera intermitente en CI por truncamiento a segundos enteros de la cabecera `expires=` (`BorradoresControllerTests E2`). Acción: desactivar `HandleCookies` y dar margen amplio cuando se pruebe expiración en servidor.
- La siembra de una nueva tarea programada (`limpiar_borradores`) volvió a romper el aislamiento de `RepositorioTareasTests` (`D-22`). Acción: revisar `OcultarTareaSembradaAsync` siempre que una migración inserte filas en `app.tareas`.
- Se filtró un dominio ejemplo en documentación (`D-168`) que coincidía con la lista de `nombres-prohibidos.txt`. Acción: usar exclusivamente dominios genéricos (`ejemplo`) y correr `Arquitectura.Tests` tras editar documentación en raíz o `02-DOCS/`.

## 5. Pendientes que pasan a Sprint 5
- **Sprint 5 — Autorización y 2FA (18/01/2027 – 29/01/2027 en calendario base, **26 SP**):**
  - `HU-015` (3 SP) — Cierre de sesión y expiración por inactividad (incluye completar `ActorSesion` si aplica `D-164`)
  - `HU-016` (2 SP) — Activación de cuenta
  - `HU-017` (3 SP) — Recuperación y cambio de contraseña
  - `HU-019` (5 SP) — Modelo de permisos READ, CREATE y UPDATE por módulo
  - `HU-020` (3 SP) — Autorización aplicada en el servidor
  - `HU-021` (3 SP) — Enrolamiento obligatorio de 2FA
  - `HU-022` (2 SP) — Verificación 2FA en el login y reinicio
  - `HU-039b` (3 SP) — Datos semilla: roles, permisos y alta inicial del Administrador
  - `HU-046` (2 SP) — Páginas de error (403/404/429/500 con marca y `noindex`, `D-149`)
- **Prerrequisitos previos durante S5:** tarea `#13` segundo Administrador (`D-05`, antes de `HU-022`), rotación eventual de credenciales antes de Producción (`D-20`), deuda menor `D-168` (`SitioWeb` sin punto final) y marca/medios (`D-25`).
