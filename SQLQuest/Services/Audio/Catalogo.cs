// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
namespace SQLQuest.Services.Audio;

/// <summary>Efectos de sonido del juego.</summary>
public enum Efecto
{
    Click,
    ConsultaOk,
    Error,
    Objetivo,
    MisionSuperada,
    MisionFallida,
    SubirRango,
    Desbloqueo,
    Notificacion,
    Monedas,
    Victoria,
    Arranque,
    /// <summary>Evento en vivo: ataque o caída en producción.</summary>
    Alarma,
}

/// <summary>Dónde está el jugador: en el trabajo la música baja para no distraer.</summary>
public enum ContextoMusical
{
    Menu,
    Trabajo,
}

/// <summary>
/// Mezcla del juego: volumen relativo de cada efecto, cuánto se separa entre repeticiones
/// y si «agacha» la música mientras suena (los momentos importantes se oyen por encima).
/// </summary>
internal static class Catalogo
{
    public readonly record struct Ajuste(float Ganancia, int SeparacionMs, bool AgachaMusica);

    public static Ajuste De(Efecto e) => e switch
    {
        Efecto.Click => new(0.20f, 35, false),
        Efecto.ConsultaOk => new(0.42f, 120, false),
        Efecto.Error => new(0.55f, 150, false),
        Efecto.Objetivo => new(0.60f, 150, false),
        Efecto.MisionSuperada => new(0.72f, 500, true),
        Efecto.MisionFallida => new(0.58f, 500, true),
        Efecto.SubirRango => new(0.68f, 500, true),
        Efecto.Desbloqueo => new(0.62f, 400, true),
        Efecto.Notificacion => new(0.38f, 250, false),
        Efecto.Monedas => new(0.50f, 120, false),
        Efecto.Victoria => new(0.78f, 1000, true),
        Efecto.Arranque => new(0.50f, 1000, false),
        Efecto.Alarma => new(0.66f, 1500, true),
        _ => new(0.5f, 100, false),
    };
}
