// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace SQLQuest.Services;

/// <summary>
/// Impide abrir el juego dos veces con el mismo usuario del sistema. Dos ventanas compartían perfil.json y los
/// servidores incluidos: al cerrar una se paraban los servidores de la otra (que seguía jugando contra un servidor
/// muerto) y el último en guardar pisaba el progreso de la otra.
///
/// El bloqueo es un archivo abierto en exclusiva en la carpeta del jugador. Lo libera el sistema operativo al
/// terminar el proceso, también si se cuelga o se mata, así que nunca queda «bloqueado para siempre».
/// </summary>
public static class InstanciaUnica
{
    /// <summary>Esta ventana tiene el bloqueo (es el juego de verdad y no solo el aviso).</summary>
    public static bool Propia { get; private set; } = true;

    private static string Ruta =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest", "juego.bloqueo");

    /// <summary>
    /// Toma el bloqueo; null si otra ventana del juego ya lo tiene. Si no se puede ni crear el archivo (carpeta de
    /// solo lectura…) se deja jugar: es una protección, no un requisito.
    /// </summary>
    public static IDisposable? Adquirir()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Ruta)!);
            // FileShare.None: en Windows es un bloqueo del archivo y en Linux/macOS .NET usa flock(LOCK_EX)
            var f = new FileStream(Ruta, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            try
            {
                f.SetLength(0);
                var pid = System.Text.Encoding.UTF8.GetBytes(Environment.ProcessId.ToString());
                f.Write(pid);
                f.Flush();
            }
            catch (IOException) { /* el PID es solo informativo */ }
            Propia = true;
            return f;
        }
        catch (IOException)
        {
            Propia = false;
            return null;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or NotSupportedException)
        {
            Propia = true;
            return null;
        }
    }

    /// <summary>Ventana pequeña que explica que el juego ya está abierto.</summary>
    public static Window VentanaAviso()
    {
        var ventana = new Window
        {
            Title = "SQLQuest ya está abierto",
            Width = 440, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = new SolidColorBrush(Color.Parse("#0B1220")),
        };
        var aceptar = new Button
        {
            Content = "Entendido", HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(18, 6),
        };
        aceptar.Click += (_, _) => ventana.Close();
        ventana.Content = new StackPanel
        {
            Margin = new Thickness(22), Spacing = 12,
            Children =
            {
                new TextBlock
                {
                    Text = "🏦 SQLQuest ya está abierto", FontSize = 18, FontWeight = FontWeight.Bold,
                    Foreground = new SolidColorBrush(Color.Parse("#E2E8F0")),
                },
                new TextBlock
                {
                    Text = "Ya tienes otra ventana del juego abierta (búscala en la barra de tareas). " +
                           "Dos a la vez compartirían tu perfil y tus servidores de bases de datos: al cerrar una " +
                           "se apagarían los de la otra y podrías perder progreso.",
                    TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#94A3B8")),
                },
                aceptar,
            },
        };
        return ventana;
    }
}
