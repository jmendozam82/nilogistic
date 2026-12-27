-- HU-018 / FT-026 / S-406: contadores persistentes de bloqueo temporal por cuenta e IP (RF-AUT-05).
-- Cada archivo se aplica en una sola transaccion (Supabase CLI o AplicarSqlAsync en las pruebas).
-- Debe ser idempotente: el CI aplica las migraciones dos veces sobre la misma base.
-- Mismo rol dueno que las migraciones previas (D-081); timestamp mayor que el ultimo (D-21).
-- RLS de denegacion por defecto; nilogistic_app solo SELECT, INSERT y UPDATE (sin DELETE, RN-001).
-- Sin purga ni usuarios sembrados (SUP-4, RP-9): las ventanas vencidas se reinician en el upsert.

create table if not exists identidad.limite_ip (
  ip_grupo cidr primary key,
  ventana_inicio_utc timestamptz not null,
  fallidos int not null default 0 check (fallidos >= 0),
  desafio_requerido boolean not null default false,
  bloqueo_hasta_utc timestamptz null
);

comment on table identidad.limite_ip is 'Contador persistente de intentos fallidos por origen de red (HU-018, S-406). Un origen IPv4 es /32 y un /64 de IPv6 se guarda como red; la aplicacion actualiza la fila con una sola sentencia atomica. Sin DELETE: la purga queda diferida (SUP-4).';
comment on column identidad.limite_ip.ip_grupo is 'Red del origen: IPv4 /32 o prefix /64 de IPv6 (HU-013). Clave primaria.';
comment on column identidad.limite_ip.ventana_inicio_utc is 'Inicio de la ventana de 15 minutos desde el primer fallo (no deslizante), en UTC.';
comment on column identidad.limite_ip.fallidos is 'Intentos fallidos acumulados en la ventana actual, sin exceder los umbrales de la BLL.';
comment on column identidad.limite_ip.desafio_requerido is 'Indica que el origen debe superar el desafio anti-bot antes de evaluar credenciales.';
comment on column identidad.limite_ip.bloqueo_hasta_utc is 'Fin del bloqueo del origen, en UTC; nulo si no esta bloqueado.';

alter table identidad.limite_ip enable row level security;

drop policy if exists limite_ip_lectura on identidad.limite_ip;
create policy limite_ip_lectura on identidad.limite_ip
  for select to nilogistic_app using (true);

drop policy if exists limite_ip_alta on identidad.limite_ip;
create policy limite_ip_alta on identidad.limite_ip
  for insert to nilogistic_app with check (true);

drop policy if exists limite_ip_actualizacion on identidad.limite_ip;
create policy limite_ip_actualizacion on identidad.limite_ip
  for update to nilogistic_app using (true) with check (true);

revoke insert, update, delete on identidad.limite_ip from nilogistic_app;
grant select, insert, update on identidad.limite_ip to nilogistic_app;

-- SUP-1: inicio de la ventana de 15 minutos del contador de la cuenta.
alter table identidad.usuarios
  add column if not exists intentos_ventana_inicio_utc timestamptz null;

comment on column identidad.usuarios.intentos_ventana_inicio_utc is 'Inicio de la ventana de intentos fallidos de la cuenta (HU-018, SUP-1); nulo si no hay fallos pendientes. El contador de fallos y el fin del bloqueo ya existen en la tabla.';
