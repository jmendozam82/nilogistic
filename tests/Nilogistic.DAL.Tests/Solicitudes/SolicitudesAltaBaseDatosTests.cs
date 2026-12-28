using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nilogistic.DAL.Contexto;
using Nilogistic.DAL.Interceptores;
using Nilogistic.DAL.Repositorios;
using Nilogistic.DAL.Repositorios.Catalogos;
using Nilogistic.DAL.Repositorios.Solicitudes;
using Nilogistic.DAL.Tests.Infraestructura;
using Nilogistic.Entity.Auditoria;
using Nilogistic.Entity.Legal;
using Nilogistic.Entity.Solicitudes;
using Nilogistic.Utility.Catalogos;
using Nilogistic.Utility.Legal;
using Nilogistic.Utility.Utilidades;
using Npgsql;

namespace Nilogistic.DAL.Tests.Solicitudes;

/// <summary>
/// Persistencia real de solicitudes de alta y lectura de catálogos provisionales contra PostgreSQL 17
/// con rol <c>nilogistic_app</c> y RLS activo (HU-025 E1, E6, DoD sin DELETE).
/// </summary>
[Collection(ColeccionPostgres.Nombre)]
public class SolicitudesAltaBaseDatosTests(PostgresFixture bd)
{
    private const string PermisoDenegado = "42501";
    private static readonly DateTime Ahora = new(2026, 12, 28, 16, 0, 0, DateTimeKind.Utc);

    private static NilogisticDbContext CrearContextoApp(string cadenaApp)
    {
        var reloj = new RelojDePrueba { AhoraUtc = Ahora };
        var opciones = new DbContextOptionsBuilder<NilogisticDbContext>()
            .UseNpgsql(cadenaApp)
            .AddInterceptors(
                new InterceptorColumnasBase(reloj, new ActorSistema()),
                new InterceptorAuditoria(new ContextoAuditoriaSistema(), reloj))
            .Options;
        return new NilogisticDbContext(opciones);
    }

    private static async Task<(Guid AreaId, Guid DeptoId, Guid TerminosId, Guid PrivacidadId)> PrepararBaseAsync(
        PostgresFixture bd,
        string nombreBd)
    {
        await using var contexto = CrearContextoApp(bd.CadenaApp(nombreBd));
        var documentos = new RepositorioDocumentosLegales(contexto);
        var terminos = await documentos.ObtenerVigenteAsync(TiposDocumentoLegal.Terminos);
        var privacidad = await documentos.ObtenerVigenteAsync(TiposDocumentoLegal.Privacidad);

        terminos.Should().NotBeNull("la migracion provisional HU-044 debe haber publicado terminos");
        privacidad.Should().NotBeNull("la migracion provisional HU-044 debe haber publicado privacidad");

        var catalogos = new RepositorioCatalogos(contexto);
        var areas = await catalogos.ListarValoresActivosAsync(ClavesCatalogo.AreasLogisticas);
        var ubicaciones = await catalogos.ListarValoresActivosAsync(ClavesCatalogo.Ubicaciones);

        return (areas[0].Id, ubicaciones[0].Id, terminos!.Id, privacidad!.Id);
    }

    [Fact]
    [Hu("HU-025", "E1")]
    public async Task InsertaSolicitudYAceptacionesAtomicamenteComoRolAplicacion()
    {
        var nombre = await bd.CrearBaseAsync();
        var (areaId, deptoId, terminosId, privacidadId) = await PrepararBaseAsync(bd, nombre);

        await using var contexto = CrearContextoApp(bd.CadenaApp(nombre));
        var repositorio = new RepositorioSolicitudesAlta(contexto);

        var id = Guid.NewGuid();
        var ip = IPAddress.Parse("198.51.100.77");
        var solicitud = new SolicitudAlta
        {
            Id = id,
            Tipo = TiposSolicitudAlta.Profesional,
            Estado = EstadosSolicitudAlta.Pendiente,
            Nombres = "Carlos",
            Apellidos = "Mendoza",
            Correo = "carlos@nilogistic.com",
            Telefono = "+505 8888 0000",
            DepartamentoId = deptoId,
            AreaLogisticaId = areaId,
            AnosExperienciaRango = "1 a 3 años",
            TerminosId = terminosId,
            PrivacidadId = privacidadId,
            AceptadoUtc = Ahora,
            IpAceptacion = ip
        };

        var aceptaciones = new AceptacionLegal[]
        {
            new()
            {
                Id = Guid.NewGuid(),
                DocumentoLegalId = terminosId,
                Contexto = ContextosAceptacionLegal.SolicitudAlta,
                ReferenciaId = id,
                AceptadoUtc = Ahora,
                Ip = ip
            },
            new()
            {
                Id = Guid.NewGuid(),
                DocumentoLegalId = privacidadId,
                Contexto = ContextosAceptacionLegal.SolicitudAlta,
                ReferenciaId = id,
                AceptadoUtc = Ahora,
                Ip = ip
            }
        };

        var asiento = new RegistroAuditoria
        {
            OcurrioUtc = Ahora,
            Tipo = "gestion",
            Accion = "solicitud_enviada",
            Entidad = "app.solicitudes_alta",
            EntidadId = id.ToString(),
            Despues = JsonSerializer.Serialize(new { tipo = "Profesional", estado = "Pendiente" }),
            Ip = ip
        };

        await repositorio.CrearAsync(solicitud, aceptaciones, asiento);

        var recuperada = await repositorio.ObtenerPorIdAsync(id);
        recuperada.Should().NotBeNull();
        recuperada!.Estado.Should().Be(EstadosSolicitudAlta.Pendiente);
        recuperada.DepartamentoId.Should().Be(deptoId);

        var cadenaAdmin = bd.CadenaAdmin(nombre);
        var totalAceptaciones = await bd.EscalarAsync<long>(cadenaAdmin,
            $"select count(*) from app.aceptaciones_legales where referencia_id = '{id}'");
        var totalAsientos = await bd.EscalarAsync<long>(cadenaAdmin,
            $"select count(*) from auditoria.registros where accion = 'solicitud_enviada' and entidad_id = '{id}'");

        totalAceptaciones.Should().Be(2);
        totalAsientos.Should().Be(1);
    }

    [Fact]
    [Hu("HU-025", "E6")]
    public async Task PermiteMultiplesSolicitudesMismoCorreoSinErrorDeUnicidad()
    {
        var nombre = await bd.CrearBaseAsync();
        var (areaId, deptoId, terminosId, privacidadId) = await PrepararBaseAsync(bd, nombre);

        await using var contexto = CrearContextoApp(bd.CadenaApp(nombre));
        var repositorio = new RepositorioSolicitudesAlta(contexto);
        var ip = IPAddress.Parse("198.51.100.88");

        foreach (var sufijo in new[] { "1", "2" })
        {
            var id = Guid.NewGuid();
            var solicitud = new SolicitudAlta
            {
                Id = id,
                Tipo = TiposSolicitudAlta.Profesional,
                Estado = EstadosSolicitudAlta.Pendiente,
                Nombres = "Ana " + sufijo,
                Apellidos = "Ruiz",
                Correo = "Ana.Ruiz@Ejemplo.com",
                Telefono = "+505 8888 9999",
                DepartamentoId = deptoId,
                AreaLogisticaId = areaId,
                AnosExperienciaRango = "4 a 7 años",
                TerminosId = terminosId,
                PrivacidadId = privacidadId,
                AceptadoUtc = Ahora,
                IpAceptacion = ip
            };

            var asiento = new RegistroAuditoria
            {
                OcurrioUtc = Ahora,
                Tipo = "gestion",
                Accion = "solicitud_enviada",
                Entidad = "app.solicitudes_alta",
                EntidadId = id.ToString(),
                Ip = ip
            };

            await repositorio.CrearAsync(solicitud, [], asiento);
        }

        var total = await bd.EscalarAsync<long>(bd.CadenaAdmin(nombre),
            "select count(*) from app.solicitudes_alta where lower(correo::text) = 'ana.ruiz@ejemplo.com'");
        total.Should().Be(2);
    }

    [Fact]
    public async Task RolAplicacionNoPuedeEliminarSolicitudes()
    {
        var nombre = await bd.CrearBaseAsync();

        var accion = async () =>
        {
            await using var conexion = new NpgsqlConnection(bd.CadenaApp(nombre));
            await conexion.OpenAsync();
            await using var cmd = new NpgsqlCommand("delete from app.solicitudes_alta", conexion);
            await cmd.ExecuteNonQueryAsync();
        };

        var ex = await accion.Should().ThrowAsync<PostgresException>();
        ex.Which.SqlState.Should().Be(PermisoDenegado);
    }

    [Fact]
    public async Task RepositorioCatalogosLeeSemillaProvisionalDeHu039a()
    {
        var nombre = await bd.CrearBaseAsync();
        await using var contexto = CrearContextoApp(bd.CadenaApp(nombre));
        var catalogos = new RepositorioCatalogos(contexto);

        var areas = await catalogos.ListarValoresActivosAsync(ClavesCatalogo.AreasLogisticas);
        var ubicaciones = await catalogos.ListarValoresActivosAsync(ClavesCatalogo.Ubicaciones);

        areas.Should().HaveCount(6);
        ubicaciones.Should().HaveCount(17);
        (await catalogos.ExisteValorActivoAsync(ClavesCatalogo.AreasLogisticas, areas[0].Id)).Should().BeTrue();
        (await catalogos.ExisteValorActivoAsync(ClavesCatalogo.AreasLogisticas, ubicaciones[0].Id)).Should().BeFalse();

        var planesEmpresa = await catalogos.ListarPlanesActivosAsync("empresa");
        planesEmpresa.Select(p => p.Nombre).Should().BeEquivalentTo(["Empresa Básica", "Empresa Plus"]);
    }

    [Fact]
    [Hu("HU-026", "E1")]
    [Hu("HU-026", "E5")]
    public async Task InsertaSolicitudEmpresaConRucSinVerificarComoRolAplicacion()
    {
        var nombre = await bd.CrearBaseAsync();
        var (areaId, deptoId, terminosId, privacidadId) = await PrepararBaseAsync(bd, nombre);

        await using var contexto = CrearContextoApp(bd.CadenaApp(nombre));
        var repositorio = new RepositorioSolicitudesAlta(contexto);

        var id = Guid.NewGuid();
        var ip = IPAddress.Parse("198.51.100.99");
        var solicitud = new SolicitudAlta
        {
            Id = id,
            Tipo = TiposSolicitudAlta.Empresa,
            Estado = EstadosSolicitudAlta.Pendiente,
            RazonSocial = "Logística Central S.A.",
            NombreComercial = "LogiCentral",
            Ruc = "J0310000000001",
            RucVerificado = false,
            ContactoNombre = "Elena Torres",
            ContactoCargo = "Directora de Talento",
            Correo = "etorres@logicentral.ni",
            Telefono = "+505 2222 1111",
            DepartamentoId = deptoId,
            AreaLogisticaId = areaId,
            SitioWeb = "https://logicentral.ni",
            PlanInteres = "Empresa Plus",
            TerminosId = terminosId,
            PrivacidadId = privacidadId,
            AceptadoUtc = Ahora,
            IpAceptacion = ip
        };

        var asiento = new RegistroAuditoria
        {
            OcurrioUtc = Ahora,
            Tipo = "gestion",
            Accion = "solicitud_enviada",
            Entidad = "app.solicitudes_alta",
            EntidadId = id.ToString(),
            Ip = ip
        };

        await repositorio.CrearAsync(solicitud, [], asiento);

        var recuperada = await repositorio.ObtenerPorIdAsync(id);
        recuperada.Should().NotBeNull();
        recuperada!.Tipo.Should().Be(TiposSolicitudAlta.Empresa);
        recuperada.RucVerificado.Should().BeFalse();
        recuperada.PlanInteres.Should().Be("Empresa Plus");
    }
}
