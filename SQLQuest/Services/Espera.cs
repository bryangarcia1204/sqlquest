// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace SQLQuest.Services;

/// <summary>
/// Esperas globales del juego: mientras se prepara una base, responde un servidor o arranca un contenedor,
/// la ventana se atenúa y aparece la pantalla de carga (la de siempre, en pequeño) hasta que llega la respuesta.
/// Admite esperas anidadas o simultáneas (contador). Las esperas muy cortas no llegan a mostrarse (sin parpadeos).
/// </summary>
public static class Espera
{
    private const int RetardoMs = 180;
    private static int _activas;
    private static long _generacion;

    /// <summary>Texto de lo que se está esperando ("" = nada).</summary>
    public static string Texto { get; private set; } = "";

    /// <summary>true mientras la capa de carga está visible.</summary>
    public static bool Visible { get; private set; }

    /// <summary>Momento en que empezó la espera visible (para el contador de segundos).</summary>
    public static DateTime Desde { get; private set; }

    /// <summary>Se dispara (en el hilo de la interfaz) cuando cambia el texto o la visibilidad.</summary>
    public static event Action? Cambio;

    /// <summary>Empieza una espera; se muestra si dura más de unos milisegundos. Dispose() la termina.</summary>
    public static IDisposable Iniciar(string texto, bool inmediata = false)
    {
        EnUi(() =>
        {
            _activas++;
            Texto = texto;
            var gen = ++_generacion;
            if (inmediata) Mostrar();
            else DispatcherTimer.RunOnce(() => { if (_activas > 0 && gen <= _generacion && !Visible) Mostrar(); }, TimeSpan.FromMilliseconds(RetardoMs));
            Cambio?.Invoke();
        });
        return new Fin();
    }

    /// <summary>Ejecuta trabajo bloqueante en segundo plano con la pantalla de carga encima.</summary>
    public static async Task<T> EnSegundoPlano<T>(string texto, Func<T> trabajo)
    {
        using var _ = Iniciar(texto);
        return await Task.Run(trabajo);
    }

    public static async Task EnSegundoPlano(string texto, Action trabajo)
    {
        using var _ = Iniciar(texto);
        await Task.Run(trabajo);
    }

    /// <summary>Espera una tarea asíncrona (servidor, consola…) con la pantalla de carga encima.</summary>
    public static async Task<T> Durante<T>(string texto, Func<Task<T>> tarea)
    {
        using var _ = Iniciar(texto);
        return await Task.Run(tarea);
    }

    /// <summary>
    /// Para trabajo que tiene que hacerse en el hilo de la interfaz (crear una pantalla con su base):
    /// primero se pinta la pantalla de carga y después se ejecuta el trabajo.
    /// </summary>
    public static async Task EnInterfaz(string texto, Action trabajo)
    {
        using var _ = Iniciar(texto, inmediata: true);
        // dejar que la capa se pinte antes de bloquear el hilo
        await Task.Delay(40);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
        trabajo();
    }

    private static void Mostrar()
    {
        Visible = true;
        Desde = DateTime.Now;
        Cambio?.Invoke();
    }

    private static void Terminar()
    {
        _activas = Math.Max(0, _activas - 1);
        if (_activas > 0) return;
        Visible = false;
        Texto = "";
        Cambio?.Invoke();
    }

    private static void EnUi(Action a)
    {
        if (Dispatcher.UIThread.CheckAccess()) a();
        else Dispatcher.UIThread.Post(a);
    }

    private sealed class Fin : IDisposable
    {
        private bool _hecho;
        public void Dispose()
        {
            if (_hecho) return;
            _hecho = true;
            EnUi(Terminar);
        }
    }
}
