// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SQLQuest.Services.Nexo;

/// <summary>Módulos sencillos de la biblioteca estándar: fs, json, csv, tiempo, mates, log, seguridad.</summary>
internal static class Stdlib
{
    private const int MaxArchivo = 10 * 1024 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false);

    // ───────────────────────── sandbox ─────────────────────────

    /// <summary>Resuelve una ruta relativa dentro de la carpeta de la misión, o lanza ErrorSeguridad.</summary>
    public static string RutaSegura(Interprete it, string rel)
    {
        if (string.IsNullOrWhiteSpace(it.RaizSandbox))
            throw it.Error("ErrorSeguridad", "No hay carpeta de trabajo configurada para esta misión: no se pueden usar archivos.");
        if (string.IsNullOrWhiteSpace(rel)) throw it.Error("ErrorValor", "La ruta está vacía.");
        var norm = rel.Replace('\\', '/');
        if (Path.IsPathRooted(rel) || norm.StartsWith('/') || norm.StartsWith('~') || (norm.Length > 1 && norm[1] == ':')
            || norm.Split('/').Any(p => p == ".."))
            throw it.Error("ErrorSeguridad", $"Ruta no permitida: «{rel}». Solo puedes usar rutas relativas dentro de la carpeta de la misión (sin «..» ni rutas absolutas).");
        var raiz = Path.GetFullPath(it.RaizSandbox!);
        var full = Path.GetFullPath(Path.Combine(raiz, norm));
        var raizSep = raiz.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (full != raiz.TrimEnd(Path.DirectorySeparatorChar) && !full.StartsWith(raizSep, StringComparison.Ordinal))
            throw it.Error("ErrorSeguridad", $"Ruta no permitida: «{rel}» sale de la carpeta de la misión.");
        // Un enlace simbólico dentro de la carpeta (p. ej. en un proyecto importado) apuntaría fuera aunque el
        // texto de la ruta sea correcto. Se mira cada tramo bajo la raíz; LinkTarget también ve enlaces rotos,
        // que al escribir crearían el destino fuera.
        var tramo = raiz.TrimEnd(Path.DirectorySeparatorChar);
        foreach (var parte in full[tramo.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            tramo = Path.Combine(tramo, parte);
            if (new FileInfo(tramo).LinkTarget is not null)
                throw it.Error("ErrorSeguridad", $"Ruta no permitida: «{rel}» pasa por un enlace simbólico.");
        }
        return full;
    }

    // ───────────────────────── fs ─────────────────────────

    /// <summary>Espacio total que puede ocupar la carpeta de una misión (los archivos sueltos ya tienen MaxArchivo).</summary>
    public const long CuotaCarpeta = 50L * 1024 * 1024;

    private static void ComprobarCuota(Interprete it, long crecimiento)
    {
        if (crecimiento <= 0) return;
        // contador por ejecución: no se recorre el disco en cada escritura
        long usado = it.Estado.TryGetValue("fs.usado", out var u) ? (long)u
            : Directory.EnumerateFiles(Path.GetFullPath(it.RaizSandbox!), "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
        if (usado + crecimiento > CuotaCarpeta)
            throw it.Error("ErrorArchivo", $"La carpeta de la misión superaría {CuotaCarpeta / (1024 * 1024)} MB. Borra archivos que no necesites.");
        it.Estado["fs.usado"] = usado + crecimiento;
    }

    public static NxModulo Fs(Interprete it)
    {
        var m = new NxModulo("fs");
        m.Fn("leer", (it2, _, a) =>
        {
            var p = RutaSegura(it2, a.Str(0, "ruta"));
            if (!File.Exists(p)) throw it2.Error("ErrorArchivo", $"El archivo «{a.Str(0, "ruta")}» no existe.");
            if (new FileInfo(p).Length > MaxArchivo) throw it2.Error("ErrorArchivo", "El archivo es demasiado grande.");
            return File.ReadAllText(p);
        });
        m.Fn("lineas", (it2, _, a) =>
        {
            var p = RutaSegura(it2, a.Str(0, "ruta"));
            if (!File.Exists(p)) throw it2.Error("ErrorArchivo", $"El archivo «{a.Str(0, "ruta")}» no existe.");
            if (new FileInfo(p).Length > MaxArchivo) throw it2.Error("ErrorArchivo", "El archivo es demasiado grande.");
            return new NxLista(File.ReadAllLines(p).Select(l => (object?)l));
        });
        m.Fn("escribir", (it2, _, a) =>
        {
            var p = RutaSegura(it2, a.Str(0, "ruta"));
            var txt = it2.ATexto(a.Any(1, "texto"));
            var bytes = Utf8.GetByteCount(txt);   // en disco ocupa bytes UTF-8, no caracteres (ñ, €, emojis…)
            if (bytes > MaxArchivo) throw it2.Error("ErrorArchivo", "El contenido es demasiado grande.");
            ComprobarCuota(it2, bytes - (File.Exists(p) ? new FileInfo(p).Length : 0));
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            File.WriteAllText(p, txt);
            return null;
        });
        m.Fn("agregar", (it2, _, a) =>
        {
            var p = RutaSegura(it2, a.Str(0, "ruta"));
            var txt = it2.ATexto(a.Any(1, "texto"));
            var bytes = Utf8.GetByteCount(txt);
            if ((File.Exists(p) ? new FileInfo(p).Length : 0) + bytes > MaxArchivo) throw it2.Error("ErrorArchivo", "El archivo es demasiado grande.");
            ComprobarCuota(it2, bytes);
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            File.AppendAllText(p, txt);
            return null;
        });
        m.Fn("existe", (it2, _, a) => { var p = RutaSegura(it2, a.Str(0, "ruta")); return File.Exists(p) || Directory.Exists(p); });
        m.Fn("listar", (it2, _, a) =>
        {
            var p = RutaSegura(it2, a.StrOpt(0, "carpeta", ".")!);
            if (!Directory.Exists(p)) throw it2.Error("ErrorArchivo", $"La carpeta «{a.StrOpt(0, "carpeta", ".")}» no existe.");
            var dirs = Directory.GetDirectories(p).Select(d => Path.GetFileName(d) + "/");
            var files = Directory.GetFiles(p).Select(Path.GetFileName);
            return new NxLista(dirs.Concat(files).OrderBy(x => x, StringComparer.Ordinal).Select(x => (object?)x));
        });
        m.Fn("borrar", (it2, _, a) =>
        {
            var p = RutaSegura(it2, a.Str(0, "ruta"));
            if (Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar) == Path.GetFullPath(it2.RaizSandbox!).TrimEnd(Path.DirectorySeparatorChar))
                throw it2.Error("ErrorSeguridad", "No se puede borrar la carpeta de la misión entera: indica un archivo o una subcarpeta.");
            long liberado;
            if (File.Exists(p)) { liberado = new FileInfo(p).Length; File.Delete(p); }
            else if (Directory.Exists(p))
            {
                liberado = Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
                Directory.Delete(p, true);
            }
            else return false;
            // lo borrado vuelve a la cuota (antes el contador solo subía: borrar y reescribir agotaba la cuota)
            if (it2.Estado.TryGetValue("fs.usado", out var u) && u is long usado)
                it2.Estado["fs.usado"] = Math.Max(0, usado - liberado);
            return true;
        });
        m.Fn("crear_carpeta", (it2, _, a) => { Directory.CreateDirectory(RutaSegura(it2, a.Str(0, "ruta"))); return null; });
        return m;
    }

    // ───────────────────────── json ─────────────────────────

    public static NxModulo Json(Interprete it)
    {
        var m = new NxModulo("json");
        m.Fn("codificar", (it2, _, a) =>
        {
            var ind = a.Get(1, "indentar");
            int sangria = ind is long l ? (int)l : ind is true ? 2 : 0;
            var sb = new StringBuilder();
            ACodigoJson(it2, a.Get(0, "valor"), sb, sangria, 0);
            return sb.ToString();
        });
        m.Fn("decodificar", (it2, _, a) => DesdeJson(it2, a.Str(0, "texto")));
        return m;
    }

    public static string AJson(Interprete it, object? v, int sangria = 0)
    {
        var sb = new StringBuilder();
        ACodigoJson(it, v, sb, sangria, 0);
        return sb.ToString();
    }

    private static void ACodigoJson(Interprete it, object? v, StringBuilder sb, int sangria, int nivel)
    {
        if (nivel > 64) throw it.Error("ErrorValor", "json.codificar(): estructura demasiado profunda (¿referencia circular?).");
        void Nueva(int n) { if (sangria > 0) sb.Append('\n').Append(' ', sangria * n); }
        switch (v)
        {
            case null: sb.Append("null"); return;
            case bool b: sb.Append(b ? "true" : "false"); return;
            case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); return;
            case double d:
                sb.Append(double.IsFinite(d) ? Ops.FormatoReal(d) : "null"); return;
            case string s: sb.Append(JsonSerializer.Serialize(s, OpcionesJson)); return;
            case NxRango r: v = new NxLista(it.IterarNativo(r)); break;
        }
        switch (v)
        {
            case NxLista lista:
                {
                    if (lista.Items.Count == 0) { sb.Append("[]"); return; }
                    sb.Append('[');
                    for (int i = 0; i < lista.Items.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        Nueva(nivel + 1);
                        ACodigoJson(it, lista.Items[i], sb, sangria, nivel + 1);
                    }
                    Nueva(nivel);
                    sb.Append(']');
                    return;
                }
            case NxDict d:
                EscribirObjeto(it, d.Items.Select(kv => new KeyValuePair<string, object?>(it.ATexto(kv.Key), kv.Value)).ToList(), sb, sangria, nivel);
                return;
            case NxInstancia inst:
                {
                    var adict = inst.Clase.BuscarMetodo("a_dict");
                    if (adict != null && inst.Clase.BuscarMetodo("a_dict")!.Fn is NxFuncion)
                    {
                        ACodigoJson(it, it.Llamar(adict.Fn, new List<object?>(), null, inst), sb, sangria, nivel);
                        return;
                    }
                    var campos = inst.Campos
                        .Where(kv => !(inst.Clase.TodosCampos.TryGetValue(kv.Key, out var ci) && ci.Privado))
                        .Where(kv => kv.Value is not (NxFuncion or NxNativa or NxLigado))
                        .ToList();
                    EscribirObjeto(it, campos, sb, sangria, nivel);
                    return;
                }
        }
        throw it.Error("ErrorTipo", $"json.codificar(): no se puede convertir un valor de tipo {Interprete.TipoDe(v)} a JSON.");

        void EscribirObjeto(Interprete it3, List<KeyValuePair<string, object?>> pares, StringBuilder sb2, int sang, int niv)
        {
            if (pares.Count == 0) { sb2.Append("{}"); return; }
            sb2.Append('{');
            for (int i = 0; i < pares.Count; i++)
            {
                if (i > 0) sb2.Append(',');
                Nueva(niv + 1);
                sb2.Append(JsonSerializer.Serialize(pares[i].Key, OpcionesJson)).Append(sang > 0 ? ": " : ":");
                ACodigoJson(it3, pares[i].Value, sb2, sang, niv + 1);
            }
            Nueva(niv);
            sb2.Append('}');
        }
    }

    private static readonly JsonSerializerOptions OpcionesJson = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static object? DesdeJson(Interprete it, string texto)
    {
        try
        {
            using var doc = JsonDocument.Parse(texto, new JsonDocumentOptions { MaxDepth = 64, AllowTrailingCommas = true });
            return DesdeElemento(doc.RootElement);
        }
        catch (JsonException e)
        {
            throw it.Error("ErrorValor", "JSON inválido: " + e.Message.Split(" Path:")[0]);
        }
    }

    public static object? DesdeElemento(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.String => e.GetString(),
        JsonValueKind.Number => e.TryGetInt64(out var l) ? (object)l : e.GetDouble(),
        JsonValueKind.Array => new NxLista(e.EnumerateArray().Select(DesdeElemento)),
        JsonValueKind.Object => NxDict.De(e.EnumerateObject().Select(p => new KeyValuePair<string, object?>(p.Name, DesdeElemento(p.Value)))),
        _ => null,
    };

    // ───────────────────────── csv ─────────────────────────

    public static NxModulo Csv(Interprete it)
    {
        var m = new NxModulo("csv");
        m.Fn("leer", (it2, _, a) =>
        {
            var p = RutaSegura(it2, a.Str(0, "ruta"));
            if (!File.Exists(p)) throw it2.Error("ErrorArchivo", $"El archivo «{a.Str(0, "ruta")}» no existe.");
            return FilasCsv(it2, File.ReadAllText(p), a);
        });
        m.Fn("desde_texto", (it2, _, a) => FilasCsv(it2, a.Str(0, "texto"), a));
        m.Fn("escribir", (it2, _, a) =>
        {
            var p = RutaSegura(it2, a.Str(0, "ruta"));
            var filas = a.Lista(1, "filas");
            char sep = (a.StrOpt(2, "separador", ",") ?? ",")[0];
            var sb = new StringBuilder();
            List<object>? cab = null;
            foreach (var f in filas.Items)
            {
                if (f is NxDict d)
                {
                    if (cab == null)
                    {
                        cab = d.Items.Keys.ToList();
                        sb.AppendLine(string.Join(sep, cab.Select(k => CampoCsv(it2.ATexto(k), sep))));
                    }
                    sb.AppendLine(string.Join(sep, cab.Select(k => CampoCsv(d.Items.TryGetValue(k, out var v) && v != null ? it2.ATexto(v) : "", sep))));
                }
                else if (f is NxLista l)
                    sb.AppendLine(string.Join(sep, l.Items.Select(v => CampoCsv(v == null ? "" : it2.ATexto(v), sep))));
                else throw it2.Error("ErrorTipo", "csv.escribir(): cada fila debe ser un dict o una list.");
                if (sb.Length > MaxArchivo) throw it2.Error("ErrorArchivo", "csv.escribir(): el contenido es demasiado grande.");
            }
            // mismos límites que fs.escribir (antes, csv.escribir no tenía ni tope de tamaño ni cuota)
            var contenido = sb.ToString();
            var bytes = Utf8.GetByteCount(contenido);
            if (bytes > MaxArchivo) throw it2.Error("ErrorArchivo", "csv.escribir(): el contenido es demasiado grande.");
            ComprobarCuota(it2, bytes - (File.Exists(p) ? new FileInfo(p).Length : 0));
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            File.WriteAllText(p, contenido);
            return (long)filas.Items.Count;
        });
        return m;
    }

    private static string CampoCsv(string s, char sep) =>
        s.IndexOfAny(new[] { sep, '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    private static NxLista FilasCsv(Interprete it, string texto, Args a)
    {
        char sep = (a.K != null && a.K.TryGetValue("separador", out var s) && s is string ss && ss.Length > 0) ? ss[0] : ',';
        bool convertir = a.K != null && a.K.TryGetValue("convertir", out var c) && Ops.Verdad(c);
        var filas = ParsearCsv(texto, sep);
        var res = new NxLista();
        if (filas.Count == 0) return res;
        var cab = filas[0].Select(h => h.Trim()).ToList();
        for (int i = 1; i < filas.Count; i++)
        {
            var f = filas[i];
            if (f.Count == 1 && f[0].Length == 0) continue;
            var d = new NxDict();
            for (int j = 0; j < cab.Count; j++)
            {
                var v = j < f.Count ? f[j] : "";
                d.Items[cab[j]] = convertir ? Convertir(v) : v;
            }
            res.Items.Add(d);
        }
        return res;
    }

    private static object? Convertir(string v)
    {
        if (v.Length == 0) return null;
        if (long.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var l)) return l;
        if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
        if (v == "true") return true;
        if (v == "false") return false;
        return v;
    }

    public static List<List<string>> ParsearCsv(string texto, char sep)
    {
        var filas = new List<List<string>>();
        var fila = new List<string>();
        var campo = new StringBuilder();
        bool comillas = false;
        for (int i = 0; i < texto.Length; i++)
        {
            char ch = texto[i];
            if (comillas)
            {
                if (ch == '"')
                {
                    if (i + 1 < texto.Length && texto[i + 1] == '"') { campo.Append('"'); i++; }
                    else comillas = false;
                }
                else campo.Append(ch);
                continue;
            }
            if (ch == '"' && campo.Length == 0) comillas = true;
            else if (ch == sep) { fila.Add(campo.ToString()); campo.Clear(); }
            else if (ch == '\r') { }
            else if (ch == '\n') { fila.Add(campo.ToString()); campo.Clear(); filas.Add(fila); fila = new List<string>(); }
            else campo.Append(ch);
        }
        if (campo.Length > 0 || fila.Count > 0) { fila.Add(campo.ToString()); filas.Add(fila); }
        return filas;
    }

    // ───────────────────────── tiempo ─────────────────────────

    public static NxModulo Tiempo(Interprete it)
    {
        var m = new NxModulo("tiempo");
        m.Fn("ahora", (_, _, _) => DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
        m.Fn("hoy", (_, _, _) => DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        m.Fn("marca", (_, _, _) => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        m.Fn("dormir", (_, _, a) =>
        {
            var ms = a.IntOpt(0, "ms", 0);
            if (ms > 0) Thread.Sleep((int)Math.Min(ms, 50));
            return null;
        });
        m.Fn("formatear", (it2, _, a) =>
        {
            var ms = a.Int(0, "marca");
            var fmt = a.StrOpt(1, "formato", "yyyy-MM-dd HH:mm:ss")!;
            try { return DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime().ToString(fmt, CultureInfo.InvariantCulture); }
            catch (Exception e) { throw it2.Error("ErrorValor", "tiempo.formatear(): " + e.Message); }
        });
        return m;
    }

    // ───────────────────────── mates ─────────────────────────

    public static NxModulo Mates(Interprete it)
    {
        var m = new NxModulo("mates");
        m.Miembros["PI"] = Math.PI;
        m.Miembros["E"] = Math.E;
        m.Fn("redondear", (it2, _, a) => Builtins.Redondear(it2, a));
        m.Fn("abs", (it2, _, a) => a.Any(0, "x") is long l ? Math.Abs(l) : (object)Math.Abs(a.Num(0, "x")));
        m.Fn("max", (it2, _, a) => it2.Llamar(it2.Globales.Buscar("max")!.Valor, a.P, null));
        m.Fn("min", (it2, _, a) => it2.Llamar(it2.Globales.Buscar("min")!.Valor, a.P, null));
        m.Fn("raiz", (it2, _, a) =>
        {
            var x = a.Num(0, "x");
            if (x < 0) throw it2.Error("ErrorValor", "mates.raiz(): no existe la raíz real de un número negativo.");
            return Math.Sqrt(x);
        });
        m.Fn("potencia", (it2, _, a) => Ops.Binaria(it2, TT.Potencia, a.Any(0, "base"), a.Any(1, "exponente")));
        m.Fn("piso", (_, _, a) => (long)Math.Floor(a.Num(0, "x")));
        m.Fn("techo", (_, _, a) => (long)Math.Ceiling(a.Num(0, "x")));
        m.Fn("entera", (it2, _, a) => Ops.Binaria(it2, TT.KwDiv, a.Any(0, "a"), a.Any(1, "b")));
        m.Fn("aleatorio", (it2, _, a) =>
        {
            if (a.Count == 0) return it2.Azar.NextDouble();
            long lo = a.Int(0, "minimo"), hi = a.Int(1, "maximo");
            if (hi < lo) throw it2.Error("ErrorValor", "mates.aleatorio(a, b): b debe ser mayor o igual que a.");
            return it2.Azar.NextInt64(lo, hi + 1);
        });
        m.Fn("elegir", (it2, _, a) =>
        {
            var l = a.Lista(0, "lista");
            if (l.Items.Count == 0) throw it2.Error("ErrorValor", "mates.elegir(): la lista está vacía.");
            return l.Items[it2.Azar.Next(l.Items.Count)];
        });
        return m;
    }

    // ───────────────────────── log ─────────────────────────

    public static NxModulo Log(Interprete it)
    {
        var m = new NxModulo("log");
        void Nivel(string n, string pref) => m.Fn(n, (it2, _, a) =>
        {
            it2.Escribir($"[{pref}] {string.Join(" ", a.P.Select(it2.ATexto))}\n");
            return null;
        });
        Nivel("info", "INFO");
        Nivel("aviso", "AVISO");
        Nivel("error", "ERROR");
        Nivel("depurar", "DEPURAR");
        return m;
    }

    // ───────────────────────── entorno (.env) ─────────────────────────

    /// <summary>Lee un archivo .env (CLAVE=valor, # comentarios, comillas opcionales).</summary>
    public static Dictionary<string, string> LeerEnv(string texto)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var crudo in texto.Replace("\r", "").Split('\n'))
        {
            var l = crudo.Trim();
            if (l.Length == 0 || l.StartsWith('#')) continue;
            if (l.StartsWith("export ")) l = l[7..].TrimStart();
            var i = l.IndexOf('=');
            if (i <= 0) continue;
            var k = l[..i].Trim();
            var v = l[(i + 1)..].Trim();
            if (v.Length >= 2 && (v[0] == '"' && v[^1] == '"' || v[0] == '\'' && v[^1] == '\'')) v = v[1..^1];
            else { var c = v.IndexOf(" #", StringComparison.Ordinal); if (c >= 0) v = v[..c].TrimEnd(); }
            d[k] = v;
        }
        return d;
    }

    /// <summary>
    /// Módulo «entorno»: configuración y secretos desde el archivo .env del proyecto
    /// (la forma profesional de no escribir contraseñas en el código).
    /// </summary>
    public static NxModulo Entorno(Interprete it)
    {
        var m = new NxModulo("entorno");
        Dictionary<string, string>? cache = null;
        Dictionary<string, string> Vars(Interprete i2)
        {
            if (cache is not null) return cache;
            var ruta = RutaSegura(i2, ".env");
            cache = File.Exists(ruta) ? LeerEnv(File.ReadAllText(ruta)) : new Dictionary<string, string>();
            return cache;
        }
        m.Fn("cargar", (it2, _, a) =>
        {
            var rel = a.Count > 0 ? a.Str(0, "ruta") : ".env";
            var p = RutaSegura(it2, rel);
            if (!File.Exists(p)) throw it2.Error("ErrorArchivo", $"No existe «{rel}». Copia .env.ejemplo a .env y rellena los valores.");
            cache = LeerEnv(File.ReadAllText(p));
            return (long)cache.Count;
        });
        m.Fn("obtener", (it2, _, a) =>
        {
            var k = a.Str(0, "clave");
            return Vars(it2).TryGetValue(k, out var v) ? v : a.Count > 1 ? a.P[1] : null;
        });
        m.Fn("requerir", (it2, _, a) =>
        {
            var k = a.Str(0, "clave");
            if (Vars(it2).TryGetValue(k, out var v) && v.Length > 0) return v;
            throw it2.Error("ErrorValor", $"Falta la variable «{k}» en el archivo .env (mira .env.ejemplo para ver qué variables necesita el proyecto).");
        });
        m.Fn("tiene", (it2, _, a) => Vars(it2).ContainsKey(a.Str(0, "clave")));
        m.Fn("claves", (it2, _, _) => new NxLista(Vars(it2).Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => (object?)k)));
        m.Fn("ocultar", (it2, _, a) =>
        {
            // para registrar una URL o un secreto sin filtrarlo: postgres://usuario:****@host/base
            var t = a.Str(0, "texto");
            var conUrl = System.Text.RegularExpressions.Regex.Replace(t, @"(://[^:/@\s]+:)[^@\s]+@", "$1****@");
            return conUrl != t ? conUrl : t.Length <= 4 ? "****" : t[..2] + new string('*', Math.Min(8, t.Length - 2));
        });
        return m;
    }

    // ───────────────────────── seguridad ─────────────────────────

    public static NxModulo Seguridad(Interprete it)
    {
        var m = new NxModulo("seguridad");
        const int Iter = 10_000;
        m.Fn("hash", (_, _, a) =>
        {
            var pwd = a.Str(0, "clave");
            var sal = RandomNumberGenerator.GetBytes(16);
            var h = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pwd), sal, Iter, HashAlgorithmName.SHA256, 32);
            return $"pbkdf2_sha256${Iter}${Convert.ToBase64String(sal)}${Convert.ToBase64String(h)}";
        });
        m.Fn("verificar", (_, _, a) =>
        {
            var pwd = a.Str(0, "clave");
            var partes = a.Str(1, "hash").Split('$');
            if (partes.Length != 4 || partes[0] != "pbkdf2_sha256" || !int.TryParse(partes[1], out var iter)) return false;
            try
            {
                var sal = Convert.FromBase64String(partes[2]);
                var esperado = Convert.FromBase64String(partes[3]);
                var h = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pwd), sal, Math.Clamp(iter, 1, 200_000), HashAlgorithmName.SHA256, esperado.Length);
                return CryptographicOperations.FixedTimeEquals(h, esperado);
            }
            catch (FormatException) { return false; }
        });
        m.Fn("sha256", (_, _, a) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(a.Str(0, "texto")))).ToLowerInvariant());
        m.Fn("token", (_, _, a) => Convert.ToHexString(RandomNumberGenerator.GetBytes((int)Math.Clamp(a.IntOpt(0, "bytes", 16), 4, 64))).ToLowerInvariant());
        m.Fn("escapar_html", (it2, _, a) => System.Net.WebUtility.HtmlEncode(it2.ATexto(a.Any(0, "texto"))));
        m.Fn("es_entero", (_, _, a) => a[0] is long || (a[0] is string s && long.TryParse(s.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)));
        m.Fn("es_email", (_, _, a) => a[0] is string s && System.Text.RegularExpressions.Regex.IsMatch(s, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"));
        m.Fn("lista_blanca", (it2, _, a) =>
        {
            var v = a.Get(0, "valor");
            var permitidos = a.Lista(1, "permitidos");
            if (permitidos.Items.Any(p => Ops.Iguales(p, v))) return v;
            if (a.Tiene(2, "defecto")) return a.Get(2, "defecto");
            throw it2.Error("ErrorSeguridad", $"Valor no permitido: {it2.Repr(v, 1)}. Permitidos: {it2.Repr(permitidos)}.");
        });
        return m;
    }
}
