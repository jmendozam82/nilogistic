-- HU-025 / FT-020: tabla de solicitudes de alta (Profesional y Empresa) para R1 (Fase 5 B §3.1).
-- Cada archivo se aplica en una sola transaccion (Supabase CLI o AplicarSqlAsync en las pruebas).
-- Debe ser idempotente: el CI aplica las migraciones dos veces sobre la misma base.
-- Mismo rol dueno que las migraciones previas (D-081); timestamp mayor que el ultimo (D-21).
-- Incluye desde ya las columnas de Empresa (HU-026) y de revision (HU-027..029) para evitar una
-- segunda migracion DDL inmediata (SUP-5). pais_id queda nullable hasta HU-061 (SUP-1).
-- RLS de denegacion por defecto; nilogistic_app solo SELECT, INSERT y UPDATE (sin DELETE, RN-001).

create table if not exists app.solicitudes_alta (
  id uuid primary key default gen_random_uuid(),
  tipo text not null check (tipo in ('Profesional','Empresa')),
  estado text not null default 'Pendiente' check (estado in ('Pendiente','EnRevision','Aprobada','Rechazada')),
  nombres text null,
  apellidos text null,
  correo extensions.citext not null check (
    length(correo) <= 254
    and correo ~ '^[^@\s,;<>"()\[\]\\]+@[^@\s,;<>"()\[\]\\]+\.[^@\s,;<>"()\[\]\\]+$'
  ),
  telefono text not null check (length(btrim(telefono)) between 7 and 30),
  pais_id uuid null references app.catalogo_valores(id),
  departamento_id uuid null references app.catalogo_valores(id),
  area_logistica_id uuid not null references app.catalogo_valores(id),
  anos_experiencia_rango text null,
  linkedin_url text null check (linkedin_url is null or char_length(linkedin_url) <= 500),
  mensaje text null check (mensaje is null or char_length(mensaje) <= 500),
  razon_social text null,
  nombre_comercial text null,
  ruc text null,
  ruc_verificado boolean not null default false,
  contacto_nombre text null,
  contacto_cargo text null,
  sitio_web text null check (sitio_web is null or char_length(sitio_web) <= 500),
  plan_interes text null check (plan_interes is null or char_length(plan_interes) <= 120),
  terminos_id uuid not null references app.documentos_legales(id),
  privacidad_id uuid not null references app.documentos_legales(id),
  aceptado_utc timestamptz not null,
  ip_aceptacion inet not null,
  revisor_id uuid null references identidad.usuarios(id),
  revisado_utc timestamptz null,
  motivo_rechazo text null,
  nota_interna text null,
  usuario_creado_id uuid null references identidad.usuarios(id),
  organizacion_creada_id uuid null,
  activo boolean not null default true,
  creado_utc timestamptz not null default now(),
  actualizado_utc timestamptz not null default now(),
  creado_por uuid null,
  actualizado_por uuid null,
  constraint ck_solicitudes_alta_campos_tipo check (
    (
      tipo = 'Profesional'
      and nombres is not null and length(btrim(nombres)) between 1 and 120
      and apellidos is not null and length(btrim(apellidos)) between 1 and 120
      and (pais_id is not null or departamento_id is not null)
      and anos_experiencia_rango is not null and length(btrim(anos_experiencia_rango)) between 1 and 60
    )
    or
    (
      tipo = 'Empresa'
      and razon_social is not null and length(btrim(razon_social)) between 1 and 200
      and nombre_comercial is not null and length(btrim(nombre_comercial)) between 1 and 200
      and ruc is not null and length(btrim(ruc)) between 6 and 30
      and contacto_nombre is not null and length(btrim(contacto_nombre)) between 1 and 150
      and contacto_cargo is not null and length(btrim(contacto_cargo)) between 1 and 120
    )
  )
);

comment on table app.solicitudes_alta is 'Solicitudes de alta de Cliente-Profesional (HU-025) y Cliente-Empresa (HU-026), Fase 5 B §3.1. Se conserva historial completo (sin DELETE, RN-001).';
comment on column app.solicitudes_alta.id is 'Identificador unico de la solicitud de alta.';
comment on column app.solicitudes_alta.tipo is 'Tipo de cuenta solicitada: Profesional o Empresa.';
comment on column app.solicitudes_alta.estado is 'Estado del flujo de revision: Pendiente, EnRevision, Aprobada o Rechazada.';
comment on column app.solicitudes_alta.pais_id is 'Pais seleccionado (catalogo_valores); nullable mientras HU-061 administre el catalogo de paises (SUP-1).';
comment on column app.solicitudes_alta.departamento_id is 'Departamento o ubicacion (catalogo_valores, semilla provisional ubicaciones de HU-039a).';
comment on column app.solicitudes_alta.area_logistica_id is 'Area logistica de interes (catalogo_valores, semilla provisional areas_logisticas de HU-039a).';
comment on column app.solicitudes_alta.terminos_id is 'Version exacta de terminos y condiciones aceptada al enviar.';
comment on column app.solicitudes_alta.privacidad_id is 'Version exacta de politica de privacidad aceptada al enviar.';
comment on column app.solicitudes_alta.aceptado_utc is 'Momento de aceptacion de textos legales, en UTC.';
comment on column app.solicitudes_alta.ip_aceptacion is 'IP de origen registrada como evidencia de consentimiento (HU-032).';
comment on column app.solicitudes_alta.organizacion_creada_id is 'Organizacion creada al aprobar una solicitud Empresa; recibira FK en HU-028 cuando exista app.organizaciones.';

create index if not exists ix_solicitudes_alta_estado_creado
  on app.solicitudes_alta (estado, creado_utc desc);

create index if not exists ix_solicitudes_alta_correo
  on app.solicitudes_alta (correo);

-- RLS de denegacion por defecto; politicas por comando para nilogistic_app (sin DELETE).
alter table app.solicitudes_alta enable row level security;

drop policy if exists solicitudes_alta_lectura on app.solicitudes_alta;
create policy solicitudes_alta_lectura on app.solicitudes_alta
  for select to nilogistic_app using (true);

drop policy if exists solicitudes_alta_alta on app.solicitudes_alta;
create policy solicitudes_alta_alta on app.solicitudes_alta
  for insert to nilogistic_app with check (true);

drop policy if exists solicitudes_alta_actualizacion on app.solicitudes_alta;
create policy solicitudes_alta_actualizacion on app.solicitudes_alta
  for update to nilogistic_app using (true) with check (true);

revoke insert, update, delete on app.solicitudes_alta from nilogistic_app;
grant select, insert, update on app.solicitudes_alta to nilogistic_app;
