// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SQLQuest.Services.Nexo;

// ═══════════════════════════════════════════════════════════════════════════════════════════════
// Motor de plantillas de Forja (vistas/*.html).
//
//   {{ expr }}                      valor escapado para HTML (base contra el XSS)
//   {{ expr | crudo }}              sin escapar (solo para HTML de confianza)
//   {{ expr | mayus | moneda }}     filtros encadenados; con argumentos: {{ x | truncar(20) }}
//   {% if c %} … {% elif c %} … {% else %} … {% fin %}
//   {% for x in lista %} … {% else %} (si está vacía) … {% fin %}     dentro: bucle.indice, bucle.primero…
//   {% for clave, valor in dict %} … {% fin %}
//   {% let total = a + b %}
//   {% extiende "base.html" %}  +  {% bloque nombre %} … {% fin %}
//   {% incluye "parciales/menu.html" %}
//   {# comentario #}
//
// Las expresiones son expresiones de Nexo (las evalúa el intérprete). Una etiqueta {% %} sola en su línea no deja
// una línea en blanco en el HTML.
// ═══════════════════════════════════════════════════════════════════════════════════════════════

internal abstract class NodoP { public int Linea; }

internal sealed class PTexto : NodoP { public string Texto = ""; }

internal sealed class PFiltro
{
    public string Nombre = "";
    public List<Expr> Args = new();
    public int Linea;
}

internal sealed class PSalida : NodoP
{
    public Expr Ex = null!;
    public List<PFiltro> Filtros = new();
}

internal sealed class PSi : NodoP { public List<(Expr? Cond, List<NodoP> Cuerpo)> Ramas = new(); }

internal sealed class PPara : NodoP
{
    public string V1 = "";
    public string? V2;
    public Expr Iter = null!;
    public List<NodoP> Cuerpo = new();
    public List<NodoP>? SiVacio;
}

internal sealed class PLet : NodoP { public string Nombre = ""; public Expr Valor = null!; }

internal sealed class PBloque : NodoP { public string Nombre = ""; public string Archivo = ""; public List<NodoP> Cuerpo = new(); }

internal sealed class PIncluye : NodoP { public string Ruta = ""; }

/// <summary>Plantilla ya analizada.</summary>
internal sealed class PlantillaCompilada
{
    public string Archivo = "";
    public List<NodoP> Nodos = new();
    /// <summary>Plantilla de la que hereda ({% extiende %}), o null.</summary>
    public string? Padre;
    public int LineaPadre;
    /// <summary>Todos los bloques definidos (también los anidados), por nombre.</summary>
    public readonly Dictionary<string, PBloque> Bloques = new(StringComparer.Ordinal);
}

/// <summary>Texto HTML que ya es seguro (no se vuelve a escapar).</summary>
internal sealed record HtmlSeguro(string Html)
{
    public override string ToString() => Html;
}

public static class Plantillas
{
    /// <summary>Carpeta de las plantillas dentro del proyecto.</summary>
    public const string Carpeta = "vistas";

    /// <summary>Filtros disponibles: nombre → descripción (para el linter, la ayuda y los mensajes de error).</summary>
    public static readonly IReadOnlyDictionary<string, string> Filtros = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["crudo"] = "No escapa el HTML. Solo para contenido de confianza: con datos del usuario abre la puerta al XSS.",
        ["escapar"] = "Escapa el HTML ahora (es lo que ya hace {{ }} por defecto).",
        ["mayus"] = "Texto en MAYÚSCULAS.",
        ["minus"] = "Texto en minúsculas.",
        ["capital"] = "Primera letra en mayúscula y el resto en minúscula.",
        ["titulo"] = "Cada Palabra Con Mayúscula Inicial.",
        ["recortar"] = "Quita los espacios del principio y del final.",
        ["largo"] = "Número de elementos de una lista o diccionario, o de caracteres de un texto.",
        ["defecto"] = "defecto(valor): si es null o \"\", usa ese valor.",
        ["unir"] = "unir(separador=\", \"): une los elementos de una lista en un texto.",
        ["primero"] = "Primer elemento de una lista (o primer carácter).",
        ["ultimo"] = "Último elemento de una lista (o último carácter).",
        ["json"] = "Convierte el valor a JSON (seguro dentro de <script>).",
        ["moneda"] = "moneda(simbolo=\"€\", decimales=2): 1234.5 → 1.234,50 €.",
        ["numero"] = "numero(decimales=0): separador de miles a la española, 1234567 → 1.234.567.",
        ["redondear"] = "redondear(decimales=0): redondea un número.",
        ["fecha"] = "fecha(formato=\"corta\"): \"2026-12-14\" → 14/12/2026. Formatos: corta, larga, hora o un patrón como \"dd/MM/yyyy HH:mm\".",
        ["truncar"] = "truncar(largo=50, final=\"…\"): corta los textos largos.",
        ["url"] = "Codifica el texto para ponerlo en una URL (?q=…).",
        ["saltos"] = "Escapa el texto y convierte los saltos de línea en <br>.",
    };

    private const int MaxAnidamiento = 20;
    private const int MaxSalida = 5_000_000;
    // Formato español hecho a mano: el juego no depende de ICU (con globalización invariante no existe «es-ES»).
    private static readonly NumberFormatInfo NumEs = new()
    {
        NumberDecimalSeparator = ",", NumberGroupSeparator = ".", NumberGroupSizes = new[] { 3 }, NegativeSign = "-",
    };
    private static readonly DateTimeFormatInfo FechaEs = CrearFechaEs();

    private static DateTimeFormatInfo CrearFechaEs()
    {
        var f = (DateTimeFormatInfo)CultureInfo.InvariantCulture.DateTimeFormat.Clone();
        var meses = new[] { "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre", "" };
        f.MonthNames = meses;
        f.MonthGenitiveNames = meses;
        var cortos = meses.Select(m => m.Length > 3 ? m[..3] : m).ToArray();
        f.AbbreviatedMonthNames = cortos;
        f.AbbreviatedMonthGenitiveNames = cortos;
        f.DayNames = new[] { "domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado" };
        f.AbbreviatedDayNames = new[] { "dom", "lun", "mar", "mié", "jue", "vie", "sáb" };
        return f;
    }

    // ───────────────────────────── análisis ─────────────────────────────

    private enum TipoTrozo { Texto, Salida, Etiqueta, Comentario }

    private sealed class Trozo
    {
        public TipoTrozo Tipo;
        public string Texto = "";
        public int Linea, Col;
        /// <summary>Posición del contenido (tras «{{» o «{%»), para que los errores apunten a la expresión.</summary>
        public int LineaIn, ColIn;
    }

    /// <summary>Analiza el texto de una plantilla. Lanza <see cref="NexoSintaxisError"/> con archivo y línea si está mal escrita.</summary>
    internal static PlantillaCompilada Analizar(string fuente, string archivo, List<(string, int, int)>? usos = null)
    {
        usos ??= new();
        var trozos = Trocear(fuente, archivo);
        QuitarLineasDeEtiqueta(trozos);
        var pl = new PlantillaCompilada { Archivo = archivo };
        int i = 0;
        // {% extiende %} tiene que ir lo primero (solo se admiten espacios y comentarios antes)
        for (int k = 0; k < trozos.Count; k++)
        {
            var t = trozos[k];
            if (t.Tipo == TipoTrozo.Comentario || (t.Tipo == TipoTrozo.Texto && string.IsNullOrWhiteSpace(t.Texto))) continue;
            if (t.Tipo == TipoTrozo.Etiqueta && PrimeraPalabra(t.Texto) == "extiende")
            {
                pl.Padre = RutaLiteral(t, "extiende", archivo);
                pl.LineaPadre = t.Linea;
                i = k + 1;
            }
            break;
        }
        var nodos = Nodos(trozos, ref i, archivo, usos, pl, null, out var cierre);
        if (cierre != null)
            throw new NexoSintaxisError($"«{{% {cierre.Texto} %}}» sin un bloque abierto que cerrar.", cierre.Linea, cierre.Col, archivo);
        pl.Nodos = nodos;
        return pl;
    }

    /// <summary>
    /// Errores de sintaxis y de características bloqueadas de una plantilla, sin pintarla (para el editor y el panel de problemas).
    /// Lista vacía = la plantilla está bien escrita.
    /// </summary>
    public static List<NexoErrorInfo> Diagnosticar(string fuente, string archivo, HashSet<string>? permitidos)
    {
        var l = new List<NexoErrorInfo>();
        var usos = new List<(string, int, int)>();
        try
        {
            Nexo.EnHilo(() => Analizar(fuente, archivo, usos));
        }
        catch (NexoSintaxisError e)
        {
            l.Add(new NexoErrorInfo { Tipo = "ErrorSintaxis", Mensaje = e.Mensaje, Linea = e.Linea, Columna = e.Columna, Archivo = archivo });
            return l;
        }
        if (permitidos != null)
            foreach (var (id, linea, col) in usos.Distinct())
                if (!permitidos.Contains(id))
                    l.Add(new NexoErrorInfo { Tipo = "ErrorBloqueo", Mensaje = NexoCaracteristicas.MensajeBloqueo(id), Linea = linea, Columna = col, Archivo = archivo });
        return l;
    }

    private static string PrimeraPalabra(string s)
    {
        s = s.TrimStart();
        int n = 0;
        while (n < s.Length && (char.IsLetterOrDigit(s[n]) || s[n] == '_')) n++;
        return s[..n];
    }

    /// <summary>Divide el texto en trozos: texto, {{ }}, {% %} y {# #}.</summary>
    private static List<Trozo> Trocear(string src, string archivo)
    {
        var l = new List<Trozo>();
        int i = 0, linea = 1, col = 1;
        var texto = new StringBuilder();
        int lineaTexto = 1, colTexto = 1;

        void Avanzar(int n)
        {
            for (int k = 0; k < n && i < src.Length; k++, i++)
            {
                if (src[i] == '\n') { linea++; col = 1; } else col++;
            }
        }
        void CerrarTexto()
        {
            if (texto.Length > 0) l.Add(new Trozo { Tipo = TipoTrozo.Texto, Texto = texto.ToString(), Linea = lineaTexto, Col = colTexto });
            texto.Clear();
        }

        while (i < src.Length)
        {
            if (src[i] == '{' && i + 1 < src.Length && src[i + 1] is '{' or '%' or '#')
            {
                CerrarTexto();
                char tipo = src[i + 1];
                int lin0 = linea, col0 = col;
                Avanzar(2);
                int linIn = linea, colIn = col;
                int ini = i;
                int fin = tipo switch
                {
                    '#' => src.IndexOf("#}", i, StringComparison.Ordinal),
                    '%' => BuscarCierre(src, i, '%'),
                    _ => BuscarCierre(src, i, '}'),
                };
                if (fin < 0)
                {
                    var esperado = tipo switch { '#' => "#}", '%' => "%}", _ => "}}" };
                    throw new NexoSintaxisError($"Falta «{esperado}» para cerrar lo que se abrió aquí.", lin0, col0, archivo);
                }
                var contenido = src[ini..fin];
                Avanzar(fin - i + 2);
                var t = new Trozo
                {
                    Tipo = tipo switch { '#' => TipoTrozo.Comentario, '%' => TipoTrozo.Etiqueta, _ => TipoTrozo.Salida },
                    Texto = contenido, Linea = lin0, Col = col0, LineaIn = linIn, ColIn = colIn,
                };
                if (t.Tipo != TipoTrozo.Comentario && string.IsNullOrWhiteSpace(contenido))
                    throw new NexoSintaxisError(tipo == '%' ? "Etiqueta vacía «{% %}»." : "Expresión vacía «{{ }}».", lin0, col0, archivo);
                l.Add(t);
                lineaTexto = linea; colTexto = col;
                continue;
            }
            if (texto.Length == 0) { lineaTexto = linea; colTexto = col; }
            texto.Append(src[i]);
            Avanzar(1);
        }
        CerrarTexto();
        return l;
    }

    /// <summary>Busca «}}» o «%}» fuera de cadenas y de paréntesis/llaves (un dict literal puede contener «}}»).</summary>
    private static int BuscarCierre(string s, int desde, char tipo)
    {
        int prof = 0;
        char? comilla = null;
        for (int j = desde; j < s.Length; j++)
        {
            char c = s[j];
            if (comilla != null)
            {
                if (c == '\\') j++;
                else if (c == comilla) comilla = null;
                continue;
            }
            if (c is '"' or '\'') { comilla = c; continue; }
            if (c == '\n' && tipo == '}' && prof == 0 && j + 1 < s.Length && s[j + 1] == '\n') return -1;
            if (tipo == '%' && c == '%' && j + 1 < s.Length && s[j + 1] == '}' && prof == 0) return j;
            if (tipo == '}' && c == '}' && prof == 0 && j + 1 < s.Length && s[j + 1] == '}') return j;
            if (c is '(' or '[' or '{') prof++;
            else if (c is ')' or ']' or '}') prof = Math.Max(0, prof - 1);
        }
        return -1;
    }

    /// <summary>Una etiqueta {% %} o un comentario solos en su línea no dejan una línea en blanco en el HTML.</summary>
    private static void QuitarLineasDeEtiqueta(List<Trozo> l)
    {
        for (int k = 0; k < l.Count; k++)
        {
            var t = l[k];
            if (t.Tipo is not (TipoTrozo.Etiqueta or TipoTrozo.Comentario)) continue;
            // {% incluye %} pinta contenido en su sitio: su línea se queda como está
            if (t.Tipo == TipoTrozo.Etiqueta && PrimeraPalabra(t.Texto) is "incluye" or "include") continue;
            var antes = k > 0 && l[k - 1].Tipo == TipoTrozo.Texto ? l[k - 1] : null;
            var despues = k + 1 < l.Count && l[k + 1].Tipo == TipoTrozo.Texto ? l[k + 1] : null;
            // lo de antes: desde el último salto de línea solo hay espacios (o es el principio del archivo)
            bool inicioLinea;
            int corteAntes = -1;
            if (antes == null) inicioLinea = k == 0;
            else
            {
                int nl = antes.Texto.LastIndexOf('\n');
                var cola = antes.Texto[(nl + 1)..];
                inicioLinea = cola.Trim(' ', '\t').Length == 0 && (nl >= 0 || k == 1);
                corteAntes = nl + 1;
            }
            if (!inicioLinea) continue;
            // lo de después: hasta el siguiente salto solo hay espacios (o es el final del archivo)
            int corteDespues;
            if (despues == null)
            {
                if (k + 1 < l.Count) continue;
                corteDespues = 0;
            }
            else
            {
                int nl = despues.Texto.IndexOf('\n');
                var cabeza = nl >= 0 ? despues.Texto[..nl] : despues.Texto;
                if (cabeza.Trim(' ', '\t', '\r').Length != 0) continue;
                if (nl < 0 && k + 2 < l.Count) continue;
                corteDespues = nl >= 0 ? nl + 1 : despues.Texto.Length;
            }
            if (antes != null && corteAntes >= 0) antes.Texto = antes.Texto[..corteAntes];
            if (despues != null)
            {
                // la línea del texto que sigue empieza una más abajo
                if (corteDespues > 0 && despues.Texto[..corteDespues].Contains('\n')) { despues.Linea++; despues.Col = 1; }
                despues.Texto = despues.Texto[corteDespues..];
            }
        }
        l.RemoveAll(t => t.Tipo == TipoTrozo.Texto && t.Texto.Length == 0);
    }

    private static readonly Regex RxFor = new(@"^for\s+([A-Za-z_]\w*)(?:\s*,\s*([A-Za-z_]\w*))?\s+in\s+(.+)$", RegexOptions.Singleline);
    private static readonly Regex RxLet = new(@"^let\s+([A-Za-z_]\w*)\s*=(?!=)\s*(.+)$", RegexOptions.Singleline);
    private static readonly Regex RxNombre = new(@"^[A-Za-z_]\w*$");

    private static readonly HashSet<string> Cierres = new(StringComparer.Ordinal) { "fin", "endif", "endfor", "endbloque", "endblock" };

    /// <summary>Lee nodos hasta el final o hasta una etiqueta de cierre/rama (fin, elif, else), que devuelve en <paramref name="cierre"/>.</summary>
    private static List<NodoP> Nodos(List<Trozo> l, ref int i, string archivo, List<(string, int, int)> usos,
        PlantillaCompilada pl, string? dentroDe, out Trozo? cierre)
    {
        var nodos = new List<NodoP>();
        cierre = null;
        while (i < l.Count)
        {
            var t = l[i];
            switch (t.Tipo)
            {
                case TipoTrozo.Texto:
                    nodos.Add(new PTexto { Texto = t.Texto, Linea = t.Linea });
                    i++;
                    continue;
                case TipoTrozo.Comentario:
                    i++;
                    continue;
                case TipoTrozo.Salida:
                    nodos.Add(Salida(t, archivo, usos));
                    i++;
                    continue;
            }
            // etiqueta
            var txt = t.Texto.Trim();
            var palabra = PrimeraPalabra(txt);
            var resto = txt[palabra.Length..].Trim();
            int colResto = t.ColIn + (t.Texto.Length - t.Texto.TrimStart().Length) + palabra.Length + 1;
            Expr Ex(string fuente) => Expresion(fuente, archivo, t.LineaIn, colResto, usos);
            switch (palabra)
            {
                case "fin" or "endif" or "endfor" or "endbloque" or "endblock" or "elif" or "else":
                    if (palabra != "elif" && resto.Length > 0 && !Cierres.Contains(palabra + " " + resto) && palabra != "fin")
                        throw new NexoSintaxisError($"«{{% {palabra} %}}» no lleva nada detrás.", t.Linea, t.Col, archivo);
                    cierre = t;
                    i++;
                    return nodos;
                case "if":
                    {
                        if (resto.Length == 0) throw new NexoSintaxisError("Falta la condición: {% if condicion %}.", t.Linea, t.Col, archivo);
                        var si = new PSi { Linea = t.Linea };
                        var cond = Ex(resto);
                        i++;
                        while (true)
                        {
                            var cuerpo = Nodos(l, ref i, archivo, usos, pl, "if", out var c);
                            si.Ramas.Add((cond, cuerpo));
                            if (c == null) throw new NexoSintaxisError("Falta «{% fin %}» para cerrar este «{% if %}».", t.Linea, t.Col, archivo);
                            var pc = PrimeraPalabra(c.Texto);
                            if (pc == "elif")
                            {
                                if (cond == null) throw new NexoSintaxisError("«{% elif %}» después de «{% else %}».", c.Linea, c.Col, archivo);
                                var r = c.Texto.Trim()[4..].Trim();
                                if (r.Length == 0) throw new NexoSintaxisError("Falta la condición: {% elif condicion %}.", c.Linea, c.Col, archivo);
                                int colC = c.ColIn + (c.Texto.Length - c.Texto.TrimStart().Length) + 5;
                                cond = Expresion(r, archivo, c.LineaIn, colC, usos);
                                continue;
                            }
                            if (pc == "else")
                            {
                                if (cond == null) throw new NexoSintaxisError("Dos «{% else %}» en el mismo «{% if %}».", c.Linea, c.Col, archivo);
                                cond = null;
                                continue;
                            }
                            break;
                        }
                        nodos.Add(si);
                        continue;
                    }
                case "for":
                    {
                        var m = RxFor.Match(txt);
                        if (!m.Success) throw new NexoSintaxisError("Escribe el bucle así: {% for cliente in clientes %} … {% fin %}.", t.Linea, t.Col, archivo);
                        var iterTxt = m.Groups[3].Value;
                        int colIter = t.ColIn + (t.Texto.Length - t.Texto.TrimStart().Length) + m.Groups[3].Index;
                        var para = new PPara
                        {
                            Linea = t.Linea, V1 = m.Groups[1].Value, V2 = m.Groups[2].Success ? m.Groups[2].Value : null,
                            Iter = Expresion(iterTxt, archivo, t.LineaIn, colIter, usos),
                        };
                        i++;
                        para.Cuerpo = Nodos(l, ref i, archivo, usos, pl, "for", out var c);
                        if (c != null && PrimeraPalabra(c.Texto) == "else")
                            para.SiVacio = Nodos(l, ref i, archivo, usos, pl, "for", out c);
                        if (c == null || PrimeraPalabra(c.Texto) is "elif" or "else")
                            throw new NexoSintaxisError("Falta «{% fin %}» para cerrar este «{% for %}».", t.Linea, t.Col, archivo);
                        nodos.Add(para);
                        continue;
                    }
                case "let":
                    {
                        var m = RxLet.Match(txt);
                        if (!m.Success) throw new NexoSintaxisError("Escribe la variable así: {% let total = a + b %}.", t.Linea, t.Col, archivo);
                        int colV = t.ColIn + (t.Texto.Length - t.Texto.TrimStart().Length) + m.Groups[2].Index;
                        nodos.Add(new PLet { Linea = t.Linea, Nombre = m.Groups[1].Value, Valor = Expresion(m.Groups[2].Value, archivo, t.LineaIn, colV, usos) });
                        i++;
                        continue;
                    }
                case "bloque" or "block":
                    {
                        if (!RxNombre.IsMatch(resto)) throw new NexoSintaxisError("Escribe el bloque así: {% bloque contenido %} … {% fin %}.", t.Linea, t.Col, archivo);
                        if (pl.Bloques.ContainsKey(resto)) throw new NexoSintaxisError($"El bloque «{resto}» ya está definido en esta plantilla.", t.Linea, t.Col, archivo);
                        var b = new PBloque { Linea = t.Linea, Nombre = resto, Archivo = archivo };
                        pl.Bloques[resto] = b;
                        i++;
                        b.Cuerpo = Nodos(l, ref i, archivo, usos, pl, "bloque", out var c);
                        if (c == null || PrimeraPalabra(c.Texto) is "elif" or "else")
                            throw new NexoSintaxisError($"Falta «{{% fin %}}» para cerrar el bloque «{resto}».", t.Linea, t.Col, archivo);
                        nodos.Add(b);
                        continue;
                    }
                case "incluye" or "include":
                    nodos.Add(new PIncluye { Linea = t.Linea, Ruta = RutaLiteral(t, "incluye", archivo) });
                    i++;
                    continue;
                case "extiende" or "extends":
                    throw new NexoSintaxisError("«{% extiende %}» tiene que ser lo primero de la plantilla.", t.Linea, t.Col, archivo);
                default:
                    throw new NexoSintaxisError(
                        $"Etiqueta desconocida «{{% {palabra} %}}». Las válidas son: if, elif, else, for, let, bloque, incluye, extiende y fin.",
                        t.Linea, t.Col, archivo);
            }
        }
        return nodos;
    }

    private static string RutaLiteral(Trozo t, string etiqueta, string archivo)
    {
        var m = Regex.Match(t.Texto.Trim(), "^\\w+\\s+(\"([^\"]+)\"|'([^']+)')$");
        if (!m.Success)
            throw new NexoSintaxisError($"Escribe la ruta entre comillas: {{% {etiqueta} \"parciales/menu.html\" %}}.", t.Linea, t.Col, archivo);
        return m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
    }

    private static Expr Expresion(string fuente, string archivo, int linea, int col, List<(string, int, int)> usos)
    {
        // las columnas de un salto de línea en adelante no se pueden calcular bien: se aproxima a la de la etiqueta
        return Parser.AnalizarExpresion(fuente, archivo, linea, col, usos);
    }

    /// <summary>{{ expr | filtro | filtro(args) }}</summary>
    private static PSalida Salida(Trozo t, string archivo, List<(string, int, int)> usos)
    {
        var partes = PartirFiltros(t.Texto);
        int col = t.ColIn;
        var s = new PSalida { Linea = t.Linea };
        for (int k = 0; k < partes.Count; k++)
        {
            var (texto, desde) = partes[k];
            int c = col + desde + (texto.Length - texto.TrimStart().Length);
            if (string.IsNullOrWhiteSpace(texto))
                throw new NexoSintaxisError(k == 0 ? "Falta la expresión antes de «|»." : "Falta el nombre del filtro después de «|».", t.LineaIn, c, archivo);
            if (k == 0) { s.Ex = Expresion(texto.Trim(), archivo, t.LineaIn, c, usos); continue; }
            var ex = Expresion(texto.Trim(), archivo, t.LineaIn, c, usos);
            var f = ex switch
            {
                Var v => new PFiltro { Nombre = v.Nombre },
                Llamada { Callee: Var v2, KwNombres: null or { Count: 0 } } ll => new PFiltro { Nombre = v2.Nombre, Args = ll.Args },
                _ => throw new NexoSintaxisError("Después de «|» va un filtro: {{ total | moneda }} o {{ texto | truncar(20) }}.", t.LineaIn, c, archivo),
            };
            if (!Filtros.ContainsKey(f.Nombre))
                throw new NexoSintaxisError($"Filtro desconocido «{f.Nombre}». Los filtros son: {string.Join(", ", Filtros.Keys)}.", t.LineaIn, c, archivo);
            f.Linea = t.LineaIn;
            s.Filtros.Add(f);
        }
        return s;
    }

    /// <summary>Parte por «|» (no «||») fuera de cadenas y paréntesis. Devuelve cada parte con su posición.</summary>
    private static List<(string, int)> PartirFiltros(string s)
    {
        var l = new List<(string, int)>();
        int prof = 0, ini = 0;
        char? comilla = null;
        for (int j = 0; j < s.Length; j++)
        {
            char c = s[j];
            if (comilla != null)
            {
                if (c == '\\') j++;
                else if (c == comilla) comilla = null;
                continue;
            }
            if (c is '"' or '\'') { comilla = c; continue; }
            if (c is '(' or '[' or '{') prof++;
            else if (c is ')' or ']' or '}') prof--;
            else if (c == '|' && prof == 0)
            {
                if (j + 1 < s.Length && s[j + 1] == '|') { j++; continue; }
                l.Add((s[ini..j], ini));
                ini = j + 1;
            }
        }
        l.Add((s[ini..], ini));
        return l;
    }

    // ───────────────────────────── carga ─────────────────────────────

    private sealed class Cache
    {
        public readonly Dictionary<string, (DateTime Fecha, long Tam, PlantillaCompilada Pl)> Items = new(StringComparer.Ordinal);
    }

    /// <summary>
    /// Ruta relativa al proyecto («vistas/clientes/indice.html») de un nombre de plantilla («clientes/indice»).
    /// Devuelve null y el motivo en <paramref name="error"/> si el nombre está vacío o sale de vistas/. La usa también el linter.
    /// </summary>
    public static string? RutaVista(string nombre, out string? error)
    {
        error = null;
        var n = nombre.Replace('\\', '/').Trim().TrimStart('/');
        if (n.StartsWith(Carpeta + "/", StringComparison.Ordinal)) n = n[(Carpeta.Length + 1)..];
        if (n.Length == 0) { error = "Falta el nombre de la plantilla, p. ej. respuesta.vista(\"clientes/indice\", {...})."; return null; }
        if (Path.GetExtension(n).Length == 0) n += ".html";
        if (n.Split('/').Any(seg => seg is ".." or "." || seg.Length == 0) || n.Contains(':') || n.Contains('\0'))
        {
            error = $"Plantilla no válida «{nombre}»: las plantillas solo se buscan dentro de {Carpeta}/ (sin «..»).";
            return null;
        }
        return Carpeta + "/" + n;
    }

    internal static string RutaRelativa(Interprete it, string nombre) =>
        RutaVista(nombre, out var error) ?? throw it.Error(error!.StartsWith("Falta", StringComparison.Ordinal) ? "ErrorValor" : "ErrorSeguridad", error);

    internal static PlantillaCompilada Cargar(Interprete it, string nombre)
    {
        var rel = RutaRelativa(it, nombre);
        if (string.IsNullOrEmpty(it.RaizProyecto)) throw it.Error("ErrorArchivo", "Las plantillas necesitan un proyecto con carpeta vistas/.");
        var full = it.RutaProyecto(rel);
        var raizVistas = Path.GetFullPath(Path.Combine(it.RaizProyecto, Carpeta)).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(raizVistas, StringComparison.Ordinal))
            throw it.Error("ErrorSeguridad", $"Plantilla no válida «{nombre}»: tiene que estar dentro de {Carpeta}/.");
        var fi = new FileInfo(full);
        if (!fi.Exists) throw it.Error("ErrorArchivo", $"No existe la plantilla {rel} (créala dentro de la carpeta {Carpeta}/).");
        if (fi.Length > 1_000_000) throw it.Error("ErrorArchivo", $"La plantilla {rel} es demasiado grande (más de 1 MB).");
        if (!it.Estado.TryGetValue("forja.plantillas", out var o)) it.Estado["forja.plantillas"] = o = new Cache();
        var cache = (Cache)o;
        if (cache.Items.TryGetValue(rel, out var e) && e.Fecha == fi.LastWriteTimeUtc && e.Tam == fi.Length) return e.Pl;
        var usos = new List<(string, int, int)>();
        var pl = Analizar(File.ReadAllText(full), rel, usos);
        if (it.Host.Permitidos is { } permitidos)
            foreach (var (id, linea, col) in usos)
                if (!permitidos.Contains(id))
                    throw new NexoSintaxisError(NexoCaracteristicas.MensajeBloqueo(id), linea, col, rel);
        cache.Items[rel] = (fi.LastWriteTimeUtc, fi.Length, pl);
        return pl;
    }

    // ───────────────────────────── render ─────────────────────────────

    private sealed class Contexto
    {
        public readonly StringBuilder Sb = new();
        public Dictionary<string, PBloque> Bloques = new(StringComparer.Ordinal);
        public int Anidamiento;
    }

    /// <summary>Pinta la plantilla <paramref name="nombre"/> (relativa a vistas/) con los datos dados. La usa <c>respuesta.vista</c>.</summary>
    public static string Renderizar(Interprete it, string nombre, NxDict? datos)
    {
        var env = new Entorno(it.Globales);
        if (datos != null)
            foreach (var kv in datos.Items)
                if (kv.Key is string k && RxNombre.IsMatch(k)) env.Definir(k, kv.Value);
        var ctx = new Contexto();
        Pintar(it, Cargar(it, nombre), env, ctx);
        return ctx.Sb.ToString();
    }

    /// <summary>Pinta una plantilla con herencia: los bloques de las hijas sustituyen a los del padre.</summary>
    private static void Pintar(Interprete it, PlantillaCompilada pl, Entorno env, Contexto ctx)
    {
        if (++ctx.Anidamiento > MaxAnidamiento)
            throw it.Error("ErrorRecursion", $"Demasiadas plantillas anidadas (más de {MaxAnidamiento}): ¿una plantilla se incluye o extiende a sí misma?");
        var bloquesAntes = ctx.Bloques;
        try
        {
            var actual = pl;
            var bloques = new Dictionary<string, PBloque>(ctx.Bloques, StringComparer.Ordinal);
            int saltos = 0;
            while (actual.Padre != null)
            {
                foreach (var kv in actual.Bloques) bloques.TryAdd(kv.Key, kv.Value);
                if (++saltos > MaxAnidamiento) throw it.Error("ErrorRecursion", "La cadena de «extiende» no termina: ¿una plantilla se extiende a sí misma?");
                var hija = actual;
                actual = ConMarco(it, hija.Archivo, hija.LineaPadre, () => Cargar(it, hija.Padre!));
            }
            ctx.Bloques = bloques;
            ConMarco(it, actual.Archivo, 1, () => { PintarNodos(it, actual.Nodos, env, ctx, actual.Archivo); return 0; });
        }
        finally
        {
            ctx.Bloques = bloquesAntes;
            ctx.Anidamiento--;
        }
    }

    private static T ConMarco<T>(Interprete it, string archivo, int linea, Func<T> f)
    {
        var marco = new Marco { Nombre = "<vista " + archivo + ">", Archivo = archivo, Linea = linea, EsPlantilla = true };
        var anterior = it.Actual;
        it.Pila.Add(marco);
        it.Actual = marco;
        try { return f(); }
        finally
        {
            it.Pila.RemoveAt(it.Pila.Count - 1);
            it.Actual = anterior;
        }
    }

    private static object? Evaluar(Interprete it, Expr e, Entorno env, int linea)
    {
        it.Actual.Linea = linea;
        try
        {
            return e.Eval(it, env);
        }
        catch (NexoError ne) when (ne.Tipo == "ErrorNombre" && ne.Mensaje.StartsWith("La variable", StringComparison.Ordinal) && ne.Archivo == it.Actual.Archivo)
        {
            throw it.Error("ErrorNombre", ne.Mensaje + " Una plantilla solo ve los datos que le pasas: respuesta.vista(\"…\", {\"nombre\": valor}).");
        }
    }

    private static void PintarNodos(Interprete it, List<NodoP> nodos, Entorno env, Contexto ctx, string archivo)
    {
        foreach (var n in nodos)
        {
            it.Paso();
            it.Actual.Linea = n.Linea;
            switch (n)
            {
                case PTexto t:
                    ctx.Sb.Append(t.Texto);
                    break;
                case PSalida s:
                    {
                        var v = Evaluar(it, s.Ex, env, n.Linea);
                        foreach (var f in s.Filtros) v = AplicarFiltro(it, f, v, env);
                        ctx.Sb.Append(v switch
                        {
                            HtmlSeguro h => h.Html,
                            null => "",
                            _ => EscaparHtml(it.ATexto(v)),
                        });
                        break;
                    }
                case PSi si:
                    foreach (var (cond, cuerpo) in si.Ramas)
                    {
                        if (cond != null && !Ops.Verdad(Evaluar(it, cond, env, n.Linea))) continue;
                        PintarNodos(it, cuerpo, new Entorno(env), ctx, archivo);
                        break;
                    }
                    break;
                case PPara p:
                    {
                        var coleccion = Evaluar(it, p.Iter, env, n.Linea);
                        if (coleccion == null)
                            throw it.Error("ErrorTipo", "El «for» de la plantilla recibió null: ¿pasaste la lista en los datos de la vista?");
                        List<(object? A, object? B)> items;
                        if (p.V2 != null)
                        {
                            items = coleccion switch
                            {
                                NxDict d => d.Items.Select(kv => ((object?)kv.Key, kv.Value)).ToList(),
                                _ => it.Iterar(coleccion).Select((x, idx) => ((object?)(long)idx, x)).ToList(),
                            };
                        }
                        else items = it.Iterar(coleccion).Select(x => (x, (object?)null)).ToList();
                        if (items.Count == 0)
                        {
                            if (p.SiVacio != null) PintarNodos(it, p.SiVacio, new Entorno(env), ctx, archivo);
                            break;
                        }
                        for (int k = 0; k < items.Count; k++)
                        {
                            var e = new Entorno(env);
                            e.Definir(p.V1, items[k].A);
                            if (p.V2 != null) e.Definir(p.V2, items[k].B);
                            var bucle = new NxDict();
                            bucle.Items["indice"] = (long)(k + 1);
                            bucle.Items["indice0"] = (long)k;
                            bucle.Items["primero"] = k == 0;
                            bucle.Items["ultimo"] = k == items.Count - 1;
                            bucle.Items["largo"] = (long)items.Count;
                            e.Definir("bucle", bucle);
                            PintarNodos(it, p.Cuerpo, e, ctx, archivo);
                        }
                        break;
                    }
                case PLet l:
                    env.Definir(l.Nombre, Evaluar(it, l.Valor, env, n.Linea));
                    break;
                case PBloque b:
                    {
                        var usar = ctx.Bloques.TryGetValue(b.Nombre, out var sobre) ? sobre : b;
                        // el bloque de una plantilla hija se pinta dentro del padre, pero sus errores señalan a la hija
                        if (usar.Archivo == it.Actual.Archivo) PintarNodos(it, usar.Cuerpo, new Entorno(env), ctx, archivo);
                        else ConMarco(it, usar.Archivo, usar.Linea, () => { PintarNodos(it, usar.Cuerpo, new Entorno(env), ctx, usar.Archivo); return 0; });
                        break;
                    }
                case PIncluye inc:
                    {
                        var pl = Cargar(it, inc.Ruta);
                        // la incluida no ve los bloques de quien la incluye: se pinta tal cual
                        var bloques = ctx.Bloques;
                        ctx.Bloques = new(StringComparer.Ordinal);
                        try { Pintar(it, pl, env, ctx); }
                        finally { ctx.Bloques = bloques; }
                        break;
                    }
            }
            if (ctx.Sb.Length > MaxSalida)
                throw it.Error("ErrorValor", $"La página generada supera {MaxSalida / 1_000_000} MB: ¿un bucle pinta demasiadas filas?");
        }
    }

    /// <summary>Escapa los cinco caracteres peligrosos del HTML.</summary>
    public static string EscaparHtml(string s)
    {
        if (s.IndexOfAny(new[] { '&', '<', '>', '"', '\'' }) < 0) return s;
        var sb = new StringBuilder(s.Length + 16);
        foreach (var c in s)
            sb.Append(c switch
            {
                '&' => "&amp;",
                '<' => "&lt;",
                '>' => "&gt;",
                '"' => "&quot;",
                '\'' => "&#39;",
                _ => c.ToString(),
            });
        return sb.ToString();
    }

    // ───────────────────────────── filtros ─────────────────────────────

    private static string Txt(Interprete it, object? v) => v switch
    {
        null => "",
        HtmlSeguro h => h.Html,
        _ => it.ATexto(v),
    };

    private static double Numero(Interprete it, object? v, string filtro)
    {
        switch (v)
        {
            case long l: return l;
            case double d: return d;
            case string s when double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d2): return d2;
            default: throw it.Error("ErrorTipo", $"El filtro «{filtro}» necesita un número, pero recibió {Interprete.TipoDe(v)}.");
        }
    }

    private static object? AplicarFiltro(Interprete it, PFiltro f, object? v, Entorno env)
    {
        var args = f.Args.Select(a => Evaluar(it, a, env, f.Linea)).ToList();
        object? Arg(int i, object? def) => i < args.Count ? args[i] : def;
        long ArgInt(int i, long def) => Arg(i, def) switch
        {
            long l => l,
            double d when Math.Floor(d) == d => (long)d,
            var x => throw it.Error("ErrorTipo", $"El filtro «{f.Nombre}» espera un número entero, pero recibió {Interprete.TipoDe(x)}."),
        };
        switch (f.Nombre)
        {
            case "crudo": return new HtmlSeguro(Txt(it, v));
            case "escapar": return v is HtmlSeguro ? v : new HtmlSeguro(EscaparHtml(Txt(it, v)));
            case "mayus": return Txt(it, v).ToUpperInvariant();
            case "minus": return Txt(it, v).ToLowerInvariant();
            case "capital":
                {
                    var s = Txt(it, v);
                    return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..].ToLowerInvariant();
                }
            case "titulo": return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Txt(it, v).ToLowerInvariant());
            case "recortar": return Txt(it, v).Trim();
            case "largo":
                return v switch
                {
                    NxLista l => (long)l.Items.Count,
                    NxDict d => (long)d.Items.Count,
                    null => 0L,
                    _ => (long)Txt(it, v).Length,
                };
            case "defecto": return v is null || (v is string s0 && s0.Length == 0) ? Arg(0, "") : v;
            case "unir":
                {
                    var sep = Txt(it, Arg(0, ", "));
                    if (v is not (NxLista or NxRango)) throw it.Error("ErrorTipo", $"El filtro «unir» necesita una lista, pero recibió {Interprete.TipoDe(v)}.");
                    return string.Join(sep, it.Iterar(v).Select(x => Txt(it, x)));
                }
            case "primero":
                return v switch
                {
                    NxLista l => l.Items.Count > 0 ? l.Items[0] : null,
                    string s => s.Length > 0 ? s[..1] : "",
                    null => null,
                    _ => it.Iterar(v).FirstOrDefault(),
                };
            case "ultimo":
                return v switch
                {
                    NxLista l => l.Items.Count > 0 ? l.Items[^1] : null,
                    string s => s.Length > 0 ? s[^1..] : "",
                    null => null,
                    _ => it.Iterar(v).LastOrDefault(),
                };
            case "json":
                {
                    var j = Stdlib.AJson(it, v is HtmlSeguro h ? h.Html : v);
                    // seguro dentro de <script> y de atributos: </script> no puede cerrar la etiqueta
                    return new HtmlSeguro(j.Replace("<", "\\u003c").Replace(">", "\\u003e").Replace("&", "\\u0026").Replace("'", "\\u0027"));
                }
            case "moneda":
                {
                    var n = Numero(it, v, "moneda");
                    var simbolo = Txt(it, Arg(0, "€"));
                    var dec = (int)Math.Clamp(ArgInt(1, 2), 0, 6);
                    var s = Math.Abs(n).ToString("#,##0" + (dec > 0 ? "." + new string('0', dec) : ""), NumEs);
                    return (n < 0 && Math.Round(n, dec) != 0 ? "-" : "") + s + (simbolo.Length > 0 ? " " + simbolo : "");
                }
            case "numero":
                {
                    var n = Numero(it, v, "numero");
                    var dec = (int)Math.Clamp(ArgInt(0, 0), 0, 10);
                    return n.ToString("#,##0" + (dec > 0 ? "." + new string('0', dec) : ""), NumEs);
                }
            case "redondear":
                {
                    var n = Numero(it, v, "redondear");
                    var dec = (int)Math.Clamp(ArgInt(0, 0), 0, 10);
                    var r = Math.Round(n, dec, MidpointRounding.AwayFromZero);
                    return dec == 0 ? (object)(long)r : r;
                }
            case "fecha": return Fecha(it, v, Txt(it, Arg(0, "corta")));
            case "truncar":
                {
                    var s = Txt(it, v);
                    var largo = (int)Math.Max(1, ArgInt(0, 50));
                    var final = Txt(it, Arg(1, "…"));
                    return s.Length <= largo ? s : s[..largo].TrimEnd() + final;
                }
            case "url": return Uri.EscapeDataString(Txt(it, v));
            case "saltos": return new HtmlSeguro((v is HtmlSeguro h2 ? h2.Html : EscaparHtml(Txt(it, v))).Replace("\r\n", "\n").Replace("\n", "<br>\n"));
        }
        throw it.Error("ErrorNombre", $"Filtro desconocido «{f.Nombre}».");
    }

    private static readonly string[] FormatosFecha =
    {
        "yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm", "yyyy-MM-dd HH:mm",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFF", "yyyy-MM-dd HH:mm:ss.FFFFFFF", "yyyy-MM-ddTHH:mm:ssK", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
    };

    private static string Fecha(Interprete it, object? v, string formato)
    {
        if (v is null) return "";
        DateTime f;
        if (v is long ms) f = DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime().DateTime;
        else
        {
            var s = Txt(it, v).Trim();
            if (!DateTime.TryParseExact(s, FormatosFecha, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out f))
                throw it.Error("ErrorValor", $"El filtro «fecha» no entiende «{s}»: usa el formato aaaa-mm-dd (como tiempo.hoy()) o una marca de tiempo.");
        }
        var patron = formato switch
        {
            "corta" => "dd/MM/yyyy",
            "larga" => "d 'de' MMMM 'de' yyyy",
            "hora" => "dd/MM/yyyy HH:mm",
            "iso" => "yyyy-MM-dd",
            _ => formato,
        };
        try { return f.ToString(patron, FechaEs); }
        catch (FormatException) { throw it.Error("ErrorValor", $"Formato de fecha no válido «{formato}» (prueba \"corta\", \"larga\", \"hora\" o \"dd/MM/yyyy\")."); }
    }
}
