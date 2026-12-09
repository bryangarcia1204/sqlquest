// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
namespace SQLQuest.Models;

/// <summary>Lo que se apuntó en el perfil al terminar una misión.</summary>
public sealed record ResultadoRecompensa(int Xp, int Monedas, bool PrimeraVez, string RangoAntes, string RangoDespues)
{
    public bool SubioDeRango => RangoAntes != RangoDespues;

    /// <summary>Pestaña desde la que se jugó (decide el tipo de XP).</summary>
    public ContextoJuego Contexto { get; init; } = ContextoJuego.Campana;

    /// <summary>Ámbito de la XP de entrenamiento ("postgres", "scripting:3"…); vacío si fue XP de campaña.</summary>
    public string Ambito { get; init; } = "";

    public bool EsEntrenamiento => Contexto.EsEntrenamiento();

    /// <summary>"+80 XP de campaña" o "+80 XP de entrenamiento (PostgreSQL)".</summary>
    public string TextoXp => Recompensas.TextoXp(Xp, EsEntrenamiento, Ambito);
}

/// <summary>
/// Regla ÚNICA de recompensas para todas las pantallas (misión SQL/Redis, modo Banco e IDE de Nexo).
/// Antes cada pantalla tenía la suya: repetir la misión 1 daba XP completa cada vez y bastaba con
/// repetirla ~45 veces para abrir PostgreSQL sin aprender nada.
///   · Primera vez: la XP calculada por la pantalla (con sus penalizaciones por pistas) y las monedas de la misión.
///   · Repetición: 0 XP y <see cref="MonedasRepeticion"/> monedas (repasar sigue teniendo un pequeño premio).
/// Dos tipos de XP que NUNCA se suman para desbloquear:
///   · Campaña y retos (desafíos) → <see cref="PlayerProfile.XpCampana"/>: abre las etapas. «Primera vez» = no está
///     en NivelesCompletados.
///   · Estudiante y Empresarial → <see cref="PlayerProfile.XpEntrenamiento"/> del ámbito de la misión: abre los retos.
///     Cada modo premia por separado la primera vez («estudiante:ID», «empresa:ID»).
/// XpTotal suma las dos y solo sirve para el rango.
/// </summary>
public static class Recompensas
{
    public const int MonedasRepeticion = 10;

    public static ResultadoRecompensa Aplicar(PlayerProfile perfil, Mission mision, int xpPrimeraVez, int ejecuciones,
        ContextoJuego contexto = ContextoJuego.Campana)
    {
        // un reto es siempre reto, se abra desde donde se abra (cuenta como campaña)
        if (mision.EsDesafio || (mision.Campana == "banco" && mision.Aleatoria)) contexto = ContextoJuego.Desafio;
        var entrenamiento = contexto.EsEntrenamiento();
        var clave = PlayerProfile.ClaveEntrenamiento(contexto, mision.Id);
        var nuncaHecha = !perfil.CompletadaEnAlgunModo(mision.Id);
        var primera = entrenamiento
            ? !perfil.CompletadasEntrenamiento.Contains(clave)
            : !perfil.NivelesCompletados.Contains(mision.Id);
        var xp = primera ? Math.Max(0, xpPrimeraVez) : 0;
        var monedas = primera ? mision.MonedasRecompensa : MonedasRepeticion;
        var antes = RankCalculator.NombreRango(perfil.XpTotal);
        var ambito = entrenamiento ? Carrera.Ambito(mision) : "";

        perfil.XpTotal += xp;
        perfil.Monedas += monedas;
        perfil.EjecucionesRealizadas += ejecuciones;
        if (entrenamiento) perfil.XpEntrenamiento[ambito] = perfil.XpEntrenamientoDe(ambito) + xp;
        else perfil.XpCampana += xp;
        if (primera)
        {
            // los objetivos superados se cuentan una vez por misión, no una por modo
            if (nuncaHecha) perfil.ObjetivosCompletados += mision.Objetivos.Count;
            if (entrenamiento) perfil.CompletadasEntrenamiento.Add(clave);
            else perfil.NivelesCompletados.Add(mision.Id);
        }
        return new ResultadoRecompensa(xp, monedas, primera, antes, RankCalculator.NombreRango(perfil.XpTotal))
        {
            Contexto = contexto,
            Ambito = ambito
        };
    }

    /// <summary>Texto de la XP ganada para mensajes y la pantalla de resultados.</summary>
    public static string TextoXp(int xp, bool entrenamiento, string ambito) => entrenamiento
        ? $"+{xp} XP de entrenamiento ({Carrera.NombreAmbito(ambito)})"
        : $"+{xp} XP de campaña";
}
