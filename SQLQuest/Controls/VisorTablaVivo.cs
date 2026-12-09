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
using SQLQuest.Services.Oficina;

namespace SQLQuest.Controls;

/// <summary>
/// Visor de la tabla en tiempo real, al lado del back-office: enseña la tabla que están tocando los
/// empleados y qué le pasa a cada fila (pasa el WHERE, se descarta, entra, cambia o se tritura).
/// </summary>
public sealed class VisorTablaVivo : Control
{
    private VistaTabla? _vista;
    private double _scroll;
    private DateTime _cambio = DateTime.Now;

    private static readonly Typeface Fuente = new("Inter, Segoe UI, sans-serif");
    private static readonly Typeface FuenteMono = new("DejaVu Sans Mono, Consolas, Menlo, monospace");
    private const double AltoFila = 19;

    public VisorTablaVivo()
    {
        ClipToBounds = true;
    }

    /// <summary>Muestra otra tabla (o la misma con otro estado). null = sin tabla.</summary>
    /// <summary>Texto cuando aún no hay nada que mostrar (cambia según la oficina: sucursal, cámara o centro de desarrollo).</summary>
    public string TextoVacio { get; set; } = "Ejecuta SQL o pulsa un archivador de la oficina: aquí verás la tabla y qué le pasa a cada fila mientras trabajan los empleados.";

    public void Mostrar(VistaTabla? vista)
    {
        if (vista is null || _vista is null || vista.Tabla != _vista.Tabla) _scroll = 0;
        _vista = vista;
        _cambio = DateTime.Now;
        InvalidateVisual();
        // destello del rótulo de la operación durante 0,6 s (redibujos fuera del Render)
        Avalonia.Threading.DispatcherTimer.Run(() =>
        {
            InvalidateVisual();
            return (DateTime.Now - _cambio).TotalSeconds < 0.7;
        }, TimeSpan.FromMilliseconds(50));
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_vista is null) return;
        var max = Math.Max(0, _vista.Filas.Count * AltoFila - (Bounds.Height - 90));
        _scroll = Math.Clamp(_scroll - e.Delta.Y * AltoFila * 3, 0, max);
        InvalidateVisual();
        e.Handled = true;
    }

    public override void Render(DrawingContext ctx)
    {
        var b = new Rect(Bounds.Size);
        ctx.FillRectangle(new SolidColorBrush(Color.Parse("#070C16")), b);
        if (_vista is null)
        {
            Texto(ctx, "VISOR DE TABLA EN VIVO", new Point(12, 12), 11, Color.Parse("#64748B"), Fuente, FontWeight.Bold);
            Envuelto(ctx, TextoVacio,
                new Rect(12, 34, b.Width - 24, 80), 11.5, Color.Parse("#7C8BA5"));
            return;
        }

        var v = _vista;
        // cabecera: tabla + operación
        var y = 8.0;
        var op = v.Operacion.Length > 0 ? v.Operacion : "TABLA";
        var colorOp = v.ColorOperacion;
        var chip = Medir(op, 10, Fuente) + 14;
        // destello breve al cambiar de escena
        var destello = Math.Clamp(1 - (DateTime.Now - _cambio).TotalSeconds / 0.6, 0, 1);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse(colorOp)), destello > 0 ? new Pen(new SolidColorBrush(Colors.White, destello), 2) : null, new Rect(10, y, chip, 18), 4, 4);
        Texto(ctx, op, new Point(17, y + 2), 10, Colors.White, Fuente, FontWeight.Bold);
        var titulo = v.Tabla + (v.Tipo.Length > 0 ? $"  ({v.Tipo})" : "");
        Texto(ctx, Recortar(titulo, b.Width - chip - 90, 13), new Point(18 + chip, y + 1), 13, Color.Parse("#F8FAFC"), FuenteMono, FontWeight.Bold);
        var cuenta = $"{v.Total} fila(s)";
        Texto(ctx, cuenta, new Point(b.Width - Medir(cuenta, 10.5, Fuente) - 10, y + 3), 10.5, Color.Parse("#7C8BA5"), Fuente);
        y += 24;
        var alturaNota = Envuelto(ctx, v.Nota, new Rect(10, y, b.Width - 20, 44), 11, Color.Parse("#A5F3FC"));
        y += Math.Min(44, alturaNota) + 6;

        // anchos de columna proporcionales al contenido
        var cols = v.Columnas.Count == 0 ? new List<string> { "valor" } : v.Columnas;
        var anchos = cols.Select((c, i) =>
        {
            var largo = Math.Max(c.Length, v.Filas.Take(40).Select(f => i < f.Valores.Length ? Math.Min(f.Valores[i].Length, 22) : 0).DefaultIfEmpty(0).Max());
            return Math.Clamp(largo, 3, 22) * 7.4 + 12;
        }).ToList();
        var disponible = b.Width - 20;
        var total = anchos.Sum();
        if (total > disponible) anchos = anchos.Select(a => a * disponible / total).ToList();

        // cabecera de columnas
        var x = 10.0;
        ctx.FillRectangle(new SolidColorBrush(Color.Parse("#111A2E")), new Rect(10, y, Math.Min(disponible, anchos.Sum()), AltoFila + 2));
        for (var i = 0; i < cols.Count; i++)
        {
            var marcada = v.ColumnasMarcadas.Contains(i);
            if (marcada) ctx.FillRectangle(new SolidColorBrush(Color.Parse("#0E7490"), 0.55), new Rect(x, y, anchos[i], AltoFila + 2));
            var apagada = v.ColumnasMarcadas.Count > 0 && !marcada;
            Texto(ctx, Recortar(cols[i], anchos[i] - 8, 10.5), new Point(x + 5, y + 3), 10.5,
                Color.Parse(apagada ? "#475569" : marcada ? "#F8FAFC" : "#93C5FD"), FuenteMono, FontWeight.Bold);
            x += anchos[i];
        }
        y += AltoFila + 3;

        // filas
        using (ctx.PushClip(new Rect(0, y, b.Width, b.Height - y - 20)))
        {
            var fy = y - _scroll;
            foreach (var f in v.Filas)
            {
                if (fy > b.Height) break;
                if (fy + AltoFila >= y)
                {
                    var (fondo, tinta, tachado) = f.Estado switch
                    {
                        EstadoFilaVisor.Pasa => ("#14532D", "#DCFCE7", false),
                        EstadoFilaVisor.Rechazada => ("#3B0D0D", "#7F8EA3", true),
                        EstadoFilaVisor.Leida => ("#0C2A3A", "#CFFAFE", false),
                        EstadoFilaVisor.Nueva => ("#166534", "#F0FDF4", false),
                        EstadoFilaVisor.Cambiada => ("#422006", "#FEF3C7", false),
                        EstadoFilaVisor.Borrada => ("#450A0A", "#FCA5A5", true),
                        _ => ("#0B1222", "#CBD5E1", false)
                    };
                    var ancho = Math.Min(disponible, anchos.Sum());
                    ctx.FillRectangle(new SolidColorBrush(Color.Parse(fondo)), new Rect(10, fy, ancho, AltoFila - 1));
                    x = 10;
                    for (var i = 0; i < anchos.Count; i++)
                    {
                        var valor = i < f.Valores.Length ? f.Valores[i] : "";
                        var celdaCambiada = f.CeldasCambiadas is { } cc && i < cc.Length && cc[i];
                        if (celdaCambiada) ctx.FillRectangle(new SolidColorBrush(Color.Parse("#D97706"), 0.55), new Rect(x, fy, anchos[i], AltoFila - 1));
                        var apagada = v.ColumnasMarcadas.Count > 0 && !v.ColumnasMarcadas.Contains(i);
                        var color = Color.Parse(apagada ? "#475569" : celdaCambiada ? "#FFFFFF" : tinta);
                        var t = Recortar(valor, anchos[i] - 8, 10.5);
                        Texto(ctx, t, new Point(x + 5, fy + 2), 10.5, color, FuenteMono);
                        if (tachado)
                            ctx.DrawLine(new Pen(new SolidColorBrush(color), 1), new Point(x + 4, fy + AltoFila / 2), new Point(x + 6 + Medir(t, 10.5, FuenteMono), fy + AltoFila / 2));
                        x += anchos[i];
                    }
                    var marca = f.Estado switch
                    {
                        EstadoFilaVisor.Pasa => "✔", EstadoFilaVisor.Rechazada => "✖", EstadoFilaVisor.Nueva => "+",
                        EstadoFilaVisor.Cambiada => "✎", EstadoFilaVisor.Borrada => "🗑", _ => ""
                    };
                    if (marca.Length > 0 && ancho + 14 < b.Width) Texto(ctx, marca, new Point(ancho + 12, fy + 2), 10, Color.Parse(tinta), Fuente);
                }
                fy += AltoFila;
            }
            if (v.Filas.Count == 0)
                Texto(ctx, "(tabla vacía)", new Point(14, y + 4), 11, Color.Parse("#64748B"), Fuente);
        }

        // leyenda
        var ley = v.Operacion switch
        {
            "SELECT" => "verde: cumple el WHERE · rojo tachado: descartada · azul: columnas del informe",
            "UPDATE" => "ámbar: fila modificada (celda cambiada resaltada)",
            "INSERT" or "CREATE" => "verde: fila nueva",
            "DELETE" or "DROP" => "rojo tachado: fila eliminada",
            _ => v.Filas.Count > (b.Height - y - 20) / AltoFila ? "rueda del ratón para desplazarte" : ""
        };
        if (ley.Length > 0) Texto(ctx, Recortar(ley, b.Width - 20, 9.5), new Point(10, b.Height - 16), 9.5, Color.Parse("#64748B"), Fuente);
    }

    // ---------------- utilidades de texto ----------------

    private static FormattedText Ft(string t, double tam, Color c, Typeface tf, FontWeight peso = FontWeight.Normal) =>
        new(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(tf.FontFamily, FontStyle.Normal, peso), tam, new SolidColorBrush(c));

    private static void Texto(DrawingContext ctx, string t, Point p, double tam, Color c, Typeface tf, FontWeight peso = FontWeight.Normal) =>
        ctx.DrawText(Ft(t, tam, c, tf, peso), p);

    private static double Medir(string t, double tam, Typeface tf) => Ft(t, tam, Colors.White, tf).Width;

    private static double Envuelto(DrawingContext ctx, string t, Rect r, double tam, Color c)
    {
        var ft = Ft(t, tam, c, Fuente);
        ft.MaxTextWidth = Math.Max(10, r.Width);
        ft.MaxTextHeight = r.Height;
        ft.Trimming = TextTrimming.CharacterEllipsis;
        ctx.DrawText(ft, r.TopLeft);
        return ft.Height;
    }

    private static string Recortar(string t, double ancho, double tam)
    {
        var max = Math.Max(1, (int)(ancho / (tam * 0.62)));
        return t.Length <= max ? t : t[..Math.Max(1, max - 1)] + "…";
    }
}
