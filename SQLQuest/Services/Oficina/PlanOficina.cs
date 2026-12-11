// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SQLQuest.Services.Oficina;

/// <summary>Contenido visible de un archivador (una tabla) en un momento dado.</summary>
public sealed class Archivador
{
    public string Tabla { get; init; } = "";
    public List<string> Columnas { get; init; } = new();
    public List<string[]> Filas { get; init; } = new();
    /// <summary>Filas reales de la tabla (puede ser mayor que las mostradas).</summary>
    public int Total { get; init; }
    /// <summary>Solo Redis: tipo de la clave (string, hash, list, set, zset, stream). Vacío en SQL.</summary>
    public string Tipo { get; init; } = "";
}

/// <summary>Foto de las tablas de la base (para dibujar la oficina y calcular qué cambió).</summary>
public sealed class Instantanea
{
    public const int FilasMax = 60;
    public const int TablasMax = 8;

    public List<Archivador> Archivadores { get; } = new();

    public Archivador? Buscar(string tabla) =>
        Archivadores.FirstOrDefault(a => string.Equals(a.Tabla, tabla, StringComparison.OrdinalIgnoreCase));

    /// <summary>Última foto de cada motor: la que se devuelve mientras sus lecturas están en pausa.</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IMotorSql, Instantanea> _ultima = new();

    /// <summary>Lee las tablas del motor. Nunca lanza: lo que no se puede leer simplemente no aparece.</summary>
    public static Instantanea Tomar(IMotorSql? motor)
    {
        var foto = new Instantanea();
        if (motor is MotorRedis redis) return TomarRedis(redis);
        if (motor is null || motor.Dialecto is Dialectos.Redis) return foto;
        // justo tras el BEGIN del jugador no se lee en su conexión (los datos no han cambiado): la foto de antes
        if (motor.LecturasEnPausa) return _ultima.TryGetValue(motor, out var previa) ? previa : foto;
        _ultima.AddOrUpdate(motor, foto);
        List<string> tablas;
        try { tablas = motor.NombresTablas(); }
        catch { return foto; }
        foreach (var t in tablas.Where(t => !t.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase)).Take(TablasMax))
        {
            try
            {
                var q = Comillas(motor, t);
                var datos = motor.Consultar($"SELECT * FROM {q} LIMIT {FilasMax}");
                var total = motor.Consultar($"SELECT COUNT(*) FROM {q}");
                if (datos is null) continue;
                foto.Archivadores.Add(new Archivador
                {
                    Tabla = t,
                    Columnas = datos.Columnas,
                    Filas = datos.Filas,
                    Total = total is { Filas.Count: > 0 } && int.TryParse(total.Filas[0][0], out var n) ? n : datos.Filas.Count
                });
            }
            catch
            {
                // tabla ilegible (permisos, transacción abortada...): se omite
            }
        }
        return foto;
    }

    /// <summary>Claves que se fotografían en Redis (luego el plan elige las 8 que se dibujan).</summary>
    public const int ClavesRedisMax = 40;

    /// <summary>
    /// Foto de Redis: cada CLAVE es una caja de seguridad y sus elementos son las fichas.
    /// string → [campo, valor] · hash → [campo, valor] · list/set → [valor] · zset → [miembro, puntuación] · stream → [id, campos]
    /// </summary>
    private static Instantanea TomarRedis(MotorRedis motor)
    {
        var foto = new Instantanea();
        if (motor.TransaccionAbierta) return foto; // dentro de MULTI los comandos se encolan: no se lee nada
        List<string> claves;
        try { claves = motor.NombresTablas(); }
        catch { return foto; }
        foreach (var k in claves.Take(ClavesRedisMax))
        {
            try
            {
                var tipo = motor.Comando("TYPE", k)?.ToString() ?? "none";
                var filas = new List<string[]>();
                List<string> cols;
                long total;
                switch (tipo)
                {
                    case "string":
                        cols = new() { "campo", "valor" };
                        filas.Add(new[] { "(valor)", motor.Comando("GET", k)?.ToString() ?? "" });
                        total = 1;
                        break;
                    case "hash":
                        cols = new() { "campo", "valor" };
                        if (motor.Comando("HGETALL", k) is List<object?> h)
                            for (var i = 0; i + 1 < h.Count && filas.Count < FilasMax; i += 2) filas.Add(new[] { h[i]?.ToString() ?? "", h[i + 1]?.ToString() ?? "" });
                        total = Num(motor.Comando("HLEN", k));
                        break;
                    case "list":
                        cols = new() { "valor" };
                        if (motor.Comando("LRANGE", k, "0", (FilasMax - 1).ToString()) is List<object?> l) filas.AddRange(l.Select(x => new[] { x?.ToString() ?? "" }));
                        total = Num(motor.Comando("LLEN", k));
                        break;
                    case "set":
                        cols = new() { "miembro" };
                        if (motor.Comando("SMEMBERS", k) is List<object?> m)
                            filas.AddRange(m.Select(x => x?.ToString() ?? "").OrderBy(x => x, StringComparer.Ordinal).Take(FilasMax).Select(x => new[] { x }));
                        total = Num(motor.Comando("SCARD", k));
                        break;
                    case "zset":
                        cols = new() { "miembro", "puntuación" };
                        if (motor.Comando("ZRANGE", k, "0", (FilasMax - 1).ToString(), "WITHSCORES") is List<object?> z)
                            for (var i = 0; i + 1 < z.Count; i += 2) filas.Add(new[] { z[i]?.ToString() ?? "", z[i + 1]?.ToString() ?? "" });
                        total = Num(motor.Comando("ZCARD", k));
                        break;
                    case "stream":
                        cols = new() { "id", "campos" };
                        if (motor.Comando("XRANGE", k, "-", "+", "COUNT", FilasMax.ToString()) is List<object?> xs)
                            foreach (var e in xs.OfType<List<object?>>())
                                filas.Add(new[] { e.ElementAtOrDefault(0)?.ToString() ?? "",
                                    e.ElementAtOrDefault(1) is List<object?> c ? string.Join(" ", c.Select(v => v?.ToString())) : "" });
                        total = Num(motor.Comando("XLEN", k));
                        break;
                    default:
                        continue;
                }
                foto.Archivadores.Add(new Archivador { Tabla = k, Tipo = tipo, Columnas = cols, Filas = filas, Total = (int)Math.Max(total, filas.Count) });
            }
            catch
            {
                // clave que expiró o cambió de tipo entre comandos: se omite
            }
        }
        return foto;
    }

    private static long Num(object? v) => v is long l ? l : long.TryParse(v?.ToString(), out var n) ? n : 0;

    /// <summary>Copia de la foto con solo las claves indicadas primero (máx. <see cref="TablasMax"/>).</summary>
    internal Instantanea Recortar(IEnumerable<string> prioridad)
    {
        var orden = prioridad.Concat(Archivadores.Select(a => a.Tabla)).Distinct(StringComparer.Ordinal).ToList();
        var r = new Instantanea();
        foreach (var n in orden)
        {
            if (r.Archivadores.Count >= TablasMax) break;
            var a = Archivadores.FirstOrDefault(x => x.Tabla == n);
            if (a is not null) r.Archivadores.Add(a);
        }
        return r;
    }

    internal static string Comillas(IMotorSql motor, string t) =>
        motor.Dialecto == Dialectos.MySql ? $"`{t.Replace("`", "``")}`" : $"\"{t.Replace("\"", "\"\"")}\"";
}

/// <summary>Cómo se pinta una fila en el visor de la tabla en tiempo real.</summary>
public enum EstadoFilaVisor { Normal, Leida, Pasa, Rechazada, Nueva, Cambiada, Borrada }

public sealed record FilaVisor(string[] Valores, EstadoFilaVisor Estado, bool[]? CeldasCambiadas = null);

/// <summary>Lo que muestra el visor junto a la oficina: una tabla y lo que le está pasando ahora.</summary>
public sealed class VistaTabla
{
    public string Tabla { get; init; } = "";
    public string Tipo { get; init; } = "";
    public List<string> Columnas { get; init; } = new();
    public List<FilaVisor> Filas { get; init; } = new();
    /// <summary>Índices de columnas que se seleccionan (proyección); vacío = todas.</summary>
    public HashSet<int> ColumnasMarcadas { get; init; } = new();
    public string Operacion { get; init; } = "";
    /// <summary>Color del rótulo según lo que pasa (lectura, alta, cambio, baja…), sea SQL o Redis.</summary>
    public string ColorOperacion { get; init; } = "#334155";
    public string Nota { get; init; } = "";
    public int Total { get; init; }
}

public enum TipoEscena { Consulta, Insercion, Actualizacion, Borrado, CrearTabla, BorrarTabla, AlterarTabla, Transaccion, Otra, Error }

/// <summary>Lo que los empleados tienen que representar para UNA sentencia.</summary>
public sealed class Escena
{
    public TipoEscena Tipo { get; init; }
    public string Sentencia { get; init; } = "";
    /// <summary>Texto corto para el bocadillo ("WHERE saldo &gt; 1000").</summary>
    public string Bocadillo { get; init; } = "";
    public List<string> Tablas { get; init; } = new();
    /// <summary>Por tabla: índices (en la instantánea previa) de las filas que se leen y SÍ pasan el filtro.</summary>
    public Dictionary<string, HashSet<int>> Aceptadas { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>True si se supo calcular el filtro fila a fila (consultas de una tabla con WHERE).</summary>
    public bool FiltroExacto { get; init; }
    public List<string> ColumnasResultado { get; init; } = new();
    public List<string[]> Resultado { get; init; } = new();
    public List<string[]> Insertadas { get; init; } = new();
    public List<(string[] Antes, string[] Despues)> Actualizadas { get; init; } = new();
    public List<string[]> Borradas { get; init; } = new();
    public bool HayJoin { get; init; }
    public bool HayAgrupacion { get; init; }
    public bool HayOrden { get; init; }
    public string Error { get; init; } = "";
}

/// <summary>Plan completo de una ejecución: foto inicial, escenas y foto final.</summary>
public sealed class PlanOficina
{
    public Instantanea Antes { get; init; } = new();
    public Instantanea Despues { get; init; } = new();
    public List<Escena> Escenas { get; init; } = new();
    /// <summary>Identificador creciente para que la vista sepa que es un plan nuevo.</summary>
    public int Version { get; init; }
    /// <summary>null = sin evaluar; true/false tras comprobar los objetivos.</summary>
    public bool? Aprobado { get; set; }
}

/// <summary>
/// Traduce el SQL ejecutado + las fotos antes/después en escenas para la oficina animada.
/// No reinterpreta SQL: lo que se dibuja son los DATOS reales que cambió o devolvió el motor.
/// </summary>
public static class Planificador
{
    private static int _version;

    public static PlanOficina Crear(string sql, Instantanea antes, Instantanea despues,
        List<ResultadoConsulta> consultas, List<LineaSalida> salida, IMotorSql? motor)
    {
        if (motor is MotorRedis) return CrearRedis(sql, antes, despues, consultas, salida);
        var sentencias = SqlScriptSplitter.Split(sql).Select(s => s.Trim()).Where(s => s.Length > 0 && !EsSoloComentario(s)).ToList();
        var escenas = new List<Escena>();
        var colaConsultas = new Queue<ResultadoConsulta>(consultas);
        var errorTexto = salida.FirstOrDefault(l => l.Clase == "error")?.Texto ?? "";
        var conocidas = antes.Archivadores.Select(a => a.Tabla).Concat(despues.Archivadores.Select(a => a.Tabla))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // ¿qué tablas tocó cada sentencia DML? el cambio de cada tabla se atribuye a la ÚLTIMA sentencia que la modifica
        var ultimaQueModifica = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < sentencias.Count; i++)
            foreach (var t in TablasModificadas(sentencias[i], conocidas)) ultimaQueModifica[t] = i;

        for (var i = 0; i < sentencias.Count; i++)
        {
            var s = sentencias[i];
            var cab = Cabecera(s);
            var tablas = TablasMencionadas(s, conocidas);
            try
            {
                switch (cab)
                {
                    case "SELECT" or "WITH" or "SHOW" or "EXPLAIN" or "TABLE" or "VALUES" or "PRAGMA" or "DESCRIBE" or "DESC":
                    {
                        var res = colaConsultas.Count > 0 ? colaConsultas.Dequeue() : null;
                        escenas.Add(EscenaConsulta(s, tablas, antes, res, motor));
                        break;
                    }
                    case "INSERT" or "REPLACE" or "UPDATE" or "DELETE" or "MERGE" or "COPY" or "TRUNCATE":
                    {
                        var t = tablas.FirstOrDefault(x => ultimaQueModifica.TryGetValue(x, out var idx) && idx == i) ?? tablas.FirstOrDefault() ?? "";
                        escenas.Add(EscenaCambio(s, cab, t, antes, despues, ultimaQueModifica.TryGetValue(t, out var u) && u == i));
                        // RETURNING produce un resultado: se consume para no desalinear las consultas
                        if (Regex.IsMatch(s, @"\bRETURNING\b", RegexOptions.IgnoreCase) && colaConsultas.Count > 0) colaConsultas.Dequeue();
                        break;
                    }
                    case "CREATE":
                    {
                        var esTabla = Regex.IsMatch(s, @"^\s*CREATE\s+(TEMP(ORARY)?\s+|UNLOGGED\s+)?TABLE", RegexOptions.IgnoreCase);
                        var nueva = despues.Archivadores.Select(a => a.Tabla).FirstOrDefault(n => antes.Buscar(n) is null && s.Contains(n, StringComparison.OrdinalIgnoreCase));
                        escenas.Add(new Escena
                        {
                            Tipo = esTabla && nueva is not null ? TipoEscena.CrearTabla : TipoEscena.Otra,
                            Sentencia = s,
                            Tablas = nueva is null ? tablas : new List<string> { nueva },
                            Bocadillo = Resumen(s, 38)
                        });
                        break;
                    }
                    case "DROP":
                    {
                        var borrada = antes.Archivadores.Select(a => a.Tabla).FirstOrDefault(n => despues.Buscar(n) is null && s.Contains(n, StringComparison.OrdinalIgnoreCase));
                        escenas.Add(new Escena
                        {
                            Tipo = borrada is not null ? TipoEscena.BorrarTabla : TipoEscena.Otra,
                            Sentencia = s,
                            Tablas = borrada is null ? tablas : new List<string> { borrada },
                            Bocadillo = Resumen(s, 38)
                        });
                        break;
                    }
                    case "ALTER":
                        escenas.Add(new Escena { Tipo = TipoEscena.AlterarTabla, Sentencia = s, Tablas = tablas, Bocadillo = Resumen(s, 38) });
                        break;
                    case "BEGIN" or "START" or "COMMIT" or "ROLLBACK" or "SAVEPOINT" or "RELEASE" or "END":
                        escenas.Add(new Escena { Tipo = TipoEscena.Transaccion, Sentencia = s, Bocadillo = Resumen(s, 30) });
                        break;
                    default:
                        escenas.Add(new Escena { Tipo = TipoEscena.Otra, Sentencia = s, Tablas = tablas, Bocadillo = Resumen(s, 38) });
                        break;
                }
            }
            catch
            {
                escenas.Add(new Escena { Tipo = TipoEscena.Otra, Sentencia = s, Tablas = tablas, Bocadillo = Resumen(s, 38) });
            }
        }

        if (errorTexto.Length > 0)
        {
            // el motor se detiene en la primera sentencia con error: se representa al final de lo ejecutado
            escenas.Add(new Escena { Tipo = TipoEscena.Error, Error = Resumen(errorTexto, 70), Bocadillo = "¡Error!" });
        }

        return new PlanOficina { Antes = antes, Despues = despues, Escenas = escenas, Version = ++_version };
    }

    // ---------------------------------------------------------------- Redis

    private static readonly HashSet<string> LecturaRedis = new(StringComparer.OrdinalIgnoreCase)
    {
        "GET", "MGET", "GETRANGE", "STRLEN", "EXISTS", "TYPE", "TTL", "PTTL", "KEYS", "SCAN", "DBSIZE", "RANDOMKEY",
        "HGET", "HMGET", "HGETALL", "HKEYS", "HVALS", "HLEN", "HEXISTS", "HSCAN", "HSTRLEN",
        "LRANGE", "LINDEX", "LLEN", "LPOS",
        "SMEMBERS", "SISMEMBER", "SMISMEMBER", "SCARD", "SINTER", "SUNION", "SDIFF", "SRANDMEMBER", "SSCAN",
        "ZRANGE", "ZREVRANGE", "ZRANGEBYSCORE", "ZREVRANGEBYSCORE", "ZSCORE", "ZMSCORE", "ZRANK", "ZREVRANK", "ZCARD", "ZCOUNT", "ZSCAN",
        "XRANGE", "XREVRANGE", "XLEN", "XREAD", "XINFO", "PING", "ECHO", "INFO", "OBJECT"
    };

    private static readonly HashSet<string> CaducidadRedis = new(StringComparer.OrdinalIgnoreCase)
    { "EXPIRE", "PEXPIRE", "EXPIREAT", "PEXPIREAT", "PERSIST" };

    /// <summary>Escenas para comandos Redis: cada clave es una caja de seguridad; sus elementos, las fichas.</summary>
    private static PlanOficina CrearRedis(string script, Instantanea antes, Instantanea despues,
        List<ResultadoConsulta> consultas, List<LineaSalida> salida)
    {
        var comandos = MotorRedis.ComandosDe(script).Where(c => c.Count > 0).ToList();
        var errorTexto = salida.FirstOrDefault(l => l.Clase == "error")?.Texto ?? "";
        // solo se representan los comandos que llegaron a ejecutarse (cada uno deja una respuesta)
        comandos = comandos.Take(consultas.Count).ToList();
        var existentes = antes.Archivadores.Select(a => a.Tabla).Concat(despues.Archivadores.Select(a => a.Tabla)).ToHashSet(StringComparer.Ordinal);

        List<string> ClavesDe(List<string> c) => c.Skip(1).Where(existentes.Contains).Distinct().ToList();
        var tocadas = comandos.SelectMany(ClavesDe).Distinct().ToList();
        antes = antes.Recortar(tocadas);
        despues = despues.Recortar(tocadas);

        // el cambio de cada clave se atribuye al ÚLTIMO comando de escritura que la nombra
        var ultima = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < comandos.Count; i++)
            if (!LecturaRedis.Contains(comandos[i][0]))
                foreach (var k in ClavesDe(comandos[i])) ultima[k] = i;

        var escenas = new List<Escena>();
        var enMulti = false;
        for (var i = 0; i < comandos.Count; i++)
        {
            var c = comandos[i];
            var cmd = c[0].ToUpperInvariant();
            var texto = string.Join(' ', c);
            var claves = ClavesDe(c);
            var bocadillo = Resumen(texto, 38);
            try
            {
                if (cmd is "MULTI" or "EXEC" or "DISCARD" or "WATCH" or "UNWATCH")
                {
                    enMulti = cmd == "MULTI";
                    escenas.Add(new Escena { Tipo = TipoEscena.Transaccion, Sentencia = texto, Bocadillo = cmd == "MULTI" ? "MULTI: preparar lote" : bocadillo });
                    continue;
                }
                if (enMulti)
                {
                    escenas.Add(new Escena { Tipo = TipoEscena.Otra, Sentencia = texto, Tablas = claves, Bocadillo = "En cola: " + Resumen(texto, 28) });
                    continue;
                }
                if (LecturaRedis.Contains(cmd))
                {
                    var res = consultas[i];
                    var aceptadas = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
                    var exacto = false;
                    if (claves.Count == 1 && antes.Buscar(claves[0]) is { } a)
                    {
                        var buscados = cmd switch
                        {
                            "HGET" or "HMGET" or "HEXISTS" or "HSTRLEN" or "SISMEMBER" or "SMISMEMBER" or "ZSCORE" or "ZMSCORE" or "ZRANK" or "ZREVRANK"
                                => c.Skip(2).ToHashSet(StringComparer.Ordinal),
                            _ => null
                        };
                        if (buscados is not null)
                        {
                            aceptadas[a.Tabla] = a.Filas.Select((f, ix) => (f, ix)).Where(x => x.f.Length > 0 && buscados.Contains(x.f[0])).Select(x => x.ix).ToHashSet();
                            exacto = true;
                        }
                        else if (cmd == "LINDEX" && c.Count > 2 && int.TryParse(c[2], out var ix))
                        {
                            if (ix < 0) ix += a.Filas.Count;
                            aceptadas[a.Tabla] = ix >= 0 && ix < a.Filas.Count ? new HashSet<int> { ix } : new HashSet<int>();
                            exacto = true;
                        }
                    }
                    escenas.Add(new Escena
                    {
                        Tipo = TipoEscena.Consulta,
                        Sentencia = texto,
                        Tablas = claves,
                        Bocadillo = bocadillo,
                        Aceptadas = aceptadas,
                        FiltroExacto = exacto,
                        ColumnasResultado = new List<string> { "respuesta" },
                        Resultado = res.Filas,
                        HayOrden = cmd.StartsWith("Z", StringComparison.Ordinal) && cmd.Contains("RANGE")
                    });
                    continue;
                }
                if (CaducidadRedis.Contains(cmd))
                {
                    escenas.Add(new Escena { Tipo = TipoEscena.AlterarTabla, Sentencia = texto, Tablas = claves, Bocadillo = (cmd == "PERSIST" ? "Sin caducidad: " : "⏱ Caduca: ") + Resumen(texto, 30) });
                    continue;
                }
                if (cmd is "FLUSHDB" or "FLUSHALL")
                {
                    foreach (var a in antes.Archivadores)
                        escenas.Add(new Escena { Tipo = TipoEscena.BorrarTabla, Sentencia = texto, Tablas = new() { a.Tabla }, Bocadillo = "¡Vaciar la cámara!" });
                    continue;
                }

                // escritura: lo que cambió de verdad en cada clave
                var hubo = false;
                foreach (var k in claves)
                {
                    var a = antes.Buscar(k);
                    var d = despues.Buscar(k);
                    var atribuir = ultima.TryGetValue(k, out var idx) && idx == i;
                    if (a is null && d is not null)
                    {
                        escenas.Add(new Escena { Tipo = TipoEscena.CrearTabla, Sentencia = texto, Tablas = new() { k }, Bocadillo = $"Nueva caja: {Resumen(k, 22)} ({d.Tipo})" });
                        if (atribuir && d.Filas.Count > 0)
                            escenas.Add(new Escena { Tipo = TipoEscena.Insercion, Sentencia = texto, Tablas = new() { k }, Bocadillo = bocadillo, Insertadas = d.Filas.ToList() });
                        hubo = true;
                    }
                    else if (a is not null && d is null)
                    {
                        escenas.Add(new Escena { Tipo = TipoEscena.BorrarTabla, Sentencia = texto, Tablas = new() { k }, Bocadillo = bocadillo });
                        hubo = true;
                    }
                    else if (a is not null && d is not null)
                    {
                        var ins = new List<string[]>();
                        var bor = new List<string[]>();
                        var act = new List<(string[], string[])>();
                        if (atribuir)
                        {
                            (ins, bor) = Diferencia(a.Filas, d.Filas);
                            if (a.Columnas.Count > 1)
                                foreach (var b in bor.ToList())
                                {
                                    var n = ins.FirstOrDefault(x => x[0] == b[0]);
                                    if (n is null) continue;
                                    act.Add((b, n));
                                    bor.Remove(b);
                                    ins.Remove(n);
                                }
                        }
                        var tipo = act.Count > 0 && ins.Count == 0 && bor.Count == 0 ? TipoEscena.Actualizacion
                            : bor.Count > 0 && ins.Count == 0 && act.Count == 0 ? TipoEscena.Borrado
                            : TipoEscena.Insercion;
                        escenas.Add(new Escena { Tipo = tipo, Sentencia = texto, Tablas = new() { k }, Bocadillo = bocadillo, Insertadas = ins, Borradas = bor, Actualizadas = act });
                        hubo = true;
                    }
                }
                if (!hubo) escenas.Add(new Escena { Tipo = TipoEscena.Otra, Sentencia = texto, Tablas = claves, Bocadillo = bocadillo });
            }
            catch
            {
                escenas.Add(new Escena { Tipo = TipoEscena.Otra, Sentencia = texto, Tablas = claves, Bocadillo = bocadillo });
            }
        }
        if (errorTexto.Length > 0)
            escenas.Add(new Escena { Tipo = TipoEscena.Error, Error = Resumen(errorTexto, 70), Bocadillo = "¡Error!" });
        return new PlanOficina { Antes = antes, Despues = despues, Escenas = escenas, Version = ++_version };
    }

    // ---------------------------------------------------------------- Nexo

    /// <summary>
    /// Plan para un programa Nexo: se reproducen las sentencias SQL que registró el programa.
    /// Las lecturas sin parámetros se repiten sobre la copia del estado inicial para mostrar el informe real.
    /// </summary>
    public static PlanOficina DesdeRegistro(IReadOnlyList<string> registro, IMotorSql? motorAntes, Instantanea antes, Instantanea despues,
        int maxSentencias = 12, bool lasUltimas = false)
    {
        var sentencias = registro
            .Select(ConParametros)
            .Where(s => s.Length > 0)
            .ToList();
        var omitidas = Math.Max(0, sentencias.Count - maxSentencias);
        if (lasUltimas && omitidas > 0)
        {
            // backend web: interesan las peticiones (al final), no las migraciones. Las tablas que crearon
            // las sentencias omitidas se dan por existentes (vacías) para que sus archivadores estén en la planta.
            sentencias = sentencias.Skip(omitidas).ToList();
            var completa = new Instantanea();
            completa.Archivadores.AddRange(antes.Archivadores);
            foreach (var d in despues.Archivadores.Where(d => antes.Buscar(d.Tabla) is null))
                completa.Archivadores.Add(new Archivador { Tabla = d.Tabla, Columnas = d.Columnas, Total = 0 });
            antes = completa;
        }
        else sentencias = sentencias.Take(maxSentencias).ToList();
        var consultas = new List<ResultadoConsulta>();
        foreach (var s in sentencias)
        {
            if (Cabecera(s) is not ("SELECT" or "WITH" or "SHOW" or "EXPLAIN" or "TABLE" or "VALUES" or "PRAGMA" or "DESCRIBE" or "DESC")) continue;
            ResultadoConsulta? r = null;
            if (motorAntes is not null && !s.Contains('?') && !Regex.IsMatch(s, @"[:$@]\w"))
            {
                try { r = motorAntes.Consultar(s); } catch { r = null; }
            }
            consultas.Add(r ?? new ResultadoConsulta(new List<string>(), new List<string[]>()));
        }
        var plan = Crear(string.Join(";\n", sentencias), antes, despues, consultas, new List<LineaSalida>(), motorAntes);
        if (omitidas > 0)
            plan.Escenas.Insert(lasUltimas ? 0 : plan.Escenas.Count,
                new Escena { Tipo = TipoEscena.Otra, Bocadillo = lasUltimas ? $"(antes: {omitidas} sentencia(s) de preparación)" : $"… y {omitidas} sentencia(s) más", Sentencia = "" });
        return plan;
    }

    // ---------------------------------------------------------------- visor en tiempo real

    private static string ClaveFila(string[] f) => string.Join("\u001f", f);

    /// <summary>Qué muestra el visor de la tabla mientras los empleados representan la escena.</summary>
    public static VistaTabla? VistaDeEscena(Escena esc, PlanOficina plan)
    {
        var tabla = esc.Tablas.FirstOrDefault();
        if (tabla is null) return null;
        var a = plan.Antes.Buscar(tabla);
        var d = plan.Despues.Buscar(tabla);
        var baseArch = a ?? d;
        if (baseArch is null) return null;
        var filas = new List<FilaVisor>();
        var marcadas = new HashSet<int>();
        string op, nota;
        switch (esc.Tipo)
        {
            case TipoEscena.Consulta:
            {
                esc.Aceptadas.TryGetValue(baseArch.Tabla, out var ok);
                for (var i = 0; i < baseArch.Filas.Count; i++)
                    filas.Add(new FilaVisor(baseArch.Filas[i], !esc.FiltroExacto ? EstadoFilaVisor.Leida : ok is not null && ok.Contains(i) ? EstadoFilaVisor.Pasa : EstadoFilaVisor.Rechazada));
                // proyección: columnas pedidas que existen en la tabla
                if (esc.Tablas.Count == 1 && !esc.HayJoin && !esc.HayAgrupacion && esc.ColumnasResultado.Count > 0 && esc.ColumnasResultado.Count < baseArch.Columnas.Count)
                    foreach (var c in esc.ColumnasResultado)
                    {
                        var ix = baseArch.Columnas.FindIndex(x => string.Equals(x, c, StringComparison.OrdinalIgnoreCase));
                        if (ix >= 0) marcadas.Add(ix);
                    }
                op = "SELECT";
                var pasan = filas.Count(f => f.Estado == EstadoFilaVisor.Pasa);
                nota = esc.FiltroExacto ? $"{pasan} de {filas.Count} fila(s) cumplen el {esc.Bocadillo}" : $"Se leen las {filas.Count} fila(s)";
                if (marcadas.Count > 0) nota += $" · solo las columnas {string.Join(", ", marcadas.OrderBy(x => x).Select(x => baseArch.Columnas[x]))}";
                if (esc.ColumnasResultado.Count > 0 || esc.Resultado.Count > 0) nota += $" → {esc.Resultado.Count} fila(s) en el informe";
                break;
            }
            case TipoEscena.Insercion:
                filas.AddRange((a?.Filas ?? new List<string[]>()).Select(f => new FilaVisor(f, EstadoFilaVisor.Normal)));
                filas.AddRange(esc.Insertadas.Select(f => new FilaVisor(f, EstadoFilaVisor.Nueva)));
                op = "INSERT";
                nota = $"+{esc.Insertadas.Count} fila(s) nueva(s)";
                break;
            case TipoEscena.Actualizacion:
            {
                var cambios = esc.Actualizadas.GroupBy(x => ClaveFila(x.Antes)).ToDictionary(g => g.Key, g => new Queue<string[]>(g.Select(x => x.Despues)));
                foreach (var f in a?.Filas ?? new List<string[]>())
                {
                    if (cambios.TryGetValue(ClaveFila(f), out var q) && q.Count > 0)
                    {
                        var n = q.Dequeue();
                        filas.Add(new FilaVisor(n, EstadoFilaVisor.Cambiada, n.Select((v, i) => i >= f.Length || f[i] != v).ToArray()));
                    }
                    else filas.Add(new FilaVisor(f, EstadoFilaVisor.Normal));
                }
                op = "UPDATE";
                nota = $"{esc.Actualizadas.Count} fila(s) modificada(s) · {esc.Bocadillo}";
                break;
            }
            case TipoEscena.Borrado:
            {
                var fuera = esc.Borradas.GroupBy(ClaveFila).ToDictionary(g => g.Key, g => g.Count());
                foreach (var f in a?.Filas ?? new List<string[]>())
                {
                    var k = ClaveFila(f);
                    if (fuera.TryGetValue(k, out var c) && c > 0) { fuera[k] = c - 1; filas.Add(new FilaVisor(f, EstadoFilaVisor.Borrada)); }
                    else filas.Add(new FilaVisor(f, EstadoFilaVisor.Normal));
                }
                op = "DELETE";
                nota = $"{esc.Borradas.Count} fila(s) a la trituradora";
                break;
            }
            case TipoEscena.CrearTabla:
                filas.AddRange((d?.Filas ?? new List<string[]>()).Select(f => new FilaVisor(f, EstadoFilaVisor.Nueva)));
                op = "CREATE";
                nota = "Tabla nueva en la planta" + (d is { Columnas.Count: > 0 } ? $" · columnas: {string.Join(", ", d.Columnas)}" : "");
                break;
            case TipoEscena.BorrarTabla:
                filas.AddRange((a?.Filas ?? new List<string[]>()).Select(f => new FilaVisor(f, EstadoFilaVisor.Borrada)));
                op = "DROP";
                nota = "La tabla entera se retira";
                break;
            default:
                return null;
        }
        var color = esc.Tipo switch
        {
            TipoEscena.Consulta => "#0891B2", TipoEscena.Insercion => "#16A34A", TipoEscena.Actualizacion => "#D97706",
            TipoEscena.Borrado or TipoEscena.BorrarTabla => "#DC2626", TipoEscena.CrearTabla => "#7C3AED", _ => "#334155"
        };
        // en Redis el rótulo es el comando real (HSET, LPUSH, DEL…), no su equivalente SQL
        if (baseArch.Tipo.Length > 0 && esc.Sentencia.Length > 0) op = esc.Sentencia.Split(' ', 2)[0].ToUpperInvariant();
        return new VistaTabla
        {
            ColorOperacion = color,
            Tabla = baseArch.Tabla, Tipo = baseArch.Tipo, Columnas = (d ?? baseArch).Columnas.Count > 0 ? (d ?? baseArch).Columnas : baseArch.Columnas,
            Filas = filas, ColumnasMarcadas = marcadas, Operacion = op, Nota = nota, Total = Math.Max(a?.Total ?? 0, d?.Total ?? 0)
        };
    }

    /// <summary>Estado actual de una tabla (al terminar, o al pulsar su archivador). Marca lo nuevo y lo cambiado respecto a <paramref name="antes"/>.</summary>
    public static VistaTabla? VistaEstado(string tabla, Instantanea despues, Instantanea? antes = null, string nota = "Estado actual")
    {
        var d = despues.Buscar(tabla);
        if (d is null) return null;
        var a = antes?.Buscar(tabla);
        var previas = a is null ? null : a.Filas.GroupBy(ClaveFila).ToDictionary(g => g.Key, g => g.Count());
        var porClave = a?.Filas.Where(f => f.Length > 0).GroupBy(f => f[0]).ToDictionary(g => g.Key, g => g.First());
        var filas = new List<FilaVisor>();
        foreach (var f in d.Filas)
        {
            if (previas is null) { filas.Add(new FilaVisor(f, EstadoFilaVisor.Normal)); continue; }
            var k = ClaveFila(f);
            if (previas.TryGetValue(k, out var c) && c > 0) { previas[k] = c - 1; filas.Add(new FilaVisor(f, EstadoFilaVisor.Normal)); }
            else if (f.Length > 0 && porClave!.TryGetValue(f[0], out var vieja))
                filas.Add(new FilaVisor(f, EstadoFilaVisor.Cambiada, f.Select((v, i) => i >= vieja.Length || vieja[i] != v).ToArray()));
            else filas.Add(new FilaVisor(f, EstadoFilaVisor.Nueva));
        }
        return new VistaTabla { Tabla = d.Tabla, Tipo = d.Tipo, Columnas = d.Columnas, Filas = filas, Nota = nota, Total = d.Total };
    }

    /// <summary>
    /// "SELECT … WHERE id = ?  -- parámetros: [3, "Madrid"]" → "SELECT … WHERE id = 3" (si los parámetros son simples),
    /// para poder repetir la lectura y enseñar el informe real. Si no se puede, se quitan solo los parámetros.
    /// </summary>
    private static string ConParametros(string linea)
    {
        var m = Regex.Match(linea, @"^(?<sql>.*?)\s+--\s*parámetros:\s*(?<p>.*)$", RegexOptions.Singleline);
        if (!m.Success) return linea.Trim().TrimEnd(';');
        var sql = m.Groups["sql"].Value.Trim().TrimEnd(';');
        var p = m.Groups["p"].Value.Trim();
        if (!p.StartsWith('[') || !p.EndsWith(']')) return sql;
        var valores = new List<string>();
        foreach (Match v in Regex.Matches(p[1..^1], @"\s*(""(?<s>(?:[^""\\]|\\.)*)""|'(?<s>(?:[^'\\]|\\.)*)'|(?<n>-?\d+(\.\d+)?)|(?<k>nulo|null|verdadero|falso|true|false))\s*(,|$)"))
        {
            if (v.Groups["s"].Success) valores.Add("'" + v.Groups["s"].Value.Replace("'", "''") + "'");
            else if (v.Groups["n"].Success) valores.Add(v.Groups["n"].Value);
            else valores.Add(v.Groups["k"].Value.ToLowerInvariant() switch { "nulo" or "null" => "NULL", "verdadero" or "true" => "1", _ => "0" });
        }
        var huecos = Regex.Matches(sql, @"'(?:[^']|'')*'|\?").Count(x => x.Value == "?");
        if (huecos == 0 || huecos != valores.Count) return sql;
        var k = 0;
        return Regex.Replace(sql, @"'(?:[^']|'')*'|\?", x => x.Value == "?" ? valores[k++] : x.Value);
    }

    /// <summary>El mismo plan con el veredicto de los objetivos (la oficina no repite la animación).</summary>
    public static PlanOficina ConVeredicto(PlanOficina p, bool? ok) =>
        new() { Antes = p.Antes, Despues = p.Despues, Escenas = p.Escenas, Version = p.Version, Aprobado = ok };

    /// <summary>Plan sin escenas: solo dibuja la oficina en su estado actual.</summary>
    public static PlanOficina SoloEstado(Instantanea foto) => new() { Antes = foto, Despues = foto, Version = ++_version };

    // ------------------------------------------------------------------

    private static Escena EscenaConsulta(string s, List<string> tablas, Instantanea antes, ResultadoConsulta? res, IMotorSql? motor)
    {
        var hayJoin = Regex.IsMatch(s, @"\bJOIN\b", RegexOptions.IgnoreCase) || Regex.IsMatch(s, @"\bFROM\b[^;]*?\w+\s*(\w+\s*)?,\s*\w+", RegexOptions.IgnoreCase) && tablas.Count > 1;
        var hayGrupo = Regex.IsMatch(s, @"\bGROUP\s+BY\b|\b(COUNT|SUM|AVG|MIN|MAX)\s*\(", RegexOptions.IgnoreCase);
        var hayOrden = Regex.IsMatch(s, @"\bORDER\s+BY\b", RegexOptions.IgnoreCase);
        var aceptadas = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
        var exacto = false;
        string bocadillo;

        var where = Regex.Match(s, @"\bWHERE\b(?<c>.+?)(\bGROUP\s+BY\b|\bORDER\s+BY\b|\bHAVING\b|\bLIMIT\b|\bOFFSET\b|\bFETCH\b|\bWINDOW\b|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (where.Success)
            bocadillo = "WHERE " + Resumen(where.Groups["c"].Value, 34);
        else if (hayJoin)
            bocadillo = "JOIN: emparejar fichas";
        else if (hayGrupo)
            bocadillo = Regex.Match(s, @"\bGROUP\s+BY\b[^;]*", RegexOptions.IgnoreCase) is { Success: true } g ? Resumen(g.Value, 36) : "Contar / sumar fichas";
        else
            bocadillo = Resumen(s, 36);

        // Filtro fila a fila: solo para una única tabla con WHERE y sin subconsultas complejas
        if (where.Success && tablas.Count == 1 && !hayJoin && motor is not null && antes.Buscar(tablas[0]) is { } arch)
        {
            var desde = Regex.Match(s, @"\bFROM\b(?<f>.+?)\bWHERE\b", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (desde.Success && !desde.Groups["f"].Value.Contains(',') && !desde.Groups["f"].Value.Contains('('))
            {
                try
                {
                    var r = motor.Consultar($"SELECT * FROM {desde.Groups["f"].Value.Trim()} WHERE {where.Groups["c"].Value.Trim()} LIMIT 500");
                    if (r is not null && r.Columnas.Count == arch.Columnas.Count)
                    {
                        var claves = new HashSet<string>(r.Filas.Select(Clave));
                        aceptadas[arch.Tabla] = arch.Filas.Select((f, i) => (f, i)).Where(x => claves.Contains(Clave(x.f))).Select(x => x.i).ToHashSet();
                        exacto = true;
                    }
                }
                catch
                {
                    // filtro no reproducible: los empleados leen todas las fichas
                }
            }
        }

        return new Escena
        {
            Tipo = TipoEscena.Consulta,
            Sentencia = s,
            Tablas = tablas,
            Bocadillo = bocadillo,
            Aceptadas = aceptadas,
            FiltroExacto = exacto,
            ColumnasResultado = res?.Columnas ?? new List<string>(),
            Resultado = res?.Filas ?? new List<string[]>(),
            HayJoin = hayJoin,
            HayAgrupacion = hayGrupo,
            HayOrden = hayOrden
        };
    }

    private static Escena EscenaCambio(string s, string cab, string tabla, Instantanea antes, Instantanea despues, bool atribuir)
    {
        var a = antes.Buscar(tabla);
        var d = despues.Buscar(tabla);
        var insertadas = new List<string[]>();
        var borradas = new List<string[]>();
        var actualizadas = new List<(string[], string[])>();
        if (atribuir && a is not null && d is not null)
        {
            var (ins, bor) = Diferencia(a.Filas, d.Filas);
            // misma clave (primera columna) en ambos lados = fila modificada
            foreach (var b in bor.ToList())
            {
                var nueva = ins.FirstOrDefault(x => x.Length > 0 && b.Length > 0 && x[0] == b[0]);
                if (nueva is null) continue;
                actualizadas.Add((b, nueva));
                bor.Remove(b);
                ins.Remove(nueva);
            }
            insertadas = ins;
            borradas = bor;
        }
        else if (atribuir && a is null && d is not null) insertadas = d.Filas.ToList();

        var tipo = cab switch
        {
            "UPDATE" => TipoEscena.Actualizacion,
            "DELETE" or "TRUNCATE" => TipoEscena.Borrado,
            _ => actualizadas.Count > 0 && insertadas.Count == 0 ? TipoEscena.Actualizacion : TipoEscena.Insercion
        };
        var set = Regex.Match(s, @"\bSET\b(?<c>.+?)(\bWHERE\b|\bRETURNING\b|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        var bocadillo = tipo switch
        {
            TipoEscena.Actualizacion when set.Success => "SET " + Resumen(set.Groups["c"].Value, 34),
            TipoEscena.Borrado => Regex.Match(s, @"\bWHERE\b.*", RegexOptions.IgnoreCase | RegexOptions.Singleline) is { Success: true } w ? Resumen(w.Value, 36) : "¡Todas a la trituradora!",
            _ => $"{cab} INTO {tabla}"
        };
        return new Escena
        {
            Tipo = tipo,
            Sentencia = s,
            Tablas = tabla.Length > 0 ? new List<string> { tabla } : new List<string>(),
            Bocadillo = bocadillo,
            Insertadas = insertadas,
            Borradas = borradas,
            Actualizadas = actualizadas
        };
    }

    /// <summary>Diferencia de multiconjuntos de filas: (nuevas en b, desaparecidas de a).</summary>
    private static (List<string[]> Nuevas, List<string[]> Quitadas) Diferencia(List<string[]> a, List<string[]> b)
    {
        var cuenta = new Dictionary<string, List<string[]>>();
        foreach (var f in a)
        {
            var k = Clave(f);
            if (!cuenta.TryGetValue(k, out var l)) cuenta[k] = l = new List<string[]>();
            l.Add(f);
        }
        var nuevas = new List<string[]>();
        foreach (var f in b)
        {
            var k = Clave(f);
            if (cuenta.TryGetValue(k, out var l) && l.Count > 0) l.RemoveAt(l.Count - 1);
            else nuevas.Add(f);
        }
        return (nuevas, cuenta.Values.SelectMany(x => x).ToList());
    }

    private static string Clave(string[] f) => string.Join("\u001f", f);

    private static readonly Regex RxTabla = new(
        @"\b(FROM|JOIN|INTO|UPDATE|TABLE(\s+IF\s+(NOT\s+)?EXISTS)?|TRUNCATE)\s+(ONLY\s+)?(?<t>[`""\[]?[\w$]+[`""\]]?(\.[`""\[]?[\w$]+[`""\]]?)?)",
        RegexOptions.IgnoreCase);

    private static List<string> TablasMencionadas(string s, List<string> conocidas)
    {
        var res = new List<string>();
        foreach (Match m in RxTabla.Matches(s))
        {
            var t = m.Groups["t"].Value.Trim('`', '"', '[', ']');
            if (t.Contains('.')) t = t[(t.LastIndexOf('.') + 1)..].Trim('`', '"', '[', ']');
            var real = conocidas.FirstOrDefault(c => string.Equals(c, t, StringComparison.OrdinalIgnoreCase));
            if (real is not null && !res.Contains(real, StringComparer.OrdinalIgnoreCase)) res.Add(real);
        }
        return res;
    }

    private static IEnumerable<string> TablasModificadas(string s, List<string> conocidas)
    {
        var cab = Cabecera(s);
        if (cab is not ("INSERT" or "REPLACE" or "UPDATE" or "DELETE" or "MERGE" or "COPY" or "TRUNCATE")) return Array.Empty<string>();
        return TablasMencionadas(s, conocidas).Take(1);
    }

    private static string Cabecera(string s)
    {
        var t = Regex.Replace(s, @"^(\s*(--[^\n]*\n|/\*.*?\*/))*\s*", "", RegexOptions.Singleline);
        var m = Regex.Match(t, @"^[A-Za-z]+");
        return m.Success ? m.Value.ToUpperInvariant() : "";
    }

    private static bool EsSoloComentario(string s) =>
        Regex.Replace(s, @"--[^\n]*|/\*.*?\*/", "", RegexOptions.Singleline).Trim().Length == 0;

    private static string Resumen(string t, int max)
    {
        t = Regex.Replace(t, @"\s+", " ").Trim();
        return t.Length > max ? t[..(max - 1)] + "…" : t;
    }
}
