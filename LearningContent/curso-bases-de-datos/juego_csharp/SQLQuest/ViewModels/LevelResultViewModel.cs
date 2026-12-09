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

        ReintentarCommand = new RelayCommand(() =>
            _main.IniciarNivel(sesion.Nivel,
                sesion.Modo == "guiado" ? ModoJuego.Guiado : ModoJuego.Empresa));
        ContinuarCommand = new RelayCommand(() =>
        {
            if (sesion.Aprobado && sesion.EsUltimoNivel)
            {
                _main.MostrarVictoria();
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
    public bool EsModoGuiado => Resumen.Modo == "guiado";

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

    public string TextoXp => $"+{Resumen.XpGanado} XP";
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
        : "Volver al inicio";
}
