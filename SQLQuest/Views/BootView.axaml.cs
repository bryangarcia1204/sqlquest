// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Threading;
using SQLQuest.ViewModels;

namespace SQLQuest.Views;

public partial class BootView : UserControl
{
    public BootView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is BootViewModel vm)
                vm.Log.CollectionChanged += (_, e) =>
                {
                    if (e.Action == NotifyCollectionChangedAction.Add)
                        Dispatcher.UIThread.Post(() => LogScroll.ScrollToEnd(), DispatcherPriority.Background);
                };
        };
    }

}
