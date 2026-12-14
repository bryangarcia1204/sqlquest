// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Threading;
using Xilium.CefGlue;
using Xilium.CefGlue.Avalonia;
using Xilium.CefGlue.Common.Events;
using Xilium.CefGlue.Common.Handlers;

namespace SQLQuest.Services.Navegador;

/// <summary>
/// El navegador del IDE sobre CefGlue. Es el único archivo con tipos de Chromium: solo se carga desde
/// <see cref="NavegadorWeb.Crear"/>, al abrir el panel. Los eventos de Chromium llegan en sus hilos y se pasan al de
/// la interfaz.
/// </summary>
internal sealed class NavegadorCef : INavegador
{
    private readonly AvaloniaCefBrowser _b;
    private bool _cerrado;

    public NavegadorCef()
    {
        _b = new AvaloniaCefBrowser
        {
            RequestHandler = new SoloLocal(this),
            LifeSpanHandler = new SinVentanas(this),
        };
        _b.AddressChanged += (_, a) => Ui(() => { Direccion = a; DireccionCambiada?.Invoke(a); });
        _b.TitleChanged += (_, t) => Ui(() => TituloCambiado?.Invoke(t ?? ""));
        _b.LoadingStateChange += (_, e) => Ui(() => EstadoCambiado?.Invoke(e.IsLoading, e.CanGoBack, e.CanGoForward));
        _b.ConsoleMessage += (_, e) =>
        {
            e.OutputToConsole = false;
            var nivel = e.Level switch
            {
                CefLogSeverity.Error or CefLogSeverity.Fatal => "error",
                CefLogSeverity.Warning => "aviso",
                _ => "log"
            };
            var donde = string.IsNullOrEmpty(e.Source) ? "" : $"  ({Fuente(e.Source)}:{e.Line})";
            Ui(() => MensajeConsola?.Invoke(nivel, e.Message + donde));
        };
        _b.LoadError += (_, e) =>
        {
            // Aborted = la propia navegación cancelada (bloqueo de una dirección externa o recarga rápida)
            if (e.ErrorCode == CefErrorCode.Aborted || e.Frame is { IsMain: false }) return;
            Ui(() => ErrorCarga?.Invoke($"{e.ErrorText} ({e.ErrorCode}) al abrir {e.FailedUrl}"));
        };
    }

    public Control Vista => _b;
    public string Direccion { get; private set; } = "";

    public event Action<string>? DireccionCambiada;
    public event Action<string>? TituloCambiado;
    public event Action<bool, bool, bool>? EstadoCambiado;
    public event Action<string, string>? MensajeConsola;
    public event Action<string>? ErrorCarga;
    public event Action<string>? Bloqueada;

    public void Ir(string url)
    {
        if (_cerrado) return;
        if (!NavegadorWeb.EsLocal(url)) { Bloqueada?.Invoke(url); return; }
        Direccion = url;
        _b.Address = url;
    }

    public void Recargar() { if (!_cerrado) _b.Reload(true); }
    public void Atras() { if (!_cerrado && _b.CanGoBack) _b.GoBack(); }
    public void Adelante() { if (!_cerrado && _b.CanGoForward) _b.GoForward(); }
    public void HerramientasDesarrollo() { if (!_cerrado) _b.ShowDeveloperTools(); }

    public void Dispose()
    {
        if (_cerrado) return;
        _cerrado = true;
        try { _b.Dispose(); } catch { /* Chromium ya cerrado */ }
    }

    /// <summary>Solo el nombre del archivo (http://127.0.0.1:41234/js/app.js → app.js).</summary>
    private static string Fuente(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) ? (u.AbsolutePath == "/" ? "/" : Path.GetFileName(u.AbsolutePath)) : url;

    private void Ui(Action a)
    {
        if (_cerrado) return;
        Dispatcher.UIThread.Post(() => { if (!_cerrado) a(); });
    }

    private string _ultimoBloqueo = "";
    private DateTime _horaBloqueo;

    /// <summary>Un aviso por recurso bloqueado (Chromium consulta a veces dos veces el mismo).</summary>
    private void Avisar(string url) => Ui(() =>
    {
        if (url == _ultimoBloqueo && DateTime.UtcNow - _horaBloqueo < TimeSpan.FromSeconds(3)) return;
        _ultimoBloqueo = url;
        _horaBloqueo = DateTime.UtcNow;
        Bloqueada?.Invoke(url);
    });

    /// <summary>
    /// Navegaciones y recursos solo de 127.0.0.1: una página del jugador con un enlace o un &lt;script src&gt; de
    /// Internet no hace salir al juego a la red (y la lección: los recursos van en publico/).
    /// </summary>
    private sealed class SoloLocal(NavegadorCef dueno) : RequestHandler
    {
        private readonly FiltroRecursos _recursos = new(dueno);

        protected override bool OnBeforeBrowse(CefBrowser browser, CefFrame frame, CefRequest request, bool userGesture, bool isRedirect)
        {
            if (NavegadorWeb.EsLocal(request.Url)) return false;
            dueno.Avisar(request.Url);
            return true; // cancelada
        }

        protected override CefResourceRequestHandler GetResourceRequestHandler(CefBrowser browser, CefFrame frame, CefRequest request,
            bool isNavigation, bool isDownload, string requestInitiator, ref bool disableDefaultHandling) => _recursos;
    }

    private sealed class FiltroRecursos(NavegadorCef dueno) : CefResourceRequestHandler
    {
        protected override CefCookieAccessFilter? GetCookieAccessFilter(CefBrowser browser, CefFrame frame, CefRequest request) => null;

        protected override CefReturnValue OnBeforeResourceLoad(CefBrowser browser, CefFrame frame, CefRequest request, CefCallback callback)
        {
            if (NavegadorWeb.EsLocal(request.Url)) return CefReturnValue.Continue;
            dueno.Avisar(request.Url);
            return CefReturnValue.Cancel;
        }
    }

    /// <summary>target="_blank" y window.open: nada de ventanas nuevas; si es local se abre en el mismo panel.</summary>
    private sealed class SinVentanas(NavegadorCef dueno) : LifeSpanHandler
    {
        protected override bool OnBeforePopup(CefBrowser browser, CefFrame frame, int popupId, string targetUrl, string targetFrameName,
            CefWindowOpenDisposition targetDisposition, bool userGesture, CefPopupFeatures popupFeatures, CefWindowInfo windowInfo,
            ref CefClient client, CefBrowserSettings settings, ref CefDictionaryValue extraInfo, ref bool noJavascriptAccess)
        {
            var url = targetUrl;
            if (NavegadorWeb.EsLocal(url)) dueno.Ui(() => dueno.Ir(url));
            else dueno.Avisar(url);
            return true;
        }
    }
}
