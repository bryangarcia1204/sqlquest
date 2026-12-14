// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia.Controls;

namespace SQLQuest.Services.Navegador;

/// <summary>
/// Lo que la vista necesita del navegador del IDE. No expone tipos de Chromium: la vista, las pruebas y el conductor
/// headless compilan y cargan sin él, y solo al abrir el panel se carga CefGlue (ver <see cref="NavegadorWeb.Crear"/>).
/// Los eventos llegan ya en el hilo de la interfaz.
/// </summary>
public interface INavegador : IDisposable
{
    Control Vista { get; }
    string Direccion { get; }
    void Ir(string url);
    void Recargar();
    void Atras();
    void Adelante();
    /// <summary>Abre las herramientas de desarrollo de Chromium (consola, elementos, red) en una ventana aparte.</summary>
    void HerramientasDesarrollo();
    event Action<string>? DireccionCambiada;
    event Action<string>? TituloCambiado;
    /// <summary>(cargando, puede ir atrás, puede ir adelante)</summary>
    event Action<bool, bool, bool>? EstadoCambiado;
    /// <summary>console.log / errores de JavaScript de la página: (nivel: log|aviso|error, texto).</summary>
    event Action<string, string>? MensajeConsola;
    event Action<string>? ErrorCarga;
    /// <summary>Navegación o recurso fuera de 127.0.0.1 que el navegador del juego no carga.</summary>
    event Action<string>? Bloqueada;
}

/// <summary>
/// Navegador con JavaScript dentro del IDE: Chromium (CEF 156) incluido en la carpeta <c>navegador/</c> del juego,
/// a través de CefGlue (MIT). Se arranca la primera vez que se abre el panel; si no está o no arranca (paquete sin la
/// carpeta, librería del sistema que falta…) la vista usa el navegador del sistema.
/// Solo navega por el servidor local de la misión: cualquier otra dirección (y los recursos de CDN externos) se
/// bloquea, porque el juego no debe salir a Internet desde las páginas del jugador.
/// </summary>
public static class NavegadorWeb
{
    public static string Carpeta => Path.Combine(AppContext.BaseDirectory, "navegador");
    private static string Libreria => OperatingSystem.IsWindows() ? "libcef.dll" : "libcef.so";

    /// <summary>El paquete trae Chromium (navegador/libcef.*).</summary>
    public static bool Incluido => File.Exists(Path.Combine(Carpeta, Libreria));

    /// <summary>Motivo por el que Chromium no arrancó (no se reintenta en esta sesión: CEF solo se inicializa una vez).</summary>
    public static string? ErrorArranque { get; private set; }

    /// <summary>Chromium está cargado en este proceso.</summary>
    public static bool Arrancado { get; private set; }

    /// <summary>Procesos auxiliares de Chromium (render, GPU, red): este mismo ejecutable con --type=….</summary>
    public static bool EsSubproceso(string[] args) => args.Any(a => a.StartsWith("--type=", StringComparison.Ordinal));

    /// <summary>
    /// Atiende un proceso auxiliar de Chromium y termina. El directorio actual pasa a navegador/ para que CefGlue
    /// encuentre libcef a la primera (si no, recorre toda la carpeta del juego en cada proceso que abre Chromium).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void EjecutarSubproceso(string[] args)
    {
        try { if (Directory.Exists(Carpeta)) Environment.CurrentDirectory = Carpeta; } catch { /* sigue buscando solo */ }
        Xilium.CefGlue.BrowserProcess.CefSubProcess.Run(args, true);
    }

    /// <summary>¿Es una dirección del servidor local del juego? (http://127.0.0.1, localhost o [::1]; y about:blank, data:)</summary>
    public static bool EsLocal(string url)
    {
        if (string.IsNullOrEmpty(url)) return true;
        if (url.StartsWith("about:", StringComparison.OrdinalIgnoreCase) || url.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("devtools:", StringComparison.OrdinalIgnoreCase) || url.StartsWith("blob:http://127.0.0.1", StringComparison.OrdinalIgnoreCase)
            // avisos de licencias de Chromium (están dentro de sus recursos, sin red)
            || url.Equals("chrome://credits", StringComparison.OrdinalIgnoreCase) || url.Equals("chrome://credits/", StringComparison.OrdinalIgnoreCase))
            return true;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return false;
        if (u.Scheme is not ("http" or "ws")) return false;
        return u.Host is "127.0.0.1" or "localhost" or "[::1]" or "::1";
    }

    /// <summary>
    /// Crea un navegador (arrancando Chromium la primera vez). Null con <paramref name="error"/> si no hay Chromium o
    /// no arranca: entonces la vista ofrece el navegador del sistema.
    /// </summary>
    public static INavegador? Crear(out string? error)
    {
        error = null;
        if (ErrorArranque is not null) { error = ErrorArranque; return null; }
        if (!Incluido)
        {
            error = "Esta copia del juego no trae el navegador integrado (falta la carpeta navegador/).";
            return null;
        }
        // en Linux el control de CefGlue habla con X11 directamente (también en Wayland, vía XWayland): sin pantalla
        // X11 el proceso entero se caería, así que ni se intenta
        if (OperatingSystem.IsLinux() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
        {
            error = "El navegador integrado necesita una pantalla X11 (o XWayland) y esta sesión no tiene DISPLAY.";
            return null;
        }
        try
        {
            var n = CrearCef();
            Arrancado = true;
            return n;
        }
        catch (Exception ex)
        {
            Program.RegistrarError("navegador integrado", ex);
            var detalle = ex is DllNotFoundException or BadImageFormatException
                ? "falta una librería del sistema que Chromium necesita (" + PrimeraLinea(ex.Message) + ")"
                : PrimeraLinea(ex.Message);
            ErrorArranque = "El navegador integrado no pudo arrancar: " + detalle;
            error = ErrorArranque;
            return null;
        }
    }

    private static string PrimeraLinea(string s)
    {
        var l = (s ?? "").Split('\n')[0].Trim();
        return l.Length > 220 ? l[..220] + "…" : l;
    }

    private static bool _inicializado;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static INavegador CrearCef()
    {
        if (!_inicializado)
        {
            // datos de Chromium en una carpeta fija del jugador que se reutiliza (nada de carpetas por sesión);
            // la caché va en memoria (CachePath vacío) y no se guardan cookies entre sesiones
            var datos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest", "navegador");
            Directory.CreateDirectory(datos);
            var ajustes = new Xilium.CefGlue.CefSettings
            {
                RootCachePath = datos,
                PersistSessionCookies = false,
                WindowlessRenderingEnabled = true, // se pinta dentro de Avalonia: los diálogos del juego quedan por encima
                // fondo blanco opaco, como un navegador: sin él, una página sin fondo se veía negra (transparente sobre el panel)
                BackgroundColor = new Xilium.CefGlue.CefColor(255, 255, 255, 255),
                // .NET usa sus propias señales (SIGSEGV = NullReferenceException): Chromium no debe instalar las suyas
                DisableSignalHandlers = true,
                // SQLQUEST_CEF_LOG=/ruta/archivo.log: registro detallado de Chromium para diagnosticar un fallo al arrancar
                LogSeverity = string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SQLQUEST_CEF_LOG"))
                    ? Xilium.CefGlue.CefLogSeverity.Disable : Xilium.CefGlue.CefLogSeverity.Info,
                LogFile = Environment.GetEnvironmentVariable("SQLQUEST_CEF_LOG") ?? "",
                Locale = "es",
                AcceptLanguageList = "es-ES,es",
                ResourcesDirPath = Carpeta,
                LocalesDirPath = Path.Combine(Carpeta, "locales"),
            };
            // libcef por su ruta completa: así no depende de que CefGlue la encuentre recorriendo la carpeta del juego
            System.Runtime.InteropServices.NativeLibrary.Load(Path.Combine(Carpeta, Libreria));
            // sin tráfico de fondo de Chromium (actualizaciones, sincronización, informes): solo 127.0.0.1
            var opciones = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("disable-background-networking", ""),
                new KeyValuePair<string, string>("disable-component-update", ""),
                new KeyValuePair<string, string>("disable-sync", ""),
                new KeyValuePair<string, string>("disable-domain-reliability", ""),
                new KeyValuePair<string, string>("no-pings", ""),
                new KeyValuePair<string, string>("no-first-run", ""),
                new KeyValuePair<string, string>("disable-extensions", ""),
            };
            Xilium.CefGlue.Common.CefRuntimeLoader.Initialize(ajustes, opciones.ToArray());
            _inicializado = true;
        }
        return new NavegadorCef();
    }
}
