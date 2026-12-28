-- HU-071 / FT-119: borradores automaticos de formularios largos (Fase 5 B §4 y §8 DB-1).
-- Cada archivo se aplica en una sola transaccion (Supabase CLI o AplicarSqlAsync en las pruebas).
-- Debe ser idempotente: el CI aplica las migraciones dos veces sobre la misma base.
-- Mismo rol dueno que las migraciones previas (D-081); timestamp mayor que el ultimo (D-21).
-- RLS de denegacion por defecto; nilogistic_app solo SELECT, INSERT y UPDATE (sin DELETE, RN-001).
-- El descarte y la purga a los 30 dias usan funciones SECURITY DEFINER acotadas (DB-1).

create table if not exists app.borradores (
  id uuid primary key default gen_random_uuid(),
  usuario_id uuid not null references identidad.usuarios(id),
  clave_formulario text not null check (
    length(btrim(clave_formulario)) between 1 and 80
    and clave_formulario ~ '^[a-z0-9][a-z0-9_-]*$'
  ),
  entidad_id uuid null,
  contenido jsonb not null check (octet_length(contenido::text) <= 1048576),
  version_base text null check (version_base is null or char_length(version_base) <= 128),
  actualizado_utc timestamptz not null default now(),
  expira_utc timestamptz not null check (expira_utc > actualizado_utc)
);

comment on table app.borradores is 'Borradores automaticos de formularios largos (HU-071, Fase 5 B §4). No se auditan; se descartan al guardar/publicar o a los 30 dias mediante funciones SECURITY DEFINER (DB-1).';
comment on column app.borradores.id is 'Identificador unico del borrador.';
comment on column app.borradores.usuario_id is 'Propietario del borrador; ninguna consulta expone borradores de otro usuario.';
comment on column app.borradores.clave_formulario is 'Clave normalizada del formulario largo (ej. post, newsletter, evento).';
comment on column app.borradores.entidad_id is 'Identificador de la entidad editada, o null cuando es un alta nueva.';
comment on column app.borradores.contenido is 'Estado serializado del borrador en JSON (maximo 1 MB).';
comment on column app.borradores.version_base is 'Marca de version del registro original al abrir edicion para detectar conflictos.';
comment on column app.borradores.actualizado_utc is 'Ultima actualizacion automatica en UTC.';
comment on column app.borradores.expira_utc is 'Vencimiento automatico en UTC (30 dias tras la ultima actualizacion).';

create unique index if not exists ux_borradores_usuario_formulario_entidad
  on app.borradores (usuario_id, clave_formulario, entidad_id) nulls not distinct;

create index if not exists ix_borradores_expira_utc
  on app.borradores (expira_utc);

-- RLS de denegacion por defecto; politicas por comando para nilogistic_app (sin DELETE).
alter table app.borradores enable row level security;

drop policy if exists borradores_lectura on app.borradores;
create policy borradores_lectura on app.borradores
  for select to nilogistic_app using (true);

drop policy if exists borradores_alta on app.borradores;
create policy borradores_alta on app.borradores
  for insert to nilogistic_app with check (true);

drop policy if exists borradores_actualizacion on app.borradores;
create policy borradores_actualizacion on app.borradores
  for update to nilogistic_app using (true) with check (true);

revoke all on app.borradores from anon, authenticated, public;
revoke insert, update, delete on app.borradores from nilogistic_app;
grant select, insert, update on app.borradores to nilogistic_app;

-- DB-1: funciones SECURITY DEFINER acotadas para descartar un borrador propio o purgar vencidos.
create or replace function app.descartar_borrador(
  p_usuario_id uuid,
  p_clave_formulario text,
  p_entidad_id uuid default null
)
returns integer
language plpgsql
security definer
set search_path = app, pg_temp
as $$
declare
  v_filas integer;
begin
  delete from app.borradores
  where usuario_id = p_usuario_id
    and clave_formulario = p_clave_formulario
    and entidad_id is not distinct from p_entidad_id;

  get diagnostics v_filas = row_count;
  return v_filas;
end;
$$;

create or replace function app.limpiar_borradores_expirados(
  p_ahora_utc timestamptz
)
returns integer
language plpgsql
security definer
set search_path = app, pg_temp
as $$
declare
  v_filas integer;
begin
  delete from app.borradores
  where expira_utc <= p_ahora_utc;

  get diagnostics v_filas = row_count;
  return v_filas;
end;
$$;

revoke all on function app.descartar_borrador(uuid, text, uuid) from public, anon, authenticated;
grant execute on function app.descartar_borrador(uuid, text, uuid) to nilogistic_app;

revoke all on function app.limpiar_borradores_expirados(timestamptz) from public, anon, authenticated;
grant execute on function app.limpiar_borradores_expirados(timestamptz) to nilogistic_app;

-- Tarea diaria de limpieza (HU-071 E5: borra borradores con expira_utc <= ahora).
insert into app.tareas (nombre, programacion, activa, timeout_seg, max_reintentos)
values ('limpiar_borradores', 'intervalo:86400', true, 60, 1)
on conflict (nombre) do nothing;
