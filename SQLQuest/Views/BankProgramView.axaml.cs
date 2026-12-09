// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Linq;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using SQLQuest.Controls;
using SQLQuest.ViewModels;

namespace SQLQuest.Views;

public partial class BankProgramView : UserControl
{
    private readonly SQLQuest.Controls.Editor.EditorCodigo? _sqlEditor;
    private PendingPaletteDrag? _pendingDrag;
    private static readonly double[] Velocidades = { 1, 2, 4, 0.5 };
    private int _vel;
    private readonly SuscripcionesVm _subs = new();

    public BankProgramView()
    {
        InitializeComponent();
        _sqlEditor = this.FindControl<SQLQuest.Controls.Editor.EditorCodigo>("SqlEditor");
        Oficina.EstadoCambiado += t => EstadoOficina.Text = t;
        Oficina.VisorCambio += v => Visor.Mostrar(v);
        DetachedFromVisualTree += (_, _) => _subs.Limpiar();
        DataContextChanged += (_, _) =>
        {
            _subs.Limpiar();
            if (DataContext is not BankProgramViewModel vm) return;
            // cuando cambian las tablas o las claves, el linter y los colores se recalculan
            _subs.Evento<System.ComponentModel.PropertyChangedEventHandler>(h => vm.PropertyChanged += h, h => vm.PropertyChanged -= h, (_, e) =>
            {
                if (e.PropertyName is "Oficina" or "Grafo")
                    Dispatcher.UIThread.Post(() => this.FindControl<SQLQuest.Controls.Editor.EditorCodigo>("SqlEditor")?.Refrescar(), DispatcherPriority.Background);
            });
            _subs.Evento<Action<string, bool>>(h => vm.DirectorHabla += h, h => vm.DirectorHabla -= h, (texto, error) => Oficina.DirectorDice(texto, error));
            _subs.Evento<System.Collections.Specialized.NotifyCollectionChangedEventHandler>(h => vm.Output.CollectionChanged += h, h => vm.Output.CollectionChanged -= h, (_, _) =>
                Dispatcher.UIThread.Post(() => TerminalScroll.ScrollToEnd(), DispatcherPriority.Background));
            // la primera vez en el modo Banco, tras el director, la guía en vivo enseña la pantalla
            _subs.Evento<Action>(h => Oficina.DiscursoTerminado += h, h => Oficina.DiscursoTerminado -= h, () =>
            {
                if (vm.GuiaBancoVista) { _sqlEditor?.Focus(); return; }
                vm.GuiaBancoVista = true;
                Dispatcher.UIThread.Post(AbrirGuia, DispatcherPriority.Background);
            });
            _subs.Evento<Action>(h => Guia.Terminada += h, h => Guia.Terminada -= h, () => _sqlEditor?.Focus());
        };

        if (_sqlEditor is not null)
        {
            DragDrop.SetAllowDrop(_sqlEditor, true);
            // túnel: el TextEditor no llega a ver el evento, insertamos nosotros donde está el ratón
            _sqlEditor.AddHandler(DragDrop.DragEnterEvent, Editor_DragEnter, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            _sqlEditor.AddHandler(DragDrop.DragLeaveEvent, Editor_DragLeave, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            _sqlEditor.AddHandler(DragDrop.DragOverEvent, Editor_DragOver, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            _sqlEditor.AddHandler(DragDrop.DropEvent, Editor_Drop, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            if (DataContext is BankProgramViewModel) { }
        }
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

    private void AbrirGuia()
    {
        Oficina.SaltarDiscurso();
        Guia.Iniciar(new List<PasoGuia>
        {
            new(null, "Modo Banco · operaciones de BANCOMAX",
                "Aquí montas el programa SQL con bloques y los empleados del back-office lo ejecutan sentencia a sentencia. Te enseño la pantalla (→ o Enter para avanzar)."),
            new(PanelTicket, "1 · El ticket del encargo",
                "La incidencia del banco y lo que te pide el supervisor. Léelo primero: dice qué tablas hay y qué hay que conseguir."),
            new(PanelObjetivos, "2 · Orden de trabajo",
                "El objetivo que comprobará el supervisor y la barra de progreso del programa (cuántas sentencias se han ejecutado)."),
            new(PanelBloques, "3 · Bloques SQL",
                "Las palabras clave permitidas en este encargo. Arrastra una al editor y se coloca donde tengas el cursor. Tócala para ver su guía. Los nombres de tablas, columnas y valores los escribes tú."),
            new(PanelOficina, "4 · El back-office",
                "Cada archivador es una tabla y cada ficha una fila real. Los empleados hacen lo que dice tu SQL; el director te explica el encargo y comenta el resultado."),
            new(PanelPestanas, "5 · El programa",
                "Tu SQL. «Ejecutar» lanza todo el programa; «Un paso» ejecuta solo la siguiente sentencia para que veas a los empleados con calma. Las pestañas muestran el diagrama, el esquema y la traza."),
            new(PanelTerminal, "6 · Consola del motor",
                "Resultados y errores reales del motor. Si algo falla, lee el error, pulsa Restaurar y corrige."),
            new(PanelAyuda, "7 · Guía del bloque",
                "Al tocar una palabra aquí aparece qué es, qué hace, cómo se escribe, un ejemplo y el error típico. Con «Insertar en el editor» la añades donde tengas el cursor."),
            new(PanelNavegacion, "8 · Entrega",
                "Cuando el supervisor certifica la operación, se habilita la siguiente misión.")
        });
    }

    private void PaletteBlock_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control { DataContext: SqlPaletteBlockViewModel b } && DataContext is BankProgramViewModel vmDoc)
            vmDoc.MostrarDocumentacion(b);
        if (sender is not Control source || source.DataContext is not SqlPaletteBlockViewModel block)
            return;

        if (!e.GetCurrentPoint(source).Properties.IsLeftButtonPressed)
            return;

        // No iniciar el arrastre por un simple clic. Esperar 6 px evita
        // que la previsualización de drag aparezca al tocar accidentalmente el asa.
        CancelPendingDrag();
        var pending = new PendingPaletteDrag(source, block, e, e.GetPosition(source));
        _pendingDrag = pending;
        source.PointerMoved += PaletteBlock_PointerMoved;
        source.PointerReleased += PaletteBlock_PointerReleased;
        e.Pointer.Capture(source);
    }

    private async void PaletteBlock_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pendingDrag is not { } pending || sender is not Control source ||
            !ReferenceEquals(source, pending.Source) || pending.Started)
            return;

        var current = e.GetPosition(source);
        var dx = current.X - pending.StartPoint.X;
        var dy = current.Y - pending.StartPoint.Y;
        if ((dx * dx) + (dy * dy) < 36)
            return;

        pending.Started = true;
        source.PointerMoved -= PaletteBlock_PointerMoved;
        source.PointerReleased -= PaletteBlock_PointerReleased;
        e.Pointer.Capture(null);

        try
        {
            // Transferimos únicamente el fragmento SQL; los identificadores
            // y valores siguen siendo responsabilidad del jugador.
            var transfer = new DataTransfer();
            transfer.Add(DataTransferItem.CreateText(pending.Block.Token));
            await DragDrop.DoDragDropAsync(pending.PressEvent, transfer, DragDropEffects.Copy);
        }
        finally
        {
            if (ReferenceEquals(_pendingDrag, pending))
                _pendingDrag = null;
        }
    }

    private void PaletteBlock_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_pendingDrag is { } pending && ReferenceEquals(sender, pending.Source))
        {
            CancelPendingDrag();
            // tocar (sin arrastrar) muestra la guía del bloque
            PanelAyuda.IsExpanded = true;
            PanelAyuda.BringIntoView();
        }
    }

    private void CancelPendingDrag()
    {
        if (_pendingDrag is not { } pending)
            return;

        pending.Source.PointerMoved -= PaletteBlock_PointerMoved;
        pending.Source.PointerReleased -= PaletteBlock_PointerReleased;
        pending.PressEvent.Pointer.Capture(null);
        _pendingDrag = null;
    }

    private void Editor_DragEnter(object? sender, DragEventArgs e)
    {
        if (_sqlEditor is not null)
            _sqlEditor.BorderBrush = new SolidColorBrush(Color.Parse("#60A5FA"));
    }

    private void Editor_DragLeave(object? sender, DragEventArgs e)
    {
        if (_sqlEditor is not null)
            _sqlEditor.ClearValue(TemplatedControl.BorderBrushProperty);
    }

    private static void Editor_DragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Formats.Contains(DataFormat.Text)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void Editor_Drop(object? sender, DragEventArgs e)
    {
        if (_sqlEditor is null || DataContext is not BankProgramViewModel viewModel)
            return;

        var token = e.DataTransfer.TryGetText();
        if (string.IsNullOrWhiteSpace(token))
            return;

        var ed = _sqlEditor.Editor;
        var tv = ed.TextArea.TextView;
        if (tv.GetPositionFloor(e.GetPosition(tv) + tv.ScrollOffset) is { } pos) ed.TextArea.Caret.Position = pos;
        var nextCaret = viewModel.InsertToken(token, ed.CaretOffset);
        ed.CaretOffset = Math.Clamp(nextCaret, 0, ed.Document.TextLength);
        ed.TextArea.Focus();
        _sqlEditor.ClearValue(TemplatedControl.BorderBrushProperty);
        e.DragEffects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private sealed class PendingPaletteDrag(
        Control source,
        SqlPaletteBlockViewModel block,
        PointerPressedEventArgs pressEvent,
        Point startPoint)
    {
        public Control Source { get; } = source;
        public SqlPaletteBlockViewModel Block { get; } = block;
        public PointerPressedEventArgs PressEvent { get; } = pressEvent;
        public Point StartPoint { get; } = startPoint;
        public bool Started { get; set; }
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

    private void VerTablaEnVisor(string tabla)
    {
        if ((DataContext as BankProgramViewModel) is not { Oficina: { } plan }) return;
        if (!Visor.IsVisible) Visor_Alternar(null, new Avalonia.Interactivity.RoutedEventArgs());
        Visor.Mostrar(SQLQuest.Services.Oficina.Planificador.VistaEstado(tabla, plan.Despues, null, "Estado actual · arrastra sus fichas al editor"));
    }
}
