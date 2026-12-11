// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Linq;
using System.Collections.Generic;
using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using SQLQuest.Controls;
using SQLQuest.ViewModels;

namespace SQLQuest.Views;

public partial class MissionView : UserControl
{
    private static readonly double[] Velocidades = { 1, 2, 4, 0.5 };
    private int _vel;
    private readonly SuscripcionesVm _subs = new();

    public MissionView()
    {
        InitializeComponent();
        Oficina.EstadoCambiado += t => EstadoOficina.Text = t;
        Oficina.VisorCambio += v => Visor.Mostrar(v);
        SQLQuest.Controls.ArrastreTexto.HabilitarSoltar(this);
        DetachedFromVisualTree += (_, _) => _subs.Limpiar();
        DataContextChanged += (_, _) =>
        {
            _subs.Limpiar();
            if (DataContext is not MissionViewModel vm) return;
            // al aprobar, la misión espera a que esta oficina termine de animar antes de enseñar los resultados
            _subs.Evento<Func<System.Threading.Tasks.Task>>(h => vm.EsperarOficina = h, h => { if (vm.EsperarOficina == h) vm.EsperarOficina = null; },
                Oficina.EsperarFinAnimacionAsync);
            if (vm.EsRedis) Visor.TextoVacio = "Ejecuta un comando o pulsa una caja de seguridad de la cámara: aquí verás la clave (string, hash, lista, set…) y qué le pasa a cada elemento.";
            // cuando cambian las tablas o las claves, el linter y los colores se recalculan
            _subs.Evento<System.ComponentModel.PropertyChangedEventHandler>(h => vm.PropertyChanged += h, h => vm.PropertyChanged -= h, (_, e) =>
            {
                if (e.PropertyName is "Oficina" or "Grafo")
                    Dispatcher.UIThread.Post(() => this.FindControl<SQLQuest.Controls.Editor.EditorCodigo>("EditorSql")?.Refrescar(), DispatcherPriority.Background);
            });
            _subs.Evento<NotifyCollectionChangedEventHandler>(h => vm.Log.CollectionChanged += h, h => vm.Log.CollectionChanged -= h, (_, e) =>
            {
                if (e.Action is NotifyCollectionChangedAction.Add)
                    Dispatcher.UIThread.Post(() => TerminalScroll.ScrollToEnd(), DispatcherPriority.Background);
            });
            Tabs.SelectedIndex = vm.EsGuiado ? 1 : 0;
            _subs.Evento<EventHandler<string>>(h => Canvas.TablaActivada += h, h => Canvas.TablaActivada -= h, (_, tabla) => vm.ConsultarTablaCommand.Execute(tabla));
            _subs.Evento<Action<string, bool>>(h => vm.DirectorHabla += h, h => vm.DirectorHabla -= h, (texto, error) => Oficina.DirectorDice(texto, error));
            // en la primera misión, cuando el director termina de hablar empieza la guía en vivo
            _subs.Evento<Action>(h => Oficina.DiscursoTerminado += h, h => Oficina.DiscursoTerminado -= h, () =>
            {
                // primera misión de la etapa: el jefe del departamento da su tutorial (una vez por etapa)
                var main = Principal();
                var mision = main?.Misiones.DeNivel(vm.Nivel);
                var clave = mision is null ? null : SQLQuest.Services.Oficina.TutorialesEtapa.ClaveSiPrimera(mision, main!.Misiones);
                if (clave is not null && !main!.Perfil.TutorialesVistos.Contains(clave))
                {
                    main.Perfil.TutorialesVistos.Add(clave);
                    vm.GuiaInterfazVista = true; // guarda el perfil
                    Dispatcher.UIThread.Post(AbrirGuia, DispatcherPriority.Background);
                    return;
                }
                if (vm.GuiaInterfazVista) { EntradaTerminal.Focus(); return; }
                vm.GuiaInterfazVista = true;
                Dispatcher.UIThread.Post(AbrirGuia, DispatcherPriority.Background);
            });
            _subs.Evento<Action>(h => Guia.Terminada += h, h => Guia.Terminada -= h, () => EntradaTerminal.Focus());
        };
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => EntradaTerminal.Focus(), DispatcherPriority.Background);
    }

    // ---------------- controles de la oficina ----------------

    private void Oficina_Reproducir(object? sender, RoutedEventArgs e) => Oficina.Reproducir();
    private void Oficina_Pausar(object? sender, RoutedEventArgs e) => Oficina.Pausar();
    private void Oficina_Paso(object? sender, RoutedEventArgs e) => Oficina.Paso();
    private void Oficina_Repetir(object? sender, RoutedEventArgs e) => Oficina.Repetir();
    private void Oficina_Director(object? sender, RoutedEventArgs e) => Oficina.RepetirDiscurso();

    private void Oficina_Velocidad(object? sender, RoutedEventArgs e)
    {
        _vel = (_vel + 1) % Velocidades.Length;
        Oficina.Velocidad = Velocidades[_vel];
        BotonVelocidad.Content = Velocidades[_vel] < 1 ? "½×" : $"{Velocidades[_vel]:0}×";
    }

    // ---------------- guía en vivo ----------------

    private void Guia_Abrir(object? sender, RoutedEventArgs e) => AbrirGuia();

    private MainWindowViewModel? Principal() => TopLevel.GetTopLevel(this)?.DataContext as MainWindowViewModel;

    private void AbrirGuia()
    {
        if (DataContext is not MissionViewModel vm) return;
        Oficina.SaltarDiscurso();
        // tutorial de la etapa de esta misión, con la voz del jefe del departamento
        var main = Principal();
        var mision = main?.Misiones.DeNivel(vm.Nivel);
        var clave = mision is null ? "sqlite" : SQLQuest.Services.Oficina.TutorialesEtapa.Clave(mision);
        var pasos = SQLQuest.Services.Oficina.TutorialesEtapa.PasosMision(clave, vm.EsGuiado)
            .Select(p => new PasoGuia(p.Objetivo.Length == 0 ? null : this.FindControl<Control>(p.Objetivo), p.Titulo, p.Texto))
            .ToList();
        Guia.Iniciar(pasos);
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

    // ---------------- fichas de tablas, columnas y valores ----------------

    /// <summary>Arrastrar una ficha la escribe en el editor; tocarla enseña su tabla en el visor.</summary>
    private void Ficha_Pulsar(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (sender is not Avalonia.Controls.Control { DataContext: SQLQuest.Services.Oficina.FichaToken f } origen) return;
        SQLQuest.Controls.ArrastreTexto.Pulsar(origen, e, f.Token, () => VerTablaEnVisor(f.Tabla));
    }

    // ---------------- apartado de comandos Redis ----------------

    private void Comando_Pulsar(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (sender is not Avalonia.Controls.Control { DataContext: SQLQuest.Services.Redis.FichaComando f } origen) return;
        SQLQuest.Controls.ArrastreTexto.Pulsar(origen, e, f.Comando.Nombre, () =>
        {
            if (DataContext is MissionViewModel vm) vm.ComandoElegido = f.Comando;
            PanelGuiaComando.IsExpanded = true;
            PanelGuiaComando.BringIntoView();
        });
    }

    private void InsertarComando_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is MissionViewModel { ComandoElegido: { } c }) InsertarEnEditor(c.Nombre);
    }

    private void InsertarEjemplo_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is MissionViewModel { ComandoElegido: { } c }) InsertarEnEditor(c.Ejemplo);
    }

    private void InsertarEnEditor(string texto)
    {
        Tabs.SelectedIndex = 0;
        EditorSql.Insertar(texto);
    }

    private void VerTablaEnVisor(string tabla)
    {
        if ((DataContext as MissionViewModel) is not { Oficina: { } plan }) return;
        if (!Visor.IsVisible) Visor_Alternar(null, new Avalonia.Interactivity.RoutedEventArgs());
        Visor.Mostrar(SQLQuest.Services.Oficina.Planificador.VistaEstado(tabla, plan.Despues, null, "Estado actual · arrastra sus fichas al editor"));
    }
}
