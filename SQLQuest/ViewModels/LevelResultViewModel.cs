// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Models;

namespace SQLQuest.ViewModels;

/// <summary>
/// Pantalla de resultados de una mision: XP y monedas ganadas, objetivos,
/// ascenso de rango y botones de reintentar o continuar.
/// </summary>
public class LevelResultViewModel : ViewModelBase
{
    private readonly MainWindowViewModel _main;

    public LevelResultViewModel(MainWindowViewModel main, GameSession sesion)
    {
        _main = main;
        Resumen = sesion;

        // se reabre en la misma pestaña (campaña, Estudiante, Empresarial o reto): si no, la XP iría a otro sitio
        var contexto = Contextos.Leer(sesion.Contexto);
        ReintentarCommand = new RelayCommand(() => _main.IniciarNivel(sesion.Nivel, sesion.ModoDeJuego, contexto));
        ContinuarCommand = new RelayCommand(() =>
        {
            if (sesion.Aprobado && sesion.EsUltimoNivel)
            {
                _main.MostrarVictoria();
            }
            else if (_main.Misiones.DeNivel(sesion.Nivel) is { EsDeRed: true } red)
            {
                _main.MostrarRedRetos(red.ServidorRed);
            }
            else if (sesion.Etapa.Length > 0)
            {
                _main.MostrarEtapa(sesion.Etapa, contexto?.Pestana());
            }
            else
            {
                _main.MostrarInicio();
            }
        });
    }

    public GameSession Resumen { get; }

    public RelayCommand ReintentarCommand { get; }
    public RelayCommand ContinuarCommand { get; }

    public bool Aprobado => Resumen.Aprobado;
    public bool Fallo => !Resumen.Aprobado;
    public bool EsModoGuiado => Resumen.Modo == "guiado" || Resumen.Modo == "banco";

    public string TituloResultado => Resumen.Aprobado
        ? $"Misión {Resumen.Nivel} superada"
        : $"Misión {Resumen.Nivel} no superada";

    public string SubtituloResultado => Resumen.Aprobado
        ? (EsModoGuiado
            ? $"{Resumen.TituloNivel}: completaste todos los pasos y la base de datos pasa las verificaciones. Sigues ascendiendo."
            : $"{Resumen.TituloNivel}: todas las verificaciones del banco pasan. Sigues ascendiendo.")
        : (EsModoGuiado
            ? $"{Resumen.TituloNivel}: la base de datos no pasó las verificaciones. Revisa los pasos y reintenta."
            : $"{Resumen.TituloNivel}: la base de datos rechazó tu trabajo. Revisa el log y reintenta.");

    /// <summary>"+80 XP de campaña" o "+80 XP de entrenamiento (PostgreSQL)".</summary>
    public string TextoXp => Recompensas.TextoXp(Resumen.XpGanado, Resumen.XpEntrenamiento, Resumen.AmbitoXp);

    /// <summary>Para qué sirve la XP ganada (debajo de la cifra).</summary>
    public string ExplicacionXp => Resumen.XpEntrenamiento
        ? "La XP de entrenamiento abre los retos de este ámbito."
        : "La XP de campaña abre las etapas siguientes.";
    public string TextoMonedas => $"+{Resumen.MonedasGanadas} monedas";
    public string TextoObjetivos => $"{Resumen.ObjetivosCompletados} de {Resumen.TotalObjetivos} objetivos";
    public string TextoEjecuciones => EsModoGuiado
        ? $"Pasos ejecutados: {Resumen.Ejecuciones}"
        : $"Sentencias ejecutadas: {Resumen.Ejecuciones}";
    public string TextoPistas => Resumen.MonedasGastadasEnPistas > 0
        ? $"Gastadas en pistas: {Resumen.MonedasGastadasEnPistas} monedas"
        : "Sin compras de pistas";
    public string TextoSolucion => Resumen.SolucionRevelada
        ? "Usaste la solución (menos XP)"
        : "Sin ver la solución";

    public string MensajeRango => Resumen.SubioDeRango
        ? $"Ascenso de carrera: de {Resumen.RangoAnterior} a {Resumen.RangoNuevo}"
        : $"Rango actual: {Resumen.RangoNuevo}";

    public bool SubioDeRango => Resumen.SubioDeRango;

    public string TextoContinuar => Resumen.Aprobado && Resumen.EsUltimoNivel
        ? "Ver victoria final"
        : _main.Misiones.DeNivel(Resumen.Nivel) is { EsDeRed: true } ? "Volver al mapa de red"
        : Resumen.Etapa.Length > 0 ? "Volver a la etapa" : "Volver al inicio";
}
