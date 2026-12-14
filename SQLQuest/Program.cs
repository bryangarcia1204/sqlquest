// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using Avalonia;

namespace SQLQuest;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Chromium (el navegador del IDE) relanza este mismo ejecutable con --type=… para sus procesos de render,
        // GPU, red…: esos procesos solo hacen de Chromium y terminan aquí, sin bloqueo de instancia ni ventana.
        if (Services.Navegador.NavegadorWeb.EsSubproceso(args))
        {
            Services.Navegador.NavegadorWeb.EjecutarSubproceso(args);
            return;
        }
        // si cierran el juego con una señal (terminal cerrada, Ctrl+C, apagado), se paran también
        // los servidores incluidos para no dejar PostgreSQL/MySQL corriendo en segundo plano
        var señales = new System.Collections.Generic.List<System.Runtime.InteropServices.PosixSignalRegistration>();
        foreach (var s in new[] { System.Runtime.InteropServices.PosixSignal.SIGTERM, System.Runtime.InteropServices.PosixSignal.SIGINT, System.Runtime.InteropServices.PosixSignal.SIGHUP })
        {
            try { señales.Add(System.Runtime.InteropServices.PosixSignalRegistration.Create(s, _ => Services.Sandbox.ServidoresIncluidos.DetenerTodosAlSalir())); }
            catch { /* señal no disponible en este sistema */ }
        }
        AppDomain.CurrentDomain.UnhandledException += (_, e) => RegistrarError("no controlado", e.ExceptionObject as Exception);
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) => { RegistrarError("tarea", e.Exception); e.SetObserved(); };
        // Una sola ventana del juego por usuario: dos a la vez compartían perfil y servidores, y al cerrar una se
        // apagaban los servidores de la otra y el último en guardar pisaba el progreso del otro.
        using var instancia = Services.InstanciaUnica.Adquirir();
        RegistrarError(instancia is null ? "inicio rechazado: el juego ya está abierto" : "inicio", null);
        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            if (instancia is not null) RegistrarError("cierre normal", null);
        }
        catch (Exception ex) { RegistrarError("fatal", ex); throw; }
        finally
        {
            if (instancia is not null) Services.Sandbox.ServidoresIncluidos.DetenerTodosAlSalir();
            GC.KeepAlive(señales);
        }
    }

    /// <summary>Registro de arranques, cierres y errores en la carpeta del jugador (errores.log), para poder ayudar si algo falla.</summary>
    public static void RegistrarError(string tipo, Exception? ex)
    {
        try
        {
            var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest");
            System.IO.Directory.CreateDirectory(dir);
            var ruta = System.IO.Path.Combine(dir, "errores.log");
            if (System.IO.File.Exists(ruta) && new System.IO.FileInfo(ruta).Length > 1_000_000) System.IO.File.Delete(ruta);
            System.IO.File.AppendAllText(ruta, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {tipo}{(ex is null ? "" : ": " + ex)}{Environment.NewLine}");
        }
        catch { }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
