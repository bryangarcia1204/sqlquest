// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using Avalonia.Threading;
using SQLQuest.Models;
using SQLQuest.Services;
using SQLQuest.Services.Audio;

namespace SQLQuest.ViewModels;

/// <summary>
/// ViewModel de la ventana principal: navega entre pantallas sustituyendo la página
/// actual y muestra notificaciones globales (toasts).
/// </summary>
public class MainWindowViewModel : ViewModelBase
{
    private ViewModelBase? _paginaActual;
    private ViewModelBase? _paginaAnteriorDeGuia;
    private ViewModelBase? _paginaAnteriorDeEntorno;
    private ViewModelBase? _paginaAnteriorDeManual;
    private string _notificacion = "";
    private DispatcherTimer? _timerToast;

    public PlayerProfile Perfil { get; }

    public MissionBank Misiones { get; private set; }

    /// <summary>
    /// Primera instalación: las misiones llevan {{CLAVE}} (contraseña del servidor en enunciados, pistas y setup)
    /// y se cargaron antes de que el jugador la eligiera. Se vuelven a cargar con la clave ya puesta.
    /// </summary>
    public void RecargarMisiones() => Misiones = MissionBank.Cargar();

    /// <summary>Mando de música y efectos (esquina inferior izquierda).</summary>
    public ControlAudioViewModel Audio { get; }

    public ViewModelBase? PaginaActual
    {
        get => _paginaActual;
        set
        {
            var anterior = _paginaActual;
            if (!SetProperty(ref _paginaActual, value)) return;
            OnPropertyChanged(nameof(EsBoot));
            // en las pantallas de trabajo la música baja un poco para ayudar a concentrarse
            Sonido.Contexto(value is MissionViewModel or ScriptIdeViewModel or BankProgramViewModel
                ? ContextoMusical.Trabajo : ContextoMusical.Menu);
            // La pantalla que se abandona cierra sus conexiones, salvo que la guardemos para volver (guía / entorno).
            if (anterior is IDisposable d && !ReferenceEquals(anterior, _paginaAnteriorDeGuia) && !ReferenceEquals(anterior, _paginaAnteriorDeEntorno)
                && !ReferenceEquals(anterior, _paginaAnteriorDeManual))
            {
                try { d.Dispose(); } catch { /* cerrar nunca debe romper la navegación */ }
            }
        }
    }

    /// <summary>La pantalla de carga ocupa toda la ventana (sin margen).</summary>
    public bool EsBoot => _paginaActual is BootViewModel;

    public string Notificacion
    {
        get => _notificacion;
        private set
        {
            if (SetProperty(ref _notificacion, value)) OnPropertyChanged(nameof(HayNotificacion));
        }
    }

    public bool HayNotificacion => _notificacion.Length > 0;

    // ---------------- pantalla de carga sobre la ventana (esperas de base de datos / servidores) ----------------
    private DispatcherTimer? _timerCarga;
    private int _frameCarga;
    private static readonly string[] Giro = { "⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏" };
    public bool Cargando => SQLQuest.Services.Espera.Visible && !EsBoot;
    public string TextoCarga => SQLQuest.Services.Espera.Texto;
    public string CursorCarga => _frameCarga / 5 % 2 == 0 ? "█" : " ";
    public string GiroCarga => Giro[_frameCarga % Giro.Length];
    public string TiempoCarga
    {
        get
        {
            var s = (DateTime.Now - SQLQuest.Services.Espera.Desde).TotalSeconds;
            return s < 1 ? "esperando respuesta…" : $"esperando respuesta… {s:0.0} s";
        }
    }

    private void CambioEspera()
    {
        OnPropertyChanged(nameof(Cargando));
        OnPropertyChanged(nameof(TextoCarga));
        if (SQLQuest.Services.Espera.Visible)
        {
            _timerCarga ??= new DispatcherTimer(TimeSpan.FromMilliseconds(80), DispatcherPriority.Background, (_, _) =>
            {
                _frameCarga++;
                OnPropertyChanged(nameof(CursorCarga));
                OnPropertyChanged(nameof(GiroCarga));
                OnPropertyChanged(nameof(TiempoCarga));
            });
            _timerCarga.Start();
        }
        else _timerCarga?.Stop();
    }

    public RelayCommand CerrarNotificacionCommand { get; }

    public MainWindowViewModel()
    {
        SQLQuest.Services.Espera.Cambio += CambioEspera;
        LimpiarBasesAntiguas();
        RelayCommand.ErrorNoControlado += ex => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            Notificar("⚠ Error inesperado: " + ex.Message + " (el juego sigue funcionando)", 10));
        // antes que el perfil: PlayerProfile.Cargar crea perfil.json y una instalación nueva parecería antigua
        SQLQuest.Services.Sandbox.CredencialesServidores.Cargar();
        Perfil = PlayerProfile.Cargar();
        Sonido.Iniciar(Perfil);
        Audio = new ControlAudioViewModel();
        Misiones = MissionBank.Cargar();
        CerrarNotificacionCommand = new RelayCommand(() => Notificacion = "");
        PaginaActual = new BootViewModel(this);
    }

    /// <summary>
    /// Versiones anteriores guardaban una base SQLite por misión y modo (bancomax_mision3_guiado.db,
    /// bancomax_banco_108.db…). Ahora hay una sola que se reescribe; se borran las sobrantes.
    /// </summary>
    private static void LimpiarBasesAntiguas()
    {
        try
        {
            var carpeta = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest", "bases");
            if (!System.IO.Directory.Exists(carpeta)) return;
            foreach (var patron in new[] { "bancomax_mision*.db*", "bancomax_banco_*.db*" })
                foreach (var f in System.IO.Directory.GetFiles(carpeta, patron))
                    try { System.IO.File.Delete(f); } catch { /* en uso o sin permiso: se intentará la próxima vez */ }
        }
        catch
        {
            // la limpieza nunca debe impedir arrancar
        }
    }

    /// <summary>Muestra una notificación flotante durante unos segundos.</summary>
    /// <summary>Qué etapas están abiertas ahora (para avisar de las nuevas tras ganar XP).</summary>
    public List<bool> EtapasAbiertas() =>
        Carrera.Etapas.Select(e => Carrera.EtapaDesbloqueada(e.Clave, Misiones, Perfil)).ToList();

    /// <summary>Avisa de cada etapa que se ha abierto desde <paramref name="antes"/> (por completar la anterior o por XP).</summary>
    public void AvisarEtapasNuevas(List<bool> antes)
    {
        for (var i = 0; i < Carrera.Etapas.Count && i < antes.Count; i++)
            if (!antes[i] && Carrera.EtapaDesbloqueada(Carrera.Etapas[i].Clave, Misiones, Perfil))
            {
                Sonido.ReproducirTras(Efecto.Desbloqueo, TimeSpan.FromSeconds(2.2)); // después de la fanfarria de la misión
                Notificar($"🔓 ¡Nueva etapa desbloqueada: {Carrera.Etapas[i].Icono} {Carrera.Etapas[i].Nombre}! También se abren sus misiones de modo Estudiante y Empresarial.", 9, sonar: false);
            }
    }

    /// <summary>
    /// Avisa si la XP de entrenamiento recién ganada acaba de alcanzar el umbral que abre los retos de su ámbito.
    /// Se llama después de <see cref="Recompensas.Aplicar"/> en las tres pantallas de misión.
    /// </summary>
    public void AvisarRetosNuevos(ResultadoRecompensa premio)
    {
        if (!premio.EsEntrenamiento || premio.Xp <= 0 || premio.Ambito.Length == 0) return;
        var umbral = Carrera.UmbralRetos(premio.Ambito, Misiones);
        var ahora = Perfil.XpEntrenamientoDe(premio.Ambito);
        if (ahora - premio.Xp < umbral && ahora >= umbral)
        {
            Sonido.ReproducirTras(Efecto.Desbloqueo, TimeSpan.FromSeconds(2.2));
            Notificar($"⚔ ¡Retos desbloqueados en {Carrera.NombreAmbito(premio.Ambito)}! Búscalos en la pestaña Retos: " +
                      "dan XP de campaña y completarlos todos abre la siguiente etapa.", 9, sonar: false);
        }
    }

    public void Notificar(string texto, int segundos = 6, bool sonar = true)
    {
        if (string.IsNullOrWhiteSpace(texto)) return;
        // aviso sonoro genérico solo si no acaba de sonar uno más concreto (objetivo, monedas…)
        if (sonar && !Sonido.SonoHace(TimeSpan.FromMilliseconds(700)))
            Sonido.Reproducir(texto.StartsWith("⚠") ? Efecto.Error : Efecto.Notificacion);
        Notificacion = texto;
        _timerToast?.Stop();
        _timerToast = new DispatcherTimer { Interval = TimeSpan.FromSeconds(segundos) };
        _timerToast.Tick += (_, _) =>
        {
            Notificacion = "";
            _timerToast?.Stop();
        };
        _timerToast.Start();
    }

    /// <summary>Muestra la pantalla de inicio (menú principal).</summary>
    public void MostrarInicio() => PaginaActual = new StartViewModel(this);

    /// <summary>Abre el menú principal directamente en una etapa (y, si se indica, en una pestaña: "campana", "estudiante"…).</summary>
    public void MostrarEtapa(string etapa, string? pestana = null) => PaginaActual = new StartViewModel(this, etapa, pestana);

    /// <summary>Vuelve a la pantalla de la etapa de una misión, en la pestaña desde la que se jugó.</summary>
    public void VolverAEtapa(Mission mision, ContextoJuego contexto)
    {
        if (mision.EsDeRed) { MostrarRedRetos(mision.ServidorRed); return; }
        MostrarEtapa(mision.EsDeEtapa ? mision.Etapa : "sqlite", contexto.Pestana());
    }

    /// <summary>Mapa de red de retos (sub-etapa 4), con el servidor indicado seleccionado.</summary>
    public void MostrarRedRetos(string? servidor = null) => PaginaActual = new RedRetosViewModel(this, servidor);

    /// <summary>Abre la guía visual conservando la pantalla y el estado de trabajo anteriores.</summary>
    public void MostrarGuia()
    {
        _paginaAnteriorDeGuia = PaginaActual;
        PaginaActual = new GuideViewModel(this);
    }

    /// <summary>Regresa exactamente a la pantalla que abrió la guía.</summary>
    public void VolverDeGuia()
    {
        PaginaActual = _paginaAnteriorDeGuia ?? new StartViewModel(this);
        _paginaAnteriorDeGuia = null;
    }

    /// <summary>Manual del jugador (docs/*.md) dentro del juego; al volver se recupera la pantalla anterior.</summary>
    public void MostrarManual(string? documento = null)
    {
        _paginaAnteriorDeManual = PaginaActual is BootViewModel ? null : PaginaActual;
        PaginaActual = new ManualViewModel(this, documento);
    }

    public void VolverDeManual()
    {
        PaginaActual = _paginaAnteriorDeManual ?? new StartViewModel(this);
        _paginaAnteriorDeManual = null;
    }

    /// <summary>Configuración del entorno virtual (Docker / sandbox propio).</summary>
    public void MostrarEntorno()
    {
        _paginaAnteriorDeEntorno = PaginaActual is BootViewModel ? null : PaginaActual;
        PaginaActual = new EnvironmentViewModel(this);
    }

    public void VolverDeEntorno()
    {
        PaginaActual = _paginaAnteriorDeEntorno ?? new StartViewModel(this);
        _paginaAnteriorDeEntorno = null;
        if (PaginaActual is StartViewModel inicio) inicio.Refrescar(); // por si cambió el modo debug
    }

    /// <summary>
    /// Inicia una misión de la campaña y modo elegidos. Banco usa bloques SQL;
    /// Guiado y Empresa utilizan el laboratorio; scripting usa el IDE Nexo.
    /// <paramref name="contexto"/> = pestaña desde la que se abrió (decide el tipo de XP); si no se indica
    /// (sesiones de versiones anteriores) se deduce del modo y de la misión.
    /// </summary>
    public void IniciarNivel(int nivel, ModoJuego modo, ContextoJuego? contexto = null)
    {
        var mision = Misiones.DeNivel(nivel, modo);
        var ctx = contexto ?? Contextos.Inferir(mision, modo);
        var motor = mision is null ? "" : Dialectos.Normalizar(mision.Motor) switch
        {
            "postgres" => "PostgreSQL", "mysql" => "MySQL", "redis" => "Redis", "nexo" => "el proyecto Nexo", _ => "SQLite"
        };
        _ = AbrirMisionAsync(nivel, modo, ctx, mision, $"Preparando la base de datos de la misión ({motor})…");
    }

    private async System.Threading.Tasks.Task AbrirMisionAsync(int nivel, ModoJuego modo, ContextoJuego contexto, Mission? mision, string texto)
    {
        try
        {
            if (mision is { EsScripting: true } || modo == ModoJuego.Banco)
            {
                await SQLQuest.Services.Espera.EnInterfaz(texto, () =>
                {
                    PaginaActual = mision is { EsScripting: true }
                        ? new ScriptIdeViewModel(this, mision, contexto)
                        : new BankProgramViewModel(this, nivel, contexto);
                });
                return;
            }
            // la base se prepara en segundo plano; la pantalla se crea después en el hilo de la interfaz
            using (SQLQuest.Services.Espera.Iniciar(texto, inmediata: true))
                PaginaActual = await MissionViewModel.CrearAsync(this, nivel, modo, contexto);
        }
        catch (Exception ex)
        {
            // antes la excepción se perdía: la capa de carga parpadeaba y no pasaba nada
            Program.RegistrarError("abrir misión " + nivel, ex);
            Notificar($"⚠ No se pudo abrir la misión {nivel}: {ex.Message}", 12);
        }
    }

    // ------------------------------------------------------------------
    //  🧪 Laboratorio (modo libre, sin misiones)
    // ------------------------------------------------------------------

    /// <summary>Pantalla de elección del laboratorio: Base de datos o Nexo.</summary>
    public void MostrarLaboratorio() => PaginaActual = new LaboratorioViewModel(this);

    /// <summary>Laboratorio de bases de datos con el motor elegido (SQLite por defecto).</summary>
    public void AbrirLaboratorioBd(string dialecto) => _ = AbrirLaboratorioBdAsync(dialecto);

    private async System.Threading.Tasks.Task AbrirLaboratorioBdAsync(string dialecto)
    {
        try
        {
            using (SQLQuest.Services.Espera.Iniciar($"Abriendo tu laboratorio ({Dialectos.Nombre(dialecto)})…", inmediata: true))
                PaginaActual = await MissionViewModel.CrearLaboratorioAsync(this, dialecto);
        }
        catch (Exception ex)
        {
            Program.RegistrarError("abrir laboratorio", ex);
            Notificar("⚠ No se pudo abrir el laboratorio: " + ex.Message, 12);
        }
    }

    /// <summary>Laboratorio de Nexo: proyecto propio con todas las librerías y Forja desbloqueadas.</summary>
    public void AbrirLaboratorioNexo() => _ = AbrirLaboratorioNexoAsync();

    private async System.Threading.Tasks.Task AbrirLaboratorioNexoAsync()
    {
        try
        {
            await SQLQuest.Services.Espera.EnInterfaz("Abriendo tu laboratorio de Nexo…",
                () => PaginaActual = new ScriptIdeViewModel(this, Laboratorio.MisionNexo()));
        }
        catch (Exception ex)
        {
            Program.RegistrarError("abrir laboratorio nexo", ex);
            Notificar("⚠ No se pudo abrir el laboratorio de Nexo: " + ex.Message, 12);
        }
    }

    /// <summary>Muestra la pantalla de resultados de una mision.</summary>
    public void MostrarResultado(GameSession sesion)
    {
        PaginaActual = new LevelResultViewModel(this, sesion);
        Sonido.Reproducir(sesion.Aprobado ? Efecto.MisionSuperada : Efecto.MisionFallida);
        if (sesion.Aprobado && sesion.SubioDeRango) Sonido.ReproducirTras(Efecto.SubirRango, TimeSpan.FromSeconds(1.8));
    }

    /// <summary>Muestra la pantalla de victoria final.</summary>
    public void MostrarVictoria()
    {
        PaginaActual = new VictoryViewModel(this);
        Sonido.Reproducir(Efecto.Victoria);
    }
}
