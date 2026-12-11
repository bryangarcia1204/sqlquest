// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SQLQuest.ViewModels;
using SQLQuest.Views;

namespace SQLQuest;

public class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { } yaAbierto && !SQLQuest.Services.InstanciaUnica.Propia)
        {
            // otra ventana del juego ya está abierta con este perfil: solo se avisa (ni servidores ni perfil)
            yaAbierto.MainWindow = SQLQuest.Services.InstanciaUnica.VentanaAviso();
            base.OnFrameworkInitializationCompleted();
            return;
        }
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // El DataContext se asigna solo aquí (no en XAML) para evitar
            // construir el ViewModel dos veces con el ViewLocator.
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel(),
            };
            SQLQuest.Services.LanzadorEscritorio.Ajustar();
            SQLQuest.Services.Dialogos.Implementacion = async (que, texto) =>
            {
                if (desktop.MainWindow?.Clipboard is not { } portapapeles) return;
                var vm = desktop.MainWindow.DataContext as MainWindowViewModel;
                // es async void (Action): sin este try, un fallo del portapapeles cerraba el juego
                try { await portapapeles.SetTextAsync(texto); }
                catch (System.Exception ex)
                {
                    Program.RegistrarError("portapapeles", ex);
                    vm?.Notificar("⚠ No se pudo copiar al portapapeles: " + ex.Message, 4);
                    return;
                }
                vm?.Notificar($"📋 Copiado {que} ({texto.Split('\n').Length} líneas): pégalo con Ctrl+V.", 3, sonar: false);
            };
            // los servidores incluidos (PostgreSQL/MySQL portables) se paran al cerrar el juego
            desktop.Exit += (_, _) => SQLQuest.Services.Audio.Sonido.Cerrar();
            desktop.Exit += (_, _) => SQLQuest.Services.Sandbox.ServidoresIncluidos.DetenerTodosAlSalir();
            System.AppDomain.CurrentDomain.ProcessExit += (_, _) => SQLQuest.Services.Sandbox.ServidoresIncluidos.DetenerTodosAlSalir();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
