// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SQLQuest.Models;
using SQLQuest.Services.Redis;
using SQLQuest.Services.Sandbox;

namespace SQLQuest.Services;

/// <summary>
/// Terminal del juego. Simula una shell de administrador con los clientes reales:
/// <c>psql</c>, <c>mysql</c>, <c>redis-cli</c>, <c>pg_dump</c>, <c>mysqldump</c> y un <c>docker</c>
/// restringido a los contenedores del juego. En las misiones con conexión manual el jugador
/// debe abrir la sesión escribiendo el comando de conexión y la contraseña, como en un servidor real.
/// Una vez conectada, cada línea se interpreta como SQL (acumulando hasta ';') o como comando Redis.
/// </summary>
public sealed class ConsolaJuego : IDisposable
{
    private readonly Mission _mision;
    private readonly string _dialecto;
    private readonly string? _rutaSqlite;
    private readonly StringBuilder _buffer = new();
    private IMotorSql? _motor;
    private Func<string?, IMotorSql>? _pendienteClave;
    private string _descripcionSesion = "";

    public const string DirBackupsContenedor = "/tmp/backups";

    /// <summary>Se lanza cuando cambia el motor (conexión abierta/cerrada).</summary>
    public event Action? MotorCambiado;

    public ConsolaJuego(Mission mision, string? rutaSqlite)
    {
        _mision = mision;
        _dialecto = Dialectos.Normalizar(mision.Motor);
        _rutaSqlite = rutaSqlite;
    }

    public IMotorSql? Motor => _motor;
    public bool Conectado => _motor is not null;
    public bool EsperandoClave => _pendienteClave is not null;
    public string Dialecto => _dialecto;

    /// <summary>Prompt al estilo del cliente real.</summary>
    public string Prompt => EsperandoClave
        ? "Password:"
        : _motor is null
            ? "jugador@bancomax:~$"
            : _dialecto switch
            {
                Dialectos.Postgres => $"{SandboxManager.BaseLab}{(_buffer.Length > 0 ? "-#" : "=#")}",
                Dialectos.MySql => _buffer.Length > 0 ? "    ->" : "mysql>",
                Dialectos.Redis => _motor is MotorRedis r ? $"127.0.0.1:{(r.EsEmulado ? 6379 : SandboxManager.Redis.PuertoHost)}[1]>" : "redis>",
                _ => _buffer.Length > 0 ? "   ...>" : "sqlite>"
            };

    /// <summary>Comando de conexión que se enseña al jugador.</summary>
    public string ComandoConexionSugerido => _dialecto switch
    {
        Dialectos.Postgres => $"psql -h {SandboxManager.Host} -p {SandboxManager.Postgres.PuertoHost} -U {SandboxManager.Usuario} -d {SandboxManager.BaseLab}",
        Dialectos.MySql => $"mysql -h {SandboxManager.Host} -P {SandboxManager.MySql.PuertoHost} -u root -p {SandboxManager.BaseLab}",
        Dialectos.Redis => SandboxManager.RedisReal ? $"redis-cli -h {SandboxManager.Host} -p {SandboxManager.Redis.PuertoHost} -n 1" : "redis-cli -n 1",
        _ => "sqlite3 bancomax.db"
    };

    /// <summary>Abre la conexión automáticamente (misiones sin conexión manual o tras la 3ª).</summary>
    public void ConectarAutomatico()
    {
        CambiarMotor(MotorFactory.Crear(_mision, _rutaSqlite));
        AplicarSesion();
        _descripcionSesion = "conexión automática";
    }

    /// <summary>Asigna un motor ya abierto (el juego lo prepara con el setup de la misión).</summary>
    public void AsignarMotor(IMotorSql motor)
    {
        CambiarMotor(motor);
    }

    private void CambiarMotor(IMotorSql? motor)
    {
        if (!ReferenceEquals(_motor, motor)) _motor?.Dispose();
        _motor = motor;
        _buffer.Clear();
        MotorCambiado?.Invoke();
    }

    public void Desconectar() => CambiarMotor(null);

    /// <summary>Re-aplica las sentencias de sesión del setup (search_path / USE) tras conectar a mano.</summary>
    private void AplicarSesion()
    {
        if (_motor is null) return;
        foreach (var s in SqlScriptSplitter.Split(_mision.SetupSql, _dialecto == Dialectos.MySql))
        {
            var t = s.Trim();
            if (Regex.IsMatch(t, @"^(SET\s+search_path|USE\s+)", RegexOptions.IgnoreCase))
            {
                try { _motor.EjecutarSetup(t); } catch { /* sin efecto */ }
            }
        }
    }

    // ==================================================================
    //  Entrada de una línea
    // ==================================================================

    // Texto que se arrastra al copiar una instrucción del juego o una línea de la propia terminal:
    // «Escribe:  mysql …», «$ psql …», «jugador@bancomax:~$ psql …»
    private static readonly Regex PrefijoShell = new(
        @"^\s*(?:(?:escribe|ejecuta|ejemplo|comando|usa)\s*:\s*|jugador@[\w.-]+:[^\s$]*\$\s*|\$\s+)+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    // … y dentro de una sesión: «sqlquest_lab=# SELECT …», «mysql> SELECT …», «127.0.0.1:56379[1]> GET …»
    private static readonly Regex PrefijoSesion = new(
        @"^\s*(?:(?:escribe|ejecuta)\s*:\s*|[\w-]+=[#>]\s+|mysql>\s+|redis>\s+|127\.0\.0\.1:\d+(?:\[\d+\])?>\s+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Quita lo que no es el comando cuando se pega una línea copiada (fuera de una sesión).</summary>
    public static string QuitarPrefijoShell(string linea) => PrefijoShell.Replace(linea ?? "", "", 1);

    /// <summary>Quita el prompt copiado al pegar dentro de una sesión de psql/mysql/redis-cli.</summary>
    public static string QuitarPrefijoSesion(string linea) => PrefijoSesion.Replace(linea ?? "", "", 1);

    /// <summary>Procesa una línea escrita en la terminal.</summary>
    public async Task<ResultadoConsola> EjecutarAsync(string linea)
    {
        var r = new ResultadoConsola();
        linea ??= "";

        if (_pendienteClave is not null)
        {
            var conectar = _pendienteClave;
            _pendienteClave = null;
            try
            {
                CambiarMotor(conectar(linea.Trim()));   // los espacios que se cuelan al copiar no son de la clave
                AplicarSesion();
                r.Lineas.Add(new LineaSalida(Bienvenida(), "exito"));
                r.ConexionAbierta = true;
            }
            catch (Exception ex)
            {
                r.Lineas.Add(new LineaSalida(ErrorConexion(ex), "error"));
            }
            return r;
        }

        if (_motor is null) return await ShellAsync(QuitarPrefijoShell(linea).Trim(), r);
        return await SesionAsync(_buffer.Length == 0 ? QuitarPrefijoSesion(linea) : linea, r);
    }

    // ------------------------------------------------------------------
    //  Modo shell (sin conexión)
    // ------------------------------------------------------------------

    private async Task<ResultadoConsola> ShellAsync(string linea, ResultadoConsola r)
    {
        if (linea.Length == 0) return r;
        r.Lineas.Add(new LineaSalida($"{Prompt} {linea}", "sql"));
        var t = Tokens(linea);
        var cmd = t[0].ToLowerInvariant();

        switch (cmd)
        {
            case "help": case "ayuda": case "?":
                r.Lineas.Add(new LineaSalida(AyudaShell(), "info"));
                return r;
            case "clear": case "cls":
                r.Limpiar = true;
                return r;
            case "psql": case "mysql": case "redis-cli": case "sqlite3":
                if (t.Contains("-f") || linea.Contains('<')) return await RestaurarAsync(cmd, t, linea, r);
                return Conectar(cmd, t, r);
            case "pg_dump": case "pg_dumpall": case "mysqldump":
                return await DumpAsync(cmd, t, linea, r);
            case "pg_restore":
                return await RestaurarAsync(cmd, t, linea, r);
            case "docker": case "podman":
                return await DockerAsync(t, r);
            case "ls":
                return await ListarBackupsAsync(r);
            case "cat": case "head":
                return await VerBackupAsync(t, r);
            case "pg_isready":
                await SandboxManager.RefrescarAsync(SandboxManager.Postgres);
                r.Lineas.Add(new LineaSalida(SandboxManager.Postgres.Estado == EstadoServicio.Listo
                    ? $"{SandboxManager.Host}:{SandboxManager.Postgres.PuertoHost} - accepting connections"
                    : $"{SandboxManager.Host}:{SandboxManager.Postgres.PuertoHost} - no response", SandboxManager.Postgres.Estado == EstadoServicio.Listo ? "exito" : "error"));
                return r;
            default:
                // Escribir SQL sin conectar: el error típico de un novato.
                if (Regex.IsMatch(linea, @"^(SELECT|INSERT|UPDATE|DELETE|CREATE|DROP|ALTER|SET|GET|HSET|KEYS)\b", RegexOptions.IgnoreCase))
                {
                    r.Lineas.Add(new LineaSalida($"bash: {t[0]}: orden no encontrada", "error"));
                    r.Lineas.Add(new LineaSalida($"Aún no estás conectado a ningún servidor. Abre la sesión primero, por ejemplo:\n  {ComandoConexionSugerido}", "pista"));
                }
                else r.Lineas.Add(new LineaSalida($"bash: {t[0]}: orden no encontrada (escribe 'ayuda')", "error"));
                return r;
        }
    }

    private static string AyudaShell() => string.Join('\n', new[]
    {
        "Comandos de la terminal del laboratorio:",
        "  psql -h HOST -p PUERTO -U USUARIO -d BASE      conectar a PostgreSQL",
        "  mysql -h HOST -P PUERTO -u USUARIO -p BASE     conectar a MySQL (pide contraseña)",
        "  redis-cli -h HOST -p PUERTO [-n BASE]          conectar a Redis",
        "  pg_dump -U USUARIO -d BASE [-n ESQUEMA] [-t TABLA] [-Fc] -f backups/archivo   copia de seguridad",
        "  psql -U USUARIO -d BASE -f backups/archivo.sql  restaurar un volcado SQL",
        "  pg_restore -U USUARIO -d BASE [--clean] backups/archivo.dump   restaurar formato custom",
        "  mysqldump -u root -p BASE [TABLAS] > backups/archivo.sql   copia de seguridad MySQL",
        "  mysql -u root -p BASE < backups/archivo.sql    restaurar MySQL",
        "  ls backups · cat backups/ARCHIVO               ver tus copias",
        "  docker ps | start | stop | restart | logs sqlquest-pg|sqlquest-mysql|sqlquest-redis",
        "  pg_isready · clear · ayuda"
    });

    private ResultadoConsola Conectar(string cmd, List<string> t, ResultadoConsola r)
    {
        var esperado = cmd switch
        {
            "psql" => Dialectos.Postgres,
            "mysql" => Dialectos.MySql,
            "redis-cli" => Dialectos.Redis,
            _ => Dialectos.Sqlite
        };
        if (esperado != _dialecto)
        {
            r.Lineas.Add(new LineaSalida($"Esta misión trabaja con {Dialectos.Nombre(_dialecto)}, no con {cmd}. Usa: {ComandoConexionSugerido}", "pista"));
            return r;
        }

        string? Opcion(params string[] nombres)
        {
            for (var i = 1; i < t.Count; i++)
            {
                foreach (var n in nombres)
                {
                    if (t[i] == n && i + 1 < t.Count) return t[i + 1];
                    if (n.StartsWith("--") && t[i].StartsWith(n + "=")) return t[i][(n.Length + 1)..];
                    if (!n.StartsWith("--") && n.Length == 2 && t[i].StartsWith(n) && t[i].Length > 2 && n != "-p") return t[i][2..];
                }
            }
            return null;
        }

        var host = Opcion("-h", "--host") ?? "localhost";
        if (host is not ("127.0.0.1" or "localhost"))
        {
            r.Lineas.Add(new LineaSalida($"{cmd}: error: no se pudo resolver/alcanzar el host \"{host}\". El laboratorio solo escucha en 127.0.0.1 (sandbox aislado).", "error"));
            return r;
        }

        switch (esperado)
        {
            case Dialectos.Postgres:
            {
                var puerto = Opcion("-p", "--port") ?? "5432";
                var usuario = Opcion("-U", "--username") ?? Environment.UserName;
                var db = Opcion("-d", "--dbname") ?? t.Skip(1).LastOrDefault(x => !x.StartsWith('-') && t.IndexOf(x) > 0 && !EsValorDeOpcion(t, x)) ?? usuario;
                if (puerto != SandboxManager.Postgres.PuertoHost.ToString())
                {
                    r.Lineas.Add(new LineaSalida($"psql: error: connection to server at \"{host}\", port {puerto} failed: Connection refused\n\tIs the server running on that host and accepting TCP/IP connections?", "error"));
                    r.Lineas.Add(new LineaSalida($"Pista: el contenedor publica PostgreSQL en el puerto {SandboxManager.Postgres.PuertoHost}, no en el {puerto}.", "pista"));
                    return r;
                }
                if (!db.Equals(SandboxManager.BaseLab, StringComparison.Ordinal))
                {
                    r.Lineas.Add(new LineaSalida($"psql: error: connection to server at \"{host}\", port {puerto} failed: FATAL:  database \"{db}\" does not exist", "error"));
                    return r;
                }
                _pendienteClave = clave => MotorFactory.CrearPorDialecto(Dialectos.Postgres, usuario: usuario, clave: clave);
                _descripcionSesion = $"{usuario}@{host}:{puerto}/{db}";
                r.Lineas.Add(new LineaSalida($"Password for user {usuario}:", "info"));
                r.PideClave = true;
                return r;
            }
            case Dialectos.MySql:
            {
                var puerto = Opcion("-P", "--port") ?? "3306";
                var usuario = Opcion("-u", "--user") ?? Environment.UserName;
                var db = Opcion("-D", "--database") ?? t.Skip(1).LastOrDefault(x => !x.StartsWith('-') && !EsValorDeOpcion(t, x));
                if (puerto != SandboxManager.MySql.PuertoHost.ToString())
                {
                    r.Lineas.Add(new LineaSalida($"ERROR 2003 (HY000): Can't connect to MySQL server on '{host}:{puerto}' (111)", "error"));
                    r.Lineas.Add(new LineaSalida($"Pista: el contenedor publica MySQL en el puerto {SandboxManager.MySql.PuertoHost} (opción -P mayúscula).", "pista"));
                    return r;
                }
                if (db is not null && db != SandboxManager.BaseLab)
                {
                    r.Lineas.Add(new LineaSalida($"ERROR 1049 (42000): Unknown database '{db}'", "error"));
                    return r;
                }
                var pideClave = t.Any(x => x == "-p" || x == "--password");
                var claveInline = t.FirstOrDefault(x => x.StartsWith("-p") && x.Length > 2);
                Func<string?, IMotorSql> abrir = clave => MotorFactory.CrearPorDialecto(Dialectos.MySql, usuario: usuario, clave: clave);
                _descripcionSesion = $"{usuario}@{host}:{puerto}/{db ?? SandboxManager.BaseLab}";
                if (claveInline is not null)
                {
                    r.Lineas.Add(new LineaSalida("mysql: [Warning] Using a password on the command line interface can be insecure.", "pista"));
                    try
                    {
                        CambiarMotor(abrir(claveInline[2..]));
                        AplicarSesion();
                        r.Lineas.Add(new LineaSalida(Bienvenida(), "exito"));
                        r.ConexionAbierta = true;
                    }
                    catch (Exception ex) { r.Lineas.Add(new LineaSalida(ErrorConexion(ex), "error")); }
                    return r;
                }
                if (!pideClave)
                {
                    r.Lineas.Add(new LineaSalida($"ERROR 1045 (28000): Access denied for user '{usuario}'@'localhost' (using password: NO)", "error"));
                    r.Lineas.Add(new LineaSalida("Pista: añade -p para que mysql te pida la contraseña.", "pista"));
                    return r;
                }
                _pendienteClave = abrir;
                r.Lineas.Add(new LineaSalida("Enter password:", "info"));
                r.PideClave = true;
                return r;
            }
            case Dialectos.Redis:
            {
                var puerto = Opcion("-p") ?? "6379";
                var puertoValido = SandboxManager.RedisReal ? SandboxManager.Redis.PuertoHost.ToString() : "6379";
                if (puerto != puertoValido)
                {
                    r.Lineas.Add(new LineaSalida($"Could not connect to Redis at {host}:{puerto}: Connection refused", "error"));
                    r.Lineas.Add(new LineaSalida($"Pista: el Redis del laboratorio escucha en el puerto {puertoValido}.", "pista"));
                    return r;
                }
                try
                {
                    CambiarMotor(MotorRedis.CrearPorDefecto(1));
                    _descripcionSesion = $"{host}:{puerto} db=1";
                    r.Lineas.Add(new LineaSalida(Bienvenida(), "exito"));
                    r.ConexionAbierta = true;
                }
                catch (Exception ex) { r.Lineas.Add(new LineaSalida(ErrorConexion(ex), "error")); }
                return r;
            }
            default:
                ConectarAutomatico();
                r.Lineas.Add(new LineaSalida("SQLite version 3 · Enter \".help\" for usage hints.", "exito"));
                r.ConexionAbierta = true;
                return r;
        }
    }

    private static bool EsValorDeOpcion(List<string> t, string x)
    {
        var i = t.IndexOf(x);
        return i > 0 && t[i - 1].StartsWith('-') && t[i - 1].Length == 2 && t[i - 1] != "-p";
    }

    private string Bienvenida() => _dialecto switch
    {
        Dialectos.Postgres => $"psql (16) · conectado como {_descripcionSesion}\nEscribe \\? para ayuda, \\dt para ver tablas, \\q para salir.",
        Dialectos.MySql => $"Welcome to the MySQL monitor.  Server version: 8.4 MySQL Community Server - GPL\nConectado como {_descripcionSesion}. Escribe 'help;' o 'SHOW TABLES;'. 'exit' para salir.",
        Dialectos.Redis => $"Conectado a {(_motor as MotorRedis)?.Descripcion ?? "Redis"} ({_descripcionSesion}). Escribe PING para comprobarlo.",
        _ => "Conectado."
    };

    private static string ErrorConexion(Exception ex)
    {
        var m = ex.InnerException?.Message ?? ex.Message;
        if (m.Contains("password authentication failed", StringComparison.OrdinalIgnoreCase) || m.Contains("28P01"))
            return "psql: error: FATAL:  password authentication failed for user — contraseña o usuario incorrectos.";
        if (m.Contains("Access denied", StringComparison.OrdinalIgnoreCase))
            return "ERROR 1045 (28000): " + m;
        return "Error de conexión: " + m;
    }

    // ------------------------------------------------------------------
    //  Modo sesión (conectado)
    // ------------------------------------------------------------------

    private async Task<ResultadoConsola> SesionAsync(string linea, ResultadoConsola r)
    {
        var limpia = linea.Trim();
        var motor = _motor!;

        if (_buffer.Length == 0)
        {
            if (limpia.Length == 0) return r;
            var baja = limpia.ToLowerInvariant().TrimEnd(';');
            if (baja is "\\q" or "exit" or "quit" or "\\quit" or ".quit")
            {
                r.Lineas.Add(new LineaSalida($"{Prompt} {limpia}", "sql"));
                r.Lineas.Add(new LineaSalida(_dialecto == Dialectos.MySql ? "Bye" : "Sesión cerrada.", "info"));
                if (_mision.ConexionManual) Desconectar();
                return r;
            }
            if (baja is "clear" or "\\! clear") { r.Limpiar = true; return r; }

            if (_dialecto == Dialectos.Redis)
            {
                // foto de las claves para que la cámara de cajas de seguridad represente el comando
                r.Antes = Oficina.Instantanea.Tomar(motor);
                r.SqlEjecutado = limpia;
                var lineas = motor.EjecutarJugador(limpia, out var c);
                r.Lineas.AddRange(lineas);
                r.Consultas.AddRange(c);
                r.SeEjecuto = true;
                return r;
            }

            if (limpia.StartsWith('\\') || (_dialecto == Dialectos.Sqlite && limpia.StartsWith('.')))
            {
                r.Lineas.Add(new LineaSalida($"{Prompt} {limpia}", "sql"));
                var meta = MetaComando(limpia);
                r.Lineas.AddRange(meta.Lineas);
                r.Consultas.AddRange(meta.Consultas);
                return r;
            }
        }

        r.Lineas.Add(new LineaSalida($"{Prompt} {linea}", "sql"));
        // MySQL: «SELECT … \G» termina la sentencia y muestra el resultado en vertical (como \x de psql)
        var vertical = _dialecto == Dialectos.MySql && Regex.IsMatch(linea, @"\\G\s*$");
        _buffer.Append(vertical ? Regex.Replace(linea, @"\\G\s*$", ";") : linea).Append('\n');
        var texto = _buffer.ToString();
        if (!SentenciaCompleta(texto)) return r;

        _buffer.Clear();
        await Task.Yield();
        // foto de las tablas para que la oficina pueda representar lo que hizo esta sentencia
        r.Antes = Oficina.Instantanea.Tomar(motor);
        r.SqlEjecutado = texto;
        var salida = motor.EjecutarJugador(texto, out var consultas);
        if (_expandida || vertical) salida = Expandir(salida, consultas);
        r.Lineas.AddRange(salida.Where(l => l.Clase != "sql"));
        r.Consultas.AddRange(consultas);
        r.SeEjecuto = true;
        if (salida.Any(l => l.Texto.Contains("Conexión con", StringComparison.Ordinal) || l.Texto.Contains("terminating connection", StringComparison.OrdinalIgnoreCase)))
            r.ConexionPerdida = true;
        return r;
    }

    /// <summary>
    /// Cómo reciben la contraseña mysqldump y mysql sin escribirla en la orden: «-pCLAVE» se veía con «ps» (y en
    /// los argumentos de «docker exec») mientras duraba la copia. En el contenedor se toma de su propia variable
    /// MYSQL_ROOT_PASSWORD, que es la clave del juego; los servidores incluidos la pasan por MYSQL_PWD.
    /// </summary>
    private static string ClaveMySql => SandboxManager.UsaIncluidos ? "" : "MYSQL_PWD=\"$MYSQL_ROOT_PASSWORD\" ";

    private bool SentenciaCompleta(string texto)
    {
        if (_dialecto == Dialectos.MySql && Regex.IsMatch(texto, @"^\s*DELIMITER\s+(?!;)", RegexOptions.IgnoreCase | RegexOptions.Multiline))
        {
            // Bloque con DELIMITER propio: termina cuando se vuelve a "DELIMITER ;".
            return Regex.IsMatch(texto, @"^\s*DELIMITER\s+;\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline);
        }
        return SqlScriptSplitter.Completa(texto, _dialecto == Dialectos.MySql);
    }

    /// <summary>\x de psql: vista expandida, una columna por línea (cómodo con tablas anchas).</summary>
    private bool _expandida;

    /// <summary>Cambia cada tabla de resultados por su forma vertical (-[ RECORD n ]- / ****** n. row ******).</summary>
    private List<LineaSalida> Expandir(List<LineaSalida> salida, List<ResultadoConsulta> consultas)
    {
        var res = new List<LineaSalida>();
        var i = 0;
        foreach (var l in salida)
        {
            if (l.Clase != "tabla" || i >= consultas.Count) { res.Add(l); continue; }
            var q = consultas[i++];
            var ancho = q.Columnas.Count == 0 ? 0 : q.Columnas.Max(c => c.Length);
            var sb = new System.Text.StringBuilder();
            for (var f = 0; f < q.Filas.Count && f < MotorSql.MaxFilasMostradas; f++)
            {
                sb.AppendLine(_dialecto == Dialectos.MySql
                    ? $"*************************** {f + 1}. row ***************************"
                    : $"-[ RECORD {f + 1} ]{new string('-', Math.Max(4, ancho - 6))}");
                for (var c = 0; c < q.Columnas.Count; c++)
                    sb.AppendLine(_dialecto == Dialectos.MySql
                        ? $"{q.Columnas[c].PadLeft(ancho)}: {q.Filas[f][c]}"
                        : $"{q.Columnas[c].PadRight(ancho)} | {q.Filas[f][c]}");
            }
            if (q.Filas.Count == 0) sb.Append("(0 rows)");
            res.Add(new LineaSalida(sb.ToString().TrimEnd(), "tabla"));
        }
        return res;
    }

    /// <summary>Metacomandos de psql / sqlite3.</summary>
    private ResultadoConsola MetaComando(string linea)
    {
        var r = new ResultadoConsola();
        var t = Tokens(linea);
        var c = t[0];
        string? sql = null;
        var esquema = _dialecto == Dialectos.Postgres ? "current_schema()" : null;
        switch (c)
        {
            case "\\dt": case ".tables":
                sql = _dialecto == Dialectos.Postgres
                    ? $"SELECT table_schema AS \"Schema\", table_name AS \"Name\", 'table' AS \"Type\" FROM information_schema.tables WHERE table_schema = {esquema} AND table_type='BASE TABLE' ORDER BY 2"
                    : "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite\\_%' ESCAPE '\\' ORDER BY 1";
                break;
            case "\\dv":
                sql = $"SELECT table_name AS \"Name\" FROM information_schema.views WHERE table_schema = {esquema} ORDER BY 1";
                break;
            case "\\di":
                sql = "SELECT indexname AS \"Name\", tablename AS \"Table\", indexdef AS \"Definition\" FROM pg_indexes WHERE schemaname = current_schema() ORDER BY 2, 1";
                break;
            case "\\dn":
                sql = "SELECT nspname AS \"Name\", pg_get_userbyid(nspowner) AS \"Owner\" FROM pg_namespace WHERE nspname NOT LIKE 'pg_%' AND nspname <> 'information_schema' ORDER BY 1";
                break;
            case "\\du":
                sql = "SELECT rolname AS \"Role name\", rolsuper AS super, rolcreaterole AS createrole, rolcanlogin AS login FROM pg_roles WHERE rolname NOT LIKE 'pg_%' ORDER BY 1";
                break;
            case "\\l":
                sql = "SELECT datname AS \"Name\", pg_get_userbyid(datdba) AS \"Owner\", pg_encoding_to_char(encoding) AS \"Encoding\" FROM pg_database ORDER BY 1";
                break;
            case "\\df":
                sql = "SELECT p.proname AS \"Name\", pg_get_function_result(p.oid) AS \"Result\", pg_get_function_arguments(p.oid) AS \"Arguments\" FROM pg_proc p WHERE p.pronamespace = current_schema()::regnamespace ORDER BY 1";
                break;
            case "\\x":
                _expandida = t.Count > 1 ? t[1].Equals("on", StringComparison.OrdinalIgnoreCase) : !_expandida;
                r.Lineas.Add(new LineaSalida(_expandida ? "Expanded display is on." : "Expanded display is off.", "info"));
                return r;
            case "\\c": case "\\connect":
            {
                var bd = t.Count > 1 ? t[1] : SandboxManager.BaseLab;
                if (bd == SandboxManager.BaseLab)
                    r.Lineas.Add(new LineaSalida($"You are now connected to database \"{bd}\" as \"{_descripcionSesion}\".", "info"));
                else
                    r.Lineas.Add(new LineaSalida($"En el juego tu sesión trabaja siempre en «{SandboxManager.BaseLab}» (los esquemas de cada misión están dentro). " +
                        "Para moverte usa SET search_path TO esquema; en un servidor real \\c " + bd + " te cambiaría de base.", "pista"));
                return r;
            }
            case "\\dp" when _dialecto == Dialectos.Postgres:
                sql = "SELECT table_name AS \"Table\", grantee AS \"Grantee\", string_agg(privilege_type, ', ' ORDER BY privilege_type) AS \"Privileges\" " +
                      "FROM information_schema.role_table_grants WHERE table_schema = current_schema()" +
                      (t.Count > 1 ? $" AND table_name = '{t[1].Replace("'", "''")}'" : "") + " GROUP BY 1, 2 ORDER BY 1, 2";
                break;
            case "\\ds" when _dialecto == Dialectos.Postgres:
                sql = "SELECT sequence_name AS \"Name\", data_type AS \"Type\", start_value AS \"Start\", increment AS \"Increment\" FROM information_schema.sequences WHERE sequence_schema = current_schema() ORDER BY 1";
                break;
            case "\\dT" when _dialecto == Dialectos.Postgres:
                sql = "SELECT t.typname AS \"Name\", CASE t.typtype WHEN 'e' THEN 'enum' WHEN 'd' THEN 'domain' ELSE 'composite' END AS \"Kind\", " +
                      "COALESCE((SELECT string_agg(e.enumlabel, ', ' ORDER BY e.enumsortorder) FROM pg_enum e WHERE e.enumtypid = t.oid), format_type(t.typbasetype, t.typtypmod), '') AS \"Values / base\" " +
                      "FROM pg_type t WHERE t.typnamespace = current_schema()::regnamespace AND (t.typtype IN ('e', 'd') OR (t.typtype = 'c' AND (SELECT relkind FROM pg_class WHERE oid = t.typrelid) = 'c')) ORDER BY 1";
                break;
            case "\\dx" when _dialecto == Dialectos.Postgres:
                sql = "SELECT extname AS \"Name\", extversion AS \"Version\" FROM pg_extension ORDER BY 1";
                break;
            case "\\conninfo":
                r.Lineas.Add(new LineaSalida($"You are connected to database \"{SandboxManager.BaseLab}\" as \"{_descripcionSesion}\".", "info"));
                return r;
            case "\\d": case ".schema":
                if (t.Count < 2) goto case "\\dt";
                var tabla = t[1].Replace("'", "''");
                sql = _dialecto == Dialectos.Postgres
                    ? $"SELECT column_name AS \"Column\", data_type AS \"Type\", CASE WHEN is_nullable='NO' THEN 'not null' ELSE '' END AS \"Nullable\", COALESCE(column_default,'') AS \"Default\" FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = '{tabla}' ORDER BY ordinal_position"
                    : $"SELECT sql FROM sqlite_master WHERE name = '{tabla}'";
                break;
            case "\\?": case ".help":
                r.Lineas.Add(new LineaSalida("\\dt tablas · \\d TABLA columnas · \\dv vistas · \\di índices · \\ds secuencias · \\dT tipos · \\dn esquemas · \\du roles · \\dp permisos · \\df funciones · \\dx extensiones · \\l bases · \\x vista expandida · \\conninfo · \\q salir", "info"));
                return r;
            default:
                r.Lineas.Add(new LineaSalida($"invalid command {c}. Try \\? for help.", "error"));
                return r;
        }
        var res = _motor!.Consultar(sql);
        if (res is null) r.Lineas.Add(new LineaSalida("Did not find any relations.", "info"));
        else
        {
            r.Lineas.Add(new LineaSalida(MotorSql.FormatearTabla(res.Columnas, res.Filas, 40), "tabla"));
            r.Consultas.Add(res);
        }
        return r;
    }

    // ------------------------------------------------------------------
    //  Backups y restauración (dentro del contenedor: nada toca tu PC)
    // ------------------------------------------------------------------

    private static readonly Regex NombreSeguro = new(@"^[A-Za-z0-9_.\-]+$");

    private static string? ArchivoBackup(string ruta)
    {
        var nombre = ruta.Replace("\\", "/");
        if (nombre.StartsWith("backups/", StringComparison.Ordinal)) nombre = nombre["backups/".Length..];
        else if (nombre.StartsWith(DirBackupsContenedor + "/", StringComparison.Ordinal)) nombre = nombre[(DirBackupsContenedor.Length + 1)..];
        else if (nombre.Contains('/')) return null;
        return NombreSeguro.IsMatch(nombre) ? nombre : null;
    }

    private async Task<ResultadoConsola> DumpAsync(string cmd, List<string> t, string linea, ResultadoConsola r)
    {
        if (!SandboxManager.ServidoresReales)
        {
            r.Lineas.Add(new LineaSalida($"{cmd}: necesita el entorno Docker (los volcados se guardan dentro del contenedor).", "error"));
            return r;
        }
        var redir = linea.IndexOf('>');
        var destino = redir >= 0 ? linea[(redir + 1)..].Trim() : null;
        var argumentos = redir >= 0 ? Tokens(linea[..redir]) : t;
        if (destino is null)
        {
            var fi = argumentos.FindIndex(x => x is "-f" or "--file");
            if (fi >= 0 && fi + 1 < argumentos.Count)
            {
                destino = argumentos[fi + 1];
                argumentos.RemoveRange(fi, 2);
            }
        }
        if (destino is null || ArchivoBackup(destino) is not { } archivo)
        {
            r.Lineas.Add(new LineaSalida($"{cmd}: indica el archivo de salida dentro de backups/, por ejemplo: -f backups/banco.sql (o > backups/banco.sql)", "error"));
            return r;
        }

        if (cmd == "mysqldump")
        {
            var opciones = new List<string>();
            var objetos = new List<string>();
            var usuario = "root";
            for (var i = 1; i < argumentos.Count; i++)
            {
                var a = argumentos[i];
                if (a == "-u" && i + 1 < argumentos.Count) { usuario = argumentos[++i]; continue; }
                if (a.StartsWith("-u") && a.Length > 2) { usuario = a[2..]; continue; }
                if (a is "-p" or "--password" || a.StartsWith("-p")) continue;
                if (a is "-h" or "-P") { i++; continue; }
                if (a.StartsWith("--") && Regex.IsMatch(a, @"^--[a-z\-]+(=[A-Za-z0-9_,]+)?$")) { opciones.Add(a); continue; }
                if (a.StartsWith('-')) continue;
                if (!NombreSeguro.IsMatch(a)) { r.Lineas.Add(new LineaSalida($"mysqldump: nombre no válido: {a}", "error")); return r; }
                objetos.Add(a);
            }
            if (objetos.Count == 0) objetos.Add(SandboxManager.BaseLab);
            if (usuario != "root" && !NombreSeguro.IsMatch(usuario)) usuario = "root";
            var comando = $"mkdir -p {DirBackupsContenedor} && {ClaveMySql}mysqldump -u{usuario} {string.Join(' ', opciones)} {string.Join(' ', objetos)} > {DirBackupsContenedor}/{archivo}";
            var (cod, _, err) = await SandboxManager.ExecAsync(SandboxManager.MySql, "sh", "-c", comando);
            var errLimpio = string.Join('\n', err.Split('\n').Where(l => !l.Contains("Using a password", StringComparison.Ordinal) && l.Trim().Length > 0));
            r.Lineas.Add(cod == 0
                ? new LineaSalida($"Volcado MySQL guardado en backups/{archivo} (en el servidor MySQL del laboratorio).", "exito")
                : new LineaSalida("mysqldump: " + errLimpio, "error"));
            r.SeEjecuto = cod == 0;
            return r;
        }

        // pg_dump / pg_dumpall
        var args = new List<string> { "sh", "-c", "" };
        var pg = new List<string> { cmd };
        for (var i = 1; i < argumentos.Count; i++)
        {
            var a = argumentos[i];
            if (a is "-h" or "-p" or "--host" or "--port") { i++; continue; }
            if (a is "-W" or "-w") continue;
            if (a is "-U" or "-d" or "-n" or "-t" or "-N" or "-T" or "-F" or "--schema" or "--table" or "--dbname" or "--username")
            {
                if (i + 1 >= argumentos.Count || !NombreSeguro.IsMatch(argumentos[i + 1])) { r.Lineas.Add(new LineaSalida($"{cmd}: valor no válido para {a}", "error")); return r; }
                pg.Add(a); pg.Add(argumentos[++i]);
                continue;
            }
            if (Regex.IsMatch(a, @"^(-[acsCOxvFn]+[a-z]?|-Fc|-Fp|-Ft|--(clean|if-exists|create|data-only|schema-only|no-owner|no-privileges|inserts|column-inserts))$")) { pg.Add(a); continue; }
            if (!a.StartsWith('-') && NombreSeguro.IsMatch(a)) { pg.Add(a); continue; }
            r.Lineas.Add(new LineaSalida($"{cmd}: opción no admitida en el laboratorio: {a}", "error"));
            return r;
        }
        if (!pg.Contains("-U") && !pg.Contains("--username")) { pg.Add("-U"); pg.Add(SandboxManager.Usuario); }
        pg.Add("-f"); pg.Add($"{DirBackupsContenedor}/{archivo}");
        args[2] = $"mkdir -p {DirBackupsContenedor} && " + string.Join(' ', pg);
        var (c2, _, e2) = await SandboxManager.ExecAsync(SandboxManager.Postgres, args.ToArray());
        r.Lineas.Add(c2 == 0
            ? new LineaSalida($"Copia de seguridad creada: backups/{archivo} (en el servidor PostgreSQL del laboratorio).", "exito")
            : new LineaSalida($"{cmd}: error: " + e2.Trim(), "error"));
        r.SeEjecuto = c2 == 0;
        return r;
    }

    private async Task<ResultadoConsola> RestaurarAsync(string cmd, List<string> t, string linea, ResultadoConsola r)
    {
        if (!SandboxManager.ServidoresReales)
        {
            r.Lineas.Add(new LineaSalida($"{cmd}: la restauración necesita el entorno Docker.", "error"));
            return r;
        }
        string? archivo;
        if (cmd == "mysql")
        {
            var i = linea.IndexOf('<');
            archivo = ArchivoBackup(linea[(i + 1)..].Trim());
            if (archivo is null) { r.Lineas.Add(new LineaSalida("mysql: indica el archivo: mysql -u root -p sqlquest_lab < backups/archivo.sql", "error")); return r; }
            var previos = Tokens(linea[..i]);
            string? baseDestino = null;
            for (var k = 1; k < previos.Count; k++)
            {
                if (previos[k] is "-u" or "-h" or "-P" or "-D") { if (previos[k] == "-D" && k + 1 < previos.Count) baseDestino = previos[k + 1]; k++; continue; }
                if (previos[k].StartsWith('-')) continue;
                baseDestino = previos[k];
            }
            baseDestino ??= "";
            if (baseDestino.Length > 0 && !NombreSeguro.IsMatch(baseDestino)) { r.Lineas.Add(new LineaSalida("mysql: nombre de base no válido", "error")); return r; }
            var (c, _, e) = await SandboxManager.ExecAsync(SandboxManager.MySql, "sh", "-c",
                $"{ClaveMySql}mysql -uroot {baseDestino} < {DirBackupsContenedor}/{archivo}");
            var err = string.Join('\n', e.Split('\n').Where(l => !l.Contains("Using a password", StringComparison.Ordinal) && l.Trim().Length > 0));
            r.Lineas.Add(c == 0 ? new LineaSalida($"Restauración MySQL completada desde backups/{archivo}.", "exito") : new LineaSalida("mysql: " + err, "error"));
            r.SeEjecuto = c == 0;
            return r;
        }

        var fi = t.FindIndex(x => x is "-f" or "--file");
        archivo = cmd == "pg_restore"
            ? ArchivoBackup(t.LastOrDefault(x => !x.StartsWith('-')) ?? "")
            : fi >= 0 && fi + 1 < t.Count ? ArchivoBackup(t[fi + 1]) : linea.Contains('<') ? ArchivoBackup(linea[(linea.IndexOf('<') + 1)..].Trim()) : null;
        if (archivo is null)
        {
            r.Lineas.Add(new LineaSalida($"{cmd}: indica el archivo de backups/ a restaurar.", "error"));
            return r;
        }
        var lista = new List<string> { cmd == "pg_restore" ? "pg_restore" : "psql", "-U", SandboxManager.Usuario, "-d", SandboxManager.BaseLab };
        if (cmd == "pg_restore")
        {
            foreach (var a in t.Skip(1))
                if (a is "--clean" or "--if-exists" or "--no-owner" or "-c" or "--data-only" or "--schema-only") lista.Add(a);
                else if (a.StartsWith("-n") || a.StartsWith("-t")) { /* se ignoran por simplicidad */ }
            lista.Add($"{DirBackupsContenedor}/{archivo}");
        }
        else
        {
            lista.Add("-v"); lista.Add("ON_ERROR_STOP=1");
            lista.Add("-f"); lista.Add($"{DirBackupsContenedor}/{archivo}");
        }
        var (cod, sal, er) = await SandboxManager.ExecAsync(SandboxManager.Postgres, lista.ToArray());
        if (cod == 0)
        {
            var resumen = sal.Split('\n').Where(l => l.Trim().Length > 0).TakeLast(6);
            foreach (var l in resumen) r.Lineas.Add(new LineaSalida(l, "info"));
            r.Lineas.Add(new LineaSalida($"Restauración completada desde backups/{archivo}.", "exito"));
            r.SeEjecuto = true;
        }
        else r.Lineas.Add(new LineaSalida($"{cmd}: error: " + er.Trim(), "error"));
        return r;
    }

    private async Task<ResultadoConsola> ListarBackupsAsync(ResultadoConsola r)
    {
        if (!SandboxManager.ServidoresReales)
        {
            r.Lineas.Add(new LineaSalida("(sin contenedores: no hay copias)", "info"));
            return r;
        }
        var servicio = _dialecto == Dialectos.MySql ? SandboxManager.MySql : _dialecto == Dialectos.Redis ? SandboxManager.Redis : SandboxManager.Postgres;
        var (c, s, _) = await SandboxManager.ExecAsync(servicio, "sh", "-c", $"mkdir -p {DirBackupsContenedor}; ls -la {DirBackupsContenedor}" + (servicio == SandboxManager.Redis ? "; ls -la /data" : ""));
        r.Lineas.Add(new LineaSalida(c == 0 ? s.TrimEnd() : "(no se pudo listar)", "tabla"));
        return r;
    }

    private async Task<ResultadoConsola> VerBackupAsync(List<string> t, ResultadoConsola r)
    {
        var archivo = t.Count > 1 ? ArchivoBackup(t[^1]) : null;
        if (archivo is null || !SandboxManager.ServidoresReales)
        {
            r.Lineas.Add(new LineaSalida("cat: indica backups/ARCHIVO", "error"));
            return r;
        }
        var servicio = _dialecto == Dialectos.MySql ? SandboxManager.MySql : SandboxManager.Postgres;
        var (c, s, e) = await SandboxManager.ExecAsync(servicio, "head", "-n", "60", $"{DirBackupsContenedor}/{archivo}");
        r.Lineas.Add(new LineaSalida(c == 0 ? s.TrimEnd() : e.Trim(), c == 0 ? "tabla" : "error"));
        return r;
    }

    // ------------------------------------------------------------------
    //  docker restringido a los contenedores del juego
    // ------------------------------------------------------------------

    private async Task<ResultadoConsola> DockerAsync(List<string> t, ResultadoConsola r)
    {
        if (!SandboxManager.ServidoresReales)
        {
            r.Lineas.Add(new LineaSalida("docker: no está disponible en este equipo (modo sandbox propio).", "error"));
            return r;
        }
        var sub = t.Count > 1 ? t[1].ToLowerInvariant() : "";
        var contenedores = SandboxManager.Servicios.Select(s => s.Contenedor).ToHashSet();
        switch (sub)
        {
            case "ps":
            {
                r.Lineas.Add(new LineaSalida(await SandboxManager.ListadoAsync(), "tabla"));
                return r;
            }
            case "start": case "stop": case "restart": case "logs":
            {
                if (t.Count < 3 || !contenedores.Contains(t[^1]))
                {
                    r.Lineas.Add(new LineaSalida($"docker {sub}: solo puedes gestionar los contenedores del juego: {string.Join(", ", contenedores)}", "error"));
                    return r;
                }
                var nombre = t[^1];
                var servicio = SandboxManager.Servicios.First(x => x.Contenedor == nombre);
                int c;
                if (sub == "logs")
                {
                    r.Lineas.Add(new LineaSalida(await SandboxManager.RegistroAsync(servicio), "tabla"));
                    c = 0;
                }
                else
                {
                    var (ok, e) = await SandboxManager.ControlarAsync(servicio, sub);
                    c = ok ? 0 : 1;
                    r.Lineas.Add(new LineaSalida(ok ? nombre : e, ok ? "exito" : "error"));
                }
                // ¿la sesión abierta en esta terminal iba contra ese servidor? Tras stop/restart esa conexión está muerta.
                var sesionAfectada = c == 0 && sub != "logs" && _motor is not null && !(_motor is MotorRedis { EsEmulado: true })
                                     && Dialectos.Normalizar(servicio.Clave) == _dialecto;
                if (sub is "start" or "restart")
                {
                    r.Lineas.Add(new LineaSalida($"Esperando a que {servicio.Nombre} acepte conexiones…", "info"));
                    var ok = await SandboxManager.RefrescarAsync(servicio);
                    r.Lineas.Add(new LineaSalida(ok ? $"{servicio.Nombre} vuelve a estar en línea." : $"{servicio.Nombre} no responde todavía.", ok ? "exito" : "error"));
                    if (sesionAfectada) ReabrirSesionTrasCaida(r, ok);
                }
                else if (sub == "stop")
                {
                    await SandboxManager.RefrescarAsync(servicio);
                    r.Lineas.Add(new LineaSalida($"{servicio.Nombre} está DETENIDO: cualquier aplicación conectada pierde el servicio.", "pista"));
                    if (sesionAfectada)
                    {
                        Desconectar();
                        r.Lineas.Add(new LineaSalida("server closed the connection unexpectedly — tu sesión se ha cerrado.", "error"));
                    }
                }
                r.SeEjecuto = c == 0;
                return r;
            }
            default:
                r.Lineas.Add(new LineaSalida("docker: en el laboratorio puedes usar ps, start, stop, restart y logs sobre sqlquest-pg, sqlquest-mysql y sqlquest-redis.", "pista"));
                return r;
        }
    }

    // ------------------------------------------------------------------

    /// <summary>Divide una línea de shell respetando comillas.</summary>
    public static List<string> Tokens(string linea)
    {
        var t = RedisFormato.Tokenizar(linea);
        return t.Count == 0 ? new List<string> { "" } : t;
    }

    /// <summary>
    /// Tras reiniciar el servidor la conexión anterior ya no sirve (como psql: "server closed the connection
    /// unexpectedly"). En misiones de conexión manual el jugador vuelve a conectarse; si no, se reconecta solo.
    /// </summary>
    private void ReabrirSesionTrasCaida(ResultadoConsola r, bool servidorListo)
    {
        Desconectar();
        r.Lineas.Add(new LineaSalida("La conexión anterior se perdió con el reinicio del servidor.", "pista"));
        if (_mision.ConexionManual || !servidorListo)
        {
            r.Lineas.Add(new LineaSalida("Vuelve a abrir la sesión:  " + ComandoConexionSugerido, "pista"));
            return;
        }
        try
        {
            ConectarAutomatico();
            r.Lineas.Add(new LineaSalida("The connection to the server was lost. Attempting reset: Succeeded.", "exito"));
        }
        catch (Exception ex)
        {
            r.Lineas.Add(new LineaSalida("No se pudo reconectar todavía: " + ex.Message + "  Prueba de nuevo en unos segundos.", "error"));
        }
    }

    /// <summary>Ejecuta un comando de consola y devuelve todo su texto (para objetivos tipo "consola").</summary>
    public async Task<string> TextoDeComandoAsync(string comando)
    {
        var res = await EjecutarAsync(comando);
        return string.Join('\n', res.Lineas.Select(l => l.Texto));
    }

    public void Dispose()
    {
        _motor?.Dispose();
        _motor = null;
    }
}

/// <summary>Resultado de procesar una línea en la terminal.</summary>
public sealed class ResultadoConsola
{
    public List<LineaSalida> Lineas { get; } = new();
    public List<ResultadoConsulta> Consultas { get; } = new();
    public bool PideClave { get; set; }
    public bool ConexionAbierta { get; set; }
    public bool ConexionPerdida { get; set; }
    public bool SeEjecuto { get; set; }
    public bool Limpiar { get; set; }
    /// <summary>SQL que llegó al motor (para animarlo en la oficina) y foto previa de las tablas.</summary>
    public string? SqlEjecutado { get; set; }
    public Oficina.Instantanea? Antes { get; set; }
}
