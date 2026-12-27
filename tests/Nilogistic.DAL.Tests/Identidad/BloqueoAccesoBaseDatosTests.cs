using System.Net;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Nilogistic.DAL.Contexto;
using Nilogistic.DAL.Interceptores;
using Nilogistic.DAL.Repositorios.Identidad;
using Nilogistic.DAL.Tests.Infraestructura;
using Nilogistic.Entity.Auditoria;
using Nilogistic.Entity.Identidad;
using Nilogistic.Utility.Contratos;
using Nilogistic.Utility.Seguridad;
using Npgsql;

namespace Nilogistic.DAL.Tests.Identidad;

[Collection(ColeccionPostgres.Nombre)]
public class BloqueoAccesoBaseDatosTests(PostgresFixture bd)
{
    private static readonly DateTime Ahora = new(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
    private const string Grupo = "203.0.113.42/32";

    private sealed class RelojFalso : IRelojUtc
    {
        public DateTime AhoraUtc { get; set; } = Ahora;
    }

    private sealed class ContextoFalso : IContextoAuditoria
    {
        public Guid? UsuarioId => null;
        public string? Rol => null;
        public IPAddress? Ip => IPAddress.Parse("203.0.113.42");
        public string? UserAgent => "prueba-hu018/1.0";
        public string? CorrelacionId => "corr-hu018";
    }

    private static NilogisticDbContext CrearContexto(string cadena)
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

    private static Usuario UsuarioNuevo() => new()
    {
        Id = Guid.NewGuid(),
        Correo = "cliente@prueba.nilogistic.com",
        CorreoNormalizado = "CLIENTE@PRUEBA.NILOGISTIC.COM",
        HashContrasena = "hash-de-prueba",
        SelloSeguridad = Guid.NewGuid().ToString("N"),
        SelloConcurrencia = Guid.NewGuid().ToString("N"),
        CuentaActivadaUtc = Ahora.AddDays(-1),
        TipoCuenta = NombresRol.Profesional,
        Activo = true,
        FechaCreacionUtc = Ahora,
        FechaActualizacionUtc = Ahora
    };

    private static RegistroAuditoria Asiento(string accion, Guid? usuarioId = null) => new()
    {
        OcurrioUtc = Ahora,
        Tipo = "seguridad",
        UsuarioId = usuarioId,
        Accion = accion,
        Entidad = "identidad.usuarios",
        EntidadId = usuarioId?.ToString() ?? Grupo,
        Detalle = "{}",
        Ip = IPAddress.Parse("203.0.113.42"),
        CorrelacionId = "corr-hu018"
    };

    [Fact]
    [Hu("HU-018", "E1")]
    public async Task La_migracion_deja_limite_ip_y_la_columna_de_ventana_con_rls_y_sin_delete()
    {
        var nombre = await bd.CrearBaseAsync();
        var admin = bd.CadenaAdmin(nombre);

        (await bd.EscalarAsync<bool>(admin,
            "select relrowsecurity from pg_class where oid = 'identidad.limite_ip'::regclass")).Should().BeTrue();
        (await bd.EscalarAsync<bool>(admin,
            "select exists (select 1 from information_schema.columns where table_schema='identidad' and table_name='usuarios' and column_name='intentos_ventana_inicio_utc')")).Should().BeTrue();
        (await bd.EscalarAsync<long>(admin,
            "select count(*) from pg_policies where schemaname='identidad' and tablename='limite_ip'")).Should().Be(3);
        (await bd.EscalarAsync<bool>(admin,
            "select has_table_privilege('nilogistic_app', 'identidad.limite_ip', 'DELETE')")).Should().BeFalse();

        var archivo = Path.Combine(
            RaizRepositorio.Encontrar(), "supabase", "migrations",
            "20261126120000_identidad_limite_ip_y_ventana_cuenta.sql");
        await PostgresFixture.AplicarSqlAsync(admin, await File.ReadAllTextAsync(archivo));

        (await bd.EscalarAsync<long>(admin, "select count(*) from identidad.limite_ip")).Should().Be(0);
    }

    [Fact]
    [Hu("HU-018", "E3")]
    public async Task El_contador_de_ip_es_atomico_y_reinicia_la_ventana_vencida()
    {
        var nombre = await bd.CrearBaseAsync();
        var cadena = bd.CadenaApp(nombre);
        await using var contexto = CrearContexto(cadena);
        var repositorio = new RepositorioLimiteIp(contexto);

        var primero = await repositorio.RegistrarFalloAsync(Grupo, Ahora, TimeSpan.FromMinutes(15));
        primero.Fallidos.Should().Be(1);
        var segundo = await repositorio.RegistrarFalloAsync(Grupo, Ahora.AddMinutes(1), TimeSpan.FromMinutes(15));
        segundo.Fallidos.Should().Be(2);

        var simultaneos = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            Task.Run(async () =>
            {
                await using var ctx = CrearContexto(cadena);
                return await new RepositorioLimiteIp(ctx)
                    .RegistrarFalloAsync(Grupo, Ahora.AddMinutes(2), TimeSpan.FromMinutes(15));
            })));
        simultaneos.Select(f => f.Fallidos).Should().BeEquivalentTo(Enumerable.Range(3, 8));

        var vencido = await repositorio.RegistrarFalloAsync(Grupo, Ahora.AddMinutes(30), TimeSpan.FromMinutes(15));
        vencido.Fallidos.Should().Be(1);
        vencido.VentanaInicioUtc.Should().Be(Ahora.AddMinutes(30));
    }

    [Fact]
    [Hu("HU-018", "E3")]
    public async Task Aplicar_estado_no_extiende_un_bloqueo_vigente()
    {
        var nombre = await bd.CrearBaseAsync();
        var cadena = bd.CadenaApp(nombre);
        await using var contexto = CrearContexto(cadena);
        var repositorio = new RepositorioLimiteIp(contexto);

        await repositorio.RegistrarFalloAsync(Grupo, Ahora, TimeSpan.FromMinutes(15));
        var primero = await repositorio.AplicarEstadoAsync(
            Grupo, Ahora, true, Ahora.AddMinutes(15), true);
        primero.Should().BeTrue();

        var segundo = await repositorio.AplicarEstadoAsync(
            Grupo, Ahora.AddMinutes(5), true, Ahora.AddMinutes(20), true);
        segundo.Should().BeFalse();

        (await repositorio.ConsultarAsync(Grupo))!.BloqueoHastaUtc.Should().Be(Ahora.AddMinutes(15));
    }

    [Fact]
    [Hu("HU-018", "E6")]
    public async Task El_incremento_de_fallos_y_el_bloqueo_son_atomicos_y_se_auditan()
    {
        var nombre = await bd.CrearBaseAsync();
        var cadena = bd.CadenaApp(nombre);
        var usuario = UsuarioNuevo();
        await using (var contexto = CrearContexto(cadena))
        {
            await contexto.Usuarios.AddAsync(usuario);
            await contexto.SaveChangesAsync();
        }

        var simultaneos = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            Task.Run(async () =>
            {
                await using var ctx = CrearContexto(cadena);
                return await new RepositorioUsuarios(ctx)
                    .IncrementarIntentoFallidoAsync(usuario.Id, Ahora, TimeSpan.FromMinutes(15));
            })));
        simultaneos.Count(u => u is not null).Should().Be(5);

        await using (var contexto = CrearContexto(cadena))
        {
            var repositorio = new RepositorioUsuarios(contexto);
            var fin = Ahora.AddMinutes(15);
            (await repositorio.FijarBloqueoAsync(usuario.Id, Ahora, fin, Asiento("cuenta_bloqueada", usuario.Id)))
                .Should().BeTrue();
            var leido = await repositorio.ObtenerAsync(usuario.Id);
            leido!.BloqueoFinUtc.Should().Be(fin);
            leido.IntentosFallidos.Should().Be(5);
            leido.IntentosVentanaInicioUtc.Should().Be(Ahora);

            (await repositorio.RegistrarUltimoAccesoAsync(usuario.Id, Ahora.AddMinutes(10), Asiento("login_exitoso", usuario.Id)))
                .Should().BeTrue();
            contexto.ChangeTracker.Clear();
            var reiniciado = await repositorio.ObtenerAsync(usuario.Id);
            reiniciado!.IntentosFallidos.Should().Be(0);
            reiniciado.IntentosVentanaInicioUtc.Should().BeNull();
            reiniciado.BloqueoFinUtc.Should().Be(fin, "el bloqueo vigente solo lo levanta el desbloqueo manual");

            (await repositorio.DesbloquearAsync(usuario.Id, Ahora.AddMinutes(11), Asiento("cuenta_desbloqueada", usuario.Id)))
                .Should().BeTrue();
            contexto.ChangeTracker.Clear();
            (await repositorio.ObtenerAsync(usuario.Id))!.BloqueoFinUtc.Should().BeNull();
        }

        await using var conexion = new NpgsqlConnection(bd.CadenaAdmin(nombre));
        await conexion.OpenAsync();
        await using var comando = new NpgsqlCommand(
            "select count(*) from auditoria.registros where accion in ('cuenta_bloqueada','cuenta_desbloqueada','login_exitoso')",
            conexion);
        Convert.ToInt64(await comando.ExecuteScalarAsync()).Should().Be(3);
    }
}
