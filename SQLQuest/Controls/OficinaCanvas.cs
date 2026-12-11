// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using SQLQuest.Services.Oficina;

namespace SQLQuest.Controls;

/// <summary>
/// La oficina de BANCOMAX vista desde arriba: archivadores (tablas) con fichas (filas), mesa de trabajo,
/// trituradora, bandeja de salida y empleados animados que representan cada sentencia SQL ejecutada
/// con los datos reales que leyó o cambió el motor.
/// </summary>
public sealed partial class OficinaCanvas : Control
{
    // ============================ API pública ============================

    public static readonly StyledProperty<PlanOficina?> PlanProperty =
        AvaloniaProperty.Register<OficinaCanvas, PlanOficina?>(nameof(Plan));

    public PlanOficina? Plan
    {
        get => GetValue(PlanProperty);
        set => SetValue(PlanProperty, value);
    }

    public static readonly StyledProperty<IList<string>?> DiscursoProperty =
        AvaloniaProperty.Register<OficinaCanvas, IList<string>?>(nameof(Discurso));

    /// <summary>
    /// Lo que el director de la sucursal explica al empezar la misión (como el jefe de los juegos de oficina).
    /// Se muestra en un cuadro de diálogo: clic para avanzar, botón «Saltar» para cerrarlo.
    /// </summary>
    public IList<string>? Discurso
    {
        get => GetValue(DiscursoProperty);
        set => SetValue(DiscursoProperty, value);
    }

    /// <summary>True mientras el director está hablando (el resto de la oficina espera).</summary>
    public bool Hablando => _discurso.Count > 0 && _discursoIdx < _discurso.Count;

    /// <summary>El director comenta algo (aciertos, errores, consejos) con un bocadillo de unos segundos.</summary>
    public void DirectorDice(string texto, bool error = false)
    {
        // si los empleados están trabajando, el director espera a que terminen para comentar
        if (_actual is not null || _cola.Count > 0)
        {
            _reaccionPendiente = (texto, error);
            return;
        }
        _directorBocadillo = texto;
        _directorError = error;
        _directorBocadilloVida = 7;
        _directorSalto = error ? 0 : 1;
        Asegurar();
    }

    /// <summary>Los empleados aún están representando algo (incluido el sello del veredicto).</summary>
    public bool Animando => _actual is not null || _cola.Count > 0;

    private TaskCompletionSource? _finAnimacion;

    /// <summary>
    /// Se completa cuando la oficina termina todo lo que tiene en cola. Si no está en pantalla (otra pestaña, otra
    /// página) no anima, así que se completa en el acto. La usa la misión para no saltar a la pantalla de resultados
    /// a mitad de la animación de la última sentencia.
    /// </summary>
    public Task EsperarFinAnimacionAsync()
    {
        if (!Animando || VisualRoot is null) return Task.CompletedTask;
        return (_finAnimacion ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
    }

    private void AvisarFinAnimacion()
    {
        var t = _finAnimacion;
        _finAnimacion = null;
        t?.TrySetResult();
    }

    /// <summary>Vuelve a escuchar la explicación del director.</summary>
    public void RepetirDiscurso()
    {
        if (Discurso is { Count: > 0 } d) IniciarDiscurso(d);
    }

    /// <summary>Cierra el discurso del director.</summary>
    public void SaltarDiscurso()
    {
        _discursoIdx = _discurso.Count;
        DiscursoAcabado();
    }

    public event Action? DiscursoTerminado;

    /// <summary>Multiplicador de velocidad (1, 2, 4…).</summary>
    public double Velocidad { get; set; } = 1.0;

    public bool Pausado { get; private set; }

    /// <summary>Se dispara cuando cambia el texto de estado («Escena 2/4 · SELECT…»).</summary>
    public event Action<string>? EstadoCambiado;
    /// <summary>La tabla que el visor en tiempo real debe mostrar (se emite al empezar cada escena y al terminar).</summary>
    public event Action<VistaTabla?>? VisorCambio;

    public void Reproducir() { Pausado = false; _pasoAPaso = false; Asegurar(); }
    public void Pausar() { Pausado = true; }

    /// <summary>Avanza hasta el final de la escena actual y se detiene.</summary>
    public void Paso()
    {
        Pausado = false;
        _pasoAPaso = true;
        Asegurar();
    }

    /// <summary>Repite la animación del último plan.</summary>
    public void Repetir()
    {
        if (Plan is { } p) Construir(p);
        Reproducir();
    }

    // ============================ mundo ============================

    private const double AnchoMundo = 1000;
    private const double AltoMundo = 360;
    private const double AltoPared = 46;

    // distribución de la planta: depende del tema (banco / redis / nexo), ver AplicarTema()
    private Point PuntoDescanso = new(40, 222);
    private Point PuntoPuerta = new(40, 330);
    private Rect RectMesa = new(370, 205, 210, 62);
    private Point PuntoMesa = new(475, 292);
    private Rect RectTrituradora = new(660, 200, 64, 74);
    private Point PuntoTrituradora = new(692, 294);
    private Rect RectBandeja = new(770, 192, 214, 160);
    private Point PuntoBandeja = new(756, 330);
    // rejilla de la bandeja de salida: columnas, separación y desplazamiento vertical de la primera fila
    private int _colsBandeja = 3;
    private double _pasoBandejaX = 66, _pasoBandejaY = 28, _offBandejaY = 40;

    private static readonly Color[] Camisas = { Color.Parse("#3B82F6"), Color.Parse("#10B981"), Color.Parse("#F59E0B") };
    private static readonly Color[] Pieles = { Color.Parse("#F1C27D"), Color.Parse("#C68642"), Color.Parse("#FFDBAC") };
    private static readonly Color[] Pelos = { Color.Parse("#3B2416"), Color.Parse("#111827"), Color.Parse("#7C2D12") };

    private sealed class Empleado
    {
        public int N;
        public Point Pos;
        public Point Desde;
        public Point Hasta;
        public bool Andando;
        public double Fase;
        public string Bocadillo = "";
        public bool BocadilloError;
        public double Salto;
        public double Temblor;
        public bool MiraIzquierda;
        public readonly List<Ficha> Lleva = new();
    }

    private sealed class Ficha
    {
        public Point Pos;
        public Point Desde;
        public Point Hasta;
        public string Texto = "";
        public Color Color = Color.Parse("#F8FAFC");
        public double Alfa = 1;
        public double Escala = 1;
        public bool Volando;
        public bool Visible = true;
        public Empleado? Portador;
    }

    private sealed class ArchivoVisual
    {
        public string Tabla = "";
        /// <summary>Redis: tipo de la clave (la caja de seguridad lleva su etiqueta). Vacío en SQL.</summary>
        public string Tipo = "";
        public Rect Rect;
        public int Fichas;
        public double Aparece = 1;   // 0..1 al crear / retirar
        public double Brillo;        // destello
        public bool Existe = true;
        /// <summary>Dónde se coloca el empleado para usarlo (si es null, delante del mueble).</summary>
        public Point? FrenteFijo;
        public Point Frente => FrenteFijo ?? new Point(Rect.Center.X, Rect.Bottom + 26);
        public Point Boca => new(Rect.Center.X, Rect.Top + 8);
    }

    // ---- director de la sucursal ----
    private Point PosDirector = new(118, 350);
    private readonly List<string> _discurso = new();
    private int _discursoIdx;
    private double _letras;
    private string _directorBocadillo = "";
    private bool _directorError;
    private double _directorBocadilloVida;
    private double _directorSalto;
    private (string Texto, bool Error)? _reaccionPendiente;
    private Rect _botonSaltar;

    private void IniciarDiscurso(IList<string> d)
    {
        _discurso.Clear();
        _discurso.AddRange(d.Where(x => !string.IsNullOrWhiteSpace(x)));
        _discursoIdx = 0;
        _letras = 0;
        _directorBocadillo = "";
        Asegurar();
        InvalidateVisual();
    }

    protected override void OnPointerPressed(Avalonia.Input.PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var p = AMundo(e.GetPosition(this));
        if (!Hablando)
        {
            var m = _muebles.FirstOrDefault(x => x.Existe && x.Rect.Inflate(new Thickness(4, 14, 4, 26)).Contains(p));
            if (m is not null && Plan is { } plan && Planificador.VistaEstado(m.Tabla, plan.Despues, null, "Estado actual (pulsaste su archivador)") is { } v)
            {
                m.Brillo = 1;
                VisorCambio?.Invoke(v);
                e.Handled = true;
            }
            return;
        }
        if (_botonSaltar.Contains(p)) { SaltarDiscurso(); e.Handled = true; return; }
        var actual = _discurso[_discursoIdx];
        if (_letras < actual.Length) _letras = actual.Length;          // primer clic: muestra la frase entera
        else
        {
            _discursoIdx++;
            _letras = 0;
            if (!Hablando) DiscursoAcabado();
        }
        e.Handled = true;
        InvalidateVisual();
    }

    private double _escalaVista = 1, _oxVista, _oyVista;
    private Point AMundo(Point p) => new((p.X - _oxVista) / _escalaVista, (p.Y - _oyVista) / _escalaVista);

    private readonly List<Empleado> _empleados = new();
    private readonly List<Ficha> _fichas = new();
    private readonly List<Ficha> _bandeja = new();
    private readonly List<ArchivoVisual> _muebles = new();
    private readonly List<(Point P, double Vida, double Vx, double Vy, Color C)> _particulas = new();
    private double _triturando;
    private double _sello;
    private string _rotuloBandeja = "";
    private bool? _veredicto;
    private double _veredictoAnim;

    // ============================ línea de tiempo ============================

    private sealed class PasoAnim
    {
        public double Duracion;
        public Action? Inicio;
        public Action<double>? Avance;
        public Action? Fin;
        public bool FinDeEscena;
        public string Etiqueta = "";
    }

    private readonly Queue<PasoAnim> _cola = new();
    private PasoAnim? _actual;
    private double _t;
    private bool _pasoAPaso;
    private readonly DispatcherTimer _timer;
    private DateTime _ultimoTick = DateTime.Now;
    private double _reloj;
    private int _escenaActual;
    private int _totalEscenas;

    public OficinaCanvas()
    {
        ClipToBounds = true;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => Tick());
        AplicarTema();
        for (var i = 0; i < 3; i++)
            _empleados.Add(new Empleado { N = i, Pos = PosDescanso(i) });
    }

    static OficinaCanvas()
    {
        AffectsRender<OficinaCanvas>(PlanProperty, TemaProperty);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TemaProperty)
        {
            CambioDeTema();
            return;
        }
        if (change.Property == DiscursoProperty && change.NewValue is IList<string> { Count: > 0 } d)
        {
            // al volver de la Guía, el Manual o el Entorno la vista es nueva pero el discurso es el mismo:
            // no se repite (para volver a oírlo está «Repetir»)
            if (_discursosVistos.TryGetValue(d, out _)) return;
            _discursoEnCurso = d; // se marca como visto al terminar: si se sale a mitad, al volver se oye entero
            IniciarDiscurso(d);
            return;
        }
        if (change.Property == PlanProperty && change.NewValue is PlanOficina p)
        {
            if (_planConstruido == p.Version && _veredictoConstruido == p.Aprobado) return;
            if (_planConstruido != p.Version && _planesAnimados.TryGetValue(p, out _))
            {
                // plan ya animado en otra vista (se volvió de la Guía…): solo su estado final, sin repetir la animación
                Construir(new PlanOficina { Antes = p.Despues, Despues = p.Despues, Version = p.Version, Aprobado = p.Aprobado });
                return;
            }
            _planesAnimados.AddOrUpdate(p, Visto);
            if (_planConstruido == p.Version)
            {
                // mismo plan: solo llegó el veredicto de los objetivos
                _veredictoConstruido = p.Aprobado;
                Encolar(new PasoAnim { Duracion = 0.01, Inicio = () => Veredicto(p.Aprobado) });
                Asegurar();
                return;
            }
            Construir(p);
            Reproducir();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _ultimoTick = DateTime.Now;
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
        AvisarFinAnimacion(); // fuera de pantalla ya no anima: nadie debe quedarse esperando
    }

    private void Asegurar()
    {
        if (!_timer.IsEnabled && VisualRoot is not null) _timer.Start();
    }

    private void Tick()
    {
        var ahora = DateTime.Now;
        var dt = Math.Min(0.1, (ahora - _ultimoTick).TotalSeconds);
        _ultimoTick = ahora;
        Avanzar(dt, true);
    }

    /// <summary>Avanza el tiempo de la oficina a mano (pruebas automáticas sin ventana).</summary>
    public void SimularTiempo(double segundos)
    {
        while (segundos > 0)
        {
            var dt = Math.Min(0.05, segundos);
            segundos -= dt;
            Avanzar(dt, false);
        }
        _ultimoTick = DateTime.Now;
    }

    private void Avanzar(double dt, bool redibujar)
    {
        try { TickSeguro(dt); }
        catch (Exception ex)
        {
            // un paso defectuoso nunca debe congelar la oficina: se descarta y se sigue
            Console.Error.WriteLine("[Oficina] " + ex);
            _actual = null;
        }
    }

    private void TickSeguro(double dt)
    {
        _reloj += dt;
        if (Hablando) _letras += dt * 55;
        else if (!Pausado) AvanzarCola(dt * Velocidad);
        _directorBocadilloVida = Math.Max(0, _directorBocadilloVida - dt);
        _directorSalto = Math.Max(0, _directorSalto - dt * 2.2);
        if (_directorBocadilloVida <= 0) _directorBocadillo = "";
        Ambiente(dt);
        InvalidateVisual();
    }

    private void AvanzarCola(double dt)
    {
        while (dt > 0)
        {
            if (_actual is null)
            {
                if (_cola.Count == 0)
                {
                    if (_reaccionPendiente is { } r) { _reaccionPendiente = null; DirectorDice(r.Texto, r.Error); }
                    AvisarFinAnimacion();
                    return;
                }
                _actual = _cola.Dequeue();
                _t = 0;
                _actual.Inicio?.Invoke();
                if (_actual.Etiqueta.Length > 0) EstadoCambiado?.Invoke(_actual.Etiqueta);
            }
            var resto = _actual.Duracion - _t;
            var usa = Math.Min(resto, dt);
            _t += usa;
            dt -= usa;
            _actual.Avance?.Invoke(_actual.Duracion <= 0 ? 1 : Math.Clamp(_t / _actual.Duracion, 0, 1));
            if (_t >= _actual.Duracion - 1e-9)
            {
                _actual.Avance?.Invoke(1);
                _actual.Fin?.Invoke();
                var finEscena = _actual.FinDeEscena;
                _actual = null;
                if (finEscena && _pasoAPaso) { Pausado = true; return; }
            }
        }
    }

    private void Ambiente(double dt)
    {
        foreach (var e in _empleados)
        {
            if (e.Andando) e.Fase += dt * Velocidad * 14;
            e.Salto = Math.Max(0, e.Salto - dt * 2.5);
            e.Temblor = Math.Max(0, e.Temblor - dt * 1.5);
        }
        foreach (var m in _muebles) m.Brillo = Math.Max(0, m.Brillo - dt * 1.4);
        _triturando = Math.Max(0, _triturando - dt * 1.2);
        _sello = Math.Max(0, _sello - dt * 1.6);
        _veredictoAnim = Math.Min(1, _veredictoAnim + dt * 2.5);
        for (var i = _particulas.Count - 1; i >= 0; i--)
        {
            var p = _particulas[i];
            p.Vida -= dt;
            p.P = new Point(p.P.X + p.Vx * dt, p.P.Y + p.Vy * dt);
            p.Vy += 160 * dt;
            if (p.Vida <= 0) _particulas.RemoveAt(i);
            else _particulas[i] = p;
        }
    }

    // ============================ construcción del plan ============================

    private int _planConstruido = -1;
    private bool? _veredictoConstruido;

    // Lo que ya se ha enseñado, por objeto: el ViewModel (y sus planes y discursos) sobrevive a la vista, que se
    // crea de nuevo cada vez que se vuelve a la misión; sin esto la oficina nueva repetía discurso y animación.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PlanOficina, object> _planesAnimados = new();
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IList<string>, object> _discursosVistos = new();
    private static readonly object Visto = new();
    private IList<string>? _discursoEnCurso;

    /// <summary>El director acabó (o se saltó) el discurso de la propiedad Discurso: ya no se repite al volver.</summary>
    private void DiscursoAcabado()
    {
        if (_discursoEnCurso is { } d) _discursosVistos.AddOrUpdate(d, Visto);
        _discursoEnCurso = null;
        DiscursoTerminado?.Invoke();
    }

    private void Construir(PlanOficina plan)
    {
        _planConstruido = plan.Version;
        _veredictoConstruido = plan.Aprobado;
        _cola.Clear();
        _actual = null;
        _reaccionPendiente = null;
        _fichas.Clear();
        _particulas.Clear();
        _veredicto = null;
        foreach (var e in _empleados)
        {
            e.Lleva.Clear();
            e.Bocadillo = "";
            e.Andando = false;
            e.Pos = PosDescanso(e.N);
        }

        // archivadores: todas las tablas que existen antes o después (las nuevas aparecen al crearlas)
        _muebles.Clear();
        var nombres = plan.Antes.Archivadores.Select(a => a.Tabla)
            .Concat(plan.Despues.Archivadores.Select(a => a.Tabla))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(Instantanea.TablasMax).ToList();
        // cada tema coloca sus muebles a su manera (fila de archivadores, pared de cajas, racks)
        var huecos = DisponerMuebles(nombres.Count);
        for (var i = 0; i < nombres.Count; i++)
        {
            var antes = plan.Antes.Buscar(nombres[i]);
            _muebles.Add(new ArchivoVisual
            {
                Tabla = nombres[i],
                Tipo = (antes ?? plan.Despues.Buscar(nombres[i]))?.Tipo ?? "",
                Rect = huecos[i].Rect,
                FrenteFijo = huecos[i].Frente,
                Fichas = antes?.Total ?? 0,
                Existe = antes is not null,
                Aparece = antes is not null ? 1 : 0
            });
        }

        _totalEscenas = plan.Escenas.Count;
        _escenaActual = 0;
        if (plan.Escenas.Count == 0)
        {
            EstadoCambiado?.Invoke(_muebles.Count == 0 ? "Oficina vacía: crea tu primera tabla" : "Oficina lista · escribe SQL en la consola o en el editor");
            VisorCambio?.Invoke(plan.Despues.Archivadores.Count == 0 ? null
                : Planificador.VistaEstado(plan.Despues.Archivadores[0].Tabla, plan.Despues, null, "Estado actual · pulsa un archivador de la oficina para ver otra tabla"));
            if (plan.Aprobado is not null) Veredicto(plan.Aprobado);
            InvalidateVisual();
            return;
        }

        foreach (var esc in plan.Escenas)
        {
            _escenaActual++;
            var etiqueta = $"Escena {_escenaActual}/{_totalEscenas} · {Titulo(esc)}";
            var vista = Planificador.VistaDeEscena(esc, plan);
            if (vista is not null) Encolar(new PasoAnim { Duracion = 0.01, Inicio = () => VisorCambio?.Invoke(vista) });
            switch (esc.Tipo)
            {
                case TipoEscena.Consulta: GuionConsulta(esc, plan, etiqueta); break;
                case TipoEscena.Insercion: GuionInsercion(esc, etiqueta); break;
                case TipoEscena.Actualizacion: GuionActualizacion(esc, etiqueta); break;
                case TipoEscena.Borrado: GuionBorrado(esc, etiqueta); break;
                case TipoEscena.CrearTabla: GuionCrear(esc, etiqueta); break;
                case TipoEscena.BorrarTabla: GuionRetirar(esc, etiqueta); break;
                case TipoEscena.Error: GuionError(esc, etiqueta); break;
                default: GuionHablar(esc, etiqueta); break;
            }
        }

        // al final: contadores exactos y todos a descansar
        Encolar(new PasoAnim
        {
            Duracion = 0.01,
            Inicio = () =>
            {
                foreach (var m in _muebles)
                {
                    var d = plan.Despues.Buscar(m.Tabla);
                    m.Existe = d is not null;
                    m.Aparece = d is not null ? 1 : 0;
                    if (d is not null) m.Fichas = d.Total;
                }
            }
        });
        Volver(_empleados.ToArray());
        var ultimaTabla = plan.Escenas.LastOrDefault(e => e.Tipo is not (TipoEscena.Consulta or TipoEscena.Error or TipoEscena.Otra or TipoEscena.Transaccion) && e.Tablas.Count > 0)?.Tablas[0];
        Encolar(new PasoAnim
        {
            Duracion = 0.01, FinDeEscena = true, Etiqueta = $"Fin · {_totalEscenas} sentencia(s) representadas",
            Inicio = () =>
            {
                if (plan.Aprobado is not null) Veredicto(plan.Aprobado);
                // tras un cambio, el visor enseña cómo quedó la tabla (lo nuevo y lo cambiado sigue marcado)
                if (ultimaTabla is not null && Planificador.VistaEstado(ultimaTabla, plan.Despues, plan.Antes, "Estado final de la tabla") is { } fin)
                    VisorCambio?.Invoke(fin);
            }
        });
    }

    private string Titulo(Escena e) =>
        e.Tablas.Count > 0 && e.Sentencia.Length > 0 && BuscarMueble(e.Tablas[0]) is { Tipo.Length: > 0 }
            ? e.Sentencia.Split(' ', 2)[0].ToUpperInvariant() + " " + string.Join(", ", e.Tablas)   // Redis: el comando real
            : TituloSql(e);

    private static string TituloSql(Escena e) => e.Tipo switch
    {
        TipoEscena.Consulta => "SELECT " + string.Join(", ", e.Tablas),
        TipoEscena.Insercion => "INSERT en " + string.Join(", ", e.Tablas),
        TipoEscena.Actualizacion => "UPDATE " + string.Join(", ", e.Tablas),
        TipoEscena.Borrado => "DELETE en " + string.Join(", ", e.Tablas),
        TipoEscena.CrearTabla => "CREATE TABLE " + string.Join(", ", e.Tablas),
        TipoEscena.BorrarTabla => "DROP TABLE " + string.Join(", ", e.Tablas),
        TipoEscena.AlterarTabla => "ALTER TABLE " + string.Join(", ", e.Tablas),
        TipoEscena.Transaccion => "Transacción",
        TipoEscena.Error => "Error del motor",
        _ => e.Bocadillo
    };

    // ---------- guiones ----------

    private void GuionConsulta(Escena esc, PlanOficina plan, string etiqueta)
    {
        var tablas = esc.Tablas.Where(t => BuscarMueble(t) is not null).Take(3).ToList();
        var jefe = _empleados[0];
        Hablar(jefe, esc.Bocadillo, 0.9, etiqueta);
        if (tablas.Count == 0)
        {
            // SELECT sin tablas (SELECT 1+1, funciones…): el empleado lo calcula en la mesa
            Mover(0.0, (jefe, PuntoMesa));
            Resultado(esc, PuntoMesa + new Point(-60, -40));
            return;
        }

        // 1) cada empleado va a un archivador
        var equipo = tablas.Select((t, i) => (Emp: _empleados[i], Mueble: BuscarMueble(t)!)).ToList();
        Mover(0, equipo.Select(x => (x.Emp, x.Mueble.Frente + new Point(x.Emp.N * 6, 0))).ToArray());

        // 2) sacan las fichas (máximo 8 por tabla para que se lean)
        var fichasPorEmp = new Dictionary<Empleado, List<(Ficha F, bool Pasa)>>();
        Encolar(new PasoAnim
        {
            Duracion = 0.45,
            Inicio = () =>
            {
                foreach (var (emp, mueble) in equipo)
                {
                    var arch = plan.Antes.Buscar(mueble.Tabla);
                    var lista = new List<(Ficha, bool)>();
                    if (arch is not null)
                    {
                        esc.Aceptadas.TryGetValue(arch.Tabla, out var ok);
                        for (var i = 0; i < Math.Min(8, arch.Filas.Count); i++)
                        {
                            var f = NuevaFicha(TextoFila(arch.Filas[i]), mueble.Boca);
                            lista.Add((f, ok is null || ok.Contains(i)));
                        }
                    }
                    fichasPorEmp[emp] = lista;
                    mueble.Brillo = 1;
                    foreach (var (f, _) in lista) Volar(f, ManoDe(emp, emp.Lleva.Count), emp);
                }
            },
            Avance = p => ActualizarVuelos(p)
        });

        // 3) a la mesa de trabajo
        Mover(0, equipo.Select((x, i) => (x.Emp, PuntoMesa + new Point((i - (equipo.Count - 1) / 2.0) * 46, 0))).ToArray());

        // 4) extienden las fichas sobre la mesa
        Encolar(new PasoAnim
        {
            Duracion = 0.45,
            Inicio = () =>
            {
                var k = 0;
                foreach (var (emp, _) in equipo)
                {
                    foreach (var f in emp.Lleva.ToList())
                    {
                        Soltar(emp, f);
                        Volar(f, PuestoMesa(k++), null);
                    }
                }
            },
            Avance = p => ActualizarVuelos(p)
        });

        // 5) filtro / join / agrupación
        if (esc.FiltroExacto)
        {
            var rechazadas = new List<Ficha>();
            Encolar(new PasoAnim
            {
                Duracion = 0.6,
                Inicio = () =>
                {
                    jefe.Bocadillo = esc.Bocadillo;
                    foreach (var (f, pasa) in fichasPorEmp.Values.SelectMany(x => x))
                    {
                        f.Color = pasa ? Color.Parse("#BBF7D0") : Color.Parse("#FECACA");
                        if (!pasa) rechazadas.Add(f);
                    }
                }
            });
            // el jefe de equipo lleva las rechazadas a la trituradora
            {
                Mover(0, (jefe, PuntoTrituradora + new Point(-40, 0)));
                Encolar(new PasoAnim
                {
                    Duracion = 0.55,
                    Inicio = () =>
                    {
                        foreach (var f in rechazadas) Volar(f, new Point(RectTrituradora.Center.X, RectTrituradora.Top + 6), null);
                        if (rechazadas.Count > 0) _triturando = 1;
                    },
                    Avance = p =>
                    {
                        ActualizarVuelos(p);
                        foreach (var f in rechazadas) f.Escala = 1 - 0.6 * p;
                    },
                    Fin = () =>
                    {
                        foreach (var f in rechazadas) { f.Visible = false; Confeti(new Point(RectTrituradora.Center.X, RectTrituradora.Bottom - 8), f.Color, 5); }
                        _fichas.RemoveAll(f => rechazadas.Contains(f));
                    }
                });
                Mover(0, (jefe, PuntoMesa));
            }
        }
        else if (esc.HayJoin)
        {
            Encolar(new PasoAnim
            {
                Duracion = 0.7,
                Inicio = () => { jefe.Bocadillo = "JOIN: emparejo fichas por su clave"; },
                Avance = p =>
                {
                    // las fichas se juntan en el centro de la mesa
                    foreach (var f in _fichas.Where(x => x.Portador is null && x.Visible && RectMesa.Inflate(30).Contains(x.Pos)))
                        f.Pos = Lerp(f.Pos, RectMesa.Center, 0.12 * p);
                }
            });
        }
        else if (esc.HayAgrupacion)
        {
            Encolar(new PasoAnim { Duracion = 0.6, Inicio = () => { jefe.Bocadillo = esc.Bocadillo.Length > 0 ? esc.Bocadillo : "Cuento y sumo fichas"; } });
        }

        // 6) las fichas leídas se convierten en el resultado:
        //    SELECT *  → se entregan tal cual;  SELECT id, nombre → el empleado las reorganiza (solo esas columnas)
        // (solo tablas SQL: una respuesta de Redis no es una proyección de columnas)
        var unica = tablas.Count == 1 && !esc.HayJoin && !esc.HayAgrupacion ? plan.Antes.Buscar(tablas[0]) : null;
        if (unica is { Tipo.Length: > 0 }) unica = null;
        var entrega = Entrega.Nueva;
        // sin el filtro reproducido fila a fila, en la mesa no están exactamente las fichas del informe
        var filtroDudoso = esc.Bocadillo.StartsWith("WHERE", StringComparison.Ordinal) && !esc.FiltroExacto;
        if (unica is not null && esc.ColumnasResultado.Count > 0 && !filtroDudoso)
        {
            if (esc.ColumnasResultado.Count == unica.Columnas.Count &&
                esc.ColumnasResultado.Zip(unica.Columnas).All(x => string.Equals(x.First, x.Second, StringComparison.OrdinalIgnoreCase)))
                entrega = Entrega.TalCual;
            else if (esc.ColumnasResultado.Count < unica.Columnas.Count)
                entrega = Entrega.Reorganizada;
        }
        if (entrega == Entrega.Reorganizada) Reorganizar(esc);
        Resultado(esc, RectMesa.TopLeft, entrega);
        if (esc.HayOrden)
            Encolar(new PasoAnim { Duracion = 0.5, Inicio = () => { jefe.Bocadillo = "ORDER BY: las ordeno"; } });

        // 7) los demás empleados vuelven a descansar
        Volver(equipo.Skip(1).Select(x => x.Emp).ToArray());
    }

    /// <summary>El resultado real aparece en la mesa y el jefe lo lleva a la bandeja de salida.</summary>
    private enum Entrega { Nueva, TalCual, Reorganizada }

    /// <summary>
    /// Proyección (SELECT id, nombre …): el empleado baraja las fichas de la mesa y les deja solo las columnas pedidas.
    /// </summary>
    private void Reorganizar(Escena esc)
    {
        var jefe = _empleados[0];
        var mesa = new List<(Ficha F, Point Base)>();
        var cambiado = false;
        Encolar(new PasoAnim
        {
            Duracion = 1.3,
            Inicio = () =>
            {
                jefe.Bocadillo = "Solo " + string.Join(", ", esc.ColumnasResultado.Take(4)) + ": reorganizo las fichas";
                mesa.Clear();
                cambiado = false;
                foreach (var f in _fichas.Where(x => x.Portador is null && x.Visible && !_bandeja.Contains(x)))
                {
                    f.Volando = false;
                    mesa.Add((f, f.Pos));
                }
            },
            Avance = p =>
            {
                for (var i = 0; i < mesa.Count; i++)
                {
                    var (f, b) = mesa[i];
                    // las fichas se levantan, se barajan hacia el centro y vuelven a su sitio
                    var arco = Math.Sin(Math.PI * p);
                    f.Pos = Lerp(b, RectMesa.Center, 0.55 * arco) + new Point(Math.Sin(p * Math.PI * 6 + i) * 5 * arco, -14 * arco);
                    f.Escala = 1 - 0.3 * arco;
                }
                if (!cambiado && p >= 0.5)
                {
                    cambiado = true;
                    for (var i = 0; i < mesa.Count; i++)
                    {
                        var f = mesa[i].F;
                        if (i < esc.Resultado.Count) { f.Texto = TextoFila(esc.Resultado[i]); f.Color = Color.Parse("#BAE6FD"); }
                        else f.Visible = false; // LIMIT u otra fila que no entra en el informe
                    }
                    Confeti(RectMesa.Center, Color.Parse("#BAE6FD"), 6);
                }
            },
            Fin = () =>
            {
                foreach (var (f, b) in mesa) { f.Pos = b; f.Escala = 1; }
                _fichas.RemoveAll(x => !x.Visible);
            }
        });
    }

    private void Resultado(Escena esc, Point origen, Entrega entrega = Entrega.Nueva)
    {
        var jefe = _empleados[0];
        var resultado = new List<Ficha>();
        Encolar(new PasoAnim
        {
            Duracion = entrega == Entrega.Nueva ? 0.5 : 0.25,
            Inicio = () =>
            {
                if (entrega != Entrega.Nueva)
                {
                    // las mismas fichas de la mesa son el informe: SELECT * tal cual, o ya reorganizadas
                    var enMesa = _fichas.Where(x => x.Portador is null && x.Visible && !_bandeja.Contains(x)).ToList();
                    var n = Math.Min(12, esc.Resultado.Count);
                    for (var i = 0; i < enMesa.Count; i++)
                    {
                        // el informe sigue el orden real (ORDER BY) y se corta donde corta el motor (LIMIT)
                        if (i < n) { enMesa[i].Texto = TextoFila(esc.Resultado[i]); resultado.Add(enMesa[i]); }
                        else enMesa[i].Visible = false;
                    }
                    _fichas.RemoveAll(x => !x.Visible);
                    jefe.Bocadillo = entrega == Entrega.TalCual
                        ? $"SELECT *: entrego las fichas tal cual ({esc.Resultado.Count} fila(s))"
                        : $"Informe listo: {esc.Resultado.Count} fila(s)";
                    return;
                }
                foreach (var f in _fichas.Where(x => x.Portador is null && x.Visible && !_bandeja.Contains(x)).ToList())
                {
                    f.Volando = false;
                    f.Visible = false;
                }
                _fichas.RemoveAll(x => !x.Visible);
                for (var i = 0; i < Math.Min(12, esc.Resultado.Count); i++)
                {
                    var f = NuevaFicha(TextoFila(esc.Resultado[i]), PuestoMesa(i));
                    f.Color = Color.Parse("#BAE6FD");
                    f.Alfa = 0;
                    resultado.Add(f);
                }
                jefe.Bocadillo = esc.Resultado.Count == 0 ? "Resultado: 0 filas" : $"Resultado: {esc.Resultado.Count} fila(s)";
            },
            Avance = p => { foreach (var f in resultado) f.Alfa = p; }
        });
        Encolar(new PasoAnim
        {
            Duracion = 0.35,
            Inicio = () => { foreach (var f in resultado) Volar(f, ManoDe(jefe, jefe.Lleva.Count), jefe); },
            Avance = p => ActualizarVuelos(p)
        });
        Mover(0, (jefe, PuntoBandeja));
        Encolar(new PasoAnim
        {
            Duracion = 0.5,
            FinDeEscena = true,
            Inicio = () =>
            {
                foreach (var f in _bandeja) f.Visible = false;
                _fichas.RemoveAll(f => _bandeja.Contains(f));
                _bandeja.Clear();
                _veredicto = null;
                _rotuloBandeja = esc.Resultado.Count > 12 ? $"+{esc.Resultado.Count - 12} filas más" : esc.ColumnasResultado.Count > 0 ? string.Join(" · ", esc.ColumnasResultado.Take(3)) : "";
                var k = 0;
                foreach (var f in jefe.Lleva.ToList())
                {
                    Soltar(jefe, f);
                    Volar(f, PuestoBandeja(k++), null);
                    _bandeja.Add(f);
                }
                jefe.Bocadillo = "";
            },
            Avance = p => ActualizarVuelos(p)
        });
    }

    private void GuionInsercion(Escena esc, string etiqueta)
    {
        var mueble = esc.Tablas.Select(BuscarMueble).FirstOrDefault(m => m is not null);
        var emp = _empleados[1];
        Hablar(emp, esc.Bocadillo, 0.7, etiqueta);
        if (mueble is null || esc.Insertadas.Count == 0) { Encolar(new PasoAnim { Duracion = 0.4, FinDeEscena = true }); return; }
        Mover(0, (emp, PuntoPuerta + new Point(30, -10)));
        Encolar(new PasoAnim
        {
            Duracion = 0.4,
            Inicio = () =>
            {
                for (var i = 0; i < Math.Min(8, esc.Insertadas.Count); i++)
                {
                    var f = NuevaFicha(TextoFila(esc.Insertadas[i]), PuntoPuerta + new Point(-10, -30));
                    f.Color = Color.Parse("#FEF08A");
                    Volar(f, ManoDe(emp, emp.Lleva.Count), emp);
                }
                emp.Bocadillo = $"{esc.Insertadas.Count} ficha(s) nueva(s)";
            },
            Avance = p => ActualizarVuelos(p)
        });
        Mover(0, (emp, mueble.Frente));
        Archivar(emp, mueble, esc.Insertadas.Count);
        Volver(emp);
    }

    private void GuionActualizacion(Escena esc, string etiqueta)
    {
        var mueble = esc.Tablas.Select(BuscarMueble).FirstOrDefault(m => m is not null);
        var emp = _empleados[2];
        Hablar(emp, esc.Bocadillo, 0.7, etiqueta);
        if (mueble is null || esc.Actualizadas.Count == 0)
        {
            Encolar(new PasoAnim { Duracion = 0.5, FinDeEscena = true, Inicio = () => emp.Bocadillo = "0 filas cambiadas: revisa tu WHERE" });
            return;
        }
        var cambios = esc.Actualizadas.Take(8).ToList();
        var fichas = new List<Ficha>();
        Mover(0, (emp, mueble.Frente));
        Encolar(new PasoAnim
        {
            Duracion = 0.4,
            Inicio = () =>
            {
                mueble.Brillo = 1;
                foreach (var (antes, _) in cambios)
                {
                    var f = NuevaFicha(TextoFila(antes), mueble.Boca);
                    fichas.Add(f);
                    Volar(f, ManoDe(emp, emp.Lleva.Count), emp);
                }
            },
            Avance = p => ActualizarVuelos(p)
        });
        Mover(0, (emp, PuntoMesa));
        Encolar(new PasoAnim
        {
            Duracion = 0.35,
            Inicio = () => { var k = 0; foreach (var f in emp.Lleva.ToList()) { Soltar(emp, f); Volar(f, PuestoMesa(k++), null); } },
            Avance = p => ActualizarVuelos(p)
        });
        // el sello cambia el contenido de cada ficha
        for (var i = 0; i < fichas.Count; i++)
        {
            var idx = i;
            Encolar(new PasoAnim
            {
                Duracion = 0.22,
                Inicio = () => { _sello = 1; _posSello = fichas[idx].Pos; },
                Fin = () =>
                {
                    fichas[idx].Texto = TextoFila(cambios[idx].Despues);
                    fichas[idx].Color = Color.Parse("#FDE68A");
                }
            });
        }
        Encolar(new PasoAnim
        {
            Duracion = 0.35,
            Inicio = () => { foreach (var f in fichas) Volar(f, ManoDe(emp, emp.Lleva.Count), emp); },
            Avance = p => ActualizarVuelos(p)
        });
        Mover(0, (emp, mueble.Frente));
        Archivar(emp, mueble, 0);
        Volver(emp);
    }

    private Point _posSello;

    private void GuionBorrado(Escena esc, string etiqueta)
    {
        var mueble = esc.Tablas.Select(BuscarMueble).FirstOrDefault(m => m is not null);
        var emp = _empleados[2];
        Hablar(emp, esc.Bocadillo, 0.7, etiqueta);
        if (mueble is null || esc.Borradas.Count == 0)
        {
            Encolar(new PasoAnim { Duracion = 0.5, FinDeEscena = true, Inicio = () => emp.Bocadillo = "0 filas borradas" });
            return;
        }
        var fichas = new List<Ficha>();
        Mover(0, (emp, mueble.Frente));
        Encolar(new PasoAnim
        {
            Duracion = 0.4,
            Inicio = () =>
            {
                mueble.Brillo = 1;
                foreach (var fila in esc.Borradas.Take(8))
                {
                    var f = NuevaFicha(TextoFila(fila), mueble.Boca);
                    f.Color = Color.Parse("#FECACA");
                    fichas.Add(f);
                    Volar(f, ManoDe(emp, emp.Lleva.Count), emp);
                }
                mueble.Fichas = Math.Max(0, mueble.Fichas - esc.Borradas.Count);
            },
            Avance = p => ActualizarVuelos(p)
        });
        Mover(0, (emp, PuntoTrituradora + new Point(-40, 0)));
        Encolar(new PasoAnim
        {
            Duracion = 0.6,
            FinDeEscena = true,
            Inicio = () =>
            {
                _triturando = 1;
                foreach (var f in fichas) { Soltar(emp, f); Volar(f, new Point(RectTrituradora.Center.X, RectTrituradora.Top + 6), null); }
                emp.Bocadillo = $"{esc.Borradas.Count} ficha(s) destruidas";
            },
            Avance = p => { ActualizarVuelos(p); foreach (var f in fichas) f.Escala = 1 - 0.6 * p; },
            Fin = () =>
            {
                foreach (var f in fichas) Confeti(new Point(RectTrituradora.Center.X, RectTrituradora.Bottom - 8), f.Color, 6);
                _fichas.RemoveAll(fichas.Contains);
            }
        });
        Volver(emp);
    }

    private void GuionCrear(Escena esc, string etiqueta)
    {
        var mueble = esc.Tablas.Select(BuscarMueble).FirstOrDefault(m => m is not null);
        var emp = _empleados[1];
        Hablar(emp, esc.Bocadillo, 0.6, etiqueta);
        if (mueble is null) { Encolar(new PasoAnim { Duracion = 0.3, FinDeEscena = true }); return; }
        Mover(0, (emp, mueble.Frente + new Point(-30, 0)));
        Encolar(new PasoAnim
        {
            Duracion = 0.9,
            FinDeEscena = true,
            Inicio = () => { mueble.Existe = true; emp.Bocadillo = $"¡{NombreMueble(true)} nuevo: {mueble.Tabla}!"; },
            Avance = p => { mueble.Aparece = Suave(p); if (p > 0.95) { mueble.Brillo = 1; } },
            Fin = () => Confeti(mueble.Rect.Center, Color.Parse("#A78BFA"), 14)
        });
        Volver(emp);
    }

    private void GuionRetirar(Escena esc, string etiqueta)
    {
        var mueble = esc.Tablas.Select(BuscarMueble).FirstOrDefault(m => m is not null);
        var emp = _empleados[2];
        Hablar(emp, esc.Bocadillo, 0.6, etiqueta);
        if (mueble is null) { Encolar(new PasoAnim { Duracion = 0.3, FinDeEscena = true }); return; }
        Mover(0, (emp, mueble.Frente));
        Encolar(new PasoAnim
        {
            Duracion = 0.8,
            FinDeEscena = true,
            Inicio = () => emp.Bocadillo = $"{NombreMueble(true)} retirado con TODAS sus fichas",
            Avance = p => mueble.Aparece = 1 - Suave(p),
            Fin = () => { mueble.Existe = false; Confeti(mueble.Rect.Center, Color.Parse("#94A3B8"), 12); }
        });
        Volver(emp);
    }

    private void GuionError(Escena esc, string etiqueta)
    {
        var emp = _empleados[0];
        Mover(0, (emp, PuntoMesa));
        Encolar(new PasoAnim
        {
            Duracion = 1.6,
            FinDeEscena = true,
            Etiqueta = etiqueta,
            Inicio = () => { emp.Bocadillo = esc.Error; emp.BocadilloError = true; emp.Temblor = 1; },
            Fin = () => emp.BocadilloError = false
        });
    }

    private void GuionHablar(Escena esc, string etiqueta)
    {
        var emp = _empleados[0];
        var mueble = esc.Tablas.Select(BuscarMueble).FirstOrDefault(m => m is not null);
        if (mueble is not null) Mover(0, (emp, mueble.Frente));
        Encolar(new PasoAnim
        {
            Duracion = 0.9,
            FinDeEscena = true,
            Etiqueta = etiqueta,
            Inicio = () =>
            {
                emp.Bocadillo = esc.Bocadillo;
                if (mueble is not null) mueble.Brillo = 1;
            }
        });
    }

    // ---------- piezas de guion ----------

    private void Encolar(PasoAnim p) => _cola.Enqueue(p);

    private void Hablar(Empleado e, string texto, double dur, string etiqueta) =>
        Encolar(new PasoAnim { Duracion = dur * 0.5, Etiqueta = etiqueta, Inicio = () => { e.Bocadillo = texto; e.BocadilloError = false; e.Salto = 0.6; } });

    private void Mover(double _, params (Empleado E, Point P)[] destinos)
    {
        var dist = destinos.Length == 0 ? 0 : destinos.Max(d => Distancia(d.E.Pos, d.P));
        Encolar(new PasoAnim
        {
            Duracion = 0.25,
            Inicio = () =>
            {
                foreach (var (e, p) in destinos)
                {
                    foreach (var f in e.Lleva) f.Volando = false;   // ya están en sus manos
                    e.Desde = e.Pos;
                    e.Hasta = p;
                    e.Andando = Distancia(e.Pos, p) > 2;
                    e.MiraIzquierda = p.X < e.Pos.X;
                }
                // la duración real depende de la distancia (≈ 260 px/s)
                _actual!.Duracion = Math.Max(0.25, destinos.Max(d => Distancia(d.E.Pos, d.P)) / 260.0);
            },
            Avance = t =>
            {
                foreach (var (e, _) in destinos)
                {
                    e.Pos = Lerp(e.Desde, e.Hasta, Suave(t));
                    for (var i = 0; i < e.Lleva.Count; i++) e.Lleva[i].Pos = ManoDe(e, i);
                }
            },
            Fin = () => { foreach (var (e, _) in destinos) e.Andando = false; }
        });
        _ = dist;
    }

    private void Volver(params Empleado[] es)
    {
        if (es.Length == 0) return;
        Mover(0, es.Select(e => (e, PosDescanso(e.N))).ToArray());
        Encolar(new PasoAnim { Duracion = 0.01, Inicio = () => { foreach (var e in es) e.Bocadillo = ""; } });
    }

    private void Archivar(Empleado emp, ArchivoVisual mueble, int suma)
    {
        Encolar(new PasoAnim
        {
            Duracion = 0.45,
            FinDeEscena = true,
            Inicio = () =>
            {
                foreach (var f in emp.Lleva.ToList()) { Soltar(emp, f); Volar(f, mueble.Boca, null); }
                mueble.Brillo = 1;
            },
            Avance = p =>
            {
                ActualizarVuelos(p);
                foreach (var f in _fichas.Where(x => x.Volando && Distancia(x.Hasta, mueble.Boca) < 1)) f.Escala = 1 - 0.7 * p;
            },
            Fin = () =>
            {
                _fichas.RemoveAll(f => f.Portador is null && Distancia(f.Pos, mueble.Boca) < 2);
                mueble.Fichas += suma;
            }
        });
    }

    private void Veredicto(bool? ok)
    {
        _veredicto = ok;
        _veredictoAnim = 0;
        if (ok == true)
        {
            foreach (var f in _bandeja) f.Color = Color.Parse("#86EFAC");
            foreach (var e in _empleados) e.Salto = 1;
            Confeti(RectBandeja.Center, Color.Parse("#34D399"), 26);
        }
        else if (ok == false)
        {
            _empleados[0].Temblor = 0.6;
        }
    }

    // ---------- fichas ----------

    private Ficha NuevaFicha(string texto, Point pos)
    {
        var f = new Ficha { Texto = texto, Pos = pos, Desde = pos, Hasta = pos };
        _fichas.Add(f);
        return f;
    }

    private void Volar(Ficha f, Point destino, Empleado? portador)
    {
        f.Desde = f.Pos;
        f.Hasta = destino;
        f.Volando = true;
        f.Portador = null;
        if (portador is not null) { f.Portador = portador; portador.Lleva.Add(f); }
    }

    private static void Soltar(Empleado e, Ficha f)
    {
        e.Lleva.Remove(f);
        f.Portador = null;
    }

    private void ActualizarVuelos(double p)
    {
        foreach (var f in _fichas.Where(x => x.Volando))
        {
            var t = Suave(p);
            var recto = Lerp(f.Desde, f.Hasta, t);
            // pequeña parábola
            f.Pos = new Point(recto.X, recto.Y - Math.Sin(Math.PI * t) * 22);
            if (p >= 1)
            {
                f.Volando = false;
                f.Pos = f.Hasta;
            }
        }
    }

    private static string TextoFila(string[] fila) =>
        string.Join(" · ", fila.Take(3).Select(v => v.Length > 9 ? v[..8] + "…" : v));

    private Point ManoDe(Empleado e, int indice) => new(e.Pos.X, e.Pos.Y - 62 - indice * 7);

    private Point PuestoMesa(int k) =>
        new(RectMesa.X + 12 + (k % 3) * 66, RectMesa.Y + 6 + (k / 3 % 3) * 18);

    private Point PuestoBandeja(int k) =>
        new(RectBandeja.X + 14 + (k % _colsBandeja) * _pasoBandejaX, RectBandeja.Y + _offBandejaY + (k / _colsBandeja) * _pasoBandejaY);

    private Point PosDescanso(int n) => PuntoDescanso + new Point(n * 34, n % 2 * 14);

    private ArchivoVisual? BuscarMueble(string tabla) =>
        _muebles.FirstOrDefault(m => string.Equals(m.Tabla, tabla, StringComparison.OrdinalIgnoreCase));

    private void Confeti(Point p, Color c, int n)
    {
        var r = new Random(n * 31 + (int)p.X);
        for (var i = 0; i < n; i++)
            _particulas.Add((p, 0.7 + r.NextDouble() * 0.5, (r.NextDouble() - 0.5) * 220, -60 - r.NextDouble() * 140, c));
    }

    private static Point Lerp(Point a, Point b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
    private static double Suave(double t) => t * t * (3 - 2 * t);
    private static double Distancia(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // ============================ dibujo ============================

    private static readonly Typeface Fuente = new("Inter, Segoe UI, DejaVu Sans, sans-serif", FontStyle.Normal, FontWeight.SemiBold);
    private static readonly Typeface FuenteMono = new("Cascadia Mono, JetBrains Mono, DejaVu Sans Mono, monospace");

    public override void Render(DrawingContext ctx)
    {
        var b = Bounds;
        ctx.FillRectangle(new SolidColorBrush(Color.Parse("#0B1120")), new Rect(b.Size));
        if (b.Width < 20 || b.Height < 20) return;
        var escala = Math.Min(b.Width / AnchoMundo, b.Height / AltoMundo);
        var ox = (b.Width - AnchoMundo * escala) / 2;
        var oy = (b.Height - AltoMundo * escala) / 2;
        _escalaVista = escala; _oxVista = ox; _oyVista = oy;
        using (ctx.PushTransform(Matrix.CreateScale(escala, escala) * Matrix.CreateTranslation(ox, oy)))
        {
            if (_tema == TemaBanco)
            {
                Suelo(ctx);
                Pared(ctx);
                Descanso(ctx);
                Puerta(ctx);
            }
            else FondoTema(ctx);
            foreach (var m in _muebles) Archivador(ctx, m);
            if (_tema == TemaBanco)
            {
                Mesa(ctx);
                Trituradora(ctx);
                Bandeja(ctx);
            }
            else EquipamientoTema(ctx);
            // fichas sueltas (no llevadas) debajo de los empleados
            foreach (var f in _fichas.Where(x => x.Visible && x.Portador is null)) DibujarFicha(ctx, f);
            foreach (var e in _empleados.OrderBy(x => x.Pos.Y)) DibujarEmpleado(ctx, e);
            foreach (var f in _fichas.Where(x => x.Visible && x.Portador is not null)) DibujarFicha(ctx, f);
            Sello(ctx);
            foreach (var p in _particulas)
                ctx.FillRectangle(new SolidColorBrush(p.C, Math.Clamp(p.Vida, 0, 1)), new Rect(p.P.X, p.P.Y, 4, 6));
            Director(ctx);
            foreach (var e in _empleados.Where(x => x.Bocadillo.Length > 0)) DibujarBocadillo(ctx, e);
            VeredictoDibujo(ctx);
            if (_directorBocadillo.Length > 0 && !Hablando) BocadilloDirector(ctx);
            if (Hablando) Dialogo(ctx);
        }
    }

    private void Suelo(DrawingContext ctx)
    {
        var a = new SolidColorBrush(Color.Parse("#16213A"));
        var c = new SolidColorBrush(Color.Parse("#182540"));
        for (var y = AltoPared; y < AltoMundo; y += 30)
            for (var x = 0.0; x < AnchoMundo; x += 30)
                ctx.FillRectangle(((int)(x / 30) + (int)(y / 30)) % 2 == 0 ? a : c, new Rect(x, y, 30, 30));
        // alfombra de trabajo
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#1E293B"), 0.55), null, new Rect(330, 185, 300, 140), 14, 14);
    }

    private void Pared(DrawingContext ctx)
    {
        ctx.FillRectangle(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#334155"), 0), new GradientStop(Color.Parse("#1E293B"), 1) }
        }, new Rect(0, 0, AnchoMundo, AltoPared));
        // ventanas con la ciudad
        for (var i = 0; i < 4; i++)
        {
            var r = new Rect(770 + i * 56, 8, 46, 30);
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#0C4A6E")), new Pen(new SolidColorBrush(Color.Parse("#94A3B8")), 1.5), r, 2, 2);
            for (var k = 0; k < 4; k++)
            {
                var alto = 8 + (i * 7 + k * 5) % 14;
                ctx.FillRectangle(new SolidColorBrush(Color.Parse("#082F49")), new Rect(r.X + 2 + k * 11, r.Bottom - alto, 9, alto));
                if ((k + i) % 2 == 0) ctx.FillRectangle(new SolidColorBrush(Color.Parse("#FDE68A"), 0.8), new Rect(r.X + 5 + k * 11, r.Bottom - alto + 3, 2, 2));
            }
        }
        // logo del banco
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#0E7490")), null, new Rect(12, 10, 28, 28), 6, 6);
        TextoCentrado(ctx, "B", new Rect(12, 10, 28, 28), 18, Colors.White, Fuente);
        Texto(ctx, TituloTema(), new Point(48, 16), 13, Color.Parse("#E2E8F0"), Fuente);
        // bóveda en la pared
        var bov = new Point(700, 25);
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#475569")), new Pen(new SolidColorBrush(Color.Parse("#CBD5E1")), 2.5), bov, 21, 21);
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#64748B")), new Pen(new SolidColorBrush(Color.Parse("#E2E8F0")), 1.5), bov, 12, 12);
        for (var k = 0; k < 6; k++)
        {
            var a = k * Math.PI / 3 + _reloj * 0.2;
            ctx.DrawLine(new Pen(new SolidColorBrush(Color.Parse("#E2E8F0")), 2), bov, bov + new Point(Math.Cos(a) * 11, Math.Sin(a) * 11));
        }
        Texto(ctx, "BÓVEDA", new Point(726, 18), 9, Color.Parse("#94A3B8"), Fuente);
        ctx.FillRectangle(new SolidColorBrush(Color.Parse("#0F172A")), new Rect(0, AltoPared - 4, AnchoMundo, 4));
    }

    private void Descanso(DrawingContext ctx)
    {
        // sala del personal: alfombra con los empleados esperando, cajero y planta contra la pared
        var alfombra = new Rect(8, 146, 150, 106);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#1E293B"), 0.75), new Pen(new SolidColorBrush(Color.Parse("#334155")), 1, new DashStyle(new double[] { 4, 3 }, 0)), alfombra, 10, 10);
        Texto(ctx, "SALA DEL PERSONAL", new Point(alfombra.X + 8, alfombra.Y + 5), 8, Color.Parse("#64748B"), Fuente);

        var atm = new Rect(18, AltoPared + 18, 40, 62);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#0E7490")), new Pen(new SolidColorBrush(Color.Parse("#164E63")), 1.5), atm, 5, 5);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#67E8F9"), 0.8), null, new Rect(atm.X + 6, atm.Y + 8, 28, 16), 2, 2);
        Texto(ctx, "€", new Point(atm.X + 16, atm.Y + 8), 11, Color.Parse("#0F172A"), Fuente);
        for (var k = 0; k < 6; k++) ctx.FillRectangle(new SolidColorBrush(Color.Parse("#E2E8F0")), new Rect(atm.X + 7 + k % 3 * 9, atm.Y + 30 + k / 3 * 7, 6, 4));
        ctx.FillRectangle(new SolidColorBrush(Color.Parse("#0F172A")), new Rect(atm.X + 8, atm.Y + 48, 24, 3));
        Texto(ctx, "ATM", new Point(atm.X + 9, atm.Bottom + 2), 8, Color.Parse("#67E8F9"), Fuente);

        var maceta = new Point(128, AltoPared + 52);
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#166534")), null, maceta, 16, 14);
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#22C55E")), null, maceta + new Point(-5, -6), 9, 8);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#92400E")), null, new Rect(maceta.X - 9, maceta.Y + 8, 18, 16), 3, 3);
    }

    private void Puerta(DrawingContext ctx)
    {
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#7C2D12")), new Pen(new SolidColorBrush(Color.Parse("#451A03")), 2), new Rect(8, 288, 52, 70), 3, 3);
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#FBBF24")), null, new Point(50, 324), 3, 3);
        Texto(ctx, "MENSAJERÍA", new Point(4, 274), 9, Color.Parse("#FBBF24"), Fuente);
    }

    private static Color ColorTipoRedis(string tipo) => tipo switch
    {
        "string" => Color.Parse("#0891B2"),
        "hash" => Color.Parse("#7C3AED"),
        "list" => Color.Parse("#059669"),
        "set" => Color.Parse("#D97706"),
        "zset" => Color.Parse("#DB2777"),
        "stream" => Color.Parse("#2563EB"),
        _ => Color.Parse("#475569")
    };

    private void Archivador(DrawingContext ctx, ArchivoVisual m)
    {
        if (m.Aparece <= 0.01) return;
        if (_tema == TemaNexo) { Rack(ctx, m); return; }
        var r = m.Rect;
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(-r.Center.X, -r.Bottom) * Matrix.CreateScale(m.Aparece, m.Aparece) * Matrix.CreateTranslation(r.Center.X, r.Bottom));
        using var __ = ctx.PushOpacity(Math.Clamp(m.Aparece, 0, 1));
        // sombra
        ctx.DrawEllipse(new SolidColorBrush(Colors.Black, 0.35), null, new Point(r.Center.X, r.Bottom + 4), r.Width / 2 + 4, 6);
        var cuerpo = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#94A3B8"), 0), new GradientStop(Color.Parse("#CBD5E1"), 0.5), new GradientStop(Color.Parse("#64748B"), 1) }
        };
        var borde = m.Brillo > 0 ? new Pen(new SolidColorBrush(Color.Parse("#22D3EE"), m.Brillo), 3) : new Pen(new SolidColorBrush(Color.Parse("#334155")), 1.5);
        ctx.DrawRectangle(cuerpo, borde, r, 5, 5);
        // fichas asomando por arriba
        var asoman = Math.Min(6, (int)Math.Ceiling(m.Fichas / 3.0));
        for (var i = 0; i < asoman; i++)
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#F8FAFC")), new Pen(new SolidColorBrush(Color.Parse("#CBD5E1")), 0.8),
                new Rect(r.X + 8 + i * (r.Width - 22) / 6.0, r.Y - 7 + (i % 2) * 2, 12, 12), 1, 1);
        if (m.Tipo.Length == 0 && _tema != TemaRedis)
        {
            // cajones del archivador (tabla SQL)
            for (var i = 0; i < 3; i++)
            {
                var c = new Rect(r.X + 6, r.Y + 8 + i * 27, r.Width - 12, 23);
                ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#E2E8F0"), 0.35), new Pen(new SolidColorBrush(Color.Parse("#475569")), 1), c, 3, 3);
                ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#334155")), null, new Rect(c.Center.X - 10, c.Y + 14, 20, 4), 2, 2);
            }
        }
        else
        {
            // caja de seguridad (clave Redis): puerta acorazada con rueda y la etiqueta del tipo
            var color = ColorTipoRedis(m.Tipo);
            var puerta = new Rect(r.X + 6, r.Y + 8, r.Width - 12, r.Height - 16);
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#475569")), new Pen(new SolidColorBrush(Color.Parse("#1E293B")), 1.5), puerta, 4, 4);
            var centro = new Point(puerta.Center.X, puerta.Y + puerta.Height * 0.42);
            var radio = Math.Min(puerta.Width, puerta.Height) * 0.24;
            ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Color.Parse("#CBD5E1")), 2.5), centro, radio, radio);
            for (var k = 0; k < 4; k++)
            {
                var ang = k * Math.PI / 2 + _reloj * 0.4;
                ctx.DrawLine(new Pen(new SolidColorBrush(Color.Parse("#CBD5E1")), 2), centro, centro + new Point(Math.Cos(ang) * radio, Math.Sin(ang) * radio));
            }
            var etiqueta = new Rect(puerta.X + 4, puerta.Bottom - 17, puerta.Width - 8, 13);
            ctx.DrawRectangle(new SolidColorBrush(color), null, etiqueta, 3, 3);
            TextoCentrado(ctx, m.Tipo.Length > 0 ? m.Tipo.ToUpperInvariant() : "CLAVE", etiqueta, 8, Colors.White, Fuente);
        }
        // placa con el nombre de la tabla (o la clave) y el número de fichas
        var nombre = m.Tabla.Length > 13 ? m.Tabla[..12] + "…" : m.Tabla;
        var placa = new Rect(r.X - 4, r.Bottom + 6, r.Width + 8, 17);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#0F172A")), new Pen(new SolidColorBrush(Color.Parse("#22D3EE"), 0.6), 1), placa, 4, 4);
        TextoCentrado(ctx, nombre, placa, 10, Color.Parse("#67E8F9"), FuenteMono);
        var badge = new Rect(r.Right - 22, r.Y - 12, 30, 15);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#7C3AED")), null, badge, 7, 7);
        TextoCentrado(ctx, m.Fichas > 999 ? "999+" : m.Fichas.ToString(CultureInfo.InvariantCulture), badge, 9, Colors.White, Fuente);
    }

    private void Mesa(DrawingContext ctx)
    {
        var r = RectMesa;
        ctx.DrawEllipse(new SolidColorBrush(Colors.Black, 0.3), null, new Point(r.Center.X, r.Bottom + 6), r.Width / 2, 8);
        ctx.DrawRectangle(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#B45309"), 0), new GradientStop(Color.Parse("#78350F"), 1) }
        }, new Pen(new SolidColorBrush(Color.Parse("#451A03")), 2), r, 6, 6);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#14532D"), 0.55), null, new Rect(r.X + 8, r.Y + 6, r.Width - 16, r.Height - 12), 4, 4);
        Texto(ctx, "MESA DE OPERACIONES", new Point(r.X + 4, r.Bottom + 4), 9, Color.Parse("#FCD34D"), Fuente);
    }

    private void Trituradora(DrawingContext ctx)
    {
        var r = RectTrituradora;
        var sacudida = _triturando > 0 ? Math.Sin(_reloj * 60) * 2 * _triturando : 0;
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(sacudida, 0));
        ctx.DrawEllipse(new SolidColorBrush(Colors.Black, 0.3), null, new Point(r.Center.X, r.Bottom + 4), r.Width / 2, 6);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#1F2937")), new Pen(new SolidColorBrush(Color.Parse("#4B5563")), 2), r, 6, 6);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#111827")), null, new Rect(r.X + 10, r.Y + 6, r.Width - 20, 6), 2, 2);
        for (var i = 0; i < 5; i++)
            ctx.FillRectangle(new SolidColorBrush(Color.Parse("#E5E7EB"), 0.25 + 0.5 * _triturando), new Rect(r.X + 12 + i * 8, r.Y + 30, 3, 34));
        ctx.FillRectangle(new SolidColorBrush(_triturando > 0 ? Color.Parse("#EF4444") : Color.Parse("#7F1D1D")), new Rect(r.Right - 14, r.Y + 16, 6, 6));
        Texto(ctx, "TRITURADORA", new Point(r.X - 6, r.Bottom + 4), 9, Color.Parse("#FCA5A5"), Fuente);
    }

    private void Bandeja(DrawingContext ctx)
    {
        var r = RectBandeja;
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#0F172A")), new Pen(new SolidColorBrush(Color.Parse("#22D3EE"), 0.7), 2, new DashStyle(new double[] { 4, 3 }, 0)), r, 10, 10);
        Texto(ctx, "VENTANILLA DE INFORMES", new Point(r.X + 12, r.Y + 8), 10, Color.Parse("#67E8F9"), Fuente);
        if (_rotuloBandeja.Length > 0) Texto(ctx, _rotuloBandeja, new Point(r.X + 12, r.Y + 22), 8.5, Color.Parse("#64748B"), FuenteMono);
        if (_bandeja.Count == 0)
            Texto(ctx, "aquí llegan los informes (resultados)", new Point(r.X + 14, r.Center.Y), 10, Color.Parse("#334155"), Fuente);
    }

    private void VeredictoDibujo(DrawingContext ctx)
    {
        if (_veredicto is null) return;
        var r = RectBandeja;
        var ok = _veredicto.Value;
        var s = 0.6 + 0.4 * Suave(_veredictoAnim);
        var centro = new Point(r.Right - 30, r.Bottom - 30);
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(-centro.X, -centro.Y) * Matrix.CreateRotation(-0.25) * Matrix.CreateScale(s, s) * Matrix.CreateTranslation(centro.X, centro.Y));
        var col = ok ? Color.Parse("#22C55E") : Color.Parse("#EF4444");
        ctx.DrawEllipse(new SolidColorBrush(col, 0.15), new Pen(new SolidColorBrush(col), 3), centro, 26, 26);
        TextoCentrado(ctx, ok ? "✔ OK" : "✖ NO", new Rect(centro.X - 26, centro.Y - 26, 52, 52), 13, col, Fuente);
    }

    private void Sello(DrawingContext ctx)
    {
        if (_sello <= 0) return;
        var p = _posSello + new Point(20, 4);
        var alto = 30 * _sello;
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#B91C1C")), null, new Rect(p.X - 9, p.Y - 20 - alto, 18, 12), 2, 2);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#78350F")), null, new Rect(p.X - 3, p.Y - 34 - alto, 6, 14), 2, 2);
        if (_sello < 0.5) ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Color.Parse("#DC2626"), 0.8), 2), p, 14 * (1 - _sello), 7 * (1 - _sello));
    }

    private void DibujarFicha(DrawingContext ctx, Ficha f)
    {
        if (f.Alfa <= 0.01 || f.Escala <= 0.05) return;
        var w = 60 * f.Escala;
        var h = 17 * f.Escala;
        var r = new Rect(f.Pos.X - 2, f.Pos.Y, w, h);
        using var _ = ctx.PushOpacity(f.Alfa);
        ctx.DrawRectangle(new SolidColorBrush(Colors.Black, 0.25), null, r.Translate(new Vector(2, 2)), 2, 2);
        ctx.DrawRectangle(new SolidColorBrush(f.Color), new Pen(new SolidColorBrush(Color.Parse("#64748B")), 0.8), r, 2, 2);
        ctx.FillRectangle(new SolidColorBrush(Color.Parse("#94A3B8"), 0.6), new Rect(r.X, r.Y, 3 * f.Escala, h));
        if (f.Escala > 0.6) Texto(ctx, f.Texto.Length > 14 ? f.Texto[..13] + "…" : f.Texto, new Point(r.X + 5, r.Y + 2), 8 * f.Escala, Color.Parse("#0F172A"), FuenteMono);
    }

    private void DibujarEmpleado(DrawingContext ctx, Empleado e)
    {
        if (_tema != TemaBanco) { DibujarEmpleadoTema(ctx, e); return; }
        var camisa = Camisas[e.N % Camisas.Length];
        var piel = Pieles[e.N % Pieles.Length];
        var pelo = Pelos[e.N % Pelos.Length];
        var bob = e.Andando ? Math.Abs(Math.Sin(e.Fase)) * 3 : Math.Sin(_reloj * 2 + e.N) * 1.2;
        var salto = Math.Sin(e.Salto * Math.PI) * 14 * (e.Salto > 0 ? 1 : 0);
        var temblor = e.Temblor > 0 ? Math.Sin(_reloj * 45) * 3 * e.Temblor : 0;
        var x = e.Pos.X + temblor;
        var y = e.Pos.Y - bob - salto;

        // sombra
        ctx.DrawEllipse(new SolidColorBrush(Colors.Black, 0.35), null, new Point(e.Pos.X, e.Pos.Y + 2), 15, 5);
        // piernas
        var paso = e.Andando ? Math.Sin(e.Fase) * 6 : 0;
        var pantalon = new SolidColorBrush(Color.Parse("#1E293B"));
        ctx.DrawRectangle(pantalon, null, new Rect(x - 8 + paso * 0.3, y - 16, 6, 16 + paso * 0.2), 2, 2);
        ctx.DrawRectangle(pantalon, null, new Rect(x + 2 - paso * 0.3, y - 16, 6, 16 - paso * 0.2), 2, 2);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#0F172A")), null, new Rect(x - 9 + paso * 0.3, y - 2, 8, 4), 2, 2);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#0F172A")), null, new Rect(x + 1 - paso * 0.3, y - 2, 8, 4), 2, 2);
        // cuerpo
        ctx.DrawRectangle(new SolidColorBrush(camisa), new Pen(new SolidColorBrush(Colors.Black, 0.3), 1), new Rect(x - 12, y - 40, 24, 26), 8, 8);
        // corbata
        ctx.DrawGeometry(new SolidColorBrush(Color.Parse("#B91C1C")), null,
            new PolylineGeometry(new[] { new Point(x - 2.5, y - 38), new Point(x + 2.5, y - 38), new Point(x + 3, y - 24), new Point(x, y - 20), new Point(x - 3, y - 24) }, true));
        // brazos: arriba si lleva fichas (como en los juegos de oficina), abajo si no
        var brazoPen = new Pen(new SolidColorBrush(camisa), 5, lineCap: PenLineCap.Round);
        if (e.Lleva.Count > 0)
        {
            ctx.DrawLine(brazoPen, new Point(x - 11, y - 36), new Point(x - 9, y - 56));
            ctx.DrawLine(brazoPen, new Point(x + 11, y - 36), new Point(x + 9, y - 56));
        }
        else
        {
            var bal = e.Andando ? Math.Sin(e.Fase) * 4 : 0;
            ctx.DrawLine(brazoPen, new Point(x - 12, y - 36), new Point(x - 15 - bal, y - 22));
            ctx.DrawLine(brazoPen, new Point(x + 12, y - 36), new Point(x + 15 + bal, y - 22));
        }
        // cabeza
        var cabeza = new Point(x, y - 50);
        ctx.DrawEllipse(new SolidColorBrush(piel), new Pen(new SolidColorBrush(Colors.Black, 0.25), 1), cabeza, 11, 11);
        ctx.DrawGeometry(new SolidColorBrush(pelo), null, new PolylineGeometry(new[]
        {
            cabeza + new Point(-11, -1), cabeza + new Point(-9, -9), cabeza + new Point(-2, -12), cabeza + new Point(7, -11), cabeza + new Point(11, -4), cabeza + new Point(11, -1), cabeza + new Point(4, -6), cabeza + new Point(-5, -5)
        }, true));
        // ojos (parpadean)
        var parpadeo = (_reloj + e.N * 1.3) % 3.2 < 0.12;
        var dir = e.MiraIzquierda ? -2 : 2;
        var ojo = new SolidColorBrush(Color.Parse("#111827"));
        if (parpadeo)
        {
            ctx.DrawLine(new Pen(ojo, 1.4), cabeza + new Point(-5 + dir, 1), cabeza + new Point(-2 + dir, 1));
            ctx.DrawLine(new Pen(ojo, 1.4), cabeza + new Point(2 + dir, 1), cabeza + new Point(5 + dir, 1));
        }
        else
        {
            ctx.DrawEllipse(ojo, null, cabeza + new Point(-3.5 + dir, 1), 1.6, 2);
            ctx.DrawEllipse(ojo, null, cabeza + new Point(3.5 + dir, 1), 1.6, 2);
        }
        // boca: preocupada si hay error
        var boca = e.BocadilloError
            ? new PolylineGeometry(new[] { cabeza + new Point(-3, 7), cabeza + new Point(0, 5), cabeza + new Point(3, 7) }, false)
            : new PolylineGeometry(new[] { cabeza + new Point(-3, 5), cabeza + new Point(0, 7), cabeza + new Point(3, 5) }, false);
        ctx.DrawGeometry(null, new Pen(ojo, 1.2), boca);
        // gafete con el número de empleado
        ctx.FillRectangle(new SolidColorBrush(Colors.White, 0.9), new Rect(x + 4, y - 34, 6, 5));
    }

    /// <summary>El director de la sucursal: traje oscuro, canas, gafas y bigote.</summary>
    private void Director(DrawingContext ctx)
    {
        if (_tema != TemaBanco) { DirectorTema(ctx); return; }
        var salto = Math.Sin(_directorSalto * Math.PI) * 10;
        var habla = Hablando && _letras < (_discurso.Count > _discursoIdx ? _discurso[_discursoIdx].Length : 0);
        var x = PosDirector.X;
        var y = PosDirector.Y - salto + Math.Sin(_reloj * 1.6) * 0.8;
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(-x, -PosDirector.Y) * Matrix.CreateScale(1.35, 1.35) * Matrix.CreateTranslation(x, PosDirector.Y));
        ctx.DrawEllipse(new SolidColorBrush(Colors.Black, 0.4), null, new Point(x, PosDirector.Y + 2), 17, 5);
        var traje = new SolidColorBrush(Color.Parse("#1F2937"));
        ctx.DrawRectangle(traje, null, new Rect(x - 9, y - 17, 7, 17), 2, 2);
        ctx.DrawRectangle(traje, null, new Rect(x + 2, y - 17, 7, 17), 2, 2);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#020617")), null, new Rect(x - 10, y - 2, 9, 4), 2, 2);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#020617")), null, new Rect(x + 1, y - 2, 9, 4), 2, 2);
        ctx.DrawRectangle(traje, new Pen(new SolidColorBrush(Colors.Black, 0.4), 1), new Rect(x - 14, y - 44, 28, 30), 8, 8);
        // camisa, corbata y pin del banco
        ctx.DrawGeometry(new SolidColorBrush(Colors.White), null, new PolylineGeometry(new[] { new Point(x - 6, y - 44), new Point(x + 6, y - 44), new Point(x, y - 30) }, true));
        ctx.DrawGeometry(new SolidColorBrush(Color.Parse("#0E7490")), null,
            new PolylineGeometry(new[] { new Point(x - 2.5, y - 43), new Point(x + 2.5, y - 43), new Point(x + 3, y - 28), new Point(x, y - 24), new Point(x - 3, y - 28) }, true));
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#FBBF24")), null, new Point(x - 8, y - 38), 2, 2);
        // brazo que señala la oficina mientras explica
        var brazo = new Pen(traje, 6, lineCap: PenLineCap.Round);
        ctx.DrawLine(brazo, new Point(x - 13, y - 40), new Point(x - 16, y - 24));
        if (Hablando || _directorBocadillo.Length > 0)
        {
            var g = Math.Sin(_reloj * 5) * 3;
            ctx.DrawLine(brazo, new Point(x + 13, y - 40), new Point(x + 26, y - 50 + g));
            ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#E0AC69")), null, new Point(x + 27, y - 51 + g), 3.5, 3.5);
        }
        else ctx.DrawLine(brazo, new Point(x + 13, y - 40), new Point(x + 16, y - 24));
        // cabeza
        var c = new Point(x, y - 56);
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#E0AC69")), new Pen(new SolidColorBrush(Colors.Black, 0.25), 1), c, 12, 12);
        ctx.DrawGeometry(new SolidColorBrush(Color.Parse("#CBD5E1")), null, new PolylineGeometry(new[]
        {
            c + new Point(-12, 0), c + new Point(-11, -8), c + new Point(-4, -12), c + new Point(5, -12), c + new Point(11, -7), c + new Point(12, 0), c + new Point(7, -6), c + new Point(-6, -6)
        }, true));
        var negro = new SolidColorBrush(Color.Parse("#111827"));
        ctx.DrawEllipse(null, new Pen(negro, 1.3), c + new Point(-4.5, 0), 3.4, 3);
        ctx.DrawEllipse(null, new Pen(negro, 1.3), c + new Point(4.5, 0), 3.4, 3);
        ctx.DrawLine(new Pen(negro, 1.2), c + new Point(-1.2, 0), c + new Point(1.2, 0));
        ctx.DrawEllipse(negro, null, c + new Point(-4.5, 0.3), 1.2, 1.4);
        ctx.DrawEllipse(negro, null, c + new Point(4.5, 0.3), 1.2, 1.4);
        // bigote y boca (se mueve al hablar)
        ctx.DrawGeometry(new SolidColorBrush(Color.Parse("#94A3B8")), null, new PolylineGeometry(new[] { c + new Point(-6, 5), c + new Point(0, 3.5), c + new Point(6, 5), c + new Point(0, 6.5) }, true));
        var abre = habla ? Math.Abs(Math.Sin(_reloj * 18)) * 3 : 0.6;
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#7F1D1D")), null, c + new Point(0, 8.5), 2.6, abre);
        Texto(ctx, "DIRECTOR", new Point(x + 16, PosDirector.Y - 14), 7, Color.Parse("#FBBF24"), Fuente);
    }

    private void BocadilloDirector(DrawingContext ctx)
    {
        var ft = new FormattedText(_directorBocadillo, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Fuente, 11,
            new SolidColorBrush(_directorError ? Color.Parse("#7F1D1D") : Color.Parse("#0F172A"))) { MaxTextWidth = 330 };
        var w = ft.Width + 18;
        var h = ft.Height + 12;
        var x = PosDirector.X + 40;
        var y = Math.Min(AltoMundo - h - 6, PosDirector.Y - 40 - h / 2);
        using var _ = ctx.PushOpacity(Math.Clamp(_directorBocadilloVida, 0, 1));
        var fondo = new SolidColorBrush(_directorError ? Color.Parse("#FECACA") : Color.Parse("#FEF9C3"));
        ctx.DrawRectangle(fondo, new Pen(new SolidColorBrush(_directorError ? Color.Parse("#DC2626") : Color.Parse("#CA8A04")), 1.5), new Rect(x, y, w, h), 9, 9);
        ctx.DrawGeometry(fondo, null, new PolylineGeometry(new[] { new Point(x + 1, y + h / 2 - 7), new Point(x + 1, y + h / 2 + 7), new Point(x - 14, y + h / 2 + 2) }, true));
        ctx.DrawText(ft, new Point(x + 9, y + 6));
    }

    /// <summary>Cuadro de diálogo del director (máquina de escribir, clic para continuar).</summary>
    private void Dialogo(DrawingContext ctx)
    {
        var caja = new Rect(170, 232, 815, 118);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#020617"), 0.45), null, new Rect(0, 0, AnchoMundo, AltoMundo));
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#0F172A")), new Pen(new SolidColorBrush(Color.Parse(ColorJefe())), 2.5), caja, 12, 12);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse(ColorJefe())), null, new Rect(caja.X + 14, caja.Y - 12, 230, 22), 6, 6);
        Texto(ctx, CargoJefe(), new Point(caja.X + 24, caja.Y - 9), 11, Color.Parse("#0F172A"), Fuente);
        var frase = _discurso[_discursoIdx];
        var visibles = (int)Math.Clamp(_letras, 0, frase.Length);
        var ft = new FormattedText(frase[..visibles], CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Fuente, 14,
            new SolidColorBrush(Color.Parse("#F1F5F9"))) { MaxTextWidth = caja.Width - 40, MaxTextHeight = caja.Height - 30 };
        ctx.DrawText(ft, new Point(caja.X + 20, caja.Y + 18));
        var pie = $"{_discursoIdx + 1}/{_discurso.Count}   " + (visibles < frase.Length ? "clic para ver todo" : _discursoIdx + 1 < _discurso.Count ? "▼ clic para continuar" : "▼ clic para empezar a trabajar");
        if (visibles >= frase.Length && (int)(_reloj * 2) % 2 == 0 || visibles < frase.Length)
            Texto(ctx, pie, new Point(caja.Right - 250, caja.Bottom - 20), 10.5, Color.Parse("#FBBF24"), Fuente);
        _botonSaltar = new Rect(caja.Right - 86, caja.Y - 13, 76, 22);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#334155")), new Pen(new SolidColorBrush(Color.Parse("#94A3B8")), 1), _botonSaltar, 6, 6);
        TextoCentrado(ctx, "Saltar ⏭", _botonSaltar, 10.5, Color.Parse("#E2E8F0"), Fuente);
    }

    private void DibujarBocadillo(DrawingContext ctx, Empleado e)
    {
        var texto = e.Bocadillo.Length > 46 ? e.Bocadillo[..45] + "…" : e.Bocadillo;
        var ft = new FormattedText(texto, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, FuenteMono, 10.5,
            new SolidColorBrush(e.BocadilloError ? Color.Parse("#7F1D1D") : Color.Parse("#0F172A")));
        var w = ft.Width + 16;
        var h = ft.Height + 10;
        var x = Math.Clamp(e.Pos.X - w / 2, 4, AnchoMundo - w - 4);
        var y = e.Pos.Y - 92 - e.Lleva.Count * 7 - h;
        if (y < AltoPared + 2) y = AltoPared + 2;
        var fondo = new SolidColorBrush(e.BocadilloError ? Color.Parse("#FECACA") : Color.Parse("#F8FAFC"));
        ctx.DrawRectangle(fondo, new Pen(new SolidColorBrush(e.BocadilloError ? Color.Parse("#DC2626") : Color.Parse("#64748B")), 1.2), new Rect(x, y, w, h), 7, 7);
        ctx.DrawGeometry(fondo, null, new PolylineGeometry(new[] { new Point(e.Pos.X - 5, y + h - 1), new Point(e.Pos.X + 5, y + h - 1), new Point(e.Pos.X, y + h + 8) }, true));
        ctx.DrawText(ft, new Point(x + 8, y + 5));
    }

    private static void Texto(DrawingContext ctx, string t, Point p, double tam, Color c, Typeface f) =>
        ctx.DrawText(new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, f, tam, new SolidColorBrush(c)), p);

    private static void TextoCentrado(DrawingContext ctx, string t, Rect r, double tam, Color c, Typeface f)
    {
        var ft = new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, f, tam, new SolidColorBrush(c));
        ctx.DrawText(ft, new Point(r.Center.X - ft.Width / 2, r.Center.Y - ft.Height / 2));
    }
}
