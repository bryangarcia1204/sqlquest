// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SQLQuest.Services.Nexo;

/// <summary>Definición de una columna del ORM (Campo.entero(pk=true), Campo.texto(nulo=false)...).</summary>
public sealed class CampoDef
{
    public string Tipo = "texto";
    public bool Pk, Unico, Auto;
    public bool Nulo = true;
    public object? Defecto;
    public bool TieneDefecto;
    public string? Ref;
}

/// <summary>Estado del ORM en una ejecución.</summary>
internal sealed class OrmEstado
{
    public ConexionNx? Conexion;
    public readonly List<string> Sql = new();
    public NxClase Modelo = null!, Campo = null!, Consulta = null!;
}

/// <summary>Consulta encadenable: Cliente.donde(...).ordenar(...).limite(...).obtener()</summary>
internal sealed class ConsultaDef
{
    public NxClase Modelo = null!;
    public readonly List<string> Condiciones = new();
    public readonly List<object?> Params = new();
    public string? Orden;
    public long? Limite, Desplazar;
}

/// <summary>Metadatos de una clase modelo.</summary>
internal sealed class MetaModelo
{
    public string Tabla = "";
    public readonly List<(string Nombre, CampoDef Def)> Campos = new();
    public string Pk = "id";
    public CampoDef? Def(string n) => Campos.FirstOrDefault(c => c.Nombre == n).Def;
}

/// <summary>Módulo <c>orm</c>: ORM Active Record escrito en C#.</summary>
internal static class Orm
{
    private static readonly Regex Ident = new(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled);

    public static OrmEstado Estado(Interprete it)
    {
        if (it.Estado.TryGetValue("orm", out var o)) return (OrmEstado)o;
        var e = new OrmEstado();
        it.Estado["orm"] = e;
        e.Campo = CrearCampo(it);
        e.Consulta = CrearConsulta(it);
        e.Modelo = CrearModelo(it);
        return e;
    }

    public static NxModulo Crear(Interprete it)
    {
        var e = Estado(it);
        var m = new NxModulo("orm");
        m.Miembros["Modelo"] = e.Modelo;
        m.Miembros["Campo"] = e.Campo;
        m.Fn("usar", (it2, _, a) =>
        {
            var c = ModuloDb.DeValor(a.Any(0, "conexion")) ?? throw it2.Error("ErrorTipo", "orm.usar(): se esperaba una conexión creada con db.conectar(...).");
            Estado(it2).Conexion = c;
            return null;
        });
        m.Fn("conexion", (it2, _, _) => Estado(it2).Conexion is { } c ? ModuloDb.Envolver(it2, c) : null);
        m.Fn("migrar", (it2, _, a) =>
        {
            var l = a.Any(0, "modelos") switch
            {
                NxLista lista => lista.Items,
                NxClase c => new List<object?> { c },
                var v => throw it2.Error("ErrorTipo", $"orm.migrar(): se esperaba una lista de modelos, no {Interprete.TipoDe(v)}."),
            };
            var creadas = new NxLista();
            foreach (var x in l)
            {
                if (x is not NxClase c) throw it2.Error("ErrorTipo", "orm.migrar(): cada elemento debe ser una clase modelo.");
                Migrar(it2, c);
                creadas.Items.Add(Meta(it2, c).Tabla);
            }
            return creadas;
        });
        m.Fn("sql_generado", (it2, _, _) => new NxLista(Estado(it2).Sql.Select(s => (object?)s)));
        m.Fn("limpiar_sql", (it2, _, _) => { Estado(it2).Sql.Clear(); return null; });
        m.Fn("transaccion", (it2, _, a) => ModuloDb.Transaccion(it2, Conn(it2), a.Fun(0, "funcion"), null));
        return m;
    }

    private static ConexionNx Conn(Interprete it)
    {
        var c = Estado(it).Conexion ?? throw it.Error("ErrorDB", "El ORM no tiene conexión: llama primero a orm.usar(db.conectar(\"sqlite://...\")).");
        if (c.Cerrada) throw it.Error("ErrorConexion", "La conexión del ORM está cerrada.");
        return c;
    }

    private static object? Sql(Interprete it, string sql, List<object?> ps, ModuloDb.Modo modo) =>
        ModuloDb.Ejecutar(it, Conn(it), sql, ps.Count > 0 ? new NxLista(ps) : null, modo, Estado(it).Sql);

    private static string Id(Interprete it, string s, string que)
    {
        if (!Ident.IsMatch(s)) throw it.Error("ErrorSeguridad", $"Nombre de {que} no válido: «{s}» (solo letras, números y _).");
        return s;
    }

    // ───────────────────────── Campo ─────────────────────────

    private static NxClase CrearCampo(Interprete it)
    {
        var c = it.ClaseNativa("Campo", null, "Usa Campo.entero(), Campo.texto(), Campo.decimal()... para definir columnas.");
        foreach (var tipo in new[] { "entero", "texto", "decimal", "real", "booleano", "fecha", "foranea" })
        {
            var t = tipo;
            c.Nativo(t, (it2, _, a) =>
            {
                var d = new CampoDef { Tipo = t == "real" ? "decimal" : t == "foranea" ? "entero" : t };
                int i0 = 0;
                if (t == "foranea") { d.Ref = Id(it2, a.Str(0, "tabla"), "tabla"); i0 = 1; }
                if (a.K != null)
                {
                    foreach (var (k, v) in a.K)
                    {
                        switch (k)
                        {
                            case "pk": d.Pk = Ops.Verdad(v); break;
                            case "nulo": d.Nulo = Ops.Verdad(v); break;
                            case "unico": d.Unico = Ops.Verdad(v); break;
                            case "defecto": d.Defecto = v; d.TieneDefecto = true; break;
                            case "ref" or "referencia": d.Ref = Id(it2, it2.ATexto(v), "tabla"); break;
                            case "tabla" when t == "foranea": break;
                            default: throw it2.Error("ErrorTipo", $"Campo.{t}(): opción desconocida «{k}». Usa pk, nulo, unico, defecto o ref.");
                        }
                    }
                }
                if (a.Count > i0) throw it2.Error("ErrorTipo", $"Campo.{t}(): usa argumentos con nombre, p. ej. Campo.{t}(nulo=false).");
                if (d.Pk) { d.Nulo = false; d.Auto = d.Tipo == "entero"; }
                var inst = it2.Nuevo(Estado(it2).Campo, d);
                inst["tipo"] = d.Tipo;
                return inst;
            }, estatico: true);
        }
        c.Nativo("__texto", (_, s, _) =>
        {
            var d = (CampoDef)((NxInstancia)s!).Nativo!;
            return $"<Campo {d.Tipo}{(d.Pk ? " pk" : "")}{(!d.Nulo && !d.Pk ? " no nulo" : "")}{(d.Unico ? " único" : "")}>";
        });
        return c;
    }

    public static MetaModelo Meta(Interprete it, NxClase c)
    {
        var e = Estado(it);
        if (ReferenceEquals(c, e.Modelo)) throw it.Error("ErrorTipo", "Modelo es la clase base: crea tu propia clase con «class Cliente extends Modelo { ... }».");
        if (!c.EsSubclaseDe(e.Modelo)) throw it.Error("ErrorTipo", $"{c.Nombre} no es un modelo (debe extender Modelo).");
        var m = new MetaModelo();
        m.Tabla = c.TryEstatico("tabla", out var t) && t is string ts ? Id(it, ts, "tabla") : Id(it, c.Nombre.ToLowerInvariant() + "s", "tabla");
        if (!c.TryEstatico("campos", out var cv) || cv is not NxDict campos)
            throw it.Error("ErrorTipo", $"El modelo {c.Nombre} necesita «static campos = {{\"nombre\": Campo.texto(), ...}};».");
        foreach (var (k, v) in campos.Items)
        {
            var nombre = Id(it, it.ATexto(k), "columna");
            CampoDef def = v switch
            {
                NxInstancia { Nativo: CampoDef d } => d,
                string s when s is "entero" or "texto" or "decimal" or "booleano" or "fecha" => new CampoDef { Tipo = s },
                _ => throw it.Error("ErrorTipo", $"{c.Nombre}.campos[\"{nombre}\"] debe ser un Campo (Campo.texto(), Campo.entero()...)."),
            };
            m.Campos.Add((nombre, def));
        }
        var pk = m.Campos.FirstOrDefault(x => x.Def.Pk);
        if (pk.Nombre == null)
        {
            m.Campos.Insert(0, ("id", new CampoDef { Tipo = "entero", Pk = true, Auto = true, Nulo = false }));
            m.Pk = "id";
        }
        else m.Pk = pk.Nombre;
        return m;
    }

    // ───────────────────────── DDL ─────────────────────────

    public static string TipoSql(string tipo, Dialecto d) => (tipo, d) switch
    {
        ("entero", Dialecto.Mysql) => "INT",
        ("entero", _) => "INTEGER",
        ("texto", Dialecto.Mysql) => "VARCHAR(255)",
        ("texto", _) => "TEXT",
        ("decimal", Dialecto.Sqlite) => "REAL",
        ("decimal", Dialecto.Postgres) => "NUMERIC(12,2)",
        ("decimal", _) => "DECIMAL(12,2)",
        ("booleano", Dialecto.Mysql) => "TINYINT(1)",
        ("booleano", _) => "BOOLEAN",
        ("fecha", Dialecto.Sqlite) => "TEXT",
        ("fecha", Dialecto.Postgres) => "TIMESTAMP",
        ("fecha", _) => "DATETIME",
        _ => "TEXT",
    };

    public static string LiteralSql(Interprete it, object? v, Dialecto d) => v switch
    {
        null => "NULL",
        bool b => d == Dialecto.Postgres ? (b ? "TRUE" : "FALSE") : (b ? "1" : "0"),
        long l => l.ToString(CultureInfo.InvariantCulture),
        double x => x.ToString("R", CultureInfo.InvariantCulture),
        string s => "'" + s.Replace("'", "''") + "'",
        _ => "'" + it.ATexto(v).Replace("'", "''") + "'",
    };

    public static string ColumnaSql(Interprete it, string nombre, CampoDef c, Dialecto d)
    {
        var sb = new StringBuilder(nombre).Append(' ');
        if (c.Pk && c.Auto)
        {
            sb.Append(d switch
            {
                Dialecto.Postgres => "SERIAL PRIMARY KEY",
                Dialecto.Mysql => "INT AUTO_INCREMENT PRIMARY KEY",
                _ => "INTEGER PRIMARY KEY AUTOINCREMENT",
            });
            return sb.ToString();
        }
        sb.Append(TipoSql(c.Tipo, d));
        if (c.Pk) sb.Append(" PRIMARY KEY");
        if (!c.Nulo && !c.Pk) sb.Append(" NOT NULL");
        if (c.Unico) sb.Append(" UNIQUE");
        if (c.TieneDefecto) sb.Append(" DEFAULT ").Append(LiteralSql(it, c.Defecto, d));
        if (c.Ref != null) sb.Append(" REFERENCES ").Append(c.Ref).Append("(id)");
        return sb.ToString();
    }

    private static void Migrar(Interprete it, NxClase c)
    {
        var m = Meta(it, c);
        var d = Conn(it).Dialecto;
        var cols = m.Campos.Select(x => "    " + ColumnaSql(it, x.Nombre, x.Def, d));
        var sql = $"CREATE TABLE IF NOT EXISTS {m.Tabla} (\n{string.Join(",\n", cols)}\n)";
        Sql(it, sql, new List<object?>(), ModuloDb.Modo.Ejecutar);
    }

    // ───────────────────────── conversión ─────────────────────────

    private static object? AColumna(Interprete it, object? v, CampoDef? def, string col)
    {
        if (v == null || def == null) return v;
        try
        {
            return def.Tipo switch
            {
                "entero" when v is NxInstancia inst => inst["id"],
                "entero" => v is long ? v : Builtins.AEntero(it, v is string s ? s.Trim() : v),
                "decimal" => v is double ? v : (object)Builtins.AReal(it, v),
                "booleano" => v is bool ? v : v is string sb ? sb.Trim().ToLowerInvariant() is "1" or "true" or "si" or "sí" : Ops.Verdad(v),
                "texto" or "fecha" => v is string ? v : it.ATexto(v),
                _ => v,
            };
        }
        catch (NexoError e)
        {
            throw it.Error("ErrorValor", $"Valor no válido para la columna «{col}» ({def.Tipo}): {e.Mensaje}");
        }
    }

    private static object? DesdeColumna(object? v, CampoDef? def)
    {
        if (v == null || def == null) return v;
        return def.Tipo switch
        {
            "booleano" when v is long l => l != 0,
            "decimal" when v is long l => (double)l,
            "entero" when v is double d && Math.Floor(d) == d => (long)d,
            _ => v,
        };
    }

    private static NxInstancia DesdeFila(Interprete it, NxClase c, MetaModelo m, NxDict fila)
    {
        var inst = it.Nuevo(c);
        foreach (var (k, v) in fila.Items)
        {
            var n = it.ATexto(k);
            inst.Campos[n] = DesdeColumna(v, m.Def(n));
        }
        return inst;
    }

    // ───────────────────────── Modelo ─────────────────────────

    private static NxClase CrearModelo(Interprete it)
    {
        var c = it.ClaseNativa("Modelo");
        NxClase Cls(Interprete i, object? self) => self as NxClase ?? (self as NxInstancia)?.Clase ?? throw i.Error("ErrorTipo", "Este método se llama sobre una clase modelo, p. ej. Cliente.crear({...}).");
        NxInstancia Ins(Interprete i, object? self) => self as NxInstancia ?? throw i.Error("ErrorTipo", "Este método se llama sobre un objeto del modelo.");

        c.Nativo("__init", (it2, self, a) =>
        {
            var inst = Ins(it2, self);
            var m = Meta(it2, inst.Clase);
            foreach (var (n, _) in m.Campos) if (!inst.Campos.ContainsKey(n)) inst.Campos[n] = null;
            if (a.Get(0, "datos") is NxDict d)
                foreach (var (k, v) in d.Items) it2.AsignarMiembro(inst, it2.ATexto(k), v);
            if (a.K != null)
                foreach (var (k, v) in a.K) if (k != "datos") it2.AsignarMiembro(inst, k, v);
            return null;
        });
        c.Nativo("crear", (it2, self, a) =>
        {
            var cls = Cls(it2, self);
            var pos = new List<object?>();
            if (a.Count > 0) pos.Add(a[0]);
            var inst = it2.Instanciar(cls, pos, a.K);
            Guardar(it2, inst, forzarInsercion: true);   // crear() siempre inserta, aunque traiga id (restauraciones)
            return inst;
        }, estatico: true);
        c.Nativo("buscar", (it2, self, a) => Buscar(it2, Cls(it2, self), a.Any(0, "id")), estatico: true);
        c.Nativo("buscar_o_fallar", (it2, self, a) =>
        {
            var cls = Cls(it2, self);
            var r = Buscar(it2, cls, a.Any(0, "id"));
            if (r != null) return r;
            var err = it2.CrearError(it2.ClasesError["ErrorHttp"], $"{cls.Nombre} {it2.ATexto(a[0])} no encontrado.");
            err["estado"] = 404L;
            throw it2.Lanzar(err);
        }, estatico: true);
        c.Nativo("todos", (it2, self, _) => Obtener(it2, NuevaConsulta(it2, Cls(it2, self))), estatico: true);
        c.Nativo("consulta", (it2, self, _) => ConsultaObj(it2, NuevaConsulta(it2, Cls(it2, self))), estatico: true);
        foreach (var met in new[] { "donde", "ordenar", "limite", "desplazar" })
        {
            var nombre = met;
            c.Nativo(nombre, (it2, self, a) =>
            {
                var q = ConsultaObj(it2, NuevaConsulta(it2, Cls(it2, self)));
                return it2.LlamarMetodo(q, nombre, a.P, a.K);
            }, estatico: true);
        }
        c.Nativo("primero", (it2, self, _) => Primero(it2, NuevaConsulta(it2, Cls(it2, self))), estatico: true);
        c.Nativo("contar", (it2, self, _) => Contar(it2, NuevaConsulta(it2, Cls(it2, self))), estatico: true);
        c.Nativo("tabla_sql", (it2, self, _) => Meta(it2, Cls(it2, self)).Tabla, estatico: true);

        c.Nativo("guardar", (it2, self, _) => { Guardar(it2, Ins(it2, self)); return self; });
        c.Nativo("borrar", (it2, self, _) =>
        {
            var inst = Ins(it2, self);
            var m = Meta(it2, inst.Clase);
            var id = inst[m.Pk] ?? throw it2.Error("ErrorDB", $"No se puede borrar un {inst.Clase.Nombre} que no se ha guardado (no tiene {m.Pk}).");
            var n = (long)Sql(it2, $"DELETE FROM {m.Tabla} WHERE {m.Pk} = ?", new() { id }, ModuloDb.Modo.Ejecutar)!;
            return n > 0;
        });
        c.Nativo("refrescar", (it2, self, _) =>
        {
            var inst = Ins(it2, self);
            var m = Meta(it2, inst.Clase);
            var fila = Sql(it2, $"SELECT * FROM {m.Tabla} WHERE {m.Pk} = ?", new() { inst[m.Pk] }, ModuloDb.Modo.Uno) as NxDict
                ?? throw it2.Error("ErrorDB", $"El registro {inst.Clase.Nombre} {it2.ATexto(inst[m.Pk])} ya no existe.");
            foreach (var (k, v) in fila.Items) inst.Campos[it2.ATexto(k)] = DesdeColumna(v, m.Def(it2.ATexto(k)));
            return self;
        });
        c.Nativo("a_dict", (it2, self, _) =>
        {
            var inst = Ins(it2, self);
            var d = new NxDict();
            foreach (var (k, v) in inst.Campos)
                if (!(inst.Clase.TodosCampos.TryGetValue(k, out var ci) && ci.Privado) && v is not (NxFuncion or NxNativa or NxLigado))
                    d.Items[k] = v;
            return d;
        });
        c.Nativo("tiene_muchos", (it2, self, a) =>
        {
            var inst = Ins(it2, self);
            var otra = a.Clase(0, "modelo");
            var fk = Id(it2, a.StrOpt(1, "clave_foranea") ?? inst.Clase.Nombre.ToLowerInvariant() + "_id", "columna");
            var q = NuevaConsulta(it2, otra);
            q.Condiciones.Add($"{fk} = ?");
            q.Params.Add(inst[Meta(it2, inst.Clase).Pk]);
            return Obtener(it2, q);
        });
        c.Nativo("tiene_uno", (it2, self, a) =>
        {
            var inst = Ins(it2, self);
            var otra = a.Clase(0, "modelo");
            var fk = Id(it2, a.StrOpt(1, "clave_foranea") ?? inst.Clase.Nombre.ToLowerInvariant() + "_id", "columna");
            var q = NuevaConsulta(it2, otra);
            q.Condiciones.Add($"{fk} = ?");
            q.Params.Add(inst[Meta(it2, inst.Clase).Pk]);
            return Primero(it2, q);
        });
        c.Nativo("pertenece_a", (it2, self, a) =>
        {
            var inst = Ins(it2, self);
            var otra = a.Clase(0, "modelo");
            var fk = a.StrOpt(1, "clave_foranea") ?? otra.Nombre.ToLowerInvariant() + "_id";
            var v = inst.Campos.TryGetValue(fk, out var x) ? x : throw it2.Error("ErrorAtributo", $"{inst.Clase.Nombre} no tiene la columna «{fk}».");
            return v == null ? null : Buscar(it2, otra, v);
        });
        return c;
    }

    private static object? Buscar(Interprete it, NxClase c, object? id)
    {
        var m = Meta(it, c);
        var fila = Sql(it, $"SELECT * FROM {m.Tabla} WHERE {m.Pk} = ?", new() { AColumna(it, id, m.Def(m.Pk), m.Pk) }, ModuloDb.Modo.Uno) as NxDict;
        return fila == null ? null : DesdeFila(it, c, m, fila);
    }

    private static void Guardar(Interprete it, NxInstancia inst, bool forzarInsercion = false)
    {
        var m = Meta(it, inst.Clase);
        var cx = Conn(it);
        var pkDef = m.Def(m.Pk)!;
        var id = inst.Campos.TryGetValue(m.Pk, out var x) ? x : null;
        if (id != null) inst.Campos[m.Pk] = id = AColumna(it, id, pkDef, m.Pk);
        bool existe = !forzarInsercion && id != null && (pkDef.Auto
            || Sql(it, $"SELECT COUNT(*) FROM {m.Tabla} WHERE {m.Pk} = ?", new() { id }, ModuloDb.Modo.Valor) is long n && n > 0);
        var cols = new List<string>();
        var vals = new List<object?>();
        foreach (var (nombre, def) in m.Campos)
        {
            if (nombre == m.Pk) continue;
            inst.Campos.TryGetValue(nombre, out var v);
            if (!existe && v == null && def.TieneDefecto) continue; // que la base aplique el DEFAULT
            if (existe && !inst.Campos.ContainsKey(nombre)) continue;
            var conv = AColumna(it, v, def, nombre);
            inst.Campos[nombre] = conv;
            cols.Add(nombre);
            vals.Add(conv);
        }
        if (existe)
        {
            if (cols.Count == 0) return;
            vals.Add(id);
            Sql(it, $"UPDATE {m.Tabla} SET {string.Join(", ", cols.Select(c => c + " = ?"))} WHERE {m.Pk} = ?", vals, ModuloDb.Modo.Ejecutar);
            return;
        }
        if (id != null) { cols.Insert(0, m.Pk); vals.Insert(0, id); }
        var sql = cols.Count == 0
            ? (cx.Dialecto == Dialecto.Mysql ? $"INSERT INTO {m.Tabla} () VALUES ()" : $"INSERT INTO {m.Tabla} DEFAULT VALUES")
            : $"INSERT INTO {m.Tabla} ({string.Join(", ", cols)}) VALUES ({string.Join(", ", cols.Select(_ => "?"))})";
        if (cx.Dialecto == Dialecto.Postgres && id == null)
            inst.Campos[m.Pk] = Sql(it, sql + $" RETURNING {m.Pk}", vals, ModuloDb.Modo.Valor);
        else
        {
            Sql(it, sql, vals, ModuloDb.Modo.Ejecutar);
            if (id == null) inst.Campos[m.Pk] = ModuloDb.UltimoId(it, cx);
        }
        foreach (var (nombre, def) in m.Campos)
            if (def.TieneDefecto && (!inst.Campos.TryGetValue(nombre, out var v) || v == null)) inst.Campos[nombre] = def.Defecto;
    }

    // ───────────────────────── Consulta ─────────────────────────

    private static ConsultaDef NuevaConsulta(Interprete it, NxClase c)
    {
        Meta(it, c);
        return new ConsultaDef { Modelo = c };
    }

    private static NxInstancia ConsultaObj(Interprete it, ConsultaDef q) => it.Nuevo(Estado(it).Consulta, q);

    private static string Sql(Interprete it, ConsultaDef q, string select, bool conOrden = true)
    {
        var m = Meta(it, q.Modelo);
        var sb = new StringBuilder($"SELECT {select} FROM {m.Tabla}");
        if (q.Condiciones.Count > 0) sb.Append(" WHERE ").Append(string.Join(" AND ", q.Condiciones.Select(c => q.Condiciones.Count > 1 ? "(" + c + ")" : c)));
        if (conOrden)
        {
            if (q.Orden != null) sb.Append(" ORDER BY ").Append(q.Orden);
            if (q.Limite != null) sb.Append(" LIMIT ").Append(q.Limite);
            if (q.Desplazar != null)
            {
                if (q.Limite == null && Conn(it).Dialecto != Dialecto.Postgres) sb.Append(" LIMIT ").Append(Conn(it).Dialecto == Dialecto.Mysql ? "18446744073709551615" : "-1");
                sb.Append(" OFFSET ").Append(q.Desplazar);
            }
        }
        return sb.ToString();
    }

    private static NxLista Obtener(Interprete it, ConsultaDef q)
    {
        var m = Meta(it, q.Modelo);
        var filas = (NxLista)Sql(it, Sql(it, q, "*"), q.Params, ModuloDb.Modo.Filas)!;
        return new NxLista(filas.Items.Select(f => (object?)DesdeFila(it, q.Modelo, m, (NxDict)f!)));
    }

    private static object? Primero(Interprete it, ConsultaDef q)
    {
        var lim = q.Limite;
        q.Limite = 1;
        try
        {
            var l = Obtener(it, q);
            return l.Items.Count > 0 ? l.Items[0] : null;
        }
        finally { q.Limite = lim; }
    }

    private static long Contar(Interprete it, ConsultaDef q) =>
        Builtins.AEntero(it, Sql(it, Sql(it, q, "COUNT(*)", false), q.Params, ModuloDb.Modo.Valor) ?? 0L);

    private static NxClase CrearConsulta(Interprete it)
    {
        var c = it.ClaseNativa("Consulta", null, "Las consultas se crean con Modelo.donde(...), Modelo.consulta()...");
        ConsultaDef Q(object? s) => (ConsultaDef)((NxInstancia)s!).Nativo!;
        c.Nativo("donde", (it2, s, a) =>
        {
            var q = Q(s);
            var m = Meta(it2, q.Modelo);
            if (a[0] is NxDict filtro)
            {
                foreach (var (k, v) in filtro.Items)
                {
                    var col = Id(it2, it2.ATexto(k), "columna");
                    if (v == null) q.Condiciones.Add($"{col} IS NULL");
                    else { q.Condiciones.Add($"{col} = ?"); q.Params.Add(AColumna(it2, v, m.Def(col), col)); }
                }
                return s;
            }
            var cond = a.Str(0, "condicion");
            q.Condiciones.Add(cond);
            var ps = a.Get(1, "parametros");
            if (ps is NxLista l) q.Params.AddRange(l.Items);
            else if (ps is NxDict) throw it2.Error("ErrorTipo", "donde(): en el ORM usa marcadores «?» con una lista de parámetros.");
            else if (a.Tiene(1, "parametros")) q.Params.Add(ps);
            if (a.Count > 2) q.Params.AddRange(a.P.Skip(2));
            return s;
        });
        c.Nativo("ordenar", (it2, s, a) =>
        {
            var q = Q(s);
            var texto = a.Str(0, "columna").Trim();
            var partes = texto.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var dir = (a.StrOpt(1, "direccion") ?? (partes.Length > 1 ? partes[1] : "ASC")).ToUpperInvariant();
            if (dir is not ("ASC" or "DESC")) throw it2.Error("ErrorSeguridad", $"ordenar(): la dirección debe ser \"ASC\" o \"DESC\", no «{dir}».");
            var col = Id(it2, partes.Length > 0 ? partes[0] : "", "columna");
            q.Orden = q.Orden == null ? $"{col} {dir}" : q.Orden + $", {col} {dir}";
            return s;
        });
        c.Nativo("limite", (it2, s, a) => { Q(s).Limite = Math.Max(0, a.Int(0, "n")); return s; });
        c.Nativo("desplazar", (it2, s, a) => { Q(s).Desplazar = Math.Max(0, a.Int(0, "n")); return s; });
        c.Nativo("obtener", (it2, s, _) => Obtener(it2, Q(s)));
        c.Nativo("todos", (it2, s, _) => Obtener(it2, Q(s)));
        c.Nativo("primero", (it2, s, _) => Primero(it2, Q(s)));
        c.Nativo("contar", (it2, s, _) => Contar(it2, Q(s)));
        c.Nativo("existe", (it2, s, _) => Contar(it2, Q(s)) > 0);
        c.Nativo("sql", (it2, s, _) => Sql(it2, Q(s), "*"));
        c.Nativo("borrar", (it2, s, _) =>
        {
            var q = Q(s);
            var m = Meta(it2, q.Modelo);
            var where = q.Condiciones.Count > 0 ? " WHERE " + string.Join(" AND ", q.Condiciones.Select(x => "(" + x + ")")) : "";
            return Sql(it2, $"DELETE FROM {m.Tabla}{where}", q.Params, ModuloDb.Modo.Ejecutar);
        });
        c.Nativo("actualizar", (it2, s, a) =>
        {
            var q = Q(s);
            var m = Meta(it2, q.Modelo);
            var datos = a.Dict(0, "datos");
            var sets = new List<string>();
            var ps = new List<object?>();
            foreach (var (k, v) in datos.Items)
            {
                var col = Id(it2, it2.ATexto(k), "columna");
                sets.Add($"{col} = ?");
                ps.Add(AColumna(it2, v, m.Def(col), col));
            }
            if (sets.Count == 0) return 0L;
            ps.AddRange(q.Params);
            var where = q.Condiciones.Count > 0 ? " WHERE " + string.Join(" AND ", q.Condiciones.Select(x => "(" + x + ")")) : "";
            return Sql(it2, $"UPDATE {m.Tabla} SET {string.Join(", ", sets)}{where}", ps, ModuloDb.Modo.Ejecutar);
        });
        c.Nativo("__texto", (it2, s, _) => "<Consulta " + Sql(it2, Q(s), "*") + ">");
        return c;
    }
}
