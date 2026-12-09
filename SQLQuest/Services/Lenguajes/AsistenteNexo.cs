// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Media;
using SQLQuest.Controls.Editor;
using SQLQuest.Services.Nexo;

namespace SQLQuest.Services.Lenguajes;

/// <summary>
/// Linter, autocompletado y colores por TIPO para Nexo: cada variable se pinta según lo que guarda
/// (int, float, str, bool, list, dict, función, clase, instancia, módulo…), como el resaltado semántico de VS Code.
/// </summary>
public sealed class AsistenteNexo : IAsistenteCodigo
{
    // colores por tipo
    private static readonly Dictionary<string, Color> ColorTipo = new()
    {
        ["int"] = Color.Parse("#B5CEA8"),
        ["float"] = Color.Parse("#7EE0C3"),
        ["num"] = Color.Parse("#B5CEA8"),
        ["str"] = Color.Parse("#E9A06F"),
        ["bool"] = Color.Parse("#6CB6FF"),
        ["null"] = Color.Parse("#8B949E"),
        ["list"] = Color.Parse("#D4A5F5"),
        ["dict"] = Color.Parse("#F7C873"),
        ["fn"] = Color.Parse("#DCDCAA"),
        ["clase"] = Color.Parse("#4EC9B0"),
        ["instancia"] = Color.Parse("#4FC1FF"),
        ["módulo"] = Color.Parse("#C586C0"),
        ["error"] = Color.Parse("#F48771"),
        ["any"] = Color.Parse("#9CDCFE"),
        ["rango"] = Color.Parse("#D4A5F5"),
    };

    // colores del código que va dentro de las {expresiones} de una f-string (los mismos que Nexo.xshd)
    private static readonly Color ColorClave = Color.Parse("#C084FC");
    private static readonly Color ColorLiteral = Color.Parse("#FBBF24");
    private static readonly Color ColorNumero = Color.Parse("#FDBA74");
    private static readonly Color ColorCodigo = Color.Parse("#D4D4D4");

    private static readonly HashSet<string> Tipos = new() { "int", "float", "str", "bool", "null", "list", "dict", "fn", "any", "num", "void" };

    private sealed record Simbolo(string Nombre, string Tipo, string Clase, bool Constante, int Declarado, string Detalle);

    private enum K { Id, Num, Str, Sym, Kw }
    /// <param name="Dentro">Posición de la f-string cuya {expresión} contiene el token (-1 si está fuera de textos).</param>
    private sealed record T(K Tipo, int Ini, int Len, string Texto, int Dentro = -1)
    {
        public int Fin() => Ini + Len;
        public bool Es(string s) => Texto == s && Tipo is K.Sym or K.Kw;
        public bool EnFString => Dentro >= 0;
    }

    private readonly Func<HashSet<string>?> _permitidos;
    private readonly string _archivo;

    /// <summary>Archivos del proyecto (ruta relativa → código) para resolver los «use app.x.Y» como hace el intérprete.</summary>
    private readonly Func<IReadOnlyDictionary<string, string>?> _proyecto;

    public AsistenteNexo(Func<HashSet<string>?> permitidos, string archivo = "main.nx", Func<IReadOnlyDictionary<string, string>?>? proyecto = null)
    {
        _proyecto = proyecto ?? (() => null);
        _permitidos = permitidos;
        _archivo = archivo;
    }

    // =====================================================================
    //  Introspección de la biblioteca (globales y miembros de módulos)
    // =====================================================================

    private static HashSet<string>? _globales;
    private static readonly Dictionary<string, Dictionary<string, string>> _miembros = new();
    private static Interprete? _it;

    private static Interprete Inter()
    {
        if (_it is not null) return _it;
        var dir = Path.Combine(Path.GetTempPath(), "sqlquest_nexo_intro");
        Directory.CreateDirectory(dir);
        _it = new Interprete(new NexoHost { RaizSandbox = dir }, dir);
        return _it;
    }

    public static HashSet<string> Globales()
    {
        if (_globales is not null) return _globales;
        try { _globales = new HashSet<string>(Inter().Globales.NombresLocales); }
        catch { _globales = new HashSet<string> { "print", "len", "str", "int", "float", "range", "input", "type" }; }
        foreach (var t in Tipos) _globales.Add(t);
        _globales.Add("self");
        _globales.Add("super");
        return _globales;
    }

    /// <summary>Miembros de un módulo estándar con su clase de símbolo (fn, clase, valor).</summary>
    public static Dictionary<string, string> Miembros(string modulo)
    {
        if (_miembros.TryGetValue(modulo, out var m)) return m;
        m = new Dictionary<string, string>();
        try
        {
            if (Parser.ModulosEstandar.Contains(modulo))
                foreach (var (k, v) in Inter().ModuloStd(modulo).Miembros)
                    m[k] = v switch { NxNativa or NxFuncion => "fn", NxClase => "clase", NxModulo => "módulo", _ => "valor" };
        }
        catch { /* módulo que necesita conexión, etc. */ }
        _miembros[modulo] = m;
        return m;
    }

    // =====================================================================
    //  Escáner (sin comentarios; las {expresiones} de las f-strings se escanean como código)
    // =====================================================================

    private static readonly HashSet<string> Reservadas = new(Lexer.PalabrasReservadas);

    private static List<T> Escanear(string s)
    {
        var r = new List<T>();
        EscanearEn(s, 0, s.Length, -1, r);
        return r;
    }

    /// <summary>
    /// Tokens de s[desde, hasta). Las {expresiones} de una f-string (f"…" o F"…", como en el Lexer) se escanean otra vez
    /// como código con <paramref name="dentro"/> = posición de la f-string: así reciben colores por tipo, ayudas y
    /// autocompletado igual que el resto del programa.
    /// </summary>
    private static void EscanearEn(string s, int desde, int hasta, int dentro, List<T> r)
    {
        var i = desde;
        while (i < hasta)
        {
            var c = s[i];
            var sig = i + 1 < hasta ? s[i + 1] : '\0';
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (c == '#' || c == '/' && sig == '/') { while (i < hasta && s[i] != '\n') i++; continue; }
            if (c == '/' && sig == '*') { var f = s.IndexOf("*/", i + 2, hasta - (i + 2), StringComparison.Ordinal); i = f < 0 ? hasta : f + 2; continue; }
            var esF = (c == 'f' || c == 'F') && (sig == '"' || sig == '\'');
            if (c is '"' or '\'' || esF)
            {
                var ini = i;
                if (esF) i++;
                var q = s[i];
                var triple = i + 2 < hasta && s[i + 1] == q && s[i + 2] == q;
                var cierre = triple ? new string(q, 3) : q.ToString();
                var j = i + cierre.Length;
                var llaves = 0;
                while (j < hasta && (llaves > 0 || !s.AsSpan(j, hasta - j).StartsWith(cierre)))
                {
                    if (s[j] == '\\') j++;
                    else if (esF && llaves == 0 && s[j] == '{' && j + 1 < hasta && s[j + 1] == '{') j++; // {{ es una llave escrita
                    else if (esF && s[j] == '{') llaves++;
                    else if (esF && s[j] == '}' && llaves > 0) llaves--;
                    else if (esF && llaves > 0 && s[j] is '"' or '\'')
                    {
                        // texto entre comillas dentro de la expresión: f"{c.valor("SELECT …")}"
                        var fin2 = s.IndexOf(s[j], j + 1, hasta - (j + 1));
                        j = fin2 < 0 ? hasta : fin2;
                    }
                    if (j < hasta && !triple && s[j] == '\n') break;
                    j++;
                }
                j = Math.Min(j, hasta);
                var fin = Math.Min(hasta, j + cierre.Length);
                r.Add(new T(K.Str, ini, fin - ini, s[ini..fin], dentro));
                if (esF)
                {
                    // {expresiones}: hasta su «}» (contando paréntesis, corchetes y llaves, como Parser.FCadena);
                    // lo que sigue a un «:» de su nivel es el formato ({saldo:.2f})
                    for (var k = i + cierre.Length; k < j; k++)
                    {
                        if (s[k] == '\\') { k++; continue; }
                        if (s[k] != '{') continue;
                        if (k + 1 < j && s[k + 1] == '{') { k++; continue; }
                        int prof = 0, e = k + 1, dosPuntos = -1;
                        for (; e < j; e++)
                        {
                            var ch = s[e];
                            if (ch is '"' or '\'') { var c2 = s.IndexOf(ch, e + 1, j - (e + 1)); e = c2 < 0 ? j - 1 : c2; continue; }
                            if (ch is '(' or '[' or '{') prof++;
                            else if (ch is ')' or ']') prof--;
                            else if (ch == '}') { if (prof == 0) break; prof--; }
                            else if (ch == ':' && prof == 0 && dosPuntos < 0) dosPuntos = e;
                        }
                        EscanearEn(s, k + 1, dosPuntos >= 0 ? dosPuntos : Math.Min(e, j), ini, r);
                        k = e;
                    }
                }
                i = fin;
                continue;
            }
            if (char.IsDigit(c))
            {
                var j = i; while (j < hasta && (char.IsLetterOrDigit(s[j]) || s[j] == '_' || s[j] == '.' && j + 1 < hasta && char.IsDigit(s[j + 1]))) j++;
                r.Add(new T(K.Num, i, j - i, s[i..j], dentro)); i = j; continue;
            }
            if (char.IsLetter(c) || c == '_')
            {
                var j = i; while (j < hasta && (char.IsLetterOrDigit(s[j]) || s[j] == '_')) j++;
                var w = s[i..j];
                r.Add(new T(Reservadas.Contains(w) ? K.Kw : K.Id, i, j - i, w, dentro)); i = j; continue;
            }
            // símbolos de 3 y 2 caracteres relevantes
            var tres = i + 2 < hasta ? s.Substring(i, 3) : "";
            if (tres is "..." or "..=" or "??=")
            { r.Add(new T(K.Sym, i, 3, tres, dentro)); i += 3; continue; }
            var dos = i + 1 < hasta ? s.Substring(i, 2) : "";
            if (dos is "->" or "=>" or "==" or "!=" or "<=" or ">=" or "+=" or "-=" or "*=" or "/=" or "%=" or "?." or "??" or ".." or "**" or "&&" or "||")
            { r.Add(new T(K.Sym, i, 2, dos, dentro)); i += 2; continue; }
            r.Add(new T(K.Sym, i, 1, c.ToString(), dentro)); i++;
        }
    }

    // =====================================================================
    //  Tabla de símbolos con tipos inferidos
    // =====================================================================

    private sealed class Analisis
    {
        public readonly Dictionary<string, Simbolo> Simbolos = new();
        public readonly Dictionary<string, string> Retornos = new();
        public readonly HashSet<string> Modulos = new();
        public readonly List<(T Tok, string Mensaje)> Errores = new();
        public readonly HashSet<int> Declaraciones = new(); // posiciones de tokens que declaran
        /// <summary>Funciones y métodos del propio código con su firma y su comentario de documentación ("f" o "Clase.metodo").</summary>
        public readonly Dictionary<string, DocNexo> Docs = new();
        /// <summary>alias → módulo real (use app.util as u).</summary>
        public readonly Dictionary<string, string> ModuloReal = new();
        /// <summary>Tramos [inicio, fin) del texto que pertenecen a cada clase.</summary>
        public readonly List<(int Ini, int Fin, string Clase)> Clases = new();
        public List<int> Lineas = new() { 0 };
        /// <summary>Tramos de las sentencias use (sus nombres no son usos de variables).</summary>
        public readonly List<(int Ini, int Fin)> Usos = new();
        /// <summary>Clase → clase padre (extends).</summary>
        public readonly Dictionary<string, string> Padres = new();
        /// <summary>Problemas de importación (archivo inexistente, nombre que el módulo no define).</summary>
        public readonly List<(T Tok, string Mensaje)> ErroresImport = new();
        public bool EnUse(int pos) => Usos.Any(u => pos >= u.Ini && pos <= u.Fin);

        /// <summary>
        /// Nombres con ámbito propio: parámetros de las fn anónimas, variables de las comprensiones y de los bucles for.
        /// Valen en [Ini, Fin] y tapan a la variable global del mismo nombre (fn(c) => c["saldo"] no es la conexión «c»).
        /// </summary>
        private readonly Dictionary<string, List<(int Ini, int Fin, string Nombre, string Tipo, int Declarado, string Detalle)>> _locales = new();

        public void AgregarLocal(int ini, int fin, string nombre, string tipo, int declarado, string detalle)
        {
            if (!_locales.TryGetValue(nombre, out var l)) _locales[nombre] = l = new();
            l.Add((ini, fin, nombre, tipo, declarado, detalle));
        }

        /// <summary>El nombre local más interior visible en <paramref name="pos"/>, o null.</summary>
        public (int Ini, int Fin, string Nombre, string Tipo, int Declarado, string Detalle)? Local(string nombre, int pos)
        {
            if (!_locales.TryGetValue(nombre, out var lista)) return null;
            (int, int, string, string, int, string)? mejor = null;
            foreach (var l in lista)
                if (pos >= l.Ini && pos <= l.Fin && (mejor is null || l.Ini >= mejor.Value.Item1)) mejor = l;
            return mejor;
        }

        public string? ClaseEn(int pos) => Clases.Where(c => pos >= c.Ini && pos < c.Fin).Select(c => c.Clase).LastOrDefault();
        public int Linea(int pos) { var l = Lineas.BinarySearch(pos); return (l >= 0 ? l : ~l - 1) + 1; }
    }

    /// <summary>Firmas, comentarios /// o // encima de cada fn y clase, y en qué clase cae cada método.</summary>
    private static void DocumentarUsuario(string texto, List<T> t, Analisis a)
    {
        for (var i = 0; i < texto.Length; i++) if (texto[i] == '\n') a.Lineas.Add(i + 1);
        string Comentario(int pos)
        {
            // líneas de comentario justo encima de la declaración
            var l = a.Linea(pos) - 1; // índice 0 de la línea
            var trozos = new List<string>();
            for (var k = l - 1; k >= 0; k--)
            {
                var ini = a.Lineas[k]; var fin = k + 1 < a.Lineas.Count ? a.Lineas[k + 1] - 1 : texto.Length;
                var linea = texto[ini..Math.Max(ini, fin)].Trim();
                if (linea.StartsWith("//") || linea.StartsWith('#')) trozos.Insert(0, linea.TrimStart('/', '#', ' '));
                else break;
            }
            return string.Join(" ", trozos);
        }
        var pila = new Stack<string?>();
        string? pendiente = null;
        for (var i = 0; i < t.Count; i++)
        {
            var x = t[i];
            if (x.EnFString) continue; // las {expresiones} de las f-strings no declaran clases ni métodos
            if (x.Tipo == K.Kw && x.Texto is "class" or "interface" && i + 1 < t.Count && t[i + 1].Tipo == K.Id)
            {
                pendiente = t[i + 1].Texto;
                var fin = i + 2; while (fin < t.Count && t[fin].Texto != "{") fin++;
                for (var e = i + 2; e + 1 < fin; e++) if (t[e].Texto == "extends" && t[e + 1].Tipo == K.Id) a.Padres[pendiente] = t[e + 1].Texto;
                var firma = string.Join(" ", t.Skip(i).Take(fin - i).Select(z => z.Texto));
                var com = Comentario(x.Ini);
                a.Docs[pendiente] = new DocNexo(firma, com.Length > 0 ? com : (x.Texto == "class" ? "Clase definida en este programa." : "Interfaz definida en este programa."));
            }
            else if (x.Tipo == K.Id && pila.Count > 0 && pila.Peek() is { } claseCampo && i + 1 < t.Count && t[i + 1].Texto is "=" or ":" &&
                     (i == 0 || t[i - 1].Texto is "{" or ";" or "}" or "pub" or "priv" or "static"))
            {
                // campo de la clase declarado en su cuerpo
                a.Declaraciones.Add(x.Ini);
                a.Docs.TryAdd(claseCampo + "." + x.Texto, new DocNexo($"{claseCampo}.{x.Texto}", $"Campo de la clase {claseCampo}."));
            }
            else if (x.Texto == "self" && x.Tipo is K.Id or K.Kw && i + 3 < t.Count && t[i + 1].Texto == "." && t[i + 2].Tipo == K.Id && t[i + 3].Texto == "=" &&
                     pila.FirstOrDefault(z => z is not null) is { } claseSelf)
            {
                // self.campo = … dentro de un método: campo de la clase (para el autocompletado y la ayuda de «self.»)
                a.Docs.TryAdd(claseSelf + "." + t[i + 2].Texto, new DocNexo($"{claseSelf}.{t[i + 2].Texto}", $"Campo de la clase {claseSelf} (se asigna con self.{t[i + 2].Texto} = …)."));
            }
            else if (x.Texto == "{")
            {
                pila.Push(pendiente);
                if (pendiente is not null) a.Clases.Add((x.Ini, int.MaxValue, pendiente));
                pendiente = null;
            }
            else if (x.Texto == "}" && pila.Count > 0)
            {
                var c = pila.Pop();
                if (c is not null)
                {
                    var idx = a.Clases.FindLastIndex(z => z.Clase == c && z.Fin == int.MaxValue);
                    if (idx >= 0) a.Clases[idx] = (a.Clases[idx].Ini, x.Ini, c);
                }
            }
            else if (x.Tipo == K.Kw && x.Texto == "fn" && i + 1 < t.Count && t[i + 1].Tipo == K.Id)
            {
                var nombre = t[i + 1].Texto;
                var clase = pila.Count > 0 ? pila.FirstOrDefault(z => z is not null) : null;
                var j = i + 2; var prof = 0;
                for (; j < t.Count; j++)
                {
                    if (t[j].Texto == "(") prof++;
                    else if (t[j].Texto == ")" && --prof == 0) break;
                }
                var finFirma = j + 1;
                if (finFirma + 1 < t.Count && t[finFirma].Texto == "->") finFirma += 2;
                var ini = x.Ini; var finTxt = finFirma - 1 < t.Count ? t[Math.Min(finFirma - 1, t.Count - 1)].Fin() : texto.Length;
                var firma = System.Text.RegularExpressions.Regex.Replace(texto[ini..Math.Min(finTxt, texto.Length)], "\\s+", " ");
                if (clase is not null) firma = clase + "." + firma[3..];
                var com = Comentario(x.Ini);
                var doc = new DocNexo(firma, com.Length > 0 ? com : clase is null ? "Función definida en este programa (escribe un comentario // encima para documentarla)." : $"Método de la clase {clase}.");
                a.Docs[clase is null ? nombre : clase + "." + nombre] = doc;
                if (clase is not null && finFirma - 1 < t.Count && t[finFirma - 2].Texto == "->") a.Retornos[clase + "." + nombre] = t[finFirma - 1].Texto;
            }
        }
    }

    /// <summary>Resuelve un «use» del proyecto: (ruta del archivo, análisis del archivo, nombre buscado dentro o null si es el módulo entero).</summary>
    private delegate (string Ruta, Analisis? Mod, string? Simbolo)? Resolutor(List<string> ruta, bool desdeLista);

    /// <summary>Nombres que Forja mete en los archivos de una app (como hace ForjaApp.CargarInterno).</summary>
    private static readonly (string Nombre, string Tipo)[] InyectadosForja =
        { ("Ruta", "clase"), ("respuesta", "módulo"), ("Comando", "clase"), ("Controlador", "clase"), ("Modelo", "clase"), ("Campo", "clase") };

    private Analisis AnalizarTodo(List<T> t, string texto) => Analizar(t, texto, ResolverUse, EsArchivoForja());

    private bool EsArchivoForja()
    {
        var r = _archivo.Replace('\\', '/');
        if (r.StartsWith("app/") || r.StartsWith("rutas/") || r.StartsWith("migraciones/") || r.StartsWith("semillas/") || r.StartsWith("config/")) return true;
        try { return _proyecto()?.Keys.Any(k => k.StartsWith("rutas/")) == true; } catch { return false; }
    }

    private readonly Dictionary<string, (string Texto, Analisis A)> _cacheModulos = new();

    private (string Ruta, Analisis? Mod, string? Simbolo)? ResolverUse(List<string> segs, bool desdeLista)
    {
        IReadOnlyDictionary<string, string>? p;
        try { p = _proyecto(); } catch { p = null; }
        if (p is null || segs.Count == 0) return null; // sin proyecto: no se puede saber, no se avisa
        Analisis? Cargar(string rel)
        {
            if (!p.TryGetValue(rel, out var src)) return null;
            if (_cacheModulos.TryGetValue(rel, out var c) && c.Texto == src) return c.A;
            var an = Analizar(Escanear(src), src, null, rel.StartsWith("app/") || rel.StartsWith("rutas/") || rel.StartsWith("config/") || rel.StartsWith("migraciones/") || rel.StartsWith("semillas/"));
            _cacheModulos[rel] = (src, an);
            return an;
        }
        var rel1 = string.Join('/', segs) + ".nx";
        if (Cargar(rel1) is { } m1)
            return (rel1, m1, m1.Simbolos.ContainsKey(segs[^1]) ? segs[^1] : null);
        if (segs.Count > 1)
        {
            var rel2 = string.Join('/', segs.Take(segs.Count - 1)) + ".nx";
            if (Cargar(rel2) is { } m2) return (rel2, m2, segs[^1]);
        }
        return (rel1, null, null);
    }

    /// <summary>Copia en <paramref name="a"/> lo que aporta un símbolo importado de otro archivo (tipo, documentación, métodos).</summary>
    private static void Importar(Analisis a, T tok, string nombre, Analisis mod, string ruta, string? alias = null)
    {
        var local = alias ?? nombre;
        a.Declaraciones.Add(tok.Ini);
        if (mod.Simbolos.TryGetValue(nombre, out var s))
            a.Simbolos[local] = s with { Nombre = local, Declarado = tok.Ini, Detalle = s.Detalle is "clase" or "interfaz" ? s.Detalle : $"importado de {ruta}" };
        foreach (var (k, v) in mod.Docs)
            if (k == nombre || k.StartsWith(nombre + "."))
                a.Docs[local + k[nombre.Length..]] = v with { Que = v.Que + $"\n(definido en {ruta})" };
        foreach (var (k, v) in mod.Retornos)
            if (k == nombre || k.StartsWith(nombre + ".")) a.Retornos[local + k[nombre.Length..]] = v;
        foreach (var (k, v) in mod.Padres) a.Padres.TryAdd(k, v);
    }

    private static Analisis Analizar(List<T> t, string texto = "", Resolutor? resolver = null, bool forja = false)
    {
        var a = new Analisis();
        DocumentarUsuario(texto, t, a);
        if (forja)
            foreach (var (n, tipo) in InyectadosForja)
                a.Simbolos[n] = new Simbolo(n, tipo, tipo, true, -1, tipo == "clase" ? "clase" : "módulo «respuesta» de Forja");
        void Declarar(T tok, string tipo, string clase, bool constante, string detalle)
        {
            a.Declaraciones.Add(tok.Ini);
            if (!a.Simbolos.ContainsKey(tok.Texto) || a.Simbolos[tok.Texto].Tipo == "any" && tipo != "any")
                a.Simbolos[tok.Texto] = new Simbolo(tok.Texto, tipo, clase, constante, tok.Ini, detalle);
        }

        for (var i = 0; i < t.Count; i++)
        {
            var x = t[i];
            if (x.Tipo != K.Kw && !(x.Tipo == K.Id && x.Texto == "static")) continue;
            switch (x.Texto)
            {
                case "use":
                {
                    // use a.b.{X, Y} / use a.b / use a as b  — como el intérprete: primero a/b.nx, luego a.nx con el nombre b
                    var j = i + 1; var ruta = new List<string>(); var tokRuta = new List<T>();
                    while (j < t.Count && t[j].Tipo == K.Id) { ruta.Add(t[j].Texto); tokRuta.Add(t[j]); if (j + 1 < t.Count && t[j + 1].Texto == ".") j += 2; else { j++; break; } }
                    var finUse = j; while (finUse < t.Count && t[finUse].Texto != ";" && t[finUse].Tipo != K.Kw) finUse++;
                    if (finUse < t.Count && t[finUse].Texto is "as") finUse += 2;
                    a.Usos.Add((x.Ini, finUse < t.Count ? t[finUse].Ini : int.MaxValue));
                    var estandar = ruta.Count > 0 && Parser.ModulosEstandar.Contains(ruta[0]);
                    var rutaTxt = string.Join(".", ruta);
                    if (j < t.Count && t[j].Texto == "{")
                    {
                        j++;
                        var mod = !estandar && resolver is not null ? resolver(ruta, true) : null;
                        if (mod is { Mod: null } noHay)
                            a.ErroresImport.Add((tokRuta[^1], $"No se encontró el módulo «{rutaTxt}»: no existe el archivo {noHay.Ruta} en el proyecto."));
                        while (j < t.Count && t[j].Texto != "}")
                        {
                            if (t[j].Tipo == K.Id)
                            {
                                var nombre = t[j].Texto;
                                // use a.b.{X}: el intérprete busca a/b/X.nx y, si no, el nombre X dentro de a/b.nx
                                var dentro = !estandar && resolver is not null ? resolver(new List<string>(ruta) { nombre }, true) : null;
                                if (dentro is { Mod: { } md } && md.Simbolos.ContainsKey(nombre))
                                    Importar(a, t[j], nombre, md, dentro.Value.Ruta);
                                else if (mod is { Mod: { } mm } && mm.Simbolos.ContainsKey(nombre))
                                    Importar(a, t[j], nombre, mm, mod.Value.Ruta);
                                else
                                {
                                    if (mod is { Mod: { } mm2 })
                                        a.ErroresImport.Add((t[j], $"El módulo {mod.Value.Ruta} no define «{nombre}». Define: {string.Join(", ", mm2.Simbolos.Values.Where(z => z.Declarado >= 0 && z.Detalle is not ("parámetro" or "variable del bucle" or "error capturado")).Select(z => z.Nombre).Distinct().Take(10))}."));
                                    var clase = char.IsUpper(nombre[0]) && nombre.Any(char.IsLower) ? "clase" : estandar && Miembros(ruta[0]).TryGetValue(nombre, out var k) ? k : char.IsUpper(nombre[0]) ? "any" : "fn";
                                    Declarar(t[j], clase, clase, true, $"importado de {rutaTxt}");
                                }
                            }
                            j++;
                        }
                    }
                    else if (ruta.Count > 0)
                    {
                        var alias = j < t.Count && t[j].Es("as") && j + 1 < t.Count ? t[j + 1] : null;
                        var ult = alias ?? tokRuta[^1];
                        var res = !estandar && resolver is not null ? resolver(ruta, false) : null;
                        if (res is { Mod: null } r0)
                        {
                            a.ErroresImport.Add((tokRuta[^1], $"No se encontró el módulo «{rutaTxt}»: no existe el archivo {r0.Ruta} en el proyecto."));
                            Declarar(ult, char.IsUpper(tokRuta[^1].Texto[0]) ? "clase" : "módulo", "módulo", true, $"importado de {rutaTxt}");
                        }
                        else if (res is { Mod: { } m, Simbolo: { } sim } && m.Simbolos.ContainsKey(sim))
                            Importar(a, ult, sim, m, res.Value.Ruta, ult.Texto);
                        else if (res is { Mod: { } mNo, Simbolo: { } simNo })
                        {
                            a.ErroresImport.Add((tokRuta[^1], $"El módulo {res.Value.Ruta} no define «{simNo}». Define: {string.Join(", ", mNo.Simbolos.Values.Where(z => z.Declarado >= 0 && z.Detalle is not ("parámetro" or "variable del bucle" or "error capturado")).Select(z => z.Nombre).Distinct().Take(10))}."));
                            Declarar(ult, "any", "any", true, $"importado de {rutaTxt}");
                        }
                        else if (res is { Mod: { } mEntero })
                        {
                            // el archivo entero como módulo: u.funcion(...)
                            Declarar(ult, "módulo", "módulo", true, $"módulo {res.Value.Ruta} del proyecto");
                            a.Modulos.Add(ult.Texto);
                            foreach (var (k, v) in mEntero.Docs) a.Docs[ult.Texto + "." + k] = v;
                            foreach (var (k, v) in mEntero.Retornos) a.Retornos[ult.Texto + "." + k] = v;
                        }
                        else
                        {
                            var esClase = char.IsUpper(tokRuta[^1].Texto[0]) && !estandar;
                            Declarar(ult, esClase ? "clase" : "módulo", esClase ? "clase" : "módulo", true,
                                estandar ? $"módulo «{rutaTxt}» de la biblioteca estándar" : $"importado de {rutaTxt}");
                            if (!esClase) a.Modulos.Add(ult.Texto);
                            if (alias is not null && estandar) a.ModuloReal[alias.Texto] = rutaTxt;
                        }
                    }
                    break;
                }
                case "let":
                case "const":
                case "static":
                {
                    if (i + 1 >= t.Count || t[i + 1].Tipo != K.Id) break;
                    var nombre = t[i + 1];
                    var j = i + 2;
                    string? anot = null, tipoAnot = null;
                    if (j < t.Count && t[j].Texto == ":" && j + 1 < t.Count) { anot = t[j + 1].Texto; tipoAnot = Anotacion(t, j + 1, a, out j); }
                    string inferido = "any";
                    if (j < t.Count && t[j].Texto == "=") inferido = Inferir(t, j + 1, a);
                    // con anotación manda la anotación, pero si la inferencia sabe el tipo de los elementos se conserva (list → list[dict])
                    var tipo = tipoAnot is null ? inferido : tipoAnot == "list" && inferido.StartsWith("list[") ? inferido : tipoAnot;
                    if (tipoAnot is not null && inferido != "any" && inferido != "null" && !Compatible(tipoAnot, inferido))
                        a.Errores.Add((nombre, $"«{nombre.Texto}» se declara como {anot} pero le das un {inferido}."));
                    var clase = tipo is "clase" or "fn" or "módulo" ? tipo : tipo.StartsWith("instancia") ? "instancia" : tipo;
                    Declarar(nombre, tipo, clase, x.Texto == "const", x.Texto == "const" ? "constante" : x.Texto == "static" ? "campo estático" : "variable");
                    break;
                }
                case "fn":
                {
                    var j = i + 1;
                    T? nombre = null;
                    if (j < t.Count && t[j].Tipo == K.Id) { nombre = t[j]; j++; }
                    if (j < t.Count && t[j].Texto == "(")
                    {
                        var prof = 0; var ps = new List<string>();
                        var tokPs = new List<(T Tok, string Tipo, bool Anotado)>();
                        for (; j < t.Count; j++)
                        {
                            if (t[j].Texto == "(") prof++;
                            else if (t[j].Texto == ")") { prof--; if (prof == 0) break; }
                            else if (prof == 1 && t[j].Tipo == K.Id && (t[j - 1].Texto is "(" or "," or "...") )
                            {
                                var anotado = j + 2 < t.Count && t[j + 1].Texto == ":";
                                var tp = anotado ? Anotacion(t, j + 2, a, out _)
                                       : t[j].Texto switch { "req" or "solicitud" => "Solicitud", "esquema" => "Esquema", "siguiente" => "fn", _ => "any" };
                                Declarar(t[j], tp, tp.StartsWith("instancia") ? "instancia" : tp, false, "parámetro");
                                ps.Add(t[j].Texto);
                                tokPs.Add((t[j], tp, anotado));
                            }
                        }
                        var ret = j + 2 < t.Count && t[j + 1].Texto == "->" ? t[j + 2].Texto : null;
                        if (nombre is not null)
                        {
                            Declarar(nombre, "fn", "fn", false, $"función {nombre.Texto}({string.Join(", ", ps)}){(ret is null ? "" : " → " + ret)}");
                            if (ret is not null) a.Retornos[nombre.Texto] = NormalizarTipo(ret, a);
                        }
                        else if (tokPs.Count > 0)
                            ParametrosLambda(t, i, j, tokPs, a);
                    }
                    break;
                }
                case "class":
                case "interface":
                    if (i + 1 < t.Count && t[i + 1].Tipo == K.Id) Declarar(t[i + 1], "clase", "clase", true, x.Texto == "class" ? "clase" : "interfaz");
                    break;
                case "for":
                {
                    var j = i + 1;
                    if (j < t.Count && t[j].Texto == "(") j++;
                    var vars = new List<T>();
                    while (j < t.Count && t[j].Tipo == K.Id) { vars.Add(t[j]); Declarar(t[j], "any", "any", false, "variable del bucle"); j++; if (j < t.Count && t[j].Texto == ",") j++; else break; }
                    if (vars.Count > 0 && j < t.Count && t[j].Es("in")) VariablesFor(t, i, j, vars, a);
                    break;
                }
                case "catch":
                {
                    var j = i + 1;
                    if (j < t.Count && t[j].Texto == "(") j++;
                    // catch ErrorX e { … } / catch e { … } / catch ErrorX { … }
                    var conAs = j; while (conAs < t.Count && t[conAs].Texto is not ("{" or "as")) conAs++;
                    if (conAs + 1 < t.Count && t[conAs].Texto == "as" && t[conAs + 1].Tipo == K.Id) Declarar(t[conAs + 1], "error", "error", false, "error capturado"); // catch A | B as e
                    else if (j + 1 < t.Count && t[j].Tipo == K.Id && t[j + 1].Tipo == K.Id) Declarar(t[j + 1], "error", "error", false, "error capturado");
                    else if (j < t.Count && t[j].Tipo == K.Id && !(char.IsUpper(t[j].Texto[0]) && t[j].Texto.StartsWith("Error"))) Declarar(t[j], "error", "error", false, "error capturado");
                    break;
                }
            }
        }
        return a;
    }

    private static string NormalizarTipo(string anot, Analisis a) =>
        Tipos.Contains(anot) ? anot : char.IsUpper(anot[0]) ? "instancia " + anot : "any";

    /// <summary>
    /// Tipo de la anotación que empieza en t[j] con la sintaxis de Parser.Tipo: «str», «Cuenta», «list[dict]», «int?»…
    /// <paramref name="fin"/> queda en el token siguiente a la anotación.
    /// </summary>
    private static string Anotacion(List<T> t, int j, Analisis a, out int fin)
    {
        fin = j + 1;
        if (j >= t.Count || t[j].Texto.Length == 0) return "any";
        var tipo = NormalizarTipo(t[j].Texto, a);
        if (fin < t.Count && t[fin].Texto == "[")
        {
            var cierra = CierreAdelante(t, fin);
            if (tipo == "list" && fin + 1 < cierra) tipo = Lista(Anotacion(t, fin + 1, a, out _));
            fin = Math.Min(t.Count, cierra + 1);
        }
        if (fin < t.Count && t[fin].Texto == "?") fin++;
        return tipo;
    }

    private static bool Compatible(string esperado, string real)
    {
        if (esperado == real || esperado is "any") return true;
        var e = Limpia(esperado); var r = Limpia(real);
        if (e == r) return true; // list y list[dict]; instancia Conexion y Conexion
        return esperado == "num" && r is "int" or "float" || esperado == "float" && r == "int" ||
               r == "num" && esperado is "int" or "float" || esperado == "list" && r == "rango" ||
               esperado.StartsWith("instancia") && (real.StartsWith("instancia") || r.Length > 0 && char.IsUpper(r[0]));
    }

    // ───────── tipos con elemento: «list[dict]» es una lista cuyos elementos son dict ─────────

    /// <summary>Tipo base: «instancia Cuenta» → Cuenta, «list[dict]» → list.</summary>
    private static string Limpia(string tipo)
    {
        if (tipo.StartsWith("instancia ")) tipo = tipo[10..];
        var c = tipo.IndexOf('[');
        return c > 0 ? tipo[..c] : tipo;
    }

    /// <summary>Tipo para mostrar en la tarjeta: sin «instancia » pero con el tipo de los elementos.</summary>
    private static string Mostrar(string tipo) => tipo.StartsWith("instancia ") ? tipo[10..] : tipo;

    /// <summary>Lista cuyos elementos son de ese tipo («list[str]»); si no se sabe, «list».</summary>
    private static string Lista(string elem) => elem is "any" or "null" or "" ? "list" : $"list[{elem}]";

    /// <summary>Tipo de cada elemento al recorrer o indexar: list[X] → X, str → str, rango → int.</summary>
    private static string Elemento(string tipo) =>
        tipo.StartsWith("list[") && tipo.EndsWith(']') ? tipo[5..^1] : tipo switch { "str" => "str", "rango" => "int", _ => "any" };

    /// <summary>Tipo de x[i]: el elemento de una lista, una letra de un texto.</summary>
    private static string Indice(string tipo) => tipo.StartsWith("list[") || tipo == "str" ? Elemento(tipo) : "any";

    /// <summary>Tipos de las variables de «for x in iterable» / «for i, x in …» (con dos: índice y elemento, o clave y valor de un dict).</summary>
    private static (string, string) TiposFor(string iter, int n) =>
        n <= 1 ? (Elemento(iter), "any") : Limpia(iter) is "list" or "str" or "rango" ? ("int", Elemento(iter)) : ("any", "any");

    private static bool EsNum(string t) => t is "int" or "float" or "num";

    /// <summary>Tipo común de dos ramas («a if c else b», elementos de una lista literal…) o any.</summary>
    private static string Unir(string x, string y)
    {
        if (x == y) return x;
        if (x == "null") return y;
        if (y == "null") return x;
        if (EsNum(x) && EsNum(y)) return "num";
        if (Limpia(x) == "list" && Limpia(y) == "list") return "list";
        return "any";
    }

    /// <summary>a or b / a ?? b: el tipo conocido de los dos.</summary>
    private static string Preferir(string x, string y) => x is "any" or "null" ? y : y is "any" or "null" ? x : Unir(x, y);

    /// <summary>Tipo de «a op b» con las reglas de Ops: texto + x es texto, lista + lista es lista, / siempre da float…</summary>
    private static string Arit(string op, string x, string y)
    {
        var num = !(EsNum(x) && EsNum(y)) ? "any" : x == "int" && y == "int" ? "int" : x == "float" || y == "float" ? "float" : "num";
        switch (op)
        {
            case "+":
                if (x == "str" || y == "str") return "str";
                if (Limpia(x) == "list" && Limpia(y) == "list") return x == y ? x : "list";
                if (Limpia(x) == "list" && y == "any" || x == "any" && Limpia(y) == "list") return "list";
                if (x == "dict" && y == "dict") return "dict";
                return num;
            case "*":
                if (x == "str" && y is "int" or "any" || x == "int" && y == "str") return "str";
                if (Limpia(x) == "list" && y is "int" or "any") return x;
                return num;
            case "/": return "float";
            default: return num; // - % div **
        }
    }

    /// <summary>Tipo de la expresión que empieza en <paramref name="j"/> (hasta ';').</summary>
    private static string Inferir(List<T> t, int j, Analisis a) => j >= t.Count ? "any" : new Inferidor(t, j, t.Count, a).Tipo();

    /// <summary>
    /// Inferencia del tipo de una expresión con la misma precedencia que Parser (ternario, ??, or, and, not, comparación,
    /// rango, + -, * / div %, unario, **, llamada, .miembro, [índice] y [a:b]). Sigue las cadenas de llamadas
    /// (clientes.filtrar(fn(c) => …).ordenar(…)), las comprensiones y las fn anónimas con el tipo de sus parámetros.
    /// Solo mira los tokens de su nivel: las {expresiones} de una f-string van aparte.
    /// </summary>
    private sealed class Inferidor
    {
        /// <summary>Lo que hay en un punto de la expresión: su tipo y, si se puede llamar, su nombre y el receptor del método.</summary>
        private readonly record struct V(string Tipo, string? Nombre = null, string? Receptor = null);

        private readonly List<T> _t;
        private readonly int _fin, _nivel, _prof;
        private readonly Analisis _a;
        private readonly Dictionary<string, string> _loc;
        private int _p;

        public Inferidor(List<T> t, int ini, int fin, Analisis a, Dictionary<string, string>? loc = null, int prof = 0)
        {
            _t = t; _p = ini; _fin = Math.Min(fin, t.Count); _a = a; _prof = prof;
            _loc = loc ?? new Dictionary<string, string>();
            _nivel = ini < t.Count ? t[ini].Dentro : -1;
        }

        /// <summary>Tipo de la expresión (any si no se sabe; nunca lanza).</summary>
        public string Tipo() { try { return _prof > 40 ? "any" : Expr(); } catch { return "any"; } }

        /// <summary>Tipo del iterable de un for o de una comprensión (sin ternario: «for x in l if c»).</summary>
        public string TipoSinTernario() { try { return _prof > 40 ? "any" : Coalesce(); } catch { return "any"; } }

        /// <summary>Lo que hay antes de un punto como receptor: módulo («db»), clase («Cuenta») o tipo («list[dict]»); null si no se sabe.</summary>
        public string? Receptor()
        {
            try
            {
                if (_prof > 40) return null;
                var r = ReceptorDe(Postfijo(Primario()));
                return r is "any" or "null" or "" ? null : r;
            }
            catch { return null; }
        }

        private T? Act => _p < _fin ? _t[_p] : null;
        private bool Es(string s) => Act is { } x && x.Es(s);

        /// <summary>Siguiente token del mismo nivel (salta los de dentro de los textos).</summary>
        private int Sig(int p) { p++; while (p < _fin && _t[p].Dentro != _nivel) p++; return p; }
        private T Avanzar() { var x = _t[_p]; _p = Sig(_p); return x; }

        /// <summary>Índice del cierre que empareja la apertura en <paramref name="p"/> (o _fin).</summary>
        private int Cierre(int p)
        {
            var prof = 0;
            for (var q = p; q < _fin; q = Sig(q))
            {
                var x = _t[q];
                if (x.Tipo != K.Sym) continue;
                if (x.Texto is "(" or "[" or "{") prof++;
                else if (x.Texto is ")" or "]" or "}" && --prof == 0) return q;
            }
            return _fin;
        }

        private void SaltarHasta(int cierre) => _p = cierre < _fin ? Sig(cierre) : _fin;

        private static string ReceptorDe(V v) => v.Tipo is "módulo" or "clase" ? v.Nombre ?? "any" : v.Tipo;

        private string Expr()
        {
            var x = Coalesce();
            if (!Es("if")) return x;
            Avanzar(); Coalesce();
            if (Es("else")) Avanzar();
            return Unir(x, Expr());
        }

        private string Coalesce()
        {
            var x = O();
            while (Es("??")) { Avanzar(); x = Preferir(x, O()); }
            return x;
        }

        private string O()
        {
            var x = Y();
            while (Es("or") || Es("||")) { Avanzar(); x = Preferir(x, Y()); }
            return x;
        }

        private string Y()
        {
            var x = No();
            while (Es("and") || Es("&&")) { Avanzar(); x = Preferir(x, No()); }
            return x;
        }

        private string No()
        {
            if (!Es("not")) return Comparacion();
            Avanzar(); No();
            return "bool";
        }

        private string Comparacion()
        {
            var x = RangoE();
            while (Act is { } op && (op.Tipo == K.Sym && op.Texto is "==" or "!=" or "<" or "<=" or ">" or ">=" || op.Es("in") ||
                                     op.Es("not") && Sig(_p) < _fin && _t[Sig(_p)].Es("in")))
            {
                if (op.Es("not")) Avanzar();
                Avanzar();
                RangoE();
                x = "bool";
            }
            return x;
        }

        private string RangoE()
        {
            var x = Suma();
            if (!Es("..") && !Es("..=")) return x;
            Avanzar(); Suma();
            return "rango";
        }

        private string Suma()
        {
            var x = Producto();
            while (Es("+") || Es("-")) { var op = Avanzar().Texto; x = Arit(op, x, Producto()); }
            return x;
        }

        private string Producto()
        {
            var x = Unario();
            while (Es("*") || Es("/") || Es("%") || Es("div")) { var op = Avanzar().Texto; x = Arit(op, x, Unario()); }
            return x;
        }

        private string Unario()
        {
            if (Es("-") || Es("+")) { Avanzar(); var x = Unario(); return EsNum(x) ? x : "any"; }
            if (Es("!")) { Avanzar(); Unario(); return "bool"; }
            var b = Postfijo(Primario()).Tipo;
            if (!Es("**")) return b;
            Avanzar();
            return Arit("**", b, Unario());
        }

        private V Primario()
        {
            if (Act is not { } x) return new V("any");
            switch (x.Tipo)
            {
                case K.Num:
                    Avanzar();
                    return new V(x.Texto.Contains('.') || x.Texto.Contains('e') || x.Texto.Contains('E') ? "float" : "int");
                case K.Str:
                    Avanzar();
                    return new V("str");
                case K.Id:
                    Avanzar();
                    return Nombre(x);
                case K.Kw:
                    switch (x.Texto)
                    {
                        case "true": case "false": Avanzar(); return new V("bool");
                        case "null": Avanzar(); return new V("null");
                        case "self": Avanzar(); return _a.ClaseEn(x.Ini) is { } cs ? new V("instancia " + cs) : new V("any");
                        case "super":
                            Avanzar();
                            return _a.ClaseEn(x.Ini) is { } ch && _a.Padres.TryGetValue(ch, out var padre) ? new V("instancia " + padre) : new V("any");
                        case "new":
                        {
                            Avanzar();
                            string? clase = null;
                            while (Act is { Tipo: K.Id } n) { clase = n.Texto; Avanzar(); if (Es(".")) Avanzar(); else break; }
                            if (Es("(")) SaltarHasta(Cierre(_p));
                            return clase is null ? new V("any") : new V("instancia " + clase);
                        }
                        case "fn":
                            _p = Lambda(_p, null).Fin;
                            return new V("fn");
                        case "match":
                        {
                            var q = _p;
                            while (q < _fin && !_t[q].Es("{")) q = Sig(q);
                            if (q < _fin) SaltarHasta(Cierre(q)); else _p = _fin;
                            return new V("any");
                        }
                    }
                    return new V("any");
                case K.Sym:
                    switch (x.Texto)
                    {
                        case "(":
                        {
                            Avanzar();
                            var dentro = Expr();
                            if (Es(")")) Avanzar();
                            return new V(dentro);
                        }
                        case "[": return new V(ListaLiteral());
                        case "{": SaltarHasta(Cierre(_p)); return new V("dict");
                    }
                    return new V("any");
            }
            return new V("any");
        }

        /// <summary>Un nombre: primero los locales (parámetros de fn anónimas, variables de comprensión y de for), luego los globales.</summary>
        private V Nombre(T x)
        {
            var n = x.Texto;
            if (_loc.TryGetValue(n, out var tl)) return new V(tl);
            // self no es palabra reservada para el Lexer: dentro de una clase es el propio objeto
            if (n == "self" && _a.ClaseEn(x.Ini) is { } cs) return new V("instancia " + cs);
            if (_a.Local(n, x.Ini) is { } l) return new V(l.Tipo);
            if (_a.Simbolos.TryGetValue(n, out var s))
                return s.Tipo switch
                {
                    "módulo" => new V("módulo", _a.ModuloReal.GetValueOrDefault(n, n)),
                    "clase" => new V("clase", n),
                    _ => new V(s.Tipo, n),
                };
            if (Parser.ModulosEstandar.Contains(n)) return new V("módulo", n);
            if (char.IsUpper(n[0])) return new V("clase", n);
            return Globales().Contains(n) ? new V("fn", n) : new V("any");
        }

        private V Postfijo(V v)
        {
            while (Act is { Tipo: K.Sym } x)
            {
                if (x.Texto == "(")
                    v = new V(Llamar(v, Argumentos()));
                else if (x.Texto is "." or "?.")
                {
                    Avanzar();
                    if (Act is not { Tipo: K.Id or K.Kw } m) return new V("any");
                    Avanzar();
                    var rec = ReceptorDe(v);
                    // miembro de un módulo: función, clase o valor; el campo de un objeto no se conoce
                    var campo = Miembros(rec).TryGetValue(m.Texto, out var k) && k is "fn" or "clase" or "módulo" ? k : "any";
                    v = new V(campo, m.Texto, rec);
                }
                else if (x.Texto == "[")
                {
                    var cierra = Cierre(_p);
                    var rebanada = false; var prof = 0;
                    for (var q = Sig(_p); q < cierra; q = Sig(q))
                    {
                        var y = _t[q];
                        if (y.Tipo != K.Sym) continue;
                        if (y.Texto is "(" or "[" or "{") prof++;
                        else if (y.Texto is ")" or "]" or "}") prof--;
                        else if (prof == 0 && y.Texto == ":") { rebanada = true; break; }
                    }
                    SaltarHasta(cierra);
                    // lista[1:3] sigue siendo la misma lista; lista[0] es un elemento
                    v = new V(rebanada ? Limpia(v.Tipo) is "list" or "str" ? v.Tipo : "any" : Indice(v.Tipo));
                }
                else break;
            }
            return v;
        }

        /// <summary>Argumentos de una llamada: dónde empieza cada uno, su tipo y su nombre si es «nombre=valor».</summary>
        private List<(int Ini, string Tipo, string? Nombre)> Argumentos()
        {
            var cierra = Cierre(_p);
            var r = new List<(int, string, string?)>();
            Avanzar(); // (
            while (_p < cierra)
            {
                string? nombre = null;
                if (Act is { Tipo: K.Id } n && Sig(_p) < cierra && _t[Sig(_p)].Texto == "=") { nombre = n.Texto; Avanzar(); Avanzar(); }
                var ini = _p;
                r.Add((ini, Expr(), nombre));
                if (Es(",")) Avanzar();
                else break;
            }
            SaltarHasta(cierra);
            return r;
        }

        private string Llamar(V f, List<(int Ini, string Tipo, string? Nombre)> args)
        {
            if (f.Receptor is not null && f.Nombre is not null) return Metodo(f.Receptor, f.Nombre, args);
            if (f.Nombre is not { } n) return "any";
            if (f.Tipo == "clase") return "instancia " + n;
            if (_a.Retornos.TryGetValue(n, out var rt)) return rt;
            if (f.Tipo != "fn" || _a.Simbolos.ContainsKey(n)) return "any";
            string Arg(int k) => k < args.Count ? args[k].Tipo : "any";
            switch (n)
            {
                case "lista": return args.Count == 0 ? "list" : Lista(Elemento(Arg(0)));
                case "rango": return "rango";
                case "min": case "max": return args.Count == 1 ? Elemento(Arg(0)) : args.Count == 0 ? "any" : args.Select(z => z.Tipo).Aggregate(Unir);
                case "abs": return EsNum(Arg(0)) ? Arg(0) : "num";
                case "suma": return EsNum(Elemento(Arg(0))) ? Elemento(Arg(0)) : "num";
            }
            return CatalogoNexo.Retornos.TryGetValue(n, out var rg) ? rg : "any";
        }

        /// <summary>Qué devuelve receptor.m(args). Los métodos de list conservan el tipo de sus elementos.</summary>
        private string Metodo(string rec, string m, List<(int Ini, string Tipo, string? Nombre)> args)
        {
            var b = Limpia(rec);
            var elem = Elemento(rec);
            string Arg(int k) => k < args.Count ? args[k].Tipo : "any";
            bool EsLambda(int k) => k < args.Count && args[k].Ini < _fin && _t[args[k].Ini].Es("fn");
            if (b == "list")
                switch (m)
                {
                    case "filtrar": case "ordenar": case "copiar": case "invertir": case "extender": case "vaciar": return rec;
                    case "mapear": return EsLambda(0) ? Lista(Lambda(args[0].Ini, new[] { elem }).Devuelve) : "list";
                    case "primero": case "ultimo": case "sacar": case "buscar": return elem;
                    case "sumar": return EsNum(elem) ? elem : "num";
                    case "reducir":
                    {
                        var inicial = args.Count > 1 ? Arg(1) : elem;
                        var cuerpo = EsLambda(0) ? Lambda(args[0].Ini, new[] { inicial, elem }).Devuelve : "any";
                        return cuerpo != "any" ? cuerpo : inicial;
                    }
                }
            if (b == "dict" && m == "obtener") return args.Count > 1 ? Arg(1) : "any";
            if (b == "any")
                return m switch
                {
                    // no se sabe qué es el objeto, pero estos métodos solo existen en un tipo
                    "filtrar" or "mapear" => "list",
                    "ordenar" when EsLambda(0) => "list",
                    "unir" => "str",
                    "dividir" or "caracteres" => "list[str]",
                    "mayus" or "minus" or "recortar" or "reemplazar" or "capitalizar" or "rellenar" => "str",
                    "longitud" or "contar" or "indice" => "int",
                    "contiene" or "empieza" or "termina" or "tiene" or "es_numero" => "bool",
                    "claves" or "valores" or "items" => "list",
                    _ => "any"
                };
            return RetornoMiembro(b, m, _a) ?? "any";
        }

        /// <summary>
        /// fn(p, …) => cuerpo o fn(p, …) { … } que empieza en <paramref name="p"/>: dónde acaba y qué devuelve
        /// si sus parámetros son de los tipos dados (los anotados mandan).
        /// </summary>
        private (int Fin, string Devuelve) Lambda(int p, IReadOnlyList<string>? tipos)
        {
            var q = Sig(p);
            if (q >= _fin || !_t[q].Es("(")) return (q, "any");
            var cierra = Cierre(q);
            var loc = new Dictionary<string, string>(_loc);
            int prof = 0, n = 0; var espera = true;
            for (var k = Sig(q); k < cierra; k = Sig(k))
            {
                var x = _t[k];
                if (x.Tipo == K.Sym && x.Texto is "(" or "[" or "{") prof++;
                else if (x.Tipo == K.Sym && x.Texto is ")" or "]" or "}") prof--;
                else if (prof == 0 && x.Texto == ",") espera = true;
                else if (prof == 0 && espera && x.Tipo == K.Id)
                {
                    espera = false;
                    var dos = Sig(k);
                    var anot = dos < cierra && _t[dos].Texto == ":" && Sig(dos) < cierra ? NormalizarTipo(_t[Sig(dos)].Texto, _a) : "any";
                    loc[x.Texto] = anot != "any" ? anot : tipos is not null && n < tipos.Count ? tipos[n] : "any";
                    n++;
                }
            }
            var r = Sig(cierra);
            string? ret = null;
            if (r < _fin && _t[r].Es("->"))
            {
                r = Sig(r);
                if (r < _fin) { ret = _t[r].Texto; r = Sig(r); }
                if (r < _fin && _t[r].Es("[")) r = Sig(Cierre(r));
                if (r < _fin && _t[r].Es("?")) r = Sig(r);
            }
            var anotado = ret is null or "void" ? null : NormalizarTipo(ret, _a);
            if (r < _fin && _t[r].Es("=>"))
            {
                var cuerpo = new Inferidor(_t, Sig(r), _fin, _a, loc, _prof + 1);
                var tipo = cuerpo.Tipo();
                return (cuerpo._p, anotado ?? tipo);
            }
            if (r < _fin && _t[r].Es("{")) return (Sig(Cierre(r)), anotado ?? "any");
            return (r, "any");
        }

        /// <summary>[a, b, …] o [elem for x in iterable if cond]: list con el tipo de sus elementos si se sabe.</summary>
        private string ListaLiteral()
        {
            var abre = _p; var cierra = Cierre(abre);
            var forIdx = -1; var prof = 0;
            for (var q = Sig(abre); q < cierra; q = Sig(q))
            {
                var y = _t[q];
                if (y.Tipo == K.Sym && y.Texto is "(" or "[" or "{") prof++;
                else if (y.Tipo == K.Sym && y.Texto is ")" or "]" or "}") prof--;
                else if (prof == 0 && y.Es("for")) { forIdx = q; break; }
            }
            if (forIdx >= 0)
            {
                // comprensión: el elemento se calcula con la variable valiendo cada elemento del iterable
                var p = Sig(forIdx); var vars = new List<string>();
                while (p < cierra && _t[p].Tipo == K.Id) { vars.Add(_t[p].Texto); p = Sig(p); if (p < cierra && _t[p].Texto == ",") p = Sig(p); else break; }
                var iter = p < cierra && _t[p].Es("in") ? new Inferidor(_t, Sig(p), cierra, _a, _loc, _prof + 1).TipoSinTernario() : "any";
                var loc = new Dictionary<string, string>(_loc);
                var (t1, t2) = TiposFor(iter, vars.Count);
                if (vars.Count > 0) loc[vars[0]] = t1;
                if (vars.Count > 1) loc[vars[1]] = t2;
                SaltarHasta(cierra);
                return Lista(new Inferidor(_t, Sig(abre), forIdx, _a, loc, _prof + 1).Tipo());
            }
            Avanzar(); // [
            var tipos = new List<string>();
            while (_p < cierra) { tipos.Add(Expr()); if (Es(",")) Avanzar(); else break; }
            SaltarHasta(cierra);
            return tipos.Count == 0 ? "list" : Lista(tipos.Aggregate(Unir));
        }
    }

    /// <summary>¿Qué es el objeto antes del punto? módulo («db»), tipo («str», «list»), objeto («Conexion») o clase del usuario.</summary>
    private static string? TipoDe(T objeto, Analisis a)
    {
        if (objeto.Tipo == K.Str) return "str";
        if (objeto.Texto == "self" && objeto.Tipo is K.Id or K.Kw && a.ClaseEn(objeto.Ini) is { } cs) return cs;
        if (objeto.Tipo != K.Id) return null;
        if (a.Local(objeto.Texto, objeto.Ini) is { } l) return l.Tipo is "any" or "null" ? null : Mostrar(l.Tipo);
        if (a.Simbolos.TryGetValue(objeto.Texto, out var s))
        {
            if (s.Tipo == "módulo") return a.ModuloReal.TryGetValue(objeto.Texto, out var real) ? real : objeto.Texto;
            if (s.Tipo == "clase") return objeto.Texto;
            var tipo = Mostrar(s.Tipo);
            return tipo is "any" or "null" ? null : tipo;
        }
        if (Parser.ModulosEstandar.Contains(objeto.Texto)) return objeto.Texto;
        if (Globales().Contains(objeto.Texto) && char.IsUpper(objeto.Texto[0])) return objeto.Texto; // Campo, Modelo…
        return null;
    }

    /// <summary>Índice del token anterior del mismo nivel (salta las {expresiones} de dentro de una f-string); -1 si no hay.</summary>
    private static int Previo(List<T> t, int k)
    {
        var nivel = t[k].Dentro;
        for (var p = k - 1; p >= 0; p--)
        {
            if (t[p].Dentro == nivel) return p;
            if (nivel >= 0 && t[p].Ini <= nivel) return -1; // principio de la f-string
        }
        return -1;
    }

    /// <summary>Apertura que empareja el cierre en <paramref name="k"/> (hacia atrás, mismo nivel) o -1.</summary>
    private static int AperturaDe(List<T> t, int k)
    {
        var prof = 0;
        for (var p = k; p >= 0; p = Previo(t, p))
        {
            var x = t[p];
            if (x.Tipo != K.Sym) continue;
            if (x.Texto is ")" or "]" or "}") prof++;
            else if (x.Texto is "(" or "[" or "{" && --prof == 0) return p;
        }
        return -1;
    }

    /// <summary>Cierre que empareja la apertura en <paramref name="k"/> (hacia delante, mismo nivel) o t.Count.</summary>
    private static int CierreAdelante(List<T> t, int k)
    {
        var prof = 0; var nivel = t[k].Dentro;
        for (var q = k; q < t.Count; q++)
        {
            if (t[q].Dentro != nivel || t[q].Tipo != K.Sym) continue;
            if (t[q].Texto is "(" or "[" or "{") prof++;
            else if (t[q].Texto is ")" or "]" or "}" && --prof == 0) return q;
        }
        return t.Count;
    }

    /// <summary>Primer token de la cadena a.b(…)[i].c que acaba en <paramref name="k"/>, o -1.</summary>
    private static int InicioCadena(List<T> t, int k)
    {
        while (k >= 0)
        {
            var x = t[k];
            if (x.Tipo == K.Sym && x.Texto is ")" or "]" or "}")
            {
                var abre = AperturaDe(t, k);
                if (abre < 0) return -1;
                if (x.Texto == "}") return abre; // {"a": 1}.claves()
                var antes = Previo(t, abre);
                // llamada f(…) o índice x[…]: la cadena sigue hacia atrás; si no, es (expresión) o [lista]
                if (antes >= 0 && (t[antes].Tipo is K.Id or K.Str || t[antes].Tipo == K.Kw && t[antes].Texto is "self" or "super" ||
                                   t[antes].Tipo == K.Sym && t[antes].Texto is ")" or "]"))
                { k = antes; continue; }
                return abre;
            }
            if (x.Tipo is K.Id or K.Str or K.Num || x.Tipo == K.Kw && x.Texto is "self" or "super" or "true" or "false" or "null")
            {
                var punto = Previo(t, k);
                if (punto >= 0 && t[punto].Tipo == K.Sym && t[punto].Texto is "." or "?.")
                {
                    k = Previo(t, punto);
                    if (k < 0) return -1;
                    continue;
                }
                return punto >= 0 && t[punto].Es("new") ? punto : k;
            }
            return -1;
        }
        return -1;
    }

    /// <summary>Tipo del objeto que está justo antes del punto en la posición <paramref name="i"/> (cadena a.b(…).c, índice x[0], literal, f-string…).</summary>
    private static string? TipoAntesDelPunto(List<T> t, int i, Analisis a)
    {
        if (i <= 0 || i >= t.Count) return null;
        var punto = Previo(t, i);
        return punto < 0 ? null : TipoReceptor(t, punto, a);
    }

    /// <summary>Tipo de lo que hay a la izquierda del «.» (o «?.») que está en t[punto]; null si no se sabe.</summary>
    private static string? TipoReceptor(List<T> t, int punto, Analisis a)
    {
        if (!(t[punto].Tipo == K.Sym && t[punto].Texto is "." or "?.")) return null;
        var k = Previo(t, punto);
        if (k < 0) return null;
        var ini = InicioCadena(t, k);
        return ini < 0 ? null : new Inferidor(t, ini, k + 1, a).Receptor();
    }

    /// <summary>
    /// Lo que se puede escribir tras «receptor.»: miembros de un módulo, métodos reales del tipo (Metodos.cs) y documentados,
    /// y métodos y campos (self.x = …) de las clases propias subiendo por la herencia.
    /// </summary>
    private static IEnumerable<string> MiembrosDe(string receptor, Analisis a)
    {
        var b = Limpia(receptor);
        var r = new List<string>(Miembros(b).Keys);
        if (Metodos.Nombres.TryGetValue(b, out var reales)) r.AddRange(reales);
        var vistos = new HashSet<string>();
        for (var tt = b; tt is not null && vistos.Add(tt); tt = a.Padres.GetValueOrDefault(tt))
        {
            r.AddRange(CatalogoNexo.MetodosDe(tt));
            r.AddRange(a.Docs.Keys.Where(k => k.StartsWith(tt + ".")).Select(k => k[(tt.Length + 1)..]));
        }
        return r.Where(n => n.Length > 0 && !n.Contains('.') && !n.StartsWith("__"));
    }

    /// <summary>
    /// Parámetros de una fn anónima como nombres locales de su cuerpo. Si es el primer argumento de un método de lista
    /// (clientes.filtrar(fn(c) => …)) cada parámetro es un elemento de la lista; en reducir, (acumulado, elemento).
    /// </summary>
    private static void ParametrosLambda(List<T> t, int i, int j, List<(T Tok, string Tipo, bool Anotado)> ps, Analisis a)
    {
        // fin del cuerpo: «=> expresión» hasta la «,» «)» «]» «}» o «;» de su nivel, o «{ bloque }»
        var k = j + 1;
        if (k < t.Count && t[k].Texto == "->")
        {
            k += 2;
            if (k < t.Count && t[k].Texto == "[") k = CierreAdelante(t, k) + 1;
            if (k < t.Count && t[k].Texto == "?") k++;
        }
        var finIdx = t.Count;
        if (k < t.Count && t[k].Texto == "{") finIdx = CierreAdelante(t, k);
        else if (k < t.Count && t[k].Texto == "=>")
        {
            var prof = 0;
            for (finIdx = k + 1; finIdx < t.Count; finIdx++)
            {
                if (t[finIdx].Dentro != t[i].Dentro || t[finIdx].Tipo != K.Sym) continue;
                var tx = t[finIdx].Texto;
                if (tx is "(" or "[" or "{") prof++;
                else if (tx is ")" or "]" or "}") { if (prof == 0) break; prof--; }
                else if (prof == 0 && tx is "," or ";") break;
            }
        }
        var fin = finIdx < t.Count ? t[finIdx].Ini : int.MaxValue;
        // tipos que da el contexto: lista.metodo(fn(x) => …)
        var tipos = new List<string>();
        var abre = Previo(t, i);
        if (abre >= 0 && t[abre].Tipo == K.Sym && t[abre].Texto == "(")
        {
            var metodo = Previo(t, abre);
            if (metodo >= 0 && t[metodo].Tipo == K.Id && TipoAntesDelPunto(t, metodo, a) is { } rec && Limpia(rec) == "list")
            {
                var elem = Elemento(rec);
                switch (t[metodo].Texto)
                {
                    case "filtrar": case "mapear": case "ordenar": case "todos": case "alguno": case "buscar":
                        tipos.Add(elem);
                        break;
                    case "reducir":
                        // reducir(fn(acumulado, x) => …, inicial): el acumulado es del tipo del valor inicial
                        tipos.Add(finIdx < t.Count && t[finIdx].Texto == "," ? Inferir(t, finIdx + 1, a) : elem);
                        tipos.Add(elem);
                        break;
                }
            }
        }
        for (var n = 0; n < ps.Count; n++)
        {
            var (tok, tp, anotado) = ps[n];
            a.AgregarLocal(tok.Ini, fin, tok.Texto, anotado || n >= tipos.Count ? tp : tipos[n], tok.Ini, "parámetro");
        }
    }

    /// <summary>Variables de un for o de una comprensión: valen dentro del bloque (o de los corchetes) y son elementos del iterable.</summary>
    private static void VariablesFor(List<T> t, int i, int j, List<T> vars, Analisis a)
    {
        int ini, fin;
        string iter;
        var prev = Previo(t, i);
        if (prev >= 0 && !(t[prev].Tipo == K.Sym && t[prev].Texto is ";" or "{" or "}"))
        {
            // comprensión [elem for x in lista if …]: vale entre sus corchetes (o llaves)
            int abre, prof = 0;
            for (abre = prev; abre >= 0; abre = Previo(t, abre))
            {
                var tx = t[abre].Tipo == K.Sym ? t[abre].Texto : "";
                if (tx is ")" or "]" or "}") prof++;
                else if (tx is "(" or "[" or "{") { if (prof == 0) break; prof--; }
            }
            if (abre < 0) return;
            var cierra = CierreAdelante(t, abre);
            ini = t[abre].Ini;
            fin = cierra < t.Count ? t[cierra].Ini : int.MaxValue;
            iter = new Inferidor(t, j + 1, cierra, a).TipoSinTernario();
        }
        else
        {
            // for x in lista { … }: vale en el bloque
            iter = new Inferidor(t, j + 1, t.Count, a).TipoSinTernario();
            var llave = j + 1; var prof = 0;
            for (; llave < t.Count; llave++)
            {
                if (t[llave].Dentro != t[i].Dentro || t[llave].Tipo != K.Sym) continue;
                var tx = t[llave].Texto;
                if (tx is "(" or "[") prof++;
                else if (tx is ")" or "]") prof--;
                else if (tx == "{" && prof <= 0) break;
                else if (tx == ";") return;
            }
            if (llave >= t.Count) return;
            var cierra = CierreAdelante(t, llave);
            ini = vars[0].Ini;
            fin = cierra < t.Count ? t[cierra].Ini : int.MaxValue;
        }
        var (t1, t2) = TiposFor(iter, vars.Count);
        for (var n = 0; n < vars.Count; n++)
            a.AgregarLocal(ini, fin, vars[n].Texto, n == 0 ? t1 : n == 1 ? t2 : "any", vars[n].Ini, "variable del bucle");
    }

    /// <summary>Documentación de tipo.miembro subiendo por la herencia (Cuenta.buscar → Modelo.buscar).</summary>
    private static DocNexo? DocMiembro(string tipo, string miembro, Analisis a)
    {
        for (var t = tipo; t is not null; t = a.Padres.GetValueOrDefault(t))
        {
            if (a.Docs.TryGetValue(t + "." + miembro, out var du)) return du;
            if (CatalogoNexo.Buscar(t + "." + miembro) is { } dc) return dc;
            if (!a.Padres.ContainsKey(t)) break;
        }
        return null;
    }

    /// <summary>Qué devuelve tipo.metodo(...) (con herencia; crear/buscar/primero de un modelo devuelven su propia clase).</summary>
    private static string? RetornoMiembro(string tipo, string miembro, Analisis a)
    {
        for (var t = tipo; t is not null; t = a.Padres.GetValueOrDefault(t))
        {
            if (a.Retornos.TryGetValue(t + "." + miembro, out var r)) return r;
            if (t == "Modelo" && miembro is "crear" or "buscar" or "buscar_o_fallar" or "primero") return tipo;
            if (CatalogoNexo.Retornos.TryGetValue(t + "." + miembro, out var rc)) return rc;
            if (!a.Padres.ContainsKey(t)) break;
        }
        return null;
    }

    private static Color Pintura(Simbolo s)
    {
        var tipo = Limpia(s.Tipo); // list[dict] se pinta como list
        var clave = s.Tipo.StartsWith("instancia") || tipo.Length > 0 && char.IsUpper(tipo[0]) ? "instancia" : tipo;
        return ColorTipo.TryGetValue(clave, out var c) ? c : ColorTipo["any"];
    }

    /// <summary>Tarjeta de ayuda para un símbolo declarado en el propio código.</summary>
    private static string Tarjeta(Simbolo s, Analisis a)
    {
        var linea = a.Linea(s.Declarado);
        if (s.Detalle is not ("parámetro" or "variable del bucle") && a.Docs.TryGetValue(s.Nombre, out var du)) return du.Tarjeta($"Definida en la línea {linea}.");
        if (s.Tipo == "módulo")
        {
            var real = a.ModuloReal.TryGetValue(s.Nombre, out var r) ? r : s.Nombre;
            if (CatalogoNexo.Buscar(real) is { } dm) return dm.Tarjeta("Funciones: " + string.Join(", ", Miembros(real).Keys.OrderBy(x => x).Take(14)));
        }
        if (s.Tipo is "clase" or "módulo" && CatalogoNexo.Buscar(s.Nombre) is { } dc) return dc.Tarjeta();
        if (s.Tipo == "clase" && a.Padres.TryGetValue(s.Nombre, out var padre))
            return $"class {s.Nombre} extends {padre}" + TarjetaHover.Sep + (a.Docs.TryGetValue(s.Nombre, out var dcl) ? dcl.Que : $"Clase del proyecto.") +
                   (CatalogoNexo.Buscar(padre) is { } dp ? $"\nHereda de {padre}: {dp.Que}" : "") + TarjetaHover.Sep;
        var tipo = Mostrar(s.Tipo);
        var elem = Elemento(s.Tipo);
        var firma = s.Detalle switch
        {
            "constante" => $"const {s.Nombre}: {tipo}",
            "parámetro" => $"(parámetro) {s.Nombre}: {tipo}",
            "variable del bucle" => $"(variable del bucle) {s.Nombre}: {tipo}",
            "error capturado" => $"(error capturado) {s.Nombre}",
            "campo estático" => $"static {s.Nombre}: {tipo}",
            _ => $"let {s.Nombre}: {tipo}"
        };
        var que = Limpia(s.Tipo) switch
        {
            "int" => "Número entero.", "float" => "Número decimal.", "num" => "Número.", "str" => "Texto. Tiene métodos como .mayus(), .dividir(sep), .reemplazar(a, b)…",
            "bool" => "Verdadero o falso.",
            "list" => (elem != "any" ? $"Lista de elementos {Mostrar(elem)}." : "Lista.") + " Métodos: .agregar(x), .filtrar(fn), .mapear(fn), .ordenar()…",
            "rango" => "Rango de enteros (inicio..fin, sin incluir el fin). Métodos: .contiene(x), .lista(), .longitud().",
            "dict" => "Diccionario clave → valor. Métodos: .claves(), .obtener(k, defecto), .tiene(k)…", "null" => "Sin valor (null).",
            "fn" => "Función guardada en una variable.", "any" => "Tipo dinámico: Nexo no puede saber qué guarda hasta ejecutar.",
            "error" => "El error capturado: e.mensaje tiene el texto.",
            _ => CatalogoNexo.Buscar(Limpia(tipo)) is { } dt ? dt.Que : $"Objeto de la clase {tipo}."
        };
        return firma + TarjetaHover.Sep + que + $"\nDeclarada en la línea {linea}." + (s.Constante && s.Detalle == "constante" ? " Es constante: no puede cambiar." : "") + TarjetaHover.Sep;
    }

    private static string Describir(Simbolo s)
    {
        var tipo = s.Tipo switch
        {
            "any" => "tipo dinámico (any)", "fn" => "función", "clase" => "clase", "módulo" => "módulo",
            var x when x.StartsWith("instancia ") => "objeto de la clase " + x[10..],
            "error" => "error capturado", var x => x
        };
        return s.Detalle.StartsWith("función") || s.Detalle.StartsWith("módulo") || s.Detalle.StartsWith("importado") || s.Detalle == "clase" || s.Detalle == "interfaz"
            ? $"{s.Detalle}" : $"{s.Detalle} «{s.Nombre}»: {tipo}";
    }

    // =====================================================================
    //  IAsistenteCodigo
    // =====================================================================

    public List<TokenColor> Colorear(string texto)
    {
        var r = new List<TokenColor>();
        var t = Escanear(texto);
        var a = AnalizarTodo(t, texto);
        for (var i = 0; i < t.Count; i++)
        {
            var x = t[i];
            // dentro de las {expresiones} de una f-string el resaltado base lo pinta todo como texto: aquí se pinta como código
            if (x.EnFString && x.Tipo is K.Num or K.Sym)
            {
                r.Add(new TokenColor(x.Ini, x.Len, x.Tipo == K.Num ? ColorNumero : ColorCodigo));
                continue;
            }
            if (x.Tipo == K.Kw)
            {
                // palabras reservadas: solo la tarjeta de ayuda (el color lo pone el resaltado base, salvo en las f-strings)
                var colorKw = x.Texto is "true" or "false" or "null" ? ColorLiteral : ColorClave;
                if (x.Texto == "self" && a.ClaseEn(x.Ini) is { } cs)
                    r.Add(new TokenColor(x.Ini, x.Len, ColorTipo["instancia"], $"self: {cs}" + TarjetaHover.Sep + $"El propio objeto de la clase {cs} dentro de sus métodos." + TarjetaHover.Sep, SoloAyuda: !x.EnFString));
                else if (CatalogoNexo.Buscar("kw." + x.Texto) is { } dk)
                    r.Add(new TokenColor(x.Ini, x.Len, x.EnFString ? colorKw : ColorTipo["any"], dk.Tarjeta(), SoloAyuda: !x.EnFString));
                else if (x.EnFString)
                    r.Add(new TokenColor(x.Ini, x.Len, colorKw));
                continue;
            }
            if (x.Tipo != K.Id) continue;
            var anterior = i > 0 ? Previo(t, i) : -1;
            var trasPunto = anterior >= 0 && t[anterior].Tipo == K.Sym && t[anterior].Texto is "." or "?.";
            if (trasPunto)
            {
                var llamada = i + 1 < t.Count && t[i + 1].Texto == "(" && t[i + 1].Dentro == x.Dentro;
                var tipoObj = TipoAntesDelPunto(t, i, a);
                var clave = tipoObj is null ? null : Limpia(tipoObj) + "." + x.Texto;
                var doc = tipoObj is null ? null : DocMiembro(Limpia(tipoObj), x.Texto, a);
                var tipoMiembro = tipoObj is not null && Miembros(Limpia(tipoObj)).TryGetValue(x.Texto, out var tm) ? tm : null;
                var color = tipoMiembro is not null && ColorTipo.TryGetValue(tipoMiembro, out var cm) ? cm : llamada ? ColorTipo["fn"] : ColorTipo["any"];
                string ayuda;
                if (doc is not null) ayuda = doc.Tarjeta();
                else if (tipoObj is not null && tipoMiembro is not null) ayuda = $"{tipoObj}.{x.Texto}" + TarjetaHover.Sep + $"Miembro del módulo {tipoObj} ({tipoMiembro}).";
                else ayuda = (llamada ? $"{x.Texto}(…)" : x.Texto) + TarjetaHover.Sep +
                             (tipoObj is null ? "Nexo no sabe de qué tipo es el objeto de la izquierda hasta ejecutar (anota su tipo con «let x: Tipo» para ver la ayuda)."
                                              : $"{(llamada ? "Método" : "Campo")} de {Mostrar(tipoObj)}.");
                r.Add(new TokenColor(x.Ini, x.Len, color, ayuda));
                continue;
            }
            if (Tipos.Contains(x.Texto) && i > 0 && t[i - 1].Texto is ":" or "->" or "[" or "|")
            { r.Add(new TokenColor(x.Ini, x.Len, ColorTipo["clase"], $"tipo {x.Texto}" + TarjetaHover.Sep + TipoTexto(x.Texto) + TarjetaHover.Sep)); continue; }
            if (x.Texto == "self" && a.ClaseEn(x.Ini) is { } claseSelf)
            {
                // self es un identificador para el Lexer: dentro de la clase es el propio objeto
                r.Add(new TokenColor(x.Ini, x.Len, ColorTipo["instancia"], $"self: {claseSelf}" + TarjetaHover.Sep + $"El propio objeto de la clase {claseSelf} dentro de sus métodos." + TarjetaHover.Sep));
                continue;
            }
            if (a.Local(x.Texto, x.Ini) is { } loc)
            {
                // parámetro de una fn anónima o variable de comprensión / for: tapa a la global del mismo nombre
                var sl = new Simbolo(x.Texto, loc.Tipo, loc.Tipo, false, loc.Declarado, loc.Detalle);
                r.Add(new TokenColor(x.Ini, x.Len, Pintura(sl), Tarjeta(sl, a)));
                continue;
            }
            if (a.Simbolos.TryGetValue(x.Texto, out var s))
            {
                r.Add(new TokenColor(x.Ini, x.Len, Pintura(s), Tarjeta(s, a), Negrita: s.Constante && s.Tipo is not ("clase" or "módulo" or "fn")));
                continue;
            }
            if (Globales().Contains(x.Texto) || Parser.ModulosEstandar.Contains(x.Texto))
            {
                var esClase = char.IsUpper(x.Texto[0]);
                var doc = CatalogoNexo.Buscar(x.Texto);
                r.Add(new TokenColor(x.Ini, x.Len, Parser.ModulosEstandar.Contains(x.Texto) ? ColorTipo["módulo"] : esClase ? ColorTipo["clase"] : ColorTipo["fn"],
                    doc?.Tarjeta() ?? (esClase ? $"class {x.Texto}" + TarjetaHover.Sep + "Clase incluida en Nexo." : $"{x.Texto}(…)" + TarjetaHover.Sep + "Función incluida en Nexo.")));
            }
        }
        return r;
    }

    private static string TipoTexto(string tipo) => tipo switch
    {
        "int" => "Número entero (…, -1, 0, 1, 2, …).", "float" => "Número decimal (3.14).", "str" => "Texto entre comillas.", "bool" => "true o false.",
        "list" => "Lista ordenada de valores: [1, 2, 3].", "dict" => "Diccionario clave → valor: {\"id\": 1}.", "null" => "Ausencia de valor.",
        "any" => "Cualquier tipo.", "num" => "int o float.", "void" => "La función no devuelve nada.", "fn" => "Una función.", _ => ""
    };

    public List<Diagnostico> Diagnosticar(string texto)
    {
        var res = new List<Diagnostico>();
        var lineas = InicioLineas(texto);
        // 1) errores reales del analizador de Nexo (sintaxis y características bloqueadas)
        try
        {
            foreach (var e in Nexo.Nexo.Analizar(texto, _permitidos(), _archivo))
            {
                var off = Offset(lineas, e.Linea, e.Columna, texto.Length);
                var len = 1;
                while (off + len < texto.Length && (char.IsLetterOrDigit(texto[off + len]) || texto[off + len] == '_') && char.IsLetterOrDigit(texto[off])) len++;
                res.Add(new Diagnostico(off, len, Gravedad.Error, e.Mensaje));
            }
        }
        catch { /* el análisis nunca rompe el editor */ }

        var t = Escanear(texto);
        var a = AnalizarTodo(t, texto);
        foreach (var (tok, msg) in a.Errores) res.Add(new Diagnostico(tok.Ini, tok.Len, Gravedad.Error, msg));
        foreach (var (tok, msg) in a.ErroresImport) res.Add(new Diagnostico(tok.Ini, tok.Len, Gravedad.Error, msg));
        var profundidad = 0;

        var globales = Globales();
        var usos = new Dictionary<string, int>();
        for (var i = 0; i < t.Count; i++)
        {
            var x = t[i];
            if (x.Tipo == K.Sym) { if (x.Texto is "(" or "[") profundidad++; else if (x.Texto is ")" or "]") profundidad = Math.Max(0, profundidad - 1); }
            if (x.Tipo != K.Id) continue;
            if (i > 0 && Previo(t, i) is var ant && ant >= 0 && t[ant].Tipo == K.Sym && t[ant].Texto is "." or "?.") continue;
            if (a.Declaraciones.Contains(x.Ini) || a.EnUse(x.Ini) || x.Texto == "_") continue;
            // argumentos con nombre: Campo.texto(unico=true), csv.leer(ruta, separador=";")
            if (profundidad > 0 && i + 1 < t.Count && t[i + 1].Texto == "=") continue;
            usos[x.Texto] = usos.GetValueOrDefault(x.Texto) + 1;
            var sigT = i + 1 < t.Count ? t[i + 1] : null;
            var prev = i > 0 ? t[i - 1] : null;
            // nombres de tipos, claves de diccionario y argumentos con nombre
            if (prev is { Texto: ":" or "->" or "|" or "[" } && (Tipos.Contains(x.Texto) || char.IsUpper(x.Texto[0]))) continue;
            if (sigT is { Texto: ":" }) continue;

            if (a.Simbolos.TryGetValue(x.Texto, out var s))
            {
                // reasignar una constante
                if (s.Constante && s.Tipo is not ("clase" or "módulo" or "fn") && sigT is { Texto: "=" or "+=" or "-=" or "*=" or "/=" } && !(prev is { Texto: "let" or "const" }))
                    res.Add(new Diagnostico(x.Ini, x.Len, Gravedad.Error, $"«{x.Texto}» es una constante: no se puede cambiar su valor."));
                continue;
            }
            if (globales.Contains(x.Texto) || Parser.ModulosEstandar.Contains(x.Texto)) continue;
            var p = Textos.Parecida(x.Texto, a.Simbolos.Keys.Concat(globales));
            res.Add(new Diagnostico(x.Ini, x.Len, Gravedad.Aviso, p is not null
                ? $"«{x.Texto}» no está declarada. ¿Quisiste decir «{p}»?"
                : $"«{x.Texto}» no está declarada: decláralo antes con let (o impórtalo con use). Al ejecutar dará ErrorNombre."));
        }
        // 2) variables que no se usan
        foreach (var s in a.Simbolos.Values.Where(s => s.Detalle is "variable" && !s.Nombre.StartsWith('_') && !usos.ContainsKey(s.Nombre)))
            res.Add(new Diagnostico(s.Declarado, s.Nombre.Length, Gravedad.Sugerencia, $"La variable «{s.Nombre}» se declara pero no se usa."));
        // 3) secretos escritos en el código: contraseña dentro de una URL de conexión
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(texto, @"[a-z]+://[^\s:/@""']+:[^\s@""']+@[^\s""']+"))
        {
            if (Textos.EnLiteralOComentario(texto, m.Index) is false) continue;
            var inicioLinea = texto.LastIndexOf('\n', Math.Max(0, m.Index - 1)) + 1;
            if (texto.AsSpan(inicioLinea, m.Index - inicioLinea).TrimStart().StartsWith("//")) continue;
            res.Add(new Diagnostico(m.Index, m.Length, Gravedad.Aviso,
                "Secreto en el código: esta URL lleva la contraseña y acabará en el repositorio. Ponla en .env (DB_URL=…) y léela con entorno.requerir(\"DB_URL\")."));
        }
        return res;
    }

    public string? Sugerir(string texto, int cursor)
    {
        var (lista, palabra) = CandidatasEn(texto, cursor);
        // el texto difuminado completa lo que ya se ha escrito; justo tras el «.» el editor muestra la lista
        return palabra.Length == 0 || lista.Count == 0 ? null : lista[0][palabra.Length..];
    }

    /// <summary>Todas las opciones de autocompletado en el cursor (métodos tras «.», o nombres), ya filtradas por lo escrito.</summary>
    public IReadOnlyList<string> Candidatas(string texto, int cursor) => CandidatasEn(texto, cursor).Lista;

    private (List<string> Lista, string Palabra) CandidatasEn(string texto, int cursor)
    {
        try
        {
            cursor = Math.Clamp(cursor, 0, texto.Length);
            var (palabra, ini) = Textos.PalabraAntes(texto, cursor);
            if (palabra.Length > 0 && char.IsDigit(palabra[0])) return (new(), palabra);
            var t = Escanear(texto);
            // dentro de un texto o comentario no se sugiere nada… salvo en las {expresiones} de una f-string, que son código
            if (Textos.EnLiteralOComentario(texto, cursor, hashComenta: true) &&
                !t.Any(z => z.EnFString && z.Tipo != K.Str && z.Ini < cursor && cursor <= z.Fin()))
                return (new(), palabra);
            List<string> Filtrar(IEnumerable<string> nombres) =>
                nombres.Where(n => n.Length > palabra.Length && n.StartsWith(palabra, StringComparison.OrdinalIgnoreCase)).Distinct().ToList();
            // ¿receptor.palabra? el «.» puede estar en otra línea (cadenas de llamadas partidas) y dentro de una f-string
            var punto = ini > 0 ? t.FindLastIndex(z => z.Tipo == K.Sym && z.Texto is "." or "?." && z.Fin() == ini) : -1;
            if (punto >= 0)
            {
                var a = AnalizarTodo(t, texto);
                var receptor = TipoReceptor(t, punto, a);
                return (receptor is null ? new() : Filtrar(MiembrosDe(receptor, a).OrderBy(n => n, StringComparer.Ordinal)), palabra);
            }
            if (palabra.Length == 0) return (new(), palabra);
            var an = AnalizarTodo(t, texto);
            var candidatas = an.Simbolos.Keys.Where(k => k != palabra).OrderBy(k => k.Length)
                .Concat(Lexer.PalabrasReservadas.OrderBy(k => k.Length))
                .Concat(Globales().OrderBy(k => k.Length))
                .Concat(Parser.ModulosEstandar);
            return (Filtrar(candidatas), palabra);
        }
        catch { return (new(), ""); } // el autocompletado nunca rompe el editor
    }

    // =====================================================================

    private static List<int> InicioLineas(string s)
    {
        var l = new List<int> { 0 };
        for (var i = 0; i < s.Length; i++) if (s[i] == '\n') l.Add(i + 1);
        return l;
    }

    private static int Offset(List<int> lineas, int linea, int col, int largo)
    {
        if (linea <= 0) return 0;
        var baseOff = lineas[Math.Min(linea - 1, lineas.Count - 1)];
        return Math.Clamp(baseOff + Math.Max(0, col - 1), 0, Math.Max(0, largo - 1));
    }
}
