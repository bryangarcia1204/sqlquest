// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace SQLQuest.Services.Sandbox;

/// <summary>Estado de un servicio del entorno virtual.</summary>
public enum EstadoServicio
{
    Desconocido,
    Iniciando,
    Listo,
    Detenido,
    Emulado,
    NoDisponible
}

/// <summary>Un servidor de base de datos del laboratorio (contenedor Docker aislado).</summary>
public sealed class ServicioSandbox
{
    public required string Clave { get; init; }          // postgres | mysql | redis
    public required string Nombre { get; init; }         // "PostgreSQL 16"
    public required string Contenedor { get; init; }     // sqlquest-pg
    public required string Imagen { get; init; }
    public required int PuertoHost { get; init; }
    public required int PuertoInterno { get; init; }
    public required string[] Entorno { get; init; }
    public string[] ArgumentosExtra { get; init; } = Array.Empty<string>();
    public EstadoServicio Estado { get; set; } = EstadoServicio.Desconocido;
    public string Detalle { get; set; } = "";
}

/// <summary>Evento de progreso para la pantalla de carga.</summary>
public sealed record ProgresoSandbox(string Mensaje, string Clase, double Porcentaje);

/// <summary>
/// Gestiona el ENTORNO VIRTUAL del juego. Si Docker (o Podman con alias docker) está
/// disponible, levanta contenedores aislados para PostgreSQL, MySQL y Redis:
///  - solo escuchan en 127.0.0.1 (nada se expone a la red),
///  - no montan carpetas del PC (nada del juego escapa a tu equipo),
///  - tienen límite de memoria y CPU.
/// Sin Docker, el juego usa su SANDBOX PROPIO: SQLite en archivos de la carpeta del juego,
/// emulador Redis en memoria e intérprete Nexo con sistema de archivos virtual.
/// </summary>
public static class SandboxManager
{
    public const string Usuario = "sqlquest";
    /// <summary>
    /// Contraseña de los servidores de ESTA instalación (la elige el jugador al instalar; las anteriores a la 6.5
    /// conservan «sqlquest»). La fija <see cref="CredencialesServidores.Cargar"/> al arrancar.
    /// </summary>
    public static string Clave { get; internal set; } = CredencialesServidores.ClaveHeredada;

    /// <summary>Marca de <see cref="ServicioSandbox.Entorno"/> que se cambia por la clave al crear el contenedor.</summary>
    internal const string MarcaClave = "@@CLAVE@@";

    /// <summary>
    /// Rol SIN privilegios de superusuario (NOSUPERUSER, NOBYPASSRLS) para las misiones que enseñan
    /// permisos y seguridad por filas: un superusuario se salta las políticas RLS.
    /// </summary>
    public const string UsuarioApp = "sqlquest_app";

    /// <summary>
    /// Usuario con el que se conectan los programas Nexo (DB_URL del .env). Sin superusuario: con el de
    /// administración, un script podía ejecutar comandos en el equipo (<c>COPY … TO PROGRAM</c>), leer
    /// archivos (<c>pg_read_file</c>) o escribirlos (<c>INTO OUTFILE</c>) con los servidores incluidos.
    /// Solo es dueño de lo que hay dentro de las bases nexo_m*; las crea y las borra el juego.
    /// </summary>
    public const string UsuarioNexo = "sqlquest_nexo";
    public const string BaseLab = "sqlquest_lab";
    public const string Host = "127.0.0.1";

    public static readonly ServicioSandbox Postgres = new()
    {
        Clave = "postgres", Nombre = "PostgreSQL 16", Contenedor = "sqlquest-pg",
        Imagen = "docker.io/library/postgres:16-alpine", PuertoHost = Puerto("SQLQUEST_PUERTO_PG", 55432), PuertoInterno = 5432,
        Entorno = new[] { $"POSTGRES_USER={Usuario}", $"POSTGRES_PASSWORD={MarcaClave}", $"POSTGRES_DB={BaseLab}" }
    };

    public static readonly ServicioSandbox MySql = new()
    {
        Clave = "mysql", Nombre = "MySQL 8.4", Contenedor = "sqlquest-mysql",
        Imagen = "docker.io/library/mysql:8.4", PuertoHost = Puerto("SQLQUEST_PUERTO_MYSQL", 53306), PuertoInterno = 3306,
        Entorno = new[] { $"MYSQL_ROOT_PASSWORD={MarcaClave}", $"MYSQL_DATABASE={BaseLab}", $"MYSQL_USER={Usuario}", $"MYSQL_PASSWORD={MarcaClave}" },
        ArgumentosExtra = new[] { "--log-bin-trust-function-creators=1" }
    };

    public static readonly ServicioSandbox Redis = new()
    {
        Clave = "redis", Nombre = "Redis 7", Contenedor = "sqlquest-redis",
        Imagen = "docker.io/library/redis:7-alpine", PuertoHost = Puerto("SQLQUEST_PUERTO_REDIS", 56379), PuertoInterno = 6379,
        Entorno = Array.Empty<string>()
    };

    public static IReadOnlyList<ServicioSandbox> Servicios { get; } = new[] { Postgres, MySql, Redis };

    /// <summary>Puerto del servidor (variable de entorno solo para pruebas: dos copias del juego a la vez).</summary>
    private static int Puerto(string variable, int defecto) =>
        int.TryParse(Environment.GetEnvironmentVariable(variable), out var p) && p is > 1024 and < 65536 ? p : defecto;

    /// <summary>True si se detectó Docker/Podman y responde.</summary>
    public static bool DockerDisponible { get; private set; }

    /// <summary>Versión informada por el cliente docker.</summary>
    public static string VersionDocker { get; private set; } = "";

    /// <summary>El jugador puede forzar el sandbox propio aunque haya Docker.</summary>
    public static bool ForzarSandboxPropio { get; set; }

    public static bool UsaDocker => DockerDisponible && !ForzarSandboxPropio;

    /// <summary>Sin Docker: se usan los servidores portables que vienen dentro del paquete del juego.</summary>
    public static bool UsaIncluidos { get; private set; }

    /// <summary>Hay servidores reales (contenedores o incluidos): copias, restauraciones, docker stop/start…</summary>
    public static bool ServidoresReales => UsaDocker || UsaIncluidos;

    /// <summary>Texto corto del modo para las pantallas.</summary>
    public static string NombreModo => UsaDocker ? "contenedores Docker" : UsaIncluidos ? "servidores incluidos en el juego" : "sandbox propio";

    public static event Action? Cambio;

    // ------------------------------------------------------------------
    //  Cadenas de conexión
    // ------------------------------------------------------------------

    public static string? ConexionPostgres(string? usuario = null, string? clave = null, string baseDatos = BaseLab) =>
        Postgres.Estado == EstadoServicio.Listo
            ? $"Host={Host};Port={Postgres.PuertoHost};Username={usuario ?? Usuario};Password={clave ?? Clave};Database={baseDatos};Timeout=5;Include Error Detail=true"
            : null;

    public static string? ConexionMySql(string? usuario = null, string? clave = null, string baseDatos = BaseLab) =>
        MySql.Estado == EstadoServicio.Listo
            ? $"Server={Host};Port={MySql.PuertoHost};User ID={usuario ?? "root"};Password={clave ?? Clave};Database={baseDatos};AllowUserVariables=true;ConvertZeroDateTime=true;AllowPublicKeyRetrieval=true;SslMode=None;ConnectionTimeout=5"
            : null;

    public static bool RedisReal => Redis.Estado == EstadoServicio.Listo;

    // ------------------------------------------------------------------
    //  Arranque
    // ------------------------------------------------------------------

    /// <summary>
    /// Prepara el entorno: detecta Docker, crea o arranca los contenedores y espera a que
    /// acepten conexiones. Nunca lanza excepciones: si algo falla, el servicio queda
    /// en modo emulado/no disponible y el juego sigue.
    /// </summary>
    public static async Task PrepararAsync(IProgress<ProgresoSandbox> progreso, CancellationToken ct = default)
    {
        void P(string m, string c, double p) => progreso.Report(new ProgresoSandbox(m, c, p));

        P("Inicializando núcleo de SQLQuest…", "info", 4);
        await Task.Delay(250, ct);
        P("Montando sandbox local: carpeta de bases SQLite y sistema de archivos virtual Nexo.", "exito", 10);

        P("Buscando Docker en el sistema…", "info", 14);
        // Al abrir el juego desde el escritorio no se heredan las variables de la terminal (p. ej. DOCKER_HOST
        // apuntando a Podman) y el cliente docker puede quedarse en un contexto parado (Docker Desktop).
        // Se prueban el entorno heredado y los sockets habituales hasta encontrar uno que responda.
        UsaIncluidos = false;
        var (encontrado, salida, motivo) = await DetectarMotorContenedoresAsync(P, ct);
        if ((!encontrado || ForzarSandboxPropio) && ServidoresIncluidos.HayAlguno)
        {
            DockerDisponible = encontrado;
            if (encontrado) VersionDocker = salida.Trim();
            await PrepararIncluidosAsync(P, encontrado ? "Se usarán los servidores incluidos (elegido en ⚙ Entorno)." : "No hace falta Docker: este paquete trae sus propios servidores.", ct);
            return;
        }
        if (!encontrado)
        {
            DockerDisponible = false;
            MarcarEmulado(motivo);
            P(motivo, "error", 60);
            P("Se usará el SANDBOX PROPIO del juego (SQLite + emulador Redis). Para PostgreSQL y MySQL reales arranca Docker o Podman y pulsa «Re-detectar» en ⚙ Entorno.", "pista", 95);
            Cambio?.Invoke();
            P("Entorno listo (modo sandbox propio).", "exito", 100);
            return;
        }

        DockerDisponible = true;
        VersionDocker = salida.Trim() + (_dockerHost is null ? "" : $" vía {_dockerHost}");
        P($"Docker {VersionDocker} detectado. Creando red aislada de laboratorio…", "exito", 20);

        if (ForzarSandboxPropio)
        {
            MarcarEmulado("El jugador eligió el sandbox propio.");
            Cambio?.Invoke();
            P("Sandbox propio forzado desde la configuración.", "pista", 100);
            return;
        }

        var paso = 0;
        foreach (var servicio in Servicios)
        {
            var baseP = 22 + paso * 24;
            await PrepararServicioAsync(servicio, (m, c, f) => P(m, c, baseP + f * 24), ct);
            paso++;
        }

        Cambio?.Invoke();
        var listos = Servicios.Count(s => s.Estado == EstadoServicio.Listo);
        P(listos == Servicios.Count
            ? "Entorno virtual completo: PostgreSQL, MySQL y Redis aislados en contenedores."
            : $"Entorno parcial: {listos}/{Servicios.Count} servidores listos; el resto usa el sandbox propio.",
            listos == Servicios.Count ? "exito" : "pista", 100);
    }

    /// <summary>Arranca PostgreSQL, MySQL y Redis portables del paquete (los que vengan) y espera a que respondan.</summary>
    private static async Task PrepararIncluidosAsync(Action<string, string, double> P, string motivo, CancellationToken ct)
    {
        UsaIncluidos = true;
        P(motivo, "exito", 20);
        P($"Servidores portables en {ServidoresIncluidos.Raiz} · datos en {ServidoresIncluidos.Datos}", "info", 22);
        var paso = 0;
        foreach (var servicio in Servicios)
        {
            var baseP = 24 + paso * 24;
            if (ServidoresIncluidos.Incluye(servicio))
                await PrepararServicioAsync(servicio, (m, c, f) => P(m, c, baseP + f * 24), ct);
            else
            {
                servicio.Estado = servicio.Clave == "redis" ? EstadoServicio.Emulado : EstadoServicio.NoDisponible;
                servicio.Detalle = servicio.Clave == "redis" ? "emulador interno" : "no incluido en este paquete";
                P(servicio.Clave == "redis" ? "Redis: se usa el emulador Redis interno del juego." : $"{servicio.Nombre}: no viene en este paquete.", "info", baseP + 24);
            }
            paso++;
        }
        Cambio?.Invoke();
        var listos = Servicios.Count(s => s.Estado == EstadoServicio.Listo);
        P($"Entorno listo: {listos} servidor(es) incluidos en marcha, solo en 127.0.0.1. Nada se instala en tu equipo.", "exito", 100);
    }

    /// <summary>Arranca (o crea) un contenedor concreto y espera a que acepte conexiones.</summary>
    public static async Task PrepararServicioAsync(ServicioSandbox s, Action<string, string, double> p, CancellationToken ct = default)
    {
        s.Estado = EstadoServicio.Iniciando;
        Cambio?.Invoke();
        if (UsaIncluidos)
        {
            try
            {
                await ServidoresIncluidos.ArrancarAsync(s, p, ct);
                p($"{s.Nombre}: esperando a que el servidor acepte conexiones…", "info", 0.6);
                await EsperarOAdoptarClaveAsync(s, p, ct);
                if (s.Clave == "postgres") await AsegurarRolAppAsync();
                s.Estado = EstadoServicio.Listo;
                s.Detalle = $"{Host}:{s.PuertoHost} (incluido)";
                p($"{s.Nombre} LISTO en {Host}:{s.PuertoHost} (servidor incluido en el juego).", "exito", 1.0);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                s.Estado = s.Clave == "redis" ? EstadoServicio.Emulado : EstadoServicio.NoDisponible;
                s.Detalle = ex.Message;
                p($"{s.Nombre}: no se pudo arrancar ({ex.Message}).", "error", 1.0);
            }
            Cambio?.Invoke();
            return;
        }
        try
        {
            var (_, estado, _) = await DockerAsync(new[] { "inspect", "-f", "{{.State.Running}}", s.Contenedor }, 8000, ct);
            estado = estado.Trim();
            if (estado == "true")
            {
                p($"{s.Nombre}: contenedor {s.Contenedor} ya estaba en marcha.", "info", 0.3);
            }
            else if (estado == "false")
            {
                p($"{s.Nombre}: arrancando contenedor existente {s.Contenedor}…", "info", 0.2);
                await DockerAsync(new[] { "start", s.Contenedor }, 30000, ct);
            }
            else
            {
                p($"{s.Nombre}: comprobando imagen {s.Imagen}…", "info", 0.1);
                var (codImg, _, _) = await DockerAsync(new[] { "image", "inspect", s.Imagen }, 8000, ct);
                if (codImg != 0)
                {
                    p($"{s.Nombre}: descargando imagen (solo la primera vez, puede tardar)…", "pista", 0.15);
                    var (codPull, _, errPull) = await DockerAsync(new[] { "pull", s.Imagen }, 600000, ct);
                    if (codPull != 0) throw new InvalidOperationException("no se pudo descargar la imagen: " + Primera(errPull));
                }
                p($"{s.Nombre}: creando contenedor aislado (solo 127.0.0.1, sin carpetas del PC, 512 MB)…", "info", 0.3);
                var args = new List<string>
                {
                    "run", "-d", "--name", s.Contenedor,
                    "--label", "sqlquest=1",
                    "-p", $"{Host}:{s.PuertoHost}:{s.PuertoInterno}",
                    "--memory", "512m", "--cpus", "1.0",
                    "--security-opt", "no-new-privileges"
                };
                // la clave se pone aquí y no al definir el servicio: se elige en el primer arranque
                foreach (var e in s.Entorno) { args.Add("-e"); args.Add(e.Replace(MarcaClave, Clave)); }
                args.Add(s.Imagen);
                args.AddRange(s.ArgumentosExtra);
                var (codRun, _, errRun) = await DockerAsync(args.ToArray(), 60000, ct);
                if (codRun != 0) throw new InvalidOperationException(Primera(errRun));
            }

            p($"{s.Nombre}: esperando a que el servidor acepte conexiones…", "info", 0.5);
            await EsperarOAdoptarClaveAsync(s, p, ct);
            if (s.Clave == "postgres") await AsegurarRolAppAsync();
            s.Estado = EstadoServicio.Listo;
            s.Detalle = $"{Host}:{s.PuertoHost}";
            p($"{s.Nombre} LISTO en {Host}:{s.PuertoHost} (contenedor {s.Contenedor}).", "exito", 1.0);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            s.Estado = s.Clave == "redis" ? EstadoServicio.Emulado : EstadoServicio.NoDisponible;
            s.Detalle = ex.Message;
            p($"{s.Nombre}: no disponible ({ex.Message}). {(s.Clave == "redis" ? "Se usará el emulador Redis interno." : "Sus misiones quedarán en espera.")}", "error", 1.0);
        }
        Cambio?.Invoke();
    }

    /// <summary>Crea (si falta) el rol sin privilegios y le da los esquemas bank_m* de partidas anteriores.</summary>
    private static async Task AsegurarRolAppAsync()
    {
        try
        {
            await using var c = new Npgsql.NpgsqlConnection(
                $"Host={Host};Port={Postgres.PuertoHost};Username={Usuario};Password={Clave};Database={BaseLab};Timeout=5;Pooling=false");
            await c.OpenAsync();
            var sql = $$"""
                DO $rol$
                BEGIN
                  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = '{{UsuarioApp}}') THEN
                    CREATE ROLE {{UsuarioApp}} LOGIN PASSWORD '{{Clave}}' NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
                  END IF;
                END $rol$;
                -- si el rol ya existía (contenedor de otra instalación) se queda con la contraseña de esta
                ALTER ROLE {{UsuarioApp}} PASSWORD '{{Clave}}';
                GRANT CONNECT, CREATE, TEMPORARY ON DATABASE {{BaseLab}} TO {{UsuarioApp}};
                DO $esq$
                DECLARE e text;
                BEGIN
                  FOR e IN SELECT nspname FROM pg_namespace WHERE nspname LIKE 'bank\_m%' LOOP
                    EXECUTE format('ALTER SCHEMA %I OWNER TO {{UsuarioApp}}', e);
                  END LOOP;
                END $esq$;
                """;
            await using var cmd = new Npgsql.NpgsqlCommand(sql, c);
            await cmd.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("No se pudo preparar el rol " + UsuarioApp + ": " + ex.Message);
        }
    }

    /// <summary>
    /// Vacía los pools de conexiones: tras parar o reiniciar un contenedor, las conexiones reutilizadas
    /// están muertas (57P01 / "server closed the connection") y la siguiente misión fallaría al abrir.
    /// </summary>
    public static void LimpiarPools()
    {
        try { Npgsql.NpgsqlConnection.ClearAllPools(); } catch { /* sin pools */ }
        try { MySqlConnector.MySqlConnection.ClearAllPools(); } catch { /* sin pools */ }
    }

    private enum Espera { Listo, NoResponde, ClaveIncorrecta }

    private static async Task<bool> EsperarListoAsync(ServicioSandbox s, CancellationToken ct) => await EsperarAsync(s, ct) == Espera.Listo;

    /// <summary>
    /// Espera a que el servidor responda. Si rechaza la contraseña: con Docker, el contenedor se creó en otra
    /// instalación (o tras borrar la configuración) con otra clave, que solo se aplica al crearlo; se adopta la suya,
    /// que «docker inspect» enseña a quien tenga acceso a Docker. Antes se esperaban 60–120 s y el aviso era un
    /// engañoso «no respondió a tiempo».
    /// </summary>
    private static async Task EsperarOAdoptarClaveAsync(ServicioSandbox s, Action<string, string, double> p, CancellationToken ct)
    {
        var r = await EsperarAsync(s, ct);
        if (r == Espera.ClaveIncorrecta && !UsaIncluidos && await ClaveDelContenedorAsync(s, ct) is { } suya && suya != Clave)
        {
            if (CredencialesServidores.Validar(suya, permitirHeredada: true) is null)
            {
                CredencialesServidores.Adoptar(suya);
                p($"{s.Nombre}: el contenedor {s.Contenedor} se creó con otra contraseña; el juego usa ahora la suya (guardada en servidores.json).", "pista", 0.7);
                r = await EsperarAsync(s, ct);
            }
        }
        switch (r)
        {
            case Espera.NoResponde: throw new TimeoutException("el servidor no respondió a tiempo");
            case Espera.ClaveIncorrecta:
                throw new InvalidOperationException(UsaIncluidos
                    ? "el servidor rechaza la contraseña guardada en servidores.json (sus datos se crearon con otra). En ⚙ Entorno usa «Recrear» para empezarlo de cero"
                    : $"el contenedor {s.Contenedor} rechaza la contraseña del juego (se creó con otra). En ⚙ Entorno usa «Recrear» para crearlo de nuevo");
        }
    }

    /// <summary>Contraseña con la que se creó el contenedor (su variable de entorno), o null.</summary>
    private static async Task<string?> ClaveDelContenedorAsync(ServicioSandbox s, CancellationToken ct)
    {
        var variable = s.Clave == "mysql" ? "MYSQL_ROOT_PASSWORD=" : "POSTGRES_PASSWORD=";
        var (c, salida, _) = await DockerAsync(new[] { "inspect", "-f", "{{range .Config.Env}}{{println .}}{{end}}", s.Contenedor }, 8000, ct);
        if (c != 0) return null;
        return salida.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith(variable, StringComparison.Ordinal))?[variable.Length..];
    }

    /// <summary>El servidor respondió pero no acepta usuario y contraseña (PostgreSQL 28P01/28000, MySQL 1045).</summary>
    private static bool EsClaveIncorrecta(Exception ex) =>
        ex is Npgsql.PostgresException { SqlState: "28P01" or "28000" } ||
        ex is MySqlConnector.MySqlException { ErrorCode: MySqlConnector.MySqlErrorCode.AccessDenied };

    private static async Task<Espera> EsperarAsync(ServicioSandbox s, CancellationToken ct)
    {
        LimpiarPools();
        var limite = DateTime.UtcNow.AddSeconds(s.Clave == "mysql" ? 120 : 60);
        while (DateTime.UtcNow < limite)
        {
            ct.ThrowIfCancellationRequested();
            if (PuertoAbierto(s.PuertoHost))
            {
                try
                {
                    switch (s.Clave)
                    {
                        case "postgres":
                        {
                            await using var c = new Npgsql.NpgsqlConnection(
                                $"Host={Host};Port={s.PuertoHost};Username={Usuario};Password={Clave};Database={BaseLab};Timeout=3;Pooling=false");
                            await c.OpenAsync(ct);
                            // ida y vuelta real: tras un reinicio el servidor acepta TCP pero puede estar en recuperación
                            await using var cmd = new Npgsql.NpgsqlCommand("SELECT 1", c);
                            await cmd.ExecuteScalarAsync(ct);
                            return Espera.Listo;
                        }
                        case "mysql":
                        {
                            await using var c = new MySqlConnector.MySqlConnection(
                                $"Server={Host};Port={s.PuertoHost};User ID=root;Password={Clave};Database={BaseLab};AllowPublicKeyRetrieval=true;SslMode=None;ConnectionTimeout=3;Pooling=false");
                            await c.OpenAsync(ct);
                            await using var cmd = new MySqlConnector.MySqlCommand("SELECT 1", c);
                            await cmd.ExecuteScalarAsync(ct);
                            return Espera.Listo;
                        }
                        default:
                        {
                            using var r = new Redis.RedisRespClient(Host, s.PuertoHost);
                            if (r.Ejecutar("PING") as string == "PONG") return Espera.Listo;
                            break;
                        }
                    }
                }
                catch (Exception ex) when (EsClaveIncorrecta(ex))
                {
                    return Espera.ClaveIncorrecta; // responde, pero con otra clave: esperar no lo arregla
                }
                catch
                {
                    // aún arrancando
                }
            }
            await Task.Delay(1000, ct);
        }
        return Espera.NoResponde;
    }

    private static bool PuertoAbierto(int puerto)
    {
        try
        {
            using var tcp = new TcpClient();
            return tcp.ConnectAsync(Host, puerto).Wait(400) && tcp.Connected;
        }
        catch
        {
            return false;
        }
    }

    private static void MarcarEmulado(string motivo)
    {
        Postgres.Estado = EstadoServicio.NoDisponible; Postgres.Detalle = motivo;
        MySql.Estado = EstadoServicio.NoDisponible; MySql.Detalle = motivo;
        Redis.Estado = EstadoServicio.Emulado; Redis.Detalle = "emulador interno";
    }

    /// <summary>Detiene los contenedores del juego (botón de la configuración).</summary>
    public static async Task DetenerTodoAsync()
    {
        if (UsaIncluidos)
        {
            foreach (var s in Servicios.Where(ServidoresIncluidos.Incluye))
            {
                await ServidoresIncluidos.DetenerAsync(s);
                LimpiarPools();
                s.Estado = s.Clave == "redis" ? EstadoServicio.Emulado : EstadoServicio.Detenido;
            }
            Cambio?.Invoke();
            return;
        }
        foreach (var s in Servicios)
        {
            await DockerAsync(new[] { "stop", "-t", "3", s.Contenedor }, 20000);
            LimpiarPools();
            s.Estado = s.Clave == "redis" ? EstadoServicio.Emulado : EstadoServicio.Detenido;
        }
        Cambio?.Invoke();
    }

    /// <summary>Elimina y recrea un contenedor (reinicio de fábrica del servidor).</summary>
    public static async Task RecrearAsync(ServicioSandbox s, Action<string, string, double> p)
    {
        if (UsaIncluidos)
        {
            await ServidoresIncluidos.DetenerAsync(s);
            LimpiarPools();
            await ServidoresIncluidos.BorrarDatosAsync(s); // si no se puede, lanza y avisa sin haber tocado los datos
            await PrepararServicioAsync(s, p);
            return;
        }
        await DockerAsync(new[] { "rm", "-f", s.Contenedor }, 30000);
        await PrepararServicioAsync(s, p);
    }

    /// <summary>Ejecuta un comando dentro del contenedor (pg_dump, mysqldump...).</summary>
    public static async Task<(int Codigo, string Salida, string Error)> ExecAsync(ServicioSandbox s, params string[] comando)
    {
        if (UsaIncluidos) return await ServidoresIncluidos.ExecAsync(s, comando);
        // Sin -i: los comandos leen sus archivos con redirecciones dentro del contenedor, nunca del juego.
        var args = new List<string> { "exec", s.Contenedor };
        args.AddRange(comando);
        // Con Podman detrás del cliente docker, cada «docker exec» deja una sesión y un proceso conmon vivos
        // hasta reiniciar el contenedor; «podman exec» los limpia al terminar.
        return await UsarPodmanParaExecAsync()
            ? await EjecutarAsync("podman", args.ToArray(), 120000)
            : await DockerAsync(args.ToArray(), 120000);
    }

    private static bool? _podmanExec;

    private static async Task<bool> UsarPodmanParaExecAsync()
    {
        if (_cliente == "podman") return true;
        if (_podmanExec is { } v) return v;
        var (c, salida, _) = await DockerAsync(new[] { "version", "--format", "{{.Server.Os}} {{range .Server.Components}}{{.Name}} {{end}}" }, 20000);
        var esPodman = c == 0 && salida.Contains("Podman", StringComparison.OrdinalIgnoreCase);
        if (esPodman)
        {
            var (cp, _, _) = await EjecutarAsync("podman", new[] { "--version" }, 20000);
            esPodman = cp == 0;
        }
        _podmanExec = esPodman;
        return esPodman;
    }

    /// <summary>Vuelve a comprobar si el servidor responde (tras caídas simuladas).</summary>
    public static async Task<bool> RefrescarAsync(ServicioSandbox s)
    {
        LimpiarPools();
        if (UsaIncluidos)
        {
            if (!ServidoresIncluidos.EnMarcha(s))
            {
                s.Estado = s.Clave == "redis" ? EstadoServicio.Emulado : EstadoServicio.Detenido;
                Cambio?.Invoke();
                return false;
            }
            var vivo = await EsperarListoAsync(s, CancellationToken.None);
            s.Estado = vivo ? EstadoServicio.Listo : EstadoServicio.Detenido;
            Cambio?.Invoke();
            return vivo;
        }
        var (_, estado, _) = await DockerAsync(new[] { "inspect", "-f", "{{.State.Running}}", s.Contenedor }, 8000);
        if (estado.Trim() != "true")
        {
            s.Estado = s.Clave == "redis" ? EstadoServicio.Emulado : EstadoServicio.Detenido;
            Cambio?.Invoke();
            return false;
        }
        var ok = await EsperarListoAsync(s, CancellationToken.None);
        s.Estado = ok ? EstadoServicio.Listo : EstadoServicio.Detenido;
        Cambio?.Invoke();
        return ok;
    }

    /// <summary>start / stop / restart de un servidor del juego, sea contenedor o servidor incluido.</summary>
    public static async Task<(bool Ok, string Error)> ControlarAsync(ServicioSandbox s, string accion)
    {
        if (UsaIncluidos)
        {
            if (!ServidoresIncluidos.Incluye(s)) return (false, $"{s.Nombre} no viene incluido en este paquete");
            try
            {
                if (accion is "stop" or "restart") { await ServidoresIncluidos.DetenerAsync(s); LimpiarPools(); }
                if (accion is "start" or "restart") await ServidoresIncluidos.ArrancarAsync(s, (_, _, _) => { });
                return (true, "");
            }
            catch (Exception ex) { return (false, ex.Message); }
        }
        var (c, _, e) = await DockerAsync(new[] { accion, s.Contenedor }, 60000);
        return (c == 0, e.Trim());
    }

    /// <summary>Últimas líneas del registro del servidor.</summary>
    public static async Task<string> RegistroAsync(ServicioSandbox s)
    {
        if (UsaIncluidos) return ServidoresIncluidos.Registro(s);
        var (_, o, e) = await DockerAsync(new[] { "logs", "--tail", "25", s.Contenedor }, 30000);
        return (o + e).TrimEnd();
    }

    /// <summary>Tabla «docker ps» de los servidores del juego.</summary>
    public static async Task<string> ListadoAsync()
    {
        if (UsaIncluidos)
            return "NAMES            STATUS                     PORTS\n" + string.Join('\n', Servicios.Select(s =>
                $"{s.Contenedor,-16} {(ServidoresIncluidos.EnMarcha(s) ? "Up (servidor incluido)" : ServidoresIncluidos.Incluye(s) ? "Exited" : "no incluido (emulado)"),-26} {Host}:{s.PuertoHost}"));
        var (_, o, _) = await DockerAsync(new[] { "ps", "-a", "--filter", "label=sqlquest=1", "--format", "table {{.Names}}\t{{.Status}}\t{{.Ports}}" }, 10000);
        return o.TrimEnd();
    }

    /// <summary>Ejecuta el cliente docker. Nunca lanza: devuelve código -1 si no existe.</summary>
    public static Task<(int Codigo, string Salida, string Error)> DockerAsync(string[] args, int timeoutMs, CancellationToken ct = default)
        => EjecutarAsync(_cliente, args, timeoutMs, ct);

    /// <summary>Cliente de contenedores detectado: "docker" o, si no existe, "podman".</summary>
    private static string _cliente = "docker";

    /// <summary>DOCKER_HOST que funcionó, si hubo que fijarlo (null = el del entorno).</summary>
    private static string? _dockerHost;

    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "getuid")]
    private static extern uint GetUid();

    private static IEnumerable<string> SocketsCandidatos()
    {
        var vistos = new HashSet<string>();
        var runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        if (string.IsNullOrEmpty(runtime) && OperatingSystem.IsLinux())
        {
            try { runtime = $"/run/user/{GetUid()}"; } catch { runtime = null; }
        }
        var casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var rutas = new List<string?>
        {
            runtime is null ? null : Path.Combine(runtime, "podman", "podman.sock"),
            "/var/run/docker.sock",
            "/run/podman/podman.sock",
            runtime is null ? null : Path.Combine(runtime, "docker.sock"),
            Path.Combine(casa, ".docker", "desktop", "docker.sock"),
            Path.Combine(casa, ".docker", "run", "docker.sock"),
        };
        foreach (var r in rutas)
            if (r is not null && File.Exists(r) && vistos.Add(r))
                yield return "unix://" + r;
    }

    /// <summary>Encuentra un cliente + endpoint de contenedores que responda. Nunca lanza.</summary>
    private static async Task<(bool Ok, string Version, string Motivo)> DetectarMotorContenedoresAsync(Action<string, string, double> p, CancellationToken ct)
    {
        _dockerHost = null;
        _cliente = "docker";
        _podmanExec = null;
        // «--version» solo mira el cliente; «docker version» falla si el demonio no responde aunque docker exista.
        var (cv, version, errV) = await DockerAsync(new[] { "--version" }, 45000, ct);
        version = version.Replace("Docker version", "", StringComparison.OrdinalIgnoreCase).Split(',')[0].Trim();
        if (cv != 0)
        {
            // ¿no hay cliente docker pero sí podman?
            var (cp, vp, _) = await EjecutarAsync("podman", new[] { "--version" }, 45000, ct);
            if (cp != 0)
                return (false, "", "Docker no está instalado (ni Podman): " + Primera(errV));
            _cliente = "podman";
            version = vp.Trim();
            p("Cliente docker no encontrado; se usará podman directamente.", "info", 15);
        }

        // 1) tal como lo dejó el entorno del escritorio
        var (c1, _, e1) = await DockerAsync(new[] { "ps", "-q" }, 45000, ct);
        if (c1 == 0) return (true, version, "");
        var primerError = Primera(e1);
        if (_cliente == "podman")
            return (false, "", "Podman está instalado pero no responde: " + primerError);

        // 2) sockets conocidos (Podman sin root, Docker del sistema, Docker Desktop…)
        foreach (var socket in SocketsCandidatos())
        {
            ct.ThrowIfCancellationRequested();
            p($"El contexto por defecto no responde; probando {socket}…", "info", 16);
            _dockerHost = socket;
            var (c2, _, _) = await DockerAsync(new[] { "ps", "-q" }, 20000, ct);
            if (c2 == 0)
            {
                p($"Motor de contenedores encontrado en {socket}.", "exito", 18);
                return (true, version, "");
            }
        }
        _dockerHost = null;

        // 3) último recurso: podman directo
        var (c3, vp3, _) = await EjecutarAsync("podman", new[] { "ps", "-q" }, 30000, ct);
        if (c3 == 0)
        {
            _cliente = "podman";
            p("El demonio de Docker no responde, pero Podman sí: se usará podman directamente.", "exito", 18);
            return (true, version, "");
        }
        return (false, "", "Docker está instalado pero el servicio no responde (" + primerError + "). ¿Está arrancado? (systemctl start docker / systemctl --user start podman.socket)");
    }

    private static async Task<(int Codigo, string Salida, string Error)> EjecutarAsync(string programa, string[] args, int timeoutMs, CancellationToken ct = default)
    {
        try
        {
            var psi = new ProcessStartInfo(programa)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (var a in args) psi.ArgumentList.Add(a);
            if (programa == "docker" && _dockerHost is not null) psi.Environment["DOCKER_HOST"] = _dockerHost;
            using var proc = Process.Start(psi);
            if (proc is null) return (-1, "", "no se pudo iniciar " + programa);
            proc.StandardInput.Close(); // nunca esperar entrada: evita bloqueos silenciosos
            var salida = proc.StandardOutput.ReadToEndAsync(ct);
            var error = proc.StandardError.ReadToEndAsync(ct);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeoutMs);
            try
            {
                await proc.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                try { proc.Kill(true); } catch { /* ya terminó */ }
                ct.ThrowIfCancellationRequested();
                return (-2, "", "tiempo de espera agotado");
            }
            return (proc.ExitCode, await salida, await error);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return (-1, "", ex.Message);
        }
    }

    private static string Primera(string texto) =>
        texto.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "error desconocido";
}
