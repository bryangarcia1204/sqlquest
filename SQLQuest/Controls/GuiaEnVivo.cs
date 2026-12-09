// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace SQLQuest.Controls;

/// <summary>Un paso de la guía: qué zona se señala y qué se explica.</summary>
public sealed record PasoGuia(Control? Objetivo, string Titulo, string Texto);

/// <summary>
/// Guía en vivo «cómo jugar»: oscurece la pantalla salvo la zona que explica, la resalta con un borde
/// que pulsa y muestra un cuadro con la explicación y los botones Atrás / Siguiente / Saltar.
/// Teclado: → o Enter avanza, ← retrocede, Esc cierra.
/// </summary>
public sealed class GuiaEnVivo : Control
{
    private readonly List<PasoGuia> _pasos = new();
    private int _i;
    private double _reloj;
    private readonly DispatcherTimer _timer;
    private Rect _btnSiguiente, _btnAtras, _btnSaltar;

    public event Action? Terminada;

    public GuiaEnVivo()
    {
        Focusable = true;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(40), DispatcherPriority.Render, (_, _) => { _reloj += 0.04; InvalidateVisual(); });
    }

    public void Iniciar(IEnumerable<PasoGuia> pasos)
    {
        _pasos.Clear();
        _pasos.AddRange(pasos);
        _i = 0;
        IsVisible = _pasos.Count > 0;
        if (!IsVisible) return;
        _timer.Start();
        Focus();
        InvalidateVisual();
    }

    /// <summary>Si la pantalla se cierra con la guía abierta, su temporizador (25 fps) se para.</summary>
    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (IsVisible && _pasos.Count > 0) _timer.Start();
    }

    public void Cerrar()
    {
        IsVisible = false;
        _timer.Stop();
        Terminada?.Invoke();
    }

    private void Ir(int delta)
    {
        _i += delta;
        if (_i < 0) _i = 0;
        if (_i >= _pasos.Count) { Cerrar(); return; }
        // si la zona está dentro de un panel plegado o desplazado, se intenta traer a la vista
        _pasos[_i].Objetivo?.BringIntoView();
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var p = e.GetPosition(this);
        if (_btnSaltar.Contains(p)) Cerrar();
        else if (_btnAtras.Contains(p)) Ir(-1);
        else Ir(1);   // clic en cualquier otro sitio = siguiente
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Escape: Cerrar(); break;
            case Key.Left: Ir(-1); break;
            case Key.Right or Key.Enter or Key.Space: Ir(1); break;
            default: return;
        }
        e.Handled = true;
    }

    private Rect? ZonaDe(Control? c)
    {
        if (c is null || !c.IsEffectivelyVisible || c.Bounds.Width < 2) return null;
        var p = c.TranslatePoint(new Point(0, 0), this);
        if (p is null) return null;
        return new Rect(p.Value, c.Bounds.Size).Intersect(new Rect(Bounds.Size));
    }

    private static readonly Typeface Fuente = new("Inter, Segoe UI, DejaVu Sans, sans-serif", FontStyle.Normal, FontWeight.Normal);
    private static readonly Typeface FuenteNegrita = new("Inter, Segoe UI, DejaVu Sans, sans-serif", FontStyle.Normal, FontWeight.Bold);

    public override void Render(DrawingContext ctx)
    {
        if (_pasos.Count == 0 || _i >= _pasos.Count) return;
        var b = new Rect(Bounds.Size);
        var paso = _pasos[_i];
        var zona = ZonaDe(paso.Objetivo);
        var velo = new SolidColorBrush(Color.Parse("#020617"), 0.72);

        if (zona is { } z)
        {
            var h = z.Inflate(6);
            // cuatro rectángulos alrededor del hueco
            ctx.FillRectangle(velo, new Rect(0, 0, b.Width, Math.Max(0, h.Top)));
            ctx.FillRectangle(velo, new Rect(0, h.Bottom, b.Width, Math.Max(0, b.Height - h.Bottom)));
            ctx.FillRectangle(velo, new Rect(0, h.Top, Math.Max(0, h.Left), h.Height));
            ctx.FillRectangle(velo, new Rect(h.Right, h.Top, Math.Max(0, b.Width - h.Right), h.Height));
            var pulso = 0.55 + 0.45 * Math.Sin(_reloj * 5);
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Color.Parse("#FBBF24"), pulso), 3), h, 8, 8);
        }
        else ctx.FillRectangle(velo, b);

        // cuadro de explicación: junto a la zona, donde quepa
        const double ancho = 380;
        var cuerpo = new FormattedText(paso.Texto, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Fuente, 13.5, Brushes.White) { MaxTextWidth = ancho - 32 };
        var titulo = new FormattedText(paso.Titulo, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, FuenteNegrita, 16, new SolidColorBrush(Color.Parse("#FBBF24"))) { MaxTextWidth = ancho - 32 };
        var alto = 18 + titulo.Height + 8 + cuerpo.Height + 52;
        Point pos;
        if (zona is { } zz)
        {
            if (zz.Right + 20 + ancho < b.Width) pos = new Point(zz.Right + 20, zz.Top);
            else if (zz.Left - 20 - ancho > 0) pos = new Point(zz.Left - 20 - ancho, zz.Top);
            else if (zz.Bottom + 20 + alto < b.Height) pos = new Point(zz.Left, zz.Bottom + 20);
            else pos = new Point(zz.Left, zz.Top - 20 - alto);
        }
        else pos = new Point((b.Width - ancho) / 2, (b.Height - alto) / 2);
        pos = new Point(Math.Clamp(pos.X, 10, Math.Max(10, b.Width - ancho - 10)), Math.Clamp(pos.Y, 10, Math.Max(10, b.Height - alto - 10)));
        var caja = new Rect(pos, new Size(ancho, alto));
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#0F172A")), new Pen(new SolidColorBrush(Color.Parse("#FBBF24")), 2), caja, 12, 12);
        ctx.DrawText(titulo, new Point(caja.X + 16, caja.Y + 16));
        ctx.DrawText(cuerpo, new Point(caja.X + 16, caja.Y + 16 + titulo.Height + 8));

        var yBtn = caja.Bottom - 38;
        var cont = new FormattedText($"{_i + 1}/{_pasos.Count}", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Fuente, 12, new SolidColorBrush(Color.Parse("#94A3B8")));
        ctx.DrawText(cont, new Point(caja.X + 16, yBtn + 7));
        _btnSaltar = Boton(ctx, "Saltar guía", new Point(caja.X + 70, yBtn), Color.Parse("#334155"), Color.Parse("#CBD5E1"));
        _btnAtras = _i > 0 ? Boton(ctx, "← Atrás", new Point(caja.Right - 200, yBtn), Color.Parse("#334155"), Color.Parse("#E2E8F0")) : default;
        _btnSiguiente = Boton(ctx, _i + 1 < _pasos.Count ? "Siguiente →" : "¡A jugar! ✔", new Point(caja.Right - 112, yBtn), Color.Parse("#0E7490"), Colors.White);
    }

    private static Rect Boton(DrawingContext ctx, string texto, Point p, Color fondo, Color letra)
    {
        var ft = new FormattedText(texto, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, FuenteNegrita, 12, new SolidColorBrush(letra));
        var r = new Rect(p.X, p.Y, ft.Width + 22, 28);
        ctx.DrawRectangle(new SolidColorBrush(fondo), null, r, 6, 6);
        ctx.DrawText(ft, new Point(r.X + 11, r.Y + (28 - ft.Height) / 2));
        return r;
    }
}
