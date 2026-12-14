// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
namespace SQLQuest.Services.Nexo;

/// <summary>
/// Archivos estáticos de una app Forja: lo que hay en <c>publico/</c> (css, js, imágenes…) se sirve tal cual en la raíz
/// de la web (<c>publico/css/app.css</c> → <c>GET /css/app.css</c>). Nunca se sirve nada fuera de publico/, ni archivos
/// ocultos (<c>.env</c>), bases de datos, código Nexo ni carpetas <c>config</c>: se responde 404 como si no existieran.
/// </summary>
public static class Estaticos
{
    /// <summary>Carpeta de los archivos públicos dentro del proyecto.</summary>
    public const string Carpeta = "publico";

    /// <summary>Tamaño máximo de un archivo estático (el resto se queda fuera para no colgar el juego).</summary>
    public const long TamMaximo = 10 * 1024 * 1024;

    /// <summary>Tipo MIME por extensión.</summary>
    public static readonly IReadOnlyDictionary<string, string> Tipos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html", [".htm"] = "text/html", [".css"] = "text/css",
        [".js"] = "text/javascript", [".mjs"] = "text/javascript", [".json"] = "application/json", [".map"] = "application/json",
        [".txt"] = "text/plain", [".csv"] = "text/csv", [".xml"] = "application/xml",
        [".svg"] = "image/svg+xml", [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif", [".webp"] = "image/webp", [".ico"] = "image/x-icon",
        [".woff"] = "font/woff", [".woff2"] = "font/woff2", [".ttf"] = "font/ttf",
        [".pdf"] = "application/pdf", [".mp3"] = "audio/mpeg", [".wav"] = "audio/wav",
    };

    /// <summary>Extensiones que nunca se sirven aunque alguien las deje en publico/ (secretos, bases, código del servidor).</summary>
    private static readonly HashSet<string> Prohibidas = new(StringComparer.OrdinalIgnoreCase)
    {
        ".env", ".db", ".sqlite", ".sqlite3", ".db-journal", ".db-wal", ".db-shm", ".nx", ".bak", ".log", ".key", ".pem",
    };

    /// <summary>true si el tipo es texto (se envía con charset=utf-8).</summary>
    public static bool EsTexto(string tipo) =>
        tipo.StartsWith("text/", StringComparison.Ordinal) || tipo is "application/json" or "application/xml" or "image/svg+xml";

    /// <summary>
    /// Ruta segura dentro de publico/ para una URL («/css/app.css»), o null si la URL intenta salir, apunta a algo
    /// oculto o prohibido. No comprueba si existe.
    /// </summary>
    public static string? RutaSegura(string raizProyecto, string rutaUrl)
    {
        string ruta;
        try { ruta = Uri.UnescapeDataString(rutaUrl); }
        catch { return null; }
        if (ruta.Contains('\0') || ruta.Contains('\\') || ruta.Contains(':')) return null;
        var segs = ruta.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segs.Length == 0) return null;
        foreach (var s in segs)
        {
            // «..», «.env», «.git»… y cualquier carpeta config/ (aunque esté dentro de publico/)
            if (s.StartsWith('.') || s.Equals("config", StringComparison.OrdinalIgnoreCase)) return null;
        }
        if (Prohibidas.Contains(Path.GetExtension(segs[^1]))) return null;
        var raiz = Path.GetFullPath(Path.Combine(raizProyecto, Carpeta)).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(raiz, string.Join(Path.DirectorySeparatorChar, segs)));
        return full.StartsWith(raiz, StringComparison.Ordinal) ? full : null;
    }

    /// <summary>
    /// Respuesta con el archivo de publico/ que pide la solicitud (GET o HEAD), o null si no hay ninguno que servir.
    /// Con <paramref name="indice"/>, una carpeta sirve su index.html.
    /// </summary>
    public static RespuestaHttp? Servir(string raizProyecto, SolicitudHttp req, bool indice = false)
    {
        if (string.IsNullOrEmpty(raizProyecto) || req.Metodo is not ("GET" or "HEAD")) return null;
        var full = RutaSegura(raizProyecto, req.Ruta);
        if (full == null && indice && req.Ruta.Trim('/').Length == 0)
            full = Path.GetFullPath(Path.Combine(raizProyecto, Carpeta));
        if (full == null) return null;
        if (Directory.Exists(full))
        {
            if (!indice) return null;
            full = Path.Combine(full, "index.html");
        }
        var fi = new FileInfo(full);
        if (!fi.Exists) return null;
        if (fi.Length > TamMaximo)
            return new RespuestaHttp { Estado = 413, TipoContenido = "text/plain", Cuerpo = $"El archivo pesa más de {TamMaximo / 1024 / 1024} MB." };
        var tipo = Tipos.TryGetValue(fi.Extension, out var t) ? t : "application/octet-stream";
        var res = new RespuestaHttp { Estado = 200, TipoContenido = tipo };
        if (EsTexto(tipo)) res.Cuerpo = File.ReadAllText(full);
        else res.CuerpoBytes = File.ReadAllBytes(full);
        res.Cabeceras["Content-Type"] = tipo;
        res.Cabeceras["Cache-Control"] = "no-cache";
        res.Cabeceras["X-Forja-Estatico"] = Carpeta + "/" + Path.GetRelativePath(Path.Combine(raizProyecto, Carpeta), full).Replace('\\', '/');
        res.Estatico = true;
        return res;
    }
}
