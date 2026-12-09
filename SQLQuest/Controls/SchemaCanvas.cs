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
using Avalonia.Media.Immutable;
using SQLQuest.Models;

namespace SQLQuest.Controls;

/// <summary>
/// Visor 2D del esquema de la base de datos al estilo de un editor de nodos:
/// lienzo infinito con rejilla, nodos-tabla arrastrables, relaciones como curvas
/// bezier entre la columna FK y la PK destino, zoom con la rueda y minimapa.
/// Se dibuja entero en <see cref="Render"/> (no necesita XAML).
/// </summary>
public class SchemaCanvas : Control
{
    // ------------------------------------------------------------------
    //  Propiedades públicas
    // ------------------------------------------------------------------

    /// <summary>Esquema a dibujar. Al cambiar se conserva la posición de las tablas que ya existían.</summary>
    public static readonly StyledProperty<SchemaGraph?> GrafoProperty =
        AvaloniaProperty.Register<SchemaCanvas, SchemaGraph?>(nameof(Grafo));

    /// <summary>Nombre de la tabla seleccionada (se fija al hacer clic en un nodo). Enlace bidireccional.</summary>
    public static readonly StyledProperty<string?> TablaSeleccionadaProperty =
        AvaloniaProperty.Register<SchemaCanvas, string?>(nameof(TablaSeleccionada),
            defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    /// <summary>Número máximo de filas de ejemplo mostradas en la sección "datos" de cada nodo.</summary>
    public static readonly StyledProperty<int> FilasDatosVisiblesProperty =
        AvaloniaProperty.Register<SchemaCanvas, int>(nameof(FilasDatosVisibles), 4);

    /// <summary>Muestra u oculta el minimapa.</summary>
    public static readonly StyledProperty<bool> MostrarMinimapaProperty =
        AvaloniaProperty.Register<SchemaCanvas, bool>(nameof(MostrarMinimapa), true);

    /// <summary>Texto que se muestra cuando el grafo no tiene tablas.</summary>
    public static readonly StyledProperty<string> TextoVacioProperty =
        AvaloniaProperty.Register<SchemaCanvas, string>(nameof(TextoVacio),
            "Todavía no hay tablas · crea una con CREATE TABLE");

    public SchemaGraph? Grafo
    {
        get => GetValue(GrafoProperty);
        set => SetValue(GrafoProperty, value);
    }

    public string? TablaSeleccionada
    {
        get => GetValue(TablaSeleccionadaProperty);
        set => SetValue(TablaSeleccionadaProperty, value);
    }

    public int FilasDatosVisibles
    {
        get => GetValue(FilasDatosVisiblesProperty);
        set => SetValue(FilasDatosVisiblesProperty, value);
    }

    public bool MostrarMinimapa
    {
        get => GetValue(MostrarMinimapaProperty);
        set => SetValue(MostrarMinimapaProperty, value);
    }

    public string TextoVacio
    {
        get => GetValue(TextoVacioProperty);
        set => SetValue(TextoVacioProperty, value);
    }

    /// <summary>Doble clic sobre un nodo: el argumento es el nombre de la tabla.</summary>
    public event EventHandler<string>? TablaActivada;

    /// <summary>Zoom actual (1 = 100 %).</summary>
    public double Zoom => _zoom;

    // ------------------------------------------------------------------
    //  Constantes de diseño (unidades del mundo)
    // ------------------------------------------------------------------

    private const double MinZoom = 0.3, MaxZoom = 2.5;
    private const double HeaderH = 38, RowH = 23, PadX = 12, BodyPad = 6;
    private const double DatosLabelH = 22, DatosHeadH = 17, DatosRowH = 17, DatosPadBottom = 8;
    private const double MinW = 220, MaxW = 340, Radio = 9;
    private const double FontNombre = 14, FontCol = 12, FontTipo = 11, FontDatos = 10.5, FontMini = 9;
    private const double GapCapaX = 140, GapNodoY = 44;
    private const double MiniW = 200, MiniH = 130, MiniMargin = 14;

    private static readonly FontFamily MonoFamily = new("DejaVu Sans Mono, Consolas, Menlo, Cascadia Mono, monospace");
    private static readonly Typeface TfMono = new(MonoFamily);
    private static readonly Typeface TfMonoBold = new(MonoFamily, FontStyle.Normal, FontWeight.Bold);
    private static readonly Typeface TfHeader = new(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);
    private static readonly Typeface TfUi = new(FontFamily.Default);
    private static readonly Typeface TfUiBold = new(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);

    // Paleta
    private static readonly Color CFondo = Color.Parse("#0B1020");
    private static readonly ImmutableSolidColorBrush BFondo = new ImmutableSolidColorBrush(CFondo);
    private static readonly IPen PRejillaMenor = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#131A2E")), 1);
    private static readonly IPen PRejillaMayor = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#1C2541")), 1);
    private static readonly ImmutableSolidColorBrush BCuerpo = new ImmutableSolidColorBrush(Color.Parse("#141A2C"));
    private static readonly ImmutableSolidColorBrush BCuerpoPlan = new ImmutableSolidColorBrush(Color.Parse("#E6141A2C"));
    private static readonly ImmutableSolidColorBrush BDatos = new ImmutableSolidColorBrush(Color.Parse("#0F1424"));
    private static readonly ImmutableSolidColorBrush BFilaHover = new ImmutableSolidColorBrush(Color.Parse("#1F2A48"));
    private static readonly ImmutableSolidColorBrush BFilaRel = new ImmutableSolidColorBrush(Color.Parse("#18223B"));
    private static readonly IPen PBorde = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#2A3456")), 1.2);
    private static readonly IPen PBordeHover = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#5B6EA8")), 1.5);
    private static readonly IPen PBordeVecino = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#3F4E80")), 1.4);
    private static readonly Color CAcento = Color.Parse("#4FC3F7");
    private static readonly IPen PBordeSel = new ImmutablePen(new ImmutableSolidColorBrush(CAcento), 2.2);
    private static readonly Color CPlan = Color.Parse("#F5B942");
    private static readonly IPen PBordePlan = new ImmutablePen(new ImmutableSolidColorBrush(CPlan), 1.6,
        new ImmutableDashStyle(new double[] { 4, 3 }, 0));
    private static readonly IPen PSeparador = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#232C48")), 1);
    private static readonly ImmutableSolidColorBrush BTexto = new ImmutableSolidColorBrush(Color.Parse("#E6EAF5"));
    private static readonly ImmutableSolidColorBrush BTextoHeader = new ImmutableSolidColorBrush(Colors.White);
    private static readonly ImmutableSolidColorBrush BTextoTenue = new ImmutableSolidColorBrush(Color.Parse("#7F8AAD"));
    private static readonly ImmutableSolidColorBrush BTextoMuyTenue = new ImmutableSolidColorBrush(Color.Parse("#566082"));
    private static readonly ImmutableSolidColorBrush BDato = new ImmutableSolidColorBrush(Color.Parse("#C3CAE0"));
    private static readonly ImmutableSolidColorBrush BNull = new ImmutableSolidColorBrush(Color.Parse("#5E6788"));
    private static readonly Color COro = Color.Parse("#F7C948");
    private static readonly ImmutableSolidColorBrush BOro = new ImmutableSolidColorBrush(COro);
    private static readonly Color CCian = Color.Parse("#36D6E7");
    private static readonly ImmutableSolidColorBrush BCian = new ImmutableSolidColorBrush(CCian);
    private static readonly ImmutableSolidColorBrush BUnica = new ImmutableSolidColorBrush(Color.Parse("#B794F6"));
    private static readonly ImmutableSolidColorBrush BBadge = new ImmutableSolidColorBrush(Color.Parse("#33000000"));
    private static readonly ImmutableSolidColorBrush BHud = new ImmutableSolidColorBrush(Color.Parse("#D90E1426"));
    private static readonly IPen PHud = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#2A3456")), 1);
    private static readonly IPen PViewport = new ImmutablePen(new ImmutableSolidColorBrush(CAcento), 1.2);
    private static readonly ImmutableSolidColorBrush BViewport = new ImmutableSolidColorBrush(Color.FromArgb(28, CAcento.R, CAcento.G, CAcento.B));

    private static readonly Color[] PaletaRel =
    {
        Color.Parse("#36D6E7"), Color.Parse("#F78C6C"), Color.Parse("#C3E88D"), Color.Parse("#C792EA"),
        Color.Parse("#FFCB6B"), Color.Parse("#82AAFF"), Color.Parse("#FF5370"), Color.Parse("#89DDFF"),
    };

    // ------------------------------------------------------------------
    //  Estado interno
    // ------------------------------------------------------------------

    private sealed class Nodo
    {
        public SchemaTable Tabla = null!;
        public Point Pos;
        public double W, H;
        public double ColsTop, DatosTop;
        public int FilasDatos;
        public List<int> ColsDatos = new();
        public List<double> AnchosDatos = new();
        public bool DatosTruncados;
        public Color ColorA, ColorB;
        // Textos cacheados
        public FormattedText TxtNombre = null!;
        public FormattedText? TxtBadge;
        public FormattedText? TxtTag;
        public FormattedText? TxtDatosLabel;
        public readonly List<(FormattedText nombre, FormattedText? tipo, FormattedText? marcas)> TxtCols = new();
        public readonly List<FormattedText> TxtDatosHead = new();
        public readonly List<FormattedText[]> TxtDatos = new();
        public Rect Rect => new(Pos, new Size(W, H));
        public double CentroFila(int i) => Pos.Y + ColsTop + i * RowH + RowH / 2;
    }

    private sealed class Enlace
    {
        public SchemaRelacion Rel = null!;
        public Nodo Origen = null!, Destino = null!;
        public int FilaOrigen, FilaDestino;
        public Color Color;
        // Geometría calculada en cada render (para hit-test)
        public Point P0, C1, C2, P3;
        public double Dir0, Dir3;
    }

    private readonly List<Nodo> _nodos = new();
    private readonly List<Enlace> _enlaces = new();
    private readonly Dictionary<string, Point> _posiciones = new(StringComparer.OrdinalIgnoreCase);

    private double _zoom = 1;
    private Vector _offset = new(40, 40);
    private bool _ajustePendiente = true;

    private enum Arrastre { Ninguno, Pan, Nodo, Minimapa }
    private Arrastre _arrastre;
    private Point _ultimoPuntero;
    private Point _inicioPuntero;
    private bool _seMovio;
    private Nodo? _nodoArrastrado;
    private Nodo? _hoverNodo;
    private int _hoverFila = -1;
    private Enlace? _hoverEnlace;

    private double _charW = 7.2; // ancho de un carácter monoespaciado a FontCol
    private double _charWDatos = 6.3;

    private static Cursor? _cursorMano, _cursorMover, _cursorFlecha;

    static SchemaCanvas()
    {
        AffectsRender<SchemaCanvas>(TablaSeleccionadaProperty, MostrarMinimapaProperty, TextoVacioProperty);
        FocusableProperty.OverrideDefaultValue<SchemaCanvas>(true);
        ClipToBoundsProperty.OverrideDefaultValue<SchemaCanvas>(true);
    }

    public SchemaCanvas()
    {
        Focusable = true;
        ClipToBounds = true;
    }

    // ------------------------------------------------------------------
    //  API pública
    // ------------------------------------------------------------------

    /// <summary>Encuadra todos los nodos en la vista.</summary>
    public void AjustarVista()
    {
        if (CalcularAjuste()) InvalidateVisual();
    }

    /// <summary>Calcula zoom y desplazamiento para encuadrar; no invalida (se puede llamar desde Render).</summary>
    private bool CalcularAjuste()
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w < 10 || h < 10)
        {
            _ajustePendiente = true;
            return false;
        }
        _ajustePendiente = false;
        if (_nodos.Count == 0)
        {
            _zoom = 1;
            _offset = new Vector(40, 40);
            return true;
        }
        var b = LimitesMundo();
        const double margen = 60;
        var z = Math.Min((w - margen * 2) / Math.Max(1, b.Width), (h - margen * 2) / Math.Max(1, b.Height));
        _zoom = Math.Clamp(z, MinZoom, 1.25);
        _offset = new Vector(w / 2 - b.Center.X * _zoom, h / 2 - b.Center.Y * _zoom);
        return true;
    }

    /// <summary>Olvida la disposición manual y vuelve a colocar todas las tablas automáticamente.</summary>
    public void ReiniciarDisposicion()
    {
        _posiciones.Clear();
        foreach (var n in _nodos) n.Pos = default;
        Disponer(_nodos.ToList(), new List<Nodo>());
        GuardarPosiciones();
        AjustarVista();
    }

    /// <summary>Centra la vista en una tabla (sin cambiar el zoom).</summary>
    public void CentrarEn(string tabla)
    {
        var n = Buscar(tabla);
        if (n is null) return;
        _offset = new Vector(Bounds.Width / 2 - (n.Pos.X + n.W / 2) * _zoom,
            Bounds.Height / 2 - (n.Pos.Y + n.H / 2) * _zoom);
        InvalidateVisual();
    }

    /// <summary>Fija el zoom manteniendo el centro de la vista.</summary>
    public void FijarZoom(double zoom) =>
        ZoomEn(new Point(Bounds.Width / 2, Bounds.Height / 2), zoom);

    // ------------------------------------------------------------------
    //  Construcción del modelo visual
    // ------------------------------------------------------------------

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GrafoProperty || change.Property == FilasDatosVisiblesProperty)
        {
            Reconstruir();
        }
        else if (change.Property == TablaSeleccionadaProperty)
        {
            var n = Buscar(TablaSeleccionada);
            if (n is not null) TraerAlFrente(n);
        }
    }

    private void Reconstruir()
    {
        GuardarPosiciones();
        var habiaNodos = _nodos.Count > 0;
        _nodos.Clear();
        _enlaces.Clear();
        _hoverNodo = null;
        _hoverEnlace = null;
        _hoverFila = -1;
        _nodoArrastrado = null;
        if (_arrastre == Arrastre.Nodo) _arrastre = Arrastre.Ninguno;

        var g = Grafo;
        if (g is not null)
        {
            try
            {
                _charW = Medir("0000000000", TfMono, FontCol, BTexto).WidthIncludingTrailingWhitespace / 10;
                _charWDatos = Medir("0000000000", TfMono, FontDatos, BTexto).WidthIncludingTrailingWhitespace / 10;
            }
            catch { }

            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in g.Tablas ?? new List<SchemaTable>())
            {
                if (t is null || string.IsNullOrEmpty(t.Nombre) || !vistos.Add(t.Nombre)) continue;
                try { _nodos.Add(CrearNodo(t)); } catch { }
            }

            var colorPorDestino = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in g.Relaciones ?? new List<SchemaRelacion>())
            {
                if (r is null) continue;
                var o = Buscar(r.TablaOrigen);
                var d = Buscar(r.TablaDestino);
                if (o is null || d is null) continue;
                if (!colorPorDestino.TryGetValue(d.Tabla.Nombre, out var color))
                {
                    color = PaletaRel[colorPorDestino.Count % PaletaRel.Length];
                    colorPorDestino[d.Tabla.Nombre] = color;
                }
                _enlaces.Add(new Enlace
                {
                    Rel = r,
                    Origen = o,
                    Destino = d,
                    FilaOrigen = o.Tabla.Columnas.FindIndex(c => Igual(c.Nombre, r.ColumnaOrigen)),
                    FilaDestino = d.Tabla.Columnas.FindIndex(c => Igual(c.Nombre, r.ColumnaDestino)),
                    Color = color
                });
            }
        }

        // Conservar posiciones conocidas; colocar las nuevas.
        var fijos = new List<Nodo>();
        var nuevos = new List<Nodo>();
        foreach (var n in _nodos)
        {
            if (_posiciones.TryGetValue(n.Tabla.Nombre, out var p)) { n.Pos = p; fijos.Add(n); }
            else nuevos.Add(n);
        }
        if (nuevos.Count > 0) Disponer(nuevos, fijos);
        GuardarPosiciones();

        if (!habiaNodos && _nodos.Count > 0) _ajustePendiente = true;
        if (_ajustePendiente) CalcularAjuste();
        InvalidateVisual();
    }

    private void GuardarPosiciones()
    {
        foreach (var n in _nodos) _posiciones[n.Tabla.Nombre] = n.Pos;
    }

    private Nodo CrearNodo(SchemaTable t)
    {
        var n = new Nodo { Tabla = t };
        var tipo = (t.Tipo ?? "").ToLowerInvariant();
        (n.ColorA, n.ColorB) = t.EnConstruccion
            ? (Color.Parse("#5C4A1E"), Color.Parse("#3A2F16"))
            : tipo.StartsWith("redis")
                ? (Color.Parse("#B3261E"), Color.Parse("#6E1A16"))
                : tipo.Contains("vista")
                    ? (Color.Parse("#6A3FB5"), Color.Parse("#3F2777"))
                    : (Color.Parse("#2F5FB3"), Color.Parse("#1E3A78"));

        n.TxtNombre = Medir(t.Nombre, TfHeader, FontNombre, BTextoHeader);
        if (!t.EnConstruccion)
        {
            var filas = t.Filas < 0 ? "?" : t.Filas.ToString("N0", CultureInfo.GetCultureInfo("es-ES"));
            var unidad = tipo.StartsWith("redis") ? (t.Filas == 1 ? "elem." : "elems.") : (t.Filas == 1 ? "fila" : "filas");
            n.TxtBadge = Medir($"{filas} {unidad}", TfMono, FontMini + 0.5, BTextoHeader);
        }
        else
        {
            n.TxtTag = Medir("EN CONSTRUCCIÓN", TfUiBold, FontMini, new ImmutableSolidColorBrush(Color.Parse("#1A1405")));
        }

        // Ancho: el mayor entre cabecera y filas de columnas.
        var anchoCab = 34 + n.TxtNombre.Width + 14 + (n.TxtBadge?.Width ?? n.TxtTag?.Width ?? 0) + 16 + PadX;
        double anchoCols = 0;
        foreach (var c in t.Columnas)
        {
            var marcas = (c.NoNulo && !c.EsPk ? 3 : 0) + (c.Unica && !c.EsPk ? 3 : 0);
            var chars = Math.Min(c.Nombre.Length, 26) + Math.Min((c.Tipo ?? "").Length, 18) + marcas + 3;
            anchoCols = Math.Max(anchoCols, 32 + chars * _charW + PadX);
        }
        n.W = Math.Round(Math.Clamp(Math.Max(anchoCab, anchoCols), MinW, MaxW));

        // Filas de columnas
        var disponible = n.W - 32 - PadX;
        foreach (var c in t.Columnas)
        {
            var marcasTxt = string.Join(" ", new[] { c.NoNulo && !c.EsPk ? "NN" : null, c.Unica && !c.EsPk ? "UQ" : null }
                .Where(s => s is not null));
            var marcasChars = marcasTxt.Length == 0 ? 0 : marcasTxt.Length * (FontMini / FontCol) + 1.5;
            var tipoTxt = c.Tipo ?? "";
            var maxTotal = (int)Math.Floor(disponible / _charW) - 2 - (int)Math.Ceiling(marcasChars);
            var nombre = c.Nombre;
            var tipoMax = Math.Max(4, maxTotal - Math.Min(nombre.Length, Math.Max(8, maxTotal - tipoTxt.Length)));
            tipoTxt = Truncar(tipoTxt, Math.Max(4, Math.Min(tipoTxt.Length, tipoMax)));
            nombre = Truncar(nombre, Math.Max(6, maxTotal - tipoTxt.Length));
            n.TxtCols.Add((
                Medir(nombre, c.EsPk ? TfMonoBold : TfMono, FontCol, c.EsPk ? BOro : c.EsFk ? BCian : BTexto),
                tipoTxt.Length > 0 ? Medir(tipoTxt, TfMono, FontTipo, BTextoTenue) : null,
                marcasTxt.Length > 0 ? Medir(marcasTxt, TfUiBold, FontMini - 1, c.Unica && !c.EsPk ? BUnica : BTextoMuyTenue) : null));
        }

        n.ColsTop = HeaderH + BodyPad;
        var nFilasCols = Math.Max(1, t.Columnas.Count);
        var y = n.ColsTop + nFilasCols * RowH + BodyPad;

        // Sección de datos
        var maxDatos = Math.Clamp(FilasDatosVisibles, 0, 5);
        var muestra = t.Muestra ?? new List<string[]>();
        n.FilasDatos = t.Columnas.Count == 0 ? 0 : Math.Min(maxDatos, muestra.Count);
        n.DatosTop = y;
        if (n.FilasDatos > 0)
        {
            var anchoDisp = n.W - PadX * 2;
            double usado = 0;
            for (var ci = 0; ci < t.Columnas.Count; ci++)
            {
                var chars = Math.Min(t.Columnas[ci].Nombre.Length, 10);
                for (var fi = 0; fi < n.FilasDatos; fi++)
                {
                    var fila = muestra[fi];
                    var v = fila is not null && ci < fila.Length ? fila[ci] ?? "" : "";
                    chars = Math.Max(chars, Math.Min(v.Length, 12));
                }
                chars = Math.Max(chars, 3);
                var ancho = chars * _charWDatos;
                var gap = n.ColsDatos.Count == 0 ? 0 : 12;
                if (usado + gap + ancho > anchoDisp - (ci < t.Columnas.Count - 1 ? 14 : 0))
                {
                    var resto = anchoDisp - 14 - usado - gap;
                    if (resto >= 4 * _charWDatos)
                    {
                        n.ColsDatos.Add(ci);
                        n.AnchosDatos.Add(resto);
                    }
                    n.DatosTruncados = true;
                    break;
                }
                n.ColsDatos.Add(ci);
                n.AnchosDatos.Add(ancho);
                usado += gap + ancho;
            }

            var total = t.Filas >= 0 ? t.Filas.ToString(CultureInfo.InvariantCulture) : "?";
            n.TxtDatosLabel = Medir($"DATOS · {n.FilasDatos} de {total}", TfUiBold, FontMini, BTextoMuyTenue);
            for (var k = 0; k < n.ColsDatos.Count; k++)
            {
                var c = t.Columnas[n.ColsDatos[k]];
                var maxC = Math.Max(2, (int)Math.Floor(n.AnchosDatos[k] / _charWDatos));
                n.TxtDatosHead.Add(Medir(Truncar(c.Nombre, maxC), TfMono, FontDatos - 1,
                    c.EsPk ? BOro : c.EsFk ? BCian : BTextoMuyTenue));
            }
            for (var fi = 0; fi < n.FilasDatos; fi++)
            {
                var fila = muestra[fi] ?? Array.Empty<string>();
                var celdas = new FormattedText[n.ColsDatos.Count];
                for (var k = 0; k < n.ColsDatos.Count; k++)
                {
                    var ci = n.ColsDatos[k];
                    var c = t.Columnas[ci];
                    var v = ci < fila.Length ? fila[ci] ?? "NULL" : "";
                    var maxC = Math.Max(2, (int)Math.Floor(n.AnchosDatos[k] / _charWDatos));
                    var brush = v == "NULL" ? BNull : c.EsPk ? BOro : c.EsFk ? BCian : BDato;
                    celdas[k] = Medir(Truncar(v.Replace('\n', ' '), maxC), TfMono, FontDatos, brush);
                }
                n.TxtDatos.Add(celdas);
            }
            y += DatosLabelH + DatosHeadH + n.FilasDatos * DatosRowH + DatosPadBottom;
        }
        n.H = Math.Ceiling(y);
        return n;
    }

    // ------------------------------------------------------------------
    //  Disposición automática (capas por dependencia FK)
    // ------------------------------------------------------------------

    private void Disponer(List<Nodo> nuevos, List<Nodo> fijos)
    {
        if (nuevos.Count == 0) return;
        var conjunto = new HashSet<Nodo>(nuevos);

        // Dependencias entre todos los nodos (para calcular la capa).
        var deps = _nodos.ToDictionary(n => n, _ => new List<Nodo>());
        foreach (var e in _enlaces)
            if (e.Origen != e.Destino && !deps[e.Origen].Contains(e.Destino)) deps[e.Origen].Add(e.Destino);

        var capa = new Dictionary<Nodo, int>();
        var visitando = new HashSet<Nodo>();
        int Capa(Nodo n)
        {
            if (capa.TryGetValue(n, out var c)) return c;
            if (!visitando.Add(n)) return 0; // ciclo
            var max = -1;
            foreach (var d in deps[n]) max = Math.Max(max, Capa(d));
            visitando.Remove(n);
            capa[n] = max + 1;
            return max + 1;
        }
        foreach (var n in _nodos) Capa(n);

        var posiciones = new Dictionary<Nodo, Point>();
        var hayRelaciones = _enlaces.Any(e => e.Origen != e.Destino);
        if (!hayRelaciones)
        {
            // Rejilla tipo "masonry": columnas de ancho fijo, cada nodo a la más baja.
            var lista = _nodos.ToList();
            var ncols = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(lista.Count * 1.4)));
            var anchoCol = lista.Max(n => n.W) + 60;
            var alturas = new double[ncols];
            foreach (var n in lista)
            {
                var k = Array.IndexOf(alturas, alturas.Min());
                posiciones[n] = new Point(k * anchoCol, alturas[k]);
                alturas[k] += n.H + GapNodoY;
            }
        }
        else
        {
            var capas = _nodos.GroupBy(n => capa[n]).OrderBy(gp => gp.Key).Select(gp => gp.ToList()).ToList();
            double x = 0;
            var alturaMax = 0.0;
            var orden = new Dictionary<Nodo, double>();
            var columnas = new List<(double x, List<Nodo> nodos)>();
            foreach (var grupo in capas)
            {
                // Ordenar por baricentro de las tablas referenciadas (menos cruces).
                var ordenado = grupo
                    .OrderBy(n =>
                    {
                        var refs = deps[n].Where(orden.ContainsKey).Select(d => orden[d]).ToList();
                        var entrantes = _enlaces.Where(e => e.Destino == n && orden.ContainsKey(e.Origen)).Select(e => orden[e.Origen]);
                        refs.AddRange(entrantes);
                        return refs.Count > 0 ? refs.Average() : double.MaxValue / 2;
                    })
                    .ThenByDescending(n => _enlaces.Count(e => e.Destino == n))
                    .ThenBy(n => n.Tabla.Nombre, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                // Capas muy altas se parten en sub-columnas.
                var maxPorColumna = Math.Max(3, (int)Math.Ceiling(Math.Sqrt(_nodos.Count) * 1.2));
                for (var i = 0; i < ordenado.Count; i += maxPorColumna)
                {
                    var trozo = ordenado.Skip(i).Take(maxPorColumna).ToList();
                    double y = 0;
                    foreach (var n in trozo)
                    {
                        orden[n] = y + n.H / 2;
                        y += n.H + GapNodoY;
                    }
                    columnas.Add((x, trozo));
                    alturaMax = Math.Max(alturaMax, y - GapNodoY);
                    x += trozo.Max(n => n.W) + GapCapaX;
                }
            }
            // Centrar verticalmente cada columna respecto a la más alta.
            foreach (var (cx, nodos) in columnas)
            {
                var alto = nodos.Sum(n => n.H) + GapNodoY * (nodos.Count - 1);
                var y = (alturaMax - alto) / 2;
                foreach (var n in nodos)
                {
                    posiciones[n] = new Point(cx, Math.Round(y));
                    y += n.H + GapNodoY;
                }
            }
        }

        // Si ya hay nodos colocados por el usuario, las tablas nuevas van a la derecha de ellos.
        var desplazamiento = new Vector(0, 0);
        if (fijos.Count > 0)
        {
            var b = fijos.Select(f => f.Rect).Aggregate((a, r) => a.Union(r));
            var minNuevoX = nuevos.Min(n => posiciones[n].X);
            var minNuevoY = nuevos.Min(n => posiciones[n].Y);
            desplazamiento = new Vector(b.Right + GapCapaX - minNuevoX, b.Top - minNuevoY);
        }

        var colocados = fijos.Select(f => f.Rect).ToList();
        foreach (var n in nuevos)
        {
            var p = posiciones[n] + desplazamiento;
            var r = new Rect(p, new Size(n.W, n.H));
            var guard = 0;
            while (colocados.Any(c => c.Inflate(GapNodoY / 2).Intersects(r)) && guard++ < 400)
                r = r.Translate(new Vector(0, 24));
            n.Pos = r.Position;
            colocados.Add(r);
        }
        _ = conjunto;
    }

    // ------------------------------------------------------------------
    //  Render
    // ------------------------------------------------------------------

    public override void Render(DrawingContext ctx)
    {
        var bounds = new Rect(Bounds.Size);
        ctx.DrawRectangle(BFondo, null, bounds);
        if (bounds.Width < 2 || bounds.Height < 2) return;
        if (_ajustePendiente) CalcularAjuste();

        DibujarRejilla(ctx, bounds);

        if (_nodos.Count == 0)
        {
            var t = Medir(TextoVacio ?? "", TfUi, 14, BTextoTenue);
            ctx.DrawText(t, new Point((bounds.Width - t.Width) / 2, (bounds.Height - t.Height) / 2));
            DibujarHud(ctx, bounds);
            return;
        }

        var sel = Buscar(TablaSeleccionada);
        var foco = _hoverNodo ?? sel;
        var vecinos = new HashSet<Nodo>();
        if (foco is not null)
            foreach (var e in _enlaces)
            {
                if (e.Origen == foco) vecinos.Add(e.Destino);
                if (e.Destino == foco) vecinos.Add(e.Origen);
            }

        var mundoVisible = new Rect(-_offset.X / _zoom, -_offset.Y / _zoom, bounds.Width / _zoom, bounds.Height / _zoom)
            .Inflate(40);

        using (ctx.PushTransform(Matrix.CreateScale(_zoom, _zoom) * Matrix.CreateTranslation(_offset.X, _offset.Y)))
        {
            // Enlaces: primero los atenuados, luego los resaltados encima.
            foreach (var e in _enlaces) CalcularGeometria(e);
            var resaltados = new List<Enlace>();
            foreach (var e in _enlaces)
            {
                if (EsResaltado(e, foco)) { resaltados.Add(e); continue; }
                DibujarEnlace(ctx, e, foco is null ? 1.0 : 0.45, false);
            }

            foreach (var n in _nodos)
            {
                if (!n.Rect.Intersects(mundoVisible)) continue;
                DibujarNodo(ctx, n, n == sel, n == _hoverNodo, vecinos.Contains(n));
            }

            // Los enlaces resaltados se dibujan sobre los nodos para que se lean siempre.
            foreach (var e in resaltados) DibujarEnlace(ctx, e, 1.0, true);
        }

        if (MostrarMinimapa && bounds.Width > 520 && bounds.Height > 320) DibujarMinimapa(ctx, bounds);
        DibujarHud(ctx, bounds);
    }

    private bool EsResaltado(Enlace e, Nodo? foco)
    {
        if (e == _hoverEnlace) return true;
        if (_hoverNodo is not null && _hoverFila >= 0)
            return (e.Origen == _hoverNodo && e.FilaOrigen == _hoverFila) ||
                   (e.Destino == _hoverNodo && e.FilaDestino == _hoverFila);
        return foco is not null && (e.Origen == foco || e.Destino == foco);
    }

    private void DibujarRejilla(DrawingContext ctx, Rect bounds)
    {
        const double paso = 24;
        var pasoPx = paso * _zoom;
        var mayorPx = pasoPx * 5;

        if (pasoPx >= 9)
            DibujarLineas(ctx, bounds, pasoPx, PRejillaMenor);
        DibujarLineas(ctx, bounds, mayorPx, PRejillaMayor);

    }

    private void DibujarLineas(DrawingContext ctx, Rect bounds, double paso, IPen pen)
    {
        var x0 = _offset.X % paso;
        if (x0 < 0) x0 += paso;
        for (var x = x0; x < bounds.Width; x += paso)
            ctx.DrawLine(pen, new Point(Math.Round(x) + 0.5, 0), new Point(Math.Round(x) + 0.5, bounds.Height));
        var y0 = _offset.Y % paso;
        if (y0 < 0) y0 += paso;
        for (var y = y0; y < bounds.Height; y += paso)
            ctx.DrawLine(pen, new Point(0, Math.Round(y) + 0.5), new Point(bounds.Width, Math.Round(y) + 0.5));
    }

    private void DibujarNodo(DrawingContext ctx, Nodo n, bool seleccionado, bool hover, bool vecino)
    {
        var t = n.Tabla;
        var r = n.Rect;
        var plan = t.EnConstruccion;

        // Sombra + cuerpo
        var sombra = seleccionado
            ? new BoxShadows(new BoxShadow { OffsetY = 0, Blur = 22, Spread = 1, Color = Color.FromArgb(110, CAcento.R, CAcento.G, CAcento.B) })
            : new BoxShadows(new BoxShadow { OffsetY = 6, Blur = 18, Color = Color.FromArgb(hover ? (byte)170 : (byte)130, 0, 0, 0) });
        ctx.DrawRectangle(plan ? BCuerpoPlan : BCuerpo, null, new RoundedRect(r, Radio), sombra);

        // Cabecera con degradado
        var cab = new Rect(r.X, r.Y, r.Width, HeaderH);
        var grad = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Aclarar(n.ColorA, hover ? 0.12 : 0), 0),
                new GradientStop(Aclarar(n.ColorB, hover ? 0.12 : 0), 1)
            }
        };
        ctx.DrawRectangle(grad, null, new RoundedRect(cab, new CornerRadius(Radio, Radio, 0, 0)));
        if (plan)
        {
            // Franjas diagonales de "obra".
            using (ctx.PushClip(new RoundedRect(cab, new CornerRadius(Radio, Radio, 0, 0))))
            {
                var franja = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(40, CPlan.R, CPlan.G, CPlan.B)), 6);
                for (var x = cab.X - HeaderH; x < cab.Right; x += 18)
                    ctx.DrawLine(franja, new Point(x, cab.Bottom), new Point(x + HeaderH, cab.Y));
            }
        }
        ctx.DrawLine(new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(70, 0, 0, 0)), 1),
            new Point(r.X, cab.Bottom - 0.5), new Point(r.Right, cab.Bottom - 0.5));

        // Icono por tipo
        DibujarIconoTipo(ctx, (t.Tipo ?? "").ToLowerInvariant(), new Point(r.X + PadX + 8, r.Y + HeaderH / 2));

        // Nombre + insignia
        var derechaCab = r.Right - PadX;
        FormattedText? insignia = n.TxtBadge ?? n.TxtTag;
        if (insignia is not null)
        {
            var bw = insignia.Width + 12;
            var bh = insignia.Height + 4;
            var br = new Rect(derechaCab - bw, r.Y + (HeaderH - bh) / 2, bw, bh);
            ctx.DrawRectangle(plan ? new ImmutableSolidColorBrush(CPlan) : BBadge, null, new RoundedRect(br, bh / 2));
            ctx.DrawText(insignia, new Point(br.X + 6, br.Y + 2));
            derechaCab = br.X - 8;
        }
        using (ctx.PushClip(new Rect(r.X + 32, r.Y, Math.Max(0, derechaCab - r.X - 32), HeaderH)))
            ctx.DrawText(n.TxtNombre, new Point(r.X + 32, r.Y + (HeaderH - n.TxtNombre.Height) / 2));

        // Filas de columnas
        if (t.Columnas.Count == 0)
        {
            var vacio = Medir(plan ? "(define las columnas…)" : "(sin columnas)", TfMono, FontTipo, BTextoMuyTenue);
            ctx.DrawText(vacio, new Point(r.X + PadX, r.Y + n.ColsTop + (RowH - vacio.Height) / 2));
        }
        for (var i = 0; i < t.Columnas.Count; i++)
        {
            var c = t.Columnas[i];
            var y = r.Y + n.ColsTop + i * RowH;
            var fila = new Rect(r.X + 1, y, r.Width - 2, RowH);
            if (hover && _hoverFila == i)
                ctx.DrawRectangle(BFilaHover, null, fila);
            else if (FilaRelacionadaConFoco(n, i))
                ctx.DrawRectangle(BFilaRel, null, fila);

            var cy = y + RowH / 2;
            if (c.EsPk) DibujarLlave(ctx, new Point(r.X + PadX + 8, cy), BOro);
            else if (c.EsFk) DibujarEslabon(ctx, new Point(r.X + PadX + 8, cy), BCian);
            else ctx.DrawEllipse(BTextoMuyTenue, null, new Point(r.X + PadX + 8, cy), 1.6, 1.6);

            var (txtNombre, txtTipo, txtMarcas) = n.TxtCols[i];
            ctx.DrawText(txtNombre, new Point(r.X + 32, cy - txtNombre.Height / 2));
            var xm = r.X + 32 + txtNombre.WidthIncludingTrailingWhitespace + 6;
            if (txtMarcas is not null)
            {
                var mr = new Rect(xm, cy - txtMarcas.Height / 2 - 1, txtMarcas.Width + 6, txtMarcas.Height + 2);
                ctx.DrawRectangle(null, new ImmutablePen(txtMarcas.Width > 0 ? (c.Unica && !c.EsPk ? BUnica : BTextoMuyTenue) : BTextoMuyTenue, 0.8),
                    new RoundedRect(mr, 3));
                ctx.DrawText(txtMarcas, new Point(mr.X + 3, mr.Y + 1));
            }
            if (txtTipo is not null)
                ctx.DrawText(txtTipo, new Point(r.Right - PadX - txtTipo.Width, cy - txtTipo.Height / 2));
        }

        // Sección de datos
        if (n.FilasDatos > 0)
        {
            var dy = r.Y + n.DatosTop;
            var datosRect = new Rect(r.X, dy, r.Width, r.Bottom - dy);
            ctx.DrawRectangle(BDatos, null, new RoundedRect(datosRect, new CornerRadius(0, 0, Radio, Radio)));
            ctx.DrawLine(PSeparador, new Point(r.X, dy + 0.5), new Point(r.Right, dy + 0.5));
            if (n.TxtDatosLabel is not null)
            {
                DibujarIconoDatos(ctx, new Point(r.X + PadX + 4, dy + DatosLabelH / 2 + 1));
                ctx.DrawText(n.TxtDatosLabel, new Point(r.X + PadX + 14, dy + (DatosLabelH - n.TxtDatosLabel.Height) / 2 + 1));
            }
            var yh = dy + DatosLabelH;
            var x = r.X + PadX;
            for (var k = 0; k < n.TxtDatosHead.Count; k++)
            {
                ctx.DrawText(n.TxtDatosHead[k], new Point(x, yh + (DatosHeadH - n.TxtDatosHead[k].Height) / 2));
                x += n.AnchosDatos[k] + 12;
            }
            ctx.DrawLine(PSeparador, new Point(r.X + PadX, yh + DatosHeadH - 0.5), new Point(r.Right - PadX, yh + DatosHeadH - 0.5));
            for (var fi = 0; fi < n.TxtDatos.Count; fi++)
            {
                var yr = yh + DatosHeadH + fi * DatosRowH;
                x = r.X + PadX;
                var celdas = n.TxtDatos[fi];
                for (var k = 0; k < celdas.Length; k++)
                {
                    ctx.DrawText(celdas[k], new Point(x, yr + (DatosRowH - celdas[k].Height) / 2));
                    x += n.AnchosDatos[k] + 12;
                }
            }
            if (n.DatosTruncados)
            {
                var mas = Medir("›", TfUiBold, 13, BTextoMuyTenue);
                ctx.DrawText(mas, new Point(r.Right - PadX - mas.Width + 2, yh + DatosHeadH + (n.TxtDatos.Count * DatosRowH - mas.Height) / 2));
            }
        }

        // Borde
        var borde = seleccionado ? PBordeSel : plan ? PBordePlan : hover ? PBordeHover : vecino ? PBordeVecino : PBorde;
        ctx.DrawRectangle(null, borde, new RoundedRect(r, Radio));
        if (seleccionado && plan)
            ctx.DrawRectangle(null, PBordePlan, new RoundedRect(r.Inflate(3), Radio + 3));
    }

    private bool FilaRelacionadaConFoco(Nodo n, int fila)
    {
        if (_hoverNodo is null || _hoverFila < 0) return false;
        foreach (var e in _enlaces)
        {
            if (e.Origen == _hoverNodo && e.FilaOrigen == _hoverFila && e.Destino == n && e.FilaDestino == fila) return true;
            if (e.Destino == _hoverNodo && e.FilaDestino == _hoverFila && e.Origen == n && e.FilaOrigen == fila) return true;
        }
        return false;
    }

    private void CalcularGeometria(Enlace e)
    {
        var o = e.Origen;
        var d = e.Destino;
        var y0 = e.FilaOrigen >= 0 ? o.CentroFila(e.FilaOrigen) : o.Pos.Y + HeaderH / 2;
        var y3 = e.FilaDestino >= 0 ? d.CentroFila(e.FilaDestino) : d.Pos.Y + HeaderH / 2;

        if (o == d)
        {
            // Autorreferencia: bucle por la derecha.
            e.P0 = new Point(o.Pos.X + o.W, y0);
            e.P3 = new Point(o.Pos.X + o.W, y3);
            e.Dir0 = 1;
            e.Dir3 = 1;
            var ext = 70 + Math.Abs(y3 - y0) * 0.25;
            e.C1 = new Point(e.P0.X + ext, y0);
            e.C2 = new Point(e.P3.X + ext, y3);
            return;
        }

        var oc = o.Pos.X + o.W / 2;
        var dc = d.Pos.X + d.W / 2;
        double x0, x3;
        if (o.Pos.X + o.W + 30 < d.Pos.X)
        {
            x0 = o.Pos.X + o.W; x3 = d.Pos.X; e.Dir0 = 1; e.Dir3 = -1;
        }
        else if (d.Pos.X + d.W + 30 < o.Pos.X)
        {
            x0 = o.Pos.X; x3 = d.Pos.X + d.W; e.Dir0 = -1; e.Dir3 = 1;
        }
        else if (oc <= dc)
        {
            // Solapados en horizontal: salir y entrar por el mismo lado (izquierda).
            x0 = o.Pos.X; x3 = d.Pos.X; e.Dir0 = -1; e.Dir3 = -1;
        }
        else
        {
            x0 = o.Pos.X + o.W; x3 = d.Pos.X + d.W; e.Dir0 = 1; e.Dir3 = 1;
        }
        e.P0 = new Point(x0, y0);
        e.P3 = new Point(x3, y3);
        double fuerza;
        if (e.Dir0 == e.Dir3)
            fuerza = 50 + Math.Abs(x3 - x0) + Math.Abs(y3 - y0) * 0.1;
        else
            fuerza = Math.Clamp(Math.Abs(x3 - x0) * 0.5, 40, 220);
        var f0 = e.Dir0 == e.Dir3 ? (e.Dir0 > 0 ? Math.Max(x0, x3) - x0 + 60 : x0 - Math.Min(x0, x3) + 60) : fuerza;
        var f3 = e.Dir0 == e.Dir3 ? (e.Dir3 > 0 ? Math.Max(x0, x3) - x3 + 60 : x3 - Math.Min(x0, x3) + 60) : fuerza;
        e.C1 = new Point(x0 + e.Dir0 * f0, y0);
        e.C2 = new Point(x3 + e.Dir3 * f3, y3);
    }

    private void DibujarEnlace(DrawingContext ctx, Enlace e, double opacidad, bool resaltado)
    {
        var c = e.Color;
        var alpha = (byte)Math.Clamp(255 * opacidad * (resaltado ? 1 : 0.8), 0, 255);
        var color = Color.FromArgb(alpha, c.R, c.G, c.B);
        var brush = new ImmutableSolidColorBrush(color);
        var grosor = resaltado ? 2.6 : 1.8;

        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(e.P0, false);
            g.CubicBezierTo(e.C1, e.C2, e.P3);
            g.EndFigure(false);
        }
        if (resaltado)
            ctx.DrawGeometry(null, new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(60, c.R, c.G, c.B)), 8,
                lineCap: PenLineCap.Round), geo);
        var plan = e.Origen.Tabla.EnConstruccion || e.Destino.Tabla.EnConstruccion;
        ctx.DrawGeometry(null, new ImmutablePen(brush, grosor, plan ? new ImmutableDashStyle(new double[] { 3, 2.5 }, 0) : null,
            PenLineCap.Round), geo);

        // Pata de gallo (lado "muchos", la FK) y barra (lado "uno", la PK).
        var pen = new ImmutablePen(brush, resaltado ? 2 : 1.5, lineCap: PenLineCap.Round);
        var d0 = e.Dir0;
        var apex = new Point(e.P0.X + d0 * 18, e.P0.Y);
        ctx.DrawLine(pen, apex, new Point(e.P0.X + d0 * 7, e.P0.Y - 5.5));
        ctx.DrawLine(pen, apex, new Point(e.P0.X + d0 * 7, e.P0.Y + 5.5));
        var d3 = e.Dir3;
        ctx.DrawLine(pen, new Point(e.P3.X + d3 * 11, e.P3.Y - 5.5), new Point(e.P3.X + d3 * 11, e.P3.Y + 5.5));

        // Sockets
        var borde = new ImmutablePen(new ImmutableSolidColorBrush(CFondo), 1.6);
        var rad = resaltado ? 5 : 4.2;
        ctx.DrawEllipse(brush, borde, e.P0, rad, rad);
        ctx.DrawEllipse(brush, borde, e.P3, rad, rad);
    }

    private static void DibujarLlave(DrawingContext ctx, Point c, IImmutableBrush brush)
    {
        var pen = new ImmutablePen(brush, 1.6, lineCap: PenLineCap.Round);
        var anillo = new Point(c.X - 3, c.Y);
        ctx.DrawEllipse(null, pen, anillo, 3, 3);
        ctx.DrawLine(pen, new Point(c.X, c.Y), new Point(c.X + 6, c.Y));
        ctx.DrawLine(pen, new Point(c.X + 4, c.Y), new Point(c.X + 4, c.Y + 3));
        ctx.DrawLine(pen, new Point(c.X + 6, c.Y), new Point(c.X + 6, c.Y + 2.5));
    }

    private static void DibujarEslabon(DrawingContext ctx, Point c, IImmutableBrush brush)
    {
        var pen = new ImmutablePen(brush, 1.5);
        ctx.DrawRectangle(null, pen, new RoundedRect(new Rect(c.X - 6.5, c.Y - 2.8, 7, 5.6), 2.8));
        ctx.DrawRectangle(null, pen, new RoundedRect(new Rect(c.X - 0.5, c.Y - 2.8, 7, 5.6), 2.8));
    }

    private static void DibujarIconoDatos(DrawingContext ctx, Point c)
    {
        var pen = new ImmutablePen(BTextoMuyTenue, 1.1);
        ctx.DrawEllipse(null, pen, new Point(c.X, c.Y - 3), 4, 1.6);
        ctx.DrawLine(pen, new Point(c.X - 4, c.Y - 3), new Point(c.X - 4, c.Y + 3));
        ctx.DrawLine(pen, new Point(c.X + 4, c.Y - 3), new Point(c.X + 4, c.Y + 3));
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(c.X - 4, c.Y + 3), false);
            g.ArcTo(new Point(c.X + 4, c.Y + 3), new Size(4, 1.6), 0, false, SweepDirection.CounterClockwise);
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, pen, geo);
    }

    private static void DibujarIconoTipo(DrawingContext ctx, string tipo, Point c)
    {
        var brush = new ImmutableSolidColorBrush(Color.FromArgb(230, 255, 255, 255));
        var pen = new ImmutablePen(brush, 1.4);
        if (tipo.StartsWith("redis"))
        {
            // Pila de rombos (capas de memoria clave-valor).
            for (var i = 0; i < 3; i++)
            {
                var y = c.Y - 4 + i * 4;
                var geo = new StreamGeometry();
                using (var g = geo.Open())
                {
                    g.BeginFigure(new Point(c.X - 7, y), i == 0);
                    g.LineTo(new Point(c.X, y - 3));
                    g.LineTo(new Point(c.X + 7, y));
                    g.LineTo(new Point(c.X, y + 3));
                    g.EndFigure(true);
                }
                ctx.DrawGeometry(i == 0 ? new ImmutableSolidColorBrush(Color.FromArgb(70, 255, 255, 255)) : null, pen, geo);
            }
        }
        else if (tipo.Contains("vista"))
        {
            // Ojo
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(c.X - 7.5, c.Y), false);
                g.QuadraticBezierTo(new Point(c.X, c.Y - 8), new Point(c.X + 7.5, c.Y));
                g.QuadraticBezierTo(new Point(c.X, c.Y + 8), new Point(c.X - 7.5, c.Y));
                g.EndFigure(true);
            }
            ctx.DrawGeometry(null, pen, geo);
            ctx.DrawEllipse(brush, null, c, 2.4, 2.4);
        }
        else
        {
            // Rejilla de tabla
            var r = new Rect(c.X - 7, c.Y - 6, 14, 12);
            ctx.DrawRectangle(new ImmutableSolidColorBrush(Color.FromArgb(40, 255, 255, 255)), pen, new RoundedRect(r, 2));
            ctx.DrawLine(pen, new Point(r.X, c.Y - 2), new Point(r.Right, c.Y - 2));
            ctx.DrawLine(pen, new Point(r.X, c.Y + 2), new Point(r.Right, c.Y + 2));
            ctx.DrawLine(pen, new Point(c.X - 1.5, c.Y - 2), new Point(c.X - 1.5, r.Bottom));
        }
    }

    private void DibujarHud(DrawingContext ctx, Rect bounds)
    {
        var zoomTxt = Medir($"{Math.Round(_zoom * 100)} %", TfMonoBold, 11, BTexto);
        var ayuda = Medir("Arrastra para mover · rueda = zoom · doble clic = encuadrar", TfUi, 11, BTextoTenue);
        var leyenda = new[]
        {
            Medir("PK", TfUiBold, 10, BOro), Medir("FK", TfUiBold, 10, BCian),
            Medir("NN no nulo", TfUi, 10, BTextoTenue), Medir("UQ único", TfUi, 10, BUnica),
        };
        var anchoLeyenda = leyenda.Sum(l => l.Width) + 16 * 2 + 18 * 3 + 8;
        var mostrarAyuda = bounds.Width > 640;
        var ancho = 12 + zoomTxt.Width + 12 + (mostrarAyuda ? ayuda.Width + 14 : 0) + anchoLeyenda + 10;
        var alto = 28.0;
        var rect = new Rect(12, bounds.Height - alto - 12, ancho, alto);
        ctx.DrawRectangle(BHud, PHud, new RoundedRect(rect, 8));
        var x = rect.X + 12;
        var cy = rect.Y + alto / 2;
        ctx.DrawText(zoomTxt, new Point(x, cy - zoomTxt.Height / 2));
        x += zoomTxt.Width + 12;
        ctx.DrawLine(PHud, new Point(x - 6, rect.Y + 6), new Point(x - 6, rect.Bottom - 6));
        if (mostrarAyuda)
        {
            ctx.DrawText(ayuda, new Point(x, cy - ayuda.Height / 2));
            x += ayuda.Width + 14;
            ctx.DrawLine(PHud, new Point(x - 7, rect.Y + 6), new Point(x - 7, rect.Bottom - 6));
        }
        DibujarLlave(ctx, new Point(x + 6, cy), BOro);
        x += 16;
        ctx.DrawText(leyenda[0], new Point(x, cy - leyenda[0].Height / 2));
        x += leyenda[0].Width + 18;
        DibujarEslabon(ctx, new Point(x + 6, cy), BCian);
        x += 16;
        ctx.DrawText(leyenda[1], new Point(x, cy - leyenda[1].Height / 2));
        x += leyenda[1].Width + 18;
        ctx.DrawText(leyenda[2], new Point(x, cy - leyenda[2].Height / 2));
        x += leyenda[2].Width + 18;
        ctx.DrawText(leyenda[3], new Point(x, cy - leyenda[3].Height / 2));
    }

    private Rect RectMinimapa(Rect bounds) =>
        new(bounds.Width - MiniW - MiniMargin, bounds.Height - MiniH - MiniMargin, MiniW, MiniH);

    /// <summary>Transformación mundo → minimapa: (escala, origen-mundo, rect-minimapa).</summary>
    private (double escala, Point origen, Rect mini) TransformMinimapa(Rect bounds)
    {
        var mini = RectMinimapa(bounds);
        var vista = new Rect(-_offset.X / _zoom, -_offset.Y / _zoom, bounds.Width / _zoom, bounds.Height / _zoom);
        var mundo = LimitesMundo().Inflate(80).Union(vista);
        var esc = Math.Min((mini.Width - 12) / mundo.Width, (mini.Height - 12) / mundo.Height);
        var origen = new Point(mundo.Center.X - (mini.Width / 2) / esc, mundo.Center.Y - (mini.Height / 2) / esc);
        return (esc, origen, mini);
    }

    private void DibujarMinimapa(DrawingContext ctx, Rect bounds)
    {
        var (esc, origen, mini) = TransformMinimapa(bounds);
        ctx.DrawRectangle(BHud, PHud, new RoundedRect(mini, 8));
        using (ctx.PushClip(new RoundedRect(mini.Deflate(1), 7)))
        {
            Point A(Point p) => new(mini.X + (p.X - origen.X) * esc, mini.Y + (p.Y - origen.Y) * esc);
            var sel = Buscar(TablaSeleccionada);
            foreach (var e in _enlaces)
            {
                if (e.Origen == e.Destino) continue;
                ctx.DrawLine(new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(90, e.Color.R, e.Color.G, e.Color.B)), 1),
                    A(e.Origen.Rect.Center), A(e.Destino.Rect.Center));
            }
            foreach (var n in _nodos)
            {
                var p = A(n.Pos);
                var r = new Rect(p, new Size(Math.Max(2, n.W * esc), Math.Max(2, n.H * esc)));
                ctx.DrawRectangle(new ImmutableSolidColorBrush(Color.FromArgb(200, n.ColorA.R, n.ColorA.G, n.ColorA.B)),
                    n == sel ? new ImmutablePen(new ImmutableSolidColorBrush(CAcento), 1) : null, new RoundedRect(r, 1.5));
            }
            var vista = new Rect(-_offset.X / _zoom, -_offset.Y / _zoom, bounds.Width / _zoom, bounds.Height / _zoom);
            var vp = new Rect(A(vista.TopLeft), A(vista.BottomRight));
            ctx.DrawRectangle(BViewport, PViewport, new RoundedRect(vp, 2));
        }
    }

    // ------------------------------------------------------------------
    //  Interacción
    // ------------------------------------------------------------------

    private Point AMundo(Point pantalla) => new((pantalla.X - _offset.X) / _zoom, (pantalla.Y - _offset.Y) / _zoom);

    private Nodo? NodoEn(Point mundo)
    {
        for (var i = _nodos.Count - 1; i >= 0; i--)
            if (_nodos[i].Rect.Contains(mundo)) return _nodos[i];
        return null;
    }

    private Enlace? EnlaceEn(Point mundo)
    {
        var tol = 6 / _zoom;
        Enlace? mejor = null;
        var mejorD = tol;
        foreach (var e in _enlaces)
        {
            var prev = e.P0;
            for (var i = 1; i <= 24; i++)
            {
                var p = Bezier(e.P0, e.C1, e.C2, e.P3, i / 24.0);
                var d = DistanciaSegmento(mundo, prev, p);
                if (d < mejorD) { mejorD = d; mejor = e; }
                prev = p;
            }
        }
        return mejor;
    }

    private bool EnMinimapa(Point p) =>
        MostrarMinimapa && _nodos.Count > 0 && Bounds.Width > 520 && Bounds.Height > 320 &&
        RectMinimapa(new Rect(Bounds.Size)).Contains(p);

    private void CentrarDesdeMinimapa(Point p)
    {
        var bounds = new Rect(Bounds.Size);
        var (esc, origen, mini) = TransformMinimapa(bounds);
        var mundo = new Point(origen.X + (p.X - mini.X) / esc, origen.Y + (p.Y - mini.Y) / esc);
        _offset = new Vector(bounds.Width / 2 - mundo.X * _zoom, bounds.Height / 2 - mundo.Y * _zoom);
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var punto = e.GetPosition(this);
        var props = e.GetCurrentPoint(this).Properties;
        _ultimoPuntero = punto;
        _inicioPuntero = punto;
        _seMovio = false;

        if (props.IsMiddleButtonPressed || props.IsRightButtonPressed)
        {
            IniciarArrastre(Arrastre.Pan, e);
            return;
        }
        if (!props.IsLeftButtonPressed) return;

        if (EnMinimapa(punto))
        {
            CentrarDesdeMinimapa(punto);
            IniciarArrastre(Arrastre.Minimapa, e);
            return;
        }

        var nodo = NodoEn(AMundo(punto));
        if (nodo is not null)
        {
            TraerAlFrente(nodo);
            if (!Igual(TablaSeleccionada, nodo.Tabla.Nombre)) TablaSeleccionada = nodo.Tabla.Nombre;
            if (e.ClickCount >= 2)
            {
                TablaActivada?.Invoke(this, nodo.Tabla.Nombre);
                e.Handled = true;
                return;
            }
            _nodoArrastrado = nodo;
            IniciarArrastre(Arrastre.Nodo, e);
            return;
        }

        if (e.ClickCount >= 2)
        {
            AjustarVista();
            e.Handled = true;
            return;
        }
        IniciarArrastre(Arrastre.Pan, e);
    }

    private void IniciarArrastre(Arrastre tipo, PointerEventArgs e)
    {
        _arrastre = tipo;
        e.Pointer.Capture(this);
        e.Handled = true;
        ActualizarCursor();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var punto = e.GetPosition(this);
        var delta = punto - _ultimoPuntero;
        _ultimoPuntero = punto;
        if (Math.Abs(punto.X - _inicioPuntero.X) + Math.Abs(punto.Y - _inicioPuntero.Y) > 3) _seMovio = true;

        switch (_arrastre)
        {
            case Arrastre.Pan:
                _offset += delta;
                InvalidateVisual();
                return;
            case Arrastre.Nodo when _nodoArrastrado is not null:
                _nodoArrastrado.Pos += delta / _zoom;
                _posiciones[_nodoArrastrado.Tabla.Nombre] = _nodoArrastrado.Pos;
                InvalidateVisual();
                return;
            case Arrastre.Minimapa:
                CentrarDesdeMinimapa(punto);
                return;
        }

        // Hover
        Nodo? nodo = null;
        var fila = -1;
        Enlace? enlace = null;
        if (!EnMinimapa(punto))
        {
            var mundo = AMundo(punto);
            nodo = NodoEn(mundo);
            if (nodo is not null)
            {
                var rel = mundo.Y - nodo.Pos.Y - nodo.ColsTop;
                if (rel >= 0 && rel < nodo.Tabla.Columnas.Count * RowH) fila = (int)(rel / RowH);
            }
            else
            {
                enlace = EnlaceEn(mundo);
            }
        }
        if (nodo != _hoverNodo || fila != _hoverFila || enlace != _hoverEnlace)
        {
            _hoverNodo = nodo;
            _hoverFila = fila;
            _hoverEnlace = enlace;
            ToolTip.SetTip(this, enlace is not null
                ? $"{enlace.Rel.TablaOrigen}.{enlace.Rel.ColumnaOrigen} → {enlace.Rel.TablaDestino}.{enlace.Rel.ColumnaDestino}"
                : null);
            ActualizarCursor();
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var eraPan = _arrastre == Arrastre.Pan;
        if (_arrastre != Arrastre.Ninguno)
        {
            if (eraPan && !_seMovio && e.InitialPressMouseButton == MouseButton.Left)
                TablaSeleccionada = null; // clic en vacío: deseleccionar
            if (_arrastre == Arrastre.Nodo) GuardarPosiciones();
            _arrastre = Arrastre.Ninguno;
            _nodoArrastrado = null;
            e.Pointer.Capture(null);
            e.Handled = true;
            ActualizarCursor();
            InvalidateVisual();
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _arrastre = Arrastre.Ninguno;
        _nodoArrastrado = null;
        ActualizarCursor();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_arrastre == Arrastre.Ninguno && (_hoverNodo is not null || _hoverEnlace is not null))
        {
            _hoverNodo = null;
            _hoverEnlace = null;
            _hoverFila = -1;
            InvalidateVisual();
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var factor = Math.Pow(1.15, e.Delta.Y);
        ZoomEn(e.GetPosition(this), _zoom * factor);
        e.Handled = true;
    }

    private void ZoomEn(Point pantalla, double zoomNuevo)
    {
        zoomNuevo = Math.Clamp(zoomNuevo, MinZoom, MaxZoom);
        if (Math.Abs(zoomNuevo - _zoom) < 1e-6) return;
        var mundo = AMundo(pantalla);
        _zoom = zoomNuevo;
        _offset = new Vector(pantalla.X - mundo.X * _zoom, pantalla.Y - mundo.Y * _zoom);
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        const double paso = 60;
        var centro = new Point(Bounds.Width / 2, Bounds.Height / 2);
        switch (e.Key)
        {
            case Key.Left: _offset += new Vector(paso, 0); break;
            case Key.Right: _offset += new Vector(-paso, 0); break;
            case Key.Up: _offset += new Vector(0, paso); break;
            case Key.Down: _offset += new Vector(0, -paso); break;
            case Key.Add or Key.OemPlus: ZoomEn(centro, _zoom * 1.2); break;
            case Key.Subtract or Key.OemMinus: ZoomEn(centro, _zoom / 1.2); break;
            case Key.Home or Key.F or Key.D0 or Key.NumPad0: AjustarVista(); break;
            case Key.Enter when TablaSeleccionada is not null:
                TablaActivada?.Invoke(this, TablaSeleccionada);
                break;
            case Key.Escape: TablaSeleccionada = null; break;
            default: return;
        }
        e.Handled = true;
        InvalidateVisual();
    }

    private void ActualizarCursor()
    {
        try
        {
            _cursorMano ??= new Cursor(StandardCursorType.Hand);
            _cursorMover ??= new Cursor(StandardCursorType.SizeAll);
            _cursorFlecha ??= new Cursor(StandardCursorType.Arrow);
            Cursor = _arrastre switch
            {
                Arrastre.Pan or Arrastre.Nodo => _cursorMover,
                _ when _hoverNodo is not null || _hoverEnlace is not null => _cursorMano,
                _ => _cursorFlecha
            };
        }
        catch
        {
            // Sin plataforma de cursores (p. ej. render sin cabeza).
        }
    }

    // ------------------------------------------------------------------
    //  Utilidades
    // ------------------------------------------------------------------

    private void TraerAlFrente(Nodo n)
    {
        if (_nodos.Count > 0 && _nodos[^1] == n) return;
        _nodos.Remove(n);
        _nodos.Add(n);
        InvalidateVisual();
    }

    private Nodo? Buscar(string? nombre) =>
        nombre is null ? null : _nodos.FirstOrDefault(n => Igual(n.Tabla.Nombre, nombre));

    private Rect LimitesMundo()
    {
        if (_nodos.Count == 0) return new Rect(0, 0, 1, 1);
        var r = _nodos[0].Rect;
        foreach (var n in _nodos) r = r.Union(n.Rect);
        return r;
    }

    private static FormattedText Medir(string texto, Typeface tf, double tam, IBrush brush) =>
        new(texto ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, tf, tam, brush);

    private static string Truncar(string s, int max)
    {
        s ??= "";
        if (max <= 1) return s.Length > 0 ? "…" : "";
        return s.Length <= max ? s : s[..(max - 1)] + "…";
    }

    private static bool Igual(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static Color Aclarar(Color c, double k) =>
        k <= 0 ? c : Color.FromRgb((byte)(c.R + (255 - c.R) * k), (byte)(c.G + (255 - c.G) * k), (byte)(c.B + (255 - c.B) * k));

    private static Point Bezier(Point p0, Point p1, Point p2, Point p3, double t)
    {
        var u = 1 - t;
        var a = u * u * u; var b = 3 * u * u * t; var c = 3 * u * t * t; var d = t * t * t;
        return new Point(a * p0.X + b * p1.X + c * p2.X + d * p3.X, a * p0.Y + b * p1.Y + c * p2.Y + d * p3.Y);
    }

    private static double DistanciaSegmento(Point p, Point a, Point b)
    {
        var ab = b - a;
        var len2 = ab.X * ab.X + ab.Y * ab.Y;
        var t = len2 < 1e-9 ? 0 : Math.Clamp(((p.X - a.X) * ab.X + (p.Y - a.Y) * ab.Y) / len2, 0, 1);
        var q = new Point(a.X + ab.X * t, a.Y + ab.Y * t);
        var d = p - q;
        return Math.Sqrt(d.X * d.X + d.Y * d.Y);
    }
}
