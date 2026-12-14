// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Text;

namespace SQLQuest.Services.Nexo.Equipo;

/// <summary>
/// «git diff» del juego: diferencias línea a línea en formato unificado (−/+ con 3 líneas de contexto). Recorta el
/// principio y el final comunes y compara el resto con subsecuencia común más larga (los archivos del juego son
/// pequeños; por encima del límite solo dice cuántas líneas cambian).
/// </summary>
public static class Diferencias
{
    private const int Contexto = 3;
    private const long MaxCeldas = 4_000_000;

    /// <summary>Líneas del diff unificado entre dos textos (vacía si son iguales).</summary>
    public static List<LineaConsola> Unificado(string ruta, string? antes, string? despues)
    {
        var r = new List<LineaConsola>();
        if (antes == despues) return r;
        var a = Lineas(antes);
        var b = Lineas(despues);
        r.Add(new($"diff --git a/{ruta} b/{ruta}", "info"));
        if (antes is null) r.Add(new("archivo nuevo", "info"));
        if (despues is null) r.Add(new("archivo borrado", "info"));
        r.Add(new($"--- {(antes is null ? "/dev/null" : "a/" + ruta)}", "error"));
        r.Add(new($"+++ {(despues is null ? "/dev/null" : "b/" + ruta)}", "exito"));
        var ops = Operaciones(a, b);
        if (ops is null)
        {
            r.Add(new($"(archivo grande: {a.Count} → {b.Count} líneas; abre el archivo para ver los cambios)", "pista"));
            return r;
        }
        // trozos (hunks) con contexto
        var i = 0;
        while (i < ops.Count)
        {
            while (i < ops.Count && ops[i].Tipo == ' ') i++;
            if (i >= ops.Count) break;
            var inicio = Math.Max(0, i - Contexto);
            var fin = i;
            var iguales = 0;
            for (var k = i; k < ops.Count; k++)
            {
                if (ops[k].Tipo == ' ') { if (++iguales > Contexto * 2) break; }
                else { iguales = 0; fin = k; }
            }
            var hasta = Math.Min(ops.Count - 1, fin + Contexto);
            int la = ops[inicio].A, lb = ops[inicio].B, na = 0, nb = 0;
            for (var k = inicio; k <= hasta; k++) { if (ops[k].Tipo != '+') na++; if (ops[k].Tipo != '-') nb++; }
            r.Add(new($"@@ -{la + 1},{na} +{lb + 1},{nb} @@", "info"));
            for (var k = inicio; k <= hasta; k++)
            {
                var o = ops[k];
                r.Add(new(o.Tipo + o.Texto, o.Tipo == '+' ? "exito" : o.Tipo == '-' ? "error" : "tabla"));
            }
            i = hasta + 1;
        }
        return r;
    }

    /// <summary>Número de líneas añadidas y quitadas (para «git show --stat» y los resúmenes).</summary>
    public static (int Mas, int Menos) Cuenta(string? antes, string? despues)
    {
        var ops = Operaciones(Lineas(antes), Lineas(despues));
        if (ops is null) return (Lineas(despues).Count, Lineas(antes).Count);
        int mas = 0, menos = 0;
        foreach (var o in ops) { if (o.Tipo == '+') mas++; else if (o.Tipo == '-') menos++; }
        return (mas, menos);
    }

    /// <summary>
    /// Fusión de tres vías por líneas (como git merge): lo que cambió «nuestro» respecto a «base» y lo que cambió «suyo»
    /// se juntan. Si los dos tocaron las mismas líneas de forma distinta hay conflicto y devuelve null.
    /// </summary>
    public static string? Fusionar(string baseTexto, string nuestro, string suyo)
    {
        var b = Lineas(baseTexto);
        var o = Lineas(nuestro);
        var t = Lineas(suyo);
        var mo = Emparejar(b, o);
        var mt = Emparejar(b, t);
        if (mo is null || mt is null) return null;
        var r = new List<string>();
        int i = 0, j = 0, k = 0;
        while (true)
        {
            // siguiente línea de la base que sigue igual en los dos lados
            var s = i;
            while (s < b.Count && !(mo[s] >= j && mt[s] >= k)) s++;
            if (s == i && s < b.Count && mo[s] == j && mt[s] == k) { r.Add(b[i]); i++; j++; k++; continue; }
            int fj = s < b.Count ? mo[s] : o.Count, fk = s < b.Count ? mt[s] : t.Count;
            var tb = b.GetRange(i, s - i);
            var to = o.GetRange(j, fj - j);
            var tt = t.GetRange(k, fk - k);
            if (to.SequenceEqual(tb)) r.AddRange(tt);
            else if (tt.SequenceEqual(tb) || to.SequenceEqual(tt)) r.AddRange(to);
            else return null;
            if (s >= b.Count) break;
            i = s; j = fj; k = fk;
        }
        return string.Join("\n", r) + (r.Count > 0 ? "\n" : "");
    }

    /// <summary>Para cada línea de a, su línea en b según la LCS (-1 si no está). null si es demasiado grande.</summary>
    private static int[]? Emparejar(List<string> a, List<string> b)
    {
        var ops = Operaciones(a, b);
        if (ops is null) return null;
        var m = Enumerable.Repeat(-1, a.Count).ToArray();
        foreach (var op in ops) if (op.Tipo == ' ') m[op.A] = op.B;
        return m;
    }

    private static List<string> Lineas(string? t)
    {
        if (string.IsNullOrEmpty(t)) return new List<string>();
        var l = new List<string>(t.Replace("\r\n", "\n").Split('\n'));
        if (l.Count > 0 && l[^1].Length == 0) l.RemoveAt(l.Count - 1);
        return l;
    }

    private readonly record struct Op(char Tipo, string Texto, int A, int B);

    private static List<Op>? Operaciones(List<string> a, List<string> b)
    {
        int ini = 0;
        while (ini < a.Count && ini < b.Count && a[ini] == b[ini]) ini++;
        int fa = a.Count, fb = b.Count;
        while (fa > ini && fb > ini && a[fa - 1] == b[fb - 1]) { fa--; fb--; }
        int n = fa - ini, m = fb - ini;
        if ((long)(n + 1) * (m + 1) > MaxCeldas) return null;
        // LCS sobre el tramo central
        var t = new int[n + 1, m + 1];
        for (var x = n - 1; x >= 0; x--)
            for (var y = m - 1; y >= 0; y--)
                t[x, y] = a[ini + x] == b[ini + y] ? t[x + 1, y + 1] + 1 : Math.Max(t[x + 1, y], t[x, y + 1]);
        var ops = new List<Op>(a.Count + b.Count);
        for (var k = 0; k < ini; k++) ops.Add(new(' ', a[k], k, k));
        int i = 0, j = 0;
        while (i < n || j < m)
        {
            if (i < n && j < m && a[ini + i] == b[ini + j]) { ops.Add(new(' ', a[ini + i], ini + i, ini + j)); i++; j++; }
            else if (j < m && (i == n || t[i, j + 1] >= t[i + 1, j])) { ops.Add(new('+', b[ini + j], ini + i, ini + j)); j++; }
            else { ops.Add(new('-', a[ini + i], ini + i, ini + j)); i++; }
        }
        for (int k = fa, q = fb; k < a.Count; k++, q++) ops.Add(new(' ', a[k], k, q));
        return ops;
    }
}
