// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Text;
using System.Text.Json;

namespace SQLQuest.Services.Nexo;

/// <summary>Una orden de la consola de peticiones ya interpretada.</summary>
public sealed class OrdenPeticion
{
    public PeticionCruda Peticion { get; } = new();
    /// <summary>IP con la que llega la petición (por defecto 127.0.0.1; <c>--ip</c> simula otro cliente).</summary>
    public string Ip { get; set; } = "127.0.0.1";
    /// <summary>Solicitud lista para la app Forja.</summary>
    public SolicitudHttp Solicitud()
    {
        var s = ServidorForja.Traducir(Peticion);
        s.Ip = Ip;
        return s;
    }
}

/// <summary>Una línea de la respuesta formateada para la terminal: texto y estilo (exito, error, pista, info, tabla, sql).</summary>
public readonly record struct LineaConsola(string Texto, string Estilo);

/// <summary>
/// Consola de peticiones HTTP de las misiones web: entiende la forma corta del juego y la de curl.
/// <code>
/// GET /clientes?pagina=2
/// POST /clientes {"nombre": "Ana"} -H "X-Rol: admin"
/// DELETE /clientes/3 -H "Authorization: Bearer abc"
/// curl -X POST http://127.0.0.1:8080/login -d "usuario=ana&amp;clave=1234"
/// curl /api/saldo -H 'X-Rol: admin' --ip 10.0.0.66
/// </code>
/// </summary>
public static class ConsolaPeticiones
{
    public static readonly IReadOnlyList<string> Metodos = new[] { "GET", "POST", "PUT", "PATCH", "DELETE", "HEAD" };

    /// <summary>Ayuda corta para la terminal.</summary>
    public const string Ayuda =
        "Peticiones: GET /ruta · POST /ruta {\"clave\": \"valor\"} · -H \"X-Rol: admin\" · -d \"a=1&b=2\" · --ip 10.0.0.9 · " +
        "o al estilo curl: curl -X POST /ruta -H 'Content-Type: application/json' -d '{\"a\": 1}'";

    /// <summary>true si la línea parece una petición (empieza por un método HTTP o por curl).</summary>
    public static bool EsPeticion(string linea)
    {
        var p = linea.TrimStart().Split(' ', 2)[0];
        return p.Equals("curl", StringComparison.OrdinalIgnoreCase) || Metodos.Contains(p.ToUpperInvariant());
    }

    private enum TipoTok { Palabra, Json }

    /// <summary>Trocea como una shell sencilla: comillas simples y dobles, y {json}/[json] sin comillas como un solo trozo.</summary>
    private static List<(string Texto, TipoTok Tipo)> Trocear(string s)
    {
        var l = new List<(string, TipoTok)>();
        int i = 0;
        while (i < s.Length)
        {
            if (char.IsWhiteSpace(s[i])) { i++; continue; }
            if (s[i] is '{' or '[')
            {
                int prof = 0, j = i;
                char? comilla = null;
                for (; j < s.Length; j++)
                {
                    var c = s[j];
                    if (comilla != null) { if (c == '\\') j++; else if (c == comilla) comilla = null; continue; }
                    if (c == '"') { comilla = c; continue; }
                    if (c is '{' or '[') prof++;
                    else if (c is '}' or ']' && --prof == 0) { j++; break; }
                }
                l.Add((s[i..Math.Min(j, s.Length)], TipoTok.Json));
                i = j;
                continue;
            }
            var sb = new StringBuilder();
            while (i < s.Length && !char.IsWhiteSpace(s[i]))
            {
                var c = s[i];
                if (c == '\'')
                {
                    var fin = s.IndexOf('\'', i + 1);
                    if (fin < 0) throw new FormatException("Falta cerrar una comilla simple «'».");
                    sb.Append(s, i + 1, fin - i - 1);
                    i = fin + 1;
                }
                else if (c == '"')
                {
                    i++;
                    while (i < s.Length && s[i] != '"')
                    {
                        if (s[i] == '\\' && i + 1 < s.Length && s[i + 1] is '"' or '\\') i++;
                        sb.Append(s[i++]);
                    }
                    if (i >= s.Length) throw new FormatException("Falta cerrar unas comillas dobles «\"».");
                    i++;
                }
                else { sb.Append(c); i++; }
            }
            l.Add((sb.ToString(), TipoTok.Palabra));
        }
        return l;
    }

    /// <summary>Interpreta una línea de la consola. Devuelve null y el motivo en <paramref name="error"/> si no se entiende.</summary>
    public static OrdenPeticion? Interpretar(string linea, out string? error)
    {
        var f = new Fallo();
        var r = Interpretar(linea, f);
        error = f.Mensaje;
        return f.Mensaje == null ? r : null;
    }

    private sealed class Fallo { public string? Mensaje; }

    private static OrdenPeticion? Interpretar(string linea, Fallo f)
    {
        List<(string Texto, TipoTok Tipo)> t;
        try { t = Trocear(linea.Trim()); }
        catch (FormatException e) { f.Mensaje = e.Message; return null; }
        if (t.Count == 0) { f.Mensaje = "Escribe una petición, p. ej. GET /clientes"; return null; }
        var orden = new OrdenPeticion();
        var p = orden.Peticion;
        string? metodo = null, url = null, cuerpo = null;
        bool cuerpoEsJson = false;
        int i = 0;
        var esCurl = t[0].Texto.Equals("curl", StringComparison.OrdinalIgnoreCase);
        if (esCurl) i = 1;
        else
        {
            metodo = t[0].Texto.ToUpperInvariant();
            if (!Metodos.Contains(metodo)) { f.Mensaje = $"«{t[0].Texto}» no es un método HTTP. " + Ayuda; return null; }
            i = 1;
        }
        string? Valor(string opcion)
        {
            if (i + 1 >= t.Count) { f.Mensaje = $"Falta el valor de {opcion}."; return null; }
            return t[++i].Texto;
        }
        for (; i < t.Count; i++)
        {
            var (x, tipo) = t[i];
            if (tipo == TipoTok.Json)
            {
                if (cuerpo != null) { f.Mensaje = "Hay dos cuerpos en la petición."; return null; }
                cuerpo = x; cuerpoEsJson = true;
                continue;
            }
            switch (x)
            {
                case "-X" or "--request":
                    if (Valor(x) is not { } m) return null;
                    metodo = m.ToUpperInvariant();
                    break;
                case "-H" or "--header":
                    {
                        if (Valor(x) is not { } h) return null;
                        var dp = h.IndexOf(':');
                        if (dp <= 0) { f.Mensaje = $"Cabecera no válida «{h}»: escribe -H \"Nombre: valor\"."; return null; }
                        var nombre = h[..dp].Trim();
                        if (nombre.Any(ch => ch <= 32 || ch >= 127)) { f.Mensaje = $"Nombre de cabecera no válido «{nombre}»."; return null; }
                        p.Cabeceras[nombre] = h[(dp + 1)..].Trim();
                        break;
                    }
                case "-d" or "--data" or "--data-raw" or "--data-binary" or "--json":
                    {
                        if (cuerpo != null) { f.Mensaje = "Hay dos cuerpos en la petición."; return null; }
                        if (i + 1 < t.Count && t[i + 1].Tipo == TipoTok.Json) { cuerpo = t[++i].Texto; cuerpoEsJson = true; }
                        else if (Valor(x) is { } d) cuerpo = d;
                        else return null;
                        if (x == "--json") { cuerpoEsJson = true; p.Cabeceras.TryAdd("Accept", "application/json"); }
                        break;
                    }
                case "--ip":
                    {
                        if (Valor(x) is not { } ip) return null;
                        if (!System.Net.IPAddress.TryParse(ip, out _)) { f.Mensaje = $"IP no válida «{ip}»."; return null; }
                        orden.Ip = ip;
                        break;
                    }
                case "-i" or "-s" or "-v" or "-L" or "--include" or "--silent" or "--verbose" or "--location" or "-k" or "--insecure":
                    break; // la consola ya enseña estado y cabeceras siempre
                default:
                    if (x.StartsWith('-') && x.Length > 1) { f.Mensaje = $"Opción desconocida «{x}». " + Ayuda; return null; }
                    if (url != null) { f.Mensaje = $"Sobra «{x}»: ¿faltan comillas? " + Ayuda; return null; }
                    url = x;
                    break;
            }
        }
        if (f.Mensaje != null) return null;
        if (url == null) { f.Mensaje = "Falta la ruta, p. ej. GET /clientes"; return null; }
        // http://127.0.0.1:puerto/ruta → /ruta (la consola siempre habla con tu app)
        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            var ini = url.IndexOf("//", StringComparison.Ordinal) + 2;
            var barra = url.IndexOf('/', ini);
            var host = barra < 0 ? url[ini..] : url[ini..barra];
            var h = host.Split(':')[0].ToLowerInvariant();
            if (h is not ("127.0.0.1" or "localhost"))
            {
                f.Mensaje = $"La consola solo habla con tu app en 127.0.0.1 (no con «{host}»).";
                return null;
            }
            url = barra < 0 ? "/" : url[barra..];
        }
        if (!url.StartsWith('/')) url = "/" + url;
        p.Metodo = metodo ?? (cuerpo != null ? "POST" : "GET");
        if (!Metodos.Contains(p.Metodo)) { f.Mensaje = $"Método desconocido «{p.Metodo}»."; return null; }
        p.Destino = url;
        if (cuerpo != null)
        {
            var pareceJson = cuerpoEsJson || cuerpo.TrimStart().StartsWith('{') || cuerpo.TrimStart().StartsWith('[');
            if (!p.Cabeceras.ContainsKey("Content-Type"))
                p.Cabeceras["Content-Type"] = pareceJson ? "application/json" : "application/x-www-form-urlencoded";
            if (p.Cabeceras["Content-Type"].Contains("json", StringComparison.OrdinalIgnoreCase))
            {
                try { using var _ = JsonDocument.Parse(cuerpo); }
                catch (JsonException e) { f.Mensaje = "El cuerpo no es JSON válido: " + e.Message.Split(". ")[0] + "."; return null; }
            }
            p.Cuerpo = Encoding.UTF8.GetBytes(cuerpo);
            p.Cabeceras["Content-Length"] = p.Cuerpo.Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        p.Cabeceras.TryAdd("Host", "127.0.0.1");
        p.Cabeceras.TryAdd("User-Agent", "consola-forja");
        return orden;
    }

    /// <summary>Respuesta lista para la terminal: estado, tiempo y SQL, cabeceras, cuerpo (JSON con sangría) y errores.</summary>
    public static List<LineaConsola> Formatear(SolicitudHttp req, RespuestaHttp r, int maxLineasCuerpo = 120)
    {
        var l = new List<LineaConsola>();
        var estilo = r.Estado >= 500 ? "error" : r.Estado >= 400 ? "pista" : "exito";
        var ms = r.Duracion.TotalMilliseconds;
        l.Add(new($"HTTP {r.Estado} {Frase(r.Estado)} · {ms:0} ms · {r.SqlEjecutado.Count} SQL" + (r.Estatico ? " · archivo de publico/" : ""), estilo));
        foreach (var kv in r.Cabeceras.Where(kv => !kv.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)))
            l.Add(new($"  {kv.Key}: {kv.Value}", "info"));
        l.Add(new($"  Content-Type: {r.TipoContenido}", "info"));
        foreach (var s in r.Salida.Replace("\r", "").Split('\n')) if (s.Length > 0) l.Add(new(s, "tabla"));
        if (req.Metodo != "HEAD")
        {
            var cuerpo = r.CuerpoBytes != null ? $"(binario: {r.CuerpoBytes.Length} bytes)" : Bonito(r.Cuerpo, r.TipoContenido);
            var lineas = cuerpo.Replace("\r", "").Split('\n');
            foreach (var s in lineas.Take(maxLineasCuerpo)) l.Add(new(s, "info"));
            if (lineas.Length > maxLineasCuerpo) l.Add(new($"… ({lineas.Length - maxLineasCuerpo} líneas más)", "pista"));
        }
        foreach (var e in r.Errores) l.Add(new($"{r.Estado} · {e.Archivo}:{e.Linea} {e.Tipo}: {e.Mensaje}", "error"));
        return l;
    }

    /// <summary>JSON con sangría; el resto, tal cual.</summary>
    public static string Bonito(string cuerpo, string tipo)
    {
        if (!tipo.Contains("json", StringComparison.OrdinalIgnoreCase) || cuerpo.Length == 0) return cuerpo;
        try
        {
            using var doc = JsonDocument.Parse(cuerpo);
            return JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            });
        }
        catch (JsonException) { return cuerpo; }
    }

    private static string Frase(int estado) => estado switch
    {
        200 => "OK", 201 => "Created", 204 => "No Content", 301 => "Moved Permanently", 302 => "Found", 304 => "Not Modified",
        400 => "Bad Request", 401 => "Unauthorized", 403 => "Forbidden", 404 => "Not Found", 405 => "Method Not Allowed",
        409 => "Conflict", 413 => "Content Too Large", 422 => "Unprocessable Content", 429 => "Too Many Requests",
        500 => "Internal Server Error", 502 => "Bad Gateway", 503 => "Service Unavailable",
        _ => "",
    };
}
