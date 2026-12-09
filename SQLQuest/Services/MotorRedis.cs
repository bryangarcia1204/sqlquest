// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using SQLQuest.Services.Redis;

namespace SQLQuest.Services;

/// <summary>
/// Motor Redis: cada línea del "script" es un comando de redis-cli (SET k v, HGETALL k...).
/// Funciona contra el contenedor Redis del sandbox o contra el emulador interno.
/// Para validar objetivos, <see cref="Consultar"/> ejecuta un comando y devuelve
/// su respuesta como filas de una columna "valor".
/// MULTI/EXEC se encolan como en un servidor real.
/// </summary>
public sealed class MotorRedis : IMotorSql
{
    private readonly IRedisBackend _backend;
    private List<string[]>? _cola;

    public string Dialecto => Dialectos.Redis;
    public string? RutaArchivo => null;
    public bool TransaccionAbierta => _cola is not null;
    public string Descripcion => _backend.Descripcion;
    public bool EsEmulado => _backend is RedisEmulador;

    /// <summary>Base lógica (SELECT n) reservada para la misión, para aislarla del resto.</summary>
    public int BaseLogica { get; }

    public MotorRedis(IRedisBackend backend, int baseLogica = 0)
    {
        _backend = backend;
        BaseLogica = baseLogica;
        if (baseLogica != 0) _backend.Ejecutar("SELECT", baseLogica.ToString());
    }

    /// <summary>Crea el motor contra el Redis real del sandbox o, si no está, el emulador.</summary>
    public static MotorRedis CrearPorDefecto(int baseLogica = 0)
    {
        if (Sandbox.SandboxManager.RedisReal)
        {
            try
            {
                return new MotorRedis(new RedisRespClient(Sandbox.SandboxManager.Host, Sandbox.SandboxManager.Redis.PuertoHost), baseLogica);
            }
            catch
            {
                // cae al emulador
            }
        }
        return new MotorRedis(new RedisEmulador(), baseLogica);
    }

    public void Dispose() => _backend.Dispose();

    public object? Comando(params string[] args) => _backend.Ejecutar(args);

    /// <summary>Separa un script en comandos (la oficina animada lo usa para emparejar cada comando con su respuesta).</summary>
    internal static IEnumerable<List<string>> ComandosDe(string script) => Comandos(script);

    private static IEnumerable<List<string>> Comandos(string script) =>
        script.Replace("\r", "").Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('#') && !l.StartsWith("--", StringComparison.Ordinal))
            .Select(l => RedisFormato.Tokenizar(l.TrimEnd(';')))
            .Where(t => t.Count > 0);

    public List<LineaSalida> EjecutarJugador(string sql, out List<ResultadoConsulta> consultas)
    {
        var lineas = new List<LineaSalida>();
        consultas = new List<ResultadoConsulta>();
        var lista = Comandos(sql).ToList();
        if (lista.Count == 0)
        {
            lineas.Add(new LineaSalida("No se detectó ningún comando Redis.", "info"));
            return lineas;
        }

        foreach (var args in lista)
        {
            var cmd = args[0].ToUpperInvariant();
            lineas.Add(new LineaSalida($"{Prompt}> {string.Join(' ', args.Select(Citar))}", "sql"));
            try
            {
                object? resp;
                if (cmd == "MULTI")
                {
                    if (_cola is not null) throw new RedisError("ERR MULTI calls can not be nested");
                    _cola = new List<string[]>();
                    resp = "OK";
                }
                else if (cmd == "DISCARD")
                {
                    if (_cola is null) throw new RedisError("ERR DISCARD without MULTI");
                    _cola = null;
                    resp = "OK";
                }
                else if (cmd == "EXEC")
                {
                    if (_cola is null) throw new RedisError("ERR EXEC without MULTI");
                    var cola = _cola;
                    _cola = null;
                    var resultados = new List<object?>();
                    foreach (var c in cola)
                    {
                        try { resultados.Add(_backend.Ejecutar(c)); }
                        catch (RedisError e) { resultados.Add("(error) " + e.Message); }
                    }
                    resp = resultados;
                }
                else if (_cola is not null)
                {
                    _cola.Add(args.ToArray());
                    resp = "QUEUED";
                }
                else if (cmd is "SUBSCRIBE" or "MONITOR" or "PSUBSCRIBE" or "SHUTDOWN" or "DEBUG")
                {
                    throw new RedisError($"ERR el comando {cmd} está deshabilitado en la consola del juego");
                }
                else
                {
                    resp = _backend.Ejecutar(args.ToArray());
                }
                lineas.Add(new LineaSalida(RedisFormato.ComoCli(resp), "tabla"));
                consultas.Add(new ResultadoConsulta(new List<string> { "valor" }, RedisFormato.ComoFilas(resp)));
            }
            catch (RedisError e)
            {
                lineas.Add(new LineaSalida("(error) " + e.Message, "error"));
                lineas.Add(new LineaSalida("La ejecución se detuvo en este comando.", "info"));
                return lineas;
            }
            catch (Exception e)
            {
                lineas.Add(new LineaSalida("Conexión con Redis perdida: " + e.Message, "error"));
                return lineas;
            }
        }
        return lineas;
    }

    private string Prompt => $"127.0.0.1:{(EsEmulado ? 6379 : Sandbox.SandboxManager.Redis.PuertoHost)}{(BaseLogica != 0 ? $"[{BaseLogica}]" : "")}";

    private static string Citar(string s) => s.Any(char.IsWhiteSpace) || s.Length == 0 ? "\"" + s + "\"" : s;

    public void EjecutarSetup(string sql)
    {
        _backend.Ejecutar("FLUSHDB");
        foreach (var args in Comandos(sql))
        {
            try { _backend.Ejecutar(args.ToArray()); }
            catch (RedisError) { /* el setup sigue */ }
        }
    }

    /// <summary>Ejecuta uno o varios comandos y devuelve la respuesta del último como filas.</summary>
    public ResultadoConsulta? Consultar(string sql)
    {
        try
        {
            object? ultimo = null;
            foreach (var args in Comandos(sql)) ultimo = _backend.Ejecutar(args.ToArray());
            return new ResultadoConsulta(new List<string> { "valor" }, RedisFormato.ComoFilas(ultimo));
        }
        catch
        {
            return null;
        }
    }

    public List<string> NombresTablas()
    {
        try
        {
            return _backend.Ejecutar("KEYS", "*") is List<object?> l
                ? l.Select(x => x?.ToString() ?? "").OrderBy(x => x, StringComparer.Ordinal).ToList()
                : new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    public string ContenidoTabla(string clave)
    {
        try
        {
            var tipo = _backend.Ejecutar("TYPE", clave) as string ?? "none";
            object? v = tipo switch
            {
                "string" => _backend.Ejecutar("GET", clave),
                "hash" => _backend.Ejecutar("HGETALL", clave),
                "list" => _backend.Ejecutar("LRANGE", clave, "0", "14"),
                "set" => _backend.Ejecutar("SMEMBERS", clave),
                "zset" => _backend.Ejecutar("ZRANGE", clave, "0", "14", "WITHSCORES"),
                "stream" => _backend.Ejecutar("XRANGE", clave, "-", "+"),
                _ => null
            };
            var ttl = _backend.Ejecutar("TTL", clave);
            return $"tipo: {tipo} · TTL: {ttl}\n{RedisFormato.ComoCli(v)}";
        }
        catch (Exception e)
        {
            return "(no se pudo leer la clave: " + e.Message + ")";
        }
    }
}
