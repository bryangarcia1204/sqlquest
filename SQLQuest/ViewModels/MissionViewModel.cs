// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Media;
using SQLQuest.Models;
using SQLQuest.Services;
using SQLQuest.Services.Oficina;
using System.Threading.Tasks;

namespace SQLQuest.ViewModels;

/// <summary>
/// Pantalla de misión (modos Estudiante/Guiado y Empresarial) con estética de IDE de bases de datos:
/// barra superior, paneles desplegables (misión, objetivos, personaje, herramientas), pestañas
/// (editor/pasos, diagrama 2D del esquema, datos, clase, ejemplo real), terminal con conexión
/// manual (psql/mysql/redis-cli) y ayuda interactiva. Funciona con SQLite, PostgreSQL, MySQL y Redis.
/// </summary>
public class MissionViewModel : ViewModelBase, IDisposable
{
    public const int CostePista = 15;
    public const int CosteSolucion = 40;
    private const int PenalizacionPistaXp = 10;
    private const int PenalizacionSolucionXp = 25;
    private const int CosteHueco = 5;

    private readonly MainWindowViewModel _main;
    private readonly Mission _mision;
    private readonly ModoJuego _modo;
    /// <summary>Pestaña desde la que se abrió (campaña, Estudiante, Empresarial o reto): decide el tipo de XP.</summary>
    private readonly ContextoJuego _contexto;
    private readonly ConsolaJuego _consola;
    private readonly string _dialecto;

    private string _sqlJugador;
    private int _pistasReveladas;
    private bool _solucionRevelada;
    private int _monedasGastadas;
    private int _ejecuciones;
    private bool _finalizada;
    private bool _menuAbierto;
    private string _entradaConsola = "";
    private string _pregunta = "";
    private SchemaGraph? _grafo;
    private string? _tablaSeleccionada;
    private string _personaje = "🧑‍💻";
    private string _personajeAccion = "Leyendo el ticket del supervisor";
    private string _personajePuesto = "Mesa de operaciones";
    private double _personajeOpacidad = 1;
    private bool _ocupado;

    /// <summary>Motor conectado (null si la misión exige conexión manual y aún no se abrió).</summary>
    private IMotorSql? Motor => _consola.Motor;

    public ObservableCollection<LogLineaVm> Log { get; } = new();
    public ObservableCollection<ObjetivoItem> Objetivos { get; } = new();
    public ObservableCollection<TablaVm> Tablas { get; } = new();
    public ObservableCollection<EsquemaVm> Esquema { get; } = new();
    public ObservableCollection<PasoVm> Pasos { get; } = new();
    public ObservableCollection<GuideDocumentLineViewModel> ClaseLineas { get; } = new();
    public ObservableCollection<AyudaItemVm> Ayudas { get; } = new();
    public ObservableCollection<AyudaItemVm> Respuestas { get; } = new();
    public ObservableCollection<string> PistasVistas { get; } = new();

    public RelayCommand EjecutarCommand { get; }
    public RelayCommand VerificarCommand { get; }
    public RelayCommand PistaCommand { get; }
    public RelayCommand SolucionCommand { get; }
    /// <summary>Abre la terminal / la clase en una ventana aparte donde se puede seleccionar todo y copiar.</summary>
    public RelayCommand CopiarTerminalCommand { get; }
    public RelayCommand VerClaseCommand { get; }
    public RelayCommand CerrarAyudaCommand { get; }
    public RelayCommand UsarSolucionCommand { get; }
    public RelayCommand ReiniciarCommand { get; }
    public RelayCommand CargarLoteCommand { get; }
    public RelayCommand BackupCommand { get; }
    public RelayCommand SalirCommand { get; }
    public RelayCommand GuiaCommand { get; }
    public RelayCommand EnviarConsolaCommand { get; }
    public RelayCommand PreguntarCommand { get; }
    public RelayCommand MenuCommand { get; }
    public RelayCommand EntornoCommand { get; }
    public RelayCommand LimpiarConsolaCommand { get; }
    public RelayCommand ConsultarTablaCommand { get; }
    public RelayCommand InsertarConexionCommand { get; }

    /// <summary>
    /// Crea la pantalla preparando antes la base de la misión en segundo plano (setup en PostgreSQL/MySQL puede
    /// tardar segundos): así la pantalla de carga se anima en vez de quedarse la ventana congelada.
    /// </summary>
    public static async Task<MissionViewModel> CrearAsync(MainWindowViewModel main, int nivel, ModoJuego modo, ContextoJuego? contexto = null)
    {
        var mision = main.Misiones.DeNivel(nivel, modo) ?? throw new ArgumentException($"No existe la misión {nivel}");
        var preparada = await Task.Run(() => PrepararMotor(mision, RutaBaseDatos(), Dialectos.Normalizar(mision.Motor)));
        return new MissionViewModel(main, mision, modo, preparada, contexto);
    }

    /// <summary>🧪 Laboratorio de bases de datos con el motor elegido (sin misión ni objetivos; todo se conserva).</summary>
    public static async Task<MissionViewModel> CrearLaboratorioAsync(MainWindowViewModel main, string dialecto)
    {
        var mision = Laboratorio.MisionBd(dialecto);
        var preparada = await Task.Run(() => PrepararMotor(mision, Laboratorio.RutaSqlite, Dialectos.Normalizar(mision.Motor)));
        return new MissionViewModel(main, mision, ModoJuego.Empresa, preparada);
    }

    public MissionViewModel(MainWindowViewModel main, int nivel, ModoJuego modo = ModoJuego.Empresa, PreparacionEscenario? preparada = null,
        ContextoJuego? contexto = null)
        : this(main, main.Misiones.DeNivel(nivel, modo) ?? throw new ArgumentException($"No existe la misión {nivel}"), modo, preparada, contexto)
    {
    }

    public MissionViewModel(MainWindowViewModel main, Mission mision, ModoJuego modo, PreparacionEscenario? preparada,
        ContextoJuego? contexto = null)
    {
        _main = main;
        _mision = mision;
        _modo = modo;
        _contexto = contexto ?? Contextos.Inferir(mision, modo);
        _dialecto = Dialectos.Normalizar(_mision.Motor);
        _sqlJugador = _mision.SqlInicial;
        _consola = new ConsolaJuego(_mision, RutaBd);
        // la consola trabaja en segundo plano (pantalla de carga): sus avisos se pasan al hilo de la interfaz
        _consola.MotorCambiado += () => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            OnPropertyChanged(nameof(Conectado));
            OnPropertyChanged(nameof(PromptConsola));
            OnPropertyChanged(nameof(EstadoConexion));
            OnPropertyChanged(nameof(ColorConexion));
        });

        EjecutarCommand = new RelayCommand(async () => await Ejecutar());
        VerificarCommand = new RelayCommand(async () => await Verificar());
        PistaCommand = new RelayCommand(ComprarPista);
        SolucionCommand = new RelayCommand(RevelarSolucion);
        CerrarAyudaCommand = new RelayCommand(() => { PistasAbiertas = false; SolucionAbierta = false; });
        UsarSolucionCommand = new RelayCommand(UsarSolucion);
        CopiarTerminalCommand = new RelayCommand(() =>
            Dialogos.Copiar("la terminal", Dialogos.Unir(Log.Select(l => l.Texto))));
        VerClaseCommand = new RelayCommand(() =>
            Dialogos.Copiar("la clase", ClaseTitulo + "\n\n" + Dialogos.Unir(ClaseLineas.Select(l => l.Text))));
        ReiniciarCommand = new RelayCommand(async () => await ReiniciarMision());
        CargarLoteCommand = new RelayCommand(async () => await CargarLote());
        BackupCommand = new RelayCommand(GenerarBackup);
        GuiaCommand = new RelayCommand(_main.MostrarGuia);
        EntornoCommand = new RelayCommand(_main.MostrarEntorno);
        SalirCommand = new RelayCommand(() =>
        {
            if (EsLaboratorio) GuardarLaboratorio();
            _consola.Dispose();
            if (EsLaboratorio)
            {
                Laboratorio.AlSalir(_main.Perfil, _mision);
                _main.MostrarLaboratorio();
            }
            // todas las etapas (SQLite incluida) vuelven a su pantalla, en la pestaña desde la que se jugó
            else _main.VolverAEtapa(_mision, _contexto);
        });
        EnviarConsolaCommand = new RelayCommand(async () => await EnviarConsola());
        PreguntarCommand = new RelayCommand(Preguntar);
        MenuCommand = new RelayCommand(() => MenuAbierto = !MenuAbierto);
        LimpiarConsolaCommand = new RelayCommand(() => Log.Clear());
        ConsultarTablaCommand = new RelayCommand(p => { if (p is string t) _ = ConsultarTabla(t); });
        InsertarConexionCommand = new RelayCommand(() => EntradaConsola = _consola.ComandoConexionSugerido);

        foreach (var objetivo in _mision.Objetivos)
            Objetivos.Add(new ObjetivoItem(objetivo.Descripcion));

        if (EsGuiado) ConstruirPasos();

        CargarClaseYAyuda();
        var presentacion = !_main.Perfil.DirectorPresentado && !EsLaboratorio;
        DiscursoDirector = EsLaboratorio
            ? new List<string>
            {
                "Bienvenido al laboratorio. Aquí no hay tickets ni auditorías: es tu sala de pruebas.",
                $"Trabajas en {Dialectos.Nombre(_dialecto)}. Crea tablas, rómpelas, prueba teorías. Mis empleados representarán cada consulta que lances.",
                "Abajo, junto a la terminal, eliges el motor: SQLite, PostgreSQL o MySQL. Cada uno guarda su propio trabajo.",
            }
            : DirectorSucursal.Discurso(_mision, RequiereConexionManual, _consola.ComandoConexionSugerido, presentacion);
        if (presentacion) { _main.Perfil.DirectorPresentado = true; _main.Perfil.Guardar(); }
        var listo = PrepararEscenario(primeraVez: true, preparada, refrescar: false);
        _ = RefrescoInicialAsync(listo);
    }

    /// <summary>
    /// Primera lectura de tablas, esquema y oficina al abrir la misión, en segundo plano (con PostgreSQL/MySQL
    /// lentos congelaba la ventana). Mientras dura, la misión está ocupada: nadie más usa la conexión.
    /// </summary>
    private async Task RefrescoInicialAsync(bool conOficina)
    {
        _ocupado = true;
        try
        {
            await RefrescarTodoAsync();
            if (conOficina) await OficinaEstadoAsync();
        }
        catch (Exception ex) { LogLinea("Error al leer la base: " + ex.Message, "error"); }
        finally { _ocupado = false; }
    }

    private async Task OficinaEstadoAsync()
    {
        var motor = Motor;
        var foto = await Task.Run(() => Instantanea.Tomar(motor));
        Oficina = Planificador.SoloEstado(foto);
    }

    // ------------------------------------------------------------------
    //  🧪 Laboratorio
    // ------------------------------------------------------------------

    public bool EsLaboratorio => Laboratorio.Es(_mision);
    public bool NoEsLaboratorio => !EsLaboratorio;
    public IReadOnlyList<string> MotoresLaboratorio => Laboratorio.NombresMotores;

    /// <summary>Desplegable de motor del laboratorio (sustituye al comando de conexión): cambia de motor conservando el trabajo.</summary>
    public int MotorLaboratorio
    {
        get => Math.Max(0, Array.IndexOf(Laboratorio.Motores, _dialecto));
        set
        {
            if (!EsLaboratorio || value < 0 || value >= Laboratorio.Motores.Length) return;
            var nuevo = Laboratorio.Motores[value];
            if (nuevo == _dialecto) return;
            if (_ocupado)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => OnPropertyChanged(nameof(MotorLaboratorio)));
                return;
            }
            if (!MotorFactory.Disponible(nuevo, out var motivo))
            {
                LogLinea($"{Dialectos.Nombre(nuevo)} no está disponible: {motivo} Sigues en {Dialectos.Nombre(_dialecto)}.", "error");
                Avalonia.Threading.Dispatcher.UIThread.Post(() => OnPropertyChanged(nameof(MotorLaboratorio)));
                return;
            }
            GuardarLaboratorio();
            _main.AbrirLaboratorioBd(nuevo);
        }
    }

    public bool LaboratorioConservar
    {
        get => _main.Perfil.LaboratorioConservar;
        set
        {
            if (_main.Perfil.LaboratorioConservar == value) return;
            _main.Perfil.LaboratorioConservar = value;
            _main.Perfil.Guardar();
            OnPropertyChanged();
        }
    }

    /// <summary>Guarda el código del editor del laboratorio (la base ya se guarda sola en su servidor/archivo).</summary>
    private void GuardarLaboratorio()
    {
        if (EsLaboratorio && _main.Perfil.LaboratorioConservar) Laboratorio.GuardarEditor(_dialecto, _sqlJugador);
    }

    private string RutaBd => EsLaboratorio ? Laboratorio.RutaSqlite : RutaBaseDatos();

    // ------------------------------------------------------------------
    //  Escenario y conexión
    // ------------------------------------------------------------------

    /// <summary>Resultado de preparar la base de una misión (se hace fuera del hilo de la interfaz).</summary>
    public sealed record PreparacionEscenario(IMotorSql? Motor, string? NoDisponible, string? Error);

    /// <summary>Solo trabajo de base de datos, sin tocar la interfaz: crea la base y ejecuta el setup oculto.</summary>
    private static PreparacionEscenario PrepararMotor(Mission mision, string rutaBd, string dialecto)
    {
        if (!MotorFactory.Disponible(dialecto, out var motivo)) return new(null, motivo, null);
        IMotorSql? motor = null;
        try
        {
            if (Laboratorio.Es(mision) && dialecto == Dialectos.Sqlite)
            {
                // el archivo del laboratorio se conserva: nunca se borra al entrar
                Directory.CreateDirectory(Path.GetDirectoryName(rutaBd)!);
                motor = new MotorSql(rutaBd, conservarArchivo: true);
            }
            else motor = MotorFactory.Crear(mision, rutaBd);
            motor.EjecutarSetup(mision.SetupSql);
            return new(motor, null, null);
        }
        catch (Exception ex)
        {
            motor?.Dispose();
            return new(null, null, ex.Message);
        }
    }

    /// <summary>Reinicia el escenario preparando la base en segundo plano.</summary>
    private async Task PrepararEscenarioAsync(bool primeraVez)
    {
        _consola.Desconectar();
        var p = await Espera.EnSegundoPlano($"Restaurando la base de la misión ({NombreMotorEspera})…",
            () => PrepararMotor(_mision, RutaBd, _dialecto));
        var listo = PrepararEscenario(primeraVez, p, refrescar: false);
        await RefrescarTodoAsync();
        if (listo) await OficinaEstadoAsync();
    }

    /// <summary>
    /// Ejecuta el setup oculto y conecta (o deja la conexión manual pendiente). Con <paramref name="refrescar"/>
    /// false no lee la base (lo hace quien llama, en segundo plano). Devuelve true si el escenario quedó listo.
    /// </summary>
    private bool PrepararEscenario(bool primeraVez, PreparacionEscenario? preparada = null, bool refrescar = true)
    {
        _consola.Desconectar();
        var p = preparada ?? PrepararMotor(_mision, RutaBd, _dialecto);
        if (p.NoDisponible is { } motivo)
        {
            LogLinea("SERVIDOR NO DISPONIBLE: " + motivo, "error");
            LogLinea("Abre ⚙ Entorno para arrancar los contenedores, o vuelve cuando Docker esté activo.", "pista");
            Personaje("😵", "El servidor no responde", "Sala de servidores");
            if (refrescar) RefrescarTodo();
            return false;
        }
        if (p.Motor is not { } motor)
        {
            LogLinea("ERROR al preparar el escenario: " + p.Error, "error");
            if (refrescar) RefrescarTodo();
            return false;
        }

        if (RequiereConexionManual)
        {
            motor.Dispose();
            if (primeraVez)
            {
                LogLinea($"🔌 CONEXIÓN MANUAL OBLIGATORIA · {Dialectos.Nombre(_dialecto)}", "pista");
                LogLinea("En una empresa real nadie te da la base abierta: abre tú la sesión desde esta terminal.", "info");
                // el comando y la clave van solos en su línea: se pueden copiar y pegar tal cual
                LogLinea("Escribe este comando (puedes copiarlo y pegarlo):", "info");
                LogLinea(_consola.ComandoConexionSugerido, "sql");
                if (_dialecto is Dialectos.Postgres or Dialectos.MySql)
                {
                    LogLinea("Cuando pida la contraseña (Password:), escribe esta:", "info");
                    LogLinea(Services.Sandbox.SandboxManager.Clave, "sql");
                }
                LogLinea("Usa 'ayuda' para ver todos los comandos.", "info");
            }
            else LogLinea("Escenario restaurado. Vuelve a conectarte desde la terminal.", "info");
            Personaje("🧑‍💻", "Esperando a que abras la conexión", "Terminal");
        }
        else
        {
            _consola.AsignarMotor(motor);
            if (primeraVez) MensajeBienvenida();
            else LogLinea("Escenario restaurado: la base vuelve a su estado inicial.", "info");
            Personaje("🧑‍💻", "Listo para trabajar", "Mesa de operaciones");
        }
        if (refrescar)
        {
            RefrescarTodo();
            OficinaEstado();
        }
        return true;
    }

    private void MensajeBienvenida()
    {
        var motor = Motor!;
        if (EsLaboratorio)
        {
            LogLinea($"🧪 LABORATORIO · {Dialectos.Nombre(_dialecto)}. Sin misiones: escribe en el editor y pulsa ▶ Ejecutar (F5), o trabaja en la terminal.", "info");
            LogLinea(_main.Perfil.LaboratorioConservar
                ? "💾 Tu trabajo se conserva al salir (tablas, datos y el código del editor). ♻ Empezar de cero lo borra."
                : "🧹 Modo efímero: al salir se borrará lo que hagas aquí (actívalo en «Conservar mi trabajo»).", "pista");
        }
        else if (EsGuiado)
        {
            LogLinea(_modo == ModoJuego.Banco ? "MODO BANCO: práctica SQL de operaciones bancarias." : "MODO ESTUDIANTE: código real paso a paso. Completa los huecos de cada paso y pulsa EJECUTAR PASO.", "info");
            LogLinea($"Misión {_mision.Id} — {_mision.Titulo}: {Pasos.Count} paso(s), {_mision.Objetivos.Count} objetivo(s).", "info");
        }
        else
        {
            LogLinea($"MODO EMPRESARIAL: consola de {Dialectos.Nombre(_dialecto)} real. Escribe en el editor y pulsa ▶ Ejecutar, o trabaja directamente en la terminal.", "info");
            LogLinea($"Objetivos: {_mision.Objetivos.Count}. Se marcan solos cuando los cumples.", "info");
        }
        LogLinea(_dialecto switch
        {
            Dialectos.Postgres => $"POSTGRESQL CONECTADO · esquema {motor.Consultar("SELECT current_schema()")?.Filas.FirstOrDefault()?.FirstOrDefault() ?? "laboratorio"} · {motor.NombresTablas().Count} tabla(s).",
            Dialectos.MySql => $"MYSQL CONECTADO · base {motor.Consultar("SELECT DATABASE()")?.Filas.FirstOrDefault()?.FirstOrDefault()} · {motor.NombresTablas().Count} tabla(s).",
            Dialectos.Redis => $"REDIS CONECTADO · {(motor as MotorRedis)?.Descripcion} · {motor.NombresTablas().Count} clave(s).",
            _ => motor.RutaArchivo is null
                ? $"SQLite en memoria listo con {motor.NombresTablas().Count} tabla(s)."
                : $"BASE SQLITE: {Creditos.RutaVisible(motor.RutaArchivo)} ({motor.NombresTablas().Count} tabla(s))."
        }, "exito");
    }

    /// <summary>La conexión es manual en las misiones marcadas (las 3 primeras de cada etapa).</summary>
    public bool RequiereConexionManual => _mision.ConexionManual && _dialecto != Dialectos.Sqlite;

    /// <summary>Cierra la sesión de la terminal (SQLite, PostgreSQL, MySQL o Redis) al salir de la pantalla.</summary>
    public void Dispose()
    {
        GuardarLaboratorio();
        _consola.Dispose();
        GC.SuppressFinalize(this);
    }

    private static string RutaBaseDatos()
    {
        var carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest", "bases");
        // Una sola base para todas las misiones: se borra y se recrea con el escenario de cada misión.
        return Path.Combine(carpeta, "bancomax.db");
    }

    // ------------------------------------------------------------------
    //  Propiedades para la vista
    // ------------------------------------------------------------------

    public bool EsGuiado => _modo == ModoJuego.Guiado || _modo == ModoJuego.Banco;
    public bool EsEmpresa => _modo == ModoJuego.Empresa;
    public int Nivel => _mision.Id;
    public bool EsJefe => _mision.EsJefeFinal;
    public string TituloMision => EsLaboratorio ? $"🧪 LABORATORIO · {Dialectos.Nombre(_dialecto)} · sin misiones, solo tú" : _mision.EsDeEtapa
        ? $"{(_mision.EsTutorial ? "TUTORIAL" : _mision.EsDesafio ? "DESAFÍO" : "MISIÓN")} · {_mision.Titulo}"
        : $"{_main.Misiones.EtiquetaSqlite(_mision)}: {_mision.Titulo}";
    public string Historia => _mision.Historia;
    public string Briefing => _mision.Briefing;
    public string EtiquetaXp => $"+{_mision.XpRecompensa} XP {(_contexto.EsEntrenamiento() ? "entrenamiento" : "campaña")} · +{_mision.MonedasRecompensa} 🪙";
    public string ModoTexto => _modo == ModoJuego.Guiado ? "guiado" : _modo == ModoJuego.Banco ? "banco" : "empresa";
    /// <summary>Chip de la cabecera: la pestaña desde la que se juega (la campaña y los retos van en consola libre).</summary>
    public string ModoEtiqueta => EsLaboratorio ? "🧪 MODO LIBRE"
        : _contexto == ContextoJuego.Campana && _modo == ModoJuego.Empresa ? "▶ CAMPAÑA"
        : _contexto == ContextoJuego.Desafio ? "⚔ RETO"
        : _modo == ModoJuego.Guiado ? "🧩 ESTUDIANTE" : _modo == ModoJuego.Banco ? "🏦 BANCO" : "🏢 EMPRESARIAL";
    public string EtapaEtiqueta => EsLaboratorio ? "🧪 LABORATORIO" : $"{Carrera.Info(_mision.Etapa).Icono} {Carrera.Info(_mision.Etapa).Nombre}";
    public string MotorEtiqueta => Dialectos.Nombre(_dialecto);
    public string TextoPanelGuiado => _modo == ModoJuego.Banco ? "CENTRO DE OPERACIONES · MODO BANCO" : "MODO ESTUDIANTE";
    public string AyudaPanelGuiado => "Completa los huecos de cada paso y pulsa EJECUTAR PASO. El borde se pone verde cuando el hueco es correcto. 💡 revela un hueco por 5 monedas.";
    public bool EsSqlite => _dialecto == Dialectos.Sqlite;
    public bool EsRedis => _dialecto == Dialectos.Redis;

    private Controls.Editor.IAsistenteCodigo? _asistente;
    /// <summary>Linter + autocompletado + colores del editor según el motor de la misión.</summary>
    public Controls.Editor.IAsistenteCodigo AsistenteEditor => _asistente ??= EsRedis
        ? new Services.Lenguajes.AsistenteRedis(() => _oficina?.Despues)
        : new Services.Lenguajes.AsistenteSql(() => Grafo, _dialecto);
    /// <summary>Oficina dibujada: la cámara acorazada para Redis, la sucursal para SQL.</summary>
    public string TemaOficina => EsRedis ? "redis" : "banco";

    private List<Services.Redis.GrupoComandos>? _gruposComandos;
    /// <summary>
    /// Archivadores desplegables con todos los comandos del motor (Redis, PostgreSQL, MySQL o SQLite);
    /// los que usa la misión van resaltados y su archivador abierto.
    /// </summary>
    public List<Services.Redis.GrupoComandos> GruposComandos => _gruposComandos ??= CrearGruposComandos();

    private List<Services.Redis.GrupoComandos> CrearGruposComandos()
    {
        var texto = string.Join("\n", _mision.Historia, _mision.Briefing, _mision.Solucion, _mision.SqlInicial,
            string.Join("\n", _mision.SolucionConsola), string.Join("\n", _mision.Objetivos.Select(o => o.Descripcion)));
        return EsRedis ? Services.Redis.PanelComandos.Crear(texto) : Services.Lenguajes.CatalogoSql.Panel(_dialecto, texto);
    }

    public string TituloComandos => $"⌨ COMANDOS {MotorEtiqueta.ToUpperInvariant()}";

    private Services.Redis.ComandoRedis? _comandoElegido;
    /// <summary>Comando cuya guía se muestra en el panel derecho.</summary>
    public Services.Redis.ComandoRedis? ComandoElegido
    {
        get => _comandoElegido;
        set { if (SetProperty(ref _comandoElegido, value)) { OnPropertyChanged(nameof(HayComandoElegido)); OnPropertyChanged(nameof(HayCuidadoComando)); } }
    }
    public bool HayComandoElegido => _comandoElegido is not null;
    public bool HayCuidadoComando => !string.IsNullOrEmpty(_comandoElegido?.Cuidado);
    public bool NoEsRedis => !EsRedis;
    public string TituloOficina => EsRedis ? "🔐 CÁMARA ACORAZADA · TUS COMANDOS EN ACCIÓN" : "🏦 BACK-OFFICE · TU SQL EN ACCIÓN";
    public string TextoFichas => EsRedis
        ? (FichasEsquema is { Count: > 0 }
            ? "Cada clave de la cámara con sus campos o elementos. Arrástralos al editor o a la terminal; tócalos para ver la caja en el visor."
            : "Aún no ves la cámara: conéctate en la terminal y aquí aparecerán las claves con sus campos para arrastrarlas.")
        : FichasEsquema is { Count: > 0 }
            ? "Arrastra tablas, columnas y valores al editor, a la terminal o a los huecos (o escríbelos tú). Tócalos para ver la tabla en el visor."
            : Conectado
                ? "La base está vacía: crea tu primera tabla con CREATE TABLE y aparecerá aquí."
                : $"Aún no ves las tablas: conéctate en la terminal ({ComandoConexion}) y aquí aparecerán con sus columnas y valores para arrastrarlos.";
    public string TituloFichas => EsRedis ? "🗝 CLAVES Y CAMPOS" : "🗂 TABLAS Y DATOS";
    public string TituloEditor => EsRedis ? "comandos.redis" : $"consulta.{(_dialecto == Dialectos.Postgres ? "pgsql" : _dialecto == Dialectos.MySql ? "mysql" : "sql")}";
    public string MarcaEditor => EsRedis ? "# Un comando por línea, p. ej.:\n# HSET cliente:1 nombre Ana" : "-- Escribe tu SQL, por ejemplo:\n-- SELECT * FROM clientes;";

    public bool Conectado => _consola.Conectado;
    public string PromptConsola => _consola.Prompt;
    public string EstadoConexion => _consola.Conectado ? $"● conectado · {MotorEtiqueta}" : RequiereConexionManual ? "○ sin conexión · conéctate en la terminal" : "○ sin conexión";
    public IBrush ColorConexion => new SolidColorBrush(Avalonia.Media.Color.Parse(_consola.Conectado ? "#34D399" : "#FBBF24"));
    public string ComandoConexion => _consola.ComandoConexionSugerido;

    public string SqlJugador
    {
        get => _sqlJugador;
        set
        {
            if (SetProperty(ref _sqlJugador, value) && !_ocupado)
                Personaje("⌨️", "Escribiendo código en el editor", "Editor");
        }
    }

    public string EntradaConsola { get => _entradaConsola; set => SetProperty(ref _entradaConsola, value ?? ""); }
    public string Pregunta { get => _pregunta; set => SetProperty(ref _pregunta, value ?? ""); }
    public SchemaGraph? Grafo { get => _grafo; private set => SetProperty(ref _grafo, value); }
    public string? TablaSeleccionada { get => _tablaSeleccionada; set => SetProperty(ref _tablaSeleccionada, value); }

    public bool Finalizada
    {
        get => _finalizada;
        private set => SetProperty(ref _finalizada, value);
    }

    public bool MenuAbierto { get => _menuAbierto; set => SetProperty(ref _menuAbierto, value); }

    public string MonedasTexto => $"🪙 {_main.Perfil.Monedas} · pistas {_pistasReveladas}/{_mision.Pistas.Count}";
    public string TextoPista => _pistasReveladas >= _mision.Pistas.Count ? "Sin pistas" : $"💡 Pista ({CostePista})";
    public string TextoSolucion => _solucionRevelada ? "Solución revelada" : $"🔓 Solución ({CosteSolucion})";
    public int ObjetivosHechos => Objetivos.Count(o => o.Completado);
    public string ProgresoObjetivos => $"{ObjetivosHechos}/{Objetivos.Count}";
    public double ProgresoValor => Objetivos.Count == 0 ? 0 : 100.0 * ObjetivosHechos / Objetivos.Count;

    // ------------------------------------------------------------------
    //  Oficina animada del banco y director de la sucursal
    // ------------------------------------------------------------------

    private PlanOficina? _oficina;
    /// <summary>Lo que la oficina debe representar (la vista anima cada plan nuevo).</summary>
    public PlanOficina? Oficina
    {
        get => _oficina;
        private set
        {
            // las fichas arrastrables solo se rehacen si cambió la foto (no al poner el veredicto)
            var fotoNueva = !ReferenceEquals(value?.Despues, _oficina?.Despues);
            SetProperty(ref _oficina, value);
            if (fotoNueva) FichasEsquema = Services.Oficina.FichasEsquema.Desde(value?.Despues, EsRedis);
        }
    }

    private List<TablaFichas> _fichasEsquema = new();
    /// <summary>Tablas, columnas y valores reales como fichas para arrastrar al editor o a la terminal.</summary>
    public List<TablaFichas> FichasEsquema { get => _fichasEsquema; private set { if (SetProperty(ref _fichasEsquema, value)) OnPropertyChanged(nameof(TextoFichas)); } }

    /// <summary>Lo que explica el director al empezar la misión.</summary>
    public List<string> DiscursoDirector { get; private set; } = new();

    /// <summary>El director comenta lo que acaba de pasar (la vista lo dibuja como bocadillo).</summary>
    public event Action<string, bool>? DirectorHabla;

    /// <summary>La guía en vivo de la pantalla ya se mostró (se guarda en el perfil).</summary>
    public bool GuiaInterfazVista
    {
        get => _main.Perfil.GuiaInterfazVista;
        set { _main.Perfil.GuiaInterfazVista = value; _main.Perfil.Guardar(); }
    }

    private void Director(string texto, bool error = false) => DirectorHabla?.Invoke(texto, error);

    private void OficinaEstado() => Oficina = Planificador.SoloEstado(Instantanea.Tomar(Motor));

    private void OficinaEjecucion(string sql, Instantanea antes, List<ResultadoConsulta> consultas, List<LineaSalida> lineas)
    {
        try { Oficina = Planificador.Crear(sql, antes, Instantanea.Tomar(Motor), consultas, lineas, Motor); }
        catch { OficinaEstado(); }
    }

    private void OficinaVeredicto(int nuevos, bool huboError, bool huboConsultas)
    {
        SQLQuest.Services.Audio.Sonido.Veredicto(huboError, nuevos > 0);
        if (_oficina is null) return;
        bool? ok = nuevos > 0 ? true : huboError ? false : huboConsultas ? false : null;
        Oficina = Planificador.ConVeredicto(_oficina, ok);
        if (huboError) Director("El motor ha rechazado una sentencia. Lee el error en rojo de la terminal: te dice qué falla y en qué palabra.", true);
        else if (nuevos > 0)
        {
            var pend = Objetivos.Count(o => !o.Completado);
            Director(pend == 0 ? "¡Excelente trabajo! El informe es correcto." : $"¡Bien hecho! Objetivo cumplido. Te quedan {pend}.");
        }
        else if (huboConsultas) Director("El informe ha llegado a la ventanilla, pero no es lo que pide el ticket. Compáralo con los objetivos.", false);
    }

    // Personaje (acción visible del trabajador)
    public string PersonajeIcono { get => _personaje; private set => SetProperty(ref _personaje, value); }
    public string PersonajeAccion { get => _personajeAccion; private set => SetProperty(ref _personajeAccion, value); }
    public string PersonajePuesto { get => _personajePuesto; private set => SetProperty(ref _personajePuesto, value); }
    public double PersonajeOpacidad { get => _personajeOpacidad; private set => SetProperty(ref _personajeOpacidad, value); }
    public bool PuestoEditor => _personajePuesto == "Editor";
    public bool PuestoTerminal => _personajePuesto == "Terminal";
    public bool PuestoServidor => _personajePuesto is "Sala de servidores" or "Motor de base de datos";
    public bool PuestoAuditoria => _personajePuesto == "Auditoría";

    private void Personaje(string icono, string accion, string puesto)
    {
        PersonajeIcono = icono;
        PersonajeAccion = accion;
        PersonajePuesto = puesto;
        OnPropertyChanged(nameof(PuestoEditor));
        OnPropertyChanged(nameof(PuestoTerminal));
        OnPropertyChanged(nameof(PuestoServidor));
        OnPropertyChanged(nameof(PuestoAuditoria));
    }

    // Clase, ejemplo real y ayuda
    public string ClaseTitulo { get; private set; } = "";
    public string ClaseModulo { get; private set; } = "";
    public string EjemploReal => _mision.EjemploReal.Length > 0 ? _mision.EjemploReal : EjemploPorDefecto();
    public string EjemploLenguaje => _mision.EjemploLenguaje.Length > 0 ? _mision.EjemploLenguaje : "python";
    public string Conceptos => _mision.Conceptos.Count > 0 ? string.Join(" · ", _mision.Conceptos) : "";
    public bool HayConceptos => _mision.Conceptos.Count > 0;

    private string EjemploPorDefecto()
    {
        var sql = _mision.Solucion.Split('\n').FirstOrDefault(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith("--"))?.Trim() ?? "SELECT 1;";
        return _dialecto switch
        {
            Dialectos.Redis => $"# Python · redis-py\nimport redis\nr = redis.Redis(host='127.0.0.1', port=6379, decode_responses=True)\nr.execute_command(*'{sql}'.split())",
            Dialectos.MySql => $"// PHP · PDO\n$pdo = new PDO('mysql:host=127.0.0.1;dbname=bancomax', $usuario, $clave);\n$stmt = $pdo->prepare(\"{sql.Replace("\"", "\\\"")}\");\n$stmt->execute();",
            Dialectos.Postgres => $"# Python · psycopg 3\nimport psycopg\nwith psycopg.connect('postgresql://app@127.0.0.1/bancomax') as conn:\n    filas = conn.execute(\"\"\"{sql}\"\"\").fetchall()",
            _ => $"# Python · sqlite3 (biblioteca estándar)\nimport sqlite3\ncon = sqlite3.connect('bancomax.db')\nfor fila in con.execute(\"\"\"{sql}\"\"\"):\n    print(fila)"
        };
    }

    private void CargarClaseYAyuda()
    {
        var clase = _mision.Clase ?? BaseConocimiento.ClasePorDefecto(_mision);
        ClaseTitulo = clase.Titulo;
        ClaseModulo = clase.Modulo;
        foreach (var l in MarkdownLineas.Renderizar(clase.Contenido)) ClaseLineas.Add(l);

        foreach (var a in _mision.Ayuda) Ayudas.Add(new AyudaItemVm(a.Pregunta, a.Respuesta));
        // Preguntas frecuentes genéricas según el motor
        Ayudas.Add(new AyudaItemVm("¿Cómo sé qué tablas o claves hay?",
            _dialecto switch
            {
                Dialectos.Postgres => "En la terminal usa \\dt (tablas), \\d nombre (columnas), \\di (índices). También tienes la pestaña Diagrama: doble clic en una tabla para consultarla.",
                Dialectos.MySql => "Usa SHOW TABLES; y DESCRIBE nombre; o SHOW CREATE TABLE nombre;. La pestaña Diagrama dibuja las tablas y sus claves foráneas.",
                Dialectos.Redis => "Usa KEYS * (solo en laboratorio: en producción usa SCAN) y TYPE clave. La pestaña Diagrama muestra cada clave con su tipo y contenido.",
                _ => "Mira la pestaña Diagrama (tablas, columnas, PK/FK y datos) o ejecuta SELECT name FROM sqlite_master WHERE type='table';"
            }));
        Ayudas.Add(new AyudaItemVm("¿Cuándo se marca un objetivo?",
            "Tras cada ejecución el juego lanza una comprobación oculta contra la base real. Los objetivos de tipo consulta se cumplen cuando ALGUNA consulta tuya devuelve exactamente esas filas (mismas columnas y valores)."));
        if (RequiereConexionManual)
            Ayudas.Add(new AyudaItemVm("¿Por qué tengo que conectarme a mano?",
                $"Porque así trabaja un DBA: abre una sesión con un cliente (host, puerto, usuario, base y contraseña). Comando: {_consola.ComandoConexionSugerido}. Tras las tres primeras misiones de la etapa la conexión será automática."));
    }

    // ------------------------------------------------------------------
    //  Ejecución desde el editor
    // ------------------------------------------------------------------

    private bool ComprobarConexion()
    {
        if (Motor is not null) return true;
        LogLinea(RequiereConexionManual
            ? $"No hay conexión abierta. Conéctate primero en la terminal:  {_consola.ComandoConexionSugerido}"
            : "No hay conexión con el servidor. Revisa ⚙ Entorno.", "pista");
        Personaje("🤔", "No hay sesión abierta con el servidor", "Terminal");
        return false;
    }

    private string NombreMotorEspera => Dialectos.Normalizar(_mision.Motor) switch
    {
        "postgres" => "PostgreSQL", "mysql" => "MySQL", "redis" => "Redis", _ => "SQLite"
    };

    private async Task Ejecutar()
    {
        if (_finalizada || _ocupado) return;
        GuardarLaboratorio();
        if (string.IsNullOrWhiteSpace(_sqlJugador))
        {
            LogLinea("El editor está vacío: escribe tu código primero.", "pista");
            return;
        }
        if (!ComprobarConexion()) return;

        _ocupado = true;
        var terminada = false;
        try
        {
            _ejecuciones++;
            Personaje("🏃", "Llevando tu código al motor de base de datos", "Motor de base de datos");
            PersonajeOpacidad = 0.5;
            LogLinea($"— Ejecución #{_ejecuciones} ({TituloEditor}) —", "sql");
            await Task.Delay(120);

            // el motor trabaja en segundo plano: la ventana se atenúa con la pantalla de carga si tarda
            var sql = _sqlJugador;
            var motor = Motor!;
            var (fotoAntes, lineas, consultas) = await Espera.EnSegundoPlano($"Esperando respuesta de {NombreMotorEspera}…", () =>
            {
                var foto = Instantanea.Tomar(motor);
                var l = motor.EjecutarJugador(sql, out var cs);
                return (foto, l, cs);
            });
            OficinaEjecucion(sql, fotoAntes, consultas, lineas);

            LogVarias(lineas);
            await RefrescarTodoAsync();
            PersonajeOpacidad = 1;
            var huboError = lineas.Any(l => l.Clase == "error");
            if (huboError) Personaje("😬", "El motor rechazó una sentencia: lee el error", "Motor de base de datos");
            var nuevos = await EvaluarObjetivos(consultas);
            OficinaVeredicto(nuevos, huboError, consultas.Count > 0);
            if (!huboError) Personaje(nuevos > 0 ? "😄" : "🧐", nuevos > 0 ? $"¡{nuevos} objetivo(s) cumplido(s)!" : "Revisando el resultado con el supervisor", "Auditoría");
            ResumenProgreso(nuevos, consultas.Count > 0);
            terminada = true;
        }
        catch (Exception ex)
        {
            LogLinea("Error inesperado: " + ex.Message, "error");
        }
        finally
        {
            // antes, una excepción después de ejecutar dejaba _ocupado a true y la misión ya no respondía
            _ocupado = false;
            PersonajeOpacidad = 1;
        }
        if (terminada) IntentarFinalizar();
    }

    /// <summary>
    /// Hay otra operación usando la conexión (Ejecutar, terminal, reinicio…). La capa de espera solo tapa el
    /// ratón: con el teclado (Enter en la terminal, F5) se podía lanzar una segunda consulta sobre la misma
    /// conexión a la vez («A command is already in progress» en Npgsql).
    /// </summary>
    private bool Ocupado()
    {
        if (!_ocupado) return false;
        LogLinea("Espera a que termine la operación en curso.", "pista");
        return true;
    }

    /// <summary>Línea escrita en la terminal (conexión, metacomandos, SQL, redis, backups...).</summary>
    private async Task EnviarConsola()
    {
        if (_finalizada || Ocupado()) return;   // la línea se queda escrita en la terminal
        var linea = _entradaConsola;
        EntradaConsola = "";
        _ocupado = true;
        try { await EnviarConsolaOcupado(linea); }
        catch (Exception ex) { LogLinea("Error: " + ex.Message, "error"); }
        finally { _ocupado = false; }
    }

    private async Task EnviarConsolaOcupado(string linea)
    {
        var esClave = _consola.EsperandoClave;
        Personaje("⌨️", esClave ? "Introduciendo la contraseña" : "Trabajando en la terminal", "Terminal");
        var r = await Espera.Durante(esClave ? $"Conectando con {NombreMotorEspera}…" : $"Esperando respuesta de {NombreMotorEspera}…", () => _consola.EjecutarAsync(linea));
        if (esClave) LogLinea("Password: ********", "sql");
        if (r.Limpiar) Log.Clear();
        LogVarias(r.Lineas);
        OnPropertyChanged(nameof(PromptConsola));
        if (r.ConexionAbierta)
        {
            Personaje("🔓", "Sesión abierta con el servidor", "Sala de servidores");
            _main.Notificar($"🔌 Conectado a {MotorEtiqueta}. ¡Así se conecta un DBA de verdad!", 4);
        }
        if (r.SeEjecuto)
        {
            _ejecuciones++;
            await RefrescarTodoAsync();
            if (r.SqlEjecutado is not null && r.Antes is not null) OficinaEjecucion(r.SqlEjecutado, r.Antes, r.Consultas, r.Lineas);
        }
        if (r.ConexionAbierta)
        {
            // al abrir la sesión a mano hay que leer de nuevo las tablas, el esquema y el diagrama
            await RefrescarTodoAsync();
            OficinaEstado();
            Director("¡Sesión abierta! Ahora mis empleados pueden trabajar en ese servidor. Escribe tu SQL.");
        }
        if (r.SeEjecuto || r.Lineas.Count > 0)
        {
            var nuevos = await EvaluarObjetivos(r.Consultas);
            if (r.SqlEjecutado is not null) OficinaVeredicto(nuevos, r.Lineas.Any(l => l.Clase == "error"), r.Consultas.Count > 0);
            if (nuevos > 0) Personaje("😄", $"¡{nuevos} objetivo(s) cumplido(s)!", "Auditoría");
            OnPropertyChanged(nameof(ProgresoObjetivos));
            IntentarFinalizar();
        }
    }

    /// <summary>Permite al arnés de pruebas escribir en la terminal.</summary>
    public void ProbarConsola(string linea)
    {
        EntradaConsola = linea;
        _ = EnviarConsola();
    }

    private async Task ConsultarTabla(string tabla)
    {
        if (Ocupado() || !ComprobarConexion()) return;
        _ocupado = true;
        try { await ConsultarTablaOcupado(tabla); }
        catch (Exception ex) { LogLinea("Error: " + ex.Message, "error"); }
        finally { _ocupado = false; }
    }

    private async Task ConsultarTablaOcupado(string tabla)
    {
        var cmd = _dialecto switch
        {
            Dialectos.Redis => (Motor as MotorRedis)?.ContenidoTabla(tabla) ?? "",
            _ => null
        };
        if (cmd is not null)
        {
            LogLinea($"> inspeccionar {tabla}", "sql");
            LogLinea(cmd, "tabla");
            return;
        }
        // comillas del nombre duplicadas: una tabla llamada a"b o a`b ya no rompe (ni inyecta) la consulta
        var id = _dialecto == Dialectos.MySql ? $"`{tabla.Replace("`", "``")}`" : $"\"{tabla.Replace("\"", "\"\"")}\"";
        LogLinea($"SELECT * FROM {id} LIMIT 20;", "sql");
        var motorTabla = Motor!;
        var (lineas, consultas) = await Task.Run(() =>
        {
            var l = motorTabla.EjecutarJugador($"SELECT * FROM {id} LIMIT 20;", out var cs);
            return (l, cs);
        });
        LogVarias(lineas.Where(l => l.Clase != "sql").ToList());
        await EvaluarObjetivos(consultas);
        IntentarFinalizar();
    }

    /// <summary>
    /// Evalúa los objetivos pendientes. "consulta": alguna consulta ejecutada coincide;
    /// "verificacion": SQL/comando oculto contra la base; "consola": comando de terminal.
    /// </summary>
    private async Task<int> EvaluarObjetivos(List<ResultadoConsulta> consultas)
    {
        var nuevos = 0;
        for (var i = 0; i < _mision.Objetivos.Count; i++)
        {
            var objetivo = _mision.Objetivos[i];
            var item = Objetivos[i];
            if (item.Completado) continue;

            bool cumple;
            try
            {
                if (objetivo.EsConsulta)
                    cumple = consultas.Any(c => MotorSql.Coincide(c, objetivo.FilasEsperadas, objetivo.OrdenExacto));
                else if (objetivo.EsConsola)
                {
                    using var shell = new ConsolaJuego(_mision, null);
                    var texto = await shell.TextoDeComandoAsync(objetivo.CheckSql);
                    var contiene = objetivo.FilasEsperadas.SelectMany(f => f).All(t => TextoFlexible.Contiene(texto, t));
                    cumple = objetivo.Negado ? !contiene : contiene;
                }
                else if (Motor is not { } motor) cumple = false;
                else if (motor.LecturasEnPausa) cumple = false; // solo BEGIN/SET desde la última vez: nada nuevo que comprobar
                else
                {
                    // fuera del hilo de la interfaz: con un servidor lento la ventana se quedaba congelada
                    var sqlCheck = objetivo.CheckSql;
                    var resultado = await Task.Run(() => motor.Consultar(sqlCheck));
                    cumple = MotorSql.Coincide(resultado, objetivo.FilasEsperadas, objetivo.OrdenExacto);
                }
            }
            catch
            {
                cumple = false;
            }

            if (cumple)
            {
                item.Completado = true;
                nuevos++;
                LogLinea($"✔ OBJETIVO CUMPLIDO: {objetivo.Descripcion.Replace("\n", " ")}", "exito");
            }
        }
        OnPropertyChanged(nameof(ObjetivosHechos));
        OnPropertyChanged(nameof(ProgresoObjetivos));
        OnPropertyChanged(nameof(ProgresoValor));
        return nuevos;
    }

    private void ResumenProgreso(int nuevos, bool hubieronConsultas)
    {
        if (EsLaboratorio) return;   // sin objetivos: no hay progreso que contar
        var hechos = Objetivos.Count(o => o.Completado);
        var total = Objetivos.Count;
        if (nuevos == 0 && hechos < total)
        {
            LogLinea(hubieronConsultas
                ? "Tu consulta se ejecutó, pero su resultado no coincide con ningún objetivo pendiente. Compara columnas, filtros y orden con el ticket."
                : "Ejecutado, pero esto aún no cumple ningún objetivo nuevo. Revisa TU TAREA.", "info");
        }
        LogLinea($"Progreso: {hechos} de {total} objetivos cumplidos.", hechos == total ? "exito" : "info");
    }

    private async Task Verificar()
    {
        if (_finalizada || Ocupado()) return;
        await EvaluarObjetivos(new List<ResultadoConsulta>());
        var informe = new List<LineaSalida> { new("— Verificación de la misión —", "sql") };
        for (var i = 0; i < _mision.Objetivos.Count; i++)
        {
            var objetivo = _mision.Objetivos[i];
            var descripcion = objetivo.Descripcion.Replace("\n", " ");
            if (Objetivos[i].Completado) informe.Add(new LineaSalida("✓ " + descripcion, "exito"));
            else if (objetivo.EsConsulta) informe.Add(new LineaSalida("✗ " + descripcion + "  (se cumple al EJECUTAR una consulta cuyo resultado sea ese)", "pista"));
            else informe.Add(new LineaSalida("✗ " + descripcion + "  (la base de datos aún no lo cumple)", "pista"));
        }
        LogVarias(informe);
        Personaje("🧐", "Revisando la checklist del supervisor", "Auditoría");
        IntentarFinalizar();
    }

    private void IntentarFinalizar()
    {
        if (_finalizada || EsLaboratorio) return;
        if (!Objetivos.All(o => o.Completado)) return;
        if (EsGuiado && Pasos.Any(p => !p.Completado)) return;
        if (Motor?.TransaccionAbierta == true)
        {
            LogLinea("Casi: los objetivos se cumplen, pero la transacción sigue ABIERTA. Falta COMMIT (o ROLLBACK/EXEC).", "pista");
            Director("¡Casi! Los datos están bien, pero la transacción sigue abierta: sin COMMIT el banco no da la operación por buena.");
            return;
        }
        FinalizarMision();
    }

    // ------------------------------------------------------------------
    //  Modo guiado
    // ------------------------------------------------------------------

    private void ConstruirPasos()
    {
        for (var i = 0; i < _mision.Guiado.Count; i++)
        {
            var paso = new PasoVm(i + 1, _mision.Guiado[i], p => _ = EjecutarPaso(p), RevelarHueco);
            paso.Habilitado = i == 0;
            Pasos.Add(paso);
        }
    }

    /// <summary>
    /// «EJECUTAR PASO» del modo guiado. Marca la conexión como ocupada como Ejecutar y la terminal: antes no lo hacía,
    /// y un Enter en la terminal (o ♻ Restaurar) mientras se refrescaban las tablas lanzaba otra consulta sobre la
    /// misma conexión («A command is already in progress» en PostgreSQL).
    /// </summary>
    private async Task EjecutarPaso(PasoVm paso)
    {
        if (_finalizada || !paso.Habilitado || paso.Completado || Ocupado()) return;
        _ocupado = true;
        try { await EjecutarPasoOcupado(paso); }
        catch (Exception ex) { LogLinea("Error inesperado: " + ex.Message, "error"); }
        finally { _ocupado = false; }
    }

    private async Task EjecutarPasoOcupado(PasoVm paso)
    {
        if (!ComprobarConexion()) return;

        var incorrectos = paso.HuecosIncorrectos();
        if (incorrectos.Count > 0)
        {
            foreach (var hueco in incorrectos) hueco.MarcarSiIncorrecto();
            LogLinea($"PASO {paso.Numero}: {incorrectos.Count} hueco(s) vacío(s) o incorrecto(s) (borde rojo). Lee la explicación; si te atascas usa 💡 (5 monedas).", "error");
            SQLQuest.Services.Audio.Sonido.Reproducir(SQLQuest.Services.Audio.Efecto.Error);
            Personaje("🤔", "Hay huecos sin completar", "Editor");
            return;
        }

        _ejecuciones++;
        var sql = paso.SqlCompleto();
        Personaje("🏃", $"Ejecutando el paso {paso.Numero}", "Motor de base de datos");

        List<LineaSalida> lineas;
        List<ResultadoConsulta> consultas;
        var fotoPaso = Instantanea.Tomar(Motor);
        try
        {
            lineas = Motor!.EjecutarJugador(sql, out consultas);
            OficinaEjecucion(sql, fotoPaso, consultas, lineas);
        }
        catch (Exception ex)
        {
            LogLinea("Error inesperado: " + ex.Message, "error");
            return;
        }

        var salida = new List<LineaSalida> { new($"— Paso {paso.Numero}: {paso.Titulo} —", "sql") };
        foreach (var linea in sql.Split('\n')) salida.Add(new LineaSalida("  " + linea, "sql"));
        salida.AddRange(lineas.Where(l => l.Clase != "sql"));
        LogVarias(salida);

        if (lineas.Any(l => l.Clase == "error"))
        {
            LogLinea($"El paso {paso.Numero} produjo un error: no se da por completado. Revisa los huecos.", "error");
            OficinaVeredicto(0, true, false);
            Personaje("😬", "El motor rechazó el paso", "Motor de base de datos");
            return;
        }

        paso.Completado = true;
        var indice = Pasos.IndexOf(paso);
        if (indice >= 0 && indice + 1 < Pasos.Count) Pasos[indice + 1].Habilitado = true;

        await RefrescarTodoAsync();
        var nuevos = await EvaluarObjetivos(consultas);
        OficinaVeredicto(nuevos, false, consultas.Count > 0);
        if (nuevos == 0) Director($"Paso {paso.Numero} hecho. Sigue con el siguiente.");
        Personaje("😄", $"Paso {paso.Numero} completado", "Auditoría");
        ResumenProgreso(nuevos, consultas.Count > 0);
        IntentarFinalizar();

        if (!_finalizada && Pasos.All(p => p.Completado) && !Objetivos.All(o => o.Completado))
            LogLinea("Completaste todos los pasos, pero algún objetivo no se cumple. Pulsa ♻ Restaurar y repite los pasos.", "pista");
    }

    private void RevelarHueco(PasoVm paso)
    {
        if (_finalizada || !paso.Habilitado || paso.Completado) return;
        var hueco = paso.PrimerHuecoIncorrecto();
        if (hueco is null)
        {
            LogLinea("Todos los huecos de este paso están bien: pulsa EJECUTAR PASO.", "info");
            return;
        }
        if (_main.Perfil.Monedas < CosteHueco)
        {
            LogLinea($"No tienes monedas suficientes (necesitas {CosteHueco} y tienes {_main.Perfil.Monedas}).", "error");
            return;
        }
        _main.Perfil.Monedas -= CosteHueco;
        SQLQuest.Services.Audio.Sonido.Reproducir(SQLQuest.Services.Audio.Efecto.Monedas);
        _monedasGastadas += CosteHueco;
        _main.Perfil.Guardar();
        hueco.Respuesta = hueco.Respuestas[0];
        LogLinea($"HUECO REVELADO en el paso {paso.Numero}: {hueco.Respuestas[0]}  (-{CosteHueco} monedas)", "pista");
        OnPropertyChanged(nameof(MonedasTexto));
    }

    // ------------------------------------------------------------------
    //  Pistas, solución, ayuda interactiva
    // ------------------------------------------------------------------

    private void ComprarPista()
    {
        if (_finalizada) return;
        if (_pistasReveladas >= _mision.Pistas.Count)
        {
            LogLinea("No quedan más pistas: prueba la ayuda interactiva (panel derecho), es gratis.", "info");
            MostrarAyudaComprada(false);
            return;
        }
        if (_main.Perfil.Monedas < CostePista)
        {
            LogLinea($"No tienes monedas suficientes (necesitas {CostePista} y tienes {_main.Perfil.Monedas}).", "error");
            return;
        }
        _main.Perfil.Monedas -= CostePista;
        SQLQuest.Services.Audio.Sonido.Reproducir(SQLQuest.Services.Audio.Efecto.Monedas);
        _monedasGastadas += CostePista;
        _main.Perfil.Guardar();
        var pista = _mision.Pistas[_pistasReveladas];
        _pistasReveladas++;
        PistasVistas.Add($"{_pistasReveladas}. {pista}");
        LogLinea("PISTA: " + pista, "pista");
        MostrarAyudaComprada(false);
        OnPropertyChanged(nameof(TextoPista));
        OnPropertyChanged(nameof(MonedasTexto));
    }

    private void RevelarSolucion()
    {
        if (_finalizada) return;
        if (_solucionRevelada)
        {
            MostrarAyudaComprada(true);
            return;
        }
        if (_main.Perfil.Monedas < CosteSolucion)
        {
            LogLinea($"No tienes monedas suficientes (necesitas {CosteSolucion} y tienes {_main.Perfil.Monedas}).", "error");
            return;
        }
        _main.Perfil.Monedas -= CosteSolucion;
        SQLQuest.Services.Audio.Sonido.Reproducir(SQLQuest.Services.Audio.Efecto.Monedas);
        _monedasGastadas += CosteSolucion;
        _solucionRevelada = true;
        _main.Perfil.Guardar();
        LogLinea("SOLUCIÓN (estúdiala y escríbela tú):", "pista");
        foreach (var c in _mision.SolucionConsola) LogLinea("$ " + c, "sql");
        foreach (var linea in _mision.Solucion.Split('\n')) LogLinea(linea, "sql");
        MostrarAyudaComprada(true);
        OnPropertyChanged(nameof(TextoSolucion));
        OnPropertyChanged(nameof(MonedasTexto));
    }

    // ── Globos de Pista y Solución: salen del botón, con el texto seleccionable, «Copiar» y, en la solución,
    //    «Usar en mi código». Se reabren gratis pulsando otra vez el botón.
    private bool _pistasAbiertas, _solucionAbierta;
    public bool PistasAbiertas { get => _pistasAbiertas; set => SetProperty(ref _pistasAbiertas, value); }
    public bool SolucionAbierta { get => _solucionAbierta; set => SetProperty(ref _solucionAbierta, value); }
    public string PistasTexto => string.Join("\n\n", PistasVistas);
    public string SolucionGlobo => !_solucionRevelada ? "" :
        (_mision.SolucionConsola.Count > 0 ? string.Join("\n", _mision.SolucionConsola.Select(c => "$ " + c)) + "\n\n" : "") + _mision.Solucion.Trim();

    private void MostrarAyudaComprada(bool solucion)
    {
        if (solucion)
        {
            if (!_solucionRevelada) return;
            OnPropertyChanged(nameof(SolucionGlobo));
            PistasAbiertas = false;
            SolucionAbierta = true;
        }
        else
        {
            if (PistasVistas.Count == 0) return;
            OnPropertyChanged(nameof(PistasTexto));
            SolucionAbierta = false;
            PistasAbiertas = true;
        }
    }

    /// <summary>Pone la solución en el editor (o rellena los huecos del modo guiado). El globo ya pidió confirmar.</summary>
    private void UsarSolucion()
    {
        if (!_solucionRevelada || _finalizada) return;
        var huecos = Pasos.SelectMany(p => p.Lineas).SelectMany(l => l.Segmentos).Where(h => h.EsHueco && h.Respuestas.Count > 0).ToList();
        if (EsGuiado && huecos.Count > 0)
            foreach (var h in huecos) h.Respuesta = h.Respuestas[0];
        else
            SqlJugador = _mision.Solucion.Trim();
        SolucionAbierta = false;
        LogLinea("⇄ Tu código se ha cambiado por la solución. Léela con calma antes de ejecutarla.", "info");
        if (_mision.SolucionConsola.Count > 0)
            LogLinea("Los comandos de terminal de la solución ($ …) escríbelos tú en la terminal.", "pista");
    }

    /// <summary>Ayuda interactiva: responde una pregunta libre con apuntes, clases y documentación.</summary>
    private void Preguntar()
    {
        var q = _pregunta.Trim();
        if (q.Length == 0) return;
        Respuestas.Clear();
        var contexto = _mision.Conceptos.Concat(new[] { _mision.Titulo, MotorEtiqueta });
        var resultados = BaseConocimiento.Buscar(q, contexto, 4, _main.Misiones);

        // Las preguntas frecuentes de esta misión tienen prioridad.
        var terminos = BaseConocimiento.Terminos(q);
        foreach (var a in _mision.Ayuda.Where(a => BaseConocimiento.Terminos(a.Pregunta + " " + a.Respuesta).Overlaps(terminos)).Take(2))
            Respuestas.Add(new AyudaItemVm(a.Pregunta, a.Respuesta, "Ayuda de esta misión") { Abierta = true });

        foreach (var (s, _) in resultados)
        {
            var texto = s.Texto.Length > 900 ? s.Texto[..900] + "…" : s.Texto;
            if (Respuestas.Any(r => r.Respuesta == texto)) continue;
            Respuestas.Add(new AyudaItemVm(s.Titulo, texto, s.Fuente) { Abierta = Respuestas.Count == 0 });
        }
        if (Respuestas.Count == 0)
            Respuestas.Add(new AyudaItemVm("Sin resultados", "No encontré nada sobre eso en los apuntes. Prueba con palabras clave (p. ej. «JOIN», «índice», «transacción», «pg_dump», «TTL») o abre la pestaña Clase.") { Abierta = true });
        Personaje("📚", "Consultando la documentación", "Biblioteca");
    }

    // ------------------------------------------------------------------
    //  Reinicio y fin
    // ------------------------------------------------------------------

    private bool _confirmarVaciado;

    /// <summary>Texto del botón ♻: en el laboratorio borra tu trabajo, así que pide confirmación.</summary>
    public string TextoReiniciar => !EsLaboratorio ? "♻ Restaurar" : _confirmarVaciado ? "⚠ ¿Seguro? Pulsa otra vez" : "♻ Empezar de cero";
    public string TextoReiniciarLargo => !EsLaboratorio ? "♻ Restaurar escenario" : _confirmarVaciado ? "⚠ ¿Seguro? Pulsa otra vez para borrar" : "♻ Empezar de cero (borra este laboratorio)";

    private async Task ReiniciarMision()
    {
        if (_finalizada || _ocupado) return;
        if (EsLaboratorio && !_confirmarVaciado)
        {
            // un clic por error no debe borrar el trabajo de días: se confirma con un segundo clic en 6 s
            _confirmarVaciado = true;
            OnPropertyChanged(nameof(TextoReiniciar));
            OnPropertyChanged(nameof(TextoReiniciarLargo));
            LogLinea("⚠ «Empezar de cero» borra las tablas y el código de este laboratorio. Pulsa ♻ otra vez en 6 s para confirmar.", "pista");
            Avalonia.Threading.DispatcherTimer.RunOnce(() =>
            {
                _confirmarVaciado = false;
                OnPropertyChanged(nameof(TextoReiniciar));
                OnPropertyChanged(nameof(TextoReiniciarLargo));
            }, TimeSpan.FromSeconds(6));
            return;
        }
        _confirmarVaciado = false;
        OnPropertyChanged(nameof(TextoReiniciar));
        OnPropertyChanged(nameof(TextoReiniciarLargo));
        Log.Clear();
        _ocupado = true;
        try
        {
            if (EsLaboratorio)
            {
                // empezar de cero: se borra SOLO el espacio del laboratorio de este motor
                _consola.Desconectar();
                var error = await Espera.EnSegundoPlano("Vaciando el laboratorio…", () => Laboratorio.VaciarBd(_dialecto));
                if (error is not null) LogLinea("No se pudo vaciar el laboratorio: " + error, "error");
                else LogLinea($"🧪 Laboratorio de {Dialectos.Nombre(_dialecto)} vacío: empiezas de cero.", "exito");
                SqlJugador = Laboratorio.MisionBd(_dialecto).SqlInicial;
            }
            await PrepararEscenarioAsync(primeraVez: false);
        }
        finally { _ocupado = false; }
        foreach (var item in Objetivos) item.Completado = false;
        for (var i = 0; i < Pasos.Count; i++) Pasos[i].Reiniciar(i == 0);
        for (var i = 0; i < _pistasReveladas; i++) LogLinea("PISTA: " + _mision.Pistas[i], "pista");
        OnPropertyChanged(nameof(ProgresoObjetivos));
        OnPropertyChanged(nameof(ProgresoValor));
        MenuAbierto = false;
    }

    private void FinalizarMision()
    {
        Finalizada = true;
        Personaje("🏆", "Misión aprobada por el supervisor", "Auditoría");

        var xpCalculada = Math.Max(
            (int)(_mision.XpRecompensa * 0.4),
            _mision.XpRecompensa - PenalizacionPistaXp * _pistasReveladas - (_solucionRevelada ? PenalizacionSolucionXp : 0));
        var etapaAntes = _main.EtapasAbiertas();
        var premio = Recompensas.Aplicar(_main.Perfil, _mision, xpCalculada, _ejecuciones, _contexto);
        var (xp, monedas, rangoAnterior) = (premio.Xp, premio.Monedas, premio.RangoAntes);
        var ultimaClasica = _main.Misiones.UltimaClasica;
        if (_mision.Campana == "clasico" && _main.Perfil.NivelDesbloqueado < Math.Min(_mision.Id + 1, ultimaClasica))
            _main.Perfil.NivelDesbloqueado = Math.Min(_mision.Id + 1, ultimaClasica);
        _main.Perfil.Guardar();

        _main.AvisarEtapasNuevas(etapaAntes);
        _main.AvisarRetosNuevos(premio);

        var rangoNuevo = premio.RangoDespues;
        LogLinea($"MISIÓN CUMPLIDA — las {_mision.Objetivos.Count} verificaciones pasan. {premio.TextoXp}, +{monedas} monedas"
                 + (premio.PrimeraVez ? "." : " (repaso: la XP solo se gana la primera vez)."), "exito");

        var sesion = new GameSession
        {
            Nivel = _mision.Id,
            TituloNivel = _mision.Titulo,
            Modo = ModoTexto,
            Contexto = _contexto.Texto(),
            Etapa = _mision.EsDeEtapa ? _mision.Etapa : "sqlite",
            XpEntrenamiento = premio.EsEntrenamiento,
            AmbitoXp = premio.Ambito,
            Aprobado = true,
            EsUltimoNivel = _mision.EsJefeFinal,
            XpGanado = xp,
            MonedasGanadas = monedas,
            MonedasGastadasEnPistas = _monedasGastadas,
            ObjetivosCompletados = _mision.Objetivos.Count,
            TotalObjetivos = _mision.Objetivos.Count,
            Ejecuciones = _ejecuciones,
            SolucionRevelada = _solucionRevelada,
            RangoAnterior = rangoAnterior,
            RangoNuevo = rangoNuevo,
            SubioDeRango = rangoNuevo != rangoAnterior
        };

        Director($"¡Misión cumplida! {premio.TextoXp}. Así se trabaja en BANCOMAX.");
        if (_oficina is not null) Oficina = Planificador.ConVeredicto(_oficina, true);
        _ = MostrarResultadoTrasOficina(sesion);
    }

    /// <summary>La vista la rellena: espera a que la oficina termine de animar (null si no hay oficina en pantalla).</summary>
    public Func<Task>? EsperarOficina { get; set; }

    /// <summary>
    /// Pasa a la pantalla de resultados cuando la oficina termina de representar la última sentencia y el sello de
    /// aprobado, y tras unos segundos de celebración. Antes esperaba 2,8 s fijos y la animación quedaba cortada.
    /// </summary>
    private async Task MostrarResultadoTrasOficina(GameSession sesion)
    {
        if (EsperarOficina is { } esperar)
            await Task.WhenAny(esperar(), Task.Delay(TimeSpan.FromMinutes(2))); // tope por si se deja en pausa
        await Task.Delay(TimeSpan.FromSeconds(2.5));   // sello y felicitación del director
        if (!ReferenceEquals(_main.PaginaActual, this)) return;
        _consola.Dispose();
        _main.MostrarResultado(sesion);
    }

    // ------------------------------------------------------------------
    //  Refresco de tablas, esquema y diagrama
    // ------------------------------------------------------------------

    /// <summary>Lo que se lee de la base para refrescar los paneles (se puede leer fuera del hilo de la interfaz).</summary>
    private sealed record DatosRefresco(List<TablaVm> Tablas, SchemaGraph? Grafo, List<string> Errores);

    private void RefrescarTodo()
    {
        if (Motor?.LecturasEnPausa == true) return; // tras el BEGIN del jugador los paneles siguen igual (ver IMotorSql.LecturasEnPausa)
        AplicarRefresco(LeerRefresco(Motor));
    }

    /// <summary>
    /// Igual que <see cref="RefrescarTodo"/> pero las consultas (hasta 40 COUNT(*) + contenido + esquema) van en
    /// segundo plano: antes se hacían en el hilo de la interfaz y la ventana se congelaba tras cada ejecución.
    /// </summary>
    private async Task RefrescarTodoAsync()
    {
        var motor = Motor;
        if (motor?.LecturasEnPausa == true) return; // tras el BEGIN del jugador los paneles siguen igual (ver IMotorSql.LecturasEnPausa)
        DatosRefresco datos;
        try { datos = await Espera.EnSegundoPlano("Actualizando tablas y esquema…", () => LeerRefresco(motor)); }
        catch (Exception ex) { datos = new DatosRefresco(new(), null, new() { "Error al refrescar: " + ex.Message }); }
        AplicarRefresco(datos);
    }

    private DatosRefresco LeerRefresco(IMotorSql? motor)
    {
        var tablas = new List<TablaVm>();
        var errores = new List<string>();
        if (motor is null) return new DatosRefresco(tablas, null, errores);
        try
        {
            foreach (var tabla in motor.NombresTablas().Take(40))
            {
                if (EsRedis)
                {
                    tablas.Add(new TablaVm(tabla, 1, motor.ContenidoTabla(tabla)));
                    continue;
                }
                var id = _dialecto == Dialectos.MySql ? $"`{tabla}`" : $"\"{tabla.Replace("\"", "\"\"")}\"";
                var conteo = motor.Consultar($"SELECT COUNT(*) FROM {id}");
                var filas = conteo is not null && conteo.Filas.Count == 1 && int.TryParse(conteo.Filas[0][0], out var n) ? n : 0;
                tablas.Add(new TablaVm(tabla, filas, motor.ContenidoTabla(tabla)));
            }
        }
        catch (Exception ex)
        {
            errores.Add("Error al refrescar las tablas: " + ex.Message);
        }
        SchemaGraph? grafo = null;
        try { grafo = SchemaIntrospector.Leer(motor, 4); }
        catch (Exception ex) { errores.Add("Error al leer el esquema: " + ex.Message); }
        return new DatosRefresco(tablas, grafo, errores);
    }

    private void AplicarRefresco(DatosRefresco d)
    {
        foreach (var e in d.Errores) LogLinea(e, "error");
        Tablas.Clear();
        Esquema.Clear();
        if (Motor is null)
        {
            Tablas.Add(new TablaVm("(sin conexión)", 0, "Conéctate al servidor para ver los datos."));
            Grafo = new SchemaGraph();
            Esquema.Add(new EsquemaVm("(sin conexión)", 0, "Abre la sesión desde la terminal."));
            return;
        }
        foreach (var t in d.Tablas) Tablas.Add(t);
        if (Tablas.Count == 0)
            Tablas.Add(new TablaVm(EsRedis ? "(sin claves)" : "(sin tablas)", 0, EsRedis ? "La base lógica está vacía." : "La base de datos está vacía: crea tu primera tabla con CREATE TABLE."));
        if (d.Grafo is { } g)
        {
            Grafo = g;
            foreach (var t in g.Tablas)
                Esquema.Add(new EsquemaVm(t.Nombre, (int)Math.Max(0, t.Filas),
                    string.Join(" · ", t.Columnas.Select(c => (c.EsPk ? "🔑" : c.EsFk ? "🔗" : "") + c.Nombre))));
        }
        if (Esquema.Count == 0)
            Esquema.Add(new EsquemaVm(EsRedis ? "(sin claves)" : "(sin esquema)", 0, EsRedis ? "Crea claves con SET/HSET/LPUSH…" : "La base no tiene tablas aún."));
    }

    private void LogLinea(string texto, string clase) => Log.Add(new LogLineaVm(new LineaSalida(texto, clase)));

    private void LogVarias(List<LineaSalida> lineas)
    {
        foreach (var l in lineas) Log.Add(new LogLineaVm(l));
    }

    // ------------------------------------------------------------------
    //  Herramientas de operador (modo Empresarial)
    // ------------------------------------------------------------------

    private async Task CargarLote()
    {
        if (_finalizada || Ocupado() || !ComprobarConexion()) return;
        if (string.IsNullOrWhiteSpace(_mision.CargaSql))
        {
            LogLinea("La central no envió ningún lote CSV para esta misión.", "info");
            return;
        }
        LogLinea("CARGA MASIVA: ejecutando el lote CSV del turno (zona de staging)...", "sql");
        _ocupado = true;
        try
        {
            var motor = Motor!;
            var carga = _mision.CargaSql;
            await Espera.EnSegundoPlano("Cargando el lote CSV…", () => { motor.EjecutarSetup(carga); return true; });
            LogLinea("Carga completada: lote disponible en staging_lotes. Revísalo con SELECT * FROM staging_lotes;", "exito");
            await RefrescarTodoAsync();
            await EvaluarObjetivos(new List<ResultadoConsulta>());
        }
        catch (Exception ex)
        {
            LogLinea("ERROR en la carga masiva: " + ex.Message, "error");
            return;
        }
        finally { _ocupado = false; }
        IntentarFinalizar();
    }

    /// <summary>Backup .sql (CREATE + INSERT). En PostgreSQL/MySQL se enseña la herramienta real.</summary>
    private void GenerarBackup()
    {
        if (_finalizada || Ocupado() || !ComprobarConexion()) return;
        if (!EsSqlite)
        {
            LogLinea(_dialecto switch
            {
                Dialectos.Postgres => "En PostgreSQL las copias se hacen con pg_dump. Escribe en la terminal, por ejemplo:\n  pg_dump -U sqlquest -d sqlquest_lab -f backups/mi_copia.sql",
                Dialectos.MySql => "En MySQL las copias se hacen con mysqldump. Escribe en la terminal, por ejemplo:\n  mysqldump -u root -p sqlquest_lab > backups/mi_copia.sql",
                _ => "En Redis la persistencia se fuerza con SAVE o BGSAVE (genera dump.rdb). Escríbelo en la terminal."
            }, "pista");
            return;
        }
        try
        {
            if (CopiaSeguridadSqlite.Volcar(Motor!, DateTime.Now) is not { } copia)
            {
                LogLinea("Backup vacío: la base de datos no tiene tablas todavía.", "pista");
                return;
            }
            var rutaBackup = CopiaSeguridadSqlite.Guardar(copia.Sql);
            LogLinea($"BACKUP generado: {rutaBackup} ({copia.Tablas} tabla(s), {copia.Filas} fila(s)).", "exito");
            LogLinea("Sirve para restaurar la base con: sqlite3 nueva.db < archivo.sql", "info");
        }
        catch (Exception ex)
        {
            LogLinea("ERROR generando el backup: " + ex.Message, "error");
        }
    }

}
