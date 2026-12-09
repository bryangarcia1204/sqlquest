// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace SQLQuest.Controls.Editor;

/// <summary>Gravedad de un aviso del linter (decide el color del subrayado ~~~).</summary>
public enum Gravedad { Error, Aviso, Info, Sugerencia }

/// <summary>Un problema en el código: posición en el texto, gravedad y explicación en español.</summary>
public sealed record Diagnostico(int Inicio, int Longitud, Gravedad Gravedad, string Mensaje);

/// <summary>Color de un trozo de código (resaltado semántico). <see cref="Descripcion"/> se muestra al pasar el ratón.</summary>
public sealed record TokenColor(int Inicio, int Longitud, Color Color, string? Descripcion = null, bool Cursiva = false, bool Negrita = false, double Opacidad = 1, bool SoloAyuda = false);

/// <summary>Lo que sabe de un lenguaje concreto: SQL, Redis o Nexo.</summary>
public interface IAsistenteCodigo
{
    /// <summary>Problemas del texto (linter).</summary>
    List<Diagnostico> Diagnosticar(string texto);

    /// <summary>Colores de los tokens (palabras clave, tablas, columnas, variables según su tipo…).</summary>
    List<TokenColor> Colorear(string texto);

    /// <summary>Lo que falta por escribir en el cursor (se muestra difuminado y se acepta con Tab). null = nada.</summary>
    string? Sugerir(string texto, int cursor);

    /// <summary>
    /// Todas las opciones completas en el cursor, ya filtradas por lo escrito (p. ej. los métodos tras «lista.»).
    /// El editor las muestra en una lista bajo el cursor (↑/↓ para elegir, Tab para aceptar). Vacía = solo <see cref="Sugerir"/>.
    /// </summary>
    IReadOnlyList<string> Candidatas(string texto, int cursor) => Array.Empty<string>();
}

/// <summary>Asistente que no hace nada (archivos que no son código: .json, .csv, .txt…).</summary>
public sealed class AsistenteVacio : IAsistenteCodigo
{
    public static readonly AsistenteVacio Instancia = new();
    public List<Diagnostico> Diagnosticar(string texto) => new();
    public List<TokenColor> Colorear(string texto) => new();
    public string? Sugerir(string texto, int cursor) => null;
}

/// <summary>
/// Convierte un <see cref="TextEditor"/> de AvaloniaEdit en un editor "tipo VS Code":
/// linter con subrayado ondulado por gravedad, autocompletado difuminado que se acepta con Tab,
/// colores semánticos y explicación del problema o del token al pasar el ratón.
/// </summary>
public sealed class EditorInteligente
{
    public static readonly Color ColorError = Color.Parse("#F14C4C");
    public static readonly Color ColorAviso = Color.Parse("#E2C044");
    public static readonly Color ColorInfo = Color.Parse("#3794FF");
    public static readonly Color ColorSugerencia = Color.Parse("#8B949E");

    private readonly TextEditor _editor;
    private IAsistenteCodigo _asistente;
    private readonly Subrayado _subrayado;
    private readonly Fantasma _fantasma;
    private readonly Coloreador _coloreador;
    private bool _escribiendo;
    private bool _analisisPendiente;

    /// <summary>Último resultado del linter (la vista puede mostrar un recuento).</summary>
    public IReadOnlyList<Diagnostico> Diagnosticos => _subrayado.Lista;
    public event Action? DiagnosticosCambiados;

    public static EditorInteligente Adjuntar(TextEditor editor, IAsistenteCodigo asistente) => new(editor, asistente);

    private EditorInteligente(TextEditor editor, IAsistenteCodigo asistente)
    {
        _editor = editor;
        _asistente = asistente;
        var tv = editor.TextArea.TextView;
        _subrayado = new Subrayado();
        _fantasma = new Fantasma(editor);
        _coloreador = new Coloreador();
        tv.BackgroundRenderers.Add(_subrayado);
        tv.BackgroundRenderers.Add(_fantasma);
        tv.LineTransformers.Add(_coloreador);

        editor.Document.Changed += (_, e) =>
        {
            // solo se ofrece autocompletado justo después de que el jugador escriba (el cursor ya se habrá movido)
            _escribiendo = e.InsertionLength > 0 && e.RemovalLength == 0 && e.InsertionLength <= 2;
            if (_escribiendo) Dispatcher.UIThread.Post(() => { if (_escribiendo) { _escribiendo = false; ActualizarFantasma(); } }, DispatcherPriority.Input);
            else Ocultar();
            // linter EN VIVO: se analiza justo después de cada pulsación (una sola pasada por tecla)
            if (_analisisPendiente) return;
            _analisisPendiente = true;
            Dispatcher.UIThread.Post(() => { _analisisPendiente = false; Refrescar(); }, DispatcherPriority.Input);
        };
        editor.TextArea.Caret.PositionChanged += (_, _) =>
        {
            // moverse con flechas o el ratón descarta la sugerencia
            if (!_escribiendo && _fantasma.Texto is not null && _fantasma.Offset != _editor.CaretOffset) Ocultar();
        };
        editor.TextArea.AddHandler(InputElement.KeyDownEvent, TeclaAbajo, RoutingStrategies.Tunnel);
        // la tarjeta de ayuda trae su propio fondo: el tooltip solo la contiene, más ancho que el de serie
        editor.Styles.Add(new Avalonia.Styling.Style(x => Avalonia.Styling.Selectors.OfType<ToolTip>(x))
        {
            Setters =
            {
                new Avalonia.Styling.Setter(Layoutable.MaxWidthProperty, 640.0),
                new Avalonia.Styling.Setter(TemplatedControl.PaddingProperty, new Thickness(0)),
                new Avalonia.Styling.Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent),
                new Avalonia.Styling.Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)),
            }
        });
        editor.TextArea.TextView.PointerMoved += RatonMovido;
        editor.TextArea.TextView.PointerExited += (_, _) => ToolTip.SetIsOpen(_editor, false);
        editor.LostFocus += (_, _) => Ocultar();

        Refrescar();
    }

    /// <summary>Cambia de lenguaje/asistente (p. ej. al conectarse a otro motor).</summary>
    public void CambiarAsistente(IAsistenteCodigo asistente)
    {
        _asistente = asistente;
        Refrescar();
    }

    /// <summary>Vuelve a analizar todo (p. ej. cuando cambia el esquema de la base de datos).</summary>
    public void Refrescar()
    {
        Colorear();
        Lint();
    }

    private void Lint()
    {
        try { _subrayado.Lista = _asistente.Diagnosticar(_editor.Document.Text); }
        catch { _subrayado.Lista = new List<Diagnostico>(); }
        _editor.TextArea.TextView.InvalidateLayer(KnownLayer.Selection);
        DiagnosticosCambiados?.Invoke();
    }

    private void Colorear()
    {
        try { _coloreador.Fijar(_asistente.Colorear(_editor.Document.Text)); }
        catch { _coloreador.Fijar(new List<TokenColor>()); }
        _editor.TextArea.TextView.Redraw();
    }

    private void ActualizarFantasma()
    {
        string? s = null;
        IReadOnlyList<string> lista = Array.Empty<string>();
        var escrito = 0;
        try
        {
            var off = _editor.CaretOffset;
            var texto = _editor.Document.Text;
            // solo al final de una palabra (lo siguiente no es letra)
            if (_editor.TextArea.Selection.IsEmpty && (off >= texto.Length || !char.IsLetterOrDigit(texto[off]) && texto[off] != '_'))
            {
                // lista de opciones (p. ej. los métodos tras «.»); si el asistente no la da, solo el texto difuminado
                lista = _asistente.Candidatas(texto, off);
                while (escrito < off && (char.IsLetterOrDigit(texto[off - escrito - 1]) || texto[off - escrito - 1] == '_')) escrito++;
                if (lista.Count > 0 && lista[0].Length > escrito) s = lista[0][escrito..];
                else { lista = Array.Empty<string>(); s = _asistente.Sugerir(texto, off); }
            }
        }
        catch { s = null; lista = Array.Empty<string>(); }
        if (string.IsNullOrEmpty(s)) _fantasma.Mostrar(null, 0);
        else _fantasma.Mostrar(s, _editor.CaretOffset, lista, 0, escrito);
    }

    private void Ocultar() => _fantasma.Mostrar(null, 0);

    private void TeclaAbajo(object? sender, KeyEventArgs e)
    {
        if (_fantasma.Texto is { } s && _fantasma.Offset == _editor.CaretOffset)
        {
            if (e.Key is Key.Down or Key.Up && e.KeyModifiers == KeyModifiers.None && _fantasma.Lista.Count > 1)
            {
                // ↑/↓ eligen otra opción de la lista (el cursor no se mueve)
                var n = _fantasma.Lista.Count;
                var sel = (_fantasma.Seleccion + (e.Key == Key.Down ? 1 : n - 1)) % n;
                var opcion = _fantasma.Lista[sel];
                if (opcion.Length > _fantasma.Escrito)
                    _fantasma.Mostrar(opcion[_fantasma.Escrito..], _fantasma.Offset, _fantasma.Lista, sel, _fantasma.Escrito);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.None)
            {
                // Tab acepta la sugerencia difuminada
                _editor.Document.Insert(_editor.CaretOffset, s);
                Ocultar();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Escape) { Ocultar(); e.Handled = true; return; }
        }
    }

    private string? _tipActual;

    private void RatonMovido(object? sender, PointerEventArgs e)
    {
        var tv = _editor.TextArea.TextView;
        var p = e.GetPosition(tv) + tv.ScrollOffset;
        var pos = tv.GetPositionFloor(p);
        Diagnostico? diag = null;
        string? doc = null;
        if (pos is { } tp && tp.Line <= _editor.Document.LineCount)
        {
            var linea = _editor.Document.GetLineByNumber(tp.Line);
            var off = linea.Offset + Math.Min(Math.Max(0, tp.Column - 1), linea.Length);
            // el ratón tiene que estar encima del texto, no en el hueco a la derecha de la línea
            var visual = tv.GetVisualLine(tp.Line);
            var finTexto = visual is null ? double.MaxValue : visual.GetVisualPosition(visual.VisualLength, AvaloniaEdit.Rendering.VisualYPosition.LineTop).X;
            if (p.X <= finTexto + 4)
            {
                diag = _subrayado.Lista
                    .Where(x => off >= x.Inicio && off <= x.Inicio + Math.Max(1, x.Longitud))
                    .OrderBy(x => x.Gravedad).FirstOrDefault();
                if (_coloreador.En(off) is { Descripcion: { Length: > 0 } desc }) doc = desc;
            }
        }
        if (diag is null && doc is null)
        {
            _tipActual = null;
            ToolTip.SetIsOpen(_editor, false);
            return;
        }
        var clave = (diag?.Mensaje ?? "") + "|" + doc;
        if (clave != _tipActual)
        {
            _tipActual = clave;
            ToolTip.SetTip(_editor, Tarjeta(diag, doc));
        }
        ToolTip.SetIsOpen(_editor, true);
    }

    /// <summary>
    /// Tarjeta del ratón al estilo VS Code: el problema (si lo hay) y, debajo, la ayuda del elemento:
    /// firma en monoespaciada, qué hace y un ejemplo. La ayuda llega como "firma␟explicación␟ejemplo".
    /// </summary>
    private static Control Tarjeta(Diagnostico? d, string? doc)
    {
        var mono = new FontFamily("Cascadia Code,JetBrains Mono,DejaVu Sans Mono,Consolas,monospace");
        var pila = new StackPanel { Spacing = 6, MaxWidth = 560 };
        if (d is not null)
        {
            var (icono, color) = d.Gravedad switch
            {
                Gravedad.Error => ("✖ Error", ColorError), Gravedad.Aviso => ("⚠ Aviso", ColorAviso),
                Gravedad.Info => ("ℹ Información", ColorInfo), _ => ("💡 Sugerencia", ColorSugerencia)
            };
            pila.Children.Add(new TextBlock { Text = icono, FontWeight = FontWeight.Bold, FontSize = 12, Foreground = new SolidColorBrush(color) });
            pila.Children.Add(new TextBlock { Text = d.Mensaje, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Foreground = new SolidColorBrush(Color.Parse("#E2E8F0")) });
        }
        if (doc is not null)
        {
            if (d is not null) pila.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.Parse("#334155")), Margin = new Thickness(0, 2) });
            var partes = doc.Split('\u001F');
            if (partes.Length >= 2)
            {
                pila.Children.Add(new TextBlock { Text = partes[0], FontFamily = mono, FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#DCDCAA")) });
                pila.Children.Add(new TextBlock { Text = partes[1], TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Foreground = new SolidColorBrush(Color.Parse("#CBD5E1")) });
                if (partes.Length > 2 && partes[2].Length > 0)
                {
                    pila.Children.Add(new TextBlock { Text = "Ejemplo", FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#64748B")) });
                    pila.Children.Add(new Border
                    {
                        Background = new SolidColorBrush(Color.Parse("#070C16")), CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 5),
                        Child = new TextBlock { Text = partes[2], FontFamily = mono, FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#9CDCFE")) }
                    });
                }
            }
            else pila.Children.Add(new TextBlock { Text = doc, FontFamily = mono, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#9CDCFE")) });
        }
        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#111827")), BorderBrush = new SolidColorBrush(Color.Parse("#334155")),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 8), Child = pila
        };
    }

    // =====================================================================
    //  Subrayado ondulado (~~~) del linter
    // =====================================================================

    private sealed class Subrayado : IBackgroundRenderer
    {
        public List<Diagnostico> Lista { get; set; } = new();
        public KnownLayer Layer => KnownLayer.Selection;

        public void Draw(TextView tv, DrawingContext ctx)
        {
            if (Lista.Count == 0 || tv.Document is null) return;
            tv.EnsureVisualLines();
            var largo = tv.Document.TextLength;
            foreach (var d in Lista.OrderByDescending(x => x.Gravedad))
            {
                var ini = Math.Clamp(d.Inicio, 0, largo);
                var lon = Math.Clamp(Math.Max(1, d.Longitud), 0, largo - ini);
                if (lon == 0 && ini > 0) { ini--; lon = 1; }
                if (lon == 0) continue;
                var color = d.Gravedad switch
                {
                    Gravedad.Error => ColorError, Gravedad.Aviso => ColorAviso, Gravedad.Info => ColorInfo, _ => ColorSugerencia
                };
                var segmento = new TextSegment { StartOffset = ini, Length = lon };
                foreach (var r in BackgroundGeometryBuilder.GetRectsForSegment(tv, segmento))
                {
                    if (d.Gravedad == Gravedad.Sugerencia)
                    {
                        // sugerencia: puntitos discretos
                        var pincel = new SolidColorBrush(color, 0.9);
                        for (var x = r.Left; x < r.Right; x += 4) ctx.FillRectangle(pincel, new Rect(x, r.Bottom - 2, 1.6, 1.6));
                        continue;
                    }
                    ctx.DrawGeometry(null, new Pen(new SolidColorBrush(color), 1.2), Onda(r.Left, r.Right, r.Bottom - 1.5));
                }
            }
        }

        private static StreamGeometry Onda(double x0, double x1, double y)
        {
            var g = new StreamGeometry();
            using var c = g.Open();
            const double paso = 3, alto = 1.6;
            c.BeginFigure(new Point(x0, y), false);
            var arriba = true;
            for (var x = x0 + paso; x <= x1 + 0.1; x += paso)
            {
                c.LineTo(new Point(x, arriba ? y - alto : y + alto * 0.4));
                arriba = !arriba;
            }
            c.EndFigure(false);
            return g;
        }
    }

    // =====================================================================
    //  Autocompletado difuminado (se acepta con Tab) y lista de opciones
    // =====================================================================

    private sealed class Fantasma : IBackgroundRenderer
    {
        private const int MaxVisibles = 8;
        private readonly TextEditor _editor;
        public string? Texto { get; private set; }
        public int Offset { get; private set; }
        /// <summary>Opciones completas que se ven en la lista bajo el cursor (vacía = solo el texto difuminado).</summary>
        public IReadOnlyList<string> Lista { get; private set; } = Array.Empty<string>();
        public int Seleccion { get; private set; }
        /// <summary>Letras de la opción que el jugador ya ha escrito.</summary>
        public int Escrito { get; private set; }
        public KnownLayer Layer => KnownLayer.Caret;

        public Fantasma(TextEditor editor) { _editor = editor; }

        public void Mostrar(string? texto, int offset, IReadOnlyList<string>? lista = null, int seleccion = 0, int escrito = 0)
        {
            lista ??= Array.Empty<string>();
            if (Texto == texto && Offset == offset && ReferenceEquals(Lista, lista) && Seleccion == seleccion) return;
            Texto = texto;
            Offset = offset;
            Lista = texto is null ? Array.Empty<string>() : lista;
            Seleccion = seleccion;
            Escrito = escrito;
            _editor.TextArea.TextView.InvalidateLayer(KnownLayer.Caret);
        }

        public void Draw(TextView tv, DrawingContext ctx)
        {
            if (Texto is null || tv.Document is null || Offset > tv.Document.TextLength) return;
            tv.EnsureVisualLines();
            var loc = tv.Document.GetLocation(Offset);
            var p = tv.GetVisualPosition(new TextViewPosition(loc), VisualYPosition.TextTop) - tv.ScrollOffset;
            var tf = new Typeface(_editor.FontFamily, FontStyle.Italic, FontWeight.Normal);
            var ft = new FormattedText(Texto, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, tf, _editor.FontSize,
                new SolidColorBrush(Color.Parse("#9CA3AF"), 0.55));
            // fondo sutil para que se note que es una sugerencia
            ctx.FillRectangle(new SolidColorBrush(Color.Parse("#22D3EE"), 0.07), new Rect(p.X, p.Y, ft.Width + 2, ft.Height));
            ctx.DrawText(ft, p);
            var pista = new FormattedText(" Tab ↹", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(_editor.FontFamily), Math.Max(9, _editor.FontSize - 4), new SolidColorBrush(Color.Parse("#22D3EE"), 0.5));
            ctx.DrawText(pista, new Point(p.X + ft.Width + 6, p.Y + (ft.Height - pista.Height) / 2));
            if (Lista.Count > 0) DibujarLista(tv, ctx, p.Y, ft.Height);
        }

        /// <summary>Lista de opciones bajo la palabra (o encima si no cabe), con la elegida resaltada.</summary>
        private void DibujarLista(TextView tv, DrawingContext ctx, double yLinea, double altoLinea)
        {
            var inicioPalabra = Math.Max(0, Offset - Escrito);
            var x0 = tv.GetVisualPosition(new TextViewPosition(tv.Document!.GetLocation(inicioPalabra)), VisualYPosition.TextTop).X - tv.ScrollOffset.X;
            var desde = Math.Clamp(Seleccion - MaxVisibles / 2, 0, Math.Max(0, Lista.Count - MaxVisibles));
            var n = Math.Min(MaxVisibles, Lista.Count - desde);
            var fuente = new Typeface(_editor.FontFamily);
            var tam = Math.Max(10, _editor.FontSize - 1);
            var filas = new List<FormattedText>();
            for (var k = desde; k < desde + n; k++)
                filas.Add(new FormattedText(Lista[k], CultureInfo.CurrentCulture, FlowDirection.LeftToRight, fuente, tam,
                    new SolidColorBrush(Color.Parse(k == Seleccion ? "#F1F5F9" : "#CBD5E1"))));
            var pie = Lista.Count > n
                ? new FormattedText($"{Seleccion + 1}/{Lista.Count}  ↑↓", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, fuente, Math.Max(9, tam - 2), new SolidColorBrush(Color.Parse("#64748B")))
                : null;
            var altoFila = filas[0].Height + 4;
            var ancho = Math.Max(160, Math.Max(filas.Max(f => f.Width), pie?.Width ?? 0) + 20);
            var alto = altoFila * n + (pie is null ? 0 : pie.Height + 4) + 4;
            var y0 = yLinea + altoLinea + 2;
            if (y0 + alto > tv.Bounds.Height && yLinea - alto - 2 >= 0) y0 = yLinea - alto - 2; // no cabe debajo: encima
            var caja = new Rect(x0, y0, ancho, alto);
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#111827")), new Pen(new SolidColorBrush(Color.Parse("#334155")), 1), caja, 4, 4);
            for (var k = 0; k < n; k++)
            {
                var y = y0 + 2 + k * altoFila;
                if (desde + k == Seleccion)
                    ctx.FillRectangle(new SolidColorBrush(Color.Parse("#1E3A5F")), new Rect(x0 + 2, y, ancho - 4, altoFila));
                ctx.DrawText(filas[k], new Point(x0 + 10, y + 2));
            }
            if (pie is not null) ctx.DrawText(pie, new Point(x0 + 10, y0 + 2 + n * altoFila + 2));
        }
    }

    // =====================================================================
    //  Colores semánticos
    // =====================================================================

    private sealed class Coloreador : DocumentColorizingTransformer
    {
        private List<TokenColor> _tokens = new();

        public void Fijar(List<TokenColor> tokens) => _tokens = tokens.OrderBy(t => t.Inicio).ToList();

        public TokenColor? En(int offset)
        {
            foreach (var t in _tokens)
            {
                if (t.Inicio > offset) break;
                if (offset < t.Inicio + t.Longitud) return t;
            }
            return null;
        }

        protected override void ColorizeLine(DocumentLine line)
        {
            if (_tokens.Count == 0) return;
            var ini = line.Offset;
            var fin = line.EndOffset;
            // búsqueda binaria del primer token que puede tocar la línea
            int lo = 0, hi = _tokens.Count - 1, primero = _tokens.Count;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                if (_tokens[mid].Inicio + _tokens[mid].Longitud > ini) { primero = mid; hi = mid - 1; }
                else lo = mid + 1;
            }
            for (var i = primero; i < _tokens.Count; i++)
            {
                var t = _tokens[i];
                if (t.Inicio >= fin) break;
                if (t.SoloAyuda) continue; // solo aporta la tarjeta del ratón; el color lo pone el resaltado base
                var a = Math.Max(ini, t.Inicio);
                var b = Math.Min(fin, t.Inicio + t.Longitud);
                if (b <= a) continue;
                var token = t;
                ChangeLinePart(a, b, el =>
                {
                    el.TextRunProperties.SetForegroundBrush(new SolidColorBrush(token.Color, token.Opacidad));
                    if (token.Cursiva || token.Negrita)
                    {
                        var tf = el.TextRunProperties.Typeface;
                        el.TextRunProperties.SetTypeface(new Typeface(tf.FontFamily,
                            token.Cursiva ? FontStyle.Italic : tf.Style, token.Negrita ? FontWeight.Bold : tf.Weight));
                    }
                });
            }
        }
    }
}
