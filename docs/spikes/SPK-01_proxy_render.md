# SPK-01 — IP real e IPv6 detrás del proxy de Render (ADR-14)

**Estado:** verificado en Staging (2026-12-27, D-166); `Proxy__Redes` para Producción pendiente de S10.
**Hallazgo en Staging (`nilogistic-staging.onrender.com`):** Render encadena **3 saltos** delante del contenedor (Cloudflare → dos nodos internos `10.x.x.x`):
- Con `Proxy__LimiteReenvio = 1` (defecto): se registraba `10.31.209.27` (balanceador interno de Render).
- Con `Proxy__LimiteReenvio = 2`: se registraba `172.70.82.39` (rango `172.64.0.0/13` de Cloudflare).
- Con `Proxy__LimiteReenvio = 3`: se registró la IP pública real del cliente (`190.212.210.18`).
**Salida:** mantener `Proxy__LimiteReenvio = 3` en `render.yaml` y en Render. En Producción (S10), desactivar `Proxy__ConfiarEnCualquierProxy` (prohibida en Producción) y cargar en `Proxy__Redes` los CIDR de Cloudflare + red interna `10.0.0.0/8` de Render junto con `Proxy__LimiteReenvio = 3`.
