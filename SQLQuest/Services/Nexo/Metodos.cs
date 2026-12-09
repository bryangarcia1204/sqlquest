// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Text;

namespace SQLQuest.Services.Nexo;

/// <summary>Métodos de los tipos primitivos: str, list, dict y rango.</summary>
internal static class Metodos
{
    private static readonly Dictionary<string, NxNativa> Str = new();
    private static readonly Dictionary<string, NxNativa> Lst = new();
    private static readonly Dictionary<string, NxNativa> Dic = new();
    private static readonly Dictionary<string, NxNativa> Rng = new();

    public static NxNativa? Buscar(object? obj, string nombre)
    {
        var tabla = obj switch
        {
            string => Str,
            NxLista => Lst,
            NxDict => Dic,
            NxRango => Rng,
            _ => null,
        };
        return tabla != null && tabla.TryGetValue(nombre, out var n) ? n : null;
    }

    /// <summary>Nombres de métodos disponibles por tipo (para la documentación/autocompletado).</summary>
    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> Nombres => new Dictionary<string, IReadOnlyCollection<string>>
    {
        ["str"] = Str.Keys, ["list"] = Lst.Keys, ["dict"] = Dic.Keys, ["rango"] = Rng.Keys,
    };

    private static void S(string n, NativaFn f) => Str[n] = new NxNativa("str." + n, f);
    private static void L(string n, NativaFn f) => Lst[n] = new NxNativa("list." + n, f);
    private static void D(string n, NativaFn f) => Dic[n] = new NxNativa("dict." + n, f);

    private static object? LlamarCb(Interprete it, object f, object? x, long i)
    {
        int ar = Interprete.Aridad(f);
        return ar >= 2 ? it.Llamar(f, x, i) : it.Llamar(f, x);
    }

    static Metodos()
    {
        // ───── str ─────
        S("mayus", (_, s, _) => ((string)s!).ToUpperInvariant());
        S("minus", (_, s, _) => ((string)s!).ToLowerInvariant());
        S("recortar", (_, s, a) => a.Count > 0 ? ((string)s!).Trim(a.Str(0, "caracteres").ToCharArray()) : ((string)s!).Trim());
        S("dividir", (it, s, a) =>
        {
            var t = (string)s!;
            var sep = a.StrOpt(0, "separador");
            var partes = sep == null
                ? t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                : sep.Length == 0 ? throw it.Error("ErrorValor", "dividir(): el separador no puede estar vacío.") : t.Split(sep);
            return new NxLista(partes.Select(p => (object?)p));
        });
        S("reemplazar", (it, s, a) =>
        {
            var viejo = a.Str(0, "buscar");
            if (viejo.Length == 0) throw it.Error("ErrorValor", "reemplazar(): el texto a buscar no puede estar vacío.");
            var texto = (string)s!;
            var nuevo = a.Str(1, "nuevo");
            // tamaño final calculado ANTES de reemplazar: 20 M de «a» → «a» × 20 M agotaba la memoria
            if (nuevo.Length > viejo.Length)
            {
                long veces = 0;
                for (var i = texto.IndexOf(viejo, StringComparison.Ordinal); i >= 0; i = texto.IndexOf(viejo, i + viejo.Length, StringComparison.Ordinal))
                    veces++;
                if (texto.Length + veces * (nuevo.Length - viejo.Length) > Ops.MaxTexto)
                    throw it.Error("ErrorValor", "reemplazar(): el texto resultante es demasiado grande.");
            }
            return texto.Replace(viejo, nuevo, StringComparison.Ordinal);
        });
        S("contiene", (_, s, a) => ((string)s!).Contains(a.Str(0, "texto"), StringComparison.Ordinal));
        S("empieza", (_, s, a) => ((string)s!).StartsWith(a.Str(0, "prefijo"), StringComparison.Ordinal));
        S("termina", (_, s, a) => ((string)s!).EndsWith(a.Str(0, "sufijo"), StringComparison.Ordinal));
        S("longitud", (_, s, _) => (long)((string)s!).Length);
        S("indice", (_, s, a) => (long)((string)s!).IndexOf(a.Str(0, "texto"), StringComparison.Ordinal));
        S("repetir", (it, s, a) => Ops.Binaria(it, TT.Por, s, a.Int(0, "veces")));
        S("invertir", (_, s, _) => new string(((string)s!).Reverse().ToArray()));
        S("capitalizar", (_, s, _) => { var t = (string)s!; return t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t[1..].ToLowerInvariant(); });
        S("es_numero", (_, s, _) => double.TryParse(((string)s!).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _));
        S("rellenar", (_, s, a) =>
        {
            var t = (string)s!;
            var ancho = (int)Math.Clamp(a.Int(0, "ancho"), 0, Ops.MaxTexto);
            var c = a.StrOpt(1, "caracter", " ")!;
            return a.Bool(2, "izquierda") ? t.PadLeft(ancho, c[0]) : t.PadRight(ancho, c[0]);
        });
        S("caracteres", (_, s, _) => new NxLista(((string)s!).Select(c => (object?)c.ToString())));
        S("formato", (it, s, a) =>
        {
            var t = (string)s!;
            var sb = new StringBuilder();
            int auto = 0;
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (c == '{' && i + 1 < t.Length && t[i + 1] == '{') { sb.Append('{'); i++; continue; }
                if (c == '}' && i + 1 < t.Length && t[i + 1] == '}') { sb.Append('}'); i++; continue; }
                if (c != '{') { sb.Append(c); continue; }
                int fin = t.IndexOf('}', i);
                if (fin < 0) throw it.Error("ErrorValor", "formato(): falta «}».");
                var clave = t.Substring(i + 1, fin - i - 1);
                string? fmt = null;
                int dp = clave.IndexOf(':');
                if (dp >= 0) { fmt = clave[(dp + 1)..]; clave = clave[..dp]; }
                object? v;
                if (clave.Length == 0)
                {
                    if (auto >= a.Count) throw it.Error("ErrorIndice", "formato(): faltan argumentos.");
                    v = a[auto++];
                }
                else if (int.TryParse(clave, out var n))
                {
                    if (n >= a.Count) throw it.Error("ErrorIndice", $"formato(): no hay argumento {n}.");
                    v = a[n];
                }
                else if (a.K != null && a.K.TryGetValue(clave, out var kv)) v = kv;
                else if (a.Count == 1 && a[0] is NxDict d && d.Items.TryGetValue(clave, out var dv)) v = dv;
                else throw it.Error("ErrorClave", $"formato(): falta el valor «{clave}».");
                sb.Append(fmt != null ? Ops.AplicarFormato(it, v, fmt) : it.ATexto(v));
                i = fin;
            }
            return sb.ToString();
        });

        // ───── list ─────
        NativaFn agregar = (_, l, a) => { foreach (var x in a.P) ((NxLista)l!).Items.Add(x); return l; };
        L("agregar", agregar);
        L("push", agregar);
        L("quitar", (_, l, a) =>
        {
            var items = ((NxLista)l!).Items;
            var x = a[0];
            int i = items.FindIndex(e => Ops.Iguales(e, x));
            if (i < 0) return false;
            items.RemoveAt(i);
            return true;
        });
        L("sacar", (it, l, a) =>
        {
            var items = ((NxLista)l!).Items;
            if (items.Count == 0) throw it.Error("ErrorIndice", "sacar(): la lista está vacía.");
            long i = a.IntOpt(0, "indice", -1);
            if (i < 0) i += items.Count;
            if (i < 0 || i >= items.Count) throw it.Error("ErrorIndice", "sacar(): índice fuera de rango.");
            var v = items[(int)i];
            items.RemoveAt((int)i);
            return v;
        });
        L("insertar", (_, l, a) =>
        {
            var items = ((NxLista)l!).Items;
            long i = a.Int(0, "indice");
            if (i < 0) i += items.Count;
            items.Insert((int)Math.Clamp(i, 0, items.Count), a[1]);
            return l;
        });
        L("contiene", (_, l, a) => ((NxLista)l!).Items.Any(e => Ops.Iguales(e, a[0])));
        L("indice", (_, l, a) => (long)((NxLista)l!).Items.FindIndex(e => Ops.Iguales(e, a[0])));
        L("longitud", (_, l, _) => (long)((NxLista)l!).Items.Count);
        L("ordenar", (it, l, a) =>
        {
            var items = ((NxLista)l!).Items;
            var clave = a.Get(0, "clave");
            bool inverso = a.Bool(1, "inverso");
            List<object?> ordenada;
            if (clave == null) ordenada = items.OrderBy(x => x, new Comp(it)).ToList();
            else
            {
                var pares = items.Select(x => (k: it.Llamar(clave, x), x)).ToList();
                ordenada = pares.OrderBy(p => p.k, new Comp(it)).Select(p => p.x).ToList();
            }
            if (inverso) ordenada.Reverse();
            items.Clear(); items.AddRange(ordenada);
            return l;
        });
        L("mapear", (it, l, a) =>
        {
            var f = a.Fun(0, "funcion");
            var r = new List<object?>();
            var items = ((NxLista)l!).Items;
            for (int i = 0; i < items.Count; i++) r.Add(LlamarCb(it, f, items[i], i));
            return new NxLista(r);
        });
        L("filtrar", (it, l, a) =>
        {
            var f = a.Fun(0, "funcion");
            var r = new List<object?>();
            var items = ((NxLista)l!).Items;
            for (int i = 0; i < items.Count; i++) if (Ops.Verdad(LlamarCb(it, f, items[i], i))) r.Add(items[i]);
            return new NxLista(r);
        });
        L("reducir", (it, l, a) =>
        {
            var f = a.Fun(0, "funcion");
            var acc = a.Get(1, "inicial");
            var items = ((NxLista)l!).Items;
            int i = 0;
            if (!a.Tiene(1, "inicial"))
            {
                if (items.Count == 0) throw it.Error("ErrorValor", "reducir() de una lista vacía sin valor inicial.");
                acc = items[0]; i = 1;
            }
            for (; i < items.Count; i++) acc = it.Llamar(f, acc, items[i]);
            return acc;
        });
        L("unir", (it, l, a) =>
        {
            var sep = a.StrOpt(0, "separador", "")!;
            var sb = new StringBuilder();
            var primero = true;
            foreach (var x in ((NxLista)l!).Items)
            {
                if (!primero) sb.Append(sep);
                primero = false;
                sb.Append(it.ATexto(x));
                if (sb.Length > Ops.MaxTexto) throw it.Error("ErrorValor", "unir(): el texto resultante es demasiado grande.");
            }
            return sb.ToString();
        });
        L("invertir", (_, l, _) => { ((NxLista)l!).Items.Reverse(); return l; });
        L("copiar", (_, l, _) => new NxLista(new List<object?>(((NxLista)l!).Items)));
        L("primero", (_, l, _) => ((NxLista)l!).Items.FirstOrDefault());
        L("ultimo", (_, l, _) => ((NxLista)l!).Items.LastOrDefault());
        L("extender", (it, l, a) => { ((NxLista)l!).Items.AddRange(it.Iterar(a[0]).ToList()); return l; });
        L("vaciar", (_, l, _) => { ((NxLista)l!).Items.Clear(); return l; });
        L("contar", (_, l, a) => (long)((NxLista)l!).Items.Count(e => Ops.Iguales(e, a[0])));
        L("todos", (it, l, a) => ((NxLista)l!).Items.All(x => Ops.Verdad(it.Llamar(a.Fun(0, "funcion"), x))));
        L("alguno", (it, l, a) => ((NxLista)l!).Items.Any(x => Ops.Verdad(it.Llamar(a.Fun(0, "funcion"), x))));
        L("buscar", (it, l, a) => ((NxLista)l!).Items.FirstOrDefault(x => Ops.Verdad(it.Llamar(a.Fun(0, "funcion"), x))));
        L("sumar", (it, l, _) => ((NxLista)l!).Items.Aggregate((object?)0L, (acc, x) => Ops.Sumar(it, acc, x)));

        // ───── dict ─────
        D("claves", (_, d, _) => new NxLista(((NxDict)d!).Items.Keys.Select(k => (object?)k)));
        D("valores", (_, d, _) => new NxLista(((NxDict)d!).Items.Values));
        D("items", (_, d, _) => new NxLista(((NxDict)d!).Items.Select(kv => (object?)new NxLista(new List<object?> { kv.Key, kv.Value }))));
        D("tiene", (_, d, a) => a[0] != null && ((NxDict)d!).Items.ContainsKey(a[0]!));
        D("obtener", (_, d, a) => a[0] != null && ((NxDict)d!).Items.TryGetValue(a[0]!, out var v) ? v : a.Get(1, "defecto"));
        D("quitar", (_, d, a) =>
        {
            var items = ((NxDict)d!).Items;
            if (a[0] != null && items.Remove(a[0]!, out var v)) return v;
            return null;
        });
        D("poner", (it, d, a) => { ((NxDict)d!).Items[it.ClaveValida(a[0])] = a[1]; return d; });
        D("longitud", (_, d, _) => (long)((NxDict)d!).Items.Count);
        D("copiar", (_, d, _) => { var n = new NxDict(); foreach (var kv in ((NxDict)d!).Items) n.Items[kv.Key] = kv.Value; return n; });
        D("fusionar", (_, d, a) =>
        {
            var dd = (NxDict)d!;
            foreach (var kv in a.Dict(0, "otro").Items) dd.Items[kv.Key] = kv.Value;
            return d;
        });
        D("vaciar", (_, d, _) => { ((NxDict)d!).Items.Clear(); return d; });

        // ───── rango ─────
        Rng["contiene"] = new NxNativa("rango.contiene", (it, r, a) => Ops.Contiene(it, r, a[0]));
        Rng["lista"] = new NxNativa("rango.lista", (it, r, _) => new NxLista(it.IterarNativo(r)));
        Rng["longitud"] = new NxNativa("rango.longitud", (_, r, _) => ((NxRango)r!).Longitud);
    }

    private sealed class Comp : IComparer<object?>
    {
        private readonly Interprete _it;
        public Comp(Interprete it) { _it = it; }
        public int Compare(object? x, object? y) => Ops.Comparar(_it, x, y);
    }
}
