// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using SQLQuest.Services.Audio;
using SQLQuest.ViewModels;

namespace SQLQuest.Views;

public partial class MainWindow : Window
{
    /// <summary>Tamaño para el que están diseñadas las pantallas (incluye márgenes).</summary>
    private const double AnchoDiseno = 1400;
    private const double AltoDiseno = 860;
    private const double EscalaMin = 0.55;
    private const double EscalaMax = 1.6;

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => AplicarEscala();
        Opened += (_, _) => AjustarAPantalla();
        DataContextChanged += (_, _) => AplicarEscala();
        AddHandler(KeyDownEvent, Teclas, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        // clic sonoro en todos los botones del juego, sin tocar cada pantalla
        AddHandler(Button.ClickEvent, (_, _) => Sonido.Reproducir(Efecto.Click), Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        // la música se desvanece al minimizar y vuelve al restaurar
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty) Sonido.VentanaVisible(WindowState != WindowState.Minimized);
        };
    }

    /// <summary>En pantallas más pequeñas que el diseño, la ventana arranca maximizada.</summary>
    private void AjustarAPantalla()
    {
        var pantalla = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (pantalla is null) return;
        var area = pantalla.WorkingArea.Size.ToSize(pantalla.Scaling);
        if (area.Width < AnchoDiseno + 40 || area.Height < AltoDiseno + 60)
            WindowState = WindowState.Maximized;
        else
        {
            Width = Math.Min(AnchoDiseno + 40, area.Width - 40);
            Height = Math.Min(AltoDiseno + 40, area.Height - 60);
        }
        AplicarEscala();
    }

    private double ZoomJugador => (DataContext as MainWindowViewModel)?.Perfil.EscalaInterfaz is { } z and > 0 ? z : 1.0;

    /// <summary>Escala automática (para caber) × zoom del jugador.</summary>
    private void AplicarEscala()
    {
        var w = Bounds.Width > 0 ? Bounds.Width : Width;
        var h = Bounds.Height > 0 ? Bounds.Height : Height;
        if (w <= 0 || h <= 0) return;
        var ajuste = Math.Min(w / AnchoDiseno, h / AltoDiseno);
        // en pantallas grandes se amplía con moderación; en pequeñas se reduce lo necesario
        if (ajuste > 1) ajuste = 1 + (ajuste - 1) * 0.6;
        var escala = Math.Clamp(ajuste * ZoomJugador, EscalaMin, EscalaMax);
        Escalador.LayoutTransform = new ScaleTransform(escala, escala);
        // LayoutTransformControl coloca al hijo con su tamaño deseado: se fija para que ocupe toda la ventana
        Contenido.Width = Math.Max(0, w / escala - 20);
        Contenido.Height = Math.Max(0, h / escala - 20);
    }

    private void Teclas(object? sender, KeyEventArgs e)
    {
        if ((e.KeyModifiers & KeyModifiers.Control) == 0 || DataContext is not MainWindowViewModel vm) return;
        if (e.Key == Key.M)
        {
            var aviso = (e.KeyModifiers & KeyModifiers.Shift) != 0 ? vm.Audio.AlternarEfectos() : vm.Audio.AlternarMusica();
            vm.Notificar(aviso, 3, sonar: false);
            e.Handled = true;
            return;
        }
        var z = vm.Perfil.EscalaInterfaz is > 0 ? vm.Perfil.EscalaInterfaz : 1.0;
        switch (e.Key)
        {
            case Key.OemPlus or Key.Add: z += 0.1; break;
            case Key.OemMinus or Key.Subtract: z -= 0.1; break;
            case Key.D0 or Key.NumPad0: z = 1.0; break;
            default: return;
        }
        vm.Perfil.EscalaInterfaz = Math.Round(Math.Clamp(z, 0.6, 1.6), 2);
        vm.Perfil.Guardar();
        AplicarEscala();
        vm.Notificar($"🔍 Zoom de la interfaz: {vm.Perfil.EscalaInterfaz * 100:0}%  (Ctrl + / Ctrl − / Ctrl 0)", 3);
        e.Handled = true;
    }
}
