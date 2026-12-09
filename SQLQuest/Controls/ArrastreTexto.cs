// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using Avalonia.Interactivity;
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace SQLQuest.Controls;

/// <summary>
/// Arrastrar fichas de texto (tablas, columnas, valores) a cualquier caja de texto: editor, terminal o hueco.
/// Un toque sin arrastrar llama a <c>alTocar</c>.
/// </summary>
public static class ArrastreTexto
{
    private sealed class Pendiente
    {
        public required Control Origen;
        public required string Token;
        public required PointerPressedEventArgs Evento;
        public required Point Inicio;
        public Action? AlTocar;
        public bool Iniciado;
    }

    private static Pendiente? _pendiente;

    /// <summary>Llamar desde PointerPressed de la ficha.</summary>
    public static void Pulsar(Control origen, PointerPressedEventArgs e, string token, Action? alTocar)
    {
        if (!e.GetCurrentPoint(origen).Properties.IsLeftButtonPressed) return;
        Cancelar();
        _pendiente = new Pendiente { Origen = origen, Token = token, Evento = e, Inicio = e.GetPosition(origen), AlTocar = alTocar };
        origen.PointerMoved += Movido;
        origen.PointerReleased += Soltado;
        e.Pointer.Capture(origen);
        e.Handled = true;
    }

    private static async void Movido(object? sender, PointerEventArgs e)
    {
        if (_pendiente is not { Iniciado: false } p || !ReferenceEquals(sender, p.Origen)) return;
        var d = e.GetPosition(p.Origen) - p.Inicio;
        if (d.X * d.X + d.Y * d.Y < 36) return; // 6 px: un toque no es un arrastre
        p.Iniciado = true;
        Desenganchar(p);
        e.Pointer.Capture(null);
        try
        {
            var datos = new DataTransfer();
            datos.Add(DataTransferItem.CreateText(p.Token));
            await DragDrop.DoDragDropAsync(p.Evento, datos, DragDropEffects.Copy);
        }
        finally
        {
            if (ReferenceEquals(_pendiente, p)) _pendiente = null;
        }
    }

    private static void Soltado(object? sender, PointerReleasedEventArgs e)
    {
        if (_pendiente is not { } p || !ReferenceEquals(sender, p.Origen)) return;
        var tocar = p.AlTocar;
        Cancelar();
        tocar?.Invoke();
    }

    private static void Desenganchar(Pendiente p)
    {
        p.Origen.PointerMoved -= Movido;
        p.Origen.PointerReleased -= Soltado;
    }

    private static void Cancelar()
    {
        if (_pendiente is not { } p) return;
        Desenganchar(p);
        p.Evento.Pointer.Capture(null);
        _pendiente = null;
    }

    /// <summary>
    /// Permite soltar texto en cualquier TextBox dentro de <paramref name="raiz"/> (también los huecos de los pasos guiados).
    /// El texto se inserta donde está el cursor de esa caja, con un espacio de separación si hace falta.
    /// </summary>
    public static void HabilitarSoltar(Control raiz)
    {
        DragDrop.SetAllowDrop(raiz, true);
        raiz.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            var vale = (CajaBajo(e) is not null || EditorBajo(e) is not null) && e.DataTransfer.Contains(DataFormat.Text);
            e.DragEffects = vale ? DragDropEffects.Copy : DragDropEffects.None;
            if (EditorBajo(e) is { } ed) MoverCursor(ed, e);
            e.Handled = true;
        }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        raiz.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            if (e.Handled) return;
            var token = e.DataTransfer.TryGetText();
            if (string.IsNullOrEmpty(token)) return;
            if (EditorBajo(e) is { } ed)
            {
                if (ed.Editor.IsReadOnly) return;
                MoverCursor(ed, e);
                ed.Insertar(token);
            }
            else if (CajaBajo(e) is { IsReadOnly: false } caja) Insertar(caja, token);
            else return;
            e.DragEffects = DragDropEffects.Copy;
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
    }

    private static SQLQuest.Controls.Editor.EditorCodigo? EditorBajo(DragEventArgs e) =>
        (e.Source as Visual)?.FindAncestorOfType<SQLQuest.Controls.Editor.EditorCodigo>(includeSelf: true);

    /// <summary>Lleva el cursor del editor a donde está el ratón (para soltar justo ahí).</summary>
    private static void MoverCursor(SQLQuest.Controls.Editor.EditorCodigo ed, DragEventArgs e)
    {
        var tv = ed.Editor.TextArea.TextView;
        if (tv.GetPositionFloor(e.GetPosition(tv) + tv.ScrollOffset) is { } pos)
            ed.Editor.TextArea.Caret.Position = pos;
        else ed.Editor.CaretOffset = ed.Editor.Document.TextLength;
    }

    private static TextBox? CajaBajo(DragEventArgs e) =>
        (e.Source as Visual)?.FindAncestorOfType<TextBox>(includeSelf: true);

    public static void Insertar(TextBox caja, string token)
    {
        var texto = caja.Text ?? "";
        var pos = Math.Clamp(caja.CaretIndex, 0, texto.Length);
        var antes = pos > 0 && !char.IsWhiteSpace(texto[pos - 1]) && texto[pos - 1] is not '(' and not '.' ? " " : "";
        var despues = pos < texto.Length && !char.IsWhiteSpace(texto[pos]) && texto[pos] is not ')' and not ',' and not ';' and not '.' ? " " : "";
        var trozo = antes + token + despues;
        caja.Text = texto.Insert(pos, trozo);
        caja.CaretIndex = pos + trozo.Length;
        caja.Focus();
    }
}
