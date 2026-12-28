using System.Net;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Nilogistic.DAL.Contexto;
using Nilogistic.DAL.Interceptores;
using Nilogistic.DAL.Repositorios.Borradores;
using Nilogistic.DAL.Tests.Infraestructura;
using Nilogistic.Entity.Auditoria;
using Nilogistic.Entity.Borradores;
using Nilogistic.Entity.Identidad;
using Nilogistic.Pruebas.Base;
using Nilogistic.Utility.Borradores;
using Nilogistic.Utility.Contratos;
using Nilogistic.Utility.Seguridad;
using Npgsql;

namespace Nilogistic.DAL.Tests.Borradores;

/// <summary>
/// Persistencia real de <c>app.borradores</c> en PostgreSQL 17 con rol <c>nilogistic_app</c>, RLS,
/// funciones <c>SECURITY DEFINER</c> (<c>DB-1</c>) y sin auditoría (HU-071 E1, E4, E5, E6).
/// </summary>
[Collection(ColeccionPostgres.Nombre)]
public class BorradoresBaseDatosTests(PostgresFixture bd)
{
    private const string PermisoDenegado = "42501";
    private const string ViolacionCheck = "23514";
    private static readonly DateTime Ahora = new(2026, 12, 28, 16, 0, 0, DateTimeKind.Utc);

    private sealed class RelojFalso : IRelojUtc
    {
        public DateTime AhoraUtc { get; set; } = Ahora;
    }

    private sealed class ContextoFalso : IContextoAuditoria
    {
        public Guid? UsuarioId => null;
        public string? Rol => NombresRol.Gerente;
        public IPAddress? Ip => IPAddress.Parse("198.51.100.20");
        public string? UserAgent => "prueba-hu071/1.0";
        public string? CorrelacionId => "corr-hu071";
    }

    private static NilogisticDbContext CrearContextoApp(string cadena)
    {
        var reloj = new RelojFalso();
        var opciones = new DbContextOptionsBuilder<NilogisticDbContext>()
            .UseNpgsql(cadena)
            .AddInterceptors(
                new InterceptorColumnasBase(reloj, new ActorDePrueba()),
                new InterceptorAuditoria(new ContextoFalso(), reloj))
            .Options;
        return new NilogisticDbContext(opciones);
    }

    private static async Task<(Guid UsuarioA, Guid UsuarioB)> InsertarDosEditoresAsync(
        PostgresFixture bd,
        string nombreBd)
    {
        await using var contexto = CrearContextoApp(bd.CadenaApp(nombreBd));
        var usuarioA = Guid.NewGuid();
        var usuarioB = Guid.NewGuid();

        contexto.Usuarios.AddRange(
            new Usuario
            {
                Id = usuarioA,
                Correo = $"editor.a.{usuarioA:N}@nilogistic.com",
                CorreoNormalizado = $"EDITOR.A.{usuarioA:N}@NILOGISTIC.COM",
                HashContrasena = "hash-de-prueba",
                SelloSeguridad = Guid.NewGuid().ToString("N"),
                SelloConcurrencia = Guid.NewGuid().ToString("N"),
                CuentaActivadaUtc = Ahora.AddDays(-1),
                TipoCuenta = NombresRol.Gerente,
                Activo = true,
                FechaCreacionUtc = Ahora,
                FechaActualizacionUtc = Ahora
            },
            new Usuario
            {
                Id = usuarioB,
                Correo = $"editor.b.{usuarioB:N}@nilogistic.com",
                CorreoNormalizado = $"EDITOR.B.{usuarioB:N}@NILOGISTIC.COM",
                HashContrasena = "hash-de-prueba",
                SelloSeguridad = Guid.NewGuid().ToString("N"),
                SelloConcurrencia = Guid.NewGuid().ToString("N"),
                CuentaActivadaUtc = Ahora.AddDays(-1),
                TipoCuenta = NombresRol.Administrador,
                Activo = true,
                FechaCreacionUtc = Ahora,
                FechaActualizacionUtc = Ahora
            });

        await contexto.SaveChangesAsync();
        return (usuarioA, usuarioB);
    }

    [Fact]
    [Hu("HU-071", "E1")]
    public async Task GuardaYActualizaPorUpsertSinGenerarAuditoria()
    {
        var nombreBd = await bd.CrearBaseAsync();
        var (usuarioA, _) = await InsertarDosEditoresAsync(bd, nombreBd);

        await using var contexto = CrearContextoApp(bd.CadenaApp(nombreBd));
        var repositorio = new RepositorioBorradores(contexto);

        var primero = await repositorio.GuardarAsync(new Borrador
        {
            UsuarioId = usuarioA,
            ClaveFormulario = ClavesFormularioBorrador.Post,
            EntidadId = null,
            Contenido = "{\"titulo\":\"Borrador 1\"}",
            VersionBase = "v1",
            ActualizadoUtc = Ahora,
            ExpiraUtc = Ahora.AddDays(30)
        });

        var actualizado = await repositorio.GuardarAsync(new Borrador
        {
            UsuarioId = usuarioA,
            ClaveFormulario = ClavesFormularioBorrador.Post,
            EntidadId = null,
            Contenido = "{\"titulo\":\"Borrador 2\"}",
            VersionBase = "v1",
            ActualizadoUtc = Ahora.AddSeconds(10),
            ExpiraUtc = Ahora.AddDays(30).AddSeconds(10)
        });

        actualizado.Id.Should().Be(primero.Id, "NULLS NOT DISTINCT debe actualizar la misma fila con entidad_id = null");
        actualizado.Contenido.Should().Contain("Borrador 2");

        var asientosBorrador = await contexto.Set<RegistroAuditoria>()
            .CountAsync(a => a.Entidad == "app.borradores" || a.Accion.Contains("borrador"));
        asientosBorrador.Should().Be(0, "los borradores no deben escribir asientos en auditoria.registros");
    }

    [Fact]
    [Hu("HU-071", "E4")]
    public async Task OtroUsuarioNoObtieneNiDescartaBorradorAjeno()
    {
        var nombreBd = await bd.CrearBaseAsync();
        var (usuarioA, usuarioB) = await InsertarDosEditoresAsync(bd, nombreBd);

        await using var contexto = CrearContextoApp(bd.CadenaApp(nombreBd));
        var repositorio = new RepositorioBorradores(contexto);

        await repositorio.GuardarAsync(new Borrador
        {
            UsuarioId = usuarioA,
            ClaveFormulario = ClavesFormularioBorrador.Newsletter,
            Contenido = "{\"asunto\":\"Privado A\"}",
            ActualizadoUtc = Ahora,
            ExpiraUtc = Ahora.AddDays(30)
        });

        var vistoPorB = await repositorio.ObtenerAsync(usuarioB, ClavesFormularioBorrador.Newsletter, null);
        var descartadoPorB = await repositorio.DescartarAsync(usuarioB, ClavesFormularioBorrador.Newsletter, null);
        var sigueDeA = await repositorio.ObtenerAsync(usuarioA, ClavesFormularioBorrador.Newsletter, null);

        vistoPorB.Should().BeNull();
        descartadoPorB.Should().BeFalse();
        sigueDeA.Should().NotBeNull();
        sigueDeA!.Contenido.Should().Contain("Privado A");
    }

    [Fact]
    [Hu("HU-071", "E5")]
    public async Task FuncionesSecurityDefinerDescartanYLimpiarExpiradosSinDeleteDirecto()
    {
        var nombreBd = await bd.CrearBaseAsync();
        var (usuarioA, usuarioB) = await InsertarDosEditoresAsync(bd, nombreBd);

        await using (var conexionApp = new NpgsqlConnection(bd.CadenaApp(nombreBd)))
        {
            await conexionApp.OpenAsync();
            await using var deleteDirecto = new NpgsqlCommand("delete from app.borradores", conexionApp);
            var error = await Assert.ThrowsAsync<PostgresException>(() => deleteDirecto.ExecuteNonQueryAsync());
            error.SqlState.Should().Be(PermisoDenegado, "nilogistic_app no puede ejecutar DELETE directo");

            await using var tareaCmd = new NpgsqlCommand(
                "select count(*) from app.tareas where nombre = 'limpiar_borradores' and programacion = 'intervalo:86400' and activa",
                conexionApp);
            var tareaActiva = Convert.ToInt64(await tareaCmd.ExecuteScalarAsync());
            tareaActiva.Should().Be(1, "la migración debe sembrar la tarea diaria limpiar_borradores");
        }

        await using var contexto = CrearContextoApp(bd.CadenaApp(nombreBd));
        var repositorio = new RepositorioBorradores(contexto);

        await repositorio.GuardarAsync(new Borrador
        {
            UsuarioId = usuarioA,
            ClaveFormulario = ClavesFormularioBorrador.Post,
            Contenido = "{\"titulo\":\"Para descartar\"}",
            ActualizadoUtc = Ahora,
            ExpiraUtc = Ahora.AddDays(30)
        });
        await repositorio.GuardarAsync(new Borrador
        {
            UsuarioId = usuarioA,
            ClaveFormulario = ClavesFormularioBorrador.Evento,
            Contenido = "{\"titulo\":\"Vencido\"}",
            ActualizadoUtc = Ahora.AddDays(-35),
            ExpiraUtc = Ahora.AddDays(-5)
        });
        await repositorio.GuardarAsync(new Borrador
        {
            UsuarioId = usuarioB,
            ClaveFormulario = ClavesFormularioBorrador.Post,
            Contenido = "{\"titulo\":\"Vigente B\"}",
            ActualizadoUtc = Ahora,
            ExpiraUtc = Ahora.AddDays(25)
        });

        var descartado = await repositorio.DescartarAsync(usuarioA, ClavesFormularioBorrador.Post, null);
        var purgados = await repositorio.LimpiarExpiradosAsync(Ahora);
        var restanteA = await repositorio.ObtenerAsync(usuarioA, ClavesFormularioBorrador.Post, null);
        var restanteVencido = await repositorio.ObtenerAsync(usuarioA, ClavesFormularioBorrador.Evento, null);
        var restanteB = await repositorio.ObtenerAsync(usuarioB, ClavesFormularioBorrador.Post, null);

        descartado.Should().BeTrue();
        purgados.Should().Be(1);
        restanteA.Should().BeNull();
        restanteVencido.Should().BeNull();
        restanteB.Should().NotBeNull();
    }

    [Fact]
    [Hu("HU-071", "E6")]
    public async Task CheckDeBaseDeDatosRechazaContenidoMayorAUnMegabyte()
    {
        var nombreBd = await bd.CrearBaseAsync();
        var (usuarioA, _) = await InsertarDosEditoresAsync(bd, nombreBd);

        await using var contexto = CrearContextoApp(bd.CadenaApp(nombreBd));
        var repositorio = new RepositorioBorradores(contexto);
        var payloadGrande = "{\"texto\":\"" + new string('x', ConstantesBorradores.TamanoMaximoBytes + 64) + "\"}";

        var error = await Assert.ThrowsAsync<PostgresException>(() => repositorio.GuardarAsync(new Borrador
        {
            UsuarioId = usuarioA,
            ClaveFormulario = ClavesFormularioBorrador.Post,
            Contenido = payloadGrande,
            ActualizadoUtc = Ahora,
            ExpiraUtc = Ahora.AddDays(30)
        }));

        error.SqlState.Should().Be(ViolacionCheck);
    }
}
