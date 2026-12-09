// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SQLQuest.Models;

namespace SQLQuest.Services;

/// <summary>
/// Lee el esquema real de la base de datos del jugador (tablas, columnas, claves,
/// relaciones y unas filas de ejemplo) para dibujarlo en el visor de esquema.
/// Nunca lanza excepciones: si algo falla devuelve lo que haya podido leer.
/// </summary>
public static class SchemaIntrospector
{
    private const int MaxMuestra = 5;
    private const int MaxTablas = 80;
    private const int MaxClavesRedis = 40;
    private const int MaxElementosRedis = 8;
    private const int MaxTextoCelda = 60;

    /// <summary>Introspecciona el motor según su dialecto.</summary>
    public static SchemaGraph Leer(IMotorSql motor, int filasMuestra = 4)
    {
        var grafo = new SchemaGraph();
        if (motor is null) return grafo;
        filasMuestra = Math.Clamp(filasMuestra, 0, MaxMuestra);

        string dialecto;
        try { dialecto = Dialectos.Normalizar(motor.Dialecto); }
        catch { dialecto = Dialectos.Sqlite; }

        try
        {
            switch (dialecto)
            {
                case Dialectos.Postgres: LeerPostgres(motor, grafo, filasMuestra); break;
                case Dialectos.MySql: LeerMySql(motor, grafo, filasMuestra); break;
                case Dialectos.Redis: LeerRedis(motor, grafo); break;
                default: LeerSqlite(motor, grafo, filasMuestra); break;
            }
        }
        catch
        {
            // Devolver lo que se haya podido leer.
        }

        try { MarcarFks(grafo); } catch { }
        return grafo;
    }

    /// <summary>
    /// Superpone al esquema real las tablas que el jugador sólo ha planificado en el
    /// editor (se dibujan discontinuas con la etiqueta EN CONSTRUCCIÓN).
    /// </summary>
    public static SchemaGraph Fusionar(SchemaGraph real, IEnumerable<SchemaTable> planificadas,
        IEnumerable<SchemaRelacion> relacionesPlanificadas)
    {
        var res = new SchemaGraph();
        try
        {
            if (real is not null)
            {
                res.Tablas.AddRange(real.Tablas);
                res.Relaciones.AddRange(real.Relaciones);
            }

            var nombres = new HashSet<string>(res.Tablas.Select(t => t.Nombre), StringComparer.OrdinalIgnoreCase);
            foreach (var p in planificadas ?? Enumerable.Empty<SchemaTable>())
            {
                if (p is null || string.IsNullOrWhiteSpace(p.Nombre) || !nombres.Add(p.Nombre)) continue;
                res.Tablas.Add(new SchemaTable
                {
                    Nombre = p.Nombre,
                    Tipo = string.IsNullOrWhiteSpace(p.Tipo) ? "tabla" : p.Tipo,
                    Filas = 0,
                    Columnas = p.Columnas?.ToList() ?? new List<SchemaColumna>(),
                    Muestra = p.Muestra?.ToList() ?? new List<string[]>(),
                    EnConstruccion = true
                });
            }

            foreach (var r in relacionesPlanificadas ?? Enumerable.Empty<SchemaRelacion>())
            {
                if (r is null || !nombres.Contains(r.TablaOrigen) || !nombres.Contains(r.TablaDestino)) continue;
                var duplicada = res.Relaciones.Any(x =>
                    Igual(x.TablaOrigen, r.TablaOrigen) && Igual(x.ColumnaOrigen, r.ColumnaOrigen) &&
                    Igual(x.TablaDestino, r.TablaDestino) && Igual(x.ColumnaDestino, r.ColumnaDestino));
                if (!duplicada) res.Relaciones.Add(r);
            }
            MarcarFks(res);
        }
        catch
        {
            // Devolver lo fusionado hasta el momento.
        }
        return res;
    }

    // ------------------------------------------------------------------
    //  SQLite
    // ------------------------------------------------------------------

    private static void LeerSqlite(IMotorSql motor, SchemaGraph grafo, int filasMuestra)
    {
        var objetos = Q(motor,
            "SELECT name, type FROM sqlite_master WHERE type IN ('table','view') AND name NOT LIKE 'sqlite\\_%' ESCAPE '\\' ORDER BY type, name");
        if (objetos is null) return;

        foreach (var obj in objetos.Filas.Take(MaxTablas))
        {
            try
            {
                var nombre = Celda(obj, 0);
                if (string.IsNullOrEmpty(nombre)) continue;
                var esVista = Celda(obj, 1) == "view";
                var id = "\"" + nombre.Replace("\"", "\"\"") + "\"";
                var tabla = new SchemaTable { Nombre = nombre, Tipo = esVista ? "vista" : "tabla" };

                // cid | name | type | notnull | dflt_value | pk
                var info = Q(motor, $"PRAGMA table_info({id})");
                if (info is not null)
                {
                    foreach (var f in info.Filas)
                    {
                        tabla.Columnas.Add(new SchemaColumna
                        {
                            Nombre = Celda(f, 1),
                            Tipo = Celda(f, 2),
                            NoNulo = Celda(f, 3) == "1",
                            Defecto = Nulo(Celda(f, 4)),
                            EsPk = Celda(f, 5) is not ("0" or "" or "NULL")
                        });
                    }
                }

                if (!esVista)
                {
                    // Columnas UNIQUE (índices únicos de una sola columna que no sean la PK).
                    var indices = Q(motor, $"PRAGMA index_list({id})");
                    if (indices is not null)
                    {
                        var iUnique = Indice(indices, "unique", 2);
                        var iNombre = Indice(indices, "name", 1);
                        var iOrigen = Indice(indices, "origin", 3);
                        foreach (var ix in indices.Filas)
                        {
                            if (Celda(ix, iUnique) != "1" || Celda(ix, iOrigen) == "pk") continue;
                            var nombreIx = Celda(ix, iNombre);
                            var cols = Q(motor, $"PRAGMA index_info(\"{nombreIx.Replace("\"", "\"\"")}\")");
                            if (cols is null || cols.Filas.Count != 1) continue;
                            var col = Celda(cols.Filas[0], 2);
                            foreach (var c in tabla.Columnas.Where(c => Igual(c.Nombre, col))) c.Unica = true;
                        }
                    }

                    // id | seq | table | from | to | on_update | on_delete | match
                    var fks = Q(motor, $"PRAGMA foreign_key_list({id})");
                    if (fks is not null)
                    {
                        foreach (var f in fks.Filas)
                        {
                            grafo.Relaciones.Add(new SchemaRelacion
                            {
                                TablaOrigen = nombre,
                                ColumnaOrigen = Celda(f, 3),
                                TablaDestino = Celda(f, 2),
                                ColumnaDestino = Nulo(Celda(f, 4)) ?? ""
                            });
                        }
                    }
                }

                LeerConteoYMuestra(motor, tabla, id, filasMuestra);
                grafo.Tablas.Add(tabla);
            }
            catch
            {
                // Seguir con la siguiente tabla.
            }
        }

        // FK sin columna destino explícita => apunta a la PK de la tabla destino.
        foreach (var r in grafo.Relaciones.Where(r => string.IsNullOrEmpty(r.ColumnaDestino)))
        {
            var destino = grafo.Tablas.FirstOrDefault(t => Igual(t.Nombre, r.TablaDestino));
            r.ColumnaDestino = destino?.Columnas.FirstOrDefault(c => c.EsPk)?.Nombre ?? "";
        }
    }

    // ------------------------------------------------------------------
    //  PostgreSQL
    // ------------------------------------------------------------------

    private static void LeerPostgres(IMotorSql motor, SchemaGraph grafo, int filasMuestra)
    {
        const string sqlColumnas = @"
            SELECT cl.relname, cl.relkind, a.attname, format_type(a.atttypid, a.atttypmod),
                   a.attnotnull, pg_get_expr(d.adbin, d.adrelid)
            FROM pg_attribute a
            JOIN pg_class cl ON cl.oid = a.attrelid
            JOIN pg_namespace n ON n.oid = cl.relnamespace
            LEFT JOIN pg_attrdef d ON d.adrelid = a.attrelid AND d.adnum = a.attnum
            WHERE n.nspname = current_schema()
              AND cl.relkind IN ('r', 'v', 'm', 'p', 'f')
              AND a.attnum > 0 AND NOT a.attisdropped
            ORDER BY cl.relname, a.attnum";

        var cols = Q(motor, sqlColumnas);
        var tablas = new Dictionary<string, SchemaTable>(StringComparer.Ordinal);
        if (cols is not null)
        {
            foreach (var f in cols.Filas)
            {
                var nombre = Celda(f, 0);
                if (!tablas.TryGetValue(nombre, out var t))
                {
                    if (tablas.Count >= MaxTablas) continue;
                    var kind = Celda(f, 1);
                    t = new SchemaTable
                    {
                        Nombre = nombre,
                        Tipo = kind switch { "v" => "vista", "m" => "vista materializada", "f" => "tabla externa", _ => "tabla" }
                    };
                    tablas[nombre] = t;
                }
                t.Columnas.Add(new SchemaColumna
                {
                    Nombre = Celda(f, 2),
                    Tipo = Celda(f, 3),
                    NoNulo = EsVerdadero(Celda(f, 4)),
                    Defecto = Nulo(Celda(f, 5))
                });
            }
        }
        else
        {
            // Respaldo con information_schema.
            var res = Q(motor, @"
                SELECT c.table_name, t.table_type, c.column_name, c.data_type, c.is_nullable, c.column_default
                FROM information_schema.columns c
                JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name
                WHERE c.table_schema = current_schema()
                ORDER BY c.table_name, c.ordinal_position");
            if (res is null) return;
            foreach (var f in res.Filas)
            {
                var nombre = Celda(f, 0);
                if (!tablas.TryGetValue(nombre, out var t))
                {
                    t = new SchemaTable { Nombre = nombre, Tipo = Celda(f, 1) == "VIEW" ? "vista" : "tabla" };
                    tablas[nombre] = t;
                }
                t.Columnas.Add(new SchemaColumna
                {
                    Nombre = Celda(f, 2),
                    Tipo = Celda(f, 3),
                    NoNulo = Celda(f, 4) == "NO",
                    Defecto = Nulo(Celda(f, 5))
                });
            }
        }

        // Restricciones: PK, FK y UNIQUE (una fila por columna).
        const string sqlRestricciones = @"
            SELECT con.contype, cl.relname, a.attname, fcl.relname, fa.attname, array_length(con.conkey, 1)
            FROM pg_constraint con
            JOIN pg_class cl ON cl.oid = con.conrelid
            JOIN pg_namespace n ON n.oid = cl.relnamespace
            CROSS JOIN LATERAL unnest(con.conkey) WITH ORDINALITY AS k(attnum, ord)
            JOIN pg_attribute a ON a.attrelid = con.conrelid AND a.attnum = k.attnum
            LEFT JOIN pg_class fcl ON fcl.oid = con.confrelid
            LEFT JOIN pg_attribute fa ON fa.attrelid = con.confrelid AND fa.attnum = con.confkey[k.ord]
            WHERE n.nspname = current_schema() AND con.contype IN ('p', 'f', 'u')
            ORDER BY con.conname, k.ord";
        var restr = Q(motor, sqlRestricciones);
        if (restr is not null)
        {
            foreach (var f in restr.Filas)
            {
                if (!tablas.TryGetValue(Celda(f, 1), out var t)) continue;
                var col = t.Columnas.FirstOrDefault(c => c.Nombre == Celda(f, 2));
                switch (Celda(f, 0))
                {
                    case "p":
                        if (col is not null) { col.EsPk = true; col.NoNulo = true; }
                        break;
                    case "u":
                        if (col is not null && Celda(f, 5) == "1") col.Unica = true;
                        break;
                    case "f":
                        grafo.Relaciones.Add(new SchemaRelacion
                        {
                            TablaOrigen = t.Nombre,
                            ColumnaOrigen = Celda(f, 2),
                            TablaDestino = Celda(f, 3),
                            ColumnaDestino = Celda(f, 4)
                        });
                        break;
                }
            }
        }

        foreach (var t in tablas.Values.OrderBy(t => t.Tipo != "tabla").ThenBy(t => t.Nombre, StringComparer.Ordinal))
        {
            try { LeerConteoYMuestra(motor, t, "\"" + t.Nombre.Replace("\"", "\"\"") + "\"", filasMuestra); } catch { }
            grafo.Tablas.Add(t);
        }
    }

    // ------------------------------------------------------------------
    //  MySQL
    // ------------------------------------------------------------------

    private static void LeerMySql(IMotorSql motor, SchemaGraph grafo, int filasMuestra)
    {
        var tablas = new Dictionary<string, SchemaTable>(StringComparer.OrdinalIgnoreCase);
        var lista = Q(motor,
            "SELECT TABLE_NAME, TABLE_TYPE FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() ORDER BY TABLE_TYPE, TABLE_NAME");
        if (lista is not null)
        {
            foreach (var f in lista.Filas.Take(MaxTablas))
            {
                var nombre = Celda(f, 0);
                tablas[nombre] = new SchemaTable
                {
                    Nombre = nombre,
                    Tipo = Celda(f, 1).Contains("VIEW", StringComparison.OrdinalIgnoreCase) ? "vista" : "tabla"
                };
            }
        }

        var cols = Q(motor, @"
            SELECT TABLE_NAME, COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE, COLUMN_DEFAULT, COLUMN_KEY
            FROM information_schema.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE()
            ORDER BY TABLE_NAME, ORDINAL_POSITION");
        if (cols is not null)
        {
            foreach (var f in cols.Filas)
            {
                var nombre = Celda(f, 0);
                if (!tablas.TryGetValue(nombre, out var t))
                {
                    if (tablas.Count >= MaxTablas) continue;
                    t = new SchemaTable { Nombre = nombre, Tipo = "tabla" };
                    tablas[nombre] = t;
                }
                var clave = Celda(f, 5);
                t.Columnas.Add(new SchemaColumna
                {
                    Nombre = Celda(f, 1),
                    Tipo = Celda(f, 2),
                    NoNulo = Celda(f, 3) == "NO",
                    Defecto = Nulo(Celda(f, 4)),
                    EsPk = clave == "PRI",
                    Unica = clave == "UNI"
                });
            }
        }

        var fks = Q(motor, @"
            SELECT TABLE_NAME, COLUMN_NAME, REFERENCED_TABLE_NAME, REFERENCED_COLUMN_NAME
            FROM information_schema.KEY_COLUMN_USAGE
            WHERE TABLE_SCHEMA = DATABASE() AND REFERENCED_TABLE_NAME IS NOT NULL
            ORDER BY TABLE_NAME, CONSTRAINT_NAME, ORDINAL_POSITION");
        if (fks is not null)
        {
            foreach (var f in fks.Filas)
            {
                grafo.Relaciones.Add(new SchemaRelacion
                {
                    TablaOrigen = Celda(f, 0),
                    ColumnaOrigen = Celda(f, 1),
                    TablaDestino = Celda(f, 2),
                    ColumnaDestino = Celda(f, 3)
                });
            }
        }

        foreach (var t in tablas.Values.OrderBy(t => t.Tipo != "tabla").ThenBy(t => t.Nombre, StringComparer.OrdinalIgnoreCase))
        {
            try { LeerConteoYMuestra(motor, t, "`" + t.Nombre.Replace("`", "``") + "`", filasMuestra); } catch { }
            grafo.Tablas.Add(t);
        }
    }

    // ------------------------------------------------------------------
    //  Redis
    // ------------------------------------------------------------------

    private static void LeerRedis(IMotorSql motor, SchemaGraph grafo)
    {
        var claves = Q(motor, "KEYS *");
        if (claves is null) return;

        var nombres = claves.Filas.Select(f => Celda(f, 0))
            .Where(k => !string.IsNullOrEmpty(k) && k != "NULL" && k != "(empty array)")
            .Distinct()
            .OrderBy(k => k, StringComparer.Ordinal)
            .Take(MaxClavesRedis)
            .ToList();

        foreach (var clave in nombres)
        {
            try
            {
                var k = ComillasRedis(clave);
                var tipo = Primera(Q(motor, "TYPE " + k)).Trim().TrimStart('+').Trim('"').ToLowerInvariant();
                if (string.IsNullOrEmpty(tipo) || tipo == "none") continue;

                var nodo = new SchemaTable { Nombre = clave, Tipo = "redis:" + tipo };
                switch (tipo)
                {
                    case "string":
                    {
                        var valor = Primera(Q(motor, "GET " + k));
                        nodo.Columnas.Add(new SchemaColumna { Nombre = "valor", Tipo = Recortar(valor) });
                        nodo.Filas = 1;
                        break;
                    }
                    case "hash":
                    {
                        var elems = Elementos(Q(motor, "HGETALL " + k));
                        for (var i = 0; i + 1 < elems.Count && nodo.Columnas.Count < MaxElementosRedis; i += 2)
                            nodo.Columnas.Add(new SchemaColumna { Nombre = elems[i], Tipo = Recortar(elems[i + 1]) });
                        nodo.Filas = Entero(Q(motor, "HLEN " + k), elems.Count / 2);
                        break;
                    }
                    case "list":
                    {
                        var elems = Elementos(Q(motor, "LRANGE " + k + " 0 " + (MaxElementosRedis - 1)));
                        for (var i = 0; i < elems.Count && i < MaxElementosRedis; i++)
                            nodo.Columnas.Add(new SchemaColumna { Nombre = "[" + i + "]", Tipo = Recortar(elems[i]) });
                        nodo.Filas = Entero(Q(motor, "LLEN " + k), elems.Count);
                        break;
                    }
                    case "set":
                    {
                        var elems = Elementos(Q(motor, "SMEMBERS " + k));
                        foreach (var e in elems.OrderBy(e => e, StringComparer.Ordinal).Take(MaxElementosRedis))
                            nodo.Columnas.Add(new SchemaColumna { Nombre = Recortar(e), Tipo = "miembro" });
                        nodo.Filas = Entero(Q(motor, "SCARD " + k), elems.Count);
                        break;
                    }
                    case "zset":
                    {
                        var elems = Elementos(Q(motor, "ZRANGE " + k + " 0 " + (MaxElementosRedis - 1) + " WITHSCORES"));
                        for (var i = 0; i + 1 < elems.Count && nodo.Columnas.Count < MaxElementosRedis; i += 2)
                            nodo.Columnas.Add(new SchemaColumna { Nombre = Recortar(elems[i]), Tipo = elems[i + 1] });
                        nodo.Filas = Entero(Q(motor, "ZCARD " + k), elems.Count / 2);
                        break;
                    }
                    default:
                        nodo.Filas = -1;
                        break;
                }
                grafo.Tablas.Add(nodo);
            }
            catch
            {
                // Seguir con la siguiente clave.
            }
        }
    }

    private static string ComillasRedis(string clave) =>
        "\"" + clave.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    /// <summary>Aplana un resultado de Redis (una fila por elemento) a una lista de textos.</summary>
    private static List<string> Elementos(ResultadoConsulta? r)
    {
        var res = new List<string>();
        if (r is null) return res;
        foreach (var f in r.Filas)
        {
            if (f is null) continue;
            if (f.Length == 1 && (f[0] == "(empty array)" || f[0] == "(empty list or set)")) continue;
            res.AddRange(f.Select(c => c ?? "NULL"));
        }
        return res;
    }

    private static long Entero(ResultadoConsulta? r, long porDefecto)
    {
        var s = Primera(r).Replace("(integer)", "").Trim();
        return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : porDefecto;
    }

    // ------------------------------------------------------------------
    //  Utilidades comunes
    // ------------------------------------------------------------------

    private static void LeerConteoYMuestra(IMotorSql motor, SchemaTable tabla, string identificador, int filasMuestra)
    {
        var conteo = Q(motor, $"SELECT COUNT(*) FROM {identificador}");
        tabla.Filas = conteo is not null && conteo.Filas.Count > 0 &&
                      long.TryParse(Celda(conteo.Filas[0], 0), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
            ? n
            : -1;

        if (filasMuestra <= 0 || tabla.Filas == 0) return;
        var muestra = Q(motor, $"SELECT * FROM {identificador} LIMIT {filasMuestra}");
        if (muestra is null) return;

        // Alinear las celdas con las columnas del nodo (por nombre; si no, por posición).
        var mapa = new int[tabla.Columnas.Count];
        for (var i = 0; i < mapa.Length; i++)
        {
            var idx = muestra.Columnas.FindIndex(c => Igual(c, tabla.Columnas[i].Nombre));
            mapa[i] = idx >= 0 ? idx : (i < muestra.Columnas.Count ? i : -1);
        }
        foreach (var fila in muestra.Filas.Take(filasMuestra))
        {
            var alineada = new string[mapa.Length];
            for (var i = 0; i < mapa.Length; i++)
                alineada[i] = mapa[i] >= 0 && mapa[i] < fila.Length ? Recortar(fila[mapa[i]] ?? "NULL") : "";
            tabla.Muestra.Add(alineada);
        }
    }

    /// <summary>Marca EsFk en las columnas origen de cada relación.</summary>
    private static void MarcarFks(SchemaGraph grafo)
    {
        foreach (var r in grafo.Relaciones)
        {
            var t = grafo.Tablas.FirstOrDefault(x => Igual(x.Nombre, r.TablaOrigen));
            var c = t?.Columnas.FirstOrDefault(x => Igual(x.Nombre, r.ColumnaOrigen));
            if (c is not null) c.EsFk = true;
        }
    }

    private static ResultadoConsulta? Q(IMotorSql motor, string sql)
    {
        try { return motor.Consultar(sql); }
        catch { return null; }
    }

    private static string Primera(ResultadoConsulta? r) =>
        r is not null && r.Filas.Count > 0 && r.Filas[0].Length > 0 ? r.Filas[0][0] ?? "" : "";

    private static string Celda(string[] fila, int i) =>
        fila is not null && i >= 0 && i < fila.Length ? fila[i] ?? "" : "";

    private static int Indice(ResultadoConsulta r, string columna, int porDefecto)
    {
        var i = r.Columnas.FindIndex(c => Igual(c, columna));
        return i >= 0 ? i : porDefecto;
    }

    private static string? Nulo(string s) => string.IsNullOrEmpty(s) || s == "NULL" ? null : s;

    private static bool EsVerdadero(string s) =>
        s.Equals("t", StringComparison.OrdinalIgnoreCase) || s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1";

    private static bool Igual(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string Recortar(string s)
    {
        s = (s ?? "").Replace('\n', ' ').Replace('\r', ' ');
        return s.Length <= MaxTextoCelda ? s : s[..(MaxTextoCelda - 1)] + "…";
    }
}
