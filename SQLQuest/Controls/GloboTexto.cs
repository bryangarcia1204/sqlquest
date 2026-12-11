// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace SQLQuest.Controls;

/// <summary>
/// Globo pequeño que sale de un botón (Pista, Solución) con un texto seleccionable, «📋 Copiar» y, si se le da
/// <see cref="SustituirCommand"/>, «⇄ Usar en mi código» (pide confirmar con un segundo clic: borra lo escrito).
/// Va dentro de un <c>Popup</c> anclado al botón.
/// </summary>
public sealed class GloboTexto : Border
{
    public static readonly StyledProperty<string?> TituloProperty = AvaloniaProperty.Register<GloboTexto, string?>(nameof(Titulo));
    public static readonly StyledProperty<string?> TextoProperty = AvaloniaProperty.Register<GloboTexto, string?>(nameof(Texto));
    public static readonly StyledProperty<ICommand?> SustituirCommandProperty = AvaloniaProperty.Register<GloboTexto, ICommand?>(nameof(SustituirCommand));
    public static readonly StyledProperty<ICommand?> CerrarCommandProperty = AvaloniaProperty.Register<GloboTexto, ICommand?>(nameof(CerrarCommand));

    public string? Titulo { get => GetValue(TituloProperty); set => SetValue(TituloProperty, value); }
    public string? Texto { get => GetValue(TextoProperty); set => SetValue(TextoProperty, value); }
    public ICommand? SustituirCommand { get => GetValue(SustituirCommandProperty); set => SetValue(SustituirCommandProperty, value); }
    public ICommand? CerrarCommand { get => GetValue(CerrarCommandProperty); set => SetValue(CerrarCommandProperty, value); }

    private const string TextoSustituir = "⇄ Usar en mi código";
    private const string TextoConfirmar = "⚠ ¿Seguro? Se borra lo tuyo: pulsa otra vez";

    private readonly TextBlock _titulo;
    private readonly SelectableTextBlock _texto;
    private readonly Button _copiar;
    private readonly Button _sustituir;
    private bool _confirmando;

    public GloboTexto()
    {
        Background = Pincel("#0F172A");
        BorderBrush = Pincel("#FBBF24");
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(8);
        Padding = new Thickness(10, 8);
        Margin = new Thickness(0, 4, 0, 0);
        MaxWidth = 560;
        MinWidth = 280;
        BoxShadow = BoxShadows.Parse("0 6 18 0 #A0000000");

        _titulo = new TextBlock { FontWeight = FontWeight.Bold, FontSize = 12.5, Foreground = Pincel("#FDE68A"), VerticalAlignment = VerticalAlignment.Center };
        var cerrar = new Button { Content = "✕", Padding = new Thickness(6, 1), Background = Brushes.Transparent, Foreground = Pincel("#94A3B8") };
        cerrar.Click += (_, _) => { if (CerrarCommand?.CanExecute(null) == true) CerrarCommand.Execute(null); };
        var cabecera = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(cerrar, Dock.Right);
        cabecera.Children.Add(cerrar);
        cabecera.Children.Add(_titulo);

        _texto = new SelectableTextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12.5,
            Foreground = Pincel("#E2E8F0"),
            SelectionBrush = Pincel("#3B5BDB"),
        };
        if (Application.Current?.TryGetResource("IdeMono", null, out var fuente) == true && fuente is FontFamily ff) _texto.FontFamily = ff;
        var desplazador = new ScrollViewer
        {
            Content = new Border { Child = _texto, Background = Pincel("#070C16"), CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 6) },
            MaxHeight = 340,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };

        _copiar = Boton("📋 Copiar");
        _copiar.Click += async (_, _) =>
        {
            var portapapeles = TopLevel.GetTopLevel(this)?.Clipboard;
            if (portapapeles is null) return;
            // manejador async void: una excepción aquí cerraba el juego (en Linux sin gestor de portapapeles,
            // o con otro programa reteniéndolo en Windows)
            try { await portapapeles.SetTextAsync(Texto ?? ""); }
            catch (System.Exception ex)
            {
                Program.RegistrarError("portapapeles", ex);
                _copiar.Content = "✖ No se pudo copiar";
                DispatcherTimer.RunOnce(() => _copiar.Content = "📋 Copiar", System.TimeSpan.FromSeconds(2.5));
                return;
            }
            _copiar.Content = "✔ Copiado";
            DispatcherTimer.RunOnce(() => _copiar.Content = "📋 Copiar", System.TimeSpan.FromSeconds(1.5));
        };
        _sustituir = Boton(TextoSustituir);
        _sustituir.Click += (_, _) =>
        {
            if (!_confirmando)
            {
                _confirmando = true;
                _sustituir.Content = TextoConfirmar;
                _sustituir.Foreground = Pincel("#FCA5A5");
                return;
            }
            ReiniciarConfirmacion();
            if (SustituirCommand?.CanExecute(null) == true) SustituirCommand.Execute(null);
        };
        var botones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 8, 0, 0) };
        botones.Children.Add(_copiar);
        botones.Children.Add(_sustituir);

        var raiz = new DockPanel();
        DockPanel.SetDock(cabecera, Dock.Top);
        DockPanel.SetDock(botones, Dock.Bottom);
        raiz.Children.Add(cabecera);
        raiz.Children.Add(botones);
        raiz.Children.Add(desplazador);
        Child = raiz;
        Actualizar();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TituloProperty || change.Property == TextoProperty || change.Property == SustituirCommandProperty)
            Actualizar();
    }

    // cada vez que el globo se vuelve a abrir empieza sin la confirmación pendiente
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ReiniciarConfirmacion();
    }

    private void Actualizar()
    {
        if (_titulo is null) return;   // aún en el constructor de la base
        _titulo.Text = Titulo ?? "";
        _texto.Text = Texto ?? "";
        _sustituir.IsVisible = SustituirCommand is not null;
        ReiniciarConfirmacion();
    }

    private void ReiniciarConfirmacion()
    {
        _confirmando = false;
        _sustituir.Content = TextoSustituir;
        _sustituir.Foreground = Pincel("#FDBA74");
    }

    private static Button Boton(string texto) => new()
    {
        Content = texto,
        Padding = new Thickness(8, 3),
        FontSize = 12,
        Background = Pincel("#1E293B"),
        Foreground = Pincel("#E2E8F0"),
    };

    private static SolidColorBrush Pincel(string color) => new(Color.Parse(color));
}
