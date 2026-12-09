// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SQLQuest.Services.Oficina;

/// <summary>Una palabra que se puede arrastrar al editor: nombre de tabla, columna o valor.</summary>
public sealed record FichaToken(string Etiqueta, string Token, string Tabla, string Tipo);

/// <summary>Las fichas arrastrables de una tabla (o clave Redis): su nombre, sus columnas y algunos valores reales.</summary>
public sealed class TablaFichas
{
    public FichaToken Nombre { get; init; } = new("", "", "", "tabla");
    public List<FichaToken> Columnas { get; init; } = new();
    public List<FichaToken> Valores { get; init; } = new();
    public bool HayValores => Valores.Count > 0;
}

/// <summary>
/// Construye el material arrastrable a partir de la foto de la base (la misma que dibuja la oficina):
/// así el jugador puede montar el SQL arrastrando en vez de teclear, sin perder la opción de escribir.
/// </summary>
public static class FichasEsquema
{
    private const int ValoresPorTabla = 10;

    public static List<TablaFichas> Desde(Instantanea? foto, bool redis = false)
    {
        var res = new List<TablaFichas>();
        if (foto is null) return res;
        foreach (var a in foto.Archivadores)
        {
            var nombre = new FichaToken(a.Tabla, Identificador(a.Tabla, redis), a.Tabla, redis ? "clave" : "tabla");
            var columnas = redis
                ? (a.Tipo == "hash" ? a.Filas.Select(f => f[0]).Distinct().Take(12).Select(c => new FichaToken(c, c, a.Tabla, "campo")).ToList() : new List<FichaToken>())
                : a.Columnas.Select(c => new FichaToken(c, Identificador(c, false), a.Tabla, "columna")).ToList();
            res.Add(new TablaFichas { Nombre = nombre, Columnas = columnas, Valores = Valores(a, redis) });
        }
        return res;
    }

    /// <summary>Valores útiles para filtrar: los de columnas con pocos valores distintos (ciudad, tipo, estado…).</summary>
    private static List<FichaToken> Valores(Archivador a, bool redis)
    {
        var lista = new List<FichaToken>();
        if (a.Filas.Count == 0) return lista;
        var ncols = a.Columnas.Count;
        var candidatas = Enumerable.Range(0, ncols)
            .Select(i => (i, Distintos: a.Filas.Select(f => i < f.Length ? f[i] : "").Where(v => v.Length > 0 && v != "NULL").Distinct().ToList()))
            .Where(x => x.Distintos.Count > 0)
            // primero las columnas "categóricas" (pocos valores repetidos), después el resto
            .OrderBy(x => x.Distintos.Count <= Math.Max(2, a.Filas.Count / 2) ? 0 : 1)
            .ThenBy(x => x.Distintos.Count);
        foreach (var (i, distintos) in candidatas)
        {
            if (redis && a.Tipo == "hash" && i == 0) continue; // los campos ya están como columnas
            foreach (var v in distintos.Take(4))
            {
                if (lista.Count >= ValoresPorTabla) return lista;
                var token = redis ? Comillas(v) : Literal(v);
                if (lista.All(x => x.Token != token))
                    lista.Add(new FichaToken(v.Length > 18 ? v[..17] + "…" : v, token, a.Tabla, "valor"));
            }
        }
        return lista;
    }

    private static string Literal(string v) =>
        double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? v : "'" + v.Replace("'", "''") + "'";

    private static string Comillas(string v) => v.Any(char.IsWhiteSpace) || v.Length == 0 ? "\"" + v.Replace("\"", "\\\"") + "\"" : v;

    private static string Identificador(string n, bool redis) =>
        redis || n.All(c => char.IsLetterOrDigit(c) || c == '_') ? n : "\"" + n.Replace("\"", "\"\"") + "\"";
}
