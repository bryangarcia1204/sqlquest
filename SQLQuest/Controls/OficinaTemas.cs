// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;

namespace SQLQuest.Controls;

/// <summary>
/// Temas de la oficina animada. Los tres son departamentos del mismo banco (BANCOMAX):
///  · "banco" → back-office de la sucursal (archivadores, mesa, trituradora, ventanilla, director).
///  · "redis" → cámara acorazada de la caché: pared de cajas de seguridad, mostrador, máquina de expiración,
///              vigilantes de seguridad y la jefa de la cámara.
///  · "nexo"  → centro de desarrollo: racks de servidores, mesa de integración, papelera de reciclaje,
///              pantalla de salida, programadores y el jefe de desarrollo.
/// Las animaciones (guiones) son las mismas: solo cambian la distribución, el decorado y los personajes.
/// </summary>
public sealed partial class OficinaCanvas
{
    public const string TemaBanco = "banco";
    public const string TemaRedis = "redis";
    public const string TemaNexo = "nexo";

    public static readonly StyledProperty<string> TemaProperty =
        AvaloniaProperty.Register<OficinaCanvas, string>(nameof(Tema), TemaBanco);

    /// <summary>Aspecto de la oficina: "banco" (por defecto), "redis" o "nexo".</summary>
    public string Tema
    {
        get => GetValue(TemaProperty);
        set => SetValue(TemaProperty, value);
    }

    private string _tema = TemaBanco;

    private static string Normalizar(string? t) => t?.Trim().ToLowerInvariant() switch
    {
        TemaRedis => TemaRedis,
        TemaNexo => TemaNexo,
        _ => TemaBanco
    };

    /// <summary>Coloca los puntos de la planta según el tema.</summary>
    private void AplicarTema()
    {
        _tema = Normalizar(Tema);
        switch (_tema)
        {
            case TemaRedis:
                // vigilancia abajo-izquierda · montacargas y puerta acorazada al fondo · pared de cajas a la derecha
                // mostrador en el centro-izquierda · expiración abajo en el centro · entrega abajo a la derecha
                PuntoDescanso = new Point(44, 232);
                PuntoPuerta = new Point(340, 172);
                RectMesa = new Rect(232, 212, 206, 58);
                PuntoMesa = new Point(335, 298);
                RectTrituradora = new Rect(470, 268, 66, 74);
                PuntoTrituradora = new Point(503, 352);
                RectBandeja = new Rect(640, 272, 346, 84);
                PuntoBandeja = new Point(620, 330);
                PosDirector = new Point(118, 352);
                _colsBandeja = 4; _pasoBandejaX = 82; _pasoBandejaY = 20; _offBandejaY = 26;
                break;
            case TemaNexo:
                // descanso abajo-izquierda · puerta de la API y café arriba-izquierda · puestos en el centro
                // racks al fondo a la derecha · mesa de integración centro · papelera · gran pantalla de salida
                PuntoDescanso = new Point(40, 232);
                PuntoPuerta = new Point(176, 168);
                RectMesa = new Rect(230, 222, 214, 56);
                PuntoMesa = new Point(337, 304);
                RectTrituradora = new Rect(476, 256, 56, 66);
                PuntoTrituradora = new Point(504, 340);
                RectBandeja = new Rect(578, 220, 408, 134);
                PuntoBandeja = new Point(560, 330);
                PosDirector = new Point(118, 352);
                _colsBandeja = 5; _pasoBandejaX = 78; _pasoBandejaY = 24; _offBandejaY = 34;
                break;
            default:
                PuntoDescanso = new Point(40, 222);
                PuntoPuerta = new Point(40, 330);
                RectMesa = new Rect(370, 205, 210, 62);
                PuntoMesa = new Point(475, 292);
                RectTrituradora = new Rect(660, 200, 64, 74);
                PuntoTrituradora = new Point(692, 294);
                RectBandeja = new Rect(770, 192, 214, 160);
                PuntoBandeja = new Point(756, 330);
                PosDirector = new Point(118, 350);
                _colsBandeja = 3; _pasoBandejaX = 66; _pasoBandejaY = 28; _offBandejaY = 40;
                break;
        }
    }

    private void CambioDeTema()
    {
        var antes = _tema;
        AplicarTema();
        if (antes == _tema) return;
        if (Plan is { } p) Construir(p);
        else
        {
            foreach (var e in _empleados)
            {
                e.Pos = PosDescanso(e.N);
                e.Andando = false;
            }
        }
        InvalidateVisual();
    }

    /// <summary>Dónde va cada mueble (tabla, clave o rack) según el tema.</summary>
    private List<(Rect Rect, Point? Frente)> DisponerMuebles(int cuantos)
    {
        var res = new List<(Rect, Point?)>();
        if (cuantos <= 0) return res;
        switch (_tema)
        {
            case TemaRedis:
            {
                // pared de cajas de seguridad: una fila hasta 4 claves, dos filas si hay más
                const double izq = 548, der = 986, sep = 14;
                var filas = cuantos <= 4 ? 1 : 2;
                var cols = (int)Math.Ceiling(cuantos / (double)filas);
                var ancho = Math.Min(100, (der - izq - (cols - 1) * sep) / cols);
                var alto = filas == 1 ? 86 : 62;
                const double gapFila = 42;
                var top = AltoPared + 18;
                var abajo = top + filas * alto + (filas - 1) * gapFila;
                for (var i = 0; i < cuantos; i++)
                {
                    var f = i / cols;
                    var c = i % cols;
                    var enFila = Math.Min(cols, cuantos - f * cols);
                    var total = enFila * ancho + (enFila - 1) * sep;
                    var inicio = izq + (der - izq - total) / 2;
                    var r = new Rect(inicio + c * (ancho + sep), top + f * (alto + gapFila), ancho, alto);
                    // los vigilantes trabajan siempre delante de la pared, nunca entre filas
                    res.Add((r, new Point(r.Center.X, abajo + 30)));
                }
                break;
            }
            case TemaNexo:
            {
                // racks de servidores al fondo a la derecha, altos y estrechos
                const double izq = 590, der = 986, sep = 12;
                var ancho = Math.Min(64, (der - izq - (cuantos - 1) * sep) / cuantos);
                var total = cuantos * ancho + (cuantos - 1) * sep;
                var inicio = izq + (der - izq - total) / 2;
                for (var i = 0; i < cuantos; i++)
                    res.Add((new Rect(inicio + i * (ancho + sep), AltoPared + 10, ancho, 116), null));
                break;
            }
            default:
            {
                // fila de archivadores entre la sala del personal y la bóveda (aspecto original)
                const double zonaIzq = 170, zonaDer = 760;
                var ancho = Math.Min(104, (zonaDer - zonaIzq) / cuantos - 14);
                var total = cuantos * ancho + (cuantos - 1) * 14;
                var inicio = zonaIzq + (zonaDer - zonaIzq - total) / 2;
                for (var i = 0; i < cuantos; i++)
                    res.Add((new Rect(inicio + i * (ancho + 14), AltoPared + 14, ancho, 86), null));
                break;
            }
        }
        return res;
    }

    private string NombreMueble(bool mayuscula) => (_tema, mayuscula) switch
    {
        (TemaRedis, true) => "Caja",
        (TemaRedis, false) => "caja",
        (TemaNexo, true) => "Rack",
        (TemaNexo, false) => "rack",
        (_, true) => "Archivador",
        _ => "archivador"
    };

    private string TituloTema() => _tema switch
    {
        TemaRedis => "BANCOMAX · CÁMARA ACORAZADA · CACHÉ REDIS",
        TemaNexo => "BANCOMAX · CENTRO DE DESARROLLO",
        _ => "BANCOMAX · BACK-OFFICE DE LA SUCURSAL"
    };

    private string CargoJefe()
    {
        // durante un incidente habla quien está de guardia
        var linea = Hablando ? _discurso[_discursoIdx] : "";
        if (linea.Contains("jefa de seguridad")) return "JEFA DE SEGURIDAD · SOC";
        if (linea.Contains("jefe de guardia")) return "GUARDIA DE SISTEMAS";
        return CargoJefeTema();
    }

    private string CargoJefeTema() => _tema switch
    {
        TemaRedis => "JEFA DE LA CÁMARA",
        TemaNexo => "JEFE DE DESARROLLO",
        _ => "DIRECTOR DE LA SUCURSAL"
    };

    private string ColorJefe() => _tema switch
    {
        TemaRedis => "#F87171",
        TemaNexo => "#A78BFA",
        _ => "#FBBF24"
    };

    // =====================================================================
    //  Decorado
    // =====================================================================

    private void FondoTema(DrawingContext ctx)
    {
        if (_tema == TemaRedis) FondoRedis(ctx);
        else FondoNexo(ctx);
    }

    private void EquipamientoTema(DrawingContext ctx)
    {
        if (_tema == TemaRedis)
        {
            MostradorCamara(ctx);
            Expiracion(ctx);
            VentanillaEntrega(ctx);
        }
        else
        {
            MesaIntegracion(ctx);
            Papelera(ctx);
            PantallaSalida(ctx);
        }
    }

    private static SolidColorBrush B(string c, double o = 1) => new(Color.Parse(c), o);

    // ------------------------------ REDIS ------------------------------

    private void FondoRedis(DrawingContext ctx)
    {
        // suelo de placas de acero remachadas
        for (var y = AltoPared; y < AltoMundo; y += 40)
            for (var x = 0.0; x < AnchoMundo; x += 40)
            {
                var r = new Rect(x, y, 40, 40);
                ctx.FillRectangle(B(((int)(x / 40) + (int)(y / 40)) % 2 == 0 ? "#151B26" : "#181F2B"), r);
                ctx.DrawRectangle(null, new Pen(B("#0B0F17"), 1), r);
                foreach (var d in new[] { new Point(4, 4), new Point(36, 4), new Point(4, 36), new Point(36, 36) })
                    ctx.DrawEllipse(B("#2A3343"), null, r.TopLeft + d, 1.3, 1.3);
            }
        // pared acorazada
        ctx.FillRectangle(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#3F4654"), 0), new GradientStop(Color.Parse("#1F242E"), 1) }
        }, new Rect(0, 0, AnchoMundo, AltoPared));
        for (var x = 0.0; x < AnchoMundo; x += 64) ctx.DrawLine(new Pen(B("#2B313C"), 1), new Point(x, 0), new Point(x, AltoPared));
        // logo y título
        ctx.DrawRectangle(B("#991B1B"), null, new Rect(12, 10, 28, 28), 6, 6);
        TextoCentrado(ctx, "B", new Rect(12, 10, 28, 28), 18, Colors.White, Fuente);
        Texto(ctx, TituloTema(), new Point(48, 16), 13, Color.Parse("#F1F5F9"), Fuente);
        // balizas de seguridad giratorias (rojo/ámbar)
        foreach (var (bx, col) in new[] { (612.0, "#EF4444"), (790.0, "#F59E0B"), (962.0, "#EF4444") })
        {
            var brillo = 0.35 + 0.65 * Math.Abs(Math.Sin(_reloj * 3 + bx));
            ctx.DrawEllipse(B(col, 0.18 * brillo), null, new Point(bx, 24), 22, 14);
            ctx.DrawRectangle(B("#111827"), null, new Rect(bx - 7, 28, 14, 6), 2, 2);
            ctx.DrawEllipse(B(col, brillo), new Pen(B("#111827"), 1), new Point(bx, 24), 6, 6);
        }
        ctx.FillRectangle(B("#7F1D1D"), new Rect(0, AltoPared - 4, AnchoMundo, 4));
        // franjas de seguridad amarillas/negras en la base de la pared
        for (var x = 0.0; x < AnchoMundo; x += 16)
            ctx.DrawGeometry(B("#CA8A04", 0.55), null, new PolylineGeometry(new[]
            {
                new Point(x, AltoPared), new Point(x + 8, AltoPared), new Point(x + 4, AltoPared + 5), new Point(x - 4, AltoPared + 5)
            }, true));

        // haz de láseres delante de la pared de cajas
        var zonaCajas = _muebles.Count == 0 ? new Rect(548, 64, 438, 120) : _muebles.Select(m => m.Rect).Aggregate((a, b) => a.Union(b));
        var yl = zonaCajas.Bottom + 52;
        for (var i = 0; i < 3; i++)
        {
            var a = 0.18 + 0.12 * Math.Sin(_reloj * 2 + i);
            ctx.DrawLine(new Pen(B("#EF4444", a), 1.2), new Point(548, yl + i * 6), new Point(986, yl + i * 6 - 10));
        }

        // gran puerta acorazada al fondo
        var c = new Point(450, 104);
        ctx.DrawEllipse(B("#000000", 0.35), null, c + new Point(3, 4), 46, 46);
        ctx.DrawEllipse(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#9CA3AF"), 0), new GradientStop(Color.Parse("#4B5563"), 1) }
        }, new Pen(B("#1F2937"), 3), c, 46, 46);
        ctx.DrawEllipse(null, new Pen(B("#D1D5DB"), 2), c, 36, 36);
        for (var k = 0; k < 12; k++)
        {
            var a = k * Math.PI / 6;
            ctx.DrawEllipse(B("#E5E7EB"), null, c + new Point(Math.Cos(a) * 41, Math.Sin(a) * 41), 2.2, 2.2);
        }
        ctx.DrawEllipse(B("#6B7280"), new Pen(B("#E5E7EB"), 1.5), c, 14, 14);
        for (var k = 0; k < 3; k++)
        {
            var a = k * 2 * Math.PI / 3 + _reloj * 0.35;
            ctx.DrawLine(new Pen(B("#F3F4F6"), 3, lineCap: PenLineCap.Round), c, c + new Point(Math.Cos(a) * 26, Math.Sin(a) * 26));
        }
        Texto(ctx, "CÁMARA", new Point(c.X - 20, c.Y + 50), 8, Color.Parse("#9CA3AF"), Fuente);

        // puesto de vigilancia: consola con monitores de CCTV contra la pared y alfombra
        var consola = new Rect(14, AltoPared + 10, 190, 76);
        ctx.DrawRectangle(B("#1F2937"), new Pen(B("#374151"), 1.5), consola, 6, 6);
        for (var k = 0; k < 6; k++)
        {
            var m = new Rect(consola.X + 8 + (k % 3) * 60, consola.Y + 6 + (k / 3) * 32, 54, 28);
            ctx.DrawRectangle(B("#052E16"), new Pen(B("#111827"), 1.5), m, 2, 2);
            // imagen de cámara: una caja o un pasillo con ruido
            var ruido = (int)(_reloj * 6 + k) % 7 == 0;
            if (ruido) for (var j = 0; j < 6; j++) ctx.FillRectangle(B("#86EFAC", 0.25), new Rect(m.X + 3, m.Y + 3 + j * 4, m.Width - 6, 1.5));
            else
            {
                ctx.DrawRectangle(null, new Pen(B("#4ADE80", 0.6), 1), new Rect(m.X + 10 + k * 3 % 14, m.Y + 7, 16, 12), 1, 1);
                ctx.DrawLine(new Pen(B("#4ADE80", 0.4), 1), new Point(m.X + 3, m.Bottom - 5), new Point(m.Right - 3, m.Bottom - 8));
            }
            if ((int)(_reloj * 1.5 + k) % 2 == 0) ctx.DrawEllipse(B("#EF4444"), null, new Point(m.Right - 5, m.Y + 5), 1.6, 1.6);
        }
        var alfombra = new Rect(8, 150, 196, 100);
        ctx.DrawRectangle(B("#1E1B2E", 0.85), new Pen(B("#4C1D95", 0.8), 1, new DashStyle(new double[] { 4, 3 }, 0)), alfombra, 8, 8);
        Texto(ctx, "PUESTO DE VIGILANCIA", new Point(alfombra.X + 8, alfombra.Y + 5), 8, Color.Parse("#A78BFA"), Fuente);

        // montacargas blindado (por donde entran los datos nuevos)
        var mc = new Rect(300, AltoPared + 8, 84, 100);
        ctx.DrawRectangle(B("#374151"), new Pen(B("#111827"), 2), mc, 4, 4);
        ctx.DrawRectangle(B("#6B7280"), null, new Rect(mc.X + 6, mc.Y + 14, mc.Width / 2 - 7, mc.Height - 20), 2, 2);
        ctx.DrawRectangle(B("#6B7280"), null, new Rect(mc.Center.X + 1, mc.Y + 14, mc.Width / 2 - 7, mc.Height - 20), 2, 2);
        for (var k = 0; k < 4; k++)
            ctx.DrawLine(new Pen(B("#4B5563"), 1.5), new Point(mc.X + 8, mc.Y + 24 + k * 18), new Point(mc.Right - 8, mc.Y + 24 + k * 18));
        ctx.DrawRectangle(B("#111827"), null, new Rect(mc.Center.X - 14, mc.Y + 2, 28, 10), 2, 2);
        Texto(ctx, "▲ 1", new Point(mc.Center.X - 9, mc.Y + 1), 8, Color.Parse("#F59E0B"), FuenteMono);
        Texto(ctx, "MONTACARGAS BLINDADO", new Point(mc.X - 14, mc.Bottom + 3), 8, Color.Parse("#FBBF24"), Fuente);
    }

    private void MostradorCamara(DrawingContext ctx)
    {
        var r = RectMesa;
        ctx.DrawEllipse(B("#000000", 0.35), null, new Point(r.Center.X, r.Bottom + 6), r.Width / 2, 8);
        ctx.DrawRectangle(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#64748B"), 0), new GradientStop(Color.Parse("#334155"), 1) }
        }, new Pen(B("#0F172A"), 2), r, 4, 4);
        // tapete negro y cristal antibalas
        ctx.DrawRectangle(B("#0B0F17", 0.85), null, new Rect(r.X + 8, r.Y + 6, r.Width - 16, r.Height - 12), 3, 3);
        ctx.DrawRectangle(B("#93C5FD", 0.12), new Pen(B("#BFDBFE", 0.4), 1), new Rect(r.X + 4, r.Y - 16, r.Width - 8, 14), 2, 2);
        Texto(ctx, "MOSTRADOR DE LA CÁMARA", new Point(r.X + 4, r.Bottom + 4), 9, Color.Parse("#FCA5A5"), Fuente);
    }

    private void Expiracion(DrawingContext ctx)
    {
        // incinerador con reloj de arena: aquí van las claves borradas o caducadas
        var r = RectTrituradora;
        var sacudida = _triturando > 0 ? Math.Sin(_reloj * 60) * 2 * _triturando : 0;
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(sacudida, 0));
        ctx.DrawEllipse(B("#000000", 0.35), null, new Point(r.Center.X, r.Bottom + 4), r.Width / 2, 6);
        ctx.DrawRectangle(B("#292524"), new Pen(B("#57534E"), 2), r, 8, 8);
        // boca del horno
        var boca = new Rect(r.X + 10, r.Y + 34, r.Width - 20, 28);
        ctx.DrawRectangle(B("#0C0A09"), new Pen(B("#78716C"), 1.5), boca, 4, 4);
        var fuego = 0.35 + 0.65 * _triturando + 0.15 * Math.Sin(_reloj * 9);
        for (var i = 0; i < 4; i++)
        {
            var fx = boca.X + 6 + i * (boca.Width - 12) / 3.0;
            var alto = 8 + 9 * Math.Abs(Math.Sin(_reloj * 7 + i)) * Math.Clamp(fuego, 0.3, 1.3);
            ctx.DrawGeometry(B(i % 2 == 0 ? "#F97316" : "#FACC15", Math.Clamp(fuego, 0.25, 1)), null,
                new PolylineGeometry(new[] { new Point(fx - 5, boca.Bottom - 2), new Point(fx, boca.Bottom - 2 - alto), new Point(fx + 5, boca.Bottom - 2) }, true));
        }
        // reloj de arena encima
        var c = new Point(r.Center.X, r.Y + 16);
        var giro = _triturando > 0 ? _reloj * 6 : 0;
        using (ctx.PushTransform(Matrix.CreateTranslation(-c.X, -c.Y) * Matrix.CreateRotation(giro % (Math.PI * 2)) * Matrix.CreateTranslation(c.X, c.Y)))
        {
            ctx.DrawGeometry(B("#FDE68A", 0.9), new Pen(B("#A16207"), 1.2), new PolylineGeometry(new[]
            {
                c + new Point(-8, -11), c + new Point(8, -11), c + new Point(1.5, 0), c + new Point(8, 11), c + new Point(-8, 11), c + new Point(-1.5, 0)
            }, true));
            ctx.DrawLine(new Pen(B("#78350F"), 2), c + new Point(-10, -12), c + new Point(10, -12));
            ctx.DrawLine(new Pen(B("#78350F"), 2), c + new Point(-10, 12), c + new Point(10, 12));
        }
        Texto(ctx, "EXPIRACIÓN", new Point(r.X + 2, r.Bottom + 4), 9, Color.Parse("#FDBA74"), Fuente);
    }

    private void VentanillaEntrega(DrawingContext ctx)
    {
        var r = RectBandeja;
        ctx.DrawRectangle(B("#0F172A"), new Pen(B("#F87171", 0.75), 2, new DashStyle(new double[] { 5, 3 }, 0)), r, 8, 8);
        // rejilla de seguridad sobre la ventanilla
        for (var x = r.X + 10; x < r.Right - 4; x += 14)
            ctx.DrawLine(new Pen(B("#475569", 0.35), 1), new Point(x, r.Y + 2), new Point(x, r.Y + 18));
        Texto(ctx, "VENTANILLA DE ENTREGA", new Point(r.X + 12, r.Y + 5), 10, Color.Parse("#FCA5A5"), Fuente);
        if (_rotuloBandeja.Length > 0) Texto(ctx, _rotuloBandeja, new Point(r.X + 170, r.Y + 7), 8.5, Color.Parse("#94A3B8"), FuenteMono);
        if (_bandeja.Count == 0)
            Texto(ctx, "aquí se entregan las respuestas de Redis", new Point(r.X + 14, r.Center.Y + 4), 10, Color.Parse("#475569"), Fuente);
    }

    // ------------------------------ NEXO ------------------------------

    private void FondoNexo(DrawingContext ctx)
    {
        // moqueta de oficina técnica
        for (var y = AltoPared; y < AltoMundo; y += 36)
            for (var x = 0.0; x < AnchoMundo; x += 36)
            {
                ctx.FillRectangle(B(((int)(x / 36) + (int)(y / 36)) % 2 == 0 ? "#1B2333" : "#1E2738"), new Rect(x, y, 36, 36));
                ctx.FillRectangle(B("#2A3650", 0.6), new Rect(x + 17, y + 17, 2, 2));
            }
        // pared clara con pizarra de código y panel de despliegues
        ctx.FillRectangle(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#2E3A55"), 0), new GradientStop(Color.Parse("#1C2438"), 1) }
        }, new Rect(0, 0, AnchoMundo, AltoPared));
        ctx.DrawRectangle(B("#6D28D9"), null, new Rect(12, 10, 28, 28), 6, 6);
        TextoCentrado(ctx, "B", new Rect(12, 10, 28, 28), 18, Colors.White, Fuente);
        Texto(ctx, TituloTema(), new Point(48, 16), 13, Color.Parse("#EDE9FE"), Fuente);
        var pizarra = new Rect(330, 5, 250, 36);
        ctx.DrawRectangle(B("#F8FAFC"), new Pen(B("#94A3B8"), 2), pizarra, 3, 3);
        string[] codigo = { "fn transferir(origen, destino, importe) {", "  db.begin(); … db.commit();  // ✔ tests" };
        for (var i = 0; i < codigo.Length; i++)
            Texto(ctx, codigo[i], new Point(pizarra.X + 6, pizarra.Y + 3 + i * 15), 9, Color.Parse(i == 0 ? "#1D4ED8" : "#047857"), FuenteMono);
        var build = new Rect(870, 7, 116, 32);
        ctx.DrawRectangle(B("#0B1120"), new Pen(B("#334155"), 1.5), build, 4, 4);
        var ok = (int)(_reloj / 4) % 5 != 4;
        ctx.DrawEllipse(B(ok ? "#22C55E" : "#F59E0B"), null, new Point(build.X + 12, build.Center.Y), 5, 5);
        Texto(ctx, ok ? "BUILD ✔ main" : "BUILD ⟳ main", new Point(build.X + 22, build.Y + 9), 9.5, Color.Parse(ok ? "#86EFAC" : "#FDE68A"), FuenteMono);
        ctx.FillRectangle(B("#312E81"), new Rect(0, AltoPared - 4, AnchoMundo, 4));

        // máquina de café y puerta de la API (arriba a la izquierda)
        var cafe = new Rect(16, AltoPared + 12, 38, 64);
        ctx.DrawRectangle(B("#292524"), new Pen(B("#57534E"), 1.5), cafe, 4, 4);
        ctx.DrawRectangle(B("#0C4A6E"), null, new Rect(cafe.X + 6, cafe.Y + 6, 26, 12), 2, 2);
        Texto(ctx, "☕", new Point(cafe.X + 12, cafe.Y + 34), 12, Color.Parse("#FDE68A"), Fuente);
        Texto(ctx, "CAFÉ", new Point(cafe.X + 6, cafe.Bottom + 2), 8, Color.Parse("#FDE68A"), Fuente);

        var puerta = new Rect(140, AltoPared + 6, 72, 92);
        ctx.DrawRectangle(B("#1E3A8A"), new Pen(B("#93C5FD"), 2), puerta, 3, 3);
        ctx.DrawRectangle(B("#60A5FA", 0.25), null, new Rect(puerta.X + 8, puerta.Y + 10, puerta.Width - 16, 34), 2, 2);
        Texto(ctx, "{ API }", new Point(puerta.X + 12, puerta.Y + 18), 10, Color.Parse("#BFDBFE"), FuenteMono);
        ctx.DrawEllipse(B("#FBBF24"), null, new Point(puerta.Right - 10, puerta.Center.Y + 12), 3, 3);
        Texto(ctx, "PUERTA DE LA API", new Point(puerta.X - 4, puerta.Bottom + 3), 8, Color.Parse("#93C5FD"), Fuente);

        // puestos de programación (decorado): mesas con dos monitores y sillas
        for (var k = 0; k < 2; k++)
        {
            var d = new Rect(250 + k * 160, AltoPared + 64, 140, 40);
            ctx.DrawEllipse(B("#000000", 0.3), null, new Point(d.Center.X, d.Bottom + 4), d.Width / 2, 5);
            ctx.DrawRectangle(B("#475569"), new Pen(B("#1E293B"), 1.5), d, 4, 4);
            for (var m = 0; m < 2; m++)
            {
                var pant = new Rect(d.X + 14 + m * 60, d.Y - 30, 52, 32);
                ctx.DrawRectangle(B("#0F172A"), new Pen(B("#64748B"), 1.5), pant, 2, 2);
                for (var l = 0; l < 4; l++)
                {
                    var largo = 12 + (int)(l * 9 + k * 13 + m * 7 + _reloj * 2) % 26;
                    ctx.FillRectangle(B(l % 2 == 0 ? "#A78BFA" : "#34D399", 0.85), new Rect(pant.X + 4 + l % 2 * 4, pant.Y + 4 + l * 6, largo, 2.5));
                }
                ctx.FillRectangle(B("#334155"), new Rect(pant.Center.X - 3, pant.Bottom, 6, 4));
            }
            ctx.DrawEllipse(B("#1F2937"), new Pen(B("#111827"), 1), new Point(d.Center.X, d.Bottom + 14), 13, 9);
        }

        // zona de descanso: alfombra con pufs
        var alfombra = new Rect(8, 152, 190, 100);
        ctx.DrawRectangle(B("#2E1065", 0.55), new Pen(B("#7C3AED", 0.7), 1, new DashStyle(new double[] { 4, 3 }, 0)), alfombra, 14, 14);
        Texto(ctx, "ZONA DE DESCANSO", new Point(alfombra.X + 8, alfombra.Y + 5), 8, Color.Parse("#C4B5FD"), Fuente);
        foreach (var (px, py, col) in new[] { (170.0, 182.0, "#DB2777"), (176.0, 230.0, "#0891B2") })
        {
            ctx.DrawEllipse(B(col, 0.9), new Pen(B("#000000", 0.25), 1), new Point(px, py), 14, 11);
            ctx.DrawEllipse(B("#FFFFFF", 0.15), null, new Point(px - 4, py - 4), 5, 3);
        }
    }

    private void Rack(DrawingContext ctx, ArchivoVisual m)
    {
        var r = m.Rect;
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(-r.Center.X, -r.Bottom) * Matrix.CreateScale(m.Aparece, m.Aparece) * Matrix.CreateTranslation(r.Center.X, r.Bottom));
        using var __ = ctx.PushOpacity(Math.Clamp(m.Aparece, 0, 1));
        ctx.DrawEllipse(B("#000000", 0.35), null, new Point(r.Center.X, r.Bottom + 4), r.Width / 2 + 4, 6);
        var borde = m.Brillo > 0 ? new Pen(B("#A78BFA", m.Brillo), 3) : new Pen(B("#0B0F17"), 1.5);
        ctx.DrawRectangle(B("#111827"), borde, r, 3, 3);
        // unidades de servidor con LEDs que parpadean (más fichas = más unidades encendidas)
        var unidades = 7;
        var alto = (r.Height - 12) / unidades;
        var activas = Math.Clamp((int)Math.Ceiling(m.Fichas / 2.0), 1, unidades);
        for (var i = 0; i < unidades; i++)
        {
            var u = new Rect(r.X + 4, r.Y + 6 + i * alto, r.Width - 8, alto - 2);
            ctx.DrawRectangle(B("#1F2937"), new Pen(B("#374151"), 0.8), u, 1, 1);
            ctx.FillRectangle(B("#0B0F17"), new Rect(u.X + 4, u.Center.Y - 1, Math.Max(4, u.Width - 24), 2));
            var encendida = i < activas;
            var parpadeo = Math.Sin(_reloj * (5 + i) + r.X) > 0.2;
            ctx.DrawEllipse(B(encendida ? (parpadeo ? "#22C55E" : "#166534") : "#374151"), null, new Point(u.Right - 12, u.Center.Y), 1.8, 1.8);
            ctx.DrawEllipse(B(encendida && Math.Sin(_reloj * 9 + i * 2) > 0.6 ? "#38BDF8" : "#1E3A5F"), null, new Point(u.Right - 6, u.Center.Y), 1.8, 1.8);
        }
        var nombre = m.Tabla.Length > 9 ? m.Tabla[..8] + "…" : m.Tabla;
        var placa = new Rect(r.X - 6, r.Bottom + 6, r.Width + 12, 17);
        ctx.DrawRectangle(B("#1E1B4B"), new Pen(B("#A78BFA", 0.7), 1), placa, 4, 4);
        TextoCentrado(ctx, nombre, placa, 9.5, Color.Parse("#DDD6FE"), FuenteMono);
        var badge = new Rect(r.Right - 20, r.Y - 12, 28, 15);
        ctx.DrawRectangle(B("#7C3AED"), null, badge, 7, 7);
        TextoCentrado(ctx, m.Fichas > 999 ? "999+" : m.Fichas.ToString(System.Globalization.CultureInfo.InvariantCulture), badge, 9, Colors.White, Fuente);
    }

    private void MesaIntegracion(DrawingContext ctx)
    {
        var r = RectMesa;
        ctx.DrawEllipse(B("#000000", 0.3), null, new Point(r.Center.X, r.Bottom + 6), r.Width / 2, 8);
        ctx.DrawRectangle(B("#E2E8F0"), new Pen(B("#64748B"), 2), r, 6, 6);
        ctx.DrawRectangle(B("#CBD5E1"), null, new Rect(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12), 4, 4);
        // portátiles abiertos en los extremos
        foreach (var lx in new[] { r.X - 2, r.Right - 40 })
        {
            ctx.DrawRectangle(B("#1F2937"), new Pen(B("#475569"), 1), new Rect(lx, r.Y - 20, 42, 22), 2, 2);
            ctx.FillRectangle(B("#7C3AED", 0.7), new Rect(lx + 4, r.Y - 16, 34, 14));
            ctx.FillRectangle(B("#94A3B8"), new Rect(lx - 2, r.Y + 2, 46, 4));
        }
        Texto(ctx, "MESA DE INTEGRACIÓN", new Point(r.X + 4, r.Bottom + 4), 9, Color.Parse("#C4B5FD"), Fuente);
    }

    private void Papelera(DrawingContext ctx)
    {
        var r = RectTrituradora;
        var sacudida = _triturando > 0 ? Math.Sin(_reloj * 50) * 2 * _triturando : 0;
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(sacudida, 0));
        ctx.DrawEllipse(B("#000000", 0.3), null, new Point(r.Center.X, r.Bottom + 4), r.Width / 2, 6);
        // cubo de reciclaje (como el icono del escritorio)
        ctx.DrawGeometry(B("#0E7490"), new Pen(B("#164E63"), 2), new PolylineGeometry(new[]
        {
            new Point(r.X + 4, r.Y + 12), new Point(r.Right - 4, r.Y + 12), new Point(r.Right - 10, r.Bottom), new Point(r.X + 10, r.Bottom)
        }, true));
        var tapa = _triturando > 0 ? -0.5 * _triturando : 0;
        using (ctx.PushTransform(Matrix.CreateTranslation(-(r.X + 2), -(r.Y + 10)) * Matrix.CreateRotation(tapa) * Matrix.CreateTranslation(r.X + 2, r.Y + 10)))
            ctx.DrawRectangle(B("#155E75"), new Pen(B("#164E63"), 1.5), new Rect(r.X, r.Y + 4, r.Width, 9), 3, 3);
        for (var i = 0; i < 3; i++)
            ctx.DrawLine(new Pen(B("#67E8F9", 0.5), 2), new Point(r.X + 16 + i * 12, r.Y + 20), new Point(r.X + 18 + i * 10, r.Bottom - 8));
        TextoCentrado(ctx, "♻", new Rect(r.X, r.Y + 22, r.Width, 26), 18, Color.Parse("#CFFAFE"), Fuente);
        Texto(ctx, "PAPELERA DE RECICLAJE", new Point(r.X - 26, r.Bottom + 4), 8.5, Color.Parse("#67E8F9"), Fuente);
    }

    private void PantallaSalida(DrawingContext ctx)
    {
        var r = RectBandeja;
        ctx.DrawRectangle(B("#000000", 0.35), null, r.Translate(new Vector(4, 5)), 8, 8);
        ctx.DrawRectangle(B("#020617"), new Pen(B("#475569"), 4), r, 8, 8);
        // barra de título de la "terminal"
        ctx.DrawRectangle(B("#1E1B4B"), null, new Rect(r.X + 3, r.Y + 3, r.Width - 6, 18), 5, 5);
        foreach (var (i, col) in new[] { (0, "#EF4444"), (1, "#F59E0B"), (2, "#22C55E") })
            ctx.DrawEllipse(B(col), null, new Point(r.X + 12 + i * 11, r.Y + 12), 3.5, 3.5);
        Texto(ctx, "PANTALLA DE SALIDA · stdout", new Point(r.X + 48, r.Y + 5), 9.5, Color.Parse("#C4B5FD"), FuenteMono);
        if (_rotuloBandeja.Length > 0) Texto(ctx, _rotuloBandeja, new Point(r.X + 230, r.Y + 6), 8.5, Color.Parse("#94A3B8"), FuenteMono);
        if (_bandeja.Count == 0)
        {
            Texto(ctx, "$ esperando la salida de tu programa", new Point(r.X + 14, r.Y + 36), 10, Color.Parse("#475569"), FuenteMono);
            if ((int)(_reloj * 2) % 2 == 0) ctx.FillRectangle(B("#A78BFA"), new Rect(r.X + 14, r.Y + 54, 8, 13));
        }
        // pie de la pantalla
        ctx.FillRectangle(B("#334155"), new Rect(r.Center.X - 20, r.Bottom, 40, 4));
    }

    // =====================================================================
    //  Personajes
    // =====================================================================

    private static readonly Color[] Sudaderas = { Color.Parse("#7C3AED"), Color.Parse("#059669"), Color.Parse("#DB2777") };

    /// <summary>Vigilantes de seguridad (Redis) o programadores (Nexo).</summary>
    private void DibujarEmpleadoTema(DrawingContext ctx, Empleado e)
    {
        var redis = _tema == TemaRedis;
        var piel = Pieles[e.N % Pieles.Length];
        var pelo = Pelos[e.N % Pelos.Length];
        var ropa = redis ? Color.Parse("#1E3A8A") : Sudaderas[e.N % Sudaderas.Length];
        var bob = e.Andando ? Math.Abs(Math.Sin(e.Fase)) * 3 : Math.Sin(_reloj * 2 + e.N) * 1.2;
        var salto = Math.Sin(e.Salto * Math.PI) * 14 * (e.Salto > 0 ? 1 : 0);
        var temblor = e.Temblor > 0 ? Math.Sin(_reloj * 45) * 3 * e.Temblor : 0;
        var x = e.Pos.X + temblor;
        var y = e.Pos.Y - bob - salto;
        var negro = B("#111827");

        ctx.DrawEllipse(B("#000000", 0.35), null, new Point(e.Pos.X, e.Pos.Y + 2), 15, 5);
        // piernas
        var paso = e.Andando ? Math.Sin(e.Fase) * 6 : 0;
        var pantalon = B(redis ? "#172554" : "#334155");
        ctx.DrawRectangle(pantalon, null, new Rect(x - 8 + paso * 0.3, y - 16, 6, 16 + paso * 0.2), 2, 2);
        ctx.DrawRectangle(pantalon, null, new Rect(x + 2 - paso * 0.3, y - 16, 6, 16 - paso * 0.2), 2, 2);
        var zapato = B(redis ? "#020617" : "#F8FAFC");
        ctx.DrawRectangle(zapato, null, new Rect(x - 9 + paso * 0.3, y - 2, 8, 4), 2, 2);
        ctx.DrawRectangle(zapato, null, new Rect(x + 1 - paso * 0.3, y - 2, 8, 4), 2, 2);

        // capucha (programadores) detrás de la cabeza
        var cabeza = new Point(x, y - 50);
        if (!redis) ctx.DrawEllipse(new SolidColorBrush(ropa), null, cabeza + new Point(0, 6), 13, 11);

        // cuerpo
        ctx.DrawRectangle(new SolidColorBrush(ropa), new Pen(B("#000000", 0.3), 1), new Rect(x - 12, y - 40, 24, 26), 8, 8);
        if (redis)
        {
            // cinturón, hombreras y placa dorada
            ctx.FillRectangle(negro, new Rect(x - 12, y - 18, 24, 4));
            ctx.FillRectangle(B("#FBBF24"), new Rect(x - 2, y - 18, 4, 4));
            ctx.FillRectangle(B("#1E40AF"), new Rect(x - 12, y - 40, 6, 3));
            ctx.FillRectangle(B("#1E40AF"), new Rect(x + 6, y - 40, 6, 3));
            ctx.DrawGeometry(B("#FBBF24"), new Pen(B("#A16207"), 0.6), Estrella(new Point(x - 5, y - 31), 4, 1.8));
            ctx.DrawLine(new Pen(B("#93C5FD", 0.7), 1), new Point(x, y - 39), new Point(x, y - 20));
        }
        else
        {
            // bolsillo canguro y cordones de la capucha
            ctx.DrawRectangle(B("#000000", 0.18), null, new Rect(x - 8, y - 26, 16, 8), 3, 3);
            ctx.DrawLine(new Pen(B("#F8FAFC", 0.8), 1), new Point(x - 3, y - 39), new Point(x - 3, y - 31));
            ctx.DrawLine(new Pen(B("#F8FAFC", 0.8), 1), new Point(x + 3, y - 39), new Point(x + 3, y - 31));
        }

        // brazos (con portátil si un programador espera sin trabajo)
        var brazoPen = new Pen(new SolidColorBrush(ropa), 5, lineCap: PenLineCap.Round);
        var conPortatil = !redis && e.N != 0 && !e.Andando && e.Lleva.Count == 0 && Distancia(e.Pos, PosDescanso(e.N)) < 3;
        if (e.Lleva.Count > 0)
        {
            ctx.DrawLine(brazoPen, new Point(x - 11, y - 36), new Point(x - 9, y - 56));
            ctx.DrawLine(brazoPen, new Point(x + 11, y - 36), new Point(x + 9, y - 56));
        }
        else if (conPortatil)
        {
            ctx.DrawLine(brazoPen, new Point(x - 12, y - 36), new Point(x - 8, y - 26));
            ctx.DrawLine(brazoPen, new Point(x + 12, y - 36), new Point(x + 8, y - 26));
            var lap = new Rect(x - 13, y - 34, 26, 14);
            ctx.DrawRectangle(B("#CBD5E1"), new Pen(B("#64748B"), 1), lap, 2, 2);
            ctx.FillRectangle(B("#7C3AED", 0.5 + 0.3 * Math.Sin(_reloj * 3 + e.N)), new Rect(lap.X + 3, lap.Y + 2, lap.Width - 6, lap.Height - 5));
            ctx.FillRectangle(B("#94A3B8"), new Rect(lap.X - 2, lap.Bottom - 1, lap.Width + 4, 3));
        }
        else
        {
            var bal = e.Andando ? Math.Sin(e.Fase) * 4 : 0;
            ctx.DrawLine(brazoPen, new Point(x - 12, y - 36), new Point(x - 15 - bal, y - 22));
            ctx.DrawLine(brazoPen, new Point(x + 12, y - 36), new Point(x + 15 + bal, y - 22));
        }

        // cabeza
        ctx.DrawEllipse(new SolidColorBrush(piel), new Pen(B("#000000", 0.25), 1), cabeza, 11, 11);
        if (redis)
        {
            // gorra de plato con visera y emblema
            ctx.DrawRectangle(B("#172554"), new Pen(B("#020617"), 1), new Rect(cabeza.X - 12, cabeza.Y - 14, 24, 8), 3, 3);
            ctx.DrawEllipse(B("#172554"), null, cabeza + new Point(0, -13), 12, 4);
            ctx.DrawRectangle(negro, null, new Rect(cabeza.X - 11 + (e.MiraIzquierda ? -3 : 3), cabeza.Y - 7, 22, 3), 1.5, 1.5);
            ctx.DrawEllipse(B("#FBBF24"), null, cabeza + new Point(0, -10), 2.2, 2.2);
        }
        else
        {
            ctx.DrawGeometry(new SolidColorBrush(pelo), null, new PolylineGeometry(new[]
            {
                cabeza + new Point(-11, -1), cabeza + new Point(-9, -9), cabeza + new Point(-2, -12), cabeza + new Point(7, -11), cabeza + new Point(11, -4), cabeza + new Point(11, -1), cabeza + new Point(4, -6), cabeza + new Point(-5, -5)
            }, true));
            // auriculares
            ctx.DrawGeometry(null, new Pen(negro, 2.4), new PolylineGeometry(new[]
            {
                cabeza + new Point(-12, 1), cabeza + new Point(-10, -10), cabeza + new Point(0, -14), cabeza + new Point(10, -10), cabeza + new Point(12, 1)
            }, false));
            ctx.DrawRectangle(B("#EF4444"), null, new Rect(cabeza.X - 14.5, cabeza.Y - 3, 5, 8), 2, 2);
            ctx.DrawRectangle(B("#EF4444"), null, new Rect(cabeza.X + 9.5, cabeza.Y - 3, 5, 8), 2, 2);
        }
        // ojos y boca
        var parpadeo = (_reloj + e.N * 1.3) % 3.2 < 0.12;
        var dir = e.MiraIzquierda ? -2 : 2;
        if (parpadeo)
        {
            ctx.DrawLine(new Pen(negro, 1.4), cabeza + new Point(-5 + dir, 1), cabeza + new Point(-2 + dir, 1));
            ctx.DrawLine(new Pen(negro, 1.4), cabeza + new Point(2 + dir, 1), cabeza + new Point(5 + dir, 1));
        }
        else
        {
            ctx.DrawEllipse(negro, null, cabeza + new Point(-3.5 + dir, 1), 1.6, 2);
            ctx.DrawEllipse(negro, null, cabeza + new Point(3.5 + dir, 1), 1.6, 2);
        }
        var boca = e.BocadilloError
            ? new PolylineGeometry(new[] { cabeza + new Point(-3, 7), cabeza + new Point(0, 5), cabeza + new Point(3, 7) }, false)
            : new PolylineGeometry(new[] { cabeza + new Point(-3, 5), cabeza + new Point(0, 7), cabeza + new Point(3, 5) }, false);
        ctx.DrawGeometry(null, new Pen(negro, 1.2), boca);
        if (redis)
        {
            // pinganillo
            ctx.DrawEllipse(B("#020617"), null, cabeza + new Point(10.5, 1), 1.6, 1.6);
            ctx.DrawLine(new Pen(B("#020617"), 0.8), cabeza + new Point(10.5, 2), new Point(x + 9, y - 38));
        }
    }

    private static Geometry Estrella(Point c, double r, double ri)
    {
        var puntos = new List<Point>();
        for (var i = 0; i < 10; i++)
        {
            var a = -Math.PI / 2 + i * Math.PI / 5;
            var rad = i % 2 == 0 ? r : ri;
            puntos.Add(c + new Point(Math.Cos(a) * rad, Math.Sin(a) * rad));
        }
        return new PolylineGeometry(puntos, true);
    }

    /// <summary>La jefa de la cámara (Redis) o el jefe de desarrollo (Nexo).</summary>
    private void DirectorTema(DrawingContext ctx)
    {
        var redis = _tema == TemaRedis;
        var salto = Math.Sin(_directorSalto * Math.PI) * 10;
        var habla = Hablando && _letras < (_discurso.Count > _discursoIdx ? _discurso[_discursoIdx].Length : 0);
        var x = PosDirector.X;
        var y = PosDirector.Y - salto + Math.Sin(_reloj * 1.6) * 0.8;
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(-x, -PosDirector.Y) * Matrix.CreateScale(1.35, 1.35) * Matrix.CreateTranslation(x, PosDirector.Y));
        ctx.DrawEllipse(B("#000000", 0.4), null, new Point(x, PosDirector.Y + 2), 17, 5);
        var piel = redis ? Color.Parse("#F1C27D") : Color.Parse("#C68642");
        var chaqueta = B(redis ? "#111827" : "#334155");
        var pierna = B(redis ? "#111827" : "#1E3A8A");
        ctx.DrawRectangle(pierna, null, new Rect(x - 9, y - 17, 7, 17), 2, 2);
        ctx.DrawRectangle(pierna, null, new Rect(x + 2, y - 17, 7, 17), 2, 2);
        var calzado = B(redis ? "#7F1D1D" : "#F8FAFC");
        ctx.DrawRectangle(calzado, null, new Rect(x - 10, y - 2, 9, 4), 2, 2);
        ctx.DrawRectangle(calzado, null, new Rect(x + 1, y - 2, 9, 4), 2, 2);
        var c = new Point(x, y - 56);
        if (!redis) ctx.DrawEllipse(B("#0EA5E9"), null, c + new Point(0, 8), 14, 11); // capucha de la sudadera
        ctx.DrawRectangle(chaqueta, new Pen(B("#000000", 0.4), 1), new Rect(x - 14, y - 44, 28, 30), 8, 8);
        if (redis)
        {
            // blusa, cordón rojo de seguridad con tarjeta
            ctx.DrawGeometry(B("#E5E7EB"), null, new PolylineGeometry(new[] { new Point(x - 6, y - 44), new Point(x + 6, y - 44), new Point(x, y - 34) }, true));
            ctx.DrawLine(new Pen(B("#DC2626"), 1.6), new Point(x - 5, y - 44), new Point(x - 1, y - 30));
            ctx.DrawLine(new Pen(B("#DC2626"), 1.6), new Point(x + 5, y - 44), new Point(x + 1, y - 30));
            ctx.DrawRectangle(B("#F8FAFC"), new Pen(B("#991B1B"), 0.8), new Rect(x - 4, y - 31, 8, 10), 1, 1);
            ctx.FillRectangle(B("#991B1B"), new Rect(x - 3, y - 29, 6, 2));
        }
        else
        {
            // sudadera azul bajo la americana
            ctx.DrawRectangle(B("#0EA5E9"), null, new Rect(x - 6, y - 44, 12, 28), 3, 3);
            ctx.DrawLine(new Pen(B("#F8FAFC", 0.8), 1), new Point(x - 2, y - 43), new Point(x - 2, y - 35));
            ctx.DrawLine(new Pen(B("#F8FAFC", 0.8), 1), new Point(x + 2, y - 43), new Point(x + 2, y - 35));
        }
        // brazos: señala al hablar; el jefe de desarrollo sujeta su taza
        var brazo = new Pen(chaqueta, 6, lineCap: PenLineCap.Round);
        if (!redis)
        {
            ctx.DrawLine(brazo, new Point(x - 13, y - 40), new Point(x - 20, y - 30));
            ctx.DrawRectangle(B("#F8FAFC"), new Pen(B("#94A3B8"), 0.8), new Rect(x - 27, y - 38, 9, 10), 1.5, 1.5);
            ctx.DrawEllipse(null, new Pen(B("#F8FAFC"), 1.4), new Point(x - 28, y - 33), 2.5, 2.5);
            if ((int)(_reloj * 1.5) % 2 == 0) ctx.DrawLine(new Pen(B("#E2E8F0", 0.5), 1), new Point(x - 23, y - 40), new Point(x - 21, y - 46));
        }
        else ctx.DrawLine(brazo, new Point(x - 13, y - 40), new Point(x - 16, y - 24));
        if (Hablando || _directorBocadillo.Length > 0)
        {
            var g = Math.Sin(_reloj * 5) * 3;
            ctx.DrawLine(brazo, new Point(x + 13, y - 40), new Point(x + 26, y - 50 + g));
            ctx.DrawEllipse(new SolidColorBrush(piel), null, new Point(x + 27, y - 51 + g), 3.5, 3.5);
        }
        else ctx.DrawLine(brazo, new Point(x + 13, y - 40), new Point(x + 16, y - 24));

        // cabeza
        ctx.DrawEllipse(new SolidColorBrush(piel), new Pen(B("#000000", 0.25), 1), c, 12, 12);
        var negro = B("#111827");
        if (redis)
        {
            // pelo gris recogido en un moño
            ctx.DrawGeometry(B("#9CA3AF"), null, new PolylineGeometry(new[]
            {
                c + new Point(-12, 2), c + new Point(-11, -8), c + new Point(-4, -12), c + new Point(5, -12), c + new Point(11, -7), c + new Point(12, 2), c + new Point(8, -5), c + new Point(-8, -5)
            }, true));
            ctx.DrawEllipse(B("#9CA3AF"), new Pen(B("#6B7280"), 1), c + new Point(0, -15), 6, 5);
            // pinganillo
            ctx.DrawEllipse(negro, null, c + new Point(-12, 1), 1.8, 1.8);
            ctx.DrawLine(new Pen(negro, 0.8), c + new Point(-12, 2), new Point(x - 10, y - 42));
            ctx.DrawEllipse(negro, null, c + new Point(-4.5, 0.3), 1.3, 1.6);
            ctx.DrawEllipse(negro, null, c + new Point(4.5, 0.3), 1.3, 1.6);
            ctx.DrawLine(new Pen(negro, 1), c + new Point(-7, -3.5), c + new Point(-2.5, -4));
            ctx.DrawLine(new Pen(negro, 1), c + new Point(2.5, -4), c + new Point(7, -3.5));
            var abre = habla ? Math.Abs(Math.Sin(_reloj * 18)) * 3 : 0.6;
            ctx.DrawEllipse(B("#BE123C"), null, c + new Point(0, 6.5), 2.8, Math.Max(0.9, abre));
        }
        else
        {
            // pelo corto, barba y gafas redondas
            ctx.DrawGeometry(B("#3B2416"), null, new PolylineGeometry(new[]
            {
                c + new Point(-12, -1), c + new Point(-10, -9), c + new Point(-2, -13), c + new Point(8, -11), c + new Point(12, -3), c + new Point(12, -1), c + new Point(5, -7), c + new Point(-6, -6)
            }, true));
            ctx.DrawGeometry(B("#3B2416"), null, new PolylineGeometry(new[]
            {
                c + new Point(-11, 1), c + new Point(-9, 8), c + new Point(-4, 12), c + new Point(4, 12), c + new Point(9, 8), c + new Point(11, 1), c + new Point(6, 5), c + new Point(-6, 5)
            }, true));
            ctx.DrawEllipse(null, new Pen(negro, 1.2), c + new Point(-4.5, -0.5), 3.2, 3.2);
            ctx.DrawEllipse(null, new Pen(negro, 1.2), c + new Point(4.5, -0.5), 3.2, 3.2);
            ctx.DrawLine(new Pen(negro, 1), c + new Point(-1.3, -0.5), c + new Point(1.3, -0.5));
            ctx.DrawEllipse(negro, null, c + new Point(-4.5, -0.2), 1.1, 1.3);
            ctx.DrawEllipse(negro, null, c + new Point(4.5, -0.2), 1.1, 1.3);
            var abre = habla ? Math.Abs(Math.Sin(_reloj * 18)) * 3 : 0.6;
            ctx.DrawEllipse(B("#7F1D1D"), null, c + new Point(0, 7), 2.6, abre);
        }
        Texto(ctx, redis ? "JEFA DE LA CÁMARA" : "JEFE DE DESARROLLO", new Point(x + 16, PosDirector.Y - 14), 7, Color.Parse(ColorJefe()), Fuente);
    }
}
