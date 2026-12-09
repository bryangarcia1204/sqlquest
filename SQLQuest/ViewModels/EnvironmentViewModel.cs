// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using SQLQuest.Models;
using SQLQuest.Services.Sandbox;

namespace SQLQuest.ViewModels;

/// <summary>Fila de servicio con acciones en la pantalla de configuración.</summary>
public sealed class ServicioEntornoVm : ViewModelBase
{
    private readonly EnvironmentViewModel _padre;
    public ServicioSandbox Servicio { get; }
    public ServicioChipVm Chip { get; }

    public ServicioEntornoVm(ServicioSandbox s, EnvironmentViewModel padre)
    {
        Servicio = s;
        _padre = padre;
        Chip = new ServicioChipVm(s);
        IniciarCommand = new RelayCommand(async () => await _padre.Ejecutar($"Iniciando {s.Nombre}…",
            () => SandboxManager.PrepararServicioAsync(s, _padre.Progreso)));
        DetenerCommand = new RelayCommand(async () => await _padre.Ejecutar($"Deteniendo {s.Nombre}…", async () =>
        {
            await SandboxManager.ControlarAsync(s, "stop");
            await SandboxManager.RefrescarAsync(s);
        }));
        RecrearCommand = new RelayCommand(async () => await _padre.Ejecutar($"Recreando {s.Nombre} desde cero…",
            () => SandboxManager.RecrearAsync(s, _padre.Progreso)));
    }

    public string Imagen => Servicio.Imagen;
    public string Puerto => $"127.0.0.1:{Servicio.PuertoHost} → {Servicio.PuertoInterno}";
    public string Credenciales => Servicio.Clave switch
    {
        "postgres" => $"usuario {SandboxManager.Usuario} · clave {SandboxManager.Clave} · base {SandboxManager.BaseLab}",
        "mysql" => $"usuario root (o {SandboxManager.Usuario}) · clave {SandboxManager.Clave} · base {SandboxManager.BaseLab}",
        _ => "sin contraseña · base lógica 1 para misiones"
    };
    public RelayCommand IniciarCommand { get; }
    public RelayCommand DetenerCommand { get; }
    public RelayCommand RecrearCommand { get; }
    public void Refrescar() => Chip.Refrescar();
}

/// <summary>
/// Configuración del entorno virtual: estado de Docker y de cada contenedor,
/// arranque/parada/recreación y elección entre Docker y el sandbox propio.
/// </summary>
public sealed class EnvironmentViewModel : ViewModelBase, IDisposable
{
    private readonly MainWindowViewModel _main;
    private bool _ocupado;

    public ObservableCollection<ServicioEntornoVm> Servicios { get; } = new();
    public ObservableCollection<LogLineaVm> Log { get; } = new();

    public RelayCommand VolverCommand { get; }
    public RelayCommand ReintentarCommand { get; }
    public RelayCommand DetenerTodoCommand { get; }
    public RelayCommand AlternarSandboxCommand { get; }
    public RelayCommand AbrirEtapasCommand { get; }

    public EnvironmentViewModel(MainWindowViewModel main)
    {
        _main = main;
        foreach (var s in SandboxManager.Servicios) Servicios.Add(new ServicioEntornoVm(s, this));
        VolverCommand = new RelayCommand(_main.VolverDeEntorno, () => !_ocupado);
        ReintentarCommand = new RelayCommand(async () => await Ejecutar("Re-detectando Docker y contenedores…",
            () => SandboxManager.PrepararAsync(new Progress<ProgresoSandbox>(p => Agregar(p.Mensaje, p.Clase)))), () => !_ocupado);
        DetenerTodoCommand = new RelayCommand(async () => await Ejecutar("Deteniendo todos los contenedores…", SandboxManager.DetenerTodoAsync), () => !_ocupado);
        AlternarSandboxCommand = new RelayCommand(() =>
        {
            SandboxManager.ForzarSandboxPropio = !SandboxManager.ForzarSandboxPropio;
            _main.Perfil.PreferirSandboxPropio = SandboxManager.ForzarSandboxPropio;
            _main.Perfil.Guardar();
            Agregar(SandboxManager.ForzarSandboxPropio
                ? "Sandbox propio activado: las nuevas misiones Redis usarán el emulador; PostgreSQL/MySQL necesitan Docker."
                : "Docker activado: pulsa «Re-detectar» para arrancar los contenedores.", "pista");
            Refrescar();
        });
        AbrirEtapasCommand = new RelayCommand(() =>
        {
            foreach (var e in Carrera.Etapas)
                if (!_main.Perfil.EtapasDesbloqueadasManual.Contains(e.Clave)) _main.Perfil.EtapasDesbloqueadasManual.Add(e.Clave);
            _main.Perfil.Guardar();
            Agregar("Modo profesor: todas las etapas quedan abiertas en este perfil.", "pista");
        });
        Agregar(SandboxManager.DockerDisponible ? $"Docker {SandboxManager.VersionDocker} detectado." : "Docker no detectado: modo sandbox propio.", SandboxManager.DockerDisponible ? "exito" : "pista");
        SandboxManager.Cambio += Refrescar;
    }

    /// <summary>SandboxManager.Cambio es estático: sin desuscribirse, cada visita a ⚙ Entorno dejaba un VM vivo para siempre.</summary>
    public void Dispose() => SandboxManager.Cambio -= Refrescar;

    /// <summary>Beta: abre todas las etapas y misiones para probarlas.</summary>
    public bool ModoDebug
    {
        get => _main.Perfil.ModoDebug;
        set
        {
            if (_main.Perfil.ModoDebug == value) return;
            _main.Perfil.ModoDebug = value;
            _main.Perfil.Guardar();
            OnPropertyChanged();
            Agregar(value
                ? "🐞 Modo debug activado: todas las etapas y misiones de todos los modos quedan abiertas para probarlas."
                : "Modo debug desactivado: vuelve la progresión normal (por misiones completadas y por XP).", "pista");
        }
    }

    public string DockerTexto => SandboxManager.DockerDisponible
        ? $"Docker {SandboxManager.VersionDocker} disponible"
        : "Docker no disponible";
    public string ModoTexto => SandboxManager.UsaDocker
        ? "MODO: contenedores Docker aislados (recomendado)"
        : SandboxManager.UsaIncluidos
            ? "MODO: servidores incluidos en el juego (PostgreSQL y MySQL portables, sin Docker ni instalación)"
            : "MODO: sandbox propio del juego (SQLite + emulador Redis + FS virtual Nexo)";
    public string TextoAlternar => SandboxManager.ForzarSandboxPropio ? "🐳 Usar Docker" : "🧪 Usar sandbox propio";
    public bool Ocupado => _ocupado;

    public string Explicacion =>
        "¿Por qué Docker? Cada servidor de base de datos corre dentro de un contenedor: escucha solo en 127.0.0.1, " +
        "no puede ver tus carpetas, tiene 512 MB de memoria como máximo y se puede borrar y recrear en segundos. " +
        "Así puedes romper, tirar y restaurar servidores sin riesgo para tu PC. Sin Docker, el juego usa su propio " +
        "sandbox: SQLite en la carpeta del juego, un emulador Redis en memoria y un sistema de archivos virtual para Nexo " +
        "(las etapas PostgreSQL y MySQL requieren Docker).";

    public string InstalarDocker =>
        "Instalar Docker en Linux: sudo apt install docker.io  ·  sudo systemctl enable --now docker  ·  sudo usermod -aG docker $USER (cierra sesión)\n" +
        "Windows/macOS: instala Docker Desktop y ábrelo antes del juego. Podman con el alias «docker» también sirve.";

    internal Action<string, string, double> Progreso => (m, c, _) => Agregar(m, c);

    internal async Task Ejecutar(string titulo, Func<Task> accion)
    {
        if (_ocupado) return;
        _ocupado = true;
        Notificar();
        Agregar(titulo, "sql");
        try
        {
            using (SQLQuest.Services.Espera.Iniciar(titulo)) await Task.Run(accion);
        }
        catch (Exception ex)
        {
            Agregar("Error: " + ex.Message, "error");
        }
        _ocupado = false;
        Notificar();
        Refrescar();
        Agregar("Hecho.", "exito");
    }

    private void Agregar(string texto, string clase) =>
        Avalonia.Threading.Dispatcher.UIThread.Post(() => Log.Insert(0, new LogLineaVm(new Services.LineaSalida(texto, clase))));

    private void Notificar()
    {
        OnPropertyChanged(nameof(Ocupado));
        VolverCommand.RaiseCanExecuteChanged();
        ReintentarCommand.RaiseCanExecuteChanged();
        DetenerTodoCommand.RaiseCanExecuteChanged();
    }

    private void Refrescar() => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
    {
        foreach (var s in Servicios) s.Refrescar();
        OnPropertyChanged(nameof(DockerTexto));
        OnPropertyChanged(nameof(ModoTexto));
        OnPropertyChanged(nameof(TextoAlternar));
    });
}
