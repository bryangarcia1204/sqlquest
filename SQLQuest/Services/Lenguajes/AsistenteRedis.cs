// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using SQLQuest.Controls.Editor;
using SQLQuest.Services.Oficina;
using SQLQuest.Services.Redis;

namespace SQLQuest.Services.Lenguajes;

/// <summary>
/// Linter, autocompletado y colores para comandos de redis-cli. Conoce las claves reales (y su tipo)
/// gracias a la foto de la cámara, así que puede avisar de un WRONGTYPE antes de ejecutar.
/// </summary>
public sealed class AsistenteRedis : IAsistenteCodigo
{
    private static readonly Color CComando = Color.Parse("#C586C0");
    private static readonly Color COpcion = Color.Parse("#569CD6");
    private static readonly Color CCadena = Color.Parse("#CE9178");
    private static readonly Color CNumero = Color.Parse("#B5CEA8");
    private static readonly Color CComentario = Color.Parse("#6A9955");
    private static readonly Color CCampo = Color.Parse("#9CDCFE");
    private static readonly Color CClaveNueva = Color.Parse("#E2E8F0");

    /// <summary>Mismos colores que las etiquetas de las cajas de seguridad de la cámara.</summary>
    public static Color ColorTipo(string tipo) => tipo switch
    {
        "string" => Color.Parse("#22D3EE"),
        "hash" => Color.Parse("#A78BFA"),
        "list" => Color.Parse("#34D399"),
        "set" => Color.Parse("#FBBF24"),
        "zset" => Color.Parse("#F472B6"),
        "stream" => Color.Parse("#60A5FA"),
        _ => CClaveNueva
    };

    private readonly Func<Instantanea?> _foto;

    public AsistenteRedis(Func<Instantanea?> foto) { _foto = foto; }

    private sealed record Arg(int Ini, int Len, string Texto, bool Citado, bool SinCerrar);

    /// <summary>Cada línea (sin comentarios) es un comando con sus argumentos.</summary>
    private static List<List<Arg>> Lineas(string s, List<(int, int)>? comentarios = null)
    {
        var res = new List<List<Arg>>();
        var pos = 0;
        foreach (var linea in s.Split('\n'))
        {
            var args = new List<Arg>();
            var i = 0;
            while (i < linea.Length)
            {
                var c = linea[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '#' && args.Count == 0) { comentarios?.Add((pos + i, linea.Length - i)); break; }
                if (c is '"' or '\'')
                {
                    var j = i + 1;
                    while (j < linea.Length && linea[j] != c) { if (linea[j] == '\\') j++; j++; }
                    var cerrada = j < linea.Length;
                    var fin = Math.Min(linea.Length, j + 1);
                    args.Add(new Arg(pos + i, fin - i, linea[(i + 1)..Math.Max(i + 1, cerrada ? j : fin)], true, !cerrada));
                    i = fin;
                    continue;
                }
                var k = i;
                while (k < linea.Length && !char.IsWhiteSpace(linea[k])) k++;
                args.Add(new Arg(pos + i, k - i, linea[i..k], false, false));
                i = k;
            }
            res.Add(args);
            pos += linea.Length + 1;
        }
        return res;
    }

    private Dictionary<string, Archivador> Claves()
    {
        try { return (_foto()?.Archivadores ?? new List<Archivador>()).GroupBy(a => a.Tabla).ToDictionary(g => g.Key, g => g.First()); }
        catch { return new Dictionary<string, Archivador>(); }
    }

    /// <summary>Índices de los argumentos (contando el comando como 0) que son claves.</summary>
    private static IEnumerable<int> PosicionesClave(ComandoRedis c, int total)
    {
        var n = c.ClavesIniciales;
        if (n == 0) yield break;
        if (n == -1) { for (var i = 1; i < total; i++) yield return i; yield break; }
        if (n == -2) { for (var i = 1; i < total; i += 2) yield return i; yield break; }
        for (var i = 1; i <= n && i < total; i++) yield return i;
    }

    // =====================================================================
    //  Linter
    // =====================================================================

    public List<Diagnostico> Diagnosticar(string texto)
    {
        var res = new List<Diagnostico>();
        var claves = Claves();
        var hayFoto = claves.Count > 0;
        var creadasEnScript = new Dictionary<string, string>(); // clave → tipo que le dio el propio script
        var enMulti = false;
        foreach (var args in Lineas(texto))
        {
            if (args.Count == 0) continue;
            foreach (var a in args.Where(a => a.SinCerrar))
                res.Add(new Diagnostico(a.Ini, a.Len, Gravedad.Error, "Falta cerrar las comillas."));
            var nombre = args[0].Texto;
            var cmd = CatalogoRedis.Buscar(nombre);
            if (cmd is null && args.Count == 1 && args[0].Ini + args[0].Len == texto.TrimEnd(' ').Length &&
                CatalogoRedis.Todos.Where(c => c.Nombre.StartsWith(nombre, StringComparison.OrdinalIgnoreCase)).Select(c => c.Nombre).Take(4).ToList() is { Count: > 0 } posibles)
            {
                // se está escribiendo ahora mismo: no es un error todavía
                res.Add(new Diagnostico(args[0].Ini, args[0].Len, Gravedad.Sugerencia, $"Sigue escribiendo… {string.Join(", ", posibles)} (Tab completa)."));
                continue;
            }
            if (cmd is null)
            {
                var p = Textos.Parecida(nombre, CatalogoRedis.Todos.Select(c => c.Nombre));
                res.Add(new Diagnostico(args[0].Ini, args[0].Len, Gravedad.Error, p is not null
                    ? $"«{nombre}» no es un comando de Redis. ¿Quisiste decir {p}?"
                    : $"«{nombre}» no es un comando de Redis (o el juego no lo enseña). Mira la lista de comandos del panel izquierdo."));
                continue;
            }
            var n = args.Count - 1;
            if (n < cmd.MinArgs)
                res.Add(new Diagnostico(args[0].Ini, args[^1].Ini + args[^1].Len - args[0].Ini, Gravedad.Error,
                    $"A {cmd.Nombre} le faltan argumentos. Se escribe: {cmd.Sintaxis}"));
            else if (cmd.MaxArgs >= 0 && n > cmd.MaxArgs)
                res.Add(new Diagnostico(args[cmd.MaxArgs + 1].Ini, args[^1].Ini + args[^1].Len - args[cmd.MaxArgs + 1].Ini, Gravedad.Error,
                    $"A {cmd.Nombre} le sobran argumentos. Se escribe: {cmd.Sintaxis}"));
            else if (cmd.Nombre is "HSET" or "MSET" && (n - (cmd.Nombre == "HSET" ? 1 : 0)) % 2 != 0)
                res.Add(new Diagnostico(args[^1].Ini, args[^1].Len, Gravedad.Error, $"{cmd.Nombre} va por parejas ({(cmd.Nombre == "HSET" ? "campo valor" : "clave valor")}): a este le falta su pareja."));

            if (cmd.Nombre == "MULTI") enMulti = true;
            if (cmd.Nombre is "EXEC" or "DISCARD") enMulti = false;
            if (cmd.Nombre is "KEYS")
                res.Add(new Diagnostico(args[0].Ini, args[0].Len, Gravedad.Aviso, "KEYS recorre TODAS las claves y bloquea el servidor en producción. Para recorrerlas, mejor SCAN."));
            if (cmd.Nombre is "FLUSHDB" or "FLUSHALL")
                res.Add(new Diagnostico(args[0].Ini, args[0].Len, Gravedad.Aviso, $"{cmd.Nombre} borra todas las claves sin vuelta atrás."));
            if (cmd.Nombre == "HGETALL")
                res.Add(new Diagnostico(args[0].Ini, args[0].Len, Gravedad.Sugerencia, "Si solo necesitas algunos campos, HMGET es más eficiente que HGETALL."));

            // tipos de las claves
            foreach (var i in PosicionesClave(cmd, args.Count))
            {
                var k = args[i].Texto;
                if (creadasEnScript.TryGetValue(k, out var tipoScript))
                {
                    if (cmd.TipoClave.Length > 0 && tipoScript.Length > 0 && tipoScript != cmd.TipoClave)
                        res.Add(new Diagnostico(args[i].Ini, args[i].Len, Gravedad.Error,
                            $"WRONGTYPE: más arriba guardas «{k}» como {tipoScript} y {cmd.Nombre} trabaja con {cmd.TipoClave}."));
                }
                else if (claves.TryGetValue(k, out var a))
                {
                    if (cmd.TipoClave.Length > 0 && a.Tipo != cmd.TipoClave)
                        res.Add(new Diagnostico(args[i].Ini, args[i].Len, Gravedad.Error,
                            $"WRONGTYPE: «{k}» es un {a.Tipo} y {cmd.Nombre} trabaja con {cmd.TipoClave}. Comprueba el tipo con TYPE {k}."));
                }
                else if (!cmd.Escribe && hayFoto && cmd.Nombre is not ("EXISTS" or "TYPE" or "TTL" or "PTTL" or "WATCH" or "SCAN" or "KEYS"))
                {
                    var p = Textos.Parecida(k, claves.Keys);
                    res.Add(new Diagnostico(args[i].Ini, args[i].Len, p is not null ? Gravedad.Aviso : Gravedad.Info, p is not null
                        ? $"La clave «{k}» no existe. ¿Quisiste decir «{p}»?"
                        : $"La clave «{k}» no existe ahora mismo: {cmd.Nombre} devolverá vacío/(nil)."));
                }
                if (cmd.Nombre is "DEL" or "UNLINK" or "GETDEL") creadasEnScript.Remove(k);
                else if (cmd.Escribe && !creadasEnScript.ContainsKey(k)) creadasEnScript[k] = claves.TryGetValue(k, out var ya) ? ya.Tipo : cmd.TipoClave;
            }
            if (enMulti && cmd.Nombre is not "MULTI" && !cmd.Escribe && cmd.Nombre is not ("EXEC" or "DISCARD" or "WATCH"))
                res.Add(new Diagnostico(args[0].Ini, args[0].Len, Gravedad.Sugerencia, "Dentro de MULTI la respuesta será QUEUED: el valor llega al hacer EXEC."));
        }
        return res;
    }

    // =====================================================================
    //  Colores
    // =====================================================================

    public List<TokenColor> Colorear(string texto)
    {
        var r = new List<TokenColor>();
        var claves = Claves();
        var comentarios = new List<(int, int)>();
        foreach (var args in Lineas(texto, comentarios))
        {
            if (args.Count == 0) continue;
            var cmd = CatalogoRedis.Buscar(args[0].Texto);
            r.Add(new TokenColor(args[0].Ini, args[0].Len, cmd is null ? EditorInteligente.ColorError : CComando,
                cmd is null ? null : $"{cmd.Nombre} · {cmd.Grupo}\n{cmd.Sintaxis}\n{cmd.Descripcion}", Negrita: true));
            var posClave = cmd is null ? new HashSet<int>() : PosicionesClave(cmd, args.Count).ToHashSet();
            string? hashDe = null;
            for (var i = 1; i < args.Count; i++)
            {
                var a = args[i];
                if (posClave.Contains(i))
                {
                    if (claves.TryGetValue(a.Texto, out var arch))
                    {
                        r.Add(new TokenColor(a.Ini, a.Len, ColorTipo(arch.Tipo), $"clave {arch.Tipo} · {arch.Total} elemento(s)"));
                        if (arch.Tipo == "hash") hashDe = a.Texto;
                    }
                    else r.Add(new TokenColor(a.Ini, a.Len, cmd?.TipoClave is { Length: > 0 } t ? ColorTipo(t) : CClaveNueva,
                        cmd?.Escribe == true ? $"clave nueva ({cmd.TipoClave})" : "clave que aún no existe", Cursiva: true, Opacidad: 0.85));
                    continue;
                }
                if (a.Citado) { r.Add(new TokenColor(a.Ini, a.Len, CCadena, "texto")); continue; }
                if (CatalogoRedis.Opciones.Contains(a.Texto)) { r.Add(new TokenColor(a.Ini, a.Len, COpcion, "opción del comando")); continue; }
                if (double.TryParse(a.Texto, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _) || a.Texto is "*" or "-" or "+")
                { r.Add(new TokenColor(a.Ini, a.Len, CNumero, "número")); continue; }
                if (hashDe is not null && claves.TryGetValue(hashDe, out var h) && h.Filas.Any(f => f[0] == a.Texto))
                    r.Add(new TokenColor(a.Ini, a.Len, CCampo, $"campo del hash {hashDe}"));
                else r.Add(new TokenColor(a.Ini, a.Len, CCadena));
            }
        }
        foreach (var (ini, len) in comentarios) r.Add(new TokenColor(ini, len, CComentario, Cursiva: true));
        return r;
    }

    // =====================================================================
    //  Autocompletado
    // =====================================================================

    public string? Sugerir(string texto, int cursor)
    {
        var (palabra, ini) = PalabraRedis(texto, cursor);
        if (palabra.Length == 0) return null;
        var inicioLinea = texto.LastIndexOf('\n', Math.Max(0, ini - 1)) + 1;
        if (ini > 0 && texto.LastIndexOf('\n', ini - 1) < inicioLinea - 1) inicioLinea = 0;
        var antes = texto[inicioLinea..ini];
        if (antes.TrimStart().StartsWith('#')) return null;
        var previos = antes.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var claves = Claves();

        if (previos.Length == 0)
            return Textos.Completar(palabra, CatalogoRedis.Todos.Select(c => c.Nombre).OrderBy(n => Frecuencia(n)));

        var cmd = CatalogoRedis.Buscar(previos[0]);
        if (cmd is null) return null;
        var posicion = previos.Length; // índice del argumento que se escribe
        if (PosicionesClave(cmd, posicion + 1).Contains(posicion))
        {
            // claves del tipo que pide el comando primero
            var candidatas = claves.Values
                .OrderBy(a => cmd.TipoClave.Length == 0 || a.Tipo == cmd.TipoClave ? 0 : 1)
                .Select(a => a.Tabla);
            return Textos.Completar(palabra, candidatas, false);
        }
        // campos de un hash (HGET clave campo…)
        if (cmd.TipoClave == "hash" && previos.Length >= 2 && claves.TryGetValue(previos[1], out var h) && h.Tipo == "hash")
            return Textos.Completar(palabra, h.Filas.Select(f => f[0]), false);
        return Textos.Completar(palabra, CatalogoRedis.Opciones.Where(o => char.IsLetter(o[0])));
    }

    private static int Frecuencia(string n) => n switch
    {
        "GET" => 0, "SET" => 1, "HSET" => 2, "HGET" => 3, "HGETALL" => 4, "DEL" => 5, "EXPIRE" => 6, "TTL" => 7, "INCR" => 8, "LPUSH" => 9,
        "RPUSH" => 10, "LRANGE" => 11, "SADD" => 12, "SMEMBERS" => 13, "ZADD" => 14, "ZRANGE" => 15, "KEYS" => 16, "EXISTS" => 17, "TYPE" => 18, _ => 50
    };

    /// <summary>En Redis las claves llevan ':' y '-': la "palabra" llega hasta el último espacio.</summary>
    private static (string, int) PalabraRedis(string texto, int cursor)
    {
        var i = Math.Min(cursor, texto.Length);
        var ini = i;
        while (ini > 0 && !char.IsWhiteSpace(texto[ini - 1]) && texto[ini - 1] is not '"' and not '\'') ini--;
        return (texto[ini..i], ini);
    }
}
