// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;

namespace SQLQuest.Services;

/// <summary>
/// Puente para que los ViewModels copien texto al portapapeles (terminal, clase, guía) sin depender de las vistas.
/// La aplicación conecta <see cref="Implementacion"/> al arrancar; en pruebas no hace nada.
/// </summary>
public static class Dialogos
{
    /// <summary>(qué se copió, texto): copia y avisa brevemente.</summary>
    public static Action<string, string>? Implementacion { get; set; }

    public static void Copiar(string que, string texto) => Implementacion?.Invoke(que, texto);

    /// <summary>Une las líneas que se ven en pantalla en un único texto para copiar.</summary>
    public static string Unir(IEnumerable<string> lineas) => string.Join("\n", lineas);
}
