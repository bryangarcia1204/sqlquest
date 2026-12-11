// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace SQLQuest.Services.Redis;

/// <summary>Error devuelto por Redis (respuesta "-ERR ...").</summary>
public sealed class RedisError : Exception
{
    public RedisError(string message) : base(message) { }
}

/// <summary>
/// Contrato mínimo de un servidor Redis. Los valores devueltos siguen el modelo RESP:
/// string (bulk/simple), long (entero), null (nil) o List&lt;object?&gt; (array).
/// Los errores se lanzan como <see cref="RedisError"/>.
/// </summary>
public interface IRedisBackend : IDisposable
{
    /// <summary>Descripción para la consola: "redis 7.x en 127.0.0.1:56379" o "emulador interno".</summary>
    string Descripcion { get; }
    object? Ejecutar(params string[] args);
}

/// <summary>Utilidades para formatear respuestas como lo hace redis-cli.</summary>
public static class RedisFormato
{
    /// <summary>Formatea una respuesta igual que redis-cli (1) "a", (integer) 3, (nil)...</summary>
    public static string ComoCli(object? valor, string sangria = "")
    {
        switch (valor)
        {
            case null: return "(nil)";
            case long l: return $"(integer) {l}";
            case string s when s == "OK" || s == "PONG" || s == "QUEUED": return s;
            case string s: return "\"" + s + "\"";
            case List<object?> lista:
                if (lista.Count == 0) return "(empty array)";
                var sb = new StringBuilder();
                for (var i = 0; i < lista.Count; i++)
                {
                    var prefijo = $"{i + 1}) ";
                    var interno = ComoCli(lista[i], sangria + new string(' ', prefijo.Length));
                    sb.Append(i == 0 ? "" : sangria).Append(prefijo).Append(interno);
                    if (i < lista.Count - 1) sb.Append('\n');
                }
                return sb.ToString();
            default: return valor.ToString() ?? "";
        }
    }

    /// <summary>Aplana una respuesta a filas de una columna (para validar objetivos).</summary>
    public static List<string[]> ComoFilas(object? valor) => valor switch
    {
        null => new List<string[]> { new[] { "NULL" } },
        List<object?> lista => lista.Select(v => new[] { v is List<object?> ? ComoCli(v) : v?.ToString() ?? "NULL" }).ToList(),
        _ => new List<string[]> { new[] { valor.ToString() ?? "NULL" } }
    };

    /// <summary>Divide una línea de redis-cli respetando comillas simples y dobles.</summary>
    public static List<string> Tokenizar(string linea)
    {
        var res = new List<string>();
        var sb = new StringBuilder();
        var comilla = '\0';
        var hayToken = false;
        for (var i = 0; i < linea.Length; i++)
        {
            var c = linea[i];
            if (comilla != '\0')
            {
                if (c == '\\' && comilla == '"' && i + 1 < linea.Length)
                {
                    var n = linea[++i];
                    sb.Append(n switch { 'n' => '\n', 't' => '\t', _ => n });
                }
                else if (c == comilla) comilla = '\0';
                else sb.Append(c);
                continue;
            }
            if (c is '"' or '\'') { comilla = c; hayToken = true; continue; }
            if (char.IsWhiteSpace(c))
            {
                if (hayToken) { res.Add(sb.ToString()); sb.Clear(); hayToken = false; }
                continue;
            }
            sb.Append(c);
            hayToken = true;
        }
        if (hayToken) res.Add(sb.ToString());
        return res;
    }
}

/// <summary>Cliente RESP2 mínimo y sin dependencias para un Redis real (contenedor Docker).</summary>
public sealed class RedisRespClient : IRedisBackend
{
    private const int EsperaNormalMs = 5000;
    private const int EsperaBloqueoMaxSeg = 60;

    private readonly string _host;
    private readonly int _puerto;
    private readonly string? _password;
    private readonly int _timeoutConexionMs;
    private TcpClient _tcp = null!;
    private NetworkStream _stream = null!;
    private BufferedStream _lector = null!;
    /// <summary>La conexión quedó a medias (timeout, corte): no se puede reutilizar sin desfasar las respuestas.</summary>
    private bool _rota;
    /// <summary>Base lógica elegida con SELECT, para recuperarla al reconectar.</summary>
    private string _base = "0";

    public string Descripcion { get; }

    public RedisRespClient(string host, int puerto, string? password = null, int timeoutMs = 3000)
    {
        _host = host; _puerto = puerto; _password = password; _timeoutConexionMs = timeoutMs;
        Conectar();
        Descripcion = $"Redis real en {host}:{puerto}";
    }

    private void Conectar()
    {
        var tcp = new TcpClient();
        try
        {
            // Wait lanza AggregateException si Redis rechaza la conexión: antes se escapaba sin liberar el socket
            var conexion = tcp.ConnectAsync(_host, _puerto);
            if (!conexion.Wait(_timeoutConexionMs) || !tcp.Connected) throw new IOException("tiempo de espera agotado");
        }
        catch (Exception e)
        {
            tcp.Dispose();
            var motivo = e is AggregateException ag ? ag.InnerException?.Message ?? ag.Message : e.Message;
            throw new IOException($"No se pudo conectar con Redis en {_host}:{_puerto} ({motivo}).");
        }
        tcp.ReceiveTimeout = EsperaNormalMs;
        tcp.SendTimeout = EsperaNormalMs;
        _tcp = tcp;
        _stream = tcp.GetStream();
        _lector = new BufferedStream(_stream);
        _rota = false;
        if (!string.IsNullOrEmpty(_password)) EjecutarUna(new[] { "AUTH", _password });
        if (_base != "0") EjecutarUna(new[] { "SELECT", _base });
    }

    public object? Ejecutar(params string[] args)
    {
        if (_rota)
        {
            try { _tcp.Dispose(); } catch { /* ya estaba cerrada */ }
            Conectar();
        }
        var r = EjecutarUna(args);
        if (args.Length == 2 && args[0].Equals("SELECT", StringComparison.OrdinalIgnoreCase)) _base = args[1];
        return r;
    }

    private object? EjecutarUna(string[] args)
    {
        var sb = new StringBuilder();
        sb.Append('*').Append(args.Length).Append("\r\n");
        foreach (var a in args)
        {
            var bytes = Encoding.UTF8.GetByteCount(a);
            sb.Append('$').Append(bytes).Append("\r\n").Append(a).Append("\r\n");
        }
        var datos = Encoding.UTF8.GetBytes(sb.ToString());
        _tcp.ReceiveTimeout = EsperaBloqueoMs(args) ?? EsperaNormalMs;
        try
        {
            _stream.Write(datos, 0, datos.Length);
            _stream.Flush();
            return Leer();
        }
        catch (RedisError) { throw; }   // respuesta completa de error: la conexión sigue sincronizada
        catch
        {
            // Timeout o corte a mitad: la respuesta pendiente llegaría después y se tomaría como la del
            // comando siguiente. La conexión se descarta y la próxima orden abre otra.
            _rota = true;
            throw;
        }
        finally
        {
            if (!_rota) _tcp.ReceiveTimeout = EsperaNormalMs;
        }
    }

    /// <summary>
    /// Espera de lectura para los comandos que bloquean en el servidor (BRPOP cola 5 tarda 5 s a propósito).
    /// Con timeout 0 (esperar siempre) o muy largo se espera como mucho 60 s; luego la conexión se descarta y
    /// Redis deja de esperar por ese cliente.
    /// </summary>
    internal static int? EsperaBloqueoMs(string[] args)
    {
        if (args.Length == 0) return null;
        var cmd = args[0].ToUpperInvariant();
        double? segundos = null;
        switch (cmd)
        {
            case "BLPOP": case "BRPOP": case "BZPOPMIN": case "BZPOPMAX": case "BRPOPLPUSH": case "BLMOVE":
                if (args.Length >= 2 && double.TryParse(args[^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var t)) segundos = t;
                break;
            case "BLMPOP": case "BZMPOP":
                if (args.Length >= 2 && double.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var t2)) segundos = t2;
                break;
            case "XREAD": case "XREADGROUP":
                for (var i = 1; i + 1 < args.Length; i++)
                    if (args[i].Equals("BLOCK", StringComparison.OrdinalIgnoreCase) &&
                        double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var ms)) { segundos = ms / 1000; break; }
                break;
            case "WAIT": case "WAITAOF":
                if (args.Length >= 3 && double.TryParse(args[^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var ms2)) segundos = ms2 / 1000;
                break;
        }
        if (segundos is not { } seg || seg < 0) return null;
        if (seg == 0 || seg > EsperaBloqueoMaxSeg) seg = EsperaBloqueoMaxSeg;
        return (int)(seg * 1000) + EsperaNormalMs;
    }

    private object? Leer()
    {
        var tipo = _lector.ReadByte();
        if (tipo < 0) throw new IOException("Redis cerró la conexión.");
        var linea = LeerLinea();
        switch ((char)tipo)
        {
            case '+': return linea;
            case '-': throw new RedisError(linea);
            case ':': return long.Parse(linea, CultureInfo.InvariantCulture);
            case '$':
            {
                var n = int.Parse(linea, CultureInfo.InvariantCulture);
                if (n < 0) return null;
                var buffer = new byte[n];
                var leidos = 0;
                while (leidos < n)
                {
                    // Read devuelve 0 si Redis cierra la conexión a mitad: sin esto el bucle no terminaba nunca
                    var r = _lector.Read(buffer, leidos, n - leidos);
                    if (r <= 0) throw new IOException("Redis cerró la conexión a mitad de una respuesta.");
                    leidos += r;
                }
                LeerLinea();
                return Encoding.UTF8.GetString(buffer);
            }
            case '*':
            {
                var n = int.Parse(linea, CultureInfo.InvariantCulture);
                if (n < 0) return null;
                var lista = new List<object?>(n);
                for (var i = 0; i < n; i++)
                {
                    try { lista.Add(Leer()); }
                    catch (RedisError e) { lista.Add("(error) " + e.Message); }
                }
                return lista;
            }
            default: throw new IOException("Respuesta RESP desconocida: " + (char)tipo + linea);
        }
    }

    private string LeerLinea()
    {
        var sb = new StringBuilder();
        while (true)
        {
            var b = _lector.ReadByte();
            if (b < 0) throw new IOException("Redis cerró la conexión.");
            if (b == '\r') { _lector.ReadByte(); break; }
            sb.Append((char)b);
        }
        return sb.ToString();
    }

    public void Dispose()
    {
        try { _tcp.Dispose(); } catch { /* sin efecto */ }
    }
}

/// <summary>
/// Emulador Redis en memoria (sandbox propio del juego cuando Docker no está disponible).
/// Implementa los comandos que se enseñan en la etapa Redis con la misma semántica
/// observable: strings, hashes, listas, sets, sorted sets, TTL, streams básicos y pub/sub ficticio.
/// Es compartido por proceso por número de base (SELECT n), como un servidor real.
/// </summary>
public sealed class RedisEmulador : IRedisBackend
{
    private sealed class Entrada
    {
        public object Valor = "";
        public DateTime? Expira;
    }

    private static readonly Dictionary<int, Dictionary<string, Entrada>> Bases = new();
    private static readonly object Cerrojo = new();
    private int _db;

    public string Descripcion => "emulador Redis interno (sandbox SQLQuest)";

    private Dictionary<string, Entrada> Datos
    {
        get
        {
            if (!Bases.TryGetValue(_db, out var d)) Bases[_db] = d = new Dictionary<string, Entrada>(StringComparer.Ordinal);
            return d;
        }
    }

    public void Dispose() { }

    /// <summary>Vacía todas las bases (reinicio de misión).</summary>
    public static void Reiniciar()
    {
        lock (Cerrojo) Bases.Clear();
    }

    public object? Ejecutar(params string[] args)
    {
        if (args.Length == 0) throw new RedisError("ERR empty command");
        try
        {
            lock (Cerrojo) return EjecutarInterno(args[0].ToUpperInvariant(), args.Skip(1).ToArray());
        }
        // a una opción le falta su valor («SET k v EX»): Redis responde «syntax error». Antes la excepción
        // se tomaba por un fallo de la conexión y la terminal decía «Conexión con Redis perdida».
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentOutOfRangeException)
        {
            throw new RedisError("ERR syntax error");
        }
    }

    private Entrada? Obtener(string clave)
    {
        if (!Datos.TryGetValue(clave, out var e)) return null;
        if (e.Expira is { } exp && exp <= DateTime.UtcNow)
        {
            Datos.Remove(clave);
            return null;
        }
        return e;
    }

    private T? Como<T>(string clave) where T : class
    {
        var e = Obtener(clave);
        if (e is null) return null;
        if (e.Valor is T t) return t;
        throw new RedisError("WRONGTYPE Operation against a key holding the wrong kind of value");
    }

    private T Crear<T>(string clave) where T : class, new()
    {
        var existente = Como<T>(clave);
        if (existente is not null) return existente;
        var nuevo = new T();
        Datos[clave] = new Entrada { Valor = nuevo };
        return nuevo;
    }

    private static void Aridad(string[] a, int minimo, string cmd)
    {
        if (a.Length < minimo) throw new RedisError($"ERR wrong number of arguments for '{cmd.ToLowerInvariant()}' command");
    }

    private static long Entero(string s)
    {
        if (!long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
            throw new RedisError("ERR value is not an integer or out of range");
        return n;
    }

    private static double Doble(string s)
    {
        if (s.Equals("+inf", StringComparison.OrdinalIgnoreCase) || s.Equals("inf", StringComparison.OrdinalIgnoreCase)) return double.PositiveInfinity;
        if (s.Equals("-inf", StringComparison.OrdinalIgnoreCase)) return double.NegativeInfinity;
        if (!double.TryParse(s.TrimStart('('), NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
            throw new RedisError("ERR value is not a valid float");
        return n;
    }

    private static string Num(double d) => d.ToString("0.#################", CultureInfo.InvariantCulture);

    private static (int, int) Rango(int cuenta, long ini, long fin)
    {
        if (ini < 0) ini = cuenta + ini;
        if (fin < 0) fin = cuenta + fin;
        ini = Math.Max(0, ini);
        fin = Math.Min(cuenta - 1, fin);
        return ((int)ini, (int)fin);
    }

    private object? EjecutarInterno(string cmd, string[] a)
    {
        switch (cmd)
        {
            case "PING": return a.Length > 0 ? a[0] : "PONG";
            case "ECHO": Aridad(a, 1, cmd); return a[0];
            case "SELECT": Aridad(a, 1, cmd); _db = (int)Entero(a[0]); return "OK";
            case "FLUSHDB": Datos.Clear(); return "OK";
            case "FLUSHALL": Bases.Clear(); return "OK";
            case "DBSIZE": return (long)Datos.Keys.Count(k => Obtener(k) is not null);
            case "SAVE": case "BGSAVE": case "BGREWRITEAOF": return cmd == "SAVE" ? "OK" : "Background saving started";
            case "LASTSAVE": return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            case "INFO": return "# Server\r\nredis_version:7.2.0-sqlquest-emulador\r\nredis_mode:standalone\r\n# Keyspace\r\ndb0:keys=" + Datos.Count;
            case "CONFIG":
                Aridad(a, 1, cmd);
                if (a[0].Equals("GET", StringComparison.OrdinalIgnoreCase) && a.Length > 1)
                    return new List<object?> { a[1], a[1].ToLowerInvariant() switch { "maxmemory-policy" => "noeviction", "appendonly" => "no", "save" => "3600 1 300 100 60 10000", _ => "" } };
                return "OK";
            case "CLIENT": return "OK";
            case "TIME":
            {
                var ahora = DateTimeOffset.UtcNow;
                return new List<object?> { ahora.ToUnixTimeSeconds().ToString(), (ahora.Millisecond * 1000L).ToString() };
            }

            // ---------- claves ----------
            case "DEL": case "UNLINK":
                Aridad(a, 1, cmd);
                return (long)a.Count(k => Obtener(k) is not null && Datos.Remove(k));
            case "EXISTS": Aridad(a, 1, cmd); return (long)a.Count(k => Obtener(k) is not null);
            case "TYPE":
            {
                Aridad(a, 1, cmd);
                var e = Obtener(a[0]);
                return e?.Valor switch
                {
                    null => "none",
                    string => "string",
                    Dictionary<string, string> => "hash",
                    List<string> => "list",
                    HashSet<string> => "set",
                    Dictionary<string, double> => "zset",
                    List<KeyValuePair<string, Dictionary<string, string>>> => "stream",
                    _ => "none"
                };
            }
            case "KEYS":
            {
                Aridad(a, 1, cmd);
                var rx = new Regex("^" + Regex.Escape(a[0]).Replace("\\*", ".*").Replace("\\?", ".") + "$");
                return Datos.Keys.ToList().Where(k => Obtener(k) is not null && rx.IsMatch(k)).OrderBy(k => k, StringComparer.Ordinal).Cast<object?>().ToList();
            }
            case "SCAN":
            {
                var patron = "*";
                for (var i = 1; i + 1 < a.Length; i++) if (a[i].Equals("MATCH", StringComparison.OrdinalIgnoreCase)) patron = a[i + 1];
                var claves = EjecutarInterno("KEYS", new[] { patron });
                return new List<object?> { "0", claves };
            }
            case "RENAME":
            {
                Aridad(a, 2, cmd);
                var e = Obtener(a[0]) ?? throw new RedisError("ERR no such key");
                Datos.Remove(a[0]);
                Datos[a[1]] = e;
                return "OK";
            }
            case "EXPIRE": case "PEXPIRE":
            {
                Aridad(a, 2, cmd);
                var e = Obtener(a[0]);
                if (e is null) return 0L;
                var n = Entero(a[1]);
                var nueva = DateTime.UtcNow.AddMilliseconds(cmd == "EXPIRE" ? n * 1000 : n);
                var op = a.Length > 2 ? a[2].ToUpperInvariant() : "";
                if (op == "NX" && e.Expira is not null) return 0L;
                if (op == "XX" && e.Expira is null) return 0L;
                if (op == "GT" && (e.Expira is null || nueva <= e.Expira)) return 0L;
                if (op == "LT" && e.Expira is not null && nueva >= e.Expira) return 0L;
                e.Expira = nueva;
                return 1L;
            }
            case "EXPIREAT":
            {
                Aridad(a, 2, cmd);
                var e = Obtener(a[0]);
                if (e is null) return 0L;
                e.Expira = DateTimeOffset.FromUnixTimeSeconds(Entero(a[1])).UtcDateTime;
                return 1L;
            }
            case "PERSIST":
            {
                Aridad(a, 1, cmd);
                var e = Obtener(a[0]);
                if (e?.Expira is null) return 0L;
                e.Expira = null;
                return 1L;
            }
            case "TTL": case "PTTL":
            {
                Aridad(a, 1, cmd);
                var e = Obtener(a[0]);
                if (e is null) return -2L;
                if (e.Expira is null) return -1L;
                var ms = (e.Expira.Value - DateTime.UtcNow).TotalMilliseconds;
                return cmd == "TTL" ? (long)Math.Round(ms / 1000.0, MidpointRounding.AwayFromZero) : (long)ms;
            }

            // ---------- strings ----------
            case "SET":
            {
                Aridad(a, 2, cmd);
                DateTime? expira = null;
                bool nx = false, xx = false, get = false;
                for (var i = 2; i < a.Length; i++)
                {
                    switch (a[i].ToUpperInvariant())
                    {
                        case "EX": { var n = Entero(a[++i]); if (n <= 0) throw new RedisError("ERR invalid expire time in 'set' command"); expira = DateTime.UtcNow.AddSeconds(n); break; }
                        case "PX": { var n = Entero(a[++i]); if (n <= 0) throw new RedisError("ERR invalid expire time in 'set' command"); expira = DateTime.UtcNow.AddMilliseconds(n); break; }
                        case "NX": nx = true; break;
                        case "XX": xx = true; break;
                        case "GET": get = true; break;
                        case "KEEPTTL": expira = Obtener(a[0])?.Expira; break;
                        default: throw new RedisError("ERR syntax error");
                    }
                }
                var previo = Obtener(a[0]);
                var anterior = previo?.Valor as string;
                if ((nx && previo is not null) || (xx && previo is null)) return get ? anterior : null;
                Datos[a[0]] = new Entrada { Valor = a[1], Expira = expira };
                return get ? anterior : "OK";
            }
            case "SETNX":
                Aridad(a, 2, cmd);
                if (Obtener(a[0]) is not null) return 0L;
                Datos[a[0]] = new Entrada { Valor = a[1] };
                return 1L;
            case "SETEX":
                Aridad(a, 3, cmd);
                Datos[a[0]] = new Entrada { Valor = a[2], Expira = DateTime.UtcNow.AddSeconds(Entero(a[1])) };
                return "OK";
            case "GET": Aridad(a, 1, cmd); return Como<string>(a[0]);
            case "GETDEL": { Aridad(a, 1, cmd); var v = Como<string>(a[0]); Datos.Remove(a[0]); return v; }
            case "GETSET": { Aridad(a, 2, cmd); var v = Como<string>(a[0]); Datos[a[0]] = new Entrada { Valor = a[1] }; return v; }
            case "MSET":
                Aridad(a, 2, cmd);
                for (var i = 0; i + 1 < a.Length; i += 2) Datos[a[i]] = new Entrada { Valor = a[i + 1] };
                return "OK";
            case "MGET": Aridad(a, 1, cmd); return a.Select(k => (object?)(Obtener(k)?.Valor as string)).ToList();
            case "APPEND":
            {
                Aridad(a, 2, cmd);
                var v = (Como<string>(a[0]) ?? "") + a[1];
                var e = Obtener(a[0]);
                Datos[a[0]] = new Entrada { Valor = v, Expira = e?.Expira };
                return (long)v.Length;
            }
            case "STRLEN": Aridad(a, 1, cmd); return (long)(Como<string>(a[0])?.Length ?? 0);
            case "INCR": case "DECR": case "INCRBY": case "DECRBY":
            {
                Aridad(a, cmd.EndsWith("BY") ? 2 : 1, cmd);
                var delta = cmd switch { "INCR" => 1, "DECR" => -1, "INCRBY" => Entero(a[1]), _ => -Entero(a[1]) };
                var actual = Como<string>(a[0]);
                var n = actual is null ? 0 : Entero(actual);
                n += delta;
                var e = Obtener(a[0]);
                Datos[a[0]] = new Entrada { Valor = n.ToString(CultureInfo.InvariantCulture), Expira = e?.Expira };
                return n;
            }
            case "INCRBYFLOAT":
            {
                Aridad(a, 2, cmd);
                var actual = Como<string>(a[0]);
                var n = (actual is null ? 0 : Doble(actual)) + Doble(a[1]);
                var e = Obtener(a[0]);
                Datos[a[0]] = new Entrada { Valor = Num(n), Expira = e?.Expira };
                return Num(n);
            }

            // ---------- hashes ----------
            case "HSET": case "HMSET":
            {
                Aridad(a, 3, cmd);
                var h = Crear<Dictionary<string, string>>(a[0]);
                long nuevos = 0;
                for (var i = 1; i + 1 < a.Length; i += 2)
                {
                    if (!h.ContainsKey(a[i])) nuevos++;
                    h[a[i]] = a[i + 1];
                }
                return cmd == "HMSET" ? "OK" : nuevos;
            }
            case "HSETNX":
            {
                Aridad(a, 3, cmd);
                var h = Crear<Dictionary<string, string>>(a[0]);
                if (h.ContainsKey(a[1])) return 0L;
                h[a[1]] = a[2];
                return 1L;
            }
            case "HGET": Aridad(a, 2, cmd); return Como<Dictionary<string, string>>(a[0]) is { } hg && hg.TryGetValue(a[1], out var hv) ? hv : null;
            case "HMGET":
            {
                Aridad(a, 2, cmd);
                var h = Como<Dictionary<string, string>>(a[0]);
                return a.Skip(1).Select(c => (object?)(h is not null && h.TryGetValue(c, out var v) ? v : null)).ToList();
            }
            case "HGETALL":
            {
                Aridad(a, 1, cmd);
                var h = Como<Dictionary<string, string>>(a[0]);
                var res = new List<object?>();
                if (h is not null) foreach (var kv in h) { res.Add(kv.Key); res.Add(kv.Value); }
                return res;
            }
            case "HKEYS": Aridad(a, 1, cmd); return (Como<Dictionary<string, string>>(a[0])?.Keys.Cast<object?>() ?? Enumerable.Empty<object?>()).ToList();
            case "HVALS": Aridad(a, 1, cmd); return (Como<Dictionary<string, string>>(a[0])?.Values.Cast<object?>() ?? Enumerable.Empty<object?>()).ToList();
            case "HLEN": Aridad(a, 1, cmd); return (long)(Como<Dictionary<string, string>>(a[0])?.Count ?? 0);
            case "HEXISTS": Aridad(a, 2, cmd); return Como<Dictionary<string, string>>(a[0])?.ContainsKey(a[1]) == true ? 1L : 0L;
            case "HDEL":
            {
                Aridad(a, 2, cmd);
                var h = Como<Dictionary<string, string>>(a[0]);
                if (h is null) return 0L;
                var n = (long)a.Skip(1).Count(h.Remove);
                if (h.Count == 0) Datos.Remove(a[0]);
                return n;
            }
            case "HINCRBY":
            {
                Aridad(a, 3, cmd);
                var h = Crear<Dictionary<string, string>>(a[0]);
                var n = (h.TryGetValue(a[1], out var v) ? Entero(v) : 0) + Entero(a[2]);
                h[a[1]] = n.ToString(CultureInfo.InvariantCulture);
                return n;
            }
            case "HINCRBYFLOAT":
            {
                Aridad(a, 3, cmd);
                var h = Crear<Dictionary<string, string>>(a[0]);
                var n = (h.TryGetValue(a[1], out var v) ? Doble(v) : 0) + Doble(a[2]);
                h[a[1]] = Num(n);
                return Num(n);
            }

            // ---------- listas ----------
            case "LPUSH": case "RPUSH":
            {
                Aridad(a, 2, cmd);
                var l = Crear<List<string>>(a[0]);
                foreach (var v in a.Skip(1))
                {
                    if (cmd == "LPUSH") l.Insert(0, v); else l.Add(v);
                }
                return (long)l.Count;
            }
            case "LPOP": case "RPOP":
            {
                Aridad(a, 1, cmd);
                var l = Como<List<string>>(a[0]);
                if (l is null || l.Count == 0) return null;
                var cuantos = a.Length > 1 ? (int)Entero(a[1]) : 1;
                var sacados = new List<object?>();
                for (var i = 0; i < cuantos && l.Count > 0; i++)
                {
                    var idx = cmd == "LPOP" ? 0 : l.Count - 1;
                    sacados.Add(l[idx]);
                    l.RemoveAt(idx);
                }
                if (l.Count == 0) Datos.Remove(a[0]);
                return a.Length > 1 ? sacados : sacados[0];
            }
            case "LLEN": Aridad(a, 1, cmd); return (long)(Como<List<string>>(a[0])?.Count ?? 0);
            case "LRANGE":
            {
                Aridad(a, 3, cmd);
                var l = Como<List<string>>(a[0]) ?? new List<string>();
                var (i, f) = Rango(l.Count, Entero(a[1]), Entero(a[2]));
                return i > f ? new List<object?>() : l.Skip(i).Take(f - i + 1).Cast<object?>().ToList();
            }
            case "LINDEX":
            {
                Aridad(a, 2, cmd);
                var l = Como<List<string>>(a[0]);
                if (l is null) return null;
                var i = Entero(a[1]);
                if (i < 0) i += l.Count;
                return i >= 0 && i < l.Count ? l[(int)i] : null;
            }
            case "LSET":
            {
                Aridad(a, 3, cmd);
                var l = Como<List<string>>(a[0]) ?? throw new RedisError("ERR no such key");
                var i = Entero(a[1]);
                if (i < 0) i += l.Count;
                if (i < 0 || i >= l.Count) throw new RedisError("ERR index out of range");
                l[(int)i] = a[2];
                return "OK";
            }
            case "LREM":
            {
                Aridad(a, 3, cmd);
                var l = Como<List<string>>(a[0]);
                if (l is null) return 0L;
                var n = Entero(a[1]);
                long quitados = 0;
                if (n >= 0)
                {
                    for (var i = 0; i < l.Count && (n == 0 || quitados < n);)
                        if (l[i] == a[2]) { l.RemoveAt(i); quitados++; } else i++;
                }
                else
                {
                    for (var i = l.Count - 1; i >= 0 && quitados < -n; i--)
                        if (l[i] == a[2]) { l.RemoveAt(i); quitados++; }
                }
                return quitados;
            }
            case "LTRIM":
            {
                Aridad(a, 3, cmd);
                var l = Como<List<string>>(a[0]);
                if (l is null) return "OK";
                var (i, f) = Rango(l.Count, Entero(a[1]), Entero(a[2]));
                var nueva = i > f ? new List<string>() : l.Skip(i).Take(f - i + 1).ToList();
                l.Clear();
                l.AddRange(nueva);
                if (l.Count == 0) Datos.Remove(a[0]);
                return "OK";
            }
            case "RPOPLPUSH": case "LMOVE":
            {
                Aridad(a, 2, cmd);
                var origen = Como<List<string>>(a[0]);
                if (origen is null || origen.Count == 0) return null;
                var desdeIzq = cmd == "LMOVE" && a.Length > 2 && a[2].Equals("LEFT", StringComparison.OrdinalIgnoreCase);
                var haciaIzq = cmd == "RPOPLPUSH" || (a.Length > 3 && a[3].Equals("LEFT", StringComparison.OrdinalIgnoreCase));
                var idx = desdeIzq ? 0 : origen.Count - 1;
                var v = origen[idx];
                origen.RemoveAt(idx);
                if (origen.Count == 0) Datos.Remove(a[0]);
                var destino = Crear<List<string>>(a[1]);
                if (haciaIzq) destino.Insert(0, v); else destino.Add(v);
                return v;
            }

            // ---------- sets ----------
            case "SADD":
            {
                Aridad(a, 2, cmd);
                var s = Crear<HashSet<string>>(a[0]);
                return (long)a.Skip(1).Count(s.Add);
            }
            case "SREM":
            {
                Aridad(a, 2, cmd);
                var s = Como<HashSet<string>>(a[0]);
                if (s is null) return 0L;
                var n = (long)a.Skip(1).Count(s.Remove);
                if (s.Count == 0) Datos.Remove(a[0]);
                return n;
            }
            case "SMEMBERS": Aridad(a, 1, cmd); return (Como<HashSet<string>>(a[0]) ?? new HashSet<string>()).OrderBy(x => x, StringComparer.Ordinal).Cast<object?>().ToList();
            case "SISMEMBER": Aridad(a, 2, cmd); return Como<HashSet<string>>(a[0])?.Contains(a[1]) == true ? 1L : 0L;
            case "SCARD": Aridad(a, 1, cmd); return (long)(Como<HashSet<string>>(a[0])?.Count ?? 0);
            case "SPOP":
            {
                Aridad(a, 1, cmd);
                var s = Como<HashSet<string>>(a[0]);
                if (s is null || s.Count == 0) return null;
                var v = s.ElementAt(Random.Shared.Next(s.Count));
                s.Remove(v);
                return v;
            }
            case "SINTER": case "SUNION": case "SDIFF":
            {
                Aridad(a, 1, cmd);
                var conjuntos = a.Select(k => Como<HashSet<string>>(k) ?? new HashSet<string>()).ToList();
                var r = new HashSet<string>(conjuntos[0]);
                foreach (var c in conjuntos.Skip(1))
                {
                    if (cmd == "SINTER") r.IntersectWith(c);
                    else if (cmd == "SUNION") r.UnionWith(c);
                    else r.ExceptWith(c);
                }
                return r.OrderBy(x => x, StringComparer.Ordinal).Cast<object?>().ToList();
            }

            case "SINTERSTORE": case "SUNIONSTORE": case "SDIFFSTORE":
            {
                Aridad(a, 2, cmd);
                var r = (List<object?>)EjecutarInterno(cmd.Replace("STORE", ""), a.Skip(1).ToArray())!;
                Datos.Remove(a[0]);
                if (r.Count > 0) Datos[a[0]] = new Entrada { Valor = r.Select(x => x!.ToString()!).ToHashSet() };
                return (long)r.Count;
            }
            case "SMOVE":
            {
                Aridad(a, 3, cmd);
                var origen = Como<HashSet<string>>(a[0]);
                if (origen is null || !origen.Remove(a[2])) return 0L;
                if (origen.Count == 0) Datos.Remove(a[0]);
                Crear<HashSet<string>>(a[1]).Add(a[2]);
                return 1L;
            }

            // ---------- sorted sets ----------
            case "ZREMRANGEBYSCORE":
            {
                Aridad(a, 3, cmd);
                var z = Como<Dictionary<string, double>>(a[0]);
                if (z is null) return 0L;
                var min = Doble(a[1]); var max = Doble(a[2]);
                var quitar = z.Where(kv => (a[1].StartsWith('(') ? kv.Value > min : kv.Value >= min) && (a[2].StartsWith('(') ? kv.Value < max : kv.Value <= max)).Select(kv => kv.Key).ToList();
                foreach (var k in quitar) z.Remove(k);
                if (z.Count == 0) Datos.Remove(a[0]);
                return (long)quitar.Count;
            }
            case "ZADD":
            {
                Aridad(a, 3, cmd);
                var i = 1;
                bool nx = false, xx = false, incr = false, gt = false, lt = false, ch = false;
                while (i < a.Length && a[i].ToUpperInvariant() is "NX" or "XX" or "CH" or "INCR" or "GT" or "LT")
                {
                    var op = a[i].ToUpperInvariant();
                    nx |= op == "NX"; xx |= op == "XX"; incr |= op == "INCR"; gt |= op == "GT"; lt |= op == "LT"; ch |= op == "CH";
                    i++;
                }
                if (nx && xx) throw new RedisError("ERR XX and NX options at the same time are not compatible");
                if ((gt && lt) || (nx && (gt || lt))) throw new RedisError("ERR GT, LT, and/or NX options at the same time are not compatible");
                if ((a.Length - i) % 2 != 0 || a.Length - i == 0) throw new RedisError("ERR syntax error");
                if (incr && a.Length - i != 2) throw new RedisError("ERR INCR option supports a single increment-element pair");
                for (var j = i; j < a.Length; j += 2) Doble(a[j]);
                var z = Crear<Dictionary<string, double>>(a[0]);
                long nuevos = 0, cambiados = 0;
                for (; i + 1 < a.Length; i += 2)
                {
                    var miembro = a[i + 1];
                    var existe = z.TryGetValue(miembro, out var actual);
                    if ((nx && existe) || (xx && !existe))
                    {
                        if (incr) { if (z.Count == 0) Datos.Remove(a[0]); return null; }
                        continue;
                    }
                    var valor = incr && existe ? actual + Doble(a[i]) : Doble(a[i]);
                    if (existe && ((gt && valor <= actual) || (lt && valor >= actual)))
                    {
                        if (incr) return null;
                        continue;
                    }
                    if (!existe) { nuevos++; cambiados++; }
                    else if (valor != actual) cambiados++;
                    z[miembro] = valor;
                    if (incr) return Num(valor);
                }
                if (z.Count == 0) Datos.Remove(a[0]);
                return ch ? cambiados : nuevos;
            }
            case "ZINCRBY":
            {
                Aridad(a, 3, cmd);
                var z = Crear<Dictionary<string, double>>(a[0]);
                z[a[2]] = (z.TryGetValue(a[2], out var v) ? v : 0) + Doble(a[1]);
                return Num(z[a[2]]);
            }
            case "ZSCORE": Aridad(a, 2, cmd); return Como<Dictionary<string, double>>(a[0]) is { } zs && zs.TryGetValue(a[1], out var sc) ? Num(sc) : null;
            case "ZCARD": Aridad(a, 1, cmd); return (long)(Como<Dictionary<string, double>>(a[0])?.Count ?? 0);
            case "ZREM":
            {
                Aridad(a, 2, cmd);
                var z = Como<Dictionary<string, double>>(a[0]);
                if (z is null) return 0L;
                var n = (long)a.Skip(1).Count(z.Remove);
                if (z.Count == 0) Datos.Remove(a[0]);
                return n;
            }
            case "ZRANK": case "ZREVRANK":
            {
                Aridad(a, 2, cmd);
                var orden = Ordenado(a[0], cmd == "ZREVRANK");
                var idx = orden.FindIndex(kv => kv.Key == a[1]);
                return idx < 0 ? null : (long)idx;
            }
            case "ZRANGE": case "ZREVRANGE":
            {
                Aridad(a, 3, cmd);
                var conScores = a.Any(x => x.Equals("WITHSCORES", StringComparison.OrdinalIgnoreCase));
                var rev = cmd == "ZREVRANGE" || a.Any(x => x.Equals("REV", StringComparison.OrdinalIgnoreCase));
                var orden = Ordenado(a[0], rev);
                var (i, f) = Rango(orden.Count, Entero(a[1]), Entero(a[2]));
                var res = new List<object?>();
                if (i <= f)
                    foreach (var kv in orden.Skip(i).Take(f - i + 1))
                    {
                        res.Add(kv.Key);
                        if (conScores) res.Add(Num(kv.Value));
                    }
                return res;
            }
            case "ZRANGEBYSCORE": case "ZREVRANGEBYSCORE": case "ZCOUNT":
            {
                Aridad(a, 3, cmd);
                var rev = cmd == "ZREVRANGEBYSCORE";
                var min = Doble(rev ? a[2] : a[1]);
                var max = Doble(rev ? a[1] : a[2]);
                var minExcl = (rev ? a[2] : a[1]).StartsWith('(');
                var maxExcl = (rev ? a[1] : a[2]).StartsWith('(');
                var orden = Ordenado(a[0], rev).Where(kv =>
                    (minExcl ? kv.Value > min : kv.Value >= min) && (maxExcl ? kv.Value < max : kv.Value <= max)).ToList();
                if (cmd == "ZCOUNT") return (long)orden.Count;
                var conScores = a.Any(x => x.Equals("WITHSCORES", StringComparison.OrdinalIgnoreCase));
                var lim = Array.FindIndex(a, x => x.Equals("LIMIT", StringComparison.OrdinalIgnoreCase));
                if (lim > 0)
                {
                    if (lim + 2 >= a.Length) throw new RedisError("ERR syntax error");
                    var desde = Entero(a[lim + 1]); var cuantos = Entero(a[lim + 2]);
                    orden = desde < 0 ? new() : orden.Skip((int)desde).Take(cuantos < 0 ? int.MaxValue : (int)cuantos).ToList();
                }
                var res = new List<object?>();
                foreach (var kv in orden)
                {
                    res.Add(kv.Key);
                    if (conScores) res.Add(Num(kv.Value));
                }
                return res;
            }

            // ---------- streams (básico) ----------
            case "XADD":
            {
                Aridad(a, 4, cmd);
                var i = 1;
                long maxlen = -1;
                var nomk = false;
                while (i < a.Length)
                {
                    var op = a[i].ToUpperInvariant();
                    if (op == "NOMKSTREAM") { nomk = true; i++; continue; }
                    if (op == "MAXLEN")
                    {
                        i++;
                        if (i < a.Length && a[i] is "~" or "=") i++;
                        if (i >= a.Length) throw new RedisError("ERR syntax error");
                        maxlen = Entero(a[i++]);
                        continue;
                    }
                    break;
                }
                if (i >= a.Length || (a.Length - i - 1) % 2 != 0 || a.Length - i - 1 == 0)
                    throw new RedisError("ERR wrong number of arguments for 'xadd' command");
                if (nomk && Como<List<KeyValuePair<string, Dictionary<string, string>>>>(a[0]) is null) return null;
                var s = Crear<List<KeyValuePair<string, Dictionary<string, string>>>>(a[0]);
                var id = a[i] == "*" ? $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}-{s.Count}" : a[i];
                var campos = new Dictionary<string, string>();
                for (var j = i + 1; j + 1 < a.Length; j += 2) campos[a[j]] = a[j + 1];
                s.Add(new(id, campos));
                if (maxlen >= 0 && s.Count > maxlen) s.RemoveRange(0, s.Count - (int)maxlen);
                return id;
            }
            case "XLEN": Aridad(a, 1, cmd); return (long)(Como<List<KeyValuePair<string, Dictionary<string, string>>>>(a[0])?.Count ?? 0);
            case "XRANGE": case "XREVRANGE":
            {
                Aridad(a, 3, cmd);
                var s = Como<List<KeyValuePair<string, Dictionary<string, string>>>>(a[0]) ?? new();
                var rev = cmd == "XREVRANGE";
                var ini = rev ? a[2] : a[1];
                var fin = rev ? a[1] : a[2];
                static (long, long) Id(string t, bool alto)
                {
                    if (t == "-") return (long.MinValue, long.MinValue);
                    if (t == "+") return (long.MaxValue, long.MaxValue);
                    var p = t.Split('-');
                    var ms = long.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture);
                    return (ms, p.Length > 1 ? long.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) : alto ? long.MaxValue : 0);
                }
                int Cmp((long, long) x, (long, long) y) => x.Item1 != y.Item1 ? x.Item1.CompareTo(y.Item1) : x.Item2.CompareTo(y.Item2);
                (long, long) desde, hasta;
                try { desde = Id(ini, false); hasta = Id(fin, true); }
                catch (FormatException) { throw new RedisError("ERR Invalid stream ID specified as stream command argument"); }
                IEnumerable<KeyValuePair<string, Dictionary<string, string>>> sel = s.Where(kv =>
                {
                    (long, long) id;
                    try { id = Id(kv.Key, false); } catch { return true; }
                    return Cmp(id, desde) >= 0 && Cmp(id, hasta) <= 0;
                });
                if (rev) sel = sel.Reverse();
                var c = Array.FindIndex(a, x => x.Equals("COUNT", StringComparison.OrdinalIgnoreCase));
                if (c > 2 && c + 1 < a.Length) sel = sel.Take((int)Math.Max(0, Entero(a[c + 1])));
                return sel.Select(kv => (object?)new List<object?>
                {
                    kv.Key,
                    kv.Value.SelectMany(cv => new object?[] { cv.Key, cv.Value }).ToList()
                }).ToList();
            }

            // ---------- pub/sub (el emulador no tiene suscriptores) ----------
            case "PUBLISH": Aridad(a, 2, cmd); return 0L;

            default:
                throw new RedisError($"ERR unknown command '{cmd.ToLowerInvariant()}', with args beginning with: {string.Join(" ", a.Take(3))}");
        }
    }

    private List<KeyValuePair<string, double>> Ordenado(string clave, bool rev)
    {
        var z = Como<Dictionary<string, double>>(clave) ?? new Dictionary<string, double>();
        var orden = z.OrderBy(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        if (rev) orden.Reverse();
        return orden;
    }
}
