// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Models;

namespace SQLQuest.ViewModels;

/// <summary>
/// Pantalla de victoria final tras superar el JEFE FINAL (nivel 8):
/// resumen de toda la carrera del jugador en Bancomax.
/// </summary>
public class VictoryViewModel : ViewModelBase
{
    private readonly MainWindowViewModel _main;

    public VictoryViewModel(MainWindowViewModel main)
    {
        _main = main;
        VolverAlInicioCommand = new RelayCommand(() => _main.MostrarInicio());
    }

    public RelayCommand VolverAlInicioCommand { get; }

    public string Titulo => "Ascenso en Bancomax completado";

    public string TextoFelicitacion =>
        "Has construido el esquema empresarial BANCOMAX con tus propias manos: tablas, claves " +
        "ajenas, índices, transacciones e informes con JOIN y GROUP BY. El directorio aprueba tu " +
        "ascenso definitivo. Sigue jugando misiones para acumular XP hasta consolidarte como DBA Maestro.";

    // ---- Resumen de la carrera (perfil persistente) ----
    public string NombreRango => RankCalculator.NombreRango(_main.Perfil.XpTotal);
    public int XpTotal => _main.Perfil.XpTotal;
    /// <summary>Desglose de la XP total: campaña (abre etapas) y entrenamiento (abre retos).</summary>
    public string XpDesglose => $"🏆 XP campaña {_main.Perfil.XpCampana} · 🎓 XP entrenamiento {_main.Perfil.XpEntrenamientoTotal}";
    public int Monedas => _main.Perfil.Monedas;
    public string ObjetivosTexto => $"{_main.Perfil.ObjetivosCompletados} objetivos superados";
    public string EjecucionesTexto => $"{_main.Perfil.EjecucionesRealizadas} sentencias ejecutadas";
    public string NivelesCompletadosTexto => $"{_main.Perfil.NivelesCompletados.Count} de {_main.Misiones.TotalMisiones}";
}
