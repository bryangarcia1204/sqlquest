// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SQLQuest.Services.Sandbox;

/// <summary>
/// SERVIDORES INCLUIDOS: PostgreSQL, MySQL (y Redis en Windows) portables que viajan dentro del paquete del juego
/// (carpeta <c>servidores/</c> junto al ejecutable). Si el equipo no tiene Docker, el juego los arranca él mismo como
/// procesos hijos en los MISMOS puertos y con los MISMOS usuarios que los contenedores, así que todas las misiones
/// funcionan igual sin instalar nada. Solo escuchan en 127.0.0.1 y guardan sus datos en la carpeta del jugador.
/// </summary>
public static class ServidoresIncluidos
{
    private static readonly bool Win = OperatingSystem.IsWindows();
    private static readonly ConcurrentDictionary<string, Process> Procesos = new();
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Cerrojos = new();
    private static readonly ConcurrentDictionary<string, long> InicioLog = new();

    /// <summary>Carpeta servidores/ del paquete (o la de SQLQUEST_SERVIDORES, para desarrollo).</summary>
    public static string? Raiz
    {
        get
        {
            foreach (var r in new[] { Environment.GetEnvironmentVariable("SQLQUEST_SERVIDORES"), Path.Combine(AppContext.BaseDirectory, "servidores") })
                if (!string.IsNullOrEmpty(r) && Directory.Exists(r)) return r;
            return null;
        }
    }

    /// <summary>Datos de los servidores (bases, logs, copias): en la carpeta del jugador, nunca en la del juego.</summary>
    public static string Datos => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest", "servidores");

    private static string Exe(string n) => Win ? n + ".exe" : n;

    /// <summary>Ruta de un programa del servidor (postgres/bin/pg_dump, mysql/bin/mysqld…) o null si no viene en el paquete.</summary>
    public static string? Programa(string servicio, string programa)
    {
        if (Raiz is not { } r) return null;
        var p = Path.Combine(r, servicio, "bin", Exe(programa));
        return File.Exists(p) ? p : null;
    }

    public static bool Incluye(ServicioSandbox s) => s.Clave switch
    {
        "postgres" => Programa("postgres", "postgres") is not null,
        "mysql" => Programa("mysql", "mysqld") is not null,
        "redis" => Programa("redis", "redis-server") is not null,
        _ => false
    };

    public static bool HayAlguno => SandboxManager.Servicios.Any(Incluye);

    private static string DirDatos(ServicioSandbox s) => Path.Combine(Datos, s.Clave);
    public static string DirBackups(ServicioSandbox s) => Path.Combine(Datos, "backups", s.Clave);
    private static string Log(ServicioSandbox s) => Path.Combine(Datos, s.Clave + ".log");

    /// <summary>Servidores que ya estaban en marcha de una sesión anterior (el juego se cerró mal) y se reutilizan.</summary>
    private static readonly ConcurrentDictionary<string, bool> Adoptados = new();

    public static bool EnMarcha(ServicioSandbox s) =>
        Procesos.TryGetValue(s.Clave, out var p) ? !TieneSalida(p) : Adoptados.ContainsKey(s.Clave) && PuertoAbierto(s.PuertoHost);

    private static bool PuertoAbierto(int puerto)
    {
        try
        {
            using var tcp = new System.Net.Sockets.TcpClient();
            return tcp.ConnectAsync(SandboxManager.Host, puerto).Wait(400) && tcp.Connected;
        }
        catch { return false; }
    }

    /// <summary>¿Lo que escucha en el puerto es nuestro servidor (responde con las credenciales del juego)?</summary>
    private static async Task<bool> EsNuestroAsync(ServicioSandbox s)
    {
        try
        {
            switch (s.Clave)
            {
                case "postgres":
                    await using (var c = new Npgsql.NpgsqlConnection($"Host={SandboxManager.Host};Port={s.PuertoHost};Username={SandboxManager.Usuario};Password={SandboxManager.Clave};Database=postgres;Timeout=3;Pooling=false"))
                    { await c.OpenAsync(); return true; }
                case "mysql":
                    await using (var c = new MySqlConnector.MySqlConnection($"Server={SandboxManager.Host};Port={s.PuertoHost};User ID=root;Password={SandboxManager.Clave};SslMode=None;ConnectionTimeout=3;Pooling=false;AllowPublicKeyRetrieval=true"))
                    { await c.OpenAsync(); return true; }
                default:
                    using (var r = new Redis.RedisRespClient(SandboxManager.Host, s.PuertoHost)) return r.Ejecutar("PING") as string == "PONG";
            }
        }
        catch { return false; }
    }

    private static bool TieneSalida(Process p) { try { return p.HasExited; } catch { return true; } }

    // =====================================================================
    //  Arrancar / parar
    // =====================================================================

    /// <summary>Arranca el servidor incluido (inicializándolo la primera vez). Lanza excepción si no puede.</summary>
    public static async Task ArrancarAsync(ServicioSandbox s, Action<string, string, double> p, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Datos);
        // un solo arranque a la vez por servidor: una segunda llamada espera y reutiliza el proceso
        var cerrojo = Cerrojos.GetOrAdd(s.Clave, _ => new SemaphoreSlim(1, 1));
        await cerrojo.WaitAsync(ct);
        try
        {
            if (EnMarcha(s)) return;
            if (PuertoAbierto(s.PuertoHost))
            {
                // ¿quedó en marcha de una partida anterior? se reutiliza; si es otro programa, se avisa
                if (await EsNuestroAsync(s)) { Adoptados[s.Clave] = true; p($"{s.Nombre}: ya estaba en marcha de la sesión anterior; se reutiliza.", "info", 0.4); return; }
                throw new InvalidOperationException($"el puerto {s.PuertoHost} lo está usando otro programa; ciérralo y pulsa «Re-detectar» en ⚙ Entorno");
            }
            switch (s.Clave)
            {
                case "postgres": await ArrancarPostgresAsync(s, p, ct); break;
                case "mysql": await ArrancarMySqlAsync(s, p, ct); break;
                case "redis": ArrancarRedis(s, p); break;
            }
        }
        catch
        {
            // si no llegó a arrancar bien, que no quede un proceso a medias
            if (Procesos.TryRemove(s.Clave, out var pr)) { try { pr.Kill(true); } catch { } }
            throw;
        }
        finally { cerrojo.Release(); }
    }

    private static async Task ArrancarPostgresAsync(ServicioSandbox s, Action<string, string, double> p, CancellationToken ct)
    {
        var datos = DirDatos(s);
        if (!File.Exists(Path.Combine(datos, "PG_VERSION")))
        {
            p($"{s.Nombre}: primera vez — creando el clúster de datos (unos segundos)…", "pista", 0.15);
            // Se inicializa en «postgres.init» y solo se renombra a «postgres» cuando initdb termina bien:
            // si se cancela o se corta a mitad, el próximo arranque lo repite en vez de usar datos rotos.
            var tmp = datos + ".init";
            BorrarCarpeta(tmp);
            BorrarCarpeta(datos);
            Directory.CreateDirectory(tmp);
            var pw = Path.Combine(Datos, "pg_clave.tmp");
            File.WriteAllText(pw, SandboxManager.Clave);
            try
            {
                var (c, o, e) = await EjecutarAsync(Programa("postgres", "initdb")!, new[]
                {
                    "-D", tmp, "-U", SandboxManager.Usuario, "--pwfile", pw, "-A", "scram-sha-256", "-E", "UTF8", "--locale=C", "--no-instructions"
                }, 180000, ct);
                if (c != 0) throw new InvalidOperationException("initdb falló: " + Primera(e + o));
                Directory.Move(tmp, datos);
            }
            finally
            {
                try { File.Delete(pw); } catch { }
                BorrarCarpeta(tmp);
            }
        }
        p($"{s.Nombre}: arrancando el servidor incluido en 127.0.0.1:{s.PuertoHost}…", "info", 0.3);
        if (Win)
        {
            // En Windows postgres.exe se niega a correr con permisos de administrador: pg_ctl lo lanza
            // con un token restringido (es la forma oficial). El proceso no es hijo nuestro: se para con pg_ctl stop.
            try { InicioLog[s.Clave] = File.Exists(Log(s)) ? new FileInfo(Log(s)).Length : 0; } catch { }
            var psi = new ProcessStartInfo(Programa("postgres", "pg_ctl")!) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(Programa("postgres", "pg_ctl")!)! };
            foreach (var a in new[] { "start", "-D", datos, "-l", Log(s), "-w", "-t", "90",
                         "-o", $"-p {s.PuertoHost} -c listen_addresses=127.0.0.1 -c max_connections=60 -c shared_buffers=64MB" })
                psi.ArgumentList.Add(a);
            using (var pgctl = Process.Start(psi) ?? throw new InvalidOperationException("no se pudo lanzar pg_ctl"))
            {
                await pgctl.WaitForExitAsync(ct);
                if (pgctl.ExitCode != 0) throw new InvalidOperationException("pg_ctl start falló: " + Primera(DesdeArranque(s)));
            }
            Adoptados[s.Clave] = true;
        }
        else
            Lanzar(s, Programa("postgres", "postgres")!, new[]
            {
                "-D", datos, "-p", s.PuertoHost.ToString(), "-c", "listen_addresses=127.0.0.1", "-c", "unix_socket_directories=",
                "-c", "max_connections=60", "-c", "shared_buffers=64MB"
            });
        // primera vez: la base del laboratorio
        await EsperarPuertoAsync(s, 60, ct);
        for (var i = 0; i < 30; i++)
        {
            try
            {
                await using var c = new Npgsql.NpgsqlConnection(
                    $"Host={SandboxManager.Host};Port={s.PuertoHost};Username={SandboxManager.Usuario};Password={SandboxManager.Clave};Database=postgres;Timeout=3;Pooling=false");
                await c.OpenAsync(ct);
                await using var existe = new Npgsql.NpgsqlCommand($"SELECT 1 FROM pg_database WHERE datname = '{SandboxManager.BaseLab}'", c);
                if (await existe.ExecuteScalarAsync(ct) is null)
                {
                    await using var crear = new Npgsql.NpgsqlCommand($"CREATE DATABASE {SandboxManager.BaseLab}", c);
                    await crear.ExecuteNonQueryAsync(ct);
                }
                return;
            }
            catch when (i < 29) { await Task.Delay(1000, ct); }
        }
    }

    private static async Task ArrancarMySqlAsync(ServicioSandbox s, Action<string, string, double> p, CancellationToken ct)
    {
        var datos = DirDatos(s);
        var basedir = Path.Combine(Raiz!, "mysql");
        var mysqld = Programa("mysql", "mysqld")!;
        var marca = Path.Combine(datos, ".sqlquest_listo");
        var nuevo = !Directory.Exists(Path.Combine(datos, "mysql"));
        if (nuevo)
        {
            p($"{s.Nombre}: primera vez — inicializando el diccionario de datos (puede tardar un minuto)…", "pista", 0.15);
            // Igual que PostgreSQL: se inicializa en «mysql.init» y se renombra solo si termina bien.
            var tmp = datos + ".init";
            // La clave de root se fija DURANTE la inicialización (--init-file). Antes, --initialize-insecure dejaba
            // root sin contraseña desde que el servidor escuchaba hasta el ALTER USER, y cualquier proceso local
            // podía entrar como root en ese rato.
            var initSql = datos + ".init.sql";
            BorrarCarpeta(tmp);
            BorrarCarpeta(datos);
            try
            {
                File.WriteAllText(initSql, string.Join("\n",
                    $"ALTER USER 'root'@'localhost' IDENTIFIED BY '{SandboxManager.Clave}';",
                    $"CREATE USER IF NOT EXISTS 'root'@'%' IDENTIFIED BY '{SandboxManager.Clave}';",
                    "GRANT ALL PRIVILEGES ON *.* TO 'root'@'%' WITH GRANT OPTION;") + "\n");
                var (c, o, e) = await EjecutarAsync(mysqld, new[]
                {
                    "--no-defaults", "--initialize-insecure", $"--basedir={basedir}", $"--datadir={tmp}", $"--init-file={initSql}",
                    "--log-error=" + Log(s) + ".init"
                }, 300000, ct);
                if (c != 0) throw new InvalidOperationException("mysqld --initialize falló: " + Primera(e + o + LeerLog(Log(s) + ".init")));
                Directory.Move(tmp, datos);
            }
            finally
            {
                BorrarCarpeta(tmp);
                try { File.Delete(initSql); } catch { /* se reescribe en la próxima inicialización */ }
            }
        }
        p($"{s.Nombre}: arrancando el servidor incluido en 127.0.0.1:{s.PuertoHost}…", "info", 0.3);
        var args = new List<string>
        {
            "--no-defaults", $"--basedir={basedir}", $"--datadir={datos}", $"--port={s.PuertoHost}", "--bind-address=127.0.0.1",
            "--mysqlx=OFF", "--log-bin-trust-function-creators=1", "--performance-schema=OFF", "--innodb-buffer-pool-size=128M",
            "--max-connections=80", "--log-error=" + Log(s)
        };
        if (!Win) args.Add("--socket=" + Path.Combine(datos, "mysql.sock"));
        Lanzar(s, mysqld, args.ToArray(), conLog: false);
        await EsperarPuertoAsync(s, 120, ct);
        if (!File.Exists(marca))
        {
            // misma configuración que el contenedor oficial: root/sqlquest, base sqlquest_lab y usuario sqlquest
            for (var i = 0; ; i++)
            {
                try
                {
                    // Lo normal es que root ya tenga clave (--init-file); sin clave solo en datos de versiones anteriores
                    var claveRoot = i % 2 == 0 ? SandboxManager.Clave : "";
                    await using var c = new MySqlConnector.MySqlConnection(
                        $"Server={SandboxManager.Host};Port={s.PuertoHost};User ID=root;Password={claveRoot};SslMode=None;ConnectionTimeout=3;Pooling=false;AllowPublicKeyRetrieval=true");
                    await c.OpenAsync(ct);
                    foreach (var sql in new[]
                    {
                        $"ALTER USER 'root'@'localhost' IDENTIFIED BY '{SandboxManager.Clave}'",
                        $"CREATE USER IF NOT EXISTS 'root'@'%' IDENTIFIED BY '{SandboxManager.Clave}'",
                        "GRANT ALL PRIVILEGES ON *.* TO 'root'@'%' WITH GRANT OPTION",
                        $"CREATE DATABASE IF NOT EXISTS {SandboxManager.BaseLab}",
                        $"CREATE USER IF NOT EXISTS '{SandboxManager.Usuario}'@'%' IDENTIFIED BY '{SandboxManager.Clave}'",
                        $"GRANT ALL PRIVILEGES ON {SandboxManager.BaseLab}.* TO '{SandboxManager.Usuario}'@'%'",
                        "FLUSH PRIVILEGES"
                    })
                    {
                        await using var cmd = new MySqlConnector.MySqlCommand(sql, c);
                        await cmd.ExecuteNonQueryAsync(ct);
                    }
                    File.WriteAllText(marca, DateTime.Now.ToString("O"));
                    break;
                }
                catch when (i < 60) { if (i % 2 == 1) await Task.Delay(1000, ct); }
            }
        }
    }

    private static void ArrancarRedis(ServicioSandbox s, Action<string, string, double> p)
    {
        var datos = DirDatos(s);
        Directory.CreateDirectory(datos);
        p($"{s.Nombre}: arrancando el servidor incluido en 127.0.0.1:{s.PuertoHost}…", "info", 0.3);
        Lanzar(s, Programa("redis", "redis-server")!, new[]
        {
            "--port", s.PuertoHost.ToString(), "--bind", "127.0.0.1", "--dir", datos, "--save", "", "--appendonly", "no", "--maxmemory", "256mb"
        });
    }

    private static void Lanzar(ServicioSandbox s, string exe, string[] args, bool conLog = true)
    {
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(exe)!
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        var log = Log(s);
        try { InicioLog[s.Clave] = File.Exists(log) ? new FileInfo(log).Length : 0; } catch { InicioLog[s.Clave] = 0; }
        var p = Process.Start(psi) ?? throw new InvalidOperationException("no se pudo lanzar " + exe);
        var escritor = new object();
        void Escribir(string? l)
        {
            if (l is null || !conLog && l.Length == 0) return;
            lock (escritor) { try { File.AppendAllText(log, l + Environment.NewLine); } catch { } }
        }
        p.OutputDataReceived += (_, e) => Escribir(e.Data);
        p.ErrorDataReceived += (_, e) => Escribir(e.Data);
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        Procesos[s.Clave] = p;
    }

    private static async Task EsperarPuertoAsync(ServicioSandbox s, int segundos, CancellationToken ct)
    {
        var limite = DateTime.UtcNow.AddSeconds(segundos);
        while (DateTime.UtcNow < limite)
        {
            ct.ThrowIfCancellationRequested();
            if (Procesos.TryGetValue(s.Clave, out var p) && TieneSalida(p))
                throw new InvalidOperationException($"el servidor se cerró al arrancar (código {p.ExitCode}): {Primera(DesdeArranque(s))}");
            try
            {
                using var tcp = new System.Net.Sockets.TcpClient();
                if (tcp.ConnectAsync(SandboxManager.Host, s.PuertoHost).Wait(400) && tcp.Connected) return;
            }
            catch { /* aún no */ }
            await Task.Delay(500, ct);
        }
        throw new TimeoutException("el servidor incluido no abrió su puerto a tiempo");
    }

    /// <summary>Para el servidor de forma ordenada (pg_ctl / mysqladmin) y, si no responde, lo termina.</summary>
    public static async Task DetenerAsync(ServicioSandbox s)
    {
        try
        {
            switch (s.Clave)
            {
                case "postgres" when Programa("postgres", "pg_ctl") is { } pgctl:
                    await EjecutarAsync(pgctl, new[] { "stop", "-D", DirDatos(s), "-m", "fast", "-w", "-t", "15" }, 20000);
                    break;
                case "mysql" when Programa("mysql", "mysqladmin") is { } adm:
                    // la clave va por MYSQL_PWD, no en la línea de órdenes (que ve cualquiera con «ps»)
                    await EjecutarAsync(adm, new[] { "--no-defaults", "-h127.0.0.1", $"-P{s.PuertoHost}", "--protocol=TCP", "-uroot", "shutdown" }, 30000,
                        env: new Dictionary<string, string> { ["MYSQL_PWD"] = SandboxManager.Clave });
                    break;
                case "redis":
                    try { using var r = new Redis.RedisRespClient(SandboxManager.Host, s.PuertoHost); r.Ejecutar("SHUTDOWN", "NOSAVE"); } catch { /* al cerrarse corta la conexión */ }
                    break;
            }
        }
        catch { /* se termina a la fuerza abajo */ }
        Adoptados.TryRemove(s.Clave, out _);
        if (Procesos.TryRemove(s.Clave, out var p))
        {
            try { if (!p.WaitForExit(8000)) p.Kill(true); } catch { }
            p.Dispose();
        }
    }

    /// <summary>Al cerrar el juego: para todos los servidores incluidos (con un tiempo máximo).</summary>
    public static void DetenerTodosAlSalir()
    {
        Task parada;
        lock (CerrojoSalida)
        {
            if (_parada is null)
            {
                if (Procesos.IsEmpty && Adoptados.IsEmpty) { MatarEnCurso(); return; }
                // Task.Run: las esperas internas no deben volver al hilo de la interfaz, que está bloqueado
                // esperando aquí (antes eso era un interbloqueo y la ventana se congelaba 25 s al cerrar).
                _parada = Task.Run(() => Task.WhenAll(SandboxManager.Servicios
                    .Where(s => Procesos.ContainsKey(s.Clave) || Adoptados.ContainsKey(s.Clave))
                    .Select(DetenerAsync).ToArray()));
            }
            parada = _parada;
        }
        try { parada.Wait(25000); } catch { }
        foreach (var p in Procesos.Values) { try { p.Kill(true); } catch { } }
        Procesos.Clear();
        MatarEnCurso();
    }

    /// <summary>
    /// Órdenes lanzadas con <see cref="EjecutarAsync"/> que aún no han terminado. Si el jugador cierra el juego durante la
    /// primera inicialización (initdb o mysqld --initialize, de 1 a 5 minutos) seguían corriendo sin padre y el siguiente
    /// arranque borraba su carpeta mientras ellas aún escribían.
    /// </summary>
    private static readonly ConcurrentDictionary<Process, byte> EnCurso = new();

    private static void MatarEnCurso()
    {
        foreach (var p in EnCurso.Keys) { try { if (!p.HasExited) p.Kill(true); } catch { } }
        EnCurso.Clear();
    }
    private static readonly object CerrojoSalida = new();
    private static Task? _parada;

    /// <summary>Borra una carpeta de datos; en Windows reintenta unos segundos por si el servidor aún la tiene abierta.</summary>
    private static void BorrarCarpeta(string ruta)
    {
        for (var i = 0; Directory.Exists(ruta); i++)
        {
            try { Directory.Delete(ruta, true); return; }
            catch when (i < 10) { Thread.Sleep(500); }
        }
    }

    /// <summary>Borra los datos del servidor y lo vuelve a crear de cero (reinicio de fábrica).</summary>
    public static async Task RecrearAsync(ServicioSandbox s, Action<string, string, double> p)
    {
        await DetenerAsync(s);
        await BorrarDatosAsync(s);
        await ArrancarAsync(s, p);
    }

    /// <summary>
    /// Borra los datos de un servidor ya parado. Primero RENOMBRA la carpeta: si algo la tiene abierta (en Windows,
    /// un proceso que aún no ha soltado un archivo) falla sin haber borrado nada y se avisa; borrar directamente podía
    /// dejar un clúster a medias (sin tablas pero con PG_VERSION) que ya no arrancaba. Lo apartado se borra después.
    /// </summary>
    public static Task BorrarDatosAsync(ServicioSandbox s) => Task.Run(() =>
    {
        var datos = DirDatos(s);
        // restos de reinicios anteriores que no se pudieron borrar
        foreach (var viejo in Directory.Exists(Datos) ? Directory.GetDirectories(Datos, s.Clave + ".borrando-*") : Array.Empty<string>())
            try { Directory.Delete(viejo, true); } catch { /* otra vez será */ }
        if (!Directory.Exists(datos)) return;
        var apartada = $"{datos}.borrando-{DateTime.Now:yyyyMMddHHmmss}";
        for (var i = 0; ; i++)
        {
            try { Directory.Move(datos, apartada); break; }
            catch (Exception) when (i < 10) { Thread.Sleep(500); }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"no se pudieron borrar los datos de {s.Nombre}: algún programa los tiene abiertos ({ex.Message}). " +
                                                    "Los datos siguen intactos; cierra lo que los use y vuelve a intentarlo.");
            }
        }
        try { BorrarCarpeta(apartada); } catch { /* ya no son los datos del servidor: se reintenta en el próximo reinicio */ }
    });

    public static string Registro(ServicioSandbox s, int lineas = 25) =>
        string.Join('\n', Cola(Log(s)).Split('\n').TakeLast(lineas));

    // =====================================================================
    //  Herramientas (pg_dump, psql, mysqldump, mysql < archivo, ls, head…)
    // =====================================================================

    /// <summary>
    /// Equivalente local de «docker exec»: ejecuta las mismas órdenes que el juego lanzaba dentro del contenedor
    /// (incluido el pequeño «sh -c» con &amp;&amp;, ; y redirecciones), con los binarios incluidos y la carpeta de copias local.
    /// </summary>
    public static async Task<(int Codigo, string Salida, string Error)> ExecAsync(ServicioSandbox s, string[] comando)
    {
        if (comando.Length >= 3 && comando[0] == "sh" && comando[1] == "-c")
        {
            var salida = new StringBuilder(); var error = new StringBuilder(); var codigo = 0;
            foreach (var (seg, sep) in Segmentos(comando[2]))
            {
                if (sep == "&&" && codigo != 0) break;
                var (c, o, e) = await OrdenAsync(s, seg);
                salida.Append(o); error.Append(e); codigo = c;
            }
            return (codigo, salida.ToString(), error.ToString());
        }
        return await OrdenAsync(s, string.Join(' ', comando.Select(a => a.Contains(' ') ? "\"" + a + "\"" : a)));
    }

    private static IEnumerable<(string Segmento, string Separador)> Segmentos(string script)
    {
        var previo = ";";
        foreach (var m in Regex.Split(script, @"(&&|;)"))
        {
            if (m is "&&" or ";") { previo = m; continue; }
            if (m.Trim().Length > 0) yield return (m.Trim(), previo);
        }
    }

    private static string Local(ServicioSandbox s, string ruta)
    {
        var dir = DirBackups(s);
        if (ruta.StartsWith(ConsolaJuego.DirBackupsContenedor, StringComparison.Ordinal))
            return Path.Combine(dir, ruta[ConsolaJuego.DirBackupsContenedor.Length..].TrimStart('/'));
        if (ruta == "/data") return DirDatos(s);
        return ruta;
    }

    private static async Task<(int, string, string)> OrdenAsync(ServicioSandbox s, string orden)
    {
        // redirecciones simples:  orden > archivo   /   orden < archivo
        string? haciaArchivo = null, desdeArchivo = null;
        var mOut = Regex.Match(orden, @"\s>\s*(\S+)\s*$");
        if (mOut.Success) { haciaArchivo = Local(s, mOut.Groups[1].Value); orden = orden[..mOut.Index]; }
        var mIn = Regex.Match(orden, @"\s<\s*(\S+)\s*$");
        if (mIn.Success) { desdeArchivo = Local(s, mIn.Groups[1].Value); orden = orden[..mIn.Index]; }
        var t = Regex.Matches(orden, "\"[^\"]*\"|\\S+").Select(x => x.Value.Trim('"')).Select(a => a.StartsWith('/') ? Local(s, a) : a).ToList();
        if (t.Count == 0) return (0, "", "");
        switch (t[0])
        {
            case "mkdir":
                foreach (var d in t.Skip(1).Where(x => !x.StartsWith('-'))) Directory.CreateDirectory(d);
                return (0, "", "");
            case "ls":
            {
                var dir = t.Skip(1).LastOrDefault(x => !x.StartsWith('-')) ?? DirBackups(s);
                if (!Directory.Exists(dir)) return (2, "", $"ls: no existe {dir}");
                var sb = new StringBuilder($"total {Directory.GetFiles(dir).Length}\n");
                foreach (var f in new DirectoryInfo(dir).GetFiles().OrderBy(f => f.Name))
                    sb.AppendLine($"-rw-r--r-- 1 sqlquest sqlquest {f.Length,9} {f.LastWriteTime:MMM dd HH:mm} {f.Name}");
                return (0, sb.ToString(), "");
            }
            case "head":
            {
                var n = 10; var archivo = t[^1];
                var i = t.IndexOf("-n"); if (i >= 0 && i + 1 < t.Count) int.TryParse(t[i + 1], out n);
                if (!File.Exists(archivo)) return (1, "", $"head: no existe {Path.GetFileName(archivo)}");
                return (0, string.Join('\n', File.ReadLines(archivo).Take(n)) + "\n", "");
            }
        }
        // cliente mysql: dentro del juego (el binario de Linux pide libncurses5, que ya no traen las distros)
        if (t[0] == "mysql") return await ClienteMySqlAsync(t.Skip(1).ToList(), desdeArchivo, haciaArchivo);
        // binarios del servidor
        var servicioBin = t[0].StartsWith("pg_") || t[0] == "psql" ? "postgres" : t[0].StartsWith("mysql") ? "mysql" : t[0].StartsWith("redis") ? "redis" : s.Clave;
        var exe = Programa(servicioBin, t[0]);
        if (exe is null) return (127, "", $"{t[0]}: no viene incluido en este paquete");
        var args = t.Skip(1).ToList();
        var env = new Dictionary<string, string>();
        if (servicioBin == "postgres")
        {
            args.InsertRange(0, new[] { "-h", SandboxManager.Host, "-p", SandboxManager.Postgres.PuertoHost.ToString() });
            env["PGPASSWORD"] = SandboxManager.Clave;
        }
        else if (servicioBin == "mysql")
        {
            // la clave nunca en la línea de órdenes (la ve cualquiera con «ps»): se saca de -p…/--password=… a MYSQL_PWD
            var clave = SandboxManager.Clave;
            for (var i = args.Count - 1; i >= 0; i--)
            {
                if (args[i].StartsWith("--password=", StringComparison.Ordinal)) { clave = args[i][11..]; args.RemoveAt(i); }
                else if (args[i].StartsWith("-p", StringComparison.Ordinal) && args[i].Length > 2) { clave = args[i][2..]; args.RemoveAt(i); }
                else if (args[i] is "-p" or "--password") args.RemoveAt(i);
            }
            env["MYSQL_PWD"] = clave;
            args.InsertRange(0, new[] { "--no-defaults", "-h127.0.0.1", $"-P{SandboxManager.MySql.PuertoHost}", "--protocol=TCP" });
        }
        if (haciaArchivo is not null) Directory.CreateDirectory(Path.GetDirectoryName(haciaArchivo)!);
        return await EjecutarAsync(exe, args.ToArray(), 120000, default, env, desdeArchivo, haciaArchivo);
    }

    /// <summary>«mysql [-uX] [-pY] [-e SQL] [base] [&lt; archivo]» ejecutado con el conector MySQL del juego.</summary>
    private static async Task<(int, string, string)> ClienteMySqlAsync(List<string> args, string? entrada, string? salidaArchivo)
    {
        string usuario = "root", clave = SandboxManager.Clave, baseDatos = "", sql = "";
        for (var i = 0; i < args.Count; i++)
        {
            var a = args[i];
            if (a.StartsWith("-u")) usuario = a.Length > 2 ? a[2..] : i + 1 < args.Count ? args[++i] : usuario;
            else if (a.StartsWith("--user=")) usuario = a[7..];
            else if (a.StartsWith("-p")) clave = a.Length > 2 ? a[2..] : clave;
            else if (a.StartsWith("--password=")) clave = a[11..];
            else if (a == "-e" && i + 1 < args.Count) sql = args[++i];
            else if (a.StartsWith("--execute=")) sql = a[10..];
            else if (a.StartsWith("-D")) baseDatos = a.Length > 2 ? a[2..] : i + 1 < args.Count ? args[++i] : "";
            else if (a.StartsWith("--database=")) baseDatos = a[11..];
            else if (a is "-h" or "-P" or "--host" or "--port") i++;
            else if (!a.StartsWith('-')) baseDatos = a;
        }
        if (entrada is not null)
        {
            if (!File.Exists(entrada)) return (1, "", $"sh: {Path.GetFileName(entrada)}: No such file or directory");
            sql = await File.ReadAllTextAsync(entrada);
        }
        if (string.IsNullOrWhiteSpace(sql)) return (1, "", "mysql: en esta terminal usa  mysql ... -e \"SQL\"  o  mysql ... base < archivo.sql");
        try
        {
            var cs = $"Server={SandboxManager.Host};Port={SandboxManager.MySql.PuertoHost};User ID={usuario};Password={clave};SslMode=None;AllowPublicKeyRetrieval=true;AllowUserVariables=true;Pooling=false;DefaultCommandTimeout=120"
                     + (baseDatos.Length > 0 ? $";Database={baseDatos}" : "");
            await using var c = new MySqlConnector.MySqlConnection(cs);
            await c.OpenAsync();
            var sb = new StringBuilder();
            // sentencia a sentencia, entendiendo «DELIMITER ;;» como el cliente mysql: los volcados de mysqldump
            // con triggers o procedimientos fallaban al mandarse enteros en un solo comando
            foreach (var sentencia in MotorMySql.Dividir(sql))
            {
                await using var cmd = new MySqlConnector.MySqlCommand(sentencia, c);
                await using var r = await cmd.ExecuteReaderAsync();
                do
                {
                    if (r.FieldCount == 0) continue;
                    sb.AppendLine(string.Join('\t', Enumerable.Range(0, r.FieldCount).Select(r.GetName)));
                    while (await r.ReadAsync())
                        sb.AppendLine(string.Join('\t', Enumerable.Range(0, r.FieldCount).Select(i => r.IsDBNull(i) ? "NULL" : Convert.ToString(r.GetValue(i), System.Globalization.CultureInfo.InvariantCulture))));
                } while (await r.NextResultAsync());
            }
            if (salidaArchivo is not null) { await File.WriteAllTextAsync(salidaArchivo, sb.ToString()); return (0, "", ""); }
            return (0, sb.ToString(), "");
        }
        catch (MySqlConnector.MySqlException ex) { return (1, "", $"ERROR {ex.Number} ({ex.SqlState}): {ex.Message}"); }
        catch (Exception ex) { return (1, "", "mysql: " + ex.Message); }
    }

    // =====================================================================
    //  Utilidades
    // =====================================================================

    private static async Task<(int, string, string)> EjecutarAsync(string exe, string[] args, int timeoutMs, CancellationToken ct = default,
        Dictionary<string, string>? env = null, string? entrada = null, string? salidaArchivo = null)
    {
        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
                WorkingDirectory = Path.GetDirectoryName(exe)!
            };
            foreach (var a in args) psi.ArgumentList.Add(a);
            if (env is not null) foreach (var (k, v) in env) psi.Environment[k] = v;
            using var p = Process.Start(psi);
            if (p is null) return (-1, "", "no se pudo lanzar " + exe);
            EnCurso[p] = 0;
            try
            {
                Task<string> salida;
                if (salidaArchivo is not null)
                {
                    var fs = File.Create(salidaArchivo);
                    salida = p.StandardOutput.BaseStream.CopyToAsync(fs, ct).ContinueWith(_ => { fs.Dispose(); return ""; }, TaskScheduler.Default);
                }
                else salida = p.StandardOutput.ReadToEndAsync(ct);
                var error = p.StandardError.ReadToEndAsync(ct);
                if (entrada is not null && File.Exists(entrada))
                {
                    await using (var f = File.OpenRead(entrada)) await f.CopyToAsync(p.StandardInput.BaseStream, ct);
                }
                p.StandardInput.Close();
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeoutMs);
                try { await p.WaitForExitAsync(cts.Token); }
                catch (OperationCanceledException) { try { p.Kill(true); } catch { } return (-2, "", "tiempo de espera agotado"); }
                return (p.ExitCode, await salida, await error);
            }
            finally { EnCurso.TryRemove(p, out _); }
        }
        catch (Exception ex) { return (-1, "", ex.Message); }
    }

    /// <summary>Lo que el servidor ha escrito en su registro desde el último arranque.</summary>
    private static string DesdeArranque(ServicioSandbox s)
    {
        var t = LeerLog(Log(s));
        var desde = (int)Math.Min(t.Length, InicioLog.GetValueOrDefault(s.Clave));
        // la longitud del archivo va en bytes y el texto en caracteres: margen para no cortar la primera línea
        return t[Math.Max(0, desde - 200)..];
    }

    private static string LeerLog(string ruta) { try { return File.Exists(ruta) ? File.ReadAllText(ruta) : ""; } catch { return ""; } }

    private static string Cola(string ruta)
    {
        var t = LeerLog(ruta);
        return t.Length > 4000 ? t[^4000..] : t;
    }

    private static string Primera(string texto) =>
        texto.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim())
             .FirstOrDefault(l => l.Contains("ERROR", StringComparison.OrdinalIgnoreCase) || l.Contains("FATAL", StringComparison.OrdinalIgnoreCase))
        ?? texto.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? "error desconocido";
}
