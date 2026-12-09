// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using SQLQuest.ViewModels;

namespace SQLQuest;

/// <summary>
/// Localiza la vista correspondiente a un ViewModel por convencion de nombres:
/// SQLQuest.ViewModels.XxxViewModel  ->  SQLQuest.Views.XxxView
/// </summary>
public class ViewLocator : IDataTemplate
{
    public Control Build(object? data)
    {
        if (data is null) return new TextBlock { Text = string.Empty };

        var name = data.GetType().FullName!.Replace("ViewModel", "View", StringComparison.Ordinal);
        var type = Type.GetType(name);

        if (type is not null)
        {
            return (Control)Activator.CreateInstance(type)!;
        }

        return new TextBlock { Text = "Vista no encontrada: " + name };
    }

    public bool Match(object? data) => data is ViewModelBase;
}
