// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Npgsql;

namespace SQLQuest.Services.Nexo;

/// <summary>Motor SQL de una conexión.</summary>
public enum Dialecto { Sqlite, Postgres, Mysql }

/// <summary>Conexión abierta desde Nexo.</summary>
public sealed class ConexionNx : IDisposable
{
    public DbConnection Conn = null!;
    public Dialecto Dialecto;
    public DbTransaction? Tx;
    public bool Propia = true;
    public string Descripcion = "";
    public bool Cerrada;

    public void Dispose()
    {
        if (Cerrada) return;
        Cerrada = true;
        try { Tx?.Dispose(); } catch { }
        Tx = null;
        if (Propia) { try { Conn.Dispose(); } catch { } }
    }
}

/// <summary>Módulo <c>db</c>: acceso a SQLite, PostgreSQL y MySQL.</summary>
internal static class ModuloDb
{
    public enum Modo { Filas, Uno, Valor, Ejecutar }

    public static NxModulo Crear(Interprete it)
    {
        var m = new NxModulo("db");
        m.Fn("conectar", (it2, _, a) => Envolver(it2, Abrir(it2, a.Str(0, "url"), null)));
        m.Fn("principal", (it2, _, _) => Nombrada(it2, "principal"));
        m.Fn("nombrada", (it2, _, a) => Nombrada(it2, a.Str(0, "nombre")));
        return m;
    }

    private static NxInstancia Nombrada(Interprete it, string nombre)
    {
        var clave = "db.nombrada." + nombre;
        if (it.Estado.TryGetValue(clave, out var o) && o is NxInstancia inst && !((ConexionNx)inst.Nativo!).Cerrada) return inst;
        if (it.Host.ConexionesCaidas.Contains(nombre))
            throw it.Error("ErrorConexion", $"No se pudo conectar con «{nombre}»: servidor no responde.");
        ConexionNx c;
        if (nombre == "principal" && it.Host.ConexionPorDefecto != null)
        {
            var conn = it.Host.ConexionPorDefecto();
            c = new ConexionNx { Conn = conn, Dialecto = DialectoDe(conn), Descripcion = "principal" };
            if (conn.State != ConnectionState.Open)
            {
                try { conn.Open(); } catch (Exception e) { throw ErrorDe(it, e, null); }
                c.Propia = true;
            }
            else c.Propia = false;
            if (conn is SqliteConnection sq) SinAdjuntos(sq);
            it.Recursos.Add(c);
        }
        else
        {
            if (!it.Host.Conexiones.TryGetValue(nombre, out var url))
                throw it.Error("ErrorConexion", $"No hay ninguna conexión llamada «{nombre}» configurada en esta misión.");
            c = Abrir(it, url, nombre);
        }
        var r = Envolver(it, c);
        it.Estado[clave] = r;
        return r;
    }

    /// <summary>
    /// Barrera real del sandbox SQLite: con el límite de bases adjuntas a 0, el propio SQLite rechaza
    /// ATTACH y VACUUM INTO (que adjunta internamente la base de destino) aunque el SQL vaya camuflado
    /// con comentarios o comillas que engañen al filtro de texto <see cref="Peligroso"/>.
    /// </summary>
    private static void SinAdjuntos(SqliteConnection conn)
    {
        try { SQLitePCL.raw.sqlite3_limit(conn.Handle, 7 /* SQLITE_LIMIT_ATTACHED */, 0); } catch { }
    }

    private static Dialecto DialectoDe(DbConnection c) => c switch
    {
        NpgsqlConnection => Dialecto.Postgres,
        MySqlConnection => Dialecto.Mysql,
        _ => Dialecto.Sqlite,
    };

    /// <summary>Abre una conexión a partir de una URL sqlite://, postgres:// o mysql://.</summary>
    public static ConexionNx Abrir(Interprete it, string url, string? nombre)
    {
        foreach (var caida in it.Host.ConexionesCaidas)
            if (it.Host.Conexiones.TryGetValue(caida, out var u) && u == url)
                throw it.Error("ErrorConexion", $"No se pudo conectar con «{caida}»: servidor no responde.");
        var c = new ConexionNx { Descripcion = nombre ?? url };
        try
        {
            if (url.StartsWith("sqlite:", StringComparison.OrdinalIgnoreCase))
            {
                var ruta = url["sqlite:".Length..].TrimStart('/');
                if (url.StartsWith("sqlite:///", StringComparison.Ordinal))
                    throw it.Error("ErrorSeguridad", "Las rutas absolutas no están permitidas: usa sqlite://archivo.db (relativo a la carpeta de la misión).");
                // «;» o «=» en la ruta permitirían colar otra clave «Data Source=» en la cadena de conexión
                if (ruta.IndexOfAny(new[] { ';', '=', '\0' }) >= 0)
                    throw it.Error("ErrorSeguridad", "La ruta de la base SQLite no puede contener «;» ni «=».");
                string fuente = ruta is ":memory:" or "memoria" or "" ? ":memory:" : Stdlib.RutaSegura(it, ruta);
                if (fuente != ":memory:") Directory.CreateDirectory(Path.GetDirectoryName(fuente)!);
                var csb = new SqliteConnectionStringBuilder
                {
                    DataSource = fuente, Pooling = false, ForeignKeys = true, DefaultTimeout = 5,
                };
                var conn = new SqliteConnection(csb.ConnectionString);
                conn.Open();
                SinAdjuntos(conn);
                // Tope de tamaño de la base (como la cuota de la carpeta): sin él, un INSERT … randomblob() en un
                // WITH RECURSIVE llenaba el disco en los 20 s que dura una sentencia. SQLite responde «database or
                // disk is full». No reduce una base que ya fuera más grande: solo impide que crezca más.
                using (var tope = conn.CreateCommand())
                {
                    tope.CommandText = "PRAGMA page_size";
                    var pagina = Convert.ToInt64(tope.ExecuteScalar() ?? 4096L);
                    tope.CommandText = $"PRAGMA max_page_count = {Stdlib.CuotaCarpeta / Math.Max(512, pagina)}";
                    tope.ExecuteNonQuery();
                }
                c.Conn = conn; c.Dialecto = Dialecto.Sqlite;
            }
            else if (url.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            {
                var (h, p, u, pw, dbn) = Partes(it, url, 5432);
                var csb = new NpgsqlConnectionStringBuilder
                {
                    Host = h, Port = p, Username = u, Password = pw, Database = dbn,
                    Timeout = 3, CommandTimeout = 15, Pooling = false,
                };
                var conn = new NpgsqlConnection(csb.ConnectionString);
                conn.Open();
                c.Conn = conn; c.Dialecto = Dialecto.Postgres;
            }
            else if (url.StartsWith("mysql://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("mariadb://", StringComparison.OrdinalIgnoreCase))
            {
                var (h, p, u, pw, dbn) = Partes(it, url, 3306);
                var csb = new MySqlConnectionStringBuilder
                {
                    Server = h, Port = (uint)p, UserID = u, Password = pw, Database = dbn,
                    ConnectionTimeout = 3, DefaultCommandTimeout = 15, Pooling = false, AllowLoadLocalInfile = false, ConvertZeroDateTime = true, AllowPublicKeyRetrieval = true, SslMode = MySqlSslMode.Disabled,
                };
                var conn = new MySqlConnection(csb.ConnectionString);
                conn.Open();
                using (var modo = conn.CreateCommand()) { modo.CommandText = "SET SESSION sql_mode = CONCAT(@@sql_mode, ',PIPES_AS_CONCAT')"; modo.ExecuteNonQuery(); }
                c.Conn = conn; c.Dialecto = Dialecto.Mysql;
            }
            else throw it.Error("ErrorValor", $"URL de conexión no reconocida: «{url}». Usa sqlite://archivo.db, postgres://usuario:clave@127.0.0.1:5432/base o mysql://usuario:clave@127.0.0.1:3306/base.");
        }
        catch (NexoError) { throw; }
        catch (Exception e) { throw ErrorDe(it, e, null, conexion: true); }
        // Las conexiones cerradas ya no cuentan; un bucle que abre sin cerrar agotaría el servidor compartido.
        it.Recursos.RemoveAll(r => r is ConexionNx { Cerrada: true });
        if (it.Recursos.Count(r => r is ConexionNx) >= MaxConexiones)
        {
            c.Dispose();
            throw it.Error("ErrorConexion", $"Demasiadas conexiones abiertas a la vez (máximo {MaxConexiones}). Reutiliza la conexión o llama a c.cerrar().");
        }
        it.Recursos.Add(c);
        return c;
    }

    private static (string, int, string, string, string) Partes(Interprete it, string url, int puertoDef)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) throw it.Error("ErrorValor", $"URL de conexión mal formada: «{url}».");
        var host = uri.Host.Trim('[', ']');
        if (!it.Host.HostsPermitidos.Contains(host))
            throw it.Error("ErrorSeguridad", $"Solo se permite conectar a servidores locales (127.0.0.1 / localhost), no a «{host}».");
        var ui = uri.UserInfo.Split(':', 2);
        var usuario = Uri.UnescapeDataString(ui[0]);
        if (it.Host.UsuariosBdPermitidos is { } permitidos && !permitidos.Contains(usuario))
            throw it.Error("ErrorSeguridad",
                $"Los programas Nexo entran al servidor con el usuario de la aplicación ({string.Join(", ", permitidos)}), " +
                $"no con «{usuario}»: usa la DB_URL del .env (entorno.requerir(\"DB_URL\")).");
        return (host, uri.Port > 0 ? uri.Port : puertoDef, usuario, ui.Length > 1 ? Uri.UnescapeDataString(ui[1]) : "", uri.AbsolutePath.Trim('/'));
    }

    public static string NombreMotor(Dialecto d) => d switch { Dialecto.Postgres => "postgres", Dialecto.Mysql => "mysql", _ => "sqlite" };

    // ───────────────────────── objeto Conexion ─────────────────────────

    private static NxClase ClaseConexion(Interprete it)
    {
        if (it.Estado.TryGetValue("db.Conexion", out var o)) return (NxClase)o;
        var c = it.ClaseNativa("Conexion", null, "Las conexiones se crean con db.conectar(url).");
        static ConexionNx C(Interprete it, object? self)
        {
            var cx = (ConexionNx)((NxInstancia)self!).Nativo!;
            if (cx.Cerrada) throw it.Error("ErrorConexion", "La conexión está cerrada.");
            return cx;
        }
        c.Nativo("consultar", (it2, s, a) => Ejecutar(it2, C(it2, s), a.Str(0, "sql"), a.Get(1, "parametros"), Modo.Filas));
        c.Nativo("uno", (it2, s, a) => Ejecutar(it2, C(it2, s), a.Str(0, "sql"), a.Get(1, "parametros"), Modo.Uno));
        c.Nativo("valor", (it2, s, a) => Ejecutar(it2, C(it2, s), a.Str(0, "sql"), a.Get(1, "parametros"), Modo.Valor));
        c.Nativo("ejecutar", (it2, s, a) => Ejecutar(it2, C(it2, s), a.Str(0, "sql"), a.Get(1, "parametros"), Modo.Ejecutar));
        c.Nativo("insertar_id", (it2, s, _) => UltimoId(it2, C(it2, s)));
        c.Nativo("iniciar", (it2, s, _) => { Iniciar(it2, C(it2, s)); return null; });
        c.Nativo("confirmar", (it2, s, _) => { Confirmar(it2, C(it2, s)); return null; });
        c.Nativo("revertir", (it2, s, _) => { Revertir(it2, C(it2, s)); return null; });
        c.Nativo("en_transaccion", (it2, s, _) => C(it2, s).Tx != null);
        c.Nativo("transaccion", (it2, s, a) => Transaccion(it2, C(it2, s), a.Fun(0, "funcion"), s));
        c.Nativo("tablas", (it2, s, _) => Tablas(it2, C(it2, s)));
        c.Nativo("preparar", (it2, s, a) =>
        {
            var cx = C(it2, s);
            var sql = a.Str(0, "sql");
            var st = it2.Nuevo(ClaseSentencia(it2), (cx, sql));
            st["sql"] = sql;
            return st;
        });
        c.Nativo("cerrar", (it2, s, _) => { ((ConexionNx)((NxInstancia)s!).Nativo!).Dispose(); return null; });
        c.Nativo("__texto", (it2, s, _) => $"<Conexion {((NxInstancia)s!)["motor"]}>");
        it.Estado["db.Conexion"] = c;
        return c;
    }

    private static NxClase ClaseSentencia(Interprete it)
    {
        if (it.Estado.TryGetValue("db.Sentencia", out var o)) return (NxClase)o;
        var c = it.ClaseNativa("Sentencia", null, "Las sentencias preparadas se crean con conexion.preparar(sql).");
        static (ConexionNx, string) S(object? self) => ((ConexionNx, string))((NxInstancia)self!).Nativo!;
        c.Nativo("ejecutar", (it2, s, a) => { var (cx, sql) = S(s); return Ejecutar(it2, cx, sql, a.Get(0, "parametros"), Modo.Ejecutar); });
        c.Nativo("consultar", (it2, s, a) => { var (cx, sql) = S(s); return Ejecutar(it2, cx, sql, a.Get(0, "parametros"), Modo.Filas); });
        c.Nativo("uno", (it2, s, a) => { var (cx, sql) = S(s); return Ejecutar(it2, cx, sql, a.Get(0, "parametros"), Modo.Uno); });
        c.Nativo("valor", (it2, s, a) => { var (cx, sql) = S(s); return Ejecutar(it2, cx, sql, a.Get(0, "parametros"), Modo.Valor); });
        it.Estado["db.Sentencia"] = c;
        return c;
    }

    public static NxInstancia Envolver(Interprete it, ConexionNx cx)
    {
        var inst = it.Nuevo(ClaseConexion(it), cx);
        inst["motor"] = NombreMotor(cx.Dialecto);
        return inst;
    }

    public static ConexionNx? DeValor(object? v) => v is NxInstancia { Nativo: ConexionNx c } ? c : null;

    // ───────────────────────── ejecución ─────────────────────────

    public const int MaxConexiones = 16;
    /// <summary>Tiempo máximo de una sentencia SQLite (las de PostgreSQL/MySQL ya tienen CommandTimeout).</summary>
    public const int SegundosMaxSqlite = 20;

    // VACUUM [esquema] INTO 'archivo' escribe una copia de la base en cualquier ruta: se bloquea en todas sus formas.
    private static readonly Regex Peligroso = new(@"\b(ATTACH|DETACH)\b|\bVACUUM\b[^;]*\bINTO\b|\bload_extension\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static object? Ejecutar(Interprete it, ConexionNx c, string sql, object? parametros, Modo modo, List<string>? registro = null)
    {
        var texto = sql.Trim();
        var reg = texto + (parametros is NxLista or NxDict ? "  -- parámetros: " + it.Repr(parametros) : "");
        it.SqlEjecutado.Add(reg);
        registro?.Add(reg);
        if (c.Dialecto == Dialecto.Sqlite && Peligroso.IsMatch(QuitarComentarios(QuitarLiterales(sql))))
            throw it.Error("ErrorSeguridad", "ATTACH, VACUUM INTO y load_extension están deshabilitados en el sandbox.");
        it.Paso();
        using var cmd = c.Conn.CreateCommand();
        cmd.Transaction = c.Tx;
        // SQL escrito al estilo SQLite (AUTOINCREMENT, INSERT OR IGNORE, datetime('now')…) también funciona en PostgreSQL/MySQL
        cmd.CommandText = Traducir(it, SQLQuest.Services.Nexo.TraductorSql.TraducirEjecucion(sql, c.Dialecto), parametros, cmd);
        // SQLite no tiene tiempo máximo por sentencia: «Detener» o el límite interrumpen la consulta (sqlite3_interrupt).
        using var limite = c.Dialecto == Dialecto.Sqlite
            ? CancellationTokenSource.CreateLinkedTokenSource(it.Host.Cancelacion) : null;
        limite?.CancelAfter(TimeSpan.FromSeconds(SegundosMaxSqlite));
        // SqliteCommand.Cancel() no hace nada: se usa sqlite3_interrupt sobre la conexión
        using var alCancelar = limite?.Token.Register(() =>
        {
            try { if (c.Conn is SqliteConnection sc && sc.Handle is { } h) SQLitePCL.raw.sqlite3_interrupt(h); } catch { }
        });
        try
        {
            switch (modo)
            {
                case Modo.Ejecutar:
                    return (long)cmd.ExecuteNonQuery();
                case Modo.Valor:
                    {
                        using var r = cmd.ExecuteReader();
                        return r.Read() && r.FieldCount > 0 ? DesdeDb(r.GetValue(0)) : null;
                    }
                default:
                    {
                        using var r = cmd.ExecuteReader();
                        var filas = new NxLista();
                        var nombres = Enumerable.Range(0, r.FieldCount).Select(r.GetName).ToArray();
                        while (r.Read())
                        {
                            var d = new NxDict();
                            for (int i = 0; i < nombres.Length; i++) d.Items[nombres[i]] = DesdeDb(r.GetValue(i));
                            if (modo == Modo.Uno) return d;
                            filas.Items.Add(d);
                            if (filas.Items.Count > 100_000) throw it.Error("ErrorDB", "La consulta devolvió demasiadas filas (más de 100 000). Usa LIMIT.");
                            if ((filas.Items.Count & 255) == 0) it.Paso();
                        }
                        return modo == Modo.Uno ? null : filas;
                    }
            }
        }
        catch (NexoError) { throw; }
        catch (Exception) when (limite?.IsCancellationRequested == true)
        {
            throw it.Host.Cancelacion.IsCancellationRequested
                ? it.Error("ErrorDB", "Consulta interrumpida: ejecución cancelada por el usuario.")
                : it.Error("ErrorDB", $"La consulta tardó más de {SegundosMaxSqlite} s y se interrumpió (¿un WITH RECURSIVE sin condición de parada?).");
        }
        catch (Exception e) when (e is DbException or InvalidOperationException)
        {
            throw ErrorDe(it, e, texto);
        }
    }

    public static NexoError ErrorDe(Interprete it, Exception e, string? sql, bool conexion = false)
    {
        bool integridad = e switch
        {
            SqliteException se => se.SqliteErrorCode == 19,
            PostgresException pe => pe.SqlState.StartsWith("23", StringComparison.Ordinal),
            MySqlException me => (int)me.ErrorCode is 1062 or 1451 or 1452 or 1048 or 1216 or 1217 or 3819 or 1364 or 1557,
            _ => false,
        };
        bool esConexion = conexion || e switch
        {
            PostgresException => false,
            NpgsqlException => true,
            MySqlException me => (int)me.ErrorCode is 1042 or 2002 or 2003 or 1045 or 1049,
            _ => false,
        };
        var msg = e.Message;
        if (e is PostgresException p) msg = $"{p.MessageText} (SQLSTATE {p.SqlState})";
        var err = it.Error(integridad ? "ErrorIntegridad" : esConexion ? "ErrorConexion" : "ErrorDB", msg);
        if (sql != null) err.Valor["sql"] = sql;
        return err;
    }

    private static string QuitarLiterales(string sql) => Regex.Replace(sql, @"'([^']|'')*'", "''");
    private static string QuitarComentarios(string sql) => Regex.Replace(sql, @"/\*[\s\S]*?(\*/|$)|--[^\n]*", " ");

    /// <summary>Traduce los marcadores «?» y «:nombre» a parámetros del driver y los añade al comando.</summary>
    public static string Traducir(Interprete it, string sql, object? parametros, DbCommand cmd)
    {
        var sb = new StringBuilder(sql.Length + 16);
        int n = 0;
        var lista = parametros as NxLista;
        var dict = parametros as NxDict;
        if (parametros != null && lista == null && dict == null)
            throw it.Error("ErrorTipo", $"Los parámetros SQL deben ser una lista [..] (para «?») o un diccionario {{..}} (para «:nombre»), no {Interprete.TipoDe(parametros)}.");
        var usados = new HashSet<string>();
        for (int i = 0; i < sql.Length; i++)
        {
            char ch = sql[i];
            if (ch is '\'' or '"' or '`')
            {
                int j = i + 1;
                while (j < sql.Length)
                {
                    if (sql[j] == ch) { if (j + 1 < sql.Length && sql[j + 1] == ch) { j += 2; continue; } break; }
                    j++;
                }
                sb.Append(sql, i, Math.Min(j + 1, sql.Length) - i);
                i = j;
                continue;
            }
            if (ch == '-' && i + 1 < sql.Length && sql[i + 1] == '-')
            {
                int j = sql.IndexOf('\n', i);
                if (j < 0) j = sql.Length - 1;
                sb.Append(sql, i, j - i + 1);
                i = j;
                continue;
            }
            if (ch == '/' && i + 1 < sql.Length && sql[i + 1] == '*')
            {
                int j = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
                j = j < 0 ? sql.Length - 1 : j + 1;
                sb.Append(sql, i, j - i + 1);
                i = j;
                continue;
            }
            if (ch == '?' && (i + 1 >= sql.Length || sql[i + 1] is not ('|' or '&')))
            {
                if (lista == null)
                    throw it.Error("ErrorDB", dict != null
                        ? "La consulta usa «?» pero los parámetros son un diccionario: usa «:nombre» o pasa una lista."
                        : "La consulta tiene marcadores «?» pero no se pasaron parámetros.");
                if (n >= lista.Items.Count)
                    throw it.Error("ErrorDB", $"La consulta tiene más marcadores «?» que parámetros (se pasaron {lista.Items.Count}).");
                var nombre = "@p" + (n + 1);
                AgregarParam(it, cmd, nombre, lista.Items[n]);
                n++;
                sb.Append(nombre);
                continue;
            }
            if (ch == ':' && dict != null && i + 1 < sql.Length && (char.IsLetter(sql[i + 1]) || sql[i + 1] == '_')
                && (i == 0 || sql[i - 1] != ':'))
            {
                int j = i + 1;
                while (j < sql.Length && (char.IsLetterOrDigit(sql[j]) || sql[j] == '_')) j++;
                var nombre = sql.Substring(i + 1, j - i - 1);
                if (!dict.Items.TryGetValue(nombre, out var v))
                    throw it.Error("ErrorDB", $"Falta el parámetro «:{nombre}» en el diccionario de parámetros.");
                if (usados.Add(nombre)) AgregarParam(it, cmd, "@" + nombre, v);
                sb.Append('@').Append(nombre);
                i = j - 1;
                continue;
            }
            sb.Append(ch);
        }
        if (lista != null && n < lista.Items.Count)
            throw it.Error("ErrorDB", $"Se pasaron {lista.Items.Count} parámetros pero la consulta solo tiene {n} marcadores «?».");
        return sb.ToString();
    }

    private static void AgregarParam(Interprete it, DbCommand cmd, string nombre, object? v)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = nombre;
        p.Value = v switch
        {
            null => DBNull.Value,
            long or double or string or bool => v,
            NxLista or NxDict => Stdlib.AJson(it, v),
            NxInstancia inst when inst.Campos.TryGetValue("id", out var id) => id ?? DBNull.Value,
            _ => throw it.Error("ErrorTipo", $"No se puede usar un valor de tipo {Interprete.TipoDe(v)} como parámetro SQL."),
        };
        cmd.Parameters.Add(p);
    }

    public static object? DesdeDb(object? v) => v switch
    {
        null or DBNull => null,
        long l => l,
        int i => (long)i,
        short s => (long)s,
        byte b => (long)b,
        sbyte sb => (long)sb,
        uint ui => (long)ui,
        ushort us => (long)us,
        ulong ul => ul <= long.MaxValue ? (object)(long)ul : (double)ul,
        decimal d => (double)d,
        double d => d,
        float f => (double)f,
        string s => s,
        bool b => b,
        DateTime dt => dt.TimeOfDay == TimeSpan.Zero && dt.Kind == DateTimeKind.Unspecified ? dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset dto => dto.ToString("yyyy-MM-dd HH:mm:sszzz", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        TimeOnly t => t.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
        TimeSpan ts => ts.ToString(),
        byte[] bytes => Convert.ToBase64String(bytes),
        Guid g => g.ToString(),
        _ => Convert.ToString(v, CultureInfo.InvariantCulture),
    };

    public static object? UltimoId(Interprete it, ConexionNx c)
    {
        var sql = c.Dialecto switch
        {
            Dialecto.Postgres => "SELECT lastval()",
            Dialecto.Mysql => "SELECT LAST_INSERT_ID()",
            _ => "SELECT last_insert_rowid()",
        };
        try
        {
            using var cmd = c.Conn.CreateCommand();
            cmd.Transaction = c.Tx;
            cmd.CommandText = sql;
            return DesdeDb(cmd.ExecuteScalar());
        }
        catch (DbException) { return null; }
    }

    public static void Iniciar(Interprete it, ConexionNx c)
    {
        if (c.Tx != null) throw it.Error("ErrorDB", "Ya hay una transacción abierta: confírmala o revértela antes de iniciar otra.");
        it.SqlEjecutado.Add("BEGIN");
        try { c.Tx = c.Conn.BeginTransaction(); }
        catch (Exception e) when (e is DbException or InvalidOperationException) { throw ErrorDe(it, e, "BEGIN"); }
    }

    public static void Confirmar(Interprete it, ConexionNx c)
    {
        if (c.Tx == null) throw it.Error("ErrorDB", "No hay ninguna transacción abierta que confirmar.");
        it.SqlEjecutado.Add("COMMIT");
        try { c.Tx.Commit(); }
        catch (Exception e) when (e is DbException or InvalidOperationException) { throw ErrorDe(it, e, "COMMIT"); }
        finally { c.Tx.Dispose(); c.Tx = null; }
    }

    public static void Revertir(Interprete it, ConexionNx c)
    {
        if (c.Tx == null) throw it.Error("ErrorDB", "No hay ninguna transacción abierta que revertir.");
        it.SqlEjecutado.Add("ROLLBACK");
        try { c.Tx.Rollback(); }
        catch (Exception e) when (e is DbException or InvalidOperationException) { throw ErrorDe(it, e, "ROLLBACK"); }
        finally { c.Tx.Dispose(); c.Tx = null; }
    }

    public static object? Transaccion(Interprete it, ConexionNx c, object fn, object? argumento)
    {
        if (c.Tx != null) return Interprete.Aridad(fn) >= 1 ? it.Llamar(fn, argumento) : it.Llamar(fn);
        Iniciar(it, c);
        object? r;
        try
        {
            r = Interprete.Aridad(fn) >= 1 ? it.Llamar(fn, argumento) : it.Llamar(fn);
        }
        catch (NexoError)
        {
            if (c.Tx != null) Revertir(it, c);
            throw;
        }
        catch (NexoAbortar)
        {
            try { c.Tx?.Rollback(); } catch { }
            c.Tx = null;
            throw;
        }
        if (c.Tx != null) Confirmar(it, c);
        return r;
    }

    public static NxLista Tablas(Interprete it, ConexionNx c)
    {
        var sql = c.Dialecto switch
        {
            Dialecto.Postgres => "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' ORDER BY table_name",
            Dialecto.Mysql => "SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE() ORDER BY table_name",
            _ => "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite\\_%' ESCAPE '\\' ORDER BY name",
        };
        var filas = (NxLista)Ejecutar(it, c, sql, null, Modo.Filas)!;
        return new NxLista(filas.Items.Select(f => ((NxDict)f!).Items.Values.First()));
    }
}
