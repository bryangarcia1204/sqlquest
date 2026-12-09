using SQLQuest.Models;

namespace SQLQuest.ViewModels;

/// <summary>
/// ViewModel de la ventana principal: se limita a navegar entre pantallas
/// sustituyendo la pagina actual (patron de navegacion con ContentControl).
/// </summary>
public class MainWindowViewModel : ViewModelBase
{
    private ViewModelBase? _paginaActual;

    public PlayerProfile Perfil { get; }

    public MissionBank Misiones { get; }

    public ViewModelBase? PaginaActual
    {
        get => _paginaActual;
        set => SetProperty(ref _paginaActual, value);
    }

    public MainWindowViewModel()
    {
        Perfil = PlayerProfile.Cargar();
        Misiones = MissionBank.Cargar();
        MostrarInicio();
    }

    /// <summary>Muestra la pantalla de inicio (menu principal).</summary>
    public void MostrarInicio() => PaginaActual = new StartViewModel(this);

    /// <summary>
    /// Inicia una mision del nivel indicado (1 a 8) en el modo elegido
    /// (Guiado: huecos paso a paso; Empresa: SQL libre). Ambos usan la misma
    /// pantalla de mision y la misma base SQLite real.
    /// </summary>
    public void IniciarNivel(int nivel, ModoJuego modo)
    {
        PaginaActual = new MissionViewModel(this, nivel, modo);
    }

    /// <summary>Muestra la pantalla de resultados de una mision.</summary>
    public void MostrarResultado(GameSession sesion) =>
        PaginaActual = new LevelResultViewModel(this, sesion);

    /// <summary>Muestra la pantalla de victoria final.</summary>
    public void MostrarVictoria() => PaginaActual = new VictoryViewModel(this);
}
