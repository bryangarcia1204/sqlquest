// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;

namespace SQLQuest.Views;

/// <summary>
/// Suscripciones de una vista a los eventos de su ViewModel. El ViewModel puede vivir más que la vista
/// (al ir a la Guía, al Manual o a ⚙ Entorno se conserva y al volver se crea una vista nueva): si la vista
/// vieja no se desuscribe, el ViewModel la mantiene viva entera (oficina, diagrama, editor) y sus
/// manejadores se siguen ejecutando. Se limpian al quitar la vista de la pantalla o al cambiar de ViewModel.
/// </summary>
public sealed class SuscripcionesVm
{
    private readonly List<Action> _quitar = new();

    public void Evento<T>(Action<T> poner, Action<T> quitar, T manejador) where T : Delegate
    {
        poner(manejador);
        _quitar.Add(() => quitar(manejador));
    }

    public void Limpiar()
    {
        foreach (var q in _quitar) { try { q(); } catch { /* el VM ya no existe */ } }
        _quitar.Clear();
    }
}
