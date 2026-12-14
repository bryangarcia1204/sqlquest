// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using SQLQuest.Models;

namespace SQLQuest.Services.Nexo;

/// <summary>Un elemento HTML del árbol que construye <see cref="HtmlSimple"/>.</summary>
public sealed class NodoHtml
{
    public string Etiqueta { get; init; } = "";
    public Dictionary<string, string> Atributos { get; } = new(StringComparer.OrdinalIgnoreCase);
    public NodoHtml? Padre { get; init; }
    public List<NodoHtml> Hijos { get; } = new();
    /// <summary>Trozos de texto y elementos en orden (string o NodoHtml).</summary>
    internal List<object> Contenido { get; } = new();

    public string? Id => Atributos.GetValueOrDefault("id");
    public IEnumerable<string> Clases => (Atributos.GetValueOrDefault("class") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Texto visible del elemento y sus descendientes (entidades decodificadas y espacios compactados).</summary>
    public string Texto
    {
        get
        {
            var sb = new StringBuilder();
            void Juntar(NodoHtml n)
            {
                foreach (var c in n.Contenido)
                {
                    if (c is string s) sb.Append(s);
                    else if (c is NodoHtml h && h.Etiqueta is not ("script" or "style"))
                    {
                        // celdas, filas, párrafos…: como en pantalla, su texto no se pega al de al lado
                        var enLinea = HtmlSimple.EnLinea.Contains(h.Etiqueta);
                        if (!enLinea) sb.Append(' ');
                        Juntar(h);
                        if (!enLinea) sb.Append(' ');
                    }
                }
            }
            Juntar(this);
            return Regex.Replace(WebUtility.HtmlDecode(sb.ToString()), @"\s+", " ").Trim();
        }
    }

    public IEnumerable<NodoHtml> Descendientes()
    {
        foreach (var h in Hijos)
        {
            yield return h;
            foreach (var d in h.Descendientes()) yield return d;
        }
    }

    public override string ToString() => "<" + Etiqueta + (Id != null ? "#" + Id : "") + string.Concat(Clases.Select(c => "." + c)) + ">";
}

/// <summary>
/// Analizador de HTML tolerante (como un navegador: no falla con etiquetas sin cerrar) y selectores CSS sencillos
/// para los objetivos «pagina»: <c>etiqueta</c>, <c>.clase</c>, <c>#id</c>, <c>[atributo]</c>, <c>[atributo=valor]</c>,
/// sus combinaciones (<c>tr.moroso</c>, <c>input[name=clave]</c>), descendientes (<c>table tr</c>) e hijos (<c>ul &gt; li</c>).
/// </summary>
public static class HtmlSimple
{
    private static readonly HashSet<string> Vacios = new(StringComparer.OrdinalIgnoreCase)
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr",
    };

    /// <summary>Elementos de texto en línea: su contenido se pega al de alrededor (el resto separa con un espacio).</summary>
    internal static readonly HashSet<string> EnLinea = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "abbr", "b", "bdi", "cite", "code", "em", "i", "kbd", "mark", "q", "s", "samp", "small", "span", "strong", "sub", "sup", "time", "u", "var",
    };

    /// <summary>Al abrir la clave se cierra el elemento abierto de la lista (sin pasar de las fronteras), como hace un navegador.</summary>
    private static readonly Dictionary<string, (string[] Cierra, string[] Frontera)> CierresImplicitos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["li"] = (new[] { "li" }, new[] { "ul", "ol" }),
        ["tr"] = (new[] { "tr", "td", "th" }, new[] { "table", "thead", "tbody", "tfoot" }),
        ["td"] = (new[] { "td", "th" }, new[] { "tr", "table" }),
        ["th"] = (new[] { "td", "th" }, new[] { "tr", "table" }),
        ["thead"] = (new[] { "tbody", "tfoot", "tr", "td", "th" }, new[] { "table" }),
        ["tbody"] = (new[] { "thead", "tbody", "tfoot", "tr", "td", "th" }, new[] { "table" }),
        ["tfoot"] = (new[] { "thead", "tbody", "tr", "td", "th" }, new[] { "table" }),
        ["option"] = (new[] { "option" }, new[] { "select", "datalist", "optgroup" }),
        ["dt"] = (new[] { "dt", "dd" }, new[] { "dl" }),
        ["dd"] = (new[] { "dt", "dd" }, new[] { "dl" }),
        ["p"] = (new[] { "p" }, new[] { "div", "section", "article", "main", "body", "td", "li", "form" }),
    };

    private static readonly Regex RxEtiqueta = new(@"<(/?)([A-Za-z][\w:-]*)((?:\s+[^\s=>/]+(?:\s*=\s*(?:""[^""]*""|'[^']*'|[^\s>]+))?)*)\s*(/?)>", RegexOptions.Singleline);
    private static readonly Regex RxAtributo = new(@"([^\s=>/]+)(?:\s*=\s*(""([^""]*)""|'([^']*)'|([^\s>]+)))?");

    /// <summary>Construye el árbol del documento. Nunca falla: el HTML mal formado se arregla como lo haría un navegador.</summary>
    public static NodoHtml Analizar(string html)
    {
        var raiz = new NodoHtml { Etiqueta = "#documento" };
        var actual = raiz;
        int i = 0;
        while (i < html.Length)
        {
            var lt = html.IndexOf('<', i);
            if (lt < 0) { actual.Contenido.Add(html[i..]); break; }
            if (lt > i) actual.Contenido.Add(html[i..lt]);
            if (html.AsSpan(lt).StartsWith("<!--"))
            {
                var fin = html.IndexOf("-->", lt + 4, StringComparison.Ordinal);
                i = fin < 0 ? html.Length : fin + 3;
                continue;
            }
            if (html.AsSpan(lt).StartsWith("<!") || html.AsSpan(lt).StartsWith("<?"))
            {
                var fin = html.IndexOf('>', lt);
                i = fin < 0 ? html.Length : fin + 1;
                continue;
            }
            var m = RxEtiqueta.Match(html, lt);
            if (!m.Success || m.Index != lt) { actual.Contenido.Add("<"); i = lt + 1; continue; }
            i = m.Index + m.Length;
            var nombre = m.Groups[2].Value.ToLowerInvariant();
            if (m.Groups[1].Value == "/")
            {
                // cierra el abierto más cercano con ese nombre (los intermedios sin cerrar se cierran con él)
                for (var n = actual; n != raiz; n = n.Padre!)
                    if (n.Etiqueta == nombre) { actual = n.Padre!; break; }
                continue;
            }
            if (CierresImplicitos.TryGetValue(nombre, out var regla))
            {
                // el más externo antes de la frontera: un <tr> nuevo cierra la fila abierta aunque dentro quede un <td> abierto
                NodoHtml? cerrar = null;
                for (var n = actual; n != raiz && !regla.Frontera.Contains(n.Etiqueta); n = n.Padre!)
                    if (regla.Cierra.Contains(n.Etiqueta)) cerrar = n;
                if (cerrar != null) actual = cerrar.Padre!;
            }
            var nodo = new NodoHtml { Etiqueta = nombre, Padre = actual };
            foreach (Match a in RxAtributo.Matches(m.Groups[3].Value))
            {
                var valor = a.Groups[3].Success ? a.Groups[3].Value : a.Groups[4].Success ? a.Groups[4].Value : a.Groups[5].Success ? a.Groups[5].Value : "";
                nodo.Atributos.TryAdd(a.Groups[1].Value, WebUtility.HtmlDecode(valor));
            }
            actual.Hijos.Add(nodo);
            actual.Contenido.Add(nodo);
            if (Vacios.Contains(nombre) || m.Groups[4].Value == "/") continue;
            if (nombre is "script" or "style" or "textarea" or "title")
            {
                // texto sin etiquetas hasta su cierre
                var cierre = Regex.Match(html[i..], $@"</{nombre}\s*>", RegexOptions.IgnoreCase);
                var fin = cierre.Success ? i + cierre.Index : html.Length;
                if (fin > i) nodo.Contenido.Add(html[i..fin]);
                i = cierre.Success ? fin + cierre.Length : html.Length;
                continue;
            }
            actual = nodo;
        }
        return raiz;
    }

    private sealed record Compuesto(string? Etiqueta, string? Id, List<string> Clases, List<(string Nombre, string? Valor)> Atributos);

    private static readonly Regex RxCompuesto = new(@"^([A-Za-z][\w-]*|\*)?((?:#[\w-]+|\.[\w-]+|\[[\w-]+(?:=(?:""[^""]*""|'[^']*'|[^\]]*))?\])*)$");
    private static readonly Regex RxParte = new(@"#([\w-]+)|\.([\w-]+)|\[([\w-]+)(?:=(?:""([^""]*)""|'([^']*)'|([^\]]*)))?\]");

    /// <summary>Elementos que casan con el selector. Lanza <see cref="FormatException"/> si el selector no es de los admitidos.</summary>
    public static List<NodoHtml> Seleccionar(NodoHtml raiz, string selector)
    {
        var res = new List<NodoHtml>();
        foreach (var alternativa in selector.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pasos = Pasos(alternativa);
            foreach (var n in raiz.Descendientes())
                if (!res.Contains(n) && Casa(n, pasos, pasos.Count - 1)) res.Add(n);
        }
        return res;
    }

    private static List<(Compuesto C, bool Hijo)> Pasos(string selector)
    {
        var l = new List<(Compuesto, bool)>();
        var trozos = Regex.Replace(selector.Trim(), @"\s*>\s*", " > ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var hijo = false;
        foreach (var t in trozos)
        {
            if (t == ">") { if (l.Count == 0 || hijo) throw new FormatException($"Selector no válido «{selector}»."); hijo = true; continue; }
            var m = RxCompuesto.Match(t);
            if (!m.Success || t.Length == 0) throw new FormatException($"Selector no admitido «{t}»: usa etiqueta, .clase, #id, [atributo] o [atributo=valor].");
            var c = new Compuesto(m.Groups[1].Success && m.Groups[1].Value != "*" ? m.Groups[1].Value.ToLowerInvariant() : null, null, new(), new());
            string? id = null;
            foreach (Match p in RxParte.Matches(m.Groups[2].Value))
            {
                if (p.Groups[1].Success) id = p.Groups[1].Value;
                else if (p.Groups[2].Success) c.Clases.Add(p.Groups[2].Value);
                else c.Atributos.Add((p.Groups[3].Value, p.Groups[4].Success ? p.Groups[4].Value : p.Groups[5].Success ? p.Groups[5].Value : p.Groups[6].Success ? p.Groups[6].Value : null));
            }
            l.Add((c with { Id = id }, hijo));
            hijo = false;
        }
        if (l.Count == 0 || hijo) throw new FormatException($"Selector no válido «{selector}».");
        return l;
    }

    private static bool CasaUno(NodoHtml n, Compuesto c) =>
        (c.Etiqueta == null || n.Etiqueta == c.Etiqueta)
        && (c.Id == null || n.Id == c.Id)
        && c.Clases.All(k => n.Clases.Contains(k))
        && c.Atributos.All(a => n.Atributos.TryGetValue(a.Nombre, out var v) && (a.Valor == null || v == a.Valor));

    private static bool Casa(NodoHtml n, List<(Compuesto C, bool Hijo)> pasos, int k)
    {
        if (!CasaUno(n, pasos[k].C)) return false;
        if (k == 0) return true;
        if (pasos[k].Hijo) return n.Padre is { } p && p.Etiqueta != "#documento" && Casa(p, pasos, k - 1);
        for (var p = n.Padre; p != null && p.Etiqueta != "#documento"; p = p.Padre)
            if (Casa(p, pasos, k - 1)) return true;
        return false;
    }
}

/// <summary>
/// Objetivo «pagina»: se pide una ruta a la app Forja y se comprueba el HTML (estado, textos que deben estar o no estar
/// y, si hace falta, cuántos elementos casan con un selector y qué texto tienen). Lo usan el juego y el verificador.
/// </summary>
public static class ObjetivoPagina
{
    /// <summary>¿Cumple la respuesta el objetivo? <paramref name="detalle"/> explica qué falta (o qué se vio).</summary>
    public static bool Evaluar(MissionObjective o, RespuestaHttp? r, out string detalle)
    {
        if (r is null) { detalle = "sin respuesta"; return false; }
        var html = r.Cuerpo;
        if (r.Estado != o.EstadoEsperado) { detalle = $"HTTP {r.Estado} (se esperaba {o.EstadoEsperado})"; return false; }
        // el HTML se compara tal cual: «&lt;script&gt;» (escapado) no es lo mismo que «<script>»
        foreach (var t in o.Contiene)
            if (!html.Contains(t, StringComparison.Ordinal)) { detalle = $"la página no contiene «{t}»"; return false; }
        foreach (var t in o.NoContiene)
            if (html.Contains(t, StringComparison.Ordinal)) { detalle = $"la página contiene «{t}» y no debería"; return false; }
        if (!string.IsNullOrWhiteSpace(o.Selector))
        {
            List<NodoHtml> nodos;
            try { nodos = HtmlSimple.Seleccionar(HtmlSimple.Analizar(html), o.Selector); }
            catch (FormatException e) { detalle = e.Message; return false; }
            if (o.Cantidad is int c && nodos.Count != c) { detalle = $"«{o.Selector}» aparece {nodos.Count} veces (se esperaban {c})"; return false; }
            if (o.Minimo is int min && nodos.Count < min) { detalle = $"«{o.Selector}» aparece {nodos.Count} veces (mínimo {min})"; return false; }
            if (o.Cantidad is null && o.Minimo is null && nodos.Count == 0) { detalle = $"no hay ningún «{o.Selector}» en la página"; return false; }
            if (!string.IsNullOrEmpty(o.Texto) && !nodos.Any(n => n.Texto.Contains(o.Texto, StringComparison.OrdinalIgnoreCase)))
            {
                detalle = $"ningún «{o.Selector}» tiene el texto «{o.Texto}»";
                return false;
            }
        }
        detalle = $"HTTP {r.Estado} · página correcta";
        return true;
    }
}
