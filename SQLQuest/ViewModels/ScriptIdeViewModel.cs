// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Threading;
using SQLQuest.Services.Oficina;
using SQLQuest.Models;
using SQLQuest.Services;
using SQLQuest.Services.Nexo;
using SQLQuest.Services.Redis;
using SQLQuest.Services.Sandbox;

namespace SQLQuest.ViewModels;

/// <summary>Elemento del explorador de archivos del proyecto Nexo.</summary>
public sealed class ArchivoNodoVm
{
    public ArchivoNodoVm(string ruta, bool esCarpeta, int nivel)
    {
        Ruta = ruta;
        EsCarpeta = esCarpeta;
        Nivel = nivel;
    }

    public string Ruta { get; }
    public bool EsCarpeta { get; }
    public int Nivel { get; }
    public string Nombre => Path.GetFileName(Ruta.TrimEnd('/'));
    public Avalonia.Thickness Sangria => new(8 + Nivel * 14, 2, 4, 2);
    public string Icono => EsCarpeta ? "▾ 📁" : Path.GetExtension(Ruta) switch
    {
        ".nx" => "  ◆",
        ".csv" => "  ▦",
        ".json" => "  { }",
        ".md" => "  ¶",
        ".db" => "  🗄",
        ".sql" => "  ≡",
        _ => "  ·"
    };
    public IBrush Color => new SolidColorBrush(Avalonia.Media.Color.Parse(EsCarpeta ? "#94A3B8" : Path.GetExtension(Ruta) switch
    {
        ".nx" => "#A78BFA",
        ".csv" => "#34D399",
        ".db" => "#FBBF24",
        _ => "#CBD5E1"
    }));
}

/// <summary>Pestaña abierta en el editor.</summary>
public sealed class PestanaArchivoVm : ViewModelBase
{
    private string _contenido;
    private bool _modificado;
    private bool _activa;

    public PestanaArchivoVm(string ruta, string contenido, bool soloLectura)
    {
        Ruta = ruta;
        _contenido = contenido;
        SoloLectura = soloLectura;
    }

    public string Ruta { get; }
    public bool SoloLectura { get; }
    public string Nombre => Path.GetFileName(Ruta);
    public string Titulo => (_modificado ? "● " : "") + Nombre;
    public string Contenido
    {
        get => _contenido;
        set
        {
            if (!SetProperty(ref _contenido, value ?? "")) return;
            Modificado = true;
        }
    }
    public bool Modificado { get => _modificado; set { if (SetProperty(ref _modificado, value)) OnPropertyChanged(nameof(Titulo)); } }
    public bool Activa { get => _activa; set { if (SetProperty(ref _activa, value)) { OnPropertyChanged(nameof(Fondo)); OnPropertyChanged(nameof(Borde)); } } }
    public IBrush Fondo => new SolidColorBrush(Avalonia.Media.Color.Parse(_activa ? "#141D31" : "#0B1222"));
    public IBrush Borde => new SolidColorBrush(Avalonia.Media.Color.Parse(_activa ? "#A78BFA" : "#1F2A3D"));
}

/// <summary>Diagnóstico (problema) del analizador de Nexo.</summary>
public sealed record ProblemaVm(string Archivo, int Linea, int Columna, string Mensaje, string Tipo)
{
    public string Texto => $"{Archivo}:{Linea}:{Columna}  {Tipo}: {Mensaje}";
}

/// <summary>Característica del lenguaje (desbloqueada o no) para el panel de referencia.</summary>
public sealed record CaracteristicaVm(string Id, string Tipo, string Descripcion, bool Disponible)
{
    public string Icono => Disponible ? "✔" : "🔒";
    public IBrush Color => new SolidColorBrush(Avalonia.Media.Color.Parse(Disponible ? "#34D399" : "#64748B"));
    public string Etiqueta => (Tipo == "modulo" ? "use " : "") + Id;
}

/// <summary>
/// IDE de la etapa Scripting (estilo VSCodium): explorador de archivos del proyecto, pestañas,
/// editor de código Nexo, terminal, problemas, SQL ejecutado, explorador de la base de datos
/// y simulador de tráfico HTTP para la web del banco. Todo corre en el sandbox de la misión.
/// </summary>
public sealed class ScriptIdeViewModel : ViewModelBase, IDisposable
{
    private readonly MainWindowViewModel _main;
    private readonly string _raiz;
    private PestanaArchivoVm? _actual;
    private bool _ejecutando;
    private bool _finalizada;
    private bool _reiniciarBd = true;
    private CancellationTokenSource? _cts;
    private SchemaGraph? _grafo;
    private string _pregunta = "";
    private int _pistas;
    private int _ejecuciones;
    private string _estado = "Listo";
    private string _nuevoArchivo = "";
    private DispatcherTimer? _timerAnalisis;

    public Mission Mision { get; }

    public ObservableCollection<ArchivoNodoVm> Archivos { get; } = new();
    public ObservableCollection<PestanaArchivoVm> Pestanas { get; } = new();
    public ObservableCollection<LogLineaVm> Salida { get; } = new();
    public ObservableCollection<ProblemaVm> Problemas { get; } = new();
    public ObservableCollection<string> SqlEjecutado { get; } = new();
    public ObservableCollection<LogLineaVm> Trafico { get; } = new();
    public ObservableCollection<ObjetivoItem> Objetivos { get; } = new();
    public ObservableCollection<GuideDocumentLineViewModel> ClaseLineas { get; } = new();
    public ObservableCollection<CaracteristicaVm> Caracteristicas { get; } = new();
    public ObservableCollection<AyudaItemVm> Ayudas { get; } = new();
    public ObservableCollection<AyudaItemVm> Respuestas { get; } = new();
    public ObservableCollection<TablaVm> Tablas { get; } = new();

    public RelayCommand EjecutarCommand { get; }
    public RelayCommand DetenerCommand { get; }
    public RelayCommand GuardarCommand { get; }
    public RelayCommand AbrirCommand { get; }
    public RelayCommand CerrarPestanaCommand { get; }
    public RelayCommand ActivarPestanaCommand { get; }
    public RelayCommand RestaurarCommand { get; }
    public RelayCommand NuevoArchivoCommand { get; }
    public RelayCommand PistaCommand { get; }
    public RelayCommand SolucionCommand { get; }
    /// <summary>Abre la terminal / la clase en una ventana aparte donde se puede seleccionar todo y copiar.</summary>
    public RelayCommand CopiarTerminalCommand { get; }
    public RelayCommand VerClaseCommand { get; }
    public RelayCommand CerrarAyudaCommand { get; }
    public RelayCommand UsarSolucionCommand { get; }
    public RelayCommand PreguntarCommand { get; }
    public RelayCommand SalirCommand { get; }
    public RelayCommand GuiaCommand { get; }

    // ---------------- back-office animado del banco ----------------

    private PlanOficina? _oficina;
    /// <summary>Lo que la oficina representa: las sentencias SQL que lanzó el programa en la última ejecución.</summary>
    public PlanOficina? Oficina { get => _oficina; private set { _oficina = value; OnPropertyChanged(); } }

    /// <summary>Lo que explica el director al abrir la misión.</summary>
    public List<string> DiscursoDirector { get; } = new();

    /// <summary>El director comenta el resultado de la ejecución (la vista lo muestra como bocadillo).</summary>
    public event Action<string, bool>? DirectorHabla;

    private bool _huboErrorEjecucion;

    private string RutaBd => Path.Combine(_raiz, "banco.db");

    private Instantanea FotoBd(string? ruta = null)
    {
        if (ruta is null && _motor != ProyectoNexo.Sqlite)
        {
            try { using var m = ProyectoNexo.AbrirBd(Mision, _motor, _raiz); return m is null ? new Instantanea() : Instantanea.Tomar(m); }
            catch { return new Instantanea(); }
        }
        ruta ??= RutaBd;
        if (!File.Exists(ruta)) return new Instantanea();
        try
        {
            using var motor = new MotorSql(ruta, true);
            return Instantanea.Tomar(motor);
        }
        catch
        {
            return new Instantanea();
        }
    }

    public ScriptIdeViewModel(MainWindowViewModel main, Mission mision, ContextoJuego contexto = ContextoJuego.Campana)
    {
        _main = main;
        Mision = mision;
        _contexto = contexto;
        EsEstudiante = contexto == ContextoJuego.Estudiante;
        EsLaboratorio = Laboratorio.Es(mision);
        _raiz = EsLaboratorio
            ? Laboratorio.CarpetaNexo
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest", "nexo", $"mision{mision.Id}");
        // laboratorio: SQLite por defecto; la base NUNCA se reinicia sola (el trabajo se conserva)
        _motor = EsLaboratorio ? MotorDisponible(main.Perfil.MotorLaboratorioNexo) : MotorDisponible(ProyectoNexo.Motor(mision, main.Perfil.MotorScripting));
        if (EsLaboratorio) _reiniciarBd = false;

        EjecutarCommand = new RelayCommand(async () => await Ejecutar(), () => !_ejecutando && !_finalizada);
        DetenerCommand = new RelayCommand(() => _cts?.Cancel(), () => _ejecutando);
        GuardarCommand = new RelayCommand(() => GuardarTodo(true));
        AbrirCommand = new RelayCommand(p => { if (p is ArchivoNodoVm n && !n.EsCarpeta) Abrir(n.Ruta); });
        CerrarPestanaCommand = new RelayCommand(p => { if (p is PestanaArchivoVm t) Cerrar(t); });
        ActivarPestanaCommand = new RelayCommand(p => { if (p is PestanaArchivoVm t) Activar(t); });
        // no mientras el programa corre: Restaurar borra la carpeta del proyecto y recrea banco.db, y el programa
        // (en segundo plano) seguía leyendo y escribiendo en ella → errores de E/S y objetivos sobre el proyecto ya borrado
        RestaurarCommand = new RelayCommand(() =>
        {
            if (_ejecutando) return;
            if (EsLaboratorio && !Confirmar(ref _confirmarProyecto, "«Empezar de cero» borra TODOS los archivos de tu proyecto del laboratorio")) return;
            RestaurarProyecto();
            Linea(EsLaboratorio ? "🧪 Proyecto del laboratorio vuelto al ejemplo inicial." : "Proyecto restaurado a su estado inicial.", "info");
        }, () => !_ejecutando);
        RestablecerBdCommand = new RelayCommand(() =>
        {
            if (EsLaboratorio && !Confirmar(ref _confirmarBd, "«Vaciar BD» borra las tablas y los datos de tu laboratorio")) return;
            RestablecerBd();
        }, () => !_ejecutando);
        EnviarForjaCommand = new RelayCommand(async () => await EnviarForja(), () => !_ejecutando);
        UsarPostgresCommand = new RelayCommand(() => CambiarMotor(ProyectoNexo.Postgres));
        UsarMysqlCommand = new RelayCommand(() => CambiarMotor(ProyectoNexo.MySql));
        NuevoArchivoCommand = new RelayCommand(CrearArchivo);
        PistaCommand = new RelayCommand(ComprarPista);
        SolucionCommand = new RelayCommand(VerSolucion);
        CerrarAyudaCommand = new RelayCommand(() => { PistasAbiertas = false; SolucionAbierta = false; });
        UsarSolucionCommand = new RelayCommand(UsarSolucion);
        CopiarTerminalCommand = new RelayCommand(() =>
            Dialogos.Copiar("la terminal", Dialogos.Unir(Salida.Select(l => l.Texto))));
        VerClaseCommand = new RelayCommand(() =>
            Dialogos.Copiar("la clase", ClaseTitulo + "\n\n" + Dialogos.Unir(ClaseLineas.Select(l => l.Text))));
        PreguntarCommand = new RelayCommand(Preguntar);
        GuiaCommand = new RelayCommand(_main.MostrarGuia);
        SalirCommand = new RelayCommand(() =>
        {
            _cts?.Cancel();
            GuardarTodo(false);
            if (EsLaboratorio)
            {
                Laboratorio.AlSalir(_main.Perfil, Mision);
                _main.MostrarLaboratorio();
            }
            else _main.VolverAEtapa(Mision, _contexto);
        });

        foreach (var o in mision.Objetivos) Objetivos.Add(new ObjetivoItem(o.Descripcion));
        var clase = mision.Clase ?? BaseConocimiento.ClasePorDefecto(mision);
        ClaseTitulo = clase.Titulo;
        foreach (var l in MarkdownLineas.Renderizar(clase.Contenido)) ClaseLineas.Add(l);
        foreach (var a in mision.Ayuda) Ayudas.Add(new AyudaItemVm(a.Pregunta, a.Respuesta));
        var permitidos = Permitidos;
        foreach (var c in NexoCaracteristicas.Todas)
            Caracteristicas.Add(new CaracteristicaVm(c.Id, c.Tipo, c.Descripcion, permitidos is null || permitidos.Contains(c.Id)));

        if (!Directory.Exists(_raiz) || !Directory.EnumerateFileSystemEntries(_raiz).Any()) RestaurarProyecto();
        else
        {
            // proyectos de versiones anteriores: la DB_URL del administrador pasa a la del usuario de Nexo
            if (ProyectoNexo.MigrarUrlsAntiguas(_raiz) > 0)
                Linea("Proyecto actualizado: DB_URL usa ahora el usuario de la aplicación (sin privilegios de administrador).", "info");
            // PostgreSQL/MySQL: la base del proyecto se crea si falta y nunca se borra; si viene de una versión
            // anterior (del superusuario), AsegurarBd se la entrega al usuario de Nexo
            if (_motor != ProyectoNexo.Sqlite)
                try { ProyectoNexo.AsegurarBd(Mision, _motor, _raiz); } catch (Exception ex) { Linea("No se pudo abrir la base: " + ex.Message, "error"); }
            RefrescarArbol();
            AbrirInicial();
            RefrescarBd();
        }

        var presentacion = !_main.Perfil.DirectorPresentado;
        if (mision.Incidente is { } inc)
        {
            // incidente sorpresa: la alarma la da quien está de guardia, antes que nada
            DiscursoDirector.Add($"🚨 {inc.Codigo} · {inc.Severidad}. Soy {inc.Quien}. {inc.Alerta}");
            DiscursoDirector.Add($"({inc.Quien}) Investiga los logs/ del proyecto y el tráfico de la terminal. Si en tus pruebas rompes la base, ♻ Restablecer BD la deja como al empezar.");
        }
        else if (EsLaboratorio)
        {
            presentacion = false;
            DiscursoDirector.Add("Bienvenido a tu laboratorio de Nexo. Aquí no hay tickets: todas las librerías y Forja están abiertas.");
            DiscursoDirector.Add("main.nx es tu script libre. Para la app Forja usa la terminal de Forja de abajo: forja migrar, GET /notas, POST /notas {\"titulo\": \"hola\"}…");
        }
        else DiscursoDirector.AddRange(DirectorSucursal.Discurso(mision, false, "", presentacion));
        if (presentacion) { _main.Perfil.DirectorPresentado = true; _main.Perfil.Guardar(); }
        Oficina = Planificador.SoloEstado(FotoBd());

        if (EsLaboratorio)
        {
            Linea($"🧪 LABORATORIO DE NEXO · tu proyecto está en {Creditos.RutaVisible(_raiz)}", "info");
            Linea("Todo desbloqueado: db, orm, fs, json, csv, tiempo, mates, log, seguridad, redis, entorno y Forja. Sin misiones ni objetivos.", "info");
            Linea(_main.Perfil.LaboratorioConservar
                ? $"💾 Tus archivos y tu base ({EtiquetaMotor}) se conservan al salir."
                : "🧹 Modo efímero: al salir se borrará el proyecto (cámbialo en «Conservar al salir»).", "pista");
            Linea("Terminal de Forja (abajo): forja migrar · forja sembrar · forja rutas · forja comandos · GET /notas · POST /notas {\"titulo\": \"hola\"}", "sql");
        }
        else
        {
            Linea($"Nexo · proyecto de la misión en {Creditos.RutaVisible(_raiz)}", "info");
            Linea("Los archivos y la base de datos de esta carpeta SOBREVIVEN al cerrar el juego: eso es la memoria persistente.", "info");
        }
        Linea("Pulsa ▶ Ejecutar (F5) para correr " + Mision.Entrada + (EsWeb ? " y lanzar el tráfico simulado contra tu backend." : "."), "sql");
        if (Mision.Subetapa >= 3 && !EsLaboratorio)
        {
            var preferido = ProyectoNexo.Motor(Mision, _main.Perfil.MotorScripting);
            if (ProyectoNexo.EsTopologia(Mision))
                Linea("Esta misión simula VARIOS servidores (principal, réplica, reporting…) con un archivo .db por nodo: su laboratorio es SQLite aunque hayas elegido otro motor.", "info");
            else if (_motor != preferido)
                Linea($"⚠ {(preferido == ProyectoNexo.MySql ? "MySQL" : "PostgreSQL")} no está arrancado: esta misión usa SQLite hasta que levantes los contenedores en ⚙ Entorno.", "error");
            else Linea($"Base de la misión: {EtiquetaMotor} ({ProyectoNexo.NombreBd(Mision)}). La URL está en DB_URL del archivo .env (nunca en el código).", "info");
        }
        if (Mision.Incidente is { } alarma)
        {
            Linea($"🚨 ALERTA {alarma.Codigo} · severidad {alarma.Severidad} · {(alarma.EsCiberataque ? "ciberataque en curso" : "incidencia de sistemas")}", "error");
            foreach (var t in alarma.Trafico) Linea("   " + t, "error");
        }
    }

    // ---------------- 🧪 laboratorio ----------------

    public bool EsLaboratorio { get; }
    public bool NoEsLaboratorio => !EsLaboratorio;
    /// <summary>La pestaña de tráfico HTTP también está en el laboratorio (peticiones a tu app Forja).</summary>
    public bool MostrarTrafico => EsWeb || EsLaboratorio;
    public RelayCommand EnviarForjaCommand { get; }
    public RelayCommand UsarSqliteCommand => _usarSqlite ??= new RelayCommand(() => CambiarMotor(ProyectoNexo.Sqlite));
    private RelayCommand? _usarSqlite;
    private string _entradaForja = "";
    public string EntradaForja { get => _entradaForja; set => SetProperty(ref _entradaForja, value ?? ""); }
    private bool _confirmarProyecto, _confirmarBd;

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

    /// <summary>Acciones que borran trabajo del laboratorio: piden un segundo clic en 6 s.</summary>
    private bool Confirmar(ref bool armado, string aviso)
    {
        if (armado) { armado = false; return true; }
        armado = true;
        Linea($"⚠ {aviso}. Pulsa el botón otra vez en 6 s para confirmar.", "pista");
        DispatcherTimer.RunOnce(() => { _confirmarProyecto = false; _confirmarBd = false; }, TimeSpan.FromSeconds(6));
        return false;
    }

    private async void CambiarMotorLaboratorio(string motor)
    {
        if (motor == _motor || _ejecutando) return;
        if (MotorDisponible(motor) != motor)
        {
            Linea($"{(motor == ProyectoNexo.MySql ? "MySQL" : "PostgreSQL")} no está arrancado: levántalo en ⚙ Entorno. Sigues con {EtiquetaMotor}.", "error");
            return;
        }
        _motor = motor;
        _main.Perfil.MotorLaboratorioNexo = motor;
        _main.Perfil.Guardar();
        try
        {
            File.WriteAllText(RutaSegura(".env"), ProyectoNexo.Env(Mision, _motor, true));
            File.WriteAllText(RutaSegura(".env.ejemplo"), ProyectoNexo.Env(Mision, _motor, false));
            foreach (var p in Pestanas.Where(p => p.Ruta is ".env" or ".env.ejemplo")) p.Contenido = File.ReadAllText(RutaSegura(p.Ruta));
            // cada motor conserva su propia base: se crea si todavía no existe, nunca se borra.
            // Mientras tanto no se puede ejecutar (F5 lanzaría el programa contra una base a medio crear).
            _ejecutando = true;
            NotificarEjecucion();
            await Espera.EnSegundoPlano($"Abriendo tu base en {NombreServidor}…", () => ProyectoNexo.AsegurarBd(Mision, _motor, _raiz));
            Linea($"Motor de la base: {EtiquetaMotor}. DB_URL del .env actualizada; tus datos de cada motor se conservan.", "exito");
        }
        catch (Exception ex) { Linea("No se pudo preparar la base: " + ex.Message, "error"); }
        finally
        {
            _ejecutando = false;
            NotificarEjecucion();
        }
        RefrescarBd();
        Oficina = Planificador.SoloEstado(FotoBd());
        OnPropertyChanged(nameof(MotorEsPostgres));
        OnPropertyChanged(nameof(MotorEsMysql));
        OnPropertyChanged(nameof(MotorEsSqlite));
        OnPropertyChanged(nameof(EtiquetaMotor));
        ArchivoActivoCambio?.Invoke();
    }

    /// <summary>
    /// Terminal de Forja del laboratorio: «forja migrar|sembrar|rutas|comandos|&lt;firma&gt; args» y peticiones
    /// «GET /ruta», «POST /ruta {json}», PUT, PATCH, DELETE contra la app del proyecto.
    /// </summary>
    private async Task EnviarForja()
    {
        var linea = _entradaForja.Trim();
        if (linea.Length == 0 || _ejecutando) return;
        EntradaForja = "";
        GuardarTodo(false);
        Linea("forja> " + linea, "sql");
        var partes = linea.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var orden = partes[0].ToUpperInvariant();
        var resto = partes.Length > 1 ? partes[1].Trim() : "";
        _ejecutando = true;
        NotificarEjecucion();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        try
        {
            await Task.Run(() =>
            {
                using var app = ForjaApp.Cargar(_raiz, CrearHost(ct));
                if (app.ErroresCarga.Count > 0)
                {
                    Despachar(() =>
                    {
                        Linea("La app Forja no carga (config/, app/, rutas/):", "error");
                        foreach (var e in app.ErroresCarga) Linea($"{e.Archivo}:{e.Linea} {e.Tipo}: {e.Mensaje}", "error");
                    });
                    return;
                }
                if (orden == "FORJA")
                {
                    var sub = resto.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                    var cmd = sub.Length > 0 ? sub[0].ToLowerInvariant() : "rutas";
                    switch (cmd)
                    {
                        case "migrar": { var r = app.Migrar(); Despachar(() => { MostrarResultado(r, "migraciones"); foreach (var s in r.SqlEjecutado) SqlEjecutado.Add(s); }); break; }
                        case "sembrar": { var r = app.Sembrar(); Despachar(() => { MostrarResultado(r, "semillas"); foreach (var s in r.SqlEjecutado) SqlEjecutado.Add(s); }); break; }
                        case "rutas":
                        {
                            var rutas = app.Rutas;
                            Despachar(() =>
                            {
                                if (rutas.Count == 0) Linea("No hay rutas: defínelas en rutas/*.nx con Ruta.get(\"/ruta\", \"Controlador@metodo\").", "pista");
                                foreach (var r in rutas) Linea($"  {r.Metodo,-7} {r.Patron,-30} → {r.Accion}", "tabla");
                            });
                            break;
                        }
                        case "comandos":
                        {
                            var cs = app.Comandos;
                            Despachar(() =>
                            {
                                if (cs.Count == 0) Linea("No hay comandos: crea una clase que extienda Comando con static firma = \"grupo:nombre\".", "pista");
                                foreach (var c in cs) Linea("  forja " + c, "tabla");
                            });
                            break;
                        }
                        default:
                        {
                            var args = sub.Length > 1 ? sub[1].Split(' ', StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
                            var r = app.EjecutarComando(cmd, args);
                            Despachar(() => { MostrarResultado(r, cmd); foreach (var s in r.SqlEjecutado) SqlEjecutado.Add(s); });
                            break;
                        }
                    }
                    return;
                }
                if (orden is not ("GET" or "POST" or "PUT" or "PATCH" or "DELETE"))
                {
                    Despachar(() => Linea("Órdenes: forja migrar · forja sembrar · forja rutas · forja comandos · forja <firma> [args] · GET|POST|PUT|PATCH|DELETE /ruta [{json}]", "pista"));
                    return;
                }
                var (ruta, cuerpo) = SepararCuerpo(resto);
                if (!ruta.StartsWith('/')) ruta = "/" + ruta;
                var req = SolicitudHttp.Crear(orden, ruta, cuerpo);
                var resp = app.Despachar(req);
                Despachar(() =>
                {
                    Trafico.Add(new LogLineaVm(new LineaSalida($"→ {req,-46} {resp.Estado}  ({resp.SqlEjecutado.Count} SQL)",
                        resp.Estado >= 500 ? "error" : resp.Estado >= 400 ? "info" : "exito")));
                    Linea($"HTTP {resp.Estado} · {resp.TipoContenido}", resp.Estado >= 500 ? "error" : resp.Estado >= 400 ? "pista" : "exito");
                    foreach (var l in resp.Salida.Replace("\r", "").Split('\n')) if (l.Length > 0) Linea(l, "tabla");
                    foreach (var l in resp.Cuerpo.Replace("\r", "").Split('\n').Take(80)) Linea(l, "info");
                    foreach (var s in resp.SqlEjecutado) SqlEjecutado.Add(s);
                    foreach (var e in resp.Errores) Linea($"500 · {e.Archivo}:{e.Linea} {e.Mensaje}", "error");
                });
            }, ct);
        }
        catch (OperationCanceledException) { Linea("Detenido.", "pista"); }
        catch (Exception ex) { Linea("Error: " + ex.Message, "error"); }
        finally
        {
            _ejecutando = false;
            LiberarCancelacion();
            NotificarEjecucion();
            RefrescarBd();
            RefrescarArbol();
        }
    }

    /// <summary>«/ruta {json}» → ruta y cuerpo (valores simples; objetos/listas anidados se pasan como texto JSON).</summary>
    private static (string Ruta, Dictionary<string, object?> Cuerpo) SepararCuerpo(string texto)
    {
        var cuerpo = new Dictionary<string, object?>();
        var i = texto.IndexOf('{');
        if (i < 0) return (texto.Trim(), cuerpo);
        var ruta = texto[..i].Trim();
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(texto[i..]);
            foreach (var p in doc.RootElement.EnumerateObject())
                cuerpo[p.Name] = p.Value.ValueKind switch
                {
                    System.Text.Json.JsonValueKind.String => p.Value.GetString(),
                    System.Text.Json.JsonValueKind.Number => p.Value.TryGetInt64(out var l) ? l : p.Value.GetDouble(),
                    System.Text.Json.JsonValueKind.True => true,
                    System.Text.Json.JsonValueKind.False => false,
                    System.Text.Json.JsonValueKind.Null => null,
                    _ => p.Value.GetRawText(),
                };
        }
        catch (System.Text.Json.JsonException) { cuerpo["_cuerpo"] = texto[i..]; }
        return (ruta, cuerpo);
    }

    // ---------------- incidentes ----------------
    public bool HayIncidente => Mision.Incidente is not null;
    public string TituloIncidente => Mision.Incidente is { } i
        ? $"{(i.EsCiberataque ? "🚨 CIBERATAQUE" : "🔥 INCIDENCIA")} · {i.Codigo} · SEVERIDAD {i.Severidad}"
        : "";
    public string TextoIncidente => Mision.Incidente?.Alerta ?? "";

    // ------------------------------------------------------------------
    //  Propiedades
    // ------------------------------------------------------------------

    /// <summary>Modo Estudiante: pistas gratis, mitad de XP y la clase abierta al empezar.</summary>
    public bool EsEstudiante { get; }
    /// <summary>Pestaña desde la que se abrió (campaña, Estudiante, Empresarial o reto): decide el tipo de XP.</summary>
    private readonly ContextoJuego _contexto;
    public int PestanaInicial => EsEstudiante ? 1 : 0;
    public string Titulo => EsLaboratorio ? "🧪 Laboratorio de Nexo" : $"{(EsEstudiante ? "ESTUDIANTE · " : _contexto == ContextoJuego.Empresa ? "EMPRESARIAL · " : "")}{(Mision.EsTutorial ? "TUTORIAL" : Mision.EsDesafio ? "DESAFÍO" : "MISIÓN")} · {Mision.Titulo}";
    public string Subetapa => EsLaboratorio ? "🧪 Modo libre" : Carrera.NombresSubetapa[Math.Clamp(Mision.Subetapa, 0, 4)];
    public string TextoRestablecerBd => EsLaboratorio ? "♻ Vaciar BD" : "♻ Restablecer BD";
    public string TextoRestaurarProyecto => EsLaboratorio ? "♻ Empezar de cero (proyecto)" : "♻ Restaurar proyecto";
    public string Historia => SinMarkdown(Mision.Historia);
    public string Briefing => SinMarkdown(Mision.Briefing);

    private static string SinMarkdown(string t) => t.Replace("**", "");
    public string ClaseTitulo { get; }
    public string EtiquetaXp => $"+{(EsEstudiante ? Mision.XpRecompensa / 2 : Mision.XpRecompensa)} XP " +
                                $"{(_contexto.EsEntrenamiento() ? "entrenamiento" : "campaña")} · +{Mision.MonedasRecompensa} 🪙";
    public string Desbloquea => Mision.Desbloquea.Count == 0 ? "" : "Al completarla desbloqueas: " + string.Join(", ", Mision.Desbloquea);
    public bool HayDesbloqueos => Mision.Desbloquea.Count > 0;
    public bool EsWeb => Mision.Objetivos.Any(o => o.EsHttp);
    public string EjemploReal => Mision.EjemploReal;
    public string EjemploLenguaje => Mision.EjemploLenguaje.Length > 0 ? Mision.EjemploLenguaje : "python";
    public bool HayEjemplo => Mision.EjemploReal.Length > 0;
    public string RaizProyecto => Creditos.RutaVisible(_raiz);

    // ---------------- motor de la base (sub-etapa 3+: PostgreSQL o MySQL) ----------------

    private string _motor;
    public RelayCommand RestablecerBdCommand { get; }
    public RelayCommand UsarPostgresCommand { get; }
    public RelayCommand UsarMysqlCommand { get; }
    /// <summary>El selector de motor solo existe desde la sub-etapa 3.</summary>
    public bool EligeMotor => Mision.Subetapa >= 3 && !ProyectoNexo.EsTopologia(Mision);
    public bool MotorEsSqlite => _motor == ProyectoNexo.Sqlite;
    public bool MotorEsPostgres => _motor == ProyectoNexo.Postgres;
    public bool MotorEsMysql => _motor == ProyectoNexo.MySql;
    public string EtiquetaMotor => _motor switch
    {
        ProyectoNexo.Postgres => "🐘 PostgreSQL",
        ProyectoNexo.MySql => "🐬 MySQL",
        _ => "🪶 SQLite"
    };

    /// <summary>Si el servidor elegido no está arrancado, la misión se juega con SQLite (y se avisa).</summary>
    private static string MotorDisponible(string motor)
    {
        if (motor == ProyectoNexo.Postgres && SandboxManager.ConexionPostgres() is null) return ProyectoNexo.Sqlite;
        if (motor == ProyectoNexo.MySql && SandboxManager.ConexionMySql() is null) return ProyectoNexo.Sqlite;
        return motor;
    }

    private void CambiarMotor(string motor)
    {
        if (_ejecutando) return;
        if (EsLaboratorio)
        {
            CambiarMotorLaboratorio(motor);
            return;
        }
        _main.Perfil.MotorScripting = motor;
        _main.Perfil.Guardar();
        var nuevo = MotorDisponible(ProyectoNexo.Motor(Mision, motor));
        if (nuevo != ProyectoNexo.Motor(Mision, motor))
        {
            Linea($"{(motor == ProyectoNexo.MySql ? "MySQL" : "PostgreSQL")} no está arrancado: ve a Entorno y levanta los contenedores. De momento sigues con SQLite.", "error");
            return;
        }
        _motor = nuevo;
        // el .env cambia (DB_URL apunta al otro servidor); el código del jugador se queda como está
        try
        {
            File.WriteAllText(RutaSegura(".env"), ProyectoNexo.Env(Mision, _motor, true));
            File.WriteAllText(RutaSegura(".env.ejemplo"), ProyectoNexo.Env(Mision, _motor, false));
            foreach (var p in Pestanas.Where(p => p.Ruta is ".env" or ".env.ejemplo")) p.Contenido = File.ReadAllText(RutaSegura(p.Ruta));
        }
        catch (Exception ex) { Linea("No se pudo actualizar el .env: " + ex.Message, "error"); }
        RestablecerBd();
        Linea($"Motor de la base: {EtiquetaMotor}. DB_URL del .env actualizada.", "exito");
        OnPropertyChanged(nameof(MotorEsPostgres));
        OnPropertyChanged(nameof(MotorEsMysql));
        OnPropertyChanged(nameof(EtiquetaMotor));
        ArchivoActivoCambio?.Invoke();
    }

    /// <summary>«♻ Restablecer BD»: la base de la misión vuelve a su estado inicial (tras un DELETE sin WHERE, datos corruptos…).</summary>
    private async void RestablecerBd()
    {
        if (_ejecutando) return;
        // mientras se recrea la base no se puede ejecutar el programa (correría sobre una base a medio borrar)
        _ejecutando = true;
        NotificarEjecucion();
        try
        {
            await Espera.EnSegundoPlano($"Restableciendo la base de la misión en {NombreServidor}…", () => ProyectoNexo.PrepararBd(Mision, _motor, _raiz));
            Linea($"♻ Base restablecida al estado inicial de la misión ({EtiquetaMotor}).", "exito");
            DirectorHabla?.Invoke("Base restablecida: todos los datos vuelven a estar como al empezar el ticket. Tu código sigue intacto.", false);
        }
        catch (Exception ex)
        {
            Linea("No se pudo restablecer la base: " + ex.Message, "error");
        }
        finally
        {
            _ejecutando = false;
            NotificarEjecucion();
        }
        RefrescarBd();
        Oficina = Planificador.SoloEstado(FotoBd());
    }

    private Dictionary<string, string>? _cacheProyecto;
    private DateTime _cacheProyectoHora;

    /// <summary>
    /// Archivos .nx del proyecto (ruta relativa → código) para que el linter resuelva los «use app.x.Y».
    /// Lo del disco se relee como mucho cada 2 s; las pestañas abiertas mandan (aunque no estén guardadas).
    /// </summary>
    public IReadOnlyDictionary<string, string> ArchivosProyecto()
    {
        if (_cacheProyecto is null || DateTime.UtcNow - _cacheProyectoHora > TimeSpan.FromSeconds(2))
        {
            var d = new Dictionary<string, string>();
            try
            {
                if (Directory.Exists(_raiz))
                    foreach (var f in Directory.EnumerateFiles(_raiz, "*.nx", SearchOption.AllDirectories).Take(300))
                        d[Path.GetRelativePath(_raiz, f).Replace('\\', '/')] = File.ReadAllText(f);
            }
            catch { /* proyecto a medio restaurar */ }
            _cacheProyecto = d;
            _cacheProyectoHora = DateTime.UtcNow;
        }
        var r = new Dictionary<string, string>(_cacheProyecto);
        foreach (var p in Pestanas) r[p.Ruta.Replace('\\', '/')] = p.Contenido;
        return r;
    }
    public string Estado { get => _estado; private set => SetProperty(ref _estado, value); }
    public bool Ejecutando => _ejecutando;
    public string ProgresoObjetivos => $"{Objetivos.Count(o => o.Completado)}/{Objetivos.Count}";
    public string MonedasTexto => $"🪙 {_main.Perfil.Monedas}";
    public SchemaGraph? Grafo { get => _grafo; private set => SetProperty(ref _grafo, value); }
    public string Pregunta { get => _pregunta; set => SetProperty(ref _pregunta, value ?? ""); }
    public string NuevoArchivo { get => _nuevoArchivo; set => SetProperty(ref _nuevoArchivo, value ?? ""); }
    public bool ReiniciarBd { get => _reiniciarBd; set => SetProperty(ref _reiniciarBd, value); }
    public string ConteoProblemas => Problemas.Count == 0 ? "PROBLEMAS" : $"PROBLEMAS ({Problemas.Count})";

    public PestanaArchivoVm? Actual
    {
        get => _actual;
        private set
        {
            if (ReferenceEquals(_actual, value)) return;
            if (_actual is not null) _actual.Activa = false;
            _actual = value;
            if (_actual is not null) _actual.Activa = true;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HayArchivo));
            OnPropertyChanged(nameof(RutaActual));
            ArchivoActivoCambio?.Invoke();
        }
    }

    public bool HayArchivo => _actual is not null;
    public string RutaActual => _actual?.Ruta ?? "";

    /// <summary>El code-behind sincroniza el editor cuando cambia la pestaña activa.</summary>
    public event Action? ArchivoActivoCambio;

    /// <summary>Características de Nexo abiertas en esta misión (para el linter del editor).</summary>
    public HashSet<string>? PermitidosEditor => Permitidos;

    private HashSet<string>? Permitidos => ProyectoNexo.Permitidos(Mision, _motor);

    // ------------------------------------------------------------------
    //  Proyecto y archivos
    // ------------------------------------------------------------------

    private void RestaurarProyecto()
    {
        try
        {
            if (Directory.Exists(_raiz)) Directory.Delete(_raiz, true);
            Directory.CreateDirectory(_raiz);
            foreach (var (ruta, contenido) in ProyectoNexo.Archivos(Mision, _motor, false))
            {
                var destino = RutaSegura(ruta);
                Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                File.WriteAllText(destino, contenido);
            }
            if (!Mision.Archivos.ContainsKey(Mision.Entrada))
            {
                var e = RutaSegura(Mision.Entrada);
                Directory.CreateDirectory(Path.GetDirectoryName(e)!);
                if (!File.Exists(e)) File.WriteAllText(e, "// " + Mision.Titulo + "\n");
            }
            PrepararBd();
        }
        catch (Exception ex)
        {
            Linea("No se pudo preparar el proyecto: " + ex.Message, "error");
        }
        Pestanas.Clear();
        Actual = null;
        RefrescarArbol();
        AbrirInicial();
        RefrescarBd();
    }

    /// <summary>Recrea la base de la misión (banco.db, o nexo_m{id} en PostgreSQL/MySQL) con su setup.</summary>
    private string NombreServidor => _motor switch { ProyectoNexo.Postgres => "PostgreSQL", ProyectoNexo.MySql => "MySQL", _ => "SQLite" };

    /// <summary>Igual que PrepararBd pero sin congelar la ventana (pantalla de carga mientras responde el servidor).</summary>
    private async Task PrepararBdAsync()
    {
        try { await Espera.EnSegundoPlano($"Recreando la base de la misión en {NombreServidor}…", () => ProyectoNexo.PrepararBd(Mision, _motor, _raiz)); }
        catch (Exception ex) { Linea("No se pudo preparar la base: " + ex.Message, "error"); }
    }

    private void PrepararBd()
    {
        try { ProyectoNexo.PrepararBd(Mision, _motor, _raiz); }
        catch (Exception ex) { Linea("No se pudo preparar la base: " + ex.Message, "error"); }
    }

    private string RutaSegura(string relativa)
    {
        var completa = Path.GetFullPath(Path.Combine(_raiz, relativa.Replace('\\', '/')));
        if (!completa.StartsWith(Path.GetFullPath(_raiz), StringComparison.Ordinal)) throw new InvalidOperationException("Ruta fuera del proyecto: " + relativa);
        return completa;
    }

    private void RefrescarArbol()
    {
        Archivos.Clear();
        if (!Directory.Exists(_raiz)) return;
        void Recorrer(string dir, int nivel)
        {
            foreach (var d in Directory.GetDirectories(dir).OrderBy(x => x, StringComparer.Ordinal))
            {
                Archivos.Add(new ArchivoNodoVm(Path.GetRelativePath(_raiz, d).Replace('\\', '/') + "/", true, nivel));
                Recorrer(d, nivel + 1);
            }
            foreach (var f in Directory.GetFiles(dir).Where(f => !f.EndsWith("-journal", StringComparison.Ordinal)).OrderBy(x => x, StringComparer.Ordinal))
                Archivos.Add(new ArchivoNodoVm(Path.GetRelativePath(_raiz, f).Replace('\\', '/'), false, nivel));
        }
        Recorrer(_raiz, 0);
    }

    private void AbrirInicial()
    {
        if (File.Exists(Path.Combine(_raiz, Mision.Entrada))) Abrir(Mision.Entrada);
        else if (Archivos.FirstOrDefault(a => a.Ruta.EndsWith(".nx", StringComparison.Ordinal)) is { } primero) Abrir(primero.Ruta);
        // abre también los archivos de código que el ticket pide tocar; el último abierto queda activo
        foreach (var ruta in Mision.SolucionArchivos.Keys.Where(r => r != Mision.Entrada && Mision.Archivos.ContainsKey(r)).OrderBy(r => r, StringComparer.Ordinal))
            if (File.Exists(Path.Combine(_raiz, ruta))) Abrir(ruta);
    }

    private void Abrir(string ruta)
    {
        var existente = Pestanas.FirstOrDefault(p => p.Ruta == ruta);
        if (existente is not null) { Actual = existente; return; }
        if (ruta.EndsWith(".db", StringComparison.Ordinal))
        {
            RefrescarBd();
            Linea($"{ruta} es una base de datos binaria: mírala en la pestaña «Base de datos» del panel inferior.", "info");
            return;
        }
        string texto;
        try { texto = File.ReadAllText(RutaSegura(ruta)); }
        catch (Exception ex) { Linea("No se pudo abrir: " + ex.Message, "error"); return; }
        var p = new PestanaArchivoVm(ruta, texto, false);
        p.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(PestanaArchivoVm.Contenido)) ProgramarAnalisis(); };
        Pestanas.Add(p);
        Actual = p;
        Analizar();
    }

    private void Activar(PestanaArchivoVm t)
    {
        Actual = t;
        Analizar();
    }

    private void Cerrar(PestanaArchivoVm t)
    {
        if (t.Modificado) Guardar(t);
        var i = Pestanas.IndexOf(t);
        Pestanas.Remove(t);
        if (ReferenceEquals(Actual, t)) Actual = Pestanas.Count == 0 ? null : Pestanas[Math.Clamp(i - 1, 0, Pestanas.Count - 1)];
    }

    private void Guardar(PestanaArchivoVm t)
    {
        try
        {
            var destino = RutaSegura(t.Ruta);
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            File.WriteAllText(destino, t.Contenido);
            t.Modificado = false;
        }
        catch (Exception ex)
        {
            Linea("No se pudo guardar " + t.Ruta + ": " + ex.Message, "error");
        }
    }

    private void GuardarTodo(bool avisar)
    {
        var n = 0;
        foreach (var t in Pestanas.Where(p => p.Modificado).ToList()) { Guardar(t); n++; }
        if (avisar) Estado = n == 0 ? "Nada que guardar" : $"{n} archivo(s) guardado(s)";
    }

    private void CrearArchivo()
    {
        var nombre = _nuevoArchivo.Trim().Replace('\\', '/');
        if (nombre.Length == 0 || nombre.Contains("..") || nombre.StartsWith('/'))
        {
            Linea("Escribe una ruta relativa, p. ej. app/modelos/Cliente.nx", "pista");
            return;
        }
        if (!Path.HasExtension(nombre)) nombre += ".nx";
        try
        {
            var destino = RutaSegura(nombre);
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            if (!File.Exists(destino)) File.WriteAllText(destino, "");
        }
        catch (Exception ex)
        {
            Linea("No se pudo crear: " + ex.Message, "error");
            return;
        }
        NuevoArchivo = "";
        RefrescarArbol();
        Abrir(nombre);
    }

    // ------------------------------------------------------------------
    //  Análisis en vivo
    // ------------------------------------------------------------------

    private void ProgramarAnalisis()
    {
        _timerAnalisis?.Stop();
        _timerAnalisis = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _timerAnalisis.Tick += (_, _) => { _timerAnalisis?.Stop(); Analizar(); };
        _timerAnalisis.Start();
    }

    private void Analizar()
    {
        Problemas.Clear();
        if (_actual is null || !_actual.Ruta.EndsWith(".nx", StringComparison.Ordinal)) { OnPropertyChanged(nameof(ConteoProblemas)); return; }
        try
        {
            foreach (var e in Nexo.Analizar(_actual.Contenido, Permitidos, _actual.Ruta))
                Problemas.Add(new ProblemaVm(_actual.Ruta, e.Linea, e.Columna, e.Mensaje, e.Tipo));
        }
        catch
        {
            // el análisis nunca debe romper el editor
        }
        OnPropertyChanged(nameof(ConteoProblemas));
    }

    // ------------------------------------------------------------------
    //  Ejecución
    // ------------------------------------------------------------------

    private NexoHost CrearHost(CancellationToken ct)
    {
        var host = new NexoHost
        {
            RaizSandbox = _raiz,
            Permitidos = Permitidos,
            Semilla = 42,
            Cancelacion = ct,
            Redis = () =>
            {
                if (SandboxManager.RedisReal)
                {
                    try
                    {
                        var r = new RedisRespClient(SandboxManager.Host, SandboxManager.Redis.PuertoHost);
                        r.Ejecutar("SELECT", "2");
                        return r;
                    }
                    catch { /* emulador */ }
                }
                return new RedisEmulador();
            }
        };
        foreach (var (k, v) in Mision.Conexiones) host.Conexiones[k] = v;
        foreach (var c in Mision.ConexionesCaidas) host.ConexionesCaidas.Add(c);
        foreach (var e in Mision.EntradaEstandar) host.Entrada.Enqueue(e);
        return host;
    }

    private async Task Ejecutar()
    {
        if (_ejecutando || _finalizada) return;
        GuardarTodo(false);
        _ejecutando = true;
        _ejecuciones++;
        NotificarEjecucion();
        Salida.Clear();
        SqlEjecutado.Clear();
        Trafico.Clear();
        Estado = "Ejecutando…";
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        var salidaTotal = new StringBuilder();
        string? copiaAntes = null;
        var fotoAntes = new Instantanea();
        var completadosAntes = Objetivos.Count(o => o.Completado);
        var respuestas = new List<(MissionObjective Obj, RespuestaHttp Resp)>();
        try
        {
            if (_reiniciarBd)
            {
                await PrepararBdAsync();
                Linea(_motor == ProyectoNexo.Sqlite ? "$ banco.db restaurada al estado inicial de la misión" : $"$ base {ProyectoNexo.NombreBd(Mision)} recreada en {(_motor == ProyectoNexo.MySql ? "MySQL" : "PostgreSQL")} (estado inicial de la misión)", "sql");
            }

            _huboErrorEjecucion = false;
            copiaAntes = Path.Combine(Path.GetTempPath(), $"sqlquest_nexo_antes_{Environment.ProcessId}_{Mision.Id}.db");
            if (_motor == ProyectoNexo.Sqlite && File.Exists(RutaBd)) File.Copy(RutaBd, copiaAntes, true);
            else copiaAntes = null;
            fotoAntes = copiaAntes is not null ? FotoBd(copiaAntes) : _motor != ProyectoNexo.Sqlite ? FotoBd() : new Instantanea();

            var hayEntrada = File.Exists(Path.Combine(_raiz, Mision.Entrada));
            if (hayEntrada)
            {
                Linea($"$ nexo {Mision.Entrada}", "sql");
                var host = CrearHost(ct);
                var res = await Task.Run(() => Nexo.EjecutarProyecto(_raiz, Mision.Entrada, host), ct);
                MostrarResultado(res);
                salidaTotal.Append(res.Salida);
            }

            if (EsWeb)
            {
                await Task.Run(() =>
                {
                    var host = CrearHost(ct);
                    using var app = ForjaApp.Cargar(_raiz, host);
                    if (app.ErroresCarga.Count > 0)
                    {
                        Despachar(() =>
                        {
                            Linea("$ forja servir", "sql");
                            foreach (var e in app.ErroresCarga) Linea($"{e.Archivo}:{e.Linea} {e.Tipo}: {e.Mensaje}", "error");
                        });
                        return;
                    }
                    Despachar(() => Linea("$ forja migrar && forja sembrar && forja servir", "sql"));
                    var mig = app.Migrar();
                    Despachar(() => MostrarResultado(mig, "migraciones"));
                    var sem = app.Sembrar();
                    Despachar(() => MostrarResultado(sem, "semillas"));
                    Despachar(() => Linea("Servidor Forja escuchando · el simulador envía tráfico real y ataques…", "info"));

                    foreach (var o in Mision.Objetivos.Where(x => x.EsHttp))
                    {
                        if (ct.IsCancellationRequested) break;
                        var p = o.Peticion!;
                        RespuestaHttp? ultima = null;
                        for (var i = 0; i < Math.Max(1, p.Repetir); i++)
                        {
                            var req = SolicitudHttp.Crear(p.Metodo, p.Ruta, p.Cuerpo.ToDictionary(kv => kv.Key, kv => (object?)kv.Value), p.Ip);
                            foreach (var (k, v) in p.Cabeceras) req.Cabeceras[k] = v;
                            ultima = app.Despachar(req);
                            var r = ultima;
                            var ataque = EsAtaque(p);
                            Despachar(() =>
                            {
                                Trafico.Add(new LogLineaVm(new LineaSalida(
                                    $"{(ataque ? "⚠" : "→")} {p.Ip,-14} {req,-46} {r.Estado}  ({r.SqlEjecutado.Count} SQL)",
                                    r.Estado >= 500 ? "error" : ataque ? "pista" : r.Estado >= 400 ? "info" : "exito")));
                                foreach (var s in r.SqlEjecutado) SqlEjecutado.Add(s);
                                foreach (var e in r.Errores) Linea($"500 · {e.Archivo}:{e.Linea} {e.Mensaje}", "error");
                            });
                        }
                        if (ultima is not null) respuestas.Add((o, ultima));
                    }
                }, ct);
            }

            EvaluarObjetivos(salidaTotal.ToString(), respuestas);
        }
        catch (OperationCanceledException)
        {
            Linea("Ejecución detenida por el usuario.", "pista");
        }
        catch (Exception ex)
        {
            Linea("Error del IDE: " + ex.Message, "error");
        }
        finally
        {
            _ejecutando = false;
            LiberarCancelacion();
            NotificarEjecucion();
            RefrescarArbol();
            RefrescarBd();
            Estado = EsLaboratorio ? $"Ejecución #{_ejecuciones} terminada" : $"Ejecución #{_ejecuciones} terminada · objetivos {ProgresoObjetivos}";
            OficinaTrasEjecutar(copiaAntes, fotoAntes, completadosAntes);
        }
        IntentarFinalizar();
    }

    /// <summary>La oficina repite el SQL que lanzó el programa y el director comenta el resultado.</summary>
    private void OficinaTrasEjecutar(string? copiaAntes, Instantanea fotoAntes, int completadosAntes)
    {
        IMotorSql? motorLecturas = null;
        try
        {
            // las lecturas se repiten sobre el estado inicial (programa normal) o el final (backend web, que migra y siembra)
            if (_motor == ProyectoNexo.Sqlite)
            {
                var rutaLecturas = EsWeb || copiaAntes is null ? RutaBd : copiaAntes;
                if (File.Exists(rutaLecturas)) motorLecturas = new MotorSql(rutaLecturas, true);
            }
            var registro = SqlEjecutado.ToList();
            Oficina = registro.Count == 0
                ? Planificador.SoloEstado(FotoBd())
                : Planificador.DesdeRegistro(registro, motorLecturas, fotoAntes, FotoBd(), 12, EsWeb);
        }
        catch
        {
            Oficina = Planificador.SoloEstado(FotoBd());
        }
        finally
        {
            motorLecturas?.Dispose();
            if (copiaAntes is not null) try { File.Delete(copiaAntes); } catch { /* temporal */ }
        }

        var completados = Objetivos.Count(o => o.Completado);
        bool? ok = completados > completadosAntes ? true : _huboErrorEjecucion ? false : null;
        if (_oficina is not null) Oficina = Planificador.ConVeredicto(_oficina, ok);
        SQLQuest.Services.Audio.Sonido.Veredicto(_huboErrorEjecucion, completados > completadosAntes);
        if (_huboErrorEjecucion)
            DirectorHabla?.Invoke("Tu programa ha fallado. Mira el error en rojo de la terminal: indica el archivo y la línea.", true);
        else if (completados == Objetivos.Count && Objetivos.Count > 0)
            DirectorHabla?.Invoke("¡Excelente! Tu programa hace exactamente lo que pedía el banco.", false);
        else if (completados > completadosAntes)
            DirectorHabla?.Invoke($"¡Bien! Objetivo cumplido. Te quedan {Objetivos.Count - completados}.", false);
        else if (SqlEjecutado.Count == 0)
            DirectorHabla?.Invoke("Tu programa no ha lanzado ni una sentencia a la base de datos. ¿Seguro que llamas a la conexión?", false);
        else
            DirectorHabla?.Invoke("Los empleados han hecho lo que pedía tu código, pero aún no es lo que pide el ticket. Revisa los objetivos.", false);
    }

    private static bool EsAtaque(PeticionSimulada p)
    {
        var t = (p.Ruta + " " + string.Join(" ", p.Cuerpo.Values)).ToLowerInvariant();
        return t.Contains('\'') || t.Contains(" or ") || t.Contains("--") || t.Contains("union") || t.Contains("%27") || t.Contains("<script") || p.Repetir > 5;
    }

    private void MostrarResultado(NexoResultado res, string? etiqueta = null)
    {
        foreach (var l in res.Salida.Replace("\r", "").Split('\n'))
            if (l.Length > 0) Linea(l, l.StartsWith("[ERROR]") ? "error" : l.StartsWith("[AVISO]") ? "pista" : "tabla");
        foreach (var s in res.SqlEjecutado) SqlEjecutado.Add(s);
        foreach (var e in res.Errores)
        {
            Linea($"{e.Archivo}:{e.Linea}:{e.Columna} {e.Tipo}: {e.Mensaje}", "error");
            if (!string.IsNullOrWhiteSpace(e.Traza)) Linea(e.Traza!, "info");
        }
        Linea(res.Exito
            ? $"✔ {(etiqueta ?? "programa")} terminado en {res.Duracion.TotalMilliseconds:0} ms · {res.SqlEjecutado.Count} sentencia(s) SQL"
            : $"✖ {(etiqueta ?? "programa")} terminó con errores", res.Exito ? "exito" : "error");
    }

    private void EvaluarObjetivos(string salida, List<(MissionObjective Obj, RespuestaHttp Resp)> respuestas)
    {
        IMotorSql? bd = null;
        try
        {
            bd = ProyectoNexo.AbrirBd(Mision, _motor, _raiz);
            for (var i = 0; i < Mision.Objetivos.Count; i++)
            {
                var o = Mision.Objetivos[i];
                bool ok;
                if (!ProyectoNexo.Aplica(o, _motor)) ok = true;
                else if (o.EsArchivo)
                {
                    var ruta = Path.Combine(_raiz, o.Archivo);
                    var texto = File.Exists(ruta) ? File.ReadAllText(ruta) : null;
                    var contiene = texto is not null && o.FilasEsperadas.SelectMany(f => f).All(t => TextoFlexible.Contiene(texto, t));
                    ok = texto is not null && (o.Negado ? !contiene : contiene);
                }
                else if (o.EsSalida)
                {
                    var contiene = o.FilasEsperadas.SelectMany(f => f).All(t => TextoFlexible.Contiene(salida, t));
                    ok = o.Negado ? !contiene : contiene;
                }
                else if (o.EsHttp)
                {
                    var r = respuestas.FirstOrDefault(x => ReferenceEquals(x.Obj, o)).Resp;
                    if (r is null) ok = false;
                    else
                    {
                        var contiene = o.FilasEsperadas.SelectMany(f => f).All(t => TextoFlexible.Contiene(r.Cuerpo, t));
                        ok = r.Estado == o.EstadoEsperado && (o.Negado ? !contiene || o.FilasEsperadas.Count == 0 : contiene);
                    }
                }
                else if (o.EsConsulta) ok = false;
                else ok = bd is not null && ProyectoNexo.Coincide(bd.Consultar(ProyectoNexo.CheckSql(o, _motor)), o.FilasEsperadas, o.OrdenExacto);

                var antes = Objetivos[i].Completado;
                Objetivos[i].Completado = ok;
                if (ok && !antes) Linea("✔ OBJETIVO CUMPLIDO: " + o.Descripcion, "exito");
            }
        }
        finally
        {
            bd?.Dispose();
        }
        OnPropertyChanged(nameof(ProgresoObjetivos));
        var faltan = Objetivos.Where(o => !o.Completado).ToList();
        if (faltan.Count > 0) Linea($"Objetivos pendientes: {faltan.Count} · {string.Join(" · ", faltan.Select(f => f.Descripcion))}", "pista");
    }

    private void IntentarFinalizar()
    {
        if (_finalizada || Objetivos.Count == 0 || !Objetivos.All(o => o.Completado)) return;
        _finalizada = true;
        NotificarEjecucion();

        var perfil = _main.Perfil;
        var xpCalculada = Math.Max((int)(Mision.XpRecompensa * 0.4), Mision.XpRecompensa - 10 * _pistas);
        if (EsEstudiante) xpCalculada = Mision.XpRecompensa / 2;
        var etapasAntes = _main.EtapasAbiertas();
        var premio = Recompensas.Aplicar(perfil, Mision, xpCalculada, _ejecuciones, _contexto);
        var (xp, monedas, rangoAntes) = (premio.Xp, premio.Monedas, premio.RangoAntes);
        _main.AvisarEtapasNuevas(etapasAntes);
        _main.AvisarRetosNuevos(premio);
        var nuevas = Mision.Desbloquea.Where(d => !perfil.NexoDesbloqueado.Contains(d)).ToList();
        perfil.NexoDesbloqueado.AddRange(nuevas);
        perfil.Guardar();
        if (nuevas.Count > 0)
            _main.Notificar("🔓 Nexo: nuevas palabras reservadas y librerías desbloqueadas → " + string.Join(", ", nuevas), 9);
        if (Mision.Incidente is { } inc)
        {
            Linea($"✅ {inc.Codigo} CERRADO. {inc.Cierre}", "exito");
            DirectorHabla?.Invoke($"{inc.Codigo} cerrado. {inc.Cierre}", false);
        }

        var rangoNuevo = premio.RangoDespues;
        var sesion = new GameSession
        {
            Nivel = Mision.Id,
            TituloNivel = Mision.Titulo,
            Modo = EsEstudiante ? "guiado" : "empresa",
            Contexto = _contexto.Texto(),
            Etapa = "scripting",
            XpEntrenamiento = premio.EsEntrenamiento,
            AmbitoXp = premio.Ambito,
            Aprobado = true,
            XpGanado = xp,
            MonedasGanadas = monedas,
            ObjetivosCompletados = Mision.Objetivos.Count,
            TotalObjetivos = Mision.Objetivos.Count,
            Ejecuciones = _ejecuciones,
            RangoAnterior = rangoAntes,
            RangoNuevo = rangoNuevo,
            SubioDeRango = rangoAntes != rangoNuevo
        };
        _ = MostrarResultadoTrasOficina(sesion);
    }

    /// <summary>La vista la rellena: espera a que la oficina termine de animar (null si no hay oficina en pantalla).</summary>
    public Func<Task>? EsperarOficina { get; set; }

    /// <summary>
    /// Pasa a los resultados cuando la oficina termina de animar y tras unos segundos para ver al director felicitar
    /// (antes eran 3 s fijos y la animación quedaba cortada). Solo si el jugador sigue en esta pantalla: si se fue a
    /// la Guía o al menú, no se le cambia la pantalla.
    /// </summary>
    private async Task MostrarResultadoTrasOficina(GameSession sesion)
    {
        if (EsperarOficina is { } esperar)
            await Task.WhenAny(esperar(), Task.Delay(TimeSpan.FromMinutes(2))); // tope por si se deja en pausa
        await Task.Delay(TimeSpan.FromSeconds(2.5));
        if (ReferenceEquals(_main.PaginaActual, this)) _main.MostrarResultado(sesion);
    }

    // ------------------------------------------------------------------
    //  Base de datos del proyecto
    // ------------------------------------------------------------------

    private void RefrescarBd()
    {
        Tablas.Clear();
        try
        {
            using var motor = ProyectoNexo.AbrirBd(Mision, _motor, _raiz);
            if (motor is null)
            {
                Grafo = new SchemaGraph();
                return;
            }
            Grafo = SchemaIntrospector.Leer(motor, 4);
            foreach (var t in motor.NombresTablas().Take(30))
                Tablas.Add(new TablaVm(t, 0, motor.ContenidoTabla(t)));
        }
        catch (Exception ex)
        {
            Linea("No se pudo leer la base de la misión: " + ex.Message, "error");
        }
    }

    // ------------------------------------------------------------------
    //  Ayuda
    // ------------------------------------------------------------------

    private void ComprarPista()
    {
        if (_pistas >= Mision.Pistas.Count) { Linea("No quedan pistas: usa la ayuda interactiva (gratis).", "info"); MostrarAyudaComprada(false); return; }
        if (EsEstudiante)
        {
            _pistasVistas.Add(Mision.Pistas[_pistas]);
            Linea("PISTA (gratis en modo Estudiante): " + Mision.Pistas[_pistas++], "pista");
            MostrarAyudaComprada(false);
            return;
        }
        if (_main.Perfil.Monedas < MissionViewModel.CostePista) { Linea("No tienes monedas suficientes.", "error"); return; }
        _main.Perfil.Monedas -= MissionViewModel.CostePista;
        SQLQuest.Services.Audio.Sonido.Reproducir(SQLQuest.Services.Audio.Efecto.Monedas);
        _main.Perfil.Guardar();
        _pistasVistas.Add(Mision.Pistas[_pistas]);
        Linea("PISTA: " + Mision.Pistas[_pistas++], "pista");
        MostrarAyudaComprada(false);
        OnPropertyChanged(nameof(MonedasTexto));
    }

    private readonly List<string> _pistasVistas = new();
    private bool _solucionVista;

    // ── Globos de Pista y Solución (salen del botón; texto seleccionable, «Copiar», «Usar en mi código»)
    private bool _pistasAbiertas, _solucionAbierta;
    public bool PistasAbiertas { get => _pistasAbiertas; set => SetProperty(ref _pistasAbiertas, value); }
    public bool SolucionAbierta { get => _solucionAbierta; set => SetProperty(ref _solucionAbierta, value); }
    public string PistasTexto => string.Join("\n\n", _pistasVistas.Select((p, i) => $"{i + 1}. {p}"));
    public string SolucionGlobo
    {
        get
        {
            if (!_solucionVista) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var (ruta, codigo) in Mision.SolucionArchivos.OrderBy(a => a.Key == Mision.Entrada ? 0 : 1).ThenBy(a => a.Key, StringComparer.Ordinal))
            {
                if (Mision.SolucionArchivos.Count > 1) sb.AppendLine("── " + ruta);
                sb.AppendLine(codigo.TrimEnd());
                sb.AppendLine();
            }
            if (Mision.Solucion.Length > 0) sb.AppendLine(Mision.Solucion.TrimEnd());
            return sb.ToString().TrimEnd();
        }
    }

    private void MostrarAyudaComprada(bool solucion)
    {
        if (solucion)
        {
            if (!_solucionVista) return;
            OnPropertyChanged(nameof(SolucionGlobo));
            PistasAbiertas = false;
            SolucionAbierta = true;
        }
        else
        {
            if (_pistasVistas.Count == 0) return;
            OnPropertyChanged(nameof(PistasTexto));
            SolucionAbierta = false;
            PistasAbiertas = true;
        }
    }

    /// <summary>Escribe la solución en los archivos del proyecto (y en las pestañas abiertas). El globo ya pidió confirmar.</summary>
    private void UsarSolucion()
    {
        if (!_solucionVista) return;
        var archivos = Mision.SolucionArchivos.ToDictionary(a => a.Key, a => a.Value);
        if (archivos.Count == 0 && Mision.Solucion.Length > 0 && Mision.Entrada.Length > 0) archivos[Mision.Entrada] = Mision.Solucion;
        if (archivos.Count == 0) { Linea("Esta misión no trae código de solución para copiar.", "info"); return; }
        foreach (var (ruta, codigo) in archivos)
        {
            var abierta = Pestanas.FirstOrDefault(p => p.Ruta == ruta);
            if (abierta is not null) { abierta.Contenido = codigo; Guardar(abierta); continue; }
            try
            {
                var destino = RutaSegura(ruta);
                Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                File.WriteAllText(destino, codigo);
            }
            catch (Exception ex) { Linea("No se pudo escribir " + ruta + ": " + ex.Message, "error"); }
        }
        RefrescarArbol();
        if (archivos.ContainsKey(Mision.Entrada)) Abrir(Mision.Entrada);
        ArchivoActivoCambio?.Invoke();   // el editor recarga el texto de la pestaña activa
        Analizar();
        SolucionAbierta = false;
        Linea($"⇄ Tu código se ha cambiado por la solución ({string.Join(", ", archivos.Keys)}). Léela con calma antes de ejecutarla.", "info");
    }

    private void VerSolucion()
    {
        // ya comprada: se vuelve a enseñar gratis (antes se cobraba cada vez que se pulsaba)
        if (_solucionVista) { MostrarAyudaComprada(true); return; }
        if (_main.Perfil.Monedas < MissionViewModel.CosteSolucion) { Linea("No tienes monedas suficientes.", "error"); return; }
        _main.Perfil.Monedas -= MissionViewModel.CosteSolucion;
        SQLQuest.Services.Audio.Sonido.Reproducir(SQLQuest.Services.Audio.Efecto.Monedas);
        _main.Perfil.Guardar();
        _pistas += 3;
        _solucionVista = true;
        Linea("SOLUCIÓN de referencia (estúdiala; escribirla tú es lo que enseña):", "pista");
        foreach (var (ruta, codigo) in Mision.SolucionArchivos)
        {
            Linea("── " + ruta, "sql");
            foreach (var l in codigo.Split('\n')) Linea(l, "tabla");
        }
        if (Mision.Solucion.Length > 0) foreach (var l in Mision.Solucion.Split('\n')) Linea(l, "tabla");
        MostrarAyudaComprada(true);
        OnPropertyChanged(nameof(MonedasTexto));
    }

    private void Preguntar()
    {
        var q = _pregunta.Trim();
        if (q.Length == 0) return;
        Respuestas.Clear();
        var terminos = BaseConocimiento.Terminos(q);
        foreach (var a in Mision.Ayuda.Where(a => BaseConocimiento.Terminos(a.Pregunta + " " + a.Respuesta).Overlaps(terminos)).Take(2))
            Respuestas.Add(new AyudaItemVm(a.Pregunta, a.Respuesta, "Ayuda de esta misión") { Abierta = true });
        foreach (var c in NexoCaracteristicas.Todas.Where(c => terminos.Contains(c.Id)))
            Respuestas.Add(new AyudaItemVm(c.Id, c.Descripcion + (Permitidos is null || Permitidos.Contains(c.Id) ? "" : "  (aún bloqueado en esta misión)"), "Lenguaje Nexo") { Abierta = true });
        foreach (var (s, _) in BaseConocimiento.Buscar(q, Mision.Conceptos.Append("nexo"), 4, _main.Misiones))
            Respuestas.Add(new AyudaItemVm(s.Titulo, s.Texto.Length > 900 ? s.Texto[..900] + "…" : s.Texto, s.Fuente) { Abierta = Respuestas.Count == 0 });
        if (Respuestas.Count == 0)
            Respuestas.Add(new AyudaItemVm("Sin resultados", "Prueba con palabras clave: «class», «orm», «db.conectar», «transaccion», «csv», «Ruta.get», «middleware»…") { Abierta = true });
    }

    /// <summary>
    /// Cada ejecución crea su CancellationTokenSource; al terminar se libera (antes se acumulaban). Se pone a null
    /// antes de liberarlo, así «Detener» (_cts?.Cancel(), en el hilo de la interfaz) nunca toca uno ya liberado.
    /// </summary>
    private void LiberarCancelacion()
    {
        var cts = _cts;
        _cts = null;
        cts?.Dispose();
    }

    /// <summary>Al salir: detiene una ejecución en curso y guarda los archivos abiertos.</summary>
    public void Dispose()
    {
        _cts?.Cancel();
        _timerAnalisis?.Stop();
        GuardarTodo(false);
    }

    // ------------------------------------------------------------------

    private void Linea(string texto, string clase)
    {
        if (clase == "error" && _ejecutando) _huboErrorEjecucion = true;
        if (Dispatcher.UIThread.CheckAccess()) Salida.Add(new LogLineaVm(new LineaSalida(texto, clase)));
        else Dispatcher.UIThread.Post(() => Salida.Add(new LogLineaVm(new LineaSalida(texto, clase))));
    }

    private static void Despachar(Action a)
    {
        if (Dispatcher.UIThread.CheckAccess()) a();
        else Dispatcher.UIThread.Post(a);
    }

    private void NotificarEjecucion()
    {
        OnPropertyChanged(nameof(Ejecutando));
        EjecutarCommand.RaiseCanExecuteChanged();
        DetenerCommand.RaiseCanExecuteChanged();
        RestablecerBdCommand.RaiseCanExecuteChanged();
        RestaurarCommand.RaiseCanExecuteChanged();
        EnviarForjaCommand.RaiseCanExecuteChanged();
    }
}
