// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using SQLQuest.ViewModels;

namespace SQLQuest.Views;

public partial class ManualView : UserControl
{
    public ManualView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is not ManualViewModel vm) return;
            // al cambiar de capítulo, volver al principio del documento
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ManualViewModel.Version)) Desplazador.Offset = new Vector(0, 0);
            };
        };
    }
}
