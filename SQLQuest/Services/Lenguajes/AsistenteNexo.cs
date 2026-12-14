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

    private static readonly HashSet<string> Tipos = new() { "int", "float", "str", "bool", "null", "list", "dict", "fn", "any", "num", "void", "rango" };

    private sealed record Simbolo(string Nombre, string Tipo, string Clase, bool Constante, int Declarado, string Detalle)
    {
        /// <summary>El tipo lo escribió el programador (let x: int): el intérprete lo comprueba en cada asignación.</summary>
        public bool Anotado { get; init; }
        /// <summary>La anotación lleva «?» (admite null).</summary>
        public bool Nulable { get; init; }
        /// <summary>Firma si es una función con nombre del propio código.</summary>
        public Firma? Fn { get; init; }
    }

    /// <summary>Parámetro de una función o método del propio código (Tipo normalizado: «int», «instancia Cuenta»…).</summary>
    private sealed record Param(string Nombre, string Tipo, bool Anotado, bool Nulable, bool ConDefecto, bool Variadico);

    /// <summary>
    /// Firma de una fn con nombre. <see cref="Retorno"/> es null si no se anota (y «void» si se anota así).
    /// <see cref="CuerpoIni"/>/<see cref="CuerpoFin"/> son índices de token de sus llaves (-1 si no tiene cuerpo: métodos de interfaz).
    /// </summary>
    private sealed record Firma(string Nombre, List<Param> Params, string? Retorno, bool RetornoNulable, bool EsMetodo, bool Estatico, int CuerpoIni, int CuerpoFin);

    /// <summary>Campo o método declarado en el cuerpo de una clase (o campo creado con self.x = … en sus métodos).</summary>
    private sealed record Miembro(string Nombre, string Tipo, bool Anotado, bool Nulable, bool Estatico, bool Const, bool Priv, int Declarado, Firma? Fn);

    /// <summary>Lo que se sabe de una clase o interfaz del propio código (o importada de otro archivo del proyecto).</summary>
    private sealed class ClaseInfo
    {
        public string Nombre = "";
        public bool Interfaz;
        public readonly List<string> Implementa = new();
        public readonly Dictionary<string, Miembro> Miembros = new();
    }

    /// <summary>Declaración con tipo anotado cuyo valor inicial se comprueba al final del análisis.</summary>
    private sealed record DeclTipada(T Nombre, int Anot, string Tipo, bool Nulable, int Valor, string Que, bool ExigeValor);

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
        /// <summary>Ruta del archivo dentro del proyecto («migraciones/2024_crear.nx»); "" si no se sabe.</summary>
        public string Archivo = "";
        /// <summary>Es un archivo de una app Forja (app/, rutas/, migraciones/…).</summary>
        public bool Forja;
        public readonly Dictionary<string, Simbolo> Simbolos = new();
        public readonly Dictionary<string, string> Retornos = new();
        public readonly HashSet<string> Modulos = new();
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

        // ───────── estructura de bloques (como el intérprete: cada { … } de código abre un ámbito nuevo) ─────────

        /// <summary>Para cada token, el índice de la «{» del bloque de código más interior que lo contiene (-1: nivel superior).</summary>
        public int[] Bloque = Array.Empty<int>();
        /// <summary>«{» de bloque de código → su «}» (t.Count si no se cierra).</summary>
        public readonly Dictionary<int, int> Cierres = new();
        /// <summary>«{» → 'C' cuerpo de clase, 'F' cuerpo de función (con nombre o anónima), 'B' cualquier otro bloque.</summary>
        public readonly Dictionary<int, char> TipoBloque = new();
        /// <summary>«{» → «{» del bloque que lo contiene (-1 si está en el nivel superior).</summary>
        public readonly Dictionary<int, int> PadreBloque = new();
        /// <summary>Token «fn» → «{» de su cuerpo.</summary>
        public readonly Dictionary<int, int> CuerpoDeFn = new();
        /// <summary>«{» de un cuerpo de clase → token con el nombre de la clase.</summary>
        public readonly Dictionary<int, int> NombreDeClase = new();

        public char Tipo(int bloque) => bloque >= 0 && TipoBloque.TryGetValue(bloque, out var k) ? k : '\0';

        /// <summary>«{» del cuerpo de función más interior que contiene el token (-1 si ninguno).</summary>
        public int FnEnvolvente(int tok)
        {
            for (var b = tok >= 0 && tok < Bloque.Length ? Bloque[tok] : -1; b >= 0; b = PadreBloque.GetValueOrDefault(b, -1))
                if (Tipo(b) == 'F') return b;
            return -1;
        }

        // ───────── clases, firmas y declaraciones con tipo ─────────

        public readonly Dictionary<string, ClaseInfo> ClasesInfo = new();
        /// <summary>Todas las fn con nombre del archivo (funciones, funciones locales y métodos) con su clase si son métodos.</summary>
        public readonly List<(Firma F, string? Clase)> Firmas = new();
        /// <summary>Posición del nombre de un campo/método en el cuerpo de su clase → (clase, miembro), para colorearlo.</summary>
        public readonly Dictionary<int, (string Clase, Miembro M)> MiembroEn = new();
        /// <summary>Índices de token de los nombres de tipo escritos en anotaciones (para avisar de tipos desconocidos).</summary>
        public readonly HashSet<int> Anotaciones = new();
        public readonly List<DeclTipada> Tipadas = new();
        /// <summary>Campos sin anotar con valor inicial: su tipo se infiere al final, cuando ya se conocen todos los nombres.</summary>
        public readonly List<(string Clase, string Campo, int Valor)> CamposSinTipo = new();

        /// <summary>
        /// Nombres con ámbito propio: parámetros, variables declaradas dentro de un bloque, variables de las comprensiones
        /// y de los bucles for, y errores capturados. Valen en [Ini, Fin] y tapan a la variable global del mismo nombre
        /// (fn(c) => c["saldo"] no es la conexión «c»).
        /// </summary>
        private readonly Dictionary<string, List<(int Ini, int Fin, Simbolo S)>> _locales = new();

        public void AgregarLocal(int ini, int fin, Simbolo s)
        {
            if (!_locales.TryGetValue(s.Nombre, out var l)) _locales[s.Nombre] = l = new();
            l.Add((ini, fin, s));
            if (s.Declarado >= 0) Declaraciones.Add(s.Declarado);
        }

        public void AgregarLocal(int ini, int fin, string nombre, string tipo, int declarado, string detalle) =>
            AgregarLocal(ini, fin, new Simbolo(nombre, tipo, tipo.StartsWith("instancia") ? "instancia" : tipo, false, declarado, detalle));

        /// <summary>El nombre local más interior visible en <paramref name="pos"/>, o null.</summary>
        public Simbolo? Local(string nombre, int pos)
        {
            if (!_locales.TryGetValue(nombre, out var lista)) return null;
            (int Ini, int Fin, Simbolo S)? mejor = null;
            foreach (var l in lista)
                if (pos >= l.Ini && pos <= l.Fin && (mejor is null || l.Ini >= mejor.Value.Ini)) mejor = l;
            return mejor?.S;
        }

        /// <summary>Lo que significa <paramref name="nombre"/> en <paramref name="pos"/>: el local más interior o, si no hay, el global.</summary>
        public Simbolo? Resolver(string nombre, int pos) => Local(nombre, pos) ?? Simbolos.GetValueOrDefault(nombre);

        /// <summary>Nombres locales visibles en <paramref name="pos"/> (para el autocompletado).</summary>
        public IEnumerable<string> VisiblesEn(int pos) =>
            _locales.Where(kv => kv.Value.Any(l => pos >= l.Ini && pos <= l.Fin)).Select(kv => kv.Key);

        /// <summary>Todas las variables locales declaradas (para avisar de las que no se usan).</summary>
        public IEnumerable<Simbolo> TodosLocales => _locales.Values.SelectMany(l => l.Select(x => x.S));

        public string? ClaseEn(int pos) => Clases.Where(c => pos >= c.Ini && pos < c.Fin).Select(c => c.Clase).LastOrDefault();
        public int Linea(int pos) { var l = Lineas.BinarySearch(pos); return (l >= 0 ? l : ~l - 1) + 1; }
    }

    /// <summary>Tokens tras los que una «{» abre un diccionario (está en una expresión), no un bloque de código.</summary>
    private static readonly HashSet<string> AntesDeExpresion = new()
    {
        "=", "(", ",", "[", ":", "return", "??", "or", "and", "not", "in", "+", "-", "*", "/", "%", "==", "!=", "<", ">", "<=", ">=",
        "+=", "-=", "*=", "/=", "%=", "??=", "**", "&&", "||", "!", "..", "..=", "div", "throw", "if",
        ".", // use a.b.{X, Y}
    };

    /// <summary>
    /// Estructura de bloques del código, como la ve el intérprete: qué «{» abre el cuerpo de una clase, de una función o
    /// un bloque (if, while, for, try…), cuál es un diccionario, y en qué bloque cae cada token.
    /// </summary>
    private static void Estructura(List<T> t, Analisis a)
    {
        a.Bloque = new int[t.Count];
        var pila = new List<(int Abre, bool Codigo)>();
        var codigo = new Stack<int>();
        var cuerpos = new Dictionary<int, int>(); // «{» → token «fn»
        var claseAbierta = -1;                   // token con el nombre de la clase cuya «{» aún no ha llegado
        int Anterior(int k) { for (k--; k >= 0; k--) if (t[k].Dentro < 0) return k; return -1; }
        for (var i = 0; i < t.Count; i++)
        {
            var x = t[i];
            a.Bloque[i] = codigo.Count > 0 ? codigo.Peek() : -1;
            if (x.Dentro >= 0) continue; // las {expresiones} de las f-strings no abren bloques
            if (x.Tipo == K.Kw && x.Texto is "class" or "interface" && i + 1 < t.Count && t[i + 1].Tipo == K.Id) claseAbierta = i + 1;
            else if (x.Tipo == K.Kw && x.Texto == "fn")
            {
                // fn [nombre] ( … ) [-> Tipo[…][?]] {  → esa «{» es el cuerpo
                var j = i + 1;
                if (j < t.Count && t[j].Tipo == K.Id) j++;
                if (j < t.Count && t[j].Texto == "(")
                {
                    j = CierreAdelante(t, j) + 1;
                    if (j < t.Count && t[j].Texto == "->")
                    {
                        j += 2;
                        if (j < t.Count && t[j].Texto == "[") j = CierreAdelante(t, j) + 1;
                        if (j < t.Count && t[j].Texto == "?") j++;
                    }
                    if (j < t.Count && t[j].Texto == "{") { cuerpos[j] = i; a.CuerpoDeFn[i] = j; }
                }
            }
            else if (x.Tipo == K.Sym && x.Texto == "{")
            {
                char tipo;
                if (claseAbierta >= 0) { tipo = 'C'; a.NombreDeClase[i] = claseAbierta; claseAbierta = -1; }
                else if (cuerpos.ContainsKey(i)) tipo = 'F';
                else
                {
                    var p = Anterior(i);
                    var prev = p >= 0 ? t[p] : null;
                    // tras un nombre, un literal, «)» o «]» viene el bloque de un if/while/for/match (if x == "a" { … })
                    if (prev is null || prev.Tipo is K.Id or K.Str or K.Num) tipo = 'B';
                    else if (prev.Texto == "else") tipo = Anterior(p) is var pp && pp >= 0 && t[pp].Texto == "}" ? 'B' : 'D';
                    else if (prev.Texto == "=>") tipo = EsBloqueTrasFlecha(t, i) ? 'B' : 'D';
                    else tipo = AntesDeExpresion.Contains(prev.Texto) && prev.Tipo is K.Sym or K.Kw ? 'D' : 'B';
                }
                pila.Add((i, tipo != 'D'));
                if (tipo != 'D')
                {
                    a.TipoBloque[i] = tipo;
                    a.PadreBloque[i] = codigo.Count > 0 ? codigo.Peek() : -1;
                    a.Cierres[i] = t.Count;
                    codigo.Push(i);
                }
            }
            else if (x.Tipo == K.Sym && x.Texto == "}" && pila.Count > 0)
            {
                var (abre, esCodigo) = pila[^1];
                pila.RemoveAt(pila.Count - 1);
                if (esCodigo)
                {
                    a.Cierres[abre] = i;
                    if (codigo.Count > 0) codigo.Pop();
                }
            }
        }
    }

    /// <summary>«=> {»: bloque si dentro hay un «;» o una «{» antes que un «:» (brazo de match), diccionario si no.</summary>
    private static bool EsBloqueTrasFlecha(List<T> t, int abre)
    {
        var cierra = CierreAdelante(t, abre);
        var prof = 0;
        for (var q = abre + 1; q < cierra; q++)
        {
            if (t[q].Dentro != t[abre].Dentro || t[q].Tipo != K.Sym) continue;
            var s = t[q].Texto;
            if (prof == 0 && s == ";") return true;
            if (prof == 0 && s == ":") return false;
            if (prof == 0 && s == "{") return true;
            if (s is "(" or "[" or "{") prof++;
            else if (s is ")" or "]" or "}") prof--;
        }
        return cierra > abre + 1 && t[abre + 1].Tipo == K.Kw;
    }

    /// <summary>Fin (posición de texto) del bloque «{» <paramref name="abre"/>: el inicio de su «}», o int.MaxValue si no se cierra.</summary>
    private static int FinBloque(List<T> t, Analisis a, int abre) =>
        a.Cierres.TryGetValue(abre, out var c) && c < t.Count ? t[c].Ini : int.MaxValue;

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
                if (clase is not null && finFirma - 1 < t.Count && t[finFirma - 2].Texto == "->" && t[finFirma - 1].Texto != "void")
                    a.Retornos[clase + "." + nombre] = Anotacion(t, finFirma - 1, a, out _);
            }
        }
    }

    /// <summary>Resuelve un «use» del proyecto: (ruta del archivo, análisis del archivo, nombre buscado dentro o null si es el módulo entero).</summary>
    private delegate (string Ruta, Analisis? Mod, string? Simbolo)? Resolutor(List<string> ruta, bool desdeLista);

    /// <summary>Nombres que Forja mete en los archivos de una app (como hace ForjaApp.CargarInterno).</summary>
    private static readonly (string Nombre, string Tipo)[] InyectadosForja =
        { ("Ruta", "clase"), ("respuesta", "módulo"), ("Comando", "clase"), ("Controlador", "clase"), ("Modelo", "clase"), ("Campo", "clase") };

    private Analisis AnalizarTodo(List<T> t, string texto) => Analizar(t, texto, ResolverUse, EsArchivoForja(), _archivo.Replace('\\', '/'));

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
            var an = Analizar(Escanear(src), src, null, rel.StartsWith("app/") || rel.StartsWith("rutas/") || rel.StartsWith("config/") || rel.StartsWith("migraciones/") || rel.StartsWith("semillas/"), rel);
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
        // clases del archivo importado: sus campos y métodos (y los de sus padres) para comprobar tipos y llamadas
        foreach (var (k, v) in mod.ClasesInfo) a.ClasesInfo.TryAdd(k, v);
        if (alias is not null && mod.ClasesInfo.TryGetValue(nombre, out var ci)) a.ClasesInfo.TryAdd(alias, ci);
    }

    private static Analisis Analizar(List<T> t, string texto = "", Resolutor? resolver = null, bool forja = false, string archivo = "")
    {
        var a = new Analisis { Archivo = archivo, Forja = forja };
        Estructura(t, a);
        DocumentarUsuario(texto, t, a);
        if (forja)
            foreach (var (n, tipo) in InyectadosForja)
                a.Simbolos[n] = new Simbolo(n, tipo, tipo, true, -1, tipo == "clase" ? "clase" : "módulo «respuesta» de Forja");
        void DeclararGlobal(T tok, Simbolo s)
        {
            a.Declaraciones.Add(tok.Ini);
            if (!a.Simbolos.ContainsKey(tok.Texto) || a.Simbolos[tok.Texto].Tipo == "any" && s.Tipo != "any")
                a.Simbolos[tok.Texto] = s;
        }
        void Declarar(T tok, string tipo, string clase, bool constante, string detalle) =>
            DeclararGlobal(tok, new Simbolo(tok.Texto, tipo, clase, constante, tok.Ini, detalle));
        // campos y métodos de las clases (antes que el resto: el código de arriba puede usar clases definidas abajo)
        RecogerClases(t, a);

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
                {
                    if (i + 1 >= t.Count || t[i + 1].Tipo != K.Id) break;
                    var bloque = a.Bloque[i];
                    if (a.Tipo(bloque) == 'C') break; // const de una clase: es un miembro (RecogerClases)
                    var nombre = t[i + 1];
                    var j = i + 2;
                    string? tipoAnot = null;
                    var nulable = false; var idxAnot = -1;
                    if (j < t.Count && t[j].Texto == ":" && j + 1 < t.Count) { idxAnot = j + 1; tipoAnot = Anotacion(t, j + 1, a, out j, out nulable); }
                    var valor = j < t.Count && t[j].Texto == "=" ? j + 1 : -1;
                    var inferido = valor >= 0 ? Inferir(t, valor, a) : "any";
                    // con anotación manda la anotación, pero si la inferencia sabe el tipo de los elementos se conserva (list → list[dict])
                    var tipo = tipoAnot is null ? inferido : tipoAnot == "list" && inferido.StartsWith("list[") ? inferido : tipoAnot;
                    var esConst = x.Texto == "const";
                    if (tipoAnot is not null)
                        a.Tipadas.Add(new DeclTipada(nombre, idxAnot, tipoAnot, nulable, valor, esConst ? "constante" : "variable", !esConst));
                    var clase = tipo is "clase" or "fn" or "módulo" ? tipo : tipo.StartsWith("instancia") ? "instancia" : tipo;
                    var sim = new Simbolo(nombre.Texto, tipo, clase, esConst, nombre.Ini, esConst ? "constante" : "variable")
                        { Anotado = tipoAnot is not null and not "any", Nulable = nulable };
                    // en el nivel superior es global; dentro de un bloque vale desde aquí hasta su «}» (como Entorno en el intérprete)
                    if (bloque < 0) DeclararGlobal(nombre, sim);
                    else a.AgregarLocal(nombre.Ini, FinBloque(t, a, bloque), sim);
                    break;
                }
                case "fn":
                {
                    if (LeerFirma(t, i, a) is not { } lf) break;
                    var bloque = a.Bloque[i];
                    var enClase = a.Tipo(bloque) == 'C';
                    var firma = lf.F;
                    if (lf.Nombre is { } nombre)
                    {
                        // los parámetros valen dentro del cuerpo
                        var finCuerpo = firma.CuerpoIni >= 0 ? FinBloque(t, a, firma.CuerpoIni) : -1;
                        var claseFn = enClase ? t[a.NombreDeClase[bloque]].Texto : null;
                        var indice = 0;
                        foreach (var (tok, p) in lf.Params)
                        {
                            var n = indice++;
                            if (finCuerpo < 0) { a.Declaraciones.Add(tok.Ini); continue; }
                            var tipoP = p.Variadico ? "list"
                                      : !p.Anotado && p.Tipo == "any" && TipoForja(a, nombre.Texto, claseFn, n, lf.Params.Count) is { } tf ? tf : p.Tipo;
                            a.AgregarLocal(tok.Ini, finCuerpo, new Simbolo(p.Nombre, tipoP, tipoP.StartsWith("instancia") ? "instancia" : tipoP, false, tok.Ini, "parámetro")
                                { Anotado = p.Anotado && !p.Variadico && p.Tipo != "any", Nulable = p.Nulable });
                        }
                        a.Firmas.Add((firma, enClase ? t[a.NombreDeClase[bloque]].Texto : null));
                        if (enClase) { a.Declaraciones.Add(nombre.Ini); break; } // método: es un miembro de su clase, no un nombre global
                        var ret = firma.Retorno is null ? "" : " → " + Mostrar(firma.Retorno);
                        var sim = new Simbolo(nombre.Texto, "fn", "fn", false, nombre.Ini, $"función {nombre.Texto}({string.Join(", ", firma.Params.Select(z => z.Nombre))}){ret}") { Fn = firma };
                        if (bloque < 0)
                        {
                            DeclararGlobal(nombre, sim);
                            if (firma.Retorno is { } rt) a.Retornos[nombre.Texto] = rt == "void" ? "null" : rt;
                        }
                        else a.AgregarLocal(t[bloque].Ini, FinBloque(t, a, bloque), sim); // función local: visible en su bloque
                    }
                    else if (lf.Params.Count > 0)
                        ParametrosLambda(t, i, lf.Cierre, lf.Params.Select(z => (z.Tok, z.P.Tipo, z.P.Anotado)).ToList(), a);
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
                    while (j < t.Count && t[j].Tipo == K.Id) { vars.Add(t[j]); a.Declaraciones.Add(t[j].Ini); j++; if (j < t.Count && t[j].Texto == ",") j++; else break; }
                    if (vars.Count == 0) break;
                    // valen dentro del bucle (o de los corchetes de la comprensión); si aún no hay bloque, como globales
                    if (!(j < t.Count && t[j].Es("in") && VariablesFor(t, i, j, vars, a)))
                        foreach (var v in vars) Declarar(v, "any", "any", false, "variable del bucle");
                    break;
                }
                case "catch":
                {
                    var j = i + 1;
                    if (j < t.Count && t[j].Texto == "(") j++;
                    // catch ErrorX e { … } / catch e { … } / catch ErrorX { … } / catch A | B as e { … }
                    var conAs = j; while (conAs < t.Count && t[conAs].Texto is not ("{" or "as")) conAs++;
                    var iv = -1;
                    if (conAs + 1 < t.Count && t[conAs].Texto == "as" && t[conAs + 1].Tipo == K.Id) iv = conAs + 1;
                    else if (j + 1 < t.Count && t[j].Tipo == K.Id && t[j + 1].Tipo == K.Id) iv = j + 1;
                    else if (j < t.Count && t[j].Tipo == K.Id && !(char.IsUpper(t[j].Texto[0]) && t[j].Texto.StartsWith("Error"))) iv = j;
                    if (iv < 0) break;
                    var var = t[iv];
                    // vale dentro del bloque del catch
                    var llave = iv + 1;
                    while (llave < t.Count && !(t[llave].Tipo == K.Sym && t[llave].Texto == "{")) llave++;
                    if (llave < t.Count && a.Cierres.ContainsKey(llave))
                        a.AgregarLocal(var.Ini, FinBloque(t, a, llave), new Simbolo(var.Texto, "error", "error", false, var.Ini, "error capturado"));
                    else Declarar(var, "error", "error", false, "error capturado");
                    break;
                }
            }
        }
        CompletarClases(t, a);
        return a;
    }

    private static string NormalizarTipo(string anot, Analisis a) =>
        Tipos.Contains(anot) ? anot : char.IsUpper(anot[0]) ? "instancia " + anot : "any";

    /// <summary>
    /// Tipo de la anotación que empieza en t[j] con la sintaxis de Parser.Tipo: «str», «Cuenta», «list[dict]», «int?»…
    /// <paramref name="fin"/> queda en el token siguiente a la anotación.
    /// </summary>
    private static string Anotacion(List<T> t, int j, Analisis a, out int fin) => Anotacion(t, j, a, out fin, out _);

    private static string Anotacion(List<T> t, int j, Analisis a, out int fin, out bool nulable)
    {
        fin = j + 1;
        nulable = false;
        if (j >= t.Count || t[j].Texto.Length == 0) return "any";
        if (t[j].Tipo == K.Id) a.Anotaciones.Add(j);
        var tipo = NormalizarTipo(t[j].Texto, a);
        if (fin < t.Count && t[fin].Texto == "[")
        {
            var cierra = CierreAdelante(t, fin);
            // tipos de los elementos (list[Cliente], dict[str, int]): también deben existir
            for (var q = fin + 1; q < cierra && q < t.Count; q++)
                if (t[q].Tipo == K.Id && t[q - 1].Texto is "[" or ",") a.Anotaciones.Add(q);
            if (tipo == "list" && fin + 1 < cierra) tipo = Lista(Anotacion(t, fin + 1, a, out _));
            fin = Math.Min(t.Count, cierra + 1);
        }
        if (fin < t.Count && t[fin].Texto == "?") { fin++; nulable = true; }
        return tipo;
    }

    /// <summary>
    /// fn [nombre](p: Tipo = defecto, ...resto) [-> Tipo]: nombre, parámetros con su token, firma y el índice de la «)».
    /// Sirve para funciones, métodos y fn anónimas.
    /// </summary>
    private static (T? Nombre, List<(T Tok, Param P)> Params, Firma F, int Cierre)? LeerFirma(List<T> t, int i, Analisis a)
    {
        var j = i + 1;
        T? nombre = null;
        if (j < t.Count && t[j].Tipo == K.Id) nombre = t[j++];
        if (j >= t.Count || t[j].Texto != "(") return null;
        var cierra = CierreAdelante(t, j);
        var nivel = t[j].Dentro;
        var ps = new List<(T, Param)>();
        var prof = 0;
        for (var k = j; k < cierra && k < t.Count; k++)
        {
            var x = t[k];
            if (x.Dentro != nivel) continue;
            if (x.Tipo == K.Sym && x.Texto is "(" or "[" or "{") { prof++; continue; }
            if (x.Tipo == K.Sym && x.Texto is ")" or "]" or "}") { prof--; continue; }
            if (prof != 1 || x.Tipo != K.Id || t[k - 1].Texto is not ("(" or "," or "...")) continue;
            var anotado = k + 2 < t.Count && t[k + 1].Texto == ":";
            var nulable = false;
            var fin = k + 1;
            var tipo = anotado ? Anotacion(t, k + 2, a, out fin, out nulable)
                     : x.Texto switch { "req" or "solicitud" => "Solicitud", "esquema" => "Esquema", "siguiente" => "fn", _ => "any" };
            ps.Add((x, new Param(x.Texto, tipo, anotado, nulable, fin < t.Count && t[fin].Texto == "=", t[k - 1].Texto == "...")));
        }
        string? ret = null;
        var retNulable = false;
        if (cierra + 2 < t.Count && t[cierra + 1].Texto == "->")
            ret = Anotacion(t, cierra + 2, a, out _, out retNulable);
        var cuerpo = a.CuerpoDeFn.GetValueOrDefault(i, -1);
        var firma = new Firma(nombre?.Texto ?? "fn", ps.Select(p => p.Item2).ToList(), ret, retNulable,
            a.Tipo(a.Bloque[i]) == 'C', i > 0 && t[i - 1].Es("static"), cuerpo, cuerpo >= 0 ? a.Cierres[cuerpo] : -1);
        return (nombre, ps, firma, cierra);
    }

    /// <summary>
    /// Tipo de un parámetro sin anotar que rellena Forja, se llame como se llame (como ForjaApp.Migrar, el middleware y
    /// EjecutarComando): fn subir(self, esquema) de una migración → Esquema; fn manejar(self, req, siguiente) en una app
    /// Forja → Solicitud y fn; fn manejar(self, args) de una clase hija de Comando → list[str]. null si no aplica.
    /// <paramref name="indice"/> cuenta self; <paramref name="total"/> es el número de parámetros con self.
    /// </summary>
    private static string? TipoForja(Analisis a, string funcion, string? clase, int indice, int total)
    {
        var desdeSelf = clase is null ? 0 : 1;          // en un método el primer parámetro es self
        var pos = indice - desdeSelf;
        var args = total - desdeSelf;
        if (pos < 0) return null;
        if (funcion == "subir" && args == 1 && a.Archivo.StartsWith("migraciones/")) return "Esquema";
        if (funcion != "manejar" || clase is null) return null;
        if (args == 1 && EsSubclase(a, clase, "Comando") == true) return "list[str]";
        if (args == 2 && a.Forja) return pos == 0 ? "Solicitud" : "fn";
        return null;
    }

    /// <summary>Índice del «;» que acaba la declaración que empieza en <paramref name="k"/> (sin contar los de dentro de paréntesis o llaves).</summary>
    private static int FinDeclaracion(List<T> t, int k, int hasta)
    {
        var prof = 0; var nivel = t[k].Dentro;
        for (var q = k; q < hasta; q++)
        {
            if (t[q].Dentro != nivel || t[q].Tipo != K.Sym) continue;
            if (t[q].Texto is "(" or "[" or "{") prof++;
            else if (t[q].Texto is ")" or "]" or "}") prof--;
            else if (prof <= 0 && t[q].Texto == ";") return q;
        }
        return hasta - 1;
    }

    /// <summary>
    /// Campos (pub/priv, static, const, con su tipo) y métodos (con su firma) del cuerpo de cada clase o interfaz,
    /// como los lee Parser.Clase.
    /// </summary>
    private static void RecogerClases(List<T> t, Analisis a)
    {
        foreach (var (abre, idxNombre) in a.NombreDeClase)
        {
            var nombre = t[idxNombre].Texto;
            var info = new ClaseInfo { Nombre = nombre, Interfaz = idxNombre > 0 && t[idxNombre - 1].Texto == "interface" };
            var implementa = false;
            for (var k = idxNombre + 1; k < abre; k++)
            {
                if (t[k].Texto == "implements") implementa = true;
                else if (implementa && t[k].Tipo == K.Id && t[k - 1].Texto is "implements" or ",") info.Implementa.Add(t[k].Texto);
            }
            a.ClasesInfo[nombre] = info;
            var cierra = a.Cierres[abre];
            var k2 = abre + 1;
            while (k2 < cierra && k2 < t.Count)
            {
                if (a.Bloque[k2] != abre || t[k2].Dentro >= 0) { k2++; continue; }
                bool priv = false, estatico = false, constante = false;
                if (t[k2].Es("pub")) k2++;
                else if (t[k2].Es("priv")) { priv = true; k2++; }
                if (k2 < cierra && t[k2].Es("static")) { estatico = true; k2++; }
                if (k2 >= cierra) break;
                if (t[k2].Es("fn"))
                {
                    if (LeerFirma(t, k2, a) is { Nombre: { } nm } lf)
                    {
                        var m = new Miembro(nm.Texto, "fn", false, false, estatico, false, priv, nm.Ini, lf.F);
                        info.Miembros[nm.Texto] = m;
                        a.MiembroEn[nm.Ini] = (nombre, m);
                    }
                    var cuerpo = a.CuerpoDeFn.GetValueOrDefault(k2, -1);
                    k2 = cuerpo >= 0 ? a.Cierres[cuerpo] + 1 : FinDeclaracion(t, k2, cierra) + 1; // los métodos de una interfaz no tienen cuerpo
                    continue;
                }
                if (t[k2].Es("const")) { constante = estatico = true; k2++; }
                if (k2 < cierra && t[k2].Tipo == K.Id)
                {
                    var tok = t[k2];
                    var j = k2 + 1;
                    string? tipo = null;
                    var nulable = false; var anot = -1;
                    if (j < cierra && t[j].Texto == ":") { anot = j + 1; tipo = Anotacion(t, j + 1, a, out j, out nulable); }
                    var valor = j < cierra && t[j].Texto == "=" ? j + 1 : -1;
                    var m = new Miembro(tok.Texto, tipo ?? "any", tipo is not null and not "any", nulable, estatico, constante, priv, tok.Ini, null);
                    info.Miembros[tok.Texto] = m;
                    a.MiembroEn[tok.Ini] = (nombre, m);
                    a.Declaraciones.Add(tok.Ini);
                    if (tipo is not null) a.Tipadas.Add(new DeclTipada(tok, anot, tipo, nulable, valor, "campo de " + nombre, false));
                    else if (valor >= 0) a.CamposSinTipo.Add((nombre, tok.Texto, valor));
                    k2 = FinDeclaracion(t, k2, cierra) + 1;
                    continue;
                }
                k2++;
            }
        }
    }

    /// <summary>
    /// Al final del análisis: tipo de los campos sin anotar (por su valor inicial), campos que se crean con self.x = …
    /// en los métodos, y la ayuda de cada campo con su tipo.
    /// </summary>
    private static void CompletarClases(List<T> t, Analisis a)
    {
        void Poner(ClaseInfo info, Miembro m)
        {
            info.Miembros[m.Nombre] = m;
            if (a.MiembroEn.ContainsKey(m.Declarado)) a.MiembroEn[m.Declarado] = (info.Nombre, m);
        }
        foreach (var (clase, campo, valor) in a.CamposSinTipo)
            if (a.ClasesInfo.TryGetValue(clase, out var info) && info.Miembros.TryGetValue(campo, out var m))
                Poner(info, m with { Tipo = Inferir(t, valor, a) });
        for (var k = 0; k + 3 < t.Count; k++)
        {
            if (!(t[k].Texto == "self" && t[k + 1].Texto == "." && t[k + 2].Tipo == K.Id && t[k + 3].Tipo == K.Sym && t[k + 3].Texto == "=")) continue;
            if (a.ClaseEn(t[k].Ini) is not { } clase || !a.ClasesInfo.TryGetValue(clase, out var info)) continue;
            var campo = t[k + 2].Texto;
            var tipo = Inferir(t, k + 4, a);
            if (!info.Miembros.TryGetValue(campo, out var m))
                Poner(info, new Miembro(campo, tipo, false, false, false, false, false, t[k + 2].Ini, null));
            else if (!m.Anotado && m.Fn is null)
                Poner(info, m with { Tipo = Preferir(m.Tipo, tipo) });
        }
        // ayuda de los campos declarados en el cuerpo de las clases de este archivo
        foreach (var (_, idx) in a.NombreDeClase)
        {
            if (!a.ClasesInfo.TryGetValue(t[idx].Texto, out var info)) continue;
            foreach (var m in info.Miembros.Values.Where(m => m.Fn is null && a.MiembroEn.ContainsKey(m.Declarado)))
            {
                var tipo = TextoTipo(m.Tipo, m.Nulable);
                var mods = (m.Priv ? "priv " : "") + (m.Const ? "const " : m.Estatico ? "static " : "");
                var que = (m.Const ? "Constante" : m.Estatico ? "Campo estático" : "Campo") + $" de la clase {info.Nombre}." +
                          (m.Priv ? " Es privado: solo se puede usar desde los métodos de la clase." : "") +
                          (m.Anotado ? $" Tiene tipo: asignarle algo que no sea {tipo} dará ErrorTipo." : "");
                a.Docs[info.Nombre + "." + m.Nombre] = new DocNexo($"{mods}{info.Nombre}.{m.Nombre}: {tipo}", que);
            }
        }
    }

    /// <summary>Clase del propio código a la que apunta un receptor («instancia Cuenta» o la clase «Cuenta»), o null.</summary>
    private static string? ClaseDe(string receptor, Analisis a)
    {
        var c = Limpia(receptor);
        return c.Length > 0 && char.IsUpper(c[0]) && a.ClasesInfo.ContainsKey(c) ? c : null;
    }

    /// <summary>Campo o método <paramref name="nombre"/> de la clase o de sus padres: (clase donde se declara, miembro).</summary>
    private static (ClaseInfo Duenio, Miembro M)? BuscarMiembro(Analisis a, string clase, string nombre)
    {
        var vistos = new HashSet<string>();
        for (var c = clase; c is not null && vistos.Add(c); c = a.Padres.GetValueOrDefault(c))
            if (a.ClasesInfo.TryGetValue(c, out var info) && info.Miembros.TryGetValue(nombre, out var m)) return (info, m);
        return null;
    }

    /// <summary>Todos los nombres de campos y métodos de la clase y sus padres.</summary>
    private static IEnumerable<string> NombresMiembros(Analisis a, string clase)
    {
        var vistos = new HashSet<string>();
        for (var c = clase; c is not null && vistos.Add(c); c = a.Padres.GetValueOrDefault(c))
            if (a.ClasesInfo.TryGetValue(c, out var info))
                foreach (var n in info.Miembros.Keys) yield return n;
    }

    /// <summary>La clase y todos sus padres son del propio código (no de la biblioteca): se conocen todos sus métodos.</summary>
    private static bool CadenaConocida(Analisis a, string clase)
    {
        var vistos = new HashSet<string>();
        for (var c = clase; c is not null; c = a.Padres.GetValueOrDefault(c))
            if (!vistos.Add(c) || !a.ClasesInfo.TryGetValue(c, out var info) || info.Interfaz) return false;
        return true;
    }

    /// <summary>¿<paramref name="sub"/> es <paramref name="sup"/>, hereda de ella o la implementa? null si no se puede saber (padre desconocido).</summary>
    private static bool? EsSubclase(Analisis a, string sub, string sup)
    {
        var vistos = new HashSet<string>();
        for (var c = sub; c is not null && vistos.Add(c); c = a.Padres.GetValueOrDefault(c))
        {
            if (c == sup) return true;
            if (a.ClasesInfo.TryGetValue(c, out var info)) { if (info.Implementa.Contains(sup)) return true; }
            else if (!Interprete.TiposNativos.Contains(c)) return null; // Error, ErrorValor, clases de otro archivo…
        }
        return false;
    }

    /// <summary>¿El código que está en <paramref name="pos"/> puede usar los miembros priv de <paramref name="duenio"/>? (como Interprete.PuedeAcceder)</summary>
    private static bool Accede(Analisis a, int pos, string duenio)
    {
        var vistos = new HashSet<string>();
        for (var c = a.ClaseEn(pos); c is not null && vistos.Add(c); c = a.Padres.GetValueOrDefault(c))
            if (c == duenio) return true;
        return false;
    }

    private static readonly HashSet<string> TiposValor = new() { "int", "float", "num", "str", "bool", "list", "dict", "rango", "fn" };

    /// <summary>
    /// ¿Un valor del tipo inferido <paramref name="real"/> cabe en <paramref name="esperado"/>? Como Interprete.Cumple
    /// (int vale como float; una subclase vale como su padre). Si no se sabe, se da por bueno: el linter solo avisa de lo seguro.
    /// null se comprueba aparte (<see cref="Encaja"/>).
    /// </summary>
    private static bool Compatible(string esperado, string real, Analisis a)
    {
        if (esperado == real) return true;
        var e = Limpia(esperado); var r = Limpia(real);
        if (e == r || e is "any" or "" || r is "any" or "null" or "") return true;
        if (e == "num" && r is "int" or "float" || e == "float" && r == "int" || r == "num" && e is "int" or "float") return true;
        if (e == "fn") return r is "fn" or "clase";
        var eClase = char.IsUpper(e[0]);
        var rClase = char.IsUpper(r[0]);
        if (eClase && rClase) return EsSubclase(a, r, e) ?? true;
        if (eClase) return !TiposValor.Contains(r);
        if (TiposValor.Contains(e)) return !(TiposValor.Contains(r) || rClase);
        return true;
    }

    /// <summary>Compatible teniendo en cuenta null: solo cabe si la anotación lleva «?» (o es any).</summary>
    private static bool Encaja(string esperado, bool nulable, string real, Analisis a) =>
        real == "null" ? nulable || Limpia(esperado) is "any" or "null" : Compatible(esperado, real, a);

    /// <summary>Tipo tal como lo escribe el programador: «float», «Cuenta?», «list[dict]».</summary>
    private static string TextoTipo(string tipo, bool nulable) => Mostrar(tipo) + (nulable ? "?" : "");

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
        private readonly record struct V(string Tipo, string? Nombre = null, string? Receptor = null, Firma? Fn = null, bool Usuario = false);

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
            if (_a.Resolver(n, x.Ini) is { } s)
                return s.Tipo switch
                {
                    "módulo" => new V("módulo", _a.ModuloReal.GetValueOrDefault(n, n), Usuario: true),
                    "clase" => new V("clase", n, Usuario: true),
                    _ => new V(s.Tipo, n, Fn: s.Fn, Usuario: true),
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
                    // miembro de un módulo (función, clase o valor) o campo/método de una clase propia (con su tipo)
                    string campo;
                    if (Miembros(rec).TryGetValue(m.Texto, out var k) && k is "fn" or "clase" or "módulo") campo = k;
                    else if (ClaseDe(rec, _a) is { } cl && BuscarMiembro(_a, cl, m.Texto) is { } mi) campo = mi.M.Fn is not null ? "fn" : mi.M.Tipo;
                    else campo = "any";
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
            // función del propio código: lo que diga su «-> Tipo» («-> void» devuelve null)
            if (f.Fn is { } fn) return fn.Retorno is null ? "any" : fn.Retorno == "void" ? "null" : fn.Retorno;
            if (f.Usuario) return f.Tipo == "fn" && _a.Retornos.TryGetValue(n, out var rt) ? rt : "any";
            if (f.Tipo != "fn") return "any";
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
            // un método con ese nombre en alguna clase propia: no se puede adivinar qué devuelve
            if (b == "any" && _a.ClasesInfo.Values.Any(c => c.Miembros.ContainsKey(m))) return "any";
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
        // tipos que da el contexto: lista.metodo(fn(x) => …), esquema.crear("tabla", fn(t) { … }), Ruta.get("/x", fn(req) => …)…
        var tipos = new List<string>();
        if (ArgumentoDeLlamada(t, i) is var (abre, posicion) && abre >= 0)
        {
            var metodo = Previo(t, abre);
            if (metodo >= 0 && t[metodo].Tipo == K.Id && TipoAntesDelPunto(t, metodo, a) is { } rec)
            {
                if (Limpia(rec) == "list" && posicion == 0)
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
                else if (CatalogoNexo.ParametrosDeFn.TryGetValue(Limpia(rec) + "." + t[metodo].Texto, out var cb) && cb.Argumento == posicion)
                    tipos.AddRange(cb.Tipos);
            }
        }
        for (var n = 0; n < ps.Count; n++)
        {
            var (tok, tp, anotado) = ps[n];
            a.AgregarLocal(tok.Ini, fin, tok.Texto, anotado || n >= tipos.Count ? tp : tipos[n], tok.Ini, "parámetro");
        }
    }

    /// <summary>
    /// Si el token <paramref name="k"/> empieza un argumento de una llamada f(a, b, …): índice de su «(» y posición del
    /// argumento (0 = el primero). (-1, -1) si no está dentro de unos paréntesis de llamada.
    /// </summary>
    private static (int Abre, int Posicion) ArgumentoDeLlamada(List<T> t, int k)
    {
        int prof = 0, comas = 0;
        for (var p = Previo(t, k); p >= 0; p = Previo(t, p))
        {
            if (t[p].Tipo != K.Sym) continue;
            var tx = t[p].Texto;
            if (tx is ")" or "]" or "}") prof++;
            else if (tx is "(" or "[" or "{")
            {
                if (prof > 0) { prof--; continue; }
                return tx == "(" ? (p, comas) : (-1, -1);
            }
            else if (prof == 0 && tx == ",") comas++;
            else if (prof == 0 && tx == ";") break;
        }
        return (-1, -1);
    }

    /// <summary>Variables de un for o de una comprensión: valen dentro del bloque (o de los corchetes) y son elementos del iterable.</summary>
    private static bool VariablesFor(List<T> t, int i, int j, List<T> vars, Analisis a)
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
            if (abre < 0) return false;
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
                else if (tx == ";") return false;
            }
            if (llave >= t.Count) return false;
            var cierra = CierreAdelante(t, llave);
            ini = vars[0].Ini;
            fin = cierra < t.Count ? t[cierra].Ini : int.MaxValue;
        }
        var (t1, t2) = TiposFor(iter, vars.Count);
        for (var n = 0; n < vars.Count; n++)
            a.AgregarLocal(ini, fin, vars[n].Texto, n == 0 ? t1 : n == 1 ? t2 : "any", vars[n].Ini, "variable del bucle");
        return true;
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

    private static Color Pintura(Simbolo s) => PinturaTipo(s.Tipo);

    private static Color PinturaTipo(string tipoCompleto)
    {
        var tipo = Limpia(tipoCompleto); // list[dict] se pinta como list
        var clave = tipoCompleto.StartsWith("instancia") || tipo.Length > 0 && char.IsUpper(tipo[0]) ? "instancia" : tipo;
        return ColorTipo.TryGetValue(clave, out var c) ? c : ColorTipo["any"];
    }

    /// <summary>Tarjeta de ayuda para un símbolo declarado en el propio código.</summary>
    private static string Tarjeta(Simbolo s, Analisis a)
    {
        var linea = a.Linea(s.Declarado);
        if (s.Detalle is not ("parámetro" or "variable del bucle" or "variable" or "constante" or "error capturado") && a.Docs.TryGetValue(s.Nombre, out var du))
            return du.Tarjeta($"Definida en la línea {linea}.");
        if (s.Tipo == "módulo")
        {
            var real = a.ModuloReal.TryGetValue(s.Nombre, out var r) ? r : s.Nombre;
            if (CatalogoNexo.Buscar(real) is { } dm) return dm.Tarjeta("Funciones: " + string.Join(", ", Miembros(real).Keys.OrderBy(x => x).Take(14)));
        }
        if (s.Tipo is "clase" or "módulo" && CatalogoNexo.Buscar(s.Nombre) is { } dc) return dc.Tarjeta();
        if (s.Tipo == "clase" && a.Padres.TryGetValue(s.Nombre, out var padre))
            return $"class {s.Nombre} extends {padre}" + TarjetaHover.Sep + (a.Docs.TryGetValue(s.Nombre, out var dcl) ? dcl.Que : $"Clase del proyecto.") +
                   (CatalogoNexo.Buscar(padre) is { } dp ? $"\nHereda de {padre}: {dp.Que}" : "") + TarjetaHover.Sep;
        var tipo = TextoTipo(s.Tipo, s.Nulable);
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
        return firma + TarjetaHover.Sep + que + $"\nDeclarada en la línea {linea}." + (s.Constante && s.Detalle == "constante" ? " Es constante: no puede cambiar." : "") +
               (s.Anotado ? $" Tiene tipo: asignarle algo que no sea {tipo} dará ErrorTipo." : "") + TarjetaHover.Sep;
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
                var propio = tipoObj is not null && ClaseDe(tipoObj, a) is { } claseObj ? BuscarMiembro(a, claseObj, x.Texto) : null;
                var color = tipoMiembro is not null && ColorTipo.TryGetValue(tipoMiembro, out var cm) ? cm
                          : propio is { } pm ? pm.M.Fn is not null ? ColorTipo["fn"] : PinturaTipo(pm.M.Tipo)
                          : llamada ? ColorTipo["fn"] : ColorTipo["any"];
                string ayuda;
                if (doc is not null) ayuda = doc.Tarjeta();
                else if (tipoObj is not null && tipoMiembro is not null) ayuda = $"{tipoObj}.{x.Texto}" + TarjetaHover.Sep + $"Miembro del módulo {tipoObj} ({tipoMiembro}).";
                else ayuda = (llamada ? $"{x.Texto}(…)" : x.Texto) + TarjetaHover.Sep +
                             (tipoObj is null ? "Nexo no sabe de qué tipo es el objeto de la izquierda hasta ejecutar (anota su tipo con «let x: Tipo» para ver la ayuda)."
                                              : $"{(llamada ? "Método" : "Campo")} de {Mostrar(tipoObj)}.");
                r.Add(new TokenColor(x.Ini, x.Len, color, ayuda));
                continue;
            }
            if (a.MiembroEn.TryGetValue(x.Ini, out var dm))
            {
                // campo o método en el cuerpo de su clase: color de su tipo y su ayuda
                var (claseM, mi) = dm;
                var ayudaM = DocMiembro(claseM, mi.Nombre, a)?.Tarjeta() ?? $"{claseM}.{mi.Nombre}" + TarjetaHover.Sep + $"Miembro de la clase {claseM}." + TarjetaHover.Sep;
                r.Add(new TokenColor(x.Ini, x.Len, mi.Fn is not null ? ColorTipo["fn"] : PinturaTipo(mi.Tipo), ayudaM, Negrita: mi.Const));
                continue;
            }
            if (Tipos.Contains(x.Texto) && i > 0 && t[i - 1].Texto is ":" or "->" or "[" or "|")
            { r.Add(new TokenColor(x.Ini, x.Len, ColorTipo["clase"], $"tipo {x.Texto}" + TarjetaHover.Sep + TipoTexto(x.Texto) + TarjetaHover.Sep)); continue; }
            if (a.Anotaciones.Contains(i) && Interprete.TiposNativos.Contains(x.Texto) && a.Resolver(x.Texto, x.Ini) is null)
            {
                // Conexion, Sentencia, Solicitud…: clases internas que se pueden usar como tipo sin importarlas
                r.Add(new TokenColor(x.Ini, x.Len, ColorTipo["clase"], CatalogoNexo.Buscar(x.Texto)?.Tarjeta() ??
                    $"tipo {x.Texto}" + TarjetaHover.Sep + $"Clase interna de Nexo ({x.Texto}). Se puede usar como tipo: let v: {x.Texto} = …" + TarjetaHover.Sep));
                continue;
            }
            if (x.Texto == "self" && a.ClaseEn(x.Ini) is { } claseSelf)
            {
                // self es un identificador para el Lexer: dentro de la clase es el propio objeto
                r.Add(new TokenColor(x.Ini, x.Len, ColorTipo["instancia"], $"self: {claseSelf}" + TarjetaHover.Sep + $"El propio objeto de la clase {claseSelf} dentro de sus métodos." + TarjetaHover.Sep));
                continue;
            }
            // el local más interior (parámetro, variable del bloque, de un for…) tapa a la global del mismo nombre
            if (a.Resolver(x.Texto, x.Ini) is { } s)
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
        "any" => "Cualquier tipo.", "num" => "int o float.", "void" => "La función no devuelve nada.", "fn" => "Una función.",
        "rango" => "Rango de enteros: 0..5 (sin el 5) o 0..=5 (con el 5).", _ => ""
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
        foreach (var (tok, msg) in a.ErroresImport) res.Add(new Diagnostico(tok.Ini, tok.Len, Gravedad.Error, msg));
        AvisosVistas(t, res);
        var profundidad = 0;

        var globales = Globales();
        var usados = new HashSet<int>(); // dónde se declaró cada nombre que se usa
        for (var i = 0; i < t.Count; i++)
        {
            var x = t[i];
            if (x.Tipo == K.Sym) { if (x.Texto is "(" or "[") profundidad++; else if (x.Texto is ")" or "]") profundidad = Math.Max(0, profundidad - 1); }
            if (x.Tipo != K.Id) continue;
            if (i > 0 && Previo(t, i) is var ant && ant >= 0 && t[ant].Tipo == K.Sym && t[ant].Texto is "." or "?.") continue;
            if (a.Declaraciones.Contains(x.Ini) || a.EnUse(x.Ini) || a.Anotaciones.Contains(i) || x.Texto == "_") continue;
            // argumentos con nombre: Campo.texto(unico=true), csv.leer(ruta, separador=";")
            if (profundidad > 0 && i + 1 < t.Count && t[i + 1].Texto == "=") continue;
            var s = a.Resolver(x.Texto, x.Ini);
            if (s is not null) usados.Add(s.Declarado);
            var sigT = i + 1 < t.Count ? t[i + 1] : null;
            var prev = i > 0 ? t[i - 1] : null;
            // nombres de tipos, claves de diccionario y argumentos con nombre
            if (prev is { Texto: ":" or "->" or "|" or "[" } && (Tipos.Contains(x.Texto) || char.IsUpper(x.Texto[0]))) continue;
            if (sigT is { Texto: ":" }) continue;

            if (s is not null)
            {
                // reasignar una constante
                if (s.Constante && s.Tipo is not ("clase" or "módulo" or "fn") && sigT is { Texto: "=" or "+=" or "-=" or "*=" or "/=" } && !(prev is { Texto: "let" or "const" }))
                    res.Add(new Diagnostico(x.Ini, x.Len, Gravedad.Error, $"«{x.Texto}» es una constante: no se puede cambiar su valor."));
                continue;
            }
            if (globales.Contains(x.Texto) || Parser.ModulosEstandar.Contains(x.Texto)) continue;
            var p = Textos.Parecida(x.Texto, a.Simbolos.Keys.Concat(a.VisiblesEn(x.Ini)).Concat(globales));
            res.Add(new Diagnostico(x.Ini, x.Len, Gravedad.Aviso, p is not null
                ? $"«{x.Texto}» no está declarada. ¿Quisiste decir «{p}»?"
                : $"«{x.Texto}» no está declarada: decláralo antes con let (o impórtalo con use). Al ejecutar dará ErrorNombre."));
        }
        // 2) variables que no se usan (globales y locales)
        foreach (var s in a.Simbolos.Values.Concat(a.TodosLocales).Where(s => s.Detalle is "variable" && !s.Nombre.StartsWith('_') && !usados.Contains(s.Declarado)))
            res.Add(new Diagnostico(s.Declarado, s.Nombre.Length, Gravedad.Sugerencia, $"La variable «{s.Nombre}» se declara pero no se usa."));
        // 3) tipos: anotaciones, asignaciones, llamadas, return y miembros de las clases
        try { ComprobarTipos(t, a, res); }
        catch { /* el análisis nunca rompe el editor */ }
        // 4) secretos escritos en el código: contraseña dentro de una URL de conexión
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

    // =====================================================================
    //  Comprobación de tipos (lo mismo que comprueba el intérprete al ejecutar, pero antes)
    // =====================================================================

    private static Diagnostico Err(T tok, string msg) => new(tok.Ini, tok.Len, Gravedad.Error, msg);

    /// <summary>¿Existe el tipo <paramref name="n"/> en <paramref name="pos"/>? Básicos, clases internas, clases propias o importadas, errores…</summary>
    private static bool TipoValido(string n, int pos, Analisis a) =>
        Tipos.Contains(n) || Interprete.TiposNativos.Contains(n) ||
        a.Resolver(n, pos) is { } s && (s.Tipo == "clase" || s.Detalle.StartsWith("importado")) ||
        n.Length > 0 && char.IsUpper(n[0]) && Globales().Contains(n);

    /// <summary>¿El tipo normalizado <paramref name="tipo"/> es una clase que no existe? (ya se avisó en su anotación)</summary>
    private static bool ClaseDesconocida(string tipo, int pos, Analisis a)
    {
        var l = Limpia(tipo);
        return l.Length > 0 && char.IsUpper(l[0]) && !TipoValido(l, pos, a);
    }

    private static void ComprobarTipos(List<T> t, Analisis a, List<Diagnostico> res)
    {
        // 1) tipos que no existen (Interprete.Cumple: «Tipo desconocido»)
        var desconocidos = new HashSet<int>();
        foreach (var k in a.Anotaciones.OrderBy(k => k))
        {
            var n = t[k].Texto;
            if (TipoValido(n, t[k].Ini, a)) continue;
            desconocidos.Add(k);
            var p = Textos.Parecida(n, Tipos.Concat(Interprete.TiposNativos).Concat(a.ClasesInfo.Keys));
            res.Add(Err(t[k], $"Tipo desconocido «{n}»." + (p is not null ? $" ¿Quisiste decir «{p}»?" : " Usa int, float, num, str, bool, list, dict, fn, any o el nombre de una clase.") +
                              " Al ejecutar dará ErrorTipo."));
        }

        // 2) valor inicial de let, const y campos de clase con tipo
        foreach (var d in a.Tipadas)
        {
            if (d.Anot >= 0 && desconocidos.Contains(d.Anot) || Limpia(d.Tipo) == "any") continue;
            var tipo = TextoTipo(d.Tipo, d.Nulable);
            var esCampo = d.Que.StartsWith("campo");
            var quien = esCampo ? $"El campo «{d.Nombre.Texto}» de {d.Que[9..]}" : $"«{d.Nombre.Texto}»";
            if (d.Valor < 0)
            {
                if (d.ExigeValor && !d.Nulable)
                    res.Add(Err(d.Nombre, $"La variable «{d.Nombre.Texto}: {tipo}» necesita un valor inicial (o declara el tipo como «{tipo}?»)."));
                continue;
            }
            var real = Inferir(t, d.Valor, a);
            if (Encaja(d.Tipo, d.Nulable, real, a)) continue;
            res.Add(Err(d.Nombre, real == "null"
                ? $"{quien} es de tipo {tipo} y no admite null: declara el tipo como «{tipo}?»."
                : esCampo ? $"{quien} es {tipo}, pero su valor inicial es un {Mostrar(real)}."
                          : $"«{d.Nombre.Texto}» se declara como {tipo} pero le das un {Mostrar(real)}."));
        }

        bool Limite(int k) => k < 0 || t[k].Tipo == K.Sym && t[k].Texto is ";" or "{" or "}";

        // 3) asignaciones: x = …, self.campo = …, obj.campo += …, Clase.ESTATICO = …
        for (var q = 0; q < t.Count; q++)
        {
            var op = t[q];
            if (op.Tipo != K.Sym || op.Texto is not ("=" or "+=" or "-=" or "*=" or "/=" or "%=" or "??=")) continue;
            var p1 = Previo(t, q);
            if (p1 < 0 || t[p1].Tipo != K.Id) continue;
            var p0 = Previo(t, p1);
            var objetivo = t[p1];
            string esperado, quien;
            bool nulable;
            if (Limite(p0))
            {
                if (a.Tipo(a.Bloque[q]) == 'C') continue; // declaración de un campo en el cuerpo de la clase
                if (a.Resolver(objetivo.Texto, objetivo.Ini) is not { Anotado: true } s) continue;
                esperado = s.Tipo; nulable = s.Nulable; quien = $"«{s.Nombre}» es {TextoTipo(esperado, nulable)}";
            }
            else if (t[p0].Tipo == K.Sym && t[p0].Texto == "." && Previo(t, p0) is var r && r >= 0 && t[r].Tipo == K.Id && Limite(Previo(t, r)))
            {
                if (TipoReceptor(t, p0, a) is not { } rec || ClaseDe(rec, a) is not { } cl || BuscarMiembro(a, cl, objetivo.Texto) is not { } mm) continue;
                var (duenio, m) = mm;
                if (m.Fn is not null) continue;
                if (m.Const) { res.Add(Err(objetivo, $"«{duenio.Nombre}.{m.Nombre}» es una constante y no se puede modificar.")); continue; }
                if (m.Priv && !Accede(a, objetivo.Ini, duenio.Nombre)) { res.Add(Err(objetivo, Privado(m, duenio))); continue; }
                if (!m.Anotado) continue;
                esperado = m.Tipo; nulable = m.Nulable; quien = $"El campo «{m.Nombre}» de {duenio.Nombre} es {TextoTipo(esperado, nulable)}";
            }
            else continue;
            if (ClaseDesconocida(esperado, objetivo.Ini, a)) continue;
            var valor = Inferir(t, q + 1, a);
            if (op.Texto is not ("=" or "??=")) valor = valor == "any" ? "any" : Arit(op.Texto[..^1], Limpia(esperado), valor);
            if (Encaja(esperado, nulable, valor, a)) continue;
            res.Add(new Diagnostico(objetivo.Ini, op.Fin() - objetivo.Ini, Gravedad.Error, valor == "null"
                ? $"{quien} y no admite null (declara el tipo como «{TextoTipo(esperado, false)}?»)."
                : $"{quien}: no se le puede asignar un {Mostrar(valor)}. Al ejecutar dará ErrorTipo."));
        }

        // 4) miembros de clases propias (priv, métodos que no existen) y llamadas (número y tipo de los argumentos)
        HashSet<string>? asignados = null; // nombres que se asignan como obj.nombre = … (atributos añadidos al vuelo)
        for (var k = 0; k < t.Count; k++)
        {
            var x = t[k];
            if (x.Tipo != K.Id) continue;
            var sig = k + 1 < t.Count && t[k + 1].Dentro == x.Dentro ? t[k + 1] : null;
            var llamada = sig is { Tipo: K.Sym, Texto: "(" };
            var ant = Previo(t, k);
            if (ant >= 0 && t[ant].Tipo == K.Sym && t[ant].Texto is "." or "?.")
            {
                if (sig is { Tipo: K.Sym, Texto: "=" or "+=" or "-=" or "*=" or "/=" or "%=" or "??=" }) continue; // ya visto en 3)
                if (TipoReceptor(t, ant, a) is not { } rec || ClaseDe(rec, a) is not { } cl) continue;
                var esObjeto = rec.StartsWith("instancia ");
                if (BuscarMiembro(a, cl, x.Texto) is { } mm)
                {
                    var (duenio, m) = mm;
                    if (m.Priv && !Accede(a, x.Ini, duenio.Nombre)) { res.Add(Err(x, Privado(m, duenio))); continue; }
                    // por la clase solo se comprueban los static (Clase.metodo(obj, …) pasa self a mano)
                    if (llamada && m.Fn is { } f && (esObjeto || f.Estatico))
                        ComprobarArgumentos(t, k + 1, f, $"{cl}.{x.Texto}", a, res, x);
                }
                else if (llamada && esObjeto && !x.Texto.StartsWith("__") && CadenaConocida(a, cl))
                {
                    asignados ??= Enumerable.Range(0, t.Count - 1)
                        .Where(z => t[z].Tipo == K.Id && Previo(t, z) is var pz && pz >= 0 && t[pz].Texto == "." && t[z + 1].Texto == "=")
                        .Select(z => t[z].Texto).ToHashSet();
                    // una subclase puede definirlo (variable anotada con el padre que guarda un hijo)
                    if (asignados.Contains(x.Texto) || a.ClasesInfo.Values.Any(c => c.Miembros.ContainsKey(x.Texto) && EsSubclase(a, c.Nombre, cl) == true)) continue;
                    var p = Textos.Parecida(x.Texto, NombresMiembros(a, cl).Where(n => !n.StartsWith("__")));
                    res.Add(new Diagnostico(x.Ini, x.Len, Gravedad.Aviso, $"La clase {cl} no tiene el método «{x.Texto}»." +
                        (p is not null ? $" ¿Quisiste decir «{p}»?" : "") + " Al ejecutar dará ErrorAtributo."));
                }
                continue;
            }
            if (!llamada || ant >= 0 && t[ant].Es("fn")) continue;
            var nuevo = ant >= 0 && t[ant].Es("new");
            var s = a.Resolver(x.Texto, x.Ini);
            if (nuevo || s is { Tipo: "clase" })
            {
                // crear un objeto: los argumentos van a __init (sin self)
                if (!a.ClasesInfo.TryGetValue(x.Texto, out var info)) continue;
                if (info.Interfaz) { res.Add(Err(x, $"«{x.Texto}» es una interfaz: no se pueden crear objetos de ella; crea una clase que la implemente.")); continue; }
                if (BuscarMiembro(a, x.Texto, "__init") is { M.Fn: { } init }) ComprobarArgumentos(t, k + 1, init, x.Texto, a, res, x);
                else if (CadenaConocida(a, x.Texto) && CierreAdelante(t, k + 1) > k + 2)
                    res.Add(Err(x, $"La clase «{x.Texto}» no define __init, así que no recibe argumentos."));
                continue;
            }
            if (s?.Fn is { } fn) ComprobarArgumentos(t, k + 1, fn, x.Texto, a, res, x);
        }

        // 5) return de las funciones con «-> Tipo»
        foreach (var (f, clase) in a.Firmas)
        {
            if (f.Retorno is null || f.CuerpoIni < 0) continue;
            if (ClaseDesconocida(f.Retorno, t[f.CuerpoIni].Ini, a)) continue;
            var nombre = clase is null ? f.Nombre : $"{clase}.{f.Nombre}";
            var tipo = TextoTipo(f.Retorno, f.RetornoNulable);
            for (var q = f.CuerpoIni + 1; q < f.CuerpoFin && q < t.Count; q++)
            {
                if (!t[q].Es("return") || a.FnEnvolvente(q) != f.CuerpoIni) continue; // los return de una fn anónima son suyos
                var vacio = q + 1 >= t.Count || t[q + 1].Texto is ";" or "}";
                var real = vacio ? "null" : Inferir(t, q + 1, a);
                if (f.Retorno == "void")
                {
                    if (!vacio && real != "null") res.Add(Err(t[q], $"{nombre}() está declarada «-> void»: no puede devolver un valor (devuelve un {Mostrar(real)})."));
                    continue;
                }
                if (Encaja(f.Retorno, f.RetornoNulable, real, a)) continue;
                res.Add(Err(t[q], real == "null"
                    ? $"{nombre}() debe devolver {tipo}, pero aquí devuelve null{(vacio ? " (return sin valor)" : "")}. Declara «-> {Mostrar(f.Retorno)}?» si puede no devolver nada."
                    : $"{nombre}() debe devolver {tipo}, pero aquí devuelve un {Mostrar(real)}. Al ejecutar dará ErrorTipo."));
            }
        }
    }

    private static string Privado(Miembro m, ClaseInfo duenio) =>
        $"«{m.Nombre}» es privado (priv) de la clase {duenio.Nombre}: solo se puede usar desde sus métodos. Al ejecutar dará ErrorAcceso.";

    /// <summary>
    /// Argumentos de la llamada cuya «(» está en <paramref name="abre"/> contra la firma, como Interprete.LlamarFuncion:
    /// cuántos, con qué nombres y de qué tipo. En los métodos no cuenta self.
    /// </summary>
    private static void ComprobarArgumentos(List<T> t, int abre, Firma f, string nombre, Analisis a, List<Diagnostico> res, T tokNombre)
    {
        var cierra = CierreAdelante(t, abre);
        if (cierra >= t.Count) return; // llamada a medio escribir
        var nivel = t[abre].Dentro;
        var args = new List<(int Ini, int Fin, string? Nombre, int Valor)>();
        int prof = 0, ini = abre + 1;
        for (var q = abre + 1; q <= cierra; q++)
        {
            if (t[q].Dentro != nivel) continue;
            var sym = t[q].Tipo == K.Sym ? t[q].Texto : "";
            if (q == cierra || prof == 0 && sym == ",")
            {
                if (q > ini)
                {
                    if (t[ini].Texto == "...") return; // f(...lista): no se sabe cuántos son
                    var conNombre = t[ini].Tipo == K.Id && ini + 1 < q && t[ini + 1].Tipo == K.Sym && t[ini + 1].Texto == "=";
                    args.Add((ini, q, conNombre ? t[ini].Texto : null, conNombre ? ini + 2 : ini));
                }
                ini = q + 1;
                continue;
            }
            if (sym is "(" or "[" or "{") prof++;
            else if (sym is ")" or "]" or "}") prof--;
        }
        Diagnostico En((int Ini, int Fin, string? Nombre, int Valor) arg, string msg)
        {
            var fin = Enumerable.Range(arg.Ini, arg.Fin - arg.Ini).Where(z => t[z].Dentro == nivel).Max(z => t[z].Fin());
            return new Diagnostico(t[arg.Ini].Ini, fin - t[arg.Ini].Ini, Gravedad.Error, msg);
        }
        var ps = f.Params;
        var inicio = f.EsMetodo && !f.Estatico && ps.Count > 0 && ps[0].Nombre == "self" ? 1 : 0;
        var posicionales = args.Where(z => z.Nombre is null).ToList();
        var conNombres = args.Where(z => z.Nombre is not null).GroupBy(z => z.Nombre!).ToDictionary(g => g.Key, g => g.First());
        var iPos = 0;
        void Revisar((int Ini, int Fin, string? Nombre, int Valor) arg, Param p)
        {
            if (!p.Anotado || p.Tipo == "any" || ClaseDesconocida(p.Tipo, t[arg.Ini].Ini, a)) return;
            var real = Inferir(t, arg.Valor, a);
            if (Encaja(p.Tipo, p.Nulable, real, a)) return;
            var tipo = TextoTipo(p.Tipo, p.Nulable);
            res.Add(En(arg, real == "null"
                ? $"El parámetro «{p.Nombre}» de {nombre}() es {tipo} y no admite null."
                : $"El parámetro «{p.Nombre}» de {nombre}() es {tipo}, pero le pasas un {Mostrar(real)}. Al ejecutar dará ErrorTipo."));
        }
        for (var k = inicio; k < ps.Count; k++)
        {
            var p = ps[k];
            if (p.Variadico) { iPos = posicionales.Count; continue; }
            if (iPos < posicionales.Count)
            {
                var arg = posicionales[iPos++];
                if (conNombres.TryGetValue(p.Nombre, out var doble)) res.Add(En(doble, $"{nombre}() recibe dos valores para el parámetro «{p.Nombre}»."));
                Revisar(arg, p);
            }
            else if (conNombres.TryGetValue(p.Nombre, out var arg)) Revisar(arg, p);
            else if (!p.ConDefecto) res.Add(Err(tokNombre, $"Falta el argumento «{p.Nombre}» al llamar a {nombre}()."));
        }
        if (iPos < posicionales.Count)
        {
            var max = ps.Count - inicio;
            res.Add(En(posicionales[iPos], $"{nombre}() recibe {max} argumento{(max == 1 ? "" : "s")}, pero le pasas {posicionales.Count}."));
        }
        foreach (var (k, arg) in conNombres)
            if (!ps.Skip(inicio).Any(p => p.Nombre == k && !p.Variadico))
                res.Add(En(arg, $"{nombre}() no tiene ningún parámetro llamado «{k}»."));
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
            var candidatas = an.Simbolos.Keys.Concat(an.VisiblesEn(cursor)).Where(k => k != palabra).OrderBy(k => k.Length)
                .Concat(Lexer.PalabrasReservadas.OrderBy(k => k.Length))
                .Concat(Globales().OrderBy(k => k.Length))
                .Concat(Parser.ModulosEstandar);
            return (Filtrar(candidatas), palabra);
        }
        catch { return (new(), ""); } // el autocompletado nunca rompe el editor
    }

    // =====================================================================

    /// <summary>respuesta.vista("nombre", …): la plantilla tiene que existir dentro de vistas/ (igual que la busca Forja).</summary>
    private void AvisosVistas(List<T> t, List<Diagnostico> res)
    {
        IReadOnlyDictionary<string, string>? p;
        try { p = _proyecto(); } catch { p = null; }
        for (var i = 0; i + 4 < t.Count; i++)
        {
            if (t[i].Texto != "respuesta" || t[i + 1].Texto != "." || t[i + 2].Texto != "vista" || t[i + 3].Texto != "(" || t[i + 4].Tipo != K.Str) continue;
            var lit = t[i + 4].Texto;
            if (lit.Length < 2 || lit[0] is not ('"' or '\'') || lit.StartsWith("\"\"\"", StringComparison.Ordinal)) continue;
            var nombre = lit[1..^1];
            var rel = Nexo.Plantillas.RutaVista(nombre, out var error);
            if (rel is null) res.Add(new Diagnostico(t[i + 4].Ini, t[i + 4].Len, Gravedad.Error, error!));
            else if (p is not null && !p.ContainsKey(rel))
                res.Add(new Diagnostico(t[i + 4].Ini, t[i + 4].Len, Gravedad.Aviso,
                    $"No existe la plantilla {rel}: créala (el nombre va sin «vistas/» y sin «.html») o corrige el nombre."));
        }
    }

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
