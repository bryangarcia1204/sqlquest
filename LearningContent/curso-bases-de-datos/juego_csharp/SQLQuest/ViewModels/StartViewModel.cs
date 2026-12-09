using System;
using System.Collections.ObjectModel;
using SQLQuest.Models;

namespace SQLQuest.ViewModels;

/// <summary>Elemento de la lista de misiones de la pantalla de inicio.</summary>
public class LevelItemViewModel
{
    public int Numero { get; }
    public string Titulo { get; }
    public int TotalObjetivos { get; }
    public int XpRecompensa { get; }
    public bool Desbloqueado { get; }
    public bool Completado { get; }
    public RelayCommand EntrarCommand { get; }

    public LevelItemViewModel(int numero, string titulo, int totalObjetivos, int xpRecompensa,
        bool desbloqueado, bool completado, Action<int, ModoJuego> entrar)
    {
        Numero = numero;
        Titulo = titulo;
        TotalObjetivos = totalObjetivos;
        XpRecompensa = xpRecompensa;
        Desbloqueado = desbloqueado;
        Completado = completado;
        EntrarCommand = new RelayCommand(() => entrar(numero, Modo));
    }

    /// <summary>Modo de juego con el que se abrira la mision (lo fija el selector).</summary>
    public ModoJuego Modo { get; set; } = ModoJuego.Guiado;

    public string Etiqueta => Numero == 8 ? "Nivel 8 · JEFE" : $"Nivel {Numero}";
    public bool EsJefe => Numero == 8;
    public string Resumen => $"{TotalObjetivos} objetivos · +{XpRecompensa} XP";
    public string Estado => Completado ? "Completado" : Desbloqueado ? "Disponible" : "Bloqueado";
    public bool MostrarCandado => !Desbloqueado;
}

/// <summary>
/// Pantalla de inicio: perfil del jugador, rango actual, monedas, XP,
/// acceso a las misiones y reinicio del perfil.
/// </summary>
public class StartViewModel : ViewModelBase
{
    private readonly MainWindowViewModel _main;

    public ObservableCollection<LevelItemViewModel> Niveles { get; } = new();

    /// <summary>Modo de juego seleccionado para entrar a las misiones.</summary>
    public ModoJuego ModoActual { get; private set; } = ModoJuego.Guiado;

    public StartViewModel(MainWindowViewModel main)
    {
        _main = main;
        ReconstruirNiveles();

        JugarCommand = new RelayCommand(Jugar);
        ContinuarCommand = new RelayCommand(Continuar);
        ModoGuiadoCommand = new RelayCommand(() => CambiarModo(ModoJuego.Guiado));
        ModoEmpresaCommand = new RelayCommand(() => CambiarModo(ModoJuego.Empresa));
        ReiniciarPerfilCommand = new RelayCommand(() =>
        {
            _main.Perfil.Reiniciar();
            ReconstruirNiveles();
            RefrescarPerfil();
        });
    }

    public RelayCommand JugarCommand { get; }
    public RelayCommand ContinuarCommand { get; }
    public RelayCommand ModoGuiadoCommand { get; }
    public RelayCommand ModoEmpresaCommand { get; }
    public RelayCommand ReiniciarPerfilCommand { get; }

    // ---- Selector de modo ----
    private void CambiarModo(ModoJuego modo)
    {
        if (ModoActual == modo) return;
        ModoActual = modo;
        ReconstruirNiveles();
        OnPropertyChanged(nameof(TextoModoGuiado));
        OnPropertyChanged(nameof(TextoModoEmpresa));
        OnPropertyChanged(nameof(DescripcionModo));
    }

    public string TextoModoGuiado => ModoActual == ModoJuego.Guiado
        ? "🧩 MODO GUIADO — SQL paso a paso  ● ACTIVO"
        : "🧩 MODO GUIADO — SQL paso a paso";

    public string TextoModoEmpresa => ModoActual == ModoJuego.Empresa
        ? "🏦 MODO EMPRESA — Banco SQL  ● ACTIVO"
        : "🏦 MODO EMPRESA — Banco SQL";

    public string DescripcionModo => ModoActual == ModoJuego.Guiado
        ? "Plug and play: cada misión se divide en pasos con SQL ya escrito y huecos que completas con las palabras clave (CREATE TABLE, WHERE, JOIN...). Se ejecuta contra una base SQLite real y aprendes la sintaxis escribiendo lo justo."
        : "Consola IDE del banco: escribes SQL libre sobre una base SQLite real (se crea como archivo .db), con explorador de esquemas, carga masiva, backups y verificación de la misión.";

    // ---- Datos del perfil para la UI ----
    public string NombreJugador => "Becario de Bancomax";
    public string NombreRango => RankCalculator.NombreRango(_main.Perfil.XpTotal);
    public int XpTotal => _main.Perfil.XpTotal;
    public int Monedas => _main.Perfil.Monedas;
    public string ObjetivosTexto => $"{_main.Perfil.ObjetivosCompletados} objetivos superados";
    public string EjecucionesTexto => $"{_main.Perfil.EjecucionesRealizadas} sentencias ejecutadas";
    public string NivelesCompletadosTexto => $"{_main.Perfil.NivelesCompletados.Count} de {_main.Misiones.TotalMisiones}";

    public string ProgresoRangoTexto
    {
        get
        {
            var xp = _main.Perfil.XpTotal;
            var indice = RankCalculator.IndiceRango(xp);
            if (indice + 1 >= RankCalculator.Rangos.Length)
            {
                return "Has alcanzado el rango máximo: DBA Maestro";
            }
            var siguiente = RankCalculator.Rangos[indice + 1];
            return $"{xp} / {siguiente.XpMinimo} XP para ascender a {siguiente.Nombre}";
        }
    }

    public double ProgresoRangoValor
    {
        get
        {
            var xp = _main.Perfil.XpTotal;
            var indice = RankCalculator.IndiceRango(xp);
            if (indice + 1 >= RankCalculator.Rangos.Length) return 100.0;
            var actual = RankCalculator.Rangos[indice].XpMinimo;
            var siguiente = RankCalculator.Rangos[indice + 1].XpMinimo;
            if (siguiente <= actual) return 100.0;
            return 100.0 * (xp - actual) / (siguiente - actual);
        }
    }

    // ---- Acciones ----
    private void Jugar()
    {
        // Primer nivel desbloqueado y aun no completado (o el nivel 1 si no hay ninguno).
        var perfil = _main.Perfil;
        var objetivo = 1;
        for (var n = 1; n <= 8; n++)
        {
            if (EstaDesbloqueado(n) && !perfil.NivelesCompletados.Contains(n))
            {
                objetivo = n;
                break;
            }
        }
        _main.IniciarNivel(objetivo, ModoActual);
    }

    private void Continuar()
    {
        // El nivel desbloqueado mas alto que aun no esta completado (o el 8 si lo esta todo).
        var perfil = _main.Perfil;
        var objetivo = 8;
        for (var n = 8; n >= 1; n--)
        {
            if (EstaDesbloqueado(n) && !perfil.NivelesCompletados.Contains(n))
            {
                objetivo = n;
                break;
            }
        }
        _main.IniciarNivel(objetivo, ModoActual);
    }

    private bool EstaDesbloqueado(int nivel) =>
        nivel <= _main.Perfil.NivelDesbloqueado ||
        RankCalculator.NivelDesbloqueado(nivel, _main.Perfil.XpTotal);

    private void ReconstruirNiveles()
    {
        Niveles.Clear();
        for (var n = 1; n <= 8; n++)
        {
            var numero = n;
            Niveles.Add(new LevelItemViewModel(
                n,
                _main.Misiones.DeNivel(n)?.Titulo ?? $"Nivel {n}",
                _main.Misiones.ConteoObjetivos(n),
                _main.Misiones.XpDeNivel(n),
                EstaDesbloqueado(n),
                _main.Perfil.NivelesCompletados.Contains(n),
                _main.IniciarNivel)
            {
                Modo = ModoActual
            });
        }
    }

    /// <summary>Notifica explicitamente los cambios del perfil en pantalla.</summary>
    private void RefrescarPerfil()
    {
        OnPropertyChanged(nameof(NombreRango));
        OnPropertyChanged(nameof(XpTotal));
        OnPropertyChanged(nameof(Monedas));
        OnPropertyChanged(nameof(ObjetivosTexto));
        OnPropertyChanged(nameof(EjecucionesTexto));
        OnPropertyChanged(nameof(NivelesCompletadosTexto));
        OnPropertyChanged(nameof(ProgresoRangoTexto));
        OnPropertyChanged(nameof(ProgresoRangoValor));
    }
}
