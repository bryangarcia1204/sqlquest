// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;

namespace SQLQuest.Services.Lenguajes;

/// <summary>Utilidades compartidas por los asistentes de SQL, Redis y Nexo.</summary>
public static class Textos
{
    /// <summary>Distancia de edición con transposiciones (FORM → FROM cuesta 1).</summary>
    public static int Distancia(string a, string b)
    {
        a = a.ToUpperInvariant();
        b = b.ToUpperInvariant();
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
        for (var j = 1; j <= b.Length; j++)
        {
            var coste = a[i - 1] == b[j - 1] ? 0 : 1;
            d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + coste);
            if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
        }
        return d[a.Length, b.Length];
    }

    /// <summary>La candidata más parecida si el error es pequeño para su longitud (1 hasta 5 letras, 2 a partir de 6).</summary>
    public static string? Parecida(string palabra, IEnumerable<string> candidatas)
    {
        if (palabra.Length < 3) return null;
        var max = palabra.Length <= 5 ? 1 : 2;
        string? mejor = null;
        var dm = int.MaxValue;
        foreach (var c in candidatas)
        {
            if (Math.Abs(c.Length - palabra.Length) > max) continue;
            var d = Distancia(palabra, c);
            if (d < dm) { dm = d; mejor = c; }
        }
        return dm > 0 && dm <= max ? mejor : null;
    }

    /// <summary>Completa <paramref name="prefijo"/> con la primera candidata que empieza igual, respetando mayúsculas/minúsculas del jugador.</summary>
    public static string? Completar(string prefijo, IEnumerable<string> candidatas, bool respetarCaja = true)
    {
        if (prefijo.Length == 0) return null;
        foreach (var c in candidatas)
        {
            if (c.Length <= prefijo.Length || !c.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase)) continue;
            var resto = c[prefijo.Length..];
            if (!respetarCaja) return resto;
            // si el jugador escribe en minúsculas, la sugerencia también
            var minusculas = prefijo.All(ch => !char.IsLetter(ch) || char.IsLower(ch));
            var mayusculas = prefijo.All(ch => !char.IsLetter(ch) || char.IsUpper(ch));
            if (c.All(ch => !char.IsLetter(ch) || char.IsUpper(ch)))
                return minusculas ? resto.ToLowerInvariant() : mayusculas ? resto : resto.ToLowerInvariant();
            return resto;
        }
        return null;
    }

    /// <summary>Palabra (letras, dígitos, _ ) que termina justo en <paramref name="cursor"/>.</summary>
    public static (string Palabra, int Inicio) PalabraAntes(string texto, int cursor)
    {
        var i = Math.Min(cursor, texto.Length);
        var ini = i;
        while (ini > 0 && (char.IsLetterOrDigit(texto[ini - 1]) || texto[ini - 1] == '_')) ini--;
        return (texto[ini..i], ini);
    }

    /// <summary>¿Está la posición dentro de un comentario o literal? (para no sugerir ni avisar ahí)</summary>
    public static bool EnLiteralOComentario(string texto, int pos, bool hashComenta = false)
    {
        var enSimple = false; var enDoble = false; var enLinea = false; var enBloque = false;
        for (var i = 0; i < pos && i < texto.Length; i++)
        {
            var c = texto[i];
            var sig = i + 1 < texto.Length ? texto[i + 1] : '\0';
            if (enLinea) { if (c == '\n') enLinea = false; continue; }
            if (enBloque) { if (c == '*' && sig == '/') { enBloque = false; i++; } continue; }
            if (enSimple) { if (c == '\'') enSimple = false; continue; }
            if (enDoble) { if (c == '"') enDoble = false; continue; }
            if (c == '-' && sig == '-' || c == '/' && sig == '/' || hashComenta && c == '#') { enLinea = true; continue; }
            if (c == '/' && sig == '*') { enBloque = true; i++; continue; }
            if (c == '\'') enSimple = true;
            else if (c == '"') enDoble = true;
        }
        return enSimple || enDoble || enLinea || enBloque;
    }
}
