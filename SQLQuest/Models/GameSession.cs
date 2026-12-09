// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
namespace SQLQuest.Models;

/// <summary>
/// Estado y resultado de una mision completada. La rellena el MissionViewModel
/// y la consume la pantalla de resultados.
/// </summary>
public class GameSession
{
    public int Nivel { get; set; }
    public string TituloNivel { get; set; } = string.Empty;
    /// <summary>"guiado" (huecos paso a paso) o "empresa" (SQL libre).</summary>
    public string Modo { get; set; } = "empresa";
    /// <summary>
    /// Pestaña desde la que se jugó: "campana", "estudiante", "empresa" o "desafio" (<see cref="Contextos.Texto"/>).
    /// Vacío en sesiones de versiones anteriores: entonces se deduce de <see cref="Modo"/> y de la misión.
    /// </summary>
    public string Contexto { get; set; } = "";
    /// <summary>Clave de la etapa de la misión ("sqlite", "postgres"…), para volver a su pantalla.</summary>
    public string Etapa { get; set; } = "";
    /// <summary>La XP ganada es de entrenamiento (si no, de campaña).</summary>
    public bool XpEntrenamiento { get; set; }
    /// <summary>Ámbito de la XP de entrenamiento ("postgres", "scripting:3"…).</summary>
    public string AmbitoXp { get; set; } = "";

    /// <summary>Modo de juego con el que reabrir la misión.</summary>
    public ModoJuego ModoDeJuego => Modo == "guiado" ? ModoJuego.Guiado : Modo == "banco" ? ModoJuego.Banco : ModoJuego.Empresa;
    public bool Aprobado { get; set; }
    public bool EsUltimoNivel { get; set; }

    public int XpGanado { get; set; }
    public int MonedasGanadas { get; set; }
    public int MonedasGastadasEnPistas { get; set; }
    public int ObjetivosCompletados { get; set; }
    public int TotalObjetivos { get; set; }
    public int Ejecuciones { get; set; }
    public bool SolucionRevelada { get; set; }

    public string RangoAnterior { get; set; } = string.Empty;
    public string RangoNuevo { get; set; } = string.Empty;
    public bool SubioDeRango { get; set; }
}
