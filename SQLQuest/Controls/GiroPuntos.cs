// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;

namespace SQLQuest.Controls;

/// <summary>
/// Indicador de espera estilo terminal de Node (⠋⠙⠹…): puntos que dan vueltas en círculo, el primero brillante y
/// los siguientes apagándose como una estela. El giro es una animación de COMPOSICIÓN: la mueve el hilo de render,
/// así que sigue girando aunque el hilo de la interfaz esté ocupado preparando la base de datos.
/// </summary>
public sealed class GiroPuntos : Control
{
    public static readonly StyledProperty<IBrush?> ColorProperty =
        AvaloniaProperty.Register<GiroPuntos, IBrush?>(nameof(Color), new SolidColorBrush(Avalonia.Media.Color.Parse("#22D3EE")));

    public IBrush? Color { get => GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

    private const int Puntos = 8;

    public GiroPuntos()
    {
        Width = 16;
        Height = 16;
    }

    public override void Render(DrawingContext ctx)
    {
        var c = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var radio = Math.Min(Bounds.Width, Bounds.Height) / 2 - 2;
        var color = (Color as ISolidColorBrush)?.Color ?? Colors.Cyan;
        for (var i = 0; i < Puntos; i++)
        {
            // estela: el punto 0 es el más brillante y grande; los de detrás se apagan
            var a = -i * (Math.PI * 2 / Puntos);
            // tres puntos visibles que dan la vuelta (como ⠋ ⠙ ⠹ de Node); el resto es la pista apagada
            var op = i switch { 0 => 1.0, 1 => 0.65, 2 => 0.35, _ => 0.08 };
            var r = i switch { 0 => 2.2, 1 => 1.9, 2 => 1.6, _ => 1.3 };
            var p = new Point(c.X + radio * Math.Cos(a), c.Y + radio * Math.Sin(a));
            ctx.DrawEllipse(new SolidColorBrush(color, op), null, p, r, r);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Girar();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Girar();
    }

    private void Girar()
    {
        var v = ElementComposition.GetElementVisual(this);
        if (v is null || Bounds.Width <= 0) return;
        v.CenterPoint = new Vector3D(Bounds.Width / 2, Bounds.Height / 2, 0);
        var anim = v.Compositor.CreateScalarKeyFrameAnimation();
        anim.InsertKeyFrame(0f, 0f, new Avalonia.Animation.Easings.LinearEasing());
        anim.InsertKeyFrame(1f, (float)(Math.PI * 2), new Avalonia.Animation.Easings.LinearEasing());
        anim.Duration = TimeSpan.FromMilliseconds(800);
        anim.IterationBehavior = AnimationIterationBehavior.Forever;
        v.StartAnimation("RotationAngle", anim);
    }
}
