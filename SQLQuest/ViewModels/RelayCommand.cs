// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Threading.Tasks;
using System.Windows.Input;

namespace SQLQuest.ViewModels;

/// <summary>
/// Implementacion propia de ICommand (patron RelayCommand) para los bindings MVVM.
/// </summary>
public class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    /// <summary>Se dispara cuando un comando asíncrono falla (la ventana lo muestra como notificación).</summary>
    public static event Action<Exception>? ErrorNoControlado;

    private bool _enCurso;

    /// <summary>
    /// Comando asíncrono: no se puede relanzar mientras corre y sus excepciones se capturan y se
    /// notifican, en vez de tumbar el juego desde un «async void».
    /// </summary>
    public RelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
    {
        _canExecute = canExecute is null ? null : _ => canExecute();
        _execute = async _ =>
        {
            if (_enCurso) return;
            _enCurso = true;
            RaiseCanExecuteChanged();
            try
            {
                await execute();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                ErrorNoControlado?.Invoke(ex);
            }
            finally
            {
                _enCurso = false;
                RaiseCanExecuteChanged();
            }
        };
    }

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_enCurso && (_canExecute?.Invoke(parameter) ?? true);

    public void Execute(object? parameter) => _execute(parameter);

    public void RaiseCanExecuteChanged() =>
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
