// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace SQLQuest.Services.Nexo;

/// <summary>
/// Servidor HTTP de verdad (solo en 127.0.0.1, en un puerto libre) para la app Forja del proyecto: el navegador del
/// juego, el del sistema o cualquier cliente pueden pedirle páginas. Usa <see cref="TcpListener"/> (y no HttpListener,
/// que en Windows pide permisos de URL). Las peticiones se atienden de una en una, porque el intérprete no es multihilo,
/// y la app se vuelve a cargar con <see cref="Recargar"/> (al guardar o al ejecutar).
/// </summary>
public sealed class ServidorForja : IDisposable
{
    private static readonly TimeSpan EsperaLectura = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan EsperaKeepAlive = TimeSpan.FromSeconds(5);

    private readonly string _raiz;
    private readonly Func<CancellationToken, NexoHost> _crearHost;
    private readonly object _candado = new();
    private readonly CancellationTokenSource _cts = new();
    private TcpListener? _escucha;
    private ForjaApp? _app;
    private bool _recargar = true;
    private int _atendidas;

    /// <param name="raiz">Carpeta del proyecto Forja.</param>
    /// <param name="crearHost">Configuración del intérprete para cada carga de la app (permisos, conexiones, Redis…).</param>
    public ServidorForja(string raiz, Func<CancellationToken, NexoHost> crearHost)
    {
        _raiz = raiz;
        _crearHost = crearHost;
    }

    /// <summary>Puerto en el que escucha (0 si no está arrancado).</summary>
    public int Puerto { get; private set; }

    /// <summary>true mientras acepta conexiones.</summary>
    public bool Activo => _escucha != null && !_cts.IsCancellationRequested;

    /// <summary>Dirección de la web: http://127.0.0.1:puerto/</summary>
    public string Url => $"http://127.0.0.1:{Puerto}/";

    /// <summary>Peticiones atendidas desde que arrancó.</summary>
    public int Atendidas => _atendidas;

    /// <summary>Se lanza (en un hilo de fondo) tras atender cada petición, venga del navegador o de <see cref="Atender"/>.</summary>
    public event Action<SolicitudHttp, RespuestaHttp>? Atendida;

    /// <summary>Errores de carga de la app en la última recarga (vacía si cargó bien o aún no se ha cargado).</summary>
    public IReadOnlyList<NexoErrorInfo> ErroresCarga { get { lock (_candado) return _app?.ErroresCarga.ToList() ?? new List<NexoErrorInfo>(); } }

    /// <summary>Empieza a escuchar en 127.0.0.1 en un puerto libre que elige el sistema.</summary>
    public void Iniciar()
    {
        if (_escucha != null) return;
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        _escucha = l;
        Puerto = ((IPEndPoint)l.LocalEndpoint).Port;
        _ = Task.Run(() => AceptarAsync(l, _cts.Token));
    }

    /// <summary>La próxima petición carga la app de nuevo (tras guardar archivos o ejecutar el programa).</summary>
    public void Recargar()
    {
        lock (_candado) _recargar = true;
    }

    /// <summary>
    /// Cierra la app cargada y sus conexiones a la base (la siguiente petición la vuelve a cargar). Hay que llamarlo antes
    /// de borrar o recrear la base: en Windows un archivo abierto no se puede borrar y PostgreSQL no tira una base con
    /// conexiones abiertas.
    /// </summary>
    public void Soltar()
    {
        lock (_candado)
        {
            _app?.Dispose();
            _app = null;
            _recargar = true;
        }
    }

    /// <summary>
    /// Ejecuta <paramref name="accion"/> con la app cerrada y las peticiones en espera (p. ej. mientras se recrea la base):
    /// nadie abre una conexión a una base a medio borrar.
    /// </summary>
    public void SinApp(Action accion)
    {
        lock (_candado)
        {
            _app?.Dispose();
            _app = null;
            _recargar = true;
            accion();
        }
    }

    /// <summary>
    /// Atiende una solicitud con la app del proyecto (cargándola si hace falta), de una en una. La usan el servidor TCP y
    /// la consola de peticiones del juego, para que las dos vean la misma app.
    /// </summary>
    public RespuestaHttp Atender(SolicitudHttp req)
    {
        RespuestaHttp r;
        lock (_candado)
        {
            if (_recargar || _app == null)
            {
                _app?.Dispose();
                _app = ForjaApp.Cargar(_raiz, _crearHost(_cts.Token));
                _recargar = false;
            }
            try { r = _app.Despachar(req); }
            catch (Exception ex)
            {
                r = new RespuestaHttp { Estado = 500, TipoContenido = "text/plain", Cuerpo = "Error interno del servidor Forja: " + ex.Message };
            }
        }
        Interlocked.Increment(ref _atendidas);
        try { Atendida?.Invoke(req, r); } catch { /* quien escucha nunca tumba el servidor */ }
        return r;
    }

    /// <summary>Ejecuta algo con la app cargada (migrar, sembrar, comandos…) bajo el mismo candado que las peticiones.</summary>
    public T ConApp<T>(Func<ForjaApp, T> accion)
    {
        lock (_candado)
        {
            if (_recargar || _app == null)
            {
                _app?.Dispose();
                _app = ForjaApp.Cargar(_raiz, _crearHost(_cts.Token));
                _recargar = false;
            }
            return accion(_app);
        }
    }

    public void Detener()
    {
        if (_cts.IsCancellationRequested) return;
        _cts.Cancel();
        try { _escucha?.Stop(); } catch { }
        lock (_candado)
        {
            _app?.Dispose();
            _app = null;
        }
    }

    public void Dispose()
    {
        Detener();
        _cts.Dispose();
    }

    // ───────────────────────────── red ─────────────────────────────

    private async Task AceptarAsync(TcpListener l, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient cliente;
            try { cliente = await l.AcceptTcpClientAsync(ct); }
            catch { break; }
            _ = Task.Run(() => ConexionAsync(cliente, ct));
        }
    }

    private async Task ConexionAsync(TcpClient cliente, CancellationToken ct)
    {
        using var c = cliente;
        c.NoDelay = true;
        try
        {
            using var red = c.GetStream();
            var lector = new LectorHttp(red);
            var primera = true;
            while (!ct.IsCancellationRequested)
            {
                using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limite.CancelAfter(primera ? EsperaLectura : EsperaKeepAlive);
                PeticionCruda? p;
                try { p = await lector.LeerAsync(limite.Token); }
                catch (ErrorPeticion e)
                {
                    await EscribirAsync(red, Simple(e.Estado, e.Message), metodoHead: false, seguir: false, ct);
                    return;
                }
                catch (OperationCanceledException) { return; }
                if (p == null) return;
                primera = false;
                var seguir = p.KeepAlive;
                RespuestaHttp r;
                if (!HostValido(p.Cabeceras.GetValueOrDefault("Host")))
                    r = Simple(421, "Host no permitido: este servidor solo atiende a 127.0.0.1 y localhost.");
                else
                {
                    var req = Traducir(p);
                    // el intérprete corre fuera del hilo de red; las peticiones esperan su turno en Atender
                    r = await Task.Run(() => Atender(req), CancellationToken.None);
                    if (r.Estado >= 500 && r.Errores.Count > 0 && p.Cabeceras.GetValueOrDefault("Accept", "").Contains("text/html"))
                        r = PaginaError(req, r);
                }
                await EscribirAsync(red, r, p.Metodo == "HEAD", seguir, ct);
                if (!seguir) return;
            }
        }
        catch { /* el cliente cerró, se agotó la espera o el servidor se detuvo */ }
    }

    private bool HostValido(string? host)
    {
        if (string.IsNullOrEmpty(host)) return true; // HTTP/1.0 sin Host
        var h = host.Trim().ToLowerInvariant();
        var p = ":" + Puerto.ToString(CultureInfo.InvariantCulture);
        return h is "127.0.0.1" or "localhost" or "[::1]" || h == "127.0.0.1" + p || h == "localhost" + p || h == "[::1]" + p;
    }

    /// <summary>Convierte la petición recibida por la red en la solicitud que entiende Forja (query, cabeceras y cuerpo).</summary>
    internal static SolicitudHttp Traducir(PeticionCruda p)
    {
        var destino = p.Destino;
        // forma absoluta (http://host/ruta): nos quedamos con la ruta
        if (destino.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || destino.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            var i = destino.IndexOf('/', destino.IndexOf("//", StringComparison.Ordinal) + 2);
            destino = i < 0 ? "/" : destino[i..];
        }
        var frag = destino.IndexOf('#');
        if (frag >= 0) destino = destino[..frag];
        var req = SolicitudHttp.Crear(p.Metodo, destino, LeerCuerpo(p));
        foreach (var kv in p.Cabeceras) req.Cabeceras[kv.Key] = kv.Value;
        return req;
    }

    /// <summary>Cuerpo JSON (objeto) o de formulario a diccionario. Cualquier otra cosa queda en «_cuerpo» como texto.</summary>
    public static Dictionary<string, object?> LeerCuerpo(PeticionCruda p)
    {
        var d = new Dictionary<string, object?>();
        if (p.Cuerpo.Length == 0) return d;
        var tipo = p.Cabeceras.GetValueOrDefault("Content-Type", "").ToLowerInvariant();
        var texto = Encoding.UTF8.GetString(p.Cuerpo);
        if (tipo.Contains("application/json"))
        {
            try
            {
                using var doc = JsonDocument.Parse(texto);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in doc.RootElement.EnumerateObject()) d[prop.Name] = prop.Value.Clone();
                    return d;
                }
            }
            catch (JsonException) { }
            d["_cuerpo"] = texto;
            return d;
        }
        if (tipo.Contains("application/x-www-form-urlencoded"))
        {
            foreach (var par in texto.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = par.Split('=', 2);
                string Dec(string s) { try { return Uri.UnescapeDataString(s.Replace('+', ' ')); } catch { return s; } }
                d[Dec(kv[0])] = kv.Length > 1 ? Dec(kv[1]) : "";
            }
            return d;
        }
        d["_cuerpo"] = texto;
        return d;
    }

    private static RespuestaHttp Simple(int estado, string texto)
    {
        var r = new RespuestaHttp { Estado = estado, TipoContenido = "text/plain", Cuerpo = texto };
        r.Cabeceras["Content-Type"] = "text/plain";
        return r;
    }

    /// <summary>Página de error de desarrollo: qué falló y en qué archivo y línea (solo para quien pide HTML).</summary>
    private static RespuestaHttp PaginaError(SolicitudHttp req, RespuestaHttp r)
    {
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>500 · Error en la app Forja</title><style>")
          .Append("body{font-family:system-ui,sans-serif;background:#0b1222;color:#e2e8f0;margin:0;padding:32px}")
          .Append("h1{color:#f87171;margin:0 0 4px}small{color:#94a3b8}.e{background:#141d31;border-left:4px solid #f87171;padding:12px 16px;margin:16px 0;border-radius:6px}")
          .Append("code,pre{font-family:ui-monospace,monospace;color:#fbbf24}pre{white-space:pre-wrap;color:#cbd5e1}")
          .Append("</style></head><body><h1>500 · Error interno del servidor</h1><small>")
          .Append(Plantillas.EscaparHtml(req.ToString()))
          .Append(" · página de desarrollo de Forja (en producción el visitante no vería estos detalles)</small>");
        foreach (var e in r.Errores)
        {
            sb.Append("<div class=\"e\"><b>").Append(Plantillas.EscaparHtml(e.Tipo)).Append("</b> en <code>")
              .Append(Plantillas.EscaparHtml(e.Archivo)).Append(':').Append(e.Linea).Append("</code><br>")
              .Append(Plantillas.EscaparHtml(e.Mensaje));
            if (!string.IsNullOrEmpty(e.Traza)) sb.Append("<pre>").Append(Plantillas.EscaparHtml(e.Traza)).Append("</pre>");
            sb.Append("</div>");
        }
        sb.Append("</body></html>");
        var p = new RespuestaHttp { Estado = r.Estado, TipoContenido = "text/html", Cuerpo = sb.ToString(), Errores = r.Errores, SqlEjecutado = r.SqlEjecutado, Duracion = r.Duracion };
        p.Cabeceras["Content-Type"] = "text/html";
        return p;
    }

    private static readonly Dictionary<int, string> Frases = new()
    {
        [200] = "OK", [201] = "Created", [202] = "Accepted", [204] = "No Content", [301] = "Moved Permanently", [302] = "Found",
        [303] = "See Other", [304] = "Not Modified", [307] = "Temporary Redirect", [308] = "Permanent Redirect", [400] = "Bad Request",
        [401] = "Unauthorized", [403] = "Forbidden", [404] = "Not Found", [405] = "Method Not Allowed", [409] = "Conflict",
        [411] = "Length Required", [413] = "Content Too Large", [421] = "Misdirected Request", [422] = "Unprocessable Content",
        [429] = "Too Many Requests", [431] = "Request Header Fields Too Large", [500] = "Internal Server Error",
        [501] = "Not Implemented", [502] = "Bad Gateway", [503] = "Service Unavailable", [505] = "HTTP Version Not Supported",
    };

    /// <summary>Texto completo de la cabecera de una respuesta (línea de estado + cabeceras + línea en blanco).</summary>
    internal static string Cabecera(RespuestaHttp r, int largo, bool seguir)
    {
        var sb = new StringBuilder();
        var estado = r.Estado is >= 100 and <= 999 ? r.Estado : 500;
        sb.Append("HTTP/1.1 ").Append(estado).Append(' ').Append(Frases.GetValueOrDefault(estado, "Estado")).Append("\r\n");
        var tipo = string.IsNullOrWhiteSpace(r.TipoContenido) ? "text/plain" : r.TipoContenido;
        if (Estaticos.EsTexto(tipo.Split(';')[0].Trim()) && !tipo.Contains("charset", StringComparison.OrdinalIgnoreCase)) tipo += "; charset=utf-8";
        sb.Append("Content-Type: ").Append(Limpio(tipo)).Append("\r\n");
        sb.Append("Content-Length: ").Append(largo.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        sb.Append("Server: Forja (SQLQuest)\r\n");
        if (!r.Cabeceras.ContainsKey("Cache-Control")) sb.Append("Cache-Control: no-store\r\n");
        sb.Append(seguir ? "Connection: keep-alive\r\nKeep-Alive: timeout=5\r\n" : "Connection: close\r\n");
        foreach (var kv in r.Cabeceras)
        {
            if (kv.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase) || kv.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)
                || kv.Key.Equals("Connection", StringComparison.OrdinalIgnoreCase) || kv.Key.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase)
                || kv.Key.Equals("Keep-Alive", StringComparison.OrdinalIgnoreCase) || !NombreCabeceraValido(kv.Key)) continue;
            sb.Append(kv.Key).Append(": ").Append(Limpio(kv.Value)).Append("\r\n");
        }
        sb.Append("\r\n");
        return sb.ToString();
    }

    /// <summary>Sin saltos de línea: una cabecera nunca puede inyectar otra (respuesta partida).</summary>
    private static string Limpio(string v) => v.Replace("\r", " ").Replace("\n", " ");

    private static bool NombreCabeceraValido(string n) => n.Length > 0 && n.All(ch => ch > 32 && ch < 127 && ch != ':');

    private static async Task EscribirAsync(NetworkStream red, RespuestaHttp r, bool metodoHead, bool seguir, CancellationToken ct)
    {
        var cuerpo = r.Bytes();
        var cab = Encoding.UTF8.GetBytes(Cabecera(r, cuerpo.Length, seguir));
        await red.WriteAsync(cab, ct);
        if (!metodoHead && cuerpo.Length > 0) await red.WriteAsync(cuerpo, ct);
        await red.FlushAsync(ct);
    }
}

/// <summary>Una petición HTTP/1.1 tal como llegó por la red.</summary>
public sealed class PeticionCruda
{
    public string Metodo = "GET";
    public string Destino = "/";
    public string Version = "HTTP/1.1";
    public readonly Dictionary<string, string> Cabeceras = new(StringComparer.OrdinalIgnoreCase);
    public byte[] Cuerpo = Array.Empty<byte>();

    /// <summary>HTTP/1.1 deja la conexión abierta salvo «Connection: close»; HTTP/1.0 solo con «Connection: keep-alive».</summary>
    public bool KeepAlive
    {
        get
        {
            var c = Cabeceras.GetValueOrDefault("Connection", "").ToLowerInvariant();
            return Version == "HTTP/1.1" ? !c.Contains("close") : c.Contains("keep-alive");
        }
    }
}

internal sealed class ErrorPeticion : Exception
{
    public int Estado { get; }
    public ErrorPeticion(int estado, string mensaje) : base(mensaje) { Estado = estado; }
}

/// <summary>Lee peticiones HTTP/1.1 de un flujo (varias seguidas en una conexión keep-alive).</summary>
internal sealed class LectorHttp
{
    private const int MaxCabeceras = 32 * 1024;
    private const int MaxCuerpo = 1024 * 1024;
    private readonly Stream _s;
    private readonly byte[] _buf = new byte[8192];
    private int _ini, _fin;

    public LectorHttp(Stream s) { _s = s; }

    private async Task<bool> LlenarAsync(CancellationToken ct)
    {
        if (_ini > 0 && _ini == _fin) _ini = _fin = 0;
        if (_fin == _buf.Length)
        {
            if (_ini == 0) return false;
            Buffer.BlockCopy(_buf, _ini, _buf, 0, _fin - _ini);
            _fin -= _ini; _ini = 0;
        }
        var n = await _s.ReadAsync(_buf.AsMemory(_fin), ct);
        if (n <= 0) return false;
        _fin += n;
        return true;
    }

    private async Task<string?> LineaAsync(CancellationToken ct, int max)
    {
        var sb = new StringBuilder();
        while (true)
        {
            for (int i = _ini; i < _fin; i++)
            {
                if (_buf[i] != (byte)'\n') continue;
                sb.Append(Encoding.Latin1.GetString(_buf, _ini, i - _ini));
                _ini = i + 1;
                return sb.ToString().TrimEnd('\r');
            }
            sb.Append(Encoding.Latin1.GetString(_buf, _ini, _fin - _ini));
            _ini = _fin;
            if (sb.Length > max) throw new ErrorPeticion(431, "Cabeceras demasiado grandes.");
            if (!await LlenarAsync(ct)) return sb.Length == 0 ? null : throw new ErrorPeticion(400, "Petición incompleta.");
        }
    }

    /// <summary>La siguiente petición, o null si el cliente cerró la conexión.</summary>
    public async Task<PeticionCruda?> LeerAsync(CancellationToken ct)
    {
        string? linea;
        do { linea = await LineaAsync(ct, MaxCabeceras); if (linea == null) return null; } while (linea.Length == 0);
        var partes = linea.Split(' ');
        if (partes.Length != 3 || !partes[2].StartsWith("HTTP/1.", StringComparison.Ordinal))
            throw new ErrorPeticion(400, "Línea de petición no válida.");
        var p = new PeticionCruda { Metodo = partes[0].ToUpperInvariant(), Destino = partes[1], Version = partes[2] };
        if (p.Destino.Length == 0 || (p.Destino[0] != '/' && !p.Destino.StartsWith("http", StringComparison.OrdinalIgnoreCase)))
            throw new ErrorPeticion(400, "Ruta no válida.");
        int total = linea.Length;
        while (true)
        {
            var h = await LineaAsync(ct, MaxCabeceras) ?? throw new ErrorPeticion(400, "Petición incompleta.");
            if (h.Length == 0) break;
            total += h.Length;
            if (total > MaxCabeceras) throw new ErrorPeticion(431, "Cabeceras demasiado grandes.");
            var dp = h.IndexOf(':');
            if (dp <= 0) throw new ErrorPeticion(400, "Cabecera no válida.");
            var nombre = h[..dp].Trim();
            var valor = h[(dp + 1)..].Trim();
            p.Cabeceras[nombre] = p.Cabeceras.TryGetValue(nombre, out var previo) ? previo + ", " + valor : valor;
        }
        if (p.Cabeceras.TryGetValue("Transfer-Encoding", out var te) && !te.Equals("identity", StringComparison.OrdinalIgnoreCase))
            throw new ErrorPeticion(411, "Envía el cuerpo con Content-Length (sin chunked).");
        if (p.Cabeceras.TryGetValue("Content-Length", out var cl))
        {
            if (!int.TryParse(cl, NumberStyles.None, CultureInfo.InvariantCulture, out var largo)) throw new ErrorPeticion(400, "Content-Length no válido.");
            if (largo > MaxCuerpo) throw new ErrorPeticion(413, "El cuerpo supera 1 MB.");
            var cuerpo = new byte[largo];
            int leidos = 0;
            while (leidos < largo)
            {
                if (_ini == _fin && !await LlenarAsync(ct)) throw new ErrorPeticion(400, "Cuerpo incompleto.");
                var n = Math.Min(largo - leidos, _fin - _ini);
                Buffer.BlockCopy(_buf, _ini, cuerpo, leidos, n);
                _ini += n; leidos += n;
            }
            p.Cuerpo = cuerpo;
        }
        return p;
    }
}
