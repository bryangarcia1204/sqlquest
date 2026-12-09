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
