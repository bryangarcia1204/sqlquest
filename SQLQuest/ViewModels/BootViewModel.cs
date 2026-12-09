// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Threading;
using SQLQuest.Services.Sandbox;

namespace SQLQuest.ViewModels;

/// <summary>Chip de estado de un servidor del entorno virtual.</summary>
public sealed class ServicioChipVm : ViewModelBase
{
    private readonly ServicioSandbox? _servicio;
    private readonly string _nombreFijo;

    public ServicioChipVm(ServicioSandbox? servicio, string nombreFijo = "")
    {
        _servicio = servicio;
        _nombreFijo = nombreFijo;
    }

    public string Nombre => _servicio?.Nombre ?? _nombreFijo;
    public string Contenedor => _servicio?.Contenedor ?? "proceso del juego";
    public string Direccion => _servicio is { Estado: EstadoServicio.Listo } s ? $"127.0.0.1:{s.PuertoHost}" : _servicio?.Detalle ?? "SQLite · Nexo · FS virtual";

    public EstadoServicio Estado => _servicio?.Estado ?? EstadoServicio.Listo;

    public string EstadoTexto => Estado switch
    {
        EstadoServicio.Listo => "● EN LÍNEA",
        EstadoServicio.Iniciando => "◌ INICIANDO",
        EstadoServicio.Emulado => "◐ EMULADO",
        EstadoServicio.Detenido => "○ DETENIDO",
        EstadoServicio.NoDisponible => "✕ NO DISPONIBLE",
        _ => "· EN ESPERA"
    };

    public IBrush Color => new SolidColorBrush(Avalonia.Media.Color.Parse(Estado switch
    {
        EstadoServicio.Listo => "#34D399",
        EstadoServicio.Iniciando => "#22D3EE",
        EstadoServicio.Emulado => "#FBBF24",
        EstadoServicio.Detenido => "#94A3B8",
        EstadoServicio.NoDisponible => "#F87171",
        _ => "#64748B"
    }));

    public void Refrescar()
    {
        OnPropertyChanged(nameof(EstadoTexto));
        OnPropertyChanged(nameof(Color));
        OnPropertyChanged(nameof(Direccion));
        OnPropertyChanged(nameof(Estado));
    }
}

/// <summary>
/// Pantalla de carga: muestra el arranque del entorno virtual (Docker o sandbox propio)
/// como una terminal de arranque y avisa cuando todo está listo.
/// </summary>
public sealed class BootViewModel : ViewModelBase, IDisposable
{
    private readonly MainWindowViewModel _main;
    private readonly CancellationTokenSource _cts = new();
    private double _progreso;
    private bool _terminado;
    private string _estado = "Arrancando…";
    private int _frame;
    private readonly DispatcherTimer _timer;

    public ObservableCollection<LogLineaVm> Log { get; } = new();
    public ObservableCollection<ServicioChipVm> Servicios { get; } = new();

    public RelayCommand ContinuarCommand { get; }
    public RelayCommand SandboxPropioCommand { get; }
    public RelayCommand EntornoCommand { get; }

    public BootViewModel(MainWindowViewModel main)
    {
        _main = main;
        SandboxManager.ForzarSandboxPropio = main.Perfil.PreferirSandboxPropio;
        Servicios.Add(new ServicioChipVm(null, "Sandbox propio"));
        foreach (var s in SandboxManager.Servicios) Servicios.Add(new ServicioChipVm(s));

        ContinuarCommand = new RelayCommand(Continuar, () => _terminado);
        SandboxPropioCommand = new RelayCommand(() =>
        {
            SandboxManager.ForzarSandboxPropio = true;
            _cts.Cancel();
        }, () => !_terminado);
        EntornoCommand = new RelayCommand(() => _main.MostrarEntorno(), () => _terminado);

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(90), DispatcherPriority.Background, (_, _) =>
        {
            _frame++;
            OnPropertyChanged(nameof(Spinner));
            OnPropertyChanged(nameof(Cursor));
        });
        _timer.Start();

        GuardarClaveCommand = new RelayCommand(GuardarClave, () => PedirClave);
        // Instalación nueva: primero la contraseña de los servidores; se crean ya con ella
        if (CredencialesServidores.Pendiente)
        {
            PedirClave = true;
            Agregar("[ AVISO] Primera instalación: elige la contraseña de tus servidores de base de datos.", "pista");
            Estado = "Esperando la contraseña de los servidores…";
        }
        else _ = ArrancarAsync();
    }

    // ---------------- contraseña de los servidores (primera instalación) ----------------

    private bool _pedirClave;
    private string _claveNueva = "";
    private string _claveRepetida = "";
    private string _errorClave = "";

    /// <summary>Se muestra el formulario de contraseña en lugar de arrancar los servidores.</summary>
    public bool PedirClave
    {
        get => _pedirClave;
        private set { if (SetProperty(ref _pedirClave, value)) GuardarClaveCommand?.RaiseCanExecuteChanged(); }
    }
    public string ClaveNueva { get => _claveNueva; set { SetProperty(ref _claveNueva, value); ErrorClave = ""; } }
    public string ClaveRepetida { get => _claveRepetida; set { SetProperty(ref _claveRepetida, value); ErrorClave = ""; } }
    public string ErrorClave { get => _errorClave; private set { SetProperty(ref _errorClave, value); OnPropertyChanged(nameof(HayErrorClave)); } }
    public bool HayErrorClave => _errorClave.Length > 0;
    public string ReglasClave => $"Mínimo {CredencialesServidores.LongitudMinima} caracteres: letras sin tilde, números y  _ . -";
    public RelayCommand GuardarClaveCommand { get; }

    private void GuardarClave()
    {
        if (CredencialesServidores.Validar(ClaveNueva) is { } error) { ErrorClave = error; return; }
        if (ClaveNueva != ClaveRepetida) { ErrorClave = "Las dos contraseñas no coinciden."; return; }
        try { CredencialesServidores.Establecer(ClaveNueva); }
        catch (Exception ex) { ErrorClave = "No se pudo guardar: " + ex.Message; return; }
        // las misiones llevan {{CLAVE}} en enunciados y setup: se cargan de nuevo con la contraseña elegida
        _main.RecargarMisiones();
        ClaveNueva = ClaveRepetida = "";
        PedirClave = false;
        Agregar("[  OK  ] Contraseña guardada solo en este equipo. La verás en ⚙ Entorno si la olvidas.", "exito");
        _ = ArrancarAsync();
    }

    public double Progreso { get => _progreso; private set => SetProperty(ref _progreso, value); }
    public string Estado { get => _estado; private set => SetProperty(ref _estado, value); }
    public bool Terminado
    {
        get => _terminado;
        private set
        {
            if (!SetProperty(ref _terminado, value)) return;
            ContinuarCommand.RaiseCanExecuteChanged();
            SandboxPropioCommand.RaiseCanExecuteChanged();
            EntornoCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(Cargando));
        }
    }
    public bool Cargando => !_terminado;
    public string Spinner => _terminado ? "✓" : "⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏"[_frame % 10].ToString();
    public string Cursor => _frame / 5 % 2 == 0 ? "█" : " ";
    public string Version => $"SQLQuest {Creditos.Version} · motor de carrera DBA";
    public string Lema => "BEGIN; aprender(); COMMIT;";

    private string _notificacion = "";
    public string Notificacion { get => _notificacion; private set { SetProperty(ref _notificacion, value); OnPropertyChanged(nameof(HayNotificacion)); } }
    public bool HayNotificacion => _notificacion.Length > 0;

    private async Task ArrancarAsync()
    {
        Agregar($"[ BOOT ] SQLQuest kernel {Creditos.Version} — iniciando subsistemas", "sql");
        var progreso = new Progress<ProgresoSandbox>(p =>
        {
            Agregar((p.Clase switch { "exito" => "[  OK  ] ", "error" => "[FALLO ] ", "pista" => "[ AVISO] ", _ => "[ .... ] " }) + p.Mensaje, p.Clase);
            Progreso = p.Porcentaje;
            Estado = p.Mensaje;
            foreach (var s in Servicios) s.Refrescar();
        });
        try
        {
            await Task.Run(() => SandboxManager.PrepararAsync(progreso, _cts.Token));
        }
        catch (OperationCanceledException)
        {
            Agregar("[ AVISO] Arranque de contenedores cancelado: se usará el SANDBOX PROPIO.", "pista");
            foreach (var s in SandboxManager.Servicios)
                if (s.Estado != EstadoServicio.Listo)
                    s.Estado = s.Clave == "redis" ? EstadoServicio.Emulado : EstadoServicio.NoDisponible;
        }
        catch (Exception ex)
        {
            Agregar("[FALLO ] " + ex.Message, "error");
        }

        await Task.Delay(200);
        foreach (var s in Servicios) s.Refrescar();
        Progreso = 100;
        var listos = SandboxManager.Servicios.Count(s => s.Estado == EstadoServicio.Listo);
        Estado = SandboxManager.UsaDocker
            ? $"Entorno virtual listo · {listos}/3 servidores en contenedores aislados"
            : SandboxManager.UsaIncluidos
                ? $"Entorno listo · {listos} servidor(es) incluidos en el juego (sin Docker)"
                : "Entorno listo · sandbox propio (sin Docker)";
        Agregar("[  OK  ] " + Estado, "exito");
        Agregar("[ BOOT ] Pulsa ENTRAR para empezar tu turno en BANCOMAX.", "sql");
        Notificacion = SandboxManager.UsaDocker
            ? $"🐳 Entorno virtual cargado: {listos} servidor(es) reales aislados en Docker. Nada sale de tu PC."
            : SandboxManager.UsaIncluidos
                ? $"📦 Servidores incluidos en marcha: {listos} servidor(es) reales sin Docker, solo en 127.0.0.1."
                : "🧪 Sandbox propio cargado: SQLite + emulador Redis. Instala Docker para PostgreSQL y MySQL reales.";
        foreach (var aviso in _main.Misiones.Avisos)
            Agregar("⚠ Misión descartada: " + aviso, "error");
        if (_main.Perfil.RecuperadoDeCopia)
        {
            Agregar("⚠ perfil.json estaba dañado: se recuperó tu progreso de la copia perfil.json.bak.", "error");
            Notificacion = "💾 Tu perfil estaba dañado y se recuperó de la copia de seguridad (último guardado bueno).";
        }
        Terminado = true;
        _timer.Interval = TimeSpan.FromMilliseconds(400);
    }

    private void Agregar(string texto, string clase) =>
        Log.Add(new LogLineaVm(new Services.LineaSalida(texto, clase)));

    /// <summary>Al dejar la pantalla de carga (p. ej. para ir a ⚙ Entorno) su animación se para.</summary>
    public void Dispose() => _timer.Stop();

    private void Continuar()
    {
        _timer.Stop();
        _main.MostrarInicio();
        _main.Notificar(Notificacion);
    }
}
