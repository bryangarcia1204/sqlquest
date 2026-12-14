// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace SQLQuest.Controls;

/// <summary>Un servidor tal como lo dibuja el mapa.</summary>
public sealed record NodoRed(string Id, string Nombre, string Siglas, string? Padre, bool Conectado, int Completadas, int Total);

/// <summary>
/// Esquema de red de los retos: tu PC en el centro, latiendo en verde; cinco servidores alrededor y dos más colgando de
/// cada uno. Enlace verde = hay conexión (con paquetes que viajan), rojo discontinuo = sin conexión. Clic = elegir servidor.
/// </summary>
public sealed class MapaRedCanvas : Control
{
    public static readonly StyledProperty<IReadOnlyList<NodoRed>?> NodosProperty =
        AvaloniaProperty.Register<MapaRedCanvas, IReadOnlyList<NodoRed>?>(nameof(Nodos));
    public static readonly StyledProperty<string?> SeleccionadoProperty =
        AvaloniaProperty.Register<MapaRedCanvas, string?>(nameof(Seleccionado), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public IReadOnlyList<NodoRed>? Nodos { get => GetValue(NodosProperty); set => SetValue(NodosProperty, value); }
    public string? Seleccionado { get => GetValue(SeleccionadoProperty); set => SetValue(SeleccionadoProperty, value); }

    private static readonly Color Verde = Color.Parse("#22C55E");
    private static readonly Color Rojo = Color.Parse("#EF4444");
    private static readonly Color Cian = Color.Parse("#22D3EE");
    private static readonly Typeface Letra = new(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);
    private static readonly Typeface LetraNormal = new(FontFamily.Default);

    private readonly DispatcherTimer _reloj;
    private readonly DateTime _inicio = DateTime.Now;
    private Dictionary<string, Point> _pos = new();
    private string? _encima;

    static MapaRedCanvas()
    {
        AffectsRender<MapaRedCanvas>(NodosProperty, SeleccionadoProperty);
        FocusableProperty.OverrideDefaultValue<MapaRedCanvas>(true);
    }

    public MapaRedCanvas()
    {
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Arrow);
        _reloj = new DispatcherTimer(TimeSpan.FromMilliseconds(40), DispatcherPriority.Render, (_, _) => InvalidateVisual());
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _reloj.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _reloj.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private const double RadioNodo = 26;

    /// <summary>
    /// Posiciones en dos elipses que llenan el lienzo (es más ancho que alto): primer anillo cada 72° empezando arriba;
    /// los hijos, a ±17° de su padre en la elipse exterior, dejando sitio debajo de cada nodo para su nombre.
    /// </summary>
    private static Dictionary<string, Point> Posiciones(IReadOnlyList<NodoRed> nodos, Point c, double w, double h)
    {
        var r = new Dictionary<string, Point>();
        var primero = nodos.Where(n => n.Padre is null).ToList();
        double rx2 = Math.Max(60, w / 2 - 100), ry2 = Math.Max(60, h / 2 - RadioNodo - 44);
        double rx1 = rx2 * 0.52, ry1 = ry2 * 0.55;
        for (var i = 0; i < primero.Count; i++)
        {
            var a = -Math.PI / 2 + i * (2 * Math.PI / Math.Max(1, primero.Count));
            r[primero[i].Id] = new Point(c.X + rx1 * Math.Cos(a), c.Y + ry1 * Math.Sin(a));
            var hijos = nodos.Where(n => n.Padre == primero[i].Id).ToList();
            for (var k = 0; k < hijos.Count; k++)
            {
                var b = a + (hijos.Count == 1 ? 0 : (k == 0 ? -1 : 1) * 0.30);
                r[hijos[k].Id] = new Point(c.X + rx2 * Math.Cos(b), c.Y + ry2 * Math.Sin(b));
            }
        }
        return r;
    }

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        ctx.FillRectangle(new SolidColorBrush(Color.Parse("#070B14")), new Rect(0, 0, w, h));
        // cuadrícula tenue de «sala de servidores»
        var rejilla = new Pen(new SolidColorBrush(Color.Parse("#0F1A2E")), 1);
        for (double x = 0; x < w; x += 32) ctx.DrawLine(rejilla, new Point(x, 0), new Point(x, h));
        for (double y = 0; y < h; y += 32) ctx.DrawLine(rejilla, new Point(0, y), new Point(w, y));

        var nodos = Nodos ?? Array.Empty<NodoRed>();
        var c = new Point(w / 2, h / 2 - 8);
        _pos = Posiciones(nodos, c, w, h);
        var t = (DateTime.Now - _inicio).TotalSeconds;

        // enlaces
        foreach (var n in nodos)
        {
            if (!_pos.TryGetValue(n.Id, out var p)) continue;
            var desde = n.Padre is null ? c : _pos.GetValueOrDefault(n.Padre, c);
            Enlace(ctx, desde, p, n.Conectado, t, n.Id.GetHashCode() % 7 * 0.13);
        }

        // tu PC: latido verde
        var latido = (Math.Sin(t * 3.2) + 1) / 2;
        for (var k = 3; k >= 1; k--)
        {
            var radio = 34 + k * 9 + latido * 6;
            ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Verde, 0.10 + 0.08 * (3 - k) + latido * 0.10), 2), c, radio, radio);
        }
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#052E16")), new Pen(new SolidColorBrush(Verde, 0.75 + latido * 0.25), 3), c, 36, 36);
        // monitor
        var pantalla = new Rect(c.X - 17, c.Y - 15, 34, 22);
        ctx.DrawRectangle(new SolidColorBrush(Verde, 0.25 + latido * 0.35), new Pen(new SolidColorBrush(Verde), 2), pantalla, 3, 3);
        ctx.DrawLine(new Pen(new SolidColorBrush(Verde), 2), new Point(c.X, c.Y + 7), new Point(c.X, c.Y + 13));
        ctx.DrawLine(new Pen(new SolidColorBrush(Verde), 2), new Point(c.X - 9, c.Y + 14), new Point(c.X + 9, c.Y + 14));
        Texto(ctx, "TU PC", new Point(c.X, c.Y + 50), 12, Verde, true);

        // servidores
        foreach (var n in nodos)
        {
            if (!_pos.TryGetValue(n.Id, out var p)) continue;
            var color = n.Conectado ? (n.Completadas >= n.Total && n.Total > 0 ? Cian : Verde) : Rojo;
            var elegido = n.Id == Seleccionado;
            var encima = n.Id == _encima;
            if (elegido || encima)
                ctx.DrawEllipse(new SolidColorBrush(color, 0.12), new Pen(new SolidColorBrush(color, elegido ? 0.9 : 0.5), elegido ? 3 : 2), p, RadioNodo + 9, RadioNodo + 9);
            ctx.DrawEllipse(new SolidColorBrush(Color.Parse(n.Conectado ? "#0B1A12" : "#1A0B0B")), new Pen(new SolidColorBrush(color, n.Conectado ? 0.95 : 0.6), 2.5), p, RadioNodo, RadioNodo);
            // rack: tres ranuras con su luz
            for (var k = 0; k < 3; k++)
            {
                var y = p.Y - 11 + k * 8;
                ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#111827")), new Pen(new SolidColorBrush(color, 0.5), 1), new Rect(p.X - 13, y, 26, 6), 1, 1);
                var luz = n.Conectado ? (Math.Sin(t * 5 + k * 1.7 + p.X) > 0 ? 0.95 : 0.35) : 0.4;
                ctx.DrawEllipse(new SolidColorBrush(color, luz), null, new Point(p.X + 9, y + 3), 1.6, 1.6);
            }
            Texto(ctx, n.Siglas, new Point(p.X - 3, p.Y + 13), 9, Color.Parse("#E5E7EB"), true);
            Etiqueta(ctx, n.Nombre, n.Conectado ? $"{n.Completadas}/{n.Total} misiones" : "sin conexión",
                new Point(p.X, p.Y + RadioNodo + 6), Color.Parse(n.Conectado ? "#E5E7EB" : "#9CA3AF"), color);
        }
    }

    private static void Enlace(DrawingContext ctx, Point a, Point b, bool conectado, double t, double desfase)
    {
        var d = b - a;
        var largo = Math.Sqrt(d.X * d.X + d.Y * d.Y);
        if (largo < 1) return;
        var u = new Vector(d.X / largo, d.Y / largo);
        var ini = a + u * 38;
        var fin = b - u * (RadioNodo + 4);
        if (conectado)
        {
            ctx.DrawLine(new Pen(new SolidColorBrush(Verde, 0.20), 7), ini, fin);
            ctx.DrawLine(new Pen(new SolidColorBrush(Verde, 0.85), 2), ini, fin);
            // paquetes que viajan hacia el servidor
            var tramo = fin - ini;
            for (var k = 0; k < 3; k++)
            {
                var f = (t * 0.45 + desfase + k / 3.0) % 1.0;
                var q = ini + tramo * f;
                ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#BBF7D0")), null, q, 2.6, 2.6);
            }
        }
        else
        {
            var guiones = new Pen(new SolidColorBrush(Rojo, 0.75), 2) { DashStyle = new DashStyle(new double[] { 4, 4 }, (t * 4) % 8) };
            ctx.DrawLine(guiones, ini, fin);
        }
    }

    /// <summary>Nombre y estado bajo el nodo, sobre una placa oscura para que no los crucen los enlaces.</summary>
    private static void Etiqueta(DrawingContext ctx, string nombre, string estado, Point arriba, Color colorNombre, Color colorEstado)
    {
        var a = new FormattedText(nombre, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Letra, 11.5, new SolidColorBrush(colorNombre));
        var b = new FormattedText(estado, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LetraNormal, 10.5, new SolidColorBrush(colorEstado));
        var ancho = Math.Max(a.Width, b.Width) + 12;
        var placa = new Rect(arriba.X - ancho / 2, arriba.Y, ancho, a.Height + b.Height + 6);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#070B14"), 0.88), new Pen(new SolidColorBrush(colorEstado, 0.25), 1), placa, 4, 4);
        ctx.DrawText(a, new Point(arriba.X - a.Width / 2, arriba.Y + 3));
        ctx.DrawText(b, new Point(arriba.X - b.Width / 2, arriba.Y + 3 + a.Height));
    }

    private static void Texto(DrawingContext ctx, string texto, Point centro, double tam, Color color, bool negrita)
    {
        var ft = new FormattedText(texto, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, negrita ? Letra : LetraNormal, tam, new SolidColorBrush(color));
        ctx.DrawText(ft, new Point(centro.X - ft.Width / 2, centro.Y - ft.Height / 2));
    }

    private string? NodoEn(Point p) =>
        _pos.Where(kv => (kv.Value - p).X * (kv.Value - p).X + (kv.Value - p).Y * (kv.Value - p).Y <= (RadioNodo + 10) * (RadioNodo + 10))
            .Select(kv => kv.Key).FirstOrDefault();

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var n = NodoEn(e.GetPosition(this));
        if (n == _encima) return;
        _encima = n;
        Cursor = new Cursor(n is null ? StandardCursorType.Arrow : StandardCursorType.Hand);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _encima = null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (NodoEn(e.GetPosition(this)) is { } n) Seleccionado = n;
    }
}
