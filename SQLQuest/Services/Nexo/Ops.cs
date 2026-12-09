// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Globalization;
using System.Text;

namespace SQLQuest.Services.Nexo;

/// <summary>Operaciones básicas sobre valores de Nexo.</summary>
public static class Ops
{
    public const int MaxElementos = 2_000_000;
    public const int MaxTexto = 20_000_000;

    public static bool Verdad(object? v) => v switch
    {
        null => false,
        bool b => b,
        long l => l != 0,
        double d => d != 0 && !double.IsNaN(d),
        string s => s.Length > 0,
        NxLista l => l.Items.Count > 0,
        NxDict d => d.Items.Count > 0,
        NxRango r => r.Longitud > 0,
        _ => true,
    };

    public static bool EsNumero(object? v) => v is long or double;
    public static double ADouble(object v) => v is long l ? l : (double)v;

    /// <summary>Profundidad máxima al comparar listas/dicts anidados: una lista que se contiene a sí misma
    /// recursaría sin fin y el StackOverflow (no capturable en .NET) cerraría el juego entero.</summary>
    public const int MaxProfundidadComparar = 2000;
    [ThreadStatic] private static int _profComparar;

    private static IDisposable Bajar()
    {
        if (++_profComparar > MaxProfundidadComparar)
        {
            _profComparar = 0;
            throw new NexoAbortar("ErrorLimite", "Comparación demasiado profunda: ¿una lista o un diccionario que se contiene a sí mismo?");
        }
        return SalidaComparar.Instancia;
    }

    private sealed class SalidaComparar : IDisposable
    {
        public static readonly SalidaComparar Instancia = new();
        public void Dispose() { if (_profComparar > 0) _profComparar--; }
    }

    /// <summary>Iguales con la posición del código para el error de estructura cíclica.</summary>
    private static bool IgualesEn(Interprete it, object? a, object? b)
    {
        if (a is not (NxLista or NxDict)) return Iguales(a, b);
        try { return Iguales(a, b); }
        catch (NexoAbortar ab) when (ab.Linea == 0) { ab.Linea = it.Actual.Linea; ab.Archivo = it.Actual.Archivo; throw; }
    }

    public static bool Iguales(object? a, object? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null) return false;
        if (a is not (NxLista or NxDict or NxLigado)) return IgualesPlano(a, b);
        using var _ = Bajar();
        return IgualesPlano(a, b);
    }

    private static bool IgualesPlano(object a, object b)
    {
        switch (a)
        {
            case long la0 when b is long lb0: return la0 == lb0;
            case long or double when b is long or double: return ADouble(a) == ADouble(b);
            case string sa: return b is string sb && sa == sb;
            case bool ba: return b is bool bb && ba == bb;
            case NxLista xla:
                {
                    if (b is not NxLista xlb || xla.Items.Count != xlb.Items.Count) return false;
                    for (int i = 0; i < xla.Items.Count; i++) if (!Iguales(xla.Items[i], xlb.Items[i])) return false;
                    return true;
                }
            case NxDict da:
                {
                    if (b is not NxDict db || da.Items.Count != db.Items.Count) return false;
                    foreach (var kv in da.Items)
                        if (!db.Items.TryGetValue(kv.Key, out var vb) || !Iguales(kv.Value, vb)) return false;
                    return true;
                }
            case NxRango ra: return b is NxRango rb && ra.Inicio == rb.Inicio && ra.Fin == rb.Fin && ra.Paso == rb.Paso;
            case NxLigado la: return b is NxLigado lb && ReferenceEquals(la.Fn, lb.Fn) && Iguales(la.Receptor, lb.Receptor);
        }
        return false;
    }

    public static int Comparar(Interprete it, object? a, object? b)
    {
        if (a is long la && b is long lb) return la.CompareTo(lb);
        if (EsNumero(a) && EsNumero(b)) return ADouble(a!).CompareTo(ADouble(b!));
        if (a is string sa && b is string sb) return string.CompareOrdinal(sa, sb);
        if (a is bool ba && b is bool bb) return ba.CompareTo(bb);
        if (a is NxLista xa && b is NxLista xb)
        {
            IDisposable _;
            try { _ = Bajar(); }
            catch (NexoAbortar ab) { ab.Linea = it.Actual.Linea; ab.Archivo = it.Actual.Archivo; throw; }
            using var __ = _;
            for (int i = 0; i < Math.Min(xa.Items.Count, xb.Items.Count); i++)
            {
                int c = Comparar(it, xa.Items[i], xb.Items[i]);
                if (c != 0) return c;
            }
            return xa.Items.Count.CompareTo(xb.Items.Count);
        }
        if (a is null || b is null)
            throw it.Error("ErrorTipo", $"No se puede comparar {Interprete.TipoDe(a)} con {Interprete.TipoDe(b)} (uno de los valores es null).");
        throw it.Error("ErrorTipo", $"No se puede comparar {Interprete.TipoDe(a)} con {Interprete.TipoDe(b)}.");
    }

    public static object? Binaria(Interprete it, TT op, object? a, object? b)
    {
        switch (op)
        {
            case TT.Mas: return Sumar(it, a, b);
            case TT.Menos:
                if (a is long x1 && b is long y1) return Chk(it, () => checked(x1 - y1));
                if (EsNumero(a) && EsNumero(b)) return ADouble(a!) - ADouble(b!);
                break;
            case TT.Por:
                if (a is long x2 && b is long y2) return Chk(it, () => checked(x2 * y2));
                if (EsNumero(a) && EsNumero(b)) return ADouble(a!) * ADouble(b!);
                if (a is string s && b is long n) return Repetir(it, s, n);
                if (a is long n2 && b is string s2) return Repetir(it, s2, n2);
                if (a is NxLista l && b is long n3) return RepetirLista(it, l, n3);
                break;
            case TT.Entre:
                if (EsNumero(a) && EsNumero(b))
                {
                    var d = ADouble(b!);
                    if (d == 0) throw it.Error("ErrorValor", "División entre cero.");
                    return ADouble(a!) / d;
                }
                break;
            case TT.KwDiv:
                if (a is long x3 && b is long y3)
                {
                    if (y3 == 0) throw it.Error("ErrorValor", "División entera entre cero.");
                    if (y3 == -1) return x3 == long.MinValue ? throw it.Error("ErrorValor", "Desbordamiento: el resultado no cabe en un int.") : -x3;
                    long q = x3 / y3;
                    if ((x3 % y3 != 0) && ((x3 < 0) != (y3 < 0))) q--;
                    return q;
                }
                if (EsNumero(a) && EsNumero(b))
                {
                    var d = ADouble(b!);
                    if (d == 0) throw it.Error("ErrorValor", "División entera entre cero.");
                    return Math.Floor(ADouble(a!) / d);
                }
                break;
            case TT.Porciento:
                if (a is long x4 && b is long y4)
                {
                    if (y4 == 0) throw it.Error("ErrorValor", "Módulo entre cero.");
                    if (y4 == -1) return 0L;
                    long r = x4 % y4;
                    if (r != 0 && ((r < 0) != (y4 < 0))) r += y4;
                    return r;
                }
                if (EsNumero(a) && EsNumero(b))
                {
                    var d = ADouble(b!);
                    if (d == 0) throw it.Error("ErrorValor", "Módulo entre cero.");
                    var r = ADouble(a!) % d;
                    if (r != 0 && ((r < 0) != (d < 0))) r += d;
                    return r;
                }
                break;
            case TT.Potencia:
                if (a is long bse && b is long exp && exp >= 0)
                {
                    try
                    {
                        // por cuadrados: 1 ** 9223372036854775807 ya no da 9·10¹⁸ vueltas sin poder detenerse
                        long res = 1, bas = bse, e = exp;
                        while (e > 0)
                        {
                            if ((e & 1) == 1) res = checked(res * bas);
                            e >>= 1;
                            if (e > 0) bas = checked(bas * bas);
                        }
                        return res;
                    }
                    catch (OverflowException) { return Math.Pow(bse, exp); }
                }
                if (EsNumero(a) && EsNumero(b)) return Math.Pow(ADouble(a!), ADouble(b!));
                break;
            case TT.Igual: return IgualesEn(it, a, b);
            case TT.Distinto: return !IgualesEn(it, a, b);
            case TT.Menor: return Comparar(it, a, b) < 0;
            case TT.MenorIg: return Comparar(it, a, b) <= 0;
            case TT.Mayor: return Comparar(it, a, b) > 0;
            case TT.MayorIg: return Comparar(it, a, b) >= 0;
            case TT.KwIn: return Contiene(it, b, a);
            case TT.KwNot: return !Contiene(it, b, a);
        }
        throw it.Error("ErrorTipo", $"No se puede aplicar «{Simbolo(op)}» entre {Interprete.TipoDe(a)} y {Interprete.TipoDe(b)}.");
    }

    private static object Chk(Interprete it, Func<long> f)
    {
        try { return f(); }
        catch (OverflowException) { throw it.Error("ErrorValor", "Desbordamiento de entero (el resultado no cabe en 64 bits)."); }
    }

    public static string Simbolo(TT op) => op switch
    {
        TT.Mas => "+", TT.Menos => "-", TT.Por => "*", TT.Entre => "/", TT.KwDiv => "div", TT.Porciento => "%",
        TT.Potencia => "**", TT.Igual => "==", TT.Distinto => "!=", TT.Menor => "<", TT.MenorIg => "<=",
        TT.Mayor => ">", TT.MayorIg => ">=", TT.KwIn => "in", TT.KwNot => "not in", _ => op.ToString(),
    };

    public static object? Sumar(Interprete it, object? a, object? b)
    {
        if (a is long x && b is long y) return Chk(it, () => checked(x + y));
        if (EsNumero(a) && EsNumero(b)) return ADouble(a!) + ADouble(b!);
        if (a is string sa)
        {
            var r = sa + (b as string ?? it.ATexto(b));
            if (r.Length > MaxTexto) throw it.Error("ErrorValor", "El texto es demasiado grande.");
            return r;
        }
        if (b is string sb)
        {
            // mismo límite que texto + x: antes, 5 + "…" con un texto enorme se saltaba MaxTexto
            var r = it.ATexto(a) + sb;
            if (r.Length > MaxTexto) throw it.Error("ErrorValor", "El texto es demasiado grande.");
            return r;
        }
        if (a is NxLista la && b is NxLista lb)
        {
            if (la.Items.Count + lb.Items.Count > MaxElementos) throw it.Error("ErrorValor", "La lista es demasiado grande.");
            var l = new List<object?>(la.Items.Count + lb.Items.Count);
            l.AddRange(la.Items); l.AddRange(lb.Items);
            return new NxLista(l);
        }
        if (a is NxDict da && b is NxDict db)
        {
            var d = new NxDict();
            foreach (var kv in da.Items) d.Items[kv.Key] = kv.Value;
            foreach (var kv in db.Items) d.Items[kv.Key] = kv.Value;
            return d;
        }
        throw it.Error("ErrorTipo", $"No se puede aplicar «+» entre {Interprete.TipoDe(a)} y {Interprete.TipoDe(b)}.");
    }

    private static string Repetir(Interprete it, string s, long n)
    {
        if (n <= 0) return "";
        if ((long)s.Length * n > MaxTexto) throw it.Error("ErrorValor", "El texto resultante es demasiado grande.");
        return new StringBuilder(s.Length * (int)n).Insert(0, s, (int)n).ToString();
    }

    private static NxLista RepetirLista(Interprete it, NxLista l, long n)
    {
        if (n <= 0) return new NxLista();
        if (l.Items.Count * n > MaxElementos) throw it.Error("ErrorValor", "La lista resultante es demasiado grande.");
        var r = new List<object?>();
        for (long i = 0; i < n; i++) r.AddRange(l.Items);
        return new NxLista(r);
    }

    public static bool Contiene(Interprete it, object? cont, object? x)
    {
        switch (cont)
        {
            case NxLista l: return l.Items.Any(e => Iguales(e, x));
            case NxDict d: return x != null && d.Items.ContainsKey(x);
            case string s:
                if (x is string sub) return s.Contains(sub, StringComparison.Ordinal);
                throw it.Error("ErrorTipo", $"«in» sobre un texto necesita otro texto, no {Interprete.TipoDe(x)}.");
            case NxRango r:
                return x is long v ? r.Contiene(v) : x is double dd && Math.Floor(dd) == dd && r.Contiene((long)dd);
        }
        throw it.Error("ErrorTipo", $"No se puede usar «in» con {Interprete.TipoDe(cont)}.");
    }

    public static string FormatoReal(double d)
    {
        if (double.IsNaN(d)) return "NaN";
        if (double.IsPositiveInfinity(d)) return "inf";
        if (double.IsNegativeInfinity(d)) return "-inf";
        if (Math.Floor(d) == d && Math.Abs(d) < 1e16) return d.ToString("0.0", CultureInfo.InvariantCulture);
        return d.ToString("R", CultureInfo.InvariantCulture);
    }

    public static string Comillas(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (var c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\t': sb.Append("\\t"); break;
                case '\r': sb.Append("\\r"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.Append('"').ToString();
    }

    /// <summary>Ancho y decimales de un formato, con tope: «{x:>1000000000}» reservaba GB de memoria.</summary>
    private static int NumeroFormato(Interprete it, string digitos, int maximo, string que)
    {
        if (digitos.Length > 6 || int.Parse(digitos, CultureInfo.InvariantCulture) > maximo)
            throw it.Error("ErrorValor", $"Formato no válido: el {que} máximo es {maximo}.");
        return int.Parse(digitos, CultureInfo.InvariantCulture);
    }

    /// <summary>Aplica un formato de f-string: .2f, >10, &lt;10, ^10, 05, ,</summary>
    public static string AplicarFormato(Interprete it, object? v, string fmt)
    {
        fmt = fmt.Trim();
        string s;
        char alinear = '\0'; int ancho = 0; char relleno = ' ';
        int i = 0;
        if (fmt.Length >= 2 && fmt[1] is '<' or '>' or '^') { relleno = fmt[0]; alinear = fmt[1]; i = 2; }
        else if (fmt.Length >= 1 && fmt[0] is '<' or '>' or '^') { alinear = fmt[0]; i = 1; }
        if (i < fmt.Length && fmt[i] == '0' && alinear == '\0') { relleno = '0'; alinear = '>'; i++; }
        int ini = i;
        while (i < fmt.Length && char.IsDigit(fmt[i])) i++;
        if (i > ini) ancho = NumeroFormato(it, fmt[ini..i], 10_000, "ancho");
        bool miles = false;
        if (i < fmt.Length && fmt[i] == ',') { miles = true; i++; }
        int? dec = null;
        if (i < fmt.Length && fmt[i] == '.')
        {
            i++; ini = i;
            while (i < fmt.Length && char.IsDigit(fmt[i])) i++;
            dec = i > ini ? NumeroFormato(it, fmt[ini..i], 100, "decimales") : 0;
        }
        char tipo = i < fmt.Length ? fmt[i] : '\0';
        if (EsNumero(v) && (dec != null || tipo is 'f' or 'd' or '%' || miles))
        {
            double d = ADouble(v!);
            if (tipo == '%') { d *= 100; }
            int decs = dec ?? (tipo == 'd' || v is long ? 0 : 6);
            s = d.ToString((miles ? "#,##0" : "0") + (decs > 0 ? "." + new string('0', decs) : ""), CultureInfo.InvariantCulture);
            if (tipo == '%') s += "%";
        }
        else s = it.ATexto(v);
        if (ancho > s.Length)
        {
            if (alinear == '\0') alinear = EsNumero(v) ? '>' : '<';
            int faltan = ancho - s.Length;
            s = alinear switch
            {
                '>' => new string(relleno, faltan) + s,
                '^' => new string(relleno, faltan / 2) + s + new string(relleno, faltan - faltan / 2),
                _ => s + new string(relleno, faltan),
            };
            if (relleno == '0' && s.Contains('-')) s = "-" + s.Replace("-", "");
        }
        return s;
    }
}
