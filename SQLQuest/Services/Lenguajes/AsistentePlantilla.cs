// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia.Media;
using SQLQuest.Controls.Editor;
using SQLQuest.Services.Nexo;

namespace SQLQuest.Services.Lenguajes;

/// <summary>
/// Editor de las plantillas de Forja (vistas/*.html) y del HTML de publico/: colores de HTML y de las partes de plantilla
/// ({{ }}, {% %}, {# #}), errores con el mismo analizador que usa Forja al pintar, avisos de «| crudo» y de plantillas que
/// no existen, y autocompletado de filtros y etiquetas.
/// </summary>
public sealed class AsistentePlantilla : IAsistenteCodigo
{
    private static readonly Color ColorEtiquetaHtml = Color.Parse("#569CD6");
    private static readonly Color ColorAtributo = Color.Parse("#9CDCFE");
    private static readonly Color ColorValor = Color.Parse("#CE9178");
    private static readonly Color ColorComentario = Color.Parse("#5C6F8F");
    private static readonly Color ColorDelimitador = Color.Parse("#FBBF24");
    private static readonly Color ColorClave = Color.Parse("#C084FC");
    private static readonly Color ColorFiltro = Color.Parse("#DCDCAA");
    private static readonly Color ColorVariable = Color.Parse("#9CDCFE");
    private static readonly Color ColorCadena = Color.Parse("#A7F3D0");
    private static readonly Color ColorNumero = Color.Parse("#FDBA74");
    private static readonly Color ColorLiteral = Color.Parse("#FBBF24");

    /// <summary>Etiquetas {% … %} con su explicación (tarjeta al pasar el ratón y autocompletado).</summary>
    public static readonly IReadOnlyDictionary<string, DocNexo> Etiquetas = new Dictionary<string, DocNexo>(StringComparer.Ordinal)
    {
        ["if"] = new("{% if condicion %} … {% elif otra %} … {% else %} … {% fin %}", "Pinta una parte u otra según una condición (una expresión de Nexo).", "{% if cliente.saldo < 0 %}<b>En números rojos</b>{% fin %}"),
        ["elif"] = new("{% elif condicion %}", "Otra condición dentro de un {% if %}.", "{% if s < 0 %}rojo{% elif s == 0 %}cero{% else %}verde{% fin %}"),
        ["else"] = new("{% else %}", "Lo que se pinta si ninguna condición se cumple. Dentro de un {% for %}: lo que se pinta si la lista está vacía.", "{% for c in clientes %}…{% else %}Sin clientes{% fin %}"),
        ["for"] = new("{% for x in lista %} … {% fin %}", "Repite el contenido por cada elemento. Dentro tienes bucle.indice (1, 2…), bucle.primero, bucle.ultimo y bucle.largo. Con un dict: {% for clave, valor in d %}.", "{% for c in clientes %}<li>{{ c.nombre }}</li>{% fin %}"),
        ["let"] = new("{% let nombre = expresion %}", "Guarda un valor para usarlo después en la plantilla.", "{% let total = suma([c.saldo for c in cuentas]) %}"),
        ["bloque"] = new("{% bloque nombre %} … {% fin %}", "Un hueco con nombre. La plantilla que hace {% extiende %} lo rellena con su propio {% bloque %} del mismo nombre; si no, se queda el contenido por defecto.", "{% bloque contenido %}{% fin %}"),
        ["extiende"] = new("{% extiende \"base.html\" %}", "Hereda de otra plantilla (ruta dentro de vistas/). Tiene que ser lo primero; después solo cuentan los {% bloque %}.", "{% extiende \"base.html\" %}\n{% bloque contenido %}<h1>Clientes</h1>{% fin %}"),
        ["incluye"] = new("{% incluye \"parciales/menu.html\" %}", "Pinta otra plantilla aquí mismo, con los mismos datos.", "{% incluye \"parciales/menu.html\" %}"),
        ["fin"] = new("{% fin %}", "Cierra el {% if %}, {% for %} o {% bloque %} abierto más cercano.", "{% if x %}…{% fin %}"),
    };

    private readonly string _archivo;
    private readonly Func<HashSet<string>?> _permitidos;
    private readonly Func<IReadOnlyDictionary<string, string>?>? _proyecto;

    /// <param name="archivo">Ruta relativa al proyecto (vistas/… o publico/…). Solo las de vistas/ son plantillas.</param>
    public AsistentePlantilla(string archivo, Func<HashSet<string>?> permitidos, Func<IReadOnlyDictionary<string, string>?>? proyecto = null)
    {
        _archivo = archivo.Replace('\\', '/');
        _permitidos = permitidos;
        _proyecto = proyecto;
    }

    /// <summary>true si el archivo es una plantilla (está en vistas/); en publico/ el HTML se sirve tal cual.</summary>
    public bool EsPlantilla => _archivo.StartsWith(Plantillas.Carpeta + "/", StringComparison.Ordinal);

    // ───────────────────────── trozos ─────────────────────────

    private enum Tipo { Html, Salida, Etiqueta, Comentario }

    private readonly record struct Trozo(Tipo Tipo, int Ini, int Fin, bool Cerrado);

    /// <summary>Divide el texto en HTML y partes de plantilla (sin lanzar nunca: el texto puede estar a medio escribir).</summary>
    private List<Trozo> Trocear(string s)
    {
        var l = new List<Trozo>();
        int i = 0, html = 0;
        while (i < s.Length)
        {
            if (EsPlantilla && s[i] == '{' && i + 1 < s.Length && s[i + 1] is '{' or '%' or '#')
            {
                if (i > html) l.Add(new Trozo(Tipo.Html, html, i, true));
                var cierre = s[i + 1] switch { '{' => "}}", '%' => "%}", _ => "#}" };
                var fin = s.IndexOf(cierre, i + 2, StringComparison.Ordinal);
                var tipo = s[i + 1] switch { '{' => Tipo.Salida, '%' => Tipo.Etiqueta, _ => Tipo.Comentario };
                if (fin < 0) { l.Add(new Trozo(tipo, i, s.Length, false)); return l; }
                l.Add(new Trozo(tipo, i, fin + 2, true));
                i = html = fin + 2;
                continue;
            }
            i++;
        }
        if (s.Length > html) l.Add(new Trozo(Tipo.Html, html, s.Length, true));
        return l;
    }

    // ───────────────────────── colores ─────────────────────────

    private static readonly Regex RxComentarioHtml = new(@"<!--.*?(-->|$)", RegexOptions.Singleline);
    private static readonly Regex RxEtiquetaHtml = new(@"</?([A-Za-z][\w:-]*)((?:\s+[^\s=>/]+(?:\s*=\s*(?:""[^""]*""|'[^']*'|[^\s>]+))?)*)\s*/?>?");
    private static readonly Regex RxAtributo = new(@"([^\s=>/]+)(?:\s*=\s*(""[^""]*""|'[^']*'|[^\s>]+))?");
    private static readonly Regex RxCodigo = new(@"""(?:\\.|[^""\\])*""?|'(?:\\.|[^'\\])*'?|\b\d+(?:\.\d+)?\b|[A-Za-z_]\w*|\|\|?");

    public List<TokenColor> Colorear(string texto)
    {
        var r = new List<TokenColor>();
        foreach (var t in Trocear(texto))
        {
            switch (t.Tipo)
            {
                case Tipo.Html:
                    ColorearHtml(texto, t.Ini, t.Fin, r);
                    break;
                case Tipo.Comentario:
                    r.Add(new TokenColor(t.Ini, t.Fin - t.Ini, ColorComentario, Cursiva: true));
                    break;
                default:
                    ColorearPlantilla(texto, t, r);
                    break;
            }
        }
        return r;
    }

    private static void ColorearHtml(string s, int ini, int fin, List<TokenColor> r)
    {
        var trozo = s[ini..fin];
        var comentarios = RxComentarioHtml.Matches(trozo).Select(m => (m.Index, m.Length)).ToList();
        foreach (var (ci, cl) in comentarios) r.Add(new TokenColor(ini + ci, cl, ColorComentario, Cursiva: true));
        bool EnComentario(int p) => comentarios.Any(c => p >= c.Index && p < c.Index + c.Length);
        foreach (Match m in RxEtiquetaHtml.Matches(trozo))
        {
            if (EnComentario(m.Index)) continue;
            var nombre = m.Groups[1];
            // «<» o «</» y el nombre de la etiqueta
            r.Add(new TokenColor(ini + m.Index, nombre.Index + nombre.Length - m.Index, ColorEtiquetaHtml));
            var attrs = m.Groups[2];
            foreach (Match a in RxAtributo.Matches(attrs.Value))
            {
                r.Add(new TokenColor(ini + attrs.Index + a.Groups[1].Index, a.Groups[1].Length, ColorAtributo));
                if (a.Groups[2].Success) r.Add(new TokenColor(ini + attrs.Index + a.Groups[2].Index, a.Groups[2].Length, ColorValor));
            }
            var cola = m.Index + m.Length;
            var cierre = trozo.LastIndexOf('>', Math.Max(0, cola - 1));
            if (cierre >= attrs.Index + attrs.Length && cierre < cola)
            {
                var desde = cierre > 0 && trozo[cierre - 1] == '/' ? cierre - 1 : cierre;
                r.Add(new TokenColor(ini + desde, cierre - desde + 1, ColorEtiquetaHtml));
            }
        }
    }

    private void ColorearPlantilla(string s, Trozo t, List<TokenColor> r)
    {
        r.Add(new TokenColor(t.Ini, 2, ColorDelimitador, Negrita: true));
        var finContenido = t.Cerrado ? t.Fin - 2 : t.Fin;
        if (t.Cerrado) r.Add(new TokenColor(t.Fin - 2, 2, ColorDelimitador, Negrita: true));
        var contenido = s[(t.Ini + 2)..finContenido];
        bool primeraPalabra = t.Tipo == Tipo.Etiqueta;
        bool trasBarra = false;
        foreach (Match m in RxCodigo.Matches(contenido))
        {
            var pos = t.Ini + 2 + m.Index;
            var v = m.Value;
            if (v is "|")
            {
                trasBarra = true;
                r.Add(new TokenColor(pos, 1, ColorDelimitador));
                continue;
            }
            if (v is "||") continue;
            if (v[0] is '"' or '\'') { r.Add(new TokenColor(pos, v.Length, ColorCadena)); trasBarra = false; primeraPalabra = false; continue; }
            if (char.IsDigit(v[0])) { r.Add(new TokenColor(pos, v.Length, ColorNumero)); primeraPalabra = false; continue; }
            if (primeraPalabra)
            {
                primeraPalabra = false;
                var doc = Etiquetas.TryGetValue(v, out var d) ? d : null;
                r.Add(new TokenColor(pos, v.Length, doc != null ? ColorClave : EditorInteligente.ColorError, doc?.Tarjeta(), Negrita: true));
                continue;
            }
            if (trasBarra)
            {
                trasBarra = false;
                var ayuda = Plantillas.Filtros.TryGetValue(v, out var que)
                    ? new DocNexo($"| {v}", que, $"{{{{ valor | {v} }}}}").Tarjeta()
                    : null;
                r.Add(new TokenColor(pos, v.Length, ayuda != null ? (v == "crudo" ? EditorInteligente.ColorAviso : ColorFiltro) : EditorInteligente.ColorError, ayuda));
                continue;
            }
            if (v is "true" or "false" or "null") { r.Add(new TokenColor(pos, v.Length, ColorLiteral)); continue; }
            if (v is "and" or "or" or "not" or "in" or "if" or "else" or "for") { r.Add(new TokenColor(pos, v.Length, ColorClave)); continue; }
            if (v == "bucle")
            {
                r.Add(new TokenColor(pos, v.Length, ColorVariable,
                    new DocNexo("bucle (dentro de un {% for %})", "Datos de la vuelta actual: bucle.indice (1, 2…), bucle.indice0 (0, 1…), bucle.primero, bucle.ultimo y bucle.largo.", "{% if not bucle.ultimo %}, {% fin %}").Tarjeta()));
                continue;
            }
            r.Add(new TokenColor(pos, v.Length, ColorVariable));
        }
    }

    // ───────────────────────── linter ─────────────────────────

    private static readonly Regex RxRutaEtiqueta = new(@"\{%-?\s*(extiende|incluye|extends|include)\s+(""([^""]*)""|'([^']*)')");
    private static readonly Regex RxCrudo = new(@"\|\s*(crudo)\b");

    public List<Diagnostico> Diagnosticar(string texto)
    {
        var res = new List<Diagnostico>();
        if (!EsPlantilla) return res;
        var lineas = new List<int> { 0 };
        for (var i = 0; i < texto.Length; i++) if (texto[i] == '\n') lineas.Add(i + 1);
        int Offset(int linea, int col) =>
            linea <= 0 ? 0 : Math.Clamp(lineas[Math.Min(linea - 1, lineas.Count - 1)] + Math.Max(0, col - 1), 0, Math.Max(0, texto.Length - 1));
        try
        {
            foreach (var e in Plantillas.Diagnosticar(texto, _archivo, _permitidos()))
            {
                var off = Offset(e.Linea, e.Columna);
                var len = 1;
                while (off + len < texto.Length && char.IsLetterOrDigit(texto[off]) && (char.IsLetterOrDigit(texto[off + len]) || texto[off + len] == '_')) len++;
                if (len == 1 && off + 1 < texto.Length && texto[off] == '{') len = 2;
                res.Add(new Diagnostico(off, len, Gravedad.Error, e.Mensaje));
            }
        }
        catch { /* el análisis nunca rompe el editor */ }

        // {% extiende %} / {% incluye %} a una plantilla que no existe
        IReadOnlyDictionary<string, string>? p;
        try { p = _proyecto?.Invoke(); } catch { p = null; }
        foreach (Match m in RxRutaEtiqueta.Matches(texto))
        {
            var g = m.Groups[3].Success ? m.Groups[3] : m.Groups[4];
            var rel = Plantillas.RutaVista(g.Value, out var error);
            if (rel is null) res.Add(new Diagnostico(g.Index, Math.Max(1, g.Length), Gravedad.Error, error!));
            else if (rel == _archivo) res.Add(new Diagnostico(g.Index, g.Length, Gravedad.Error, "Una plantilla no puede extenderse ni incluirse a sí misma."));
            else if (p is not null && !p.ContainsKey(rel))
                res.Add(new Diagnostico(g.Index, Math.Max(1, g.Length), Gravedad.Aviso, $"No existe la plantilla {rel} (la ruta es relativa a vistas/)."));
        }
        // | crudo: el escape desactivado es la puerta del XSS
        foreach (Match m in RxCrudo.Matches(texto))
        {
            if (!DentroDeSalida(texto, m.Index)) continue;
            res.Add(new Diagnostico(m.Groups[1].Index, m.Groups[1].Length, Gravedad.Info,
                "«crudo» pinta el valor sin escapar. Si viene de un cliente o de un formulario, un <script> en el dato se ejecutaría en el navegador (XSS). Úsalo solo con HTML de confianza."));
        }
        return res;
    }

    private bool DentroDeSalida(string texto, int pos) =>
        Trocear(texto).Any(t => t.Tipo == Tipo.Salida && pos > t.Ini && pos < t.Fin);

    // ───────────────────────── autocompletado ─────────────────────────

    /// <summary>Qué se está escribiendo en el cursor: un filtro tras «|», una etiqueta tras «{%» o nada.</summary>
    private (string Palabra, IEnumerable<string> Opciones)? Contexto(string texto, int cursor)
    {
        if (!EsPlantilla) return null;
        cursor = Math.Clamp(cursor, 0, texto.Length);
        var t = Trocear(texto).FirstOrDefault(x => x.Tipo is Tipo.Salida or Tipo.Etiqueta && cursor > x.Ini + 1 && (cursor < x.Fin || !x.Cerrado));
        if (t == default) return null;
        var (palabra, ini) = Textos.PalabraAntes(texto, cursor);
        var antes = texto[(t.Ini + 2)..ini];
        if (t.Tipo == Tipo.Etiqueta && antes.Trim().Length == 0)
            return (palabra, Etiquetas.Keys.Where(k => k is not ("elif" or "else" or "fin")).Concat(new[] { "elif", "else", "fin" }));
        var sinEspacios = antes.TrimEnd();
        if (sinEspacios.EndsWith('|') && !sinEspacios.EndsWith("||", StringComparison.Ordinal))
            return (palabra, Plantillas.Filtros.Keys.Where(f => f != "crudo").Append("crudo"));
        return null;
    }

    public string? Sugerir(string texto, int cursor)
    {
        var c = Contexto(texto, cursor);
        return c is { } x && x.Palabra.Length > 0 ? Textos.Completar(x.Palabra, x.Opciones, respetarCaja: false) : null;
    }

    public IReadOnlyList<string> Candidatas(string texto, int cursor)
    {
        var c = Contexto(texto, cursor);
        if (c is not { } x) return Array.Empty<string>();
        return x.Opciones.Where(o => o.StartsWith(x.Palabra, StringComparison.Ordinal) && o != x.Palabra).ToList();
    }
}
