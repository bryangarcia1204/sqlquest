// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;

namespace SQLQuest.Controls.Editor;

/// <summary>
/// Editor de código estilo VS Code listo para enlazar: texto bidireccional, marca de agua,
/// linter en vivo (~~~), autocompletado fantasma (Tab) y colores por tipo, más una barra
/// inferior con el recuento de problemas.
/// </summary>
public sealed class EditorCodigo : UserControl
{
    public static readonly StyledProperty<string?> TextoProperty =
        AvaloniaProperty.Register<EditorCodigo, string?>(nameof(Texto), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string?> MarcaProperty =
        AvaloniaProperty.Register<EditorCodigo, string?>(nameof(Marca));

    public static readonly StyledProperty<IAsistenteCodigo?> AsistenteProperty =
        AvaloniaProperty.Register<EditorCodigo, IAsistenteCodigo?>(nameof(Asistente));

    /// <summary>Se ejecuta con Ctrl+Enter o F5 (el editor se come el Enter, así que lo atendemos aquí).</summary>
    public static readonly StyledProperty<System.Windows.Input.ICommand?> ComandoEjecutarProperty =
        AvaloniaProperty.Register<EditorCodigo, System.Windows.Input.ICommand?>(nameof(ComandoEjecutar));
    public System.Windows.Input.ICommand? ComandoEjecutar { get => GetValue(ComandoEjecutarProperty); set => SetValue(ComandoEjecutarProperty, value); }

    public string? Texto { get => GetValue(TextoProperty); set => SetValue(TextoProperty, value); }
    public string? Marca { get => GetValue(MarcaProperty); set => SetValue(MarcaProperty, value); }
    public IAsistenteCodigo? Asistente { get => GetValue(AsistenteProperty); set => SetValue(AsistenteProperty, value); }

    public TextEditor Editor { get; }
    public EditorInteligente? Inteligencia { get; private set; }

    private readonly TextBlock _marca;
    private readonly TextBlock _problemas;
    private bool _sincronizando;

    public EditorCodigo()
    {
        Editor = new TextEditor
        {
            ShowLineNumbers = true,
            FontFamily = new FontFamily("Cascadia Code,JetBrains Mono,DejaVu Sans Mono,Consolas,monospace"),
            FontSize = 14,
            Background = new SolidColorBrush(Color.Parse("#070C16")),
            Foreground = new SolidColorBrush(Color.Parse("#D4D4D4")),
            LineNumbersForeground = new SolidColorBrush(Color.Parse("#3B4A63")),
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Padding = new Thickness(4),
            WordWrap = false,
        };
        Editor.Options.ConvertTabsToSpaces = true;
        Editor.Options.IndentationSize = 4;
        Editor.Options.HighlightCurrentLine = true;
        Editor.TextArea.TextView.CurrentLineBackground = new SolidColorBrush(Color.Parse("#0E1628"));
        Editor.TextArea.TextView.CurrentLineBorder = new Pen(Brushes.Transparent);

        _marca = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.Parse("#3E4C63")),
            FontFamily = Editor.FontFamily, FontSize = 13, FontStyle = FontStyle.Italic,
            Margin = new Thickness(46, 6, 0, 0), IsHitTestVisible = false,
        };
        _problemas = new TextBlock
        {
            FontSize = 11, Margin = new Thickness(8, 2), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = new SolidColorBrush(Color.Parse("#64748B")),
        };
        var barra = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#0B1220")),
            BorderBrush = new SolidColorBrush(Color.Parse("#1F2A3D")), BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new DockPanel
            {
                Children =
                {
                    new TextBlock
                    {
                        Text = "Tab ↹ acepta · ratón sobre ~~~",
                        FontSize = 10.5, Foreground = new SolidColorBrush(Color.Parse("#475569")),
                        Margin = new Thickness(8, 2), [DockPanel.DockProperty] = Dock.Right, VerticalAlignment = VerticalAlignment.Center,
                    },
                    _problemas,
                }
            }
        };
        var rejilla = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        rejilla.Children.Add(Editor);
        rejilla.Children.Add(_marca);
        Grid.SetRow(barra, 1);
        rejilla.Children.Add(barra);
        Content = rejilla;

        Editor.TextChanged += (_, _) =>
        {
            ActualizarMarca();
            if (_sincronizando) return;
            _sincronizando = true;
            try { SetCurrentValue(TextoProperty, Editor.Text); }
            finally { _sincronizando = false; }
        };
        Editor.TextArea.AddHandler(KeyDownEvent, (_, e) =>
        {
            var ejecutar = e.Key == Avalonia.Input.Key.Enter && e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control) || e.Key == Avalonia.Input.Key.F5;
            if (!ejecutar || ComandoEjecutar is not { } c || !c.CanExecute(null)) return;
            c.Execute(null);
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        ActualizarProblemas();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextoProperty && !_sincronizando)
        {
            var nuevo = change.GetNewValue<string?>() ?? "";
            if (nuevo != Editor.Text)
            {
                _sincronizando = true;
                try
                {
                    var caret = Editor.CaretOffset;
                    Editor.Document.Text = nuevo;
                    Editor.CaretOffset = Math.Min(caret, nuevo.Length);
                }
                finally { _sincronizando = false; }
            }
            ActualizarMarca();
        }
        else if (change.Property == MarcaProperty) { _marca.Text = Marca; ActualizarMarca(); }
        else if (change.Property == AsistenteProperty && change.GetNewValue<IAsistenteCodigo?>() is { } a)
        {
            if (Inteligencia is null)
            {
                Inteligencia = EditorInteligente.Adjuntar(Editor, a);
                Inteligencia.DiagnosticosCambiados += ActualizarProblemas;
                ActualizarProblemas();
            }
            else Inteligencia.CambiarAsistente(a);
        }
    }

    /// <summary>Vuelve a analizar (cuando cambian las tablas o las claves).</summary>
    public void Refrescar() => Inteligencia?.Refrescar();

    /// <summary>Inserta texto en el cursor (fichas arrastradas o botón «Insertar»), con espacios a los lados si hacen falta.</summary>
    public void Insertar(string token)
    {
        var texto = Editor.Text ?? "";
        var pos = Math.Clamp(Editor.CaretOffset, 0, texto.Length);
        var trozo = token;
        if (pos > 0 && !char.IsWhiteSpace(texto[pos - 1]) && texto[pos - 1] is not '(' and not '.') trozo = " " + trozo;
        if (pos < texto.Length && !char.IsWhiteSpace(texto[pos]) && texto[pos] is not ')' and not ',' and not ';') trozo += " ";
        Editor.Document.Insert(pos, trozo);
        Editor.CaretOffset = pos + trozo.Length;
        Editor.TextArea.Focus();
    }

    private void ActualizarMarca() => _marca.IsVisible = string.IsNullOrEmpty(Editor.Text) && !string.IsNullOrEmpty(Marca);

    private void ActualizarProblemas()
    {
        var l = Inteligencia?.Diagnosticos ?? Array.Empty<Diagnostico>();
        var e = l.Count(d => d.Gravedad == Gravedad.Error);
        var a = l.Count(d => d.Gravedad == Gravedad.Aviso);
        var i = l.Count(d => d.Gravedad is Gravedad.Info or Gravedad.Sugerencia);
        var peor = l.OrderBy(d => d.Gravedad).FirstOrDefault();
        _problemas.Text = $"✖ {e}   ⚠ {a}   ● {i}" + (peor is null ? "   sin problemas" : "   " + peor.Mensaje.Replace('\n', ' '));
        _problemas.Foreground = new SolidColorBrush(e > 0 ? EditorInteligente.ColorError : a > 0 ? EditorInteligente.ColorAviso : Color.Parse("#64748B"));
    }
}
