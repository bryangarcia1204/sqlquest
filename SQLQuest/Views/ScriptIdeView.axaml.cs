// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Linq;
using System.Collections.Specialized;
using System.IO;
using System.Reflection;
using System.Xml;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Highlighting.Xshd;
using SQLQuest.ViewModels;

namespace SQLQuest.Views;

public partial class ScriptIdeView : UserControl
{
    private static IHighlightingDefinition? _nexo;
    private bool _sincronizando;
    private static readonly double[] Velocidades = { 1, 2, 4, 0.5 };
    private int _vel;

    public ScriptIdeView()
    {
        InitializeComponent();
        Editor.SyntaxHighlighting = ResaltadoNexo();
        Oficina.EstadoCambiado += t => EstadoOficina.Text = t;
        Oficina.VisorCambio += v => Visor.Mostrar(v);
        Editor.Options.ConvertTabsToSpaces = true;
        Editor.Options.IndentationSize = 4;
        Editor.Options.HighlightCurrentLine = true;
        Editor.TextArea.TextView.CurrentLineBackground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#0E1628"));
        Editor.TextArea.TextView.CurrentLineBorder = new Avalonia.Media.Pen(Avalonia.Media.Brushes.Transparent);
        // consola de Forja: ↑/↓ recorren las órdenes anteriores
        EntradaForjaCaja.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (DataContext is not ScriptIdeViewModel vm || e.Key is not (Avalonia.Input.Key.Up or Avalonia.Input.Key.Down)) return;
            vm.HistorialForja(e.Key == Avalonia.Input.Key.Up ? -1 : 1);
            EntradaForjaCaja.CaretIndex = EntradaForjaCaja.Text?.Length ?? 0;
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Editor.TextChanged += (_, _) =>
        {
            if (_sincronizando || DataContext is not ScriptIdeViewModel vm || vm.Actual is null) return;
            vm.Actual.Contenido = Editor.Text;
        };

        DetachedFromVisualTree += (_, _) => { _subs.Limpiar(); CerrarNavegador(); };
        NavDireccion.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) { Nav_IrA(); e.Handled = true; } };
        DataContextChanged += (_, _) =>
        {
            _subs.Limpiar();
            CerrarNavegador();
            if (DataContext is not ScriptIdeViewModel vm) return;
            // al aprobar, la misión espera a que esta oficina termine de animar antes de enseñar los resultados
            _subs.Evento<Func<System.Threading.Tasks.Task>>(h => vm.EsperarOficina = h, h => { if (vm.EsperarOficina == h) vm.EsperarOficina = null; },
                Oficina.EsperarFinAnimacionAsync);
            Visor.TextoVacio = "Ejecuta tu programa o pulsa un rack del centro de desarrollo: aquí verás la tabla y qué le hace tu código a cada fila.";
            // primera misión de Scripting (y de las sub-etapas 3 y 4): tutorial del jefe de desarrollo, una vez por sub-etapa
            _subs.Evento<Action>(h => Oficina.DiscursoTerminado += h, h => Oficina.DiscursoTerminado -= h, () =>
            {
                if (Principal() is not { } main) return;
                var clave = SQLQuest.Services.Oficina.TutorialesEtapa.ClaveSiPrimera(vm.Mision, main.Misiones);
                if (clave is null || main.Perfil.TutorialesVistos.Contains(clave)) return;
                main.Perfil.TutorialesVistos.Add(clave);
                main.Perfil.Guardar();
                Dispatcher.UIThread.Post(AbrirTutorial, DispatcherPriority.Background);
            });
            _subs.Evento<Action>(h => Guia.Terminada += h, h => Guia.Terminada -= h, () => Editor.Focus());
            // linter en vivo, autocompletado con Tab y colores por tipo de variable

            _inteligencia ??= SQLQuest.Controls.Editor.EditorInteligente.Adjuntar(Editor, SQLQuest.Controls.Editor.AsistenteVacio.Instancia);
            _subs.Evento<Action>(h => _inteligencia.DiagnosticosCambiados += h, h => _inteligencia.DiagnosticosCambiados -= h, () => ActualizarProblemas());
            _subs.Evento<Action>(h => vm.ArchivoActivoCambio += h, h => vm.ArchivoActivoCambio -= h, () => Cargar(vm));
            _subs.Evento<Action>(h => vm.WebActualizada += h, h => vm.WebActualizada -= h, RecargarSiVisible);
            _subs.Evento<Action<string, bool>>(h => vm.DirectorHabla += h, h => vm.DirectorHabla -= h, (texto, error) =>
            {
                if (_plegada) Plegar(false); // si hay algo que ver, la oficina (o el navegador) se abre sola
                Oficina.DirectorDice(texto, error);
            });
            _subs.Evento<NotifyCollectionChangedEventHandler>(h => vm.Salida.CollectionChanged += h, h => vm.Salida.CollectionChanged -= h, (_, e) =>
            {
                if (e.Action == NotifyCollectionChangedAction.Add)
                    Dispatcher.UIThread.Post(() => SalidaScroll.ScrollToEnd(), DispatcherPriority.Background);
            });
            Cargar(vm);
        };
    }

    // ---------------- oficina del banco ----------------

    private void Oficina_Reproducir(object? sender, RoutedEventArgs e) => Oficina.Reproducir();
    private void Oficina_Pausar(object? sender, RoutedEventArgs e) => Oficina.Pausar();
    private void Oficina_Paso(object? sender, RoutedEventArgs e) => Oficina.Paso();
    private void Oficina_Repetir(object? sender, RoutedEventArgs e) => Oficina.Repetir();
    private void Oficina_Director(object? sender, RoutedEventArgs e) { if (_modoNavegador) MostrarNavegador(false); Plegar(false); Oficina.RepetirDiscurso(); }

    // ---------------- tutorial del jefe de desarrollo (guía en vivo) ----------------

    private MainWindowViewModel? Principal() => TopLevel.GetTopLevel(this)?.DataContext as MainWindowViewModel;

    private void Tutorial_Abrir(object? sender, RoutedEventArgs e) => AbrirTutorial();

    private void AbrirTutorial()
    {
        if (DataContext is not ScriptIdeViewModel vm) return;
        Oficina.SaltarDiscurso();
        if (_modoNavegador) MostrarNavegador(false);
        if (_plegada) Plegar(false);
        var clave = SQLQuest.Services.Oficina.TutorialesEtapa.Clave(vm.Mision);
        var pasos = SQLQuest.Services.Oficina.TutorialesEtapa.PasosIde(clave)
            .Select(p => new SQLQuest.Controls.PasoGuia(p.Objetivo.Length == 0 ? null : this.FindControl<Control>(p.Objetivo), p.Titulo, p.Texto))
            .ToList();
        Guia.Iniciar(pasos);
    }
    private void Oficina_Plegar(object? sender, RoutedEventArgs e) => Plegar(!_plegada);

    private void Oficina_Velocidad(object? sender, RoutedEventArgs e)
    {
        _vel = (_vel + 1) % Velocidades.Length;
        Oficina.Velocidad = Velocidades[_vel];
        BotonVelocidad.Content = Velocidades[_vel] < 1 ? "½×" : $"{Velocidades[_vel]:0}×";
    }

    private bool _plegada;

    /// <summary>Pliega el panel de arriba (oficina o navegador) a solo su cabecera para dar todo el espacio al editor (o lo despliega).</summary>
    private void Plegar(bool plegar)
    {
        _plegada = plegar;
        ZonaOficina.IsVisible = !plegar && !_modoNavegador;
        ZonaNavegador.IsVisible = !plegar && _modoNavegador;
        SeparadorOficina.IsVisible = !plegar;
        CentroIde.RowDefinitions[0].Height = plegar ? GridLength.Auto : new GridLength(0.8, GridUnitType.Star);
        BotonPlegar.Content = BotonPlegarNavegador.Content = plegar ? "▾ Mostrar" : "▴ Ocultar";
    }

    // ---------------- 🧭 navegador con JavaScript (Chromium integrado) ----------------

    private SQLQuest.Services.Navegador.INavegador? _nav;
    private bool _modoNavegador;

    private void Navegador_Alternar(object? sender, RoutedEventArgs e) => MostrarNavegador(!_modoNavegador);

    /// <summary>
    /// Cambia la oficina por el navegador (o al revés). La primera vez arranca el servidor de la misión y Chromium; si
    /// Chromium no está o no arranca, la página se abre en el navegador del sistema.
    /// </summary>
    private void MostrarNavegador(bool mostrar)
    {
        if (DataContext is not ScriptIdeViewModel vm) return;
        if (mostrar)
        {
            var url = vm.PrepararNavegador();
            if (url is null) return;
            if (_nav is null)
            {
                _nav = SQLQuest.Services.Navegador.NavegadorWeb.Crear(out var error);
                if (_nav is null)
                {
                    vm.LineaNavegador("🧭 " + error + " Abro la página en el navegador del sistema.", "error");
                    vm.AbrirNavegadorCommand.Execute(null);
                    return;
                }
                _nav.DireccionCambiada += d => NavDireccion.Text = d;
                _nav.TituloCambiado += t => EstadoOficina.Text = t.Length == 0 ? "" : "📄 " + t;
                _nav.EstadoCambiado += (cargando, atras, adelante) =>
                {
                    NavAtras.IsEnabled = atras;
                    NavAdelante.IsEnabled = adelante;
                    NavRecargar.Content = cargando ? "✕" : "⟳";
                };
                _nav.MensajeConsola += (nivel, texto) =>
                    vm.LineaNavegador($"🧭 console.{(nivel == "error" ? "error" : nivel == "aviso" ? "warn" : "log")}: {texto}", nivel == "error" ? "error" : nivel == "aviso" ? "pista" : "tabla");
                _nav.ErrorCarga += t => vm.LineaNavegador("🧭 " + t, "error");
                _nav.Bloqueada += u => vm.LineaNavegador($"🧭 Bloqueado {Recortar(u)}: el navegador del juego solo abre tu servidor local (127.0.0.1). Los CSS/JS van en publico/.", "pista");
                HuecoNavegador.Child = _nav.Vista;
                _nav.Ir(url);
            }
            else if (!SQLQuest.Services.Navegador.NavegadorWeb.EsLocal(_nav.Direccion) || _nav.Direccion.Length == 0
                     || !_nav.Direccion.StartsWith(url, System.StringComparison.Ordinal))
                _nav.Ir(url); // el servidor cambió de puerto (se reinició): vuelta a la portada
            else _nav.Recargar();
        }
        _modoNavegador = mostrar;
        ControlesOficina.IsVisible = !mostrar;
        ControlesNavegador.IsVisible = mostrar;
        TituloCentro.Text = mostrar ? "🧭 NAVEGADOR · TU WEB EN 127.0.0.1" : "💻 CENTRO DE DESARROLLO · EL SQL DE TU PROGRAMA";
        if (!mostrar) EstadoOficina.Text = "";
        Plegar(false);
    }

    private static string Recortar(string u) => u.Length > 70 ? u[..70] + "…" : u;

    private void Nav_Atras(object? sender, RoutedEventArgs e) => _nav?.Atras();
    private void Nav_Adelante(object? sender, RoutedEventArgs e) => _nav?.Adelante();
    private void Nav_Recargar(object? sender, RoutedEventArgs e) => _nav?.Recargar();
    private void Nav_DevTools(object? sender, RoutedEventArgs e) => _nav?.HerramientasDesarrollo();

    private void Nav_Fuera(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ScriptIdeViewModel vm) return;
        var d = _nav?.Direccion ?? "";
        if (SQLQuest.Services.Navegador.NavegadorWeb.EsLocal(d) && d.StartsWith("http", System.StringComparison.Ordinal))
        {
            if (!SQLQuest.Services.Creditos.AbrirLocal(d)) vm.LineaNavegador($"🧭 No he podido abrir tu navegador. Copia esta dirección en él: {d}", "error");
        }
        else vm.AbrirNavegadorCommand.Execute(null);
    }

    /// <summary>Intro en la barra de dirección: «/ruta» (o una dirección completa del servidor local).</summary>
    private void Nav_IrA()
    {
        if (DataContext is not ScriptIdeViewModel vm || _nav is null) return;
        var texto = (NavDireccion.Text ?? "").Trim();
        var baseUrl = vm.PrepararNavegador();
        if (baseUrl is null) return;
        if (texto.Length == 0) texto = "/";
        var url = texto.Contains("://", System.StringComparison.Ordinal) ? texto
            : baseUrl.TrimEnd('/') + (texto.StartsWith('/') ? texto : "/" + texto);
        _nav.Ir(url);
    }

    /// <summary>Al guardar o ejecutar, la página se recarga sola (si se está viendo).</summary>
    private void RecargarSiVisible()
    {
        if (_nav is not null && _modoNavegador && !_plegada) _nav.Recargar();
    }

    private void CerrarNavegador()
    {
        if (_nav is null) return;
        HuecoNavegador.Child = null;
        _nav.Dispose();
        _nav = null;
        if (_modoNavegador) MostrarNavegador(false);
    }

    private void Cargar(ScriptIdeViewModel vm)
    {
        _sincronizando = true;
        Editor.Text = vm.Actual?.Contenido ?? "";
        Editor.IsReadOnly = vm.Actual is null || vm.Actual.SoloLectura;
        var esNexo = vm.Actual?.Ruta.EndsWith(".nx") == true;
        Editor.SyntaxHighlighting = esNexo ? ResaltadoNexo() : null;
        _sincronizando = false;
        // un asistente por archivo: necesita su ruta (app/…, rutas/…) para resolver importaciones y saber si es de Forja
        _asistenteNexo = esNexo ? new SQLQuest.Services.Lenguajes.AsistenteNexo(() => vm.PermitidosEditor, vm.Actual!.Ruta.Replace('\\', '/'), vm.ArchivosProyecto) : null;
        // plantillas de Forja (vistas/*.html) y HTML de publico/: colores, errores y filtros
        var esHtml = vm.Actual?.Ruta.EndsWith(".html", System.StringComparison.OrdinalIgnoreCase) == true;
        SQLQuest.Controls.Editor.IAsistenteCodigo asistente = _asistenteNexo is not null ? _asistenteNexo
            : esHtml ? new SQLQuest.Services.Lenguajes.AsistentePlantilla(vm.Actual!.Ruta, () => vm.PermitidosEditor, vm.ArchivosProyecto)
            : SQLQuest.Controls.Editor.AsistenteVacio.Instancia;
        _inteligencia?.CambiarAsistente(asistente);
    }

    private SQLQuest.Controls.Editor.EditorInteligente? _inteligencia;
    private readonly SuscripcionesVm _subs = new();
    private SQLQuest.Services.Lenguajes.AsistenteNexo? _asistenteNexo;

    private void ActualizarProblemas()
    {
        if (_inteligencia is null || this.FindControl<TextBlock>("ProblemasEditor") is not { } t) return;
        var l = _inteligencia.Diagnosticos;
        var e = l.Count(d => d.Gravedad == SQLQuest.Controls.Editor.Gravedad.Error);
        var a = l.Count(d => d.Gravedad == SQLQuest.Controls.Editor.Gravedad.Aviso);
        var i = l.Count - e - a;
        t.Text = $"✖ {e}   ⚠ {a}   ● {i}" + (e + a > 0 ? "   " + l.OrderBy(d => d.Gravedad).First().Mensaje : "   sin problemas") ;
        t.Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(e > 0 ? "#F14C4C" : a > 0 ? "#E2C044" : "#64748B"));
    }

    private static IHighlightingDefinition? ResaltadoNexo()
    {
        if (_nexo is not null) return _nexo;
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("SQLQuest.Assets.Nexo.xshd");
            if (s is null) return null;
            using var r = XmlReader.Create(s);
            _nexo = HighlightingLoader.Load(r, HighlightingManager.Instance);
        }
        catch
        {
            _nexo = null;
        }
        return _nexo;
    }

    // ---------------- visor de la tabla en tiempo real ----------------

    private void Visor_Alternar(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var mostrar = !Visor.IsVisible;
        Visor.IsVisible = mostrar;
        SeparadorVisor.IsVisible = mostrar;
        ZonaOficina.ColumnDefinitions[1].Width = new Avalonia.Controls.GridLength(mostrar ? 5 : 0);
        ZonaOficina.ColumnDefinitions[2].MinWidth = mostrar ? 200 : 0;
        ZonaOficina.ColumnDefinitions[2].Width = new Avalonia.Controls.GridLength(mostrar ? 290 : 0);
    }
}
