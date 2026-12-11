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
        Editor.TextChanged += (_, _) =>
        {
            if (_sincronizando || DataContext is not ScriptIdeViewModel vm || vm.Actual is null) return;
            vm.Actual.Contenido = Editor.Text;
        };

        DetachedFromVisualTree += (_, _) => _subs.Limpiar();
        DataContextChanged += (_, _) =>
        {
            _subs.Limpiar();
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
            _subs.Evento<Action<string, bool>>(h => vm.DirectorHabla += h, h => vm.DirectorHabla -= h, (texto, error) =>
            {
                if (!ZonaOficina.IsVisible) Plegar(false); // si hay algo que ver, la oficina se abre sola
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
    private void Oficina_Director(object? sender, RoutedEventArgs e) { Plegar(false); Oficina.RepetirDiscurso(); }

    // ---------------- tutorial del jefe de desarrollo (guía en vivo) ----------------

    private MainWindowViewModel? Principal() => TopLevel.GetTopLevel(this)?.DataContext as MainWindowViewModel;

    private void Tutorial_Abrir(object? sender, RoutedEventArgs e) => AbrirTutorial();

    private void AbrirTutorial()
    {
        if (DataContext is not ScriptIdeViewModel vm) return;
        Oficina.SaltarDiscurso();
        if (!ZonaOficina.IsVisible) Plegar(false);
        var clave = SQLQuest.Services.Oficina.TutorialesEtapa.Clave(vm.Mision);
        var pasos = SQLQuest.Services.Oficina.TutorialesEtapa.PasosIde(clave)
            .Select(p => new SQLQuest.Controls.PasoGuia(p.Objetivo.Length == 0 ? null : this.FindControl<Control>(p.Objetivo), p.Titulo, p.Texto))
            .ToList();
        Guia.Iniciar(pasos);
    }
    private void Oficina_Plegar(object? sender, RoutedEventArgs e) => Plegar(ZonaOficina.IsVisible);

    private void Oficina_Velocidad(object? sender, RoutedEventArgs e)
    {
        _vel = (_vel + 1) % Velocidades.Length;
        Oficina.Velocidad = Velocidades[_vel];
        BotonVelocidad.Content = Velocidades[_vel] < 1 ? "½×" : $"{Velocidades[_vel]:0}×";
    }

    /// <summary>Pliega la oficina a solo su cabecera para dar todo el espacio al editor (o la despliega).</summary>
    private void Plegar(bool plegar)
    {
        ZonaOficina.IsVisible = !plegar;
        SeparadorOficina.IsVisible = !plegar;
        CentroIde.RowDefinitions[0].Height = plegar ? GridLength.Auto : new GridLength(0.8, GridUnitType.Star);
        BotonPlegar.Content = plegar ? "▾ Mostrar" : "▴ Ocultar";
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
        _inteligencia?.CambiarAsistente(_asistenteNexo is not null ? _asistenteNexo : SQLQuest.Controls.Editor.AsistenteVacio.Instancia);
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
