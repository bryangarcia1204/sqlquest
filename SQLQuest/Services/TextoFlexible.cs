// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Globalization;
using System.Text;

namespace SQLQuest.Services;

/// <summary>
/// Comparación de textos para comprobar objetivos sin castigar el teclado del jugador. Con un teclado inglés no se
/// pueden escribir tildes ni la ñ: «Limites actualizados: 3» debe valer igual que «Límites actualizados: 3».
///   · sin tildes ni diéresis (á→a, ñ→n, ü→u, ç→c) · los signos ¿ ? ¡ ! no cuentan
///   · comillas tipográficas (“ ” « » ‘ ’) = comillas rectas · guiones largos (– —) = «-»
///   · mayúsculas = minúsculas · espacios y tabuladores seguidos = un espacio
/// Los números, la puntuación normal y el orden de las palabras siguen contando.
/// </summary>
public static class TextoFlexible
{
    // Tabla explícita además de FormD: con InvariantGlobalization (o sin ICU) Normalize puede no descomponer
    private const string ConAcento = "áàâäãåāăąéèêëēėęěíìîïīįóòôöõōőúùûüūůűųñńçćčýÿšžźżđłÁÀÂÄÃÅĀĂĄÉÈÊËĒĖĘĚÍÌÎÏĪĮÓÒÔÖÕŌŐÚÙÛÜŪŮŰŲÑŃÇĆČÝŸŠŽŹŻĐŁ";
    private const string SinAcento = "aaaaaaaaaeeeeeeeeiiiiiiooooooouuuuuuuunncccyyszzzdlaaaaaaaaaeeeeeeeeiiiiiiooooooouuuuuuuunncccyyszzzdl";

    public static string Normalizar(string? texto)
    {
        if (string.IsNullOrEmpty(texto)) return "";
        string descompuesto;
        try { descompuesto = texto.Normalize(NormalizationForm.FormD); }
        catch (Exception) { descompuesto = texto; }
        var sb = new StringBuilder(descompuesto.Length);
        var espacio = false;
        foreach (var original in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(original) == UnicodeCategory.NonSpacingMark) continue;   // la tilde suelta
            var i = ConAcento.IndexOf(original);
            var c = i >= 0 ? SinAcento[i] : original;
            var r = c switch
            {
                // ¿ ¡ no se pueden escribir con teclado inglés (se escribe «?Seguro?» o «Seguro?»): ningún ? ! cuenta
                '¿' or '¡' or '?' or '!' => '\0',
                '“' or '”' or '«' or '»' or '„' => '"',
                '‘' or '’' or '´' or '`' => '\'',
                '–' or '—' or '−' => '-',
                'ß' => 's',
                'ø' or 'Ø' => 'o',
                'æ' or 'Æ' => 'a',
                _ => char.ToLowerInvariant(c),
            };
            if (r == '\0') continue;
            if (r is ' ' or '\t' or ' ')
            {
                if (espacio) continue;
                espacio = true;
                sb.Append(' ');
                continue;
            }
            espacio = false;
            sb.Append(r);
        }
        return sb.ToString();
    }

    /// <summary>¿<paramref name="texto"/> contiene <paramref name="buscado"/>, ignorando tildes, ñ, mayúsculas…?</summary>
    public static bool Contiene(string? texto, string? buscado) =>
        Normalizar(texto).Contains(Normalizar(buscado), StringComparison.Ordinal);

    /// <summary>¿Son el mismo texto con las mismas tolerancias?</summary>
    public static bool Iguales(string? a, string? b) =>
        string.Equals(Normalizar(a).Trim(), Normalizar(b).Trim(), StringComparison.Ordinal);
}
