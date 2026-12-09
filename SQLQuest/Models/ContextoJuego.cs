// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
namespace SQLQuest.Models;

/// <summary>
/// Desde qué pestaña se abrió una misión. Decide qué XP se gana al completarla:
///   · Campaña y Retos (desafíos) → XP de campaña (abre etapas).
///   · Estudiante y Empresarial → XP de entrenamiento de su ámbito (abre los retos).
/// Una misión no sabe en qué modo se juega: el contexto viaja desde la pantalla de selección
/// hasta la pantalla de la misión y la regla de recompensas.
/// </summary>
public enum ContextoJuego
{
    Campana,
    Estudiante,
    Empresa,
    Desafio
}

public static class Contextos
{
    /// <summary>¿Da XP de entrenamiento (Estudiante o Empresarial)?</summary>
    public static bool EsEntrenamiento(this ContextoJuego c) => c is ContextoJuego.Estudiante or ContextoJuego.Empresa;

    /// <summary>Texto que se guarda en <see cref="GameSession.Contexto"/> (y nombre de la pestaña de la pantalla de inicio).</summary>
    public static string Texto(this ContextoJuego c) => c switch
    {
        ContextoJuego.Estudiante => "estudiante",
        ContextoJuego.Empresa => "empresa",
        ContextoJuego.Desafio => "desafio",
        _ => "campana"
    };

    /// <summary>Pestaña de la pantalla de inicio que corresponde al contexto.</summary>
    public static string Pestana(this ContextoJuego c) => c == ContextoJuego.Desafio ? "desafios" : c.Texto();

    /// <summary>Lee el texto guardado; null si está vacío o es desconocido (sesiones de versiones anteriores).</summary>
    public static ContextoJuego? Leer(string? texto) => texto switch
    {
        "campana" => ContextoJuego.Campana,
        "estudiante" => ContextoJuego.Estudiante,
        "empresa" => ContextoJuego.Empresa,
        "desafio" or "desafios" => ContextoJuego.Desafio,
        _ => null
    };

    /// <summary>Contexto de una pestaña de la pantalla de inicio ("campana", "estudiante", "empresa", "desafios").</summary>
    public static ContextoJuego DePestana(string pestana) => Leer(pestana) ?? ContextoJuego.Campana;

    /// <summary>
    /// Pantalla con la que se juega la misión en ese contexto: el Banco plug-and-play (campaña y contratos de
    /// SQLite), huecos guiados (Estudiante) o consola libre (Empresarial, campaña y retos de las demás etapas).
    /// </summary>
    public static ModoJuego Modo(this ContextoJuego c, Mission m) =>
        m.Campana == "banco" ? ModoJuego.Banco
        : c == ContextoJuego.Estudiante ? ModoJuego.Guiado
        : ModoJuego.Empresa;

    /// <summary>
    /// Contexto cuando quien abre la misión no lo indica (sesiones guardadas por versiones anteriores):
    /// se deduce del modo y del tipo de misión.
    /// </summary>
    public static ContextoJuego Inferir(Mission? m, ModoJuego modo)
    {
        if (m is null) return ContextoJuego.Campana;
        if (m.EsDesafio || (m.Campana == "banco" && m.Aleatoria)) return ContextoJuego.Desafio;
        if (m.Campana == "banco") return ContextoJuego.Campana;
        if (modo == ModoJuego.Guiado) return ContextoJuego.Estudiante;
        // las misiones clásicas de SQLite ya no son campaña: en consola libre son el modo Empresarial
        return m.Campana == "clasico" ? ContextoJuego.Empresa : ContextoJuego.Campana;
    }
}
