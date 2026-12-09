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

namespace SQLQuest.ViewModels;

/// <summary>Linea del log de ejecucion, con su color.</summary>
public class LogLineaVm
{
    // Se usa Avalonia.Media.Color completo porque la clase tiene una
    // propiedad de instancia llamada Color y sin el prefijo el compilador
    // resuelve Color.Parse contra ella (error CS0236).
    private static readonly IBrush PincelInfo = new SolidColorBrush(Avalonia.Media.Color.Parse("#94A3B8"));
    private static readonly IBrush PincelExito = new SolidColorBrush(Avalonia.Media.Color.Parse("#34D399"));
    private static readonly IBrush PincelError = new SolidColorBrush(Avalonia.Media.Color.Parse("#F87171"));
    private static readonly IBrush PincelPista = new SolidColorBrush(Avalonia.Media.Color.Parse("#FBBF24"));
    private static readonly IBrush PincelSql = new SolidColorBrush(Avalonia.Media.Color.Parse("#38BDF8"));
    private static readonly IBrush PincelTabla = new SolidColorBrush(Avalonia.Media.Color.Parse("#E2E8F0"));

    public string Texto { get; }
    public IBrush Color { get; }

    public LogLineaVm(LineaSalida linea)
    {
        Texto = linea.Texto;
        Color = linea.Clase switch
        {
            "exito" => PincelExito,
            "error" => PincelError,
            "pista" => PincelPista,
            "sql" => PincelSql,
            "tabla" => PincelTabla,
            _ => PincelInfo
        };
    }
}

/// <summary>Un objetivo de la checklist, marcable.</summary>
public class ObjetivoItem : ViewModelBase
{
    private static readonly IBrush PincelCumplido = new SolidColorBrush(Avalonia.Media.Color.Parse("#34D399"));
    private static readonly IBrush PincelPendiente = new SolidColorBrush(Avalonia.Media.Color.Parse("#B6C2D4"));

    private bool _completado;

    public ObjetivoItem(string descripcion)
    {
        Descripcion = descripcion;
    }

    public string Descripcion { get; }

    public bool Completado
    {
        get => _completado;
        set
        {
            if (SetProperty(ref _completado, value))
            {
                OnPropertyChanged(nameof(Marcador));
                OnPropertyChanged(nameof(Color));
            }
        }
    }

    public string Marcador => _completado ? "✓" : "›";
    public IBrush Color => _completado ? PincelCumplido : PincelPendiente;
}

/// <summary>Una tabla viva de la base de datos, renderizada como ASCII.</summary>
public class TablaVm
{
    public string Nombre { get; }
    public string Titulo { get; }
    public string Contenido { get; }

    public TablaVm(string nombre, int filas, string contenido)
    {
        Nombre = nombre;
        Titulo = $"TABLA {nombre} · {filas} fila(s)";
        Contenido = contenido;
    }
}

/// <summary>Una entrada del explorador de esquemas del modo Empresa.</summary>
public class EsquemaVm
{
    public string Nombre { get; }
    public int Filas { get; }
    public string Columnas { get; }

    public EsquemaVm(string nombre, int filas, string columnas)
    {
        Nombre = nombre;
        Filas = filas;
        Columnas = columnas;
    }

    public string Titulo => $"🗂️ {Nombre} · {Filas} fila(s)";
    public string TituloVacio => $"🗂️ {Nombre}";
}

/// <summary>
/// Pantalla de mision. Dos modos sobre las mismas misiones y la misma base real:
/// - Empresa: el jugador escribe SQL libre en el editor.
/// - Guiado: el jugador completa los huecos de plantillas SQL, paso a paso.
/// En ambos se ejecuta contra una base SQLite real, se ven las tablas cambiar
/// en vivo y los objetivos se marcan solos.
/// </summary>
public class MissionViewModel : ViewModelBase
{
    public const int CostePista = 15;
    public const int CosteSolucion = 40;
    private const int PenalizacionPistaXp = 10;
    private const int PenalizacionSolucionXp = 25;
    private const int CosteHueco = 5;

    private readonly MainWindowViewModel _main;
    private readonly Mission _mision;
    private readonly ModoJuego _modo;
    private MotorSql _motor;

    private string _sqlJugador;
    private int _pistasReveladas;
    private bool _solucionRevelada;
    private int _monedasGastadas;
    private int _ejecuciones;
    private bool _finalizada;

    public ObservableCollection<LogLineaVm> Log { get; } = new();
    public ObservableCollection<ObjetivoItem> Objetivos { get; } = new();
    public ObservableCollection<TablaVm> Tablas { get; } = new();
    public ObservableCollection<EsquemaVm> Esquema { get; } = new();
    public ObservableCollection<PasoVm> Pasos { get; } = new();

    public RelayCommand EjecutarCommand { get; }
    public RelayCommand VerificarCommand { get; }
    public RelayCommand PistaCommand { get; }
    public RelayCommand SolucionCommand { get; }
    public RelayCommand ReiniciarCommand { get; }
    public RelayCommand CargarLoteCommand { get; }
    public RelayCommand BackupCommand { get; }
    public RelayCommand SalirCommand { get; }

    public MissionViewModel(MainWindowViewModel main, int nivel, ModoJuego modo = ModoJuego.Empresa)
    {
        _main = main;
        _mision = main.Misiones.DeNivel(nivel)
            ?? throw new ArgumentException($"No existe la misión {nivel}");
        _modo = modo;
        _sqlJugador = _mision.SqlInicial;

        EjecutarCommand = new RelayCommand(Ejecutar);
        VerificarCommand = new RelayCommand(Verificar);
        PistaCommand = new RelayCommand(ComprarPista);
        SolucionCommand = new RelayCommand(RevelarSolucion);
        ReiniciarCommand = new RelayCommand(ReiniciarMision);
        CargarLoteCommand = new RelayCommand(CargarLote);
        BackupCommand = new RelayCommand(GenerarBackup);
        SalirCommand = new RelayCommand(() =>
        {
            _motor.Dispose();
            _main.MostrarInicio();
        });

        foreach (var objetivo in _mision.Objetivos)
        {
            Objetivos.Add(new ObjetivoItem(objetivo.Descripcion));
        }

        if (EsGuiado)
        {
            ConstruirPasos();
        }

        // Base de datos nueva para esta misión + datos iniciales ocultos.
        _motor = CrearMotor();
        RefrescarTablas();
        RefrescarEsquema();

        if (EsGuiado)
        {
            LogLinea("MODO GUIADO: SQL real paso a paso. Completa los huecos de cada paso y pulsa EJECUTAR PASO.", "info");
            LogLinea($"Misión {_mision.Id} — {_mision.Titulo}: {Pasos.Count} paso(s), {_mision.Objetivos.Count} objetivo(s). Se marcan solos al ejecutar.", "info");
        }
        else
        {
            LogLinea("MODO EMPRESA: consola IDE de la base de datos de Bancomax (SQLite real).", "info");
            LogLinea($"Misión {_mision.Id} — {_mision.Titulo}. Escribe tu SQL y pulsa EJECUTAR SQL; usa VERIFICAR MISIÓN para ver qué objetivos faltan.", "info");
            LogLinea($"Objetivos de la misión: {_mision.Objetivos.Count}. Se marcan solos cuando los cumplas.", "info");
        }
        LogLinea(_motor.RutaArchivo is null
            ? $"Base de datos lista (en memoria) con {_motor.NombresTablas().Count} tabla(s)."
            : $"BASE DE DATOS CREADA: {_motor.RutaArchivo} ({_motor.NombresTablas().Count} tabla(s) iniciales). Es un archivo SQLite real: puedes abrirlo con sqlite3.", "exito");
    }

    private MotorSql CrearMotor()
    {
        var motor = new MotorSql(RutaBaseDatos());
        try
        {
            motor.EjecutarSetup(_mision.SetupSql);
        }
        catch (Exception ex)
        {
            LogLinea("ERROR interno al preparar el escenario de la misión: " + ex.Message, "error");
        }
        return motor;
    }

    /// <summary>Archivo .db real de esta mision, en la carpeta de datos del juego.</summary>
    private string RutaBaseDatos()
    {
        var carpeta = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest", "bases");
        return Path.Combine(carpeta, $"bancomax_mision{_mision.Id}_{ModoTexto}.db");
    }

    // ---- Propiedades para la vista ----
    public bool EsGuiado => _modo == ModoJuego.Guiado;
    public bool EsEmpresa => _modo != ModoJuego.Guiado;
    public int Nivel => _mision.Id;
    public bool EsJefe => _mision.EsJefeFinal;
    public string TituloMision => $"{(_mision.EsJefeFinal ? "JEFE FINAL" : $"Misión {_mision.Id}")}: {_mision.Titulo}";
    public string Historia => _mision.Historia;
    public string Briefing => _mision.Briefing;
    public string EtiquetaXp => $"+{_mision.XpRecompensa} XP · +{_mision.MonedasRecompensa} monedas";
    public string ModoTexto => _modo == ModoJuego.Guiado ? "guiado" : "empresa";

    public string SqlJugador
    {
        get => _sqlJugador;
        set => SetProperty(ref _sqlJugador, value);
    }

    public bool Finalizada
    {
        get => _finalizada;
        private set => SetProperty(ref _finalizada, value);
    }

    public string MonedasTexto => $"Monedas: {_main.Perfil.Monedas} · Pistas: {_pistasReveladas}/{_mision.Pistas.Count}";

    public string TextoPista => _pistasReveladas >= _mision.Pistas.Count
        ? "No quedan pistas"
        : $"Pista ({CostePista} monedas)";

    public string TextoSolucion => _solucionRevelada
        ? "Solución ya revelada"
        : $"Ver solución ({CosteSolucion} monedas)";

    // ---- Acciones ----
    private void Ejecutar()
    {
        if (_finalizada) return;

        if (string.IsNullOrWhiteSpace(_sqlJugador))
        {
            LogLinea("El editor está vacío: escribe tu SQL primero.", "pista");
            return;
        }

        _ejecuciones++;
        LogLinea($"— Ejecución #{_ejecuciones} —", "sql");

        List<LineaSalida> lineas;
        List<ResultadoConsulta> consultas;
        try
        {
            lineas = _motor.EjecutarJugador(_sqlJugador, out consultas);
        }
        catch (Exception ex)
        {
            LogLinea("Error inesperado: " + ex.Message, "error");
            return;
        }

        LogVarias(lineas);
        RefrescarTablas();
        RefrescarEsquema();

        var nuevos = EvaluarObjetivos(consultas);
        ResumenProgreso(nuevos, consultas.Count > 0);
        IntentarFinalizar();
    }

    /// <summary>
    /// Evalua los objetivos pendientes. "consulta": basta con que ALGUNA de las
    /// consultas ejecutadas coincida. "verificacion": se lanza el SQL oculto de
    /// comprobacion contra la base. Devuelve cuantos objetivos se cumplieron ahora.
    /// </summary>
    private int EvaluarObjetivos(List<ResultadoConsulta> consultas)
    {
        var nuevos = 0;
        for (var i = 0; i < _mision.Objetivos.Count; i++)
        {
            var objetivo = _mision.Objetivos[i];
            var item = Objetivos[i];
            if (item.Completado) continue;

            var cumple = objetivo.EsConsulta
                ? consultas.Any(c => MotorSql.Coincide(c, objetivo.FilasEsperadas, objetivo.OrdenExacto))
                : MotorSql.Coincide(_motor.Consultar(objetivo.CheckSql), objetivo.FilasEsperadas, objetivo.OrdenExacto);

            if (cumple)
            {
                item.Completado = true;
                nuevos++;
                Log.Insert(0, new LogLineaVm(
                    new LineaSalida($"OBJETIVO CUMPLIDO: {objetivo.Descripcion.Replace("\n", " ")}", "exito")));
            }
        }
        return nuevos;
    }

    /// <summary>Feedback tras ejecutar: progreso y, si nada coincidio, una orientacion.</summary>
    private void ResumenProgreso(int nuevos, bool hubieronConsultas)
    {
        var hechos = Objetivos.Count(o => o.Completado);
        var total = Objetivos.Count;

        if (nuevos == 0 && hechos < total)
        {
            LogLinea(hubieronConsultas
                ? "Tu consulta se ejecutó, pero su resultado no coincide con ningún objetivo pendiente. Compara columnas, filtros y orden con el enunciado."
                : "Ejecutado, pero esto aún no cumple ningún objetivo nuevo. Revisa el enunciado (TU TAREA).", "info");
        }
        LogLinea($"Progreso: {hechos} de {total} objetivos cumplidos.", hechos == total ? "exito" : "info");
    }

    /// <summary>Boton VERIFICAR MISION: comprueba el estado actual de la base y lista que falta.</summary>
    private void Verificar()
    {
        if (_finalizada) return;

        EvaluarObjetivos(new List<ResultadoConsulta>());

        var informe = new List<LineaSalida> { new LineaSalida("— Verificación de la misión —", "sql") };
        for (var i = 0; i < _mision.Objetivos.Count; i++)
        {
            var objetivo = _mision.Objetivos[i];
            var descripcion = objetivo.Descripcion.Replace("\n", " ");
            if (Objetivos[i].Completado)
            {
                informe.Add(new LineaSalida("✓ " + descripcion, "exito"));
            }
            else if (objetivo.EsConsulta)
            {
                informe.Add(new LineaSalida("✗ " + descripcion + "  (se cumple al EJECUTAR un SELECT cuyo resultado sea ese)", "pista"));
            }
            else
            {
                informe.Add(new LineaSalida("✗ " + descripcion + "  (la base de datos aún no lo cumple)", "pista"));
            }
        }
        LogVarias(informe);
        IntentarFinalizar();
    }

    /// <summary>
    /// Termina la mision cuando se cumplen todos los objetivos (y, en modo guiado,
    /// todos los pasos) y no queda ninguna transaccion abierta.
    /// </summary>
    private void IntentarFinalizar()
    {
        if (_finalizada) return;
        if (!Objetivos.All(o => o.Completado)) return;
        if (EsGuiado && Pasos.Any(p => !p.Completado)) return;

        if (_motor.TransaccionAbierta)
        {
            LogLinea("Casi: los objetivos se cumplen, pero la transacción sigue ABIERTA. Falta COMMIT (o ROLLBACK) para cerrarla de verdad.", "pista");
            return;
        }

        FinalizarMision();
    }

    // ------------------------------------------------------------------
    //  Modo guiado: plantillas SQL con huecos, paso a paso
    // ------------------------------------------------------------------

    private void ConstruirPasos()
    {
        for (var i = 0; i < _mision.Guiado.Count; i++)
        {
            var paso = new PasoVm(i + 1, _mision.Guiado[i], EjecutarPaso, RevelarHueco);
            paso.Habilitado = i == 0;
            Pasos.Add(paso);
        }
    }

    private void EjecutarPaso(PasoVm paso)
    {
        if (_finalizada || !paso.Habilitado || paso.Completado) return;

        var incorrectos = paso.HuecosIncorrectos();
        if (incorrectos.Count > 0)
        {
            foreach (var hueco in incorrectos)
            {
                hueco.MarcarSiIncorrecto();
            }
            LogLinea($"PASO {paso.Numero}: {incorrectos.Count} hueco(s) vacío(s) o incorrecto(s) (borde rojo). Lee la explicación del paso; si te atascas, usa 💡 (5 monedas).", "error");
            return;
        }

        _ejecuciones++;
        var sql = paso.SqlCompleto();

        List<LineaSalida> lineas;
        List<ResultadoConsulta> consultas;
        try
        {
            lineas = _motor.EjecutarJugador(sql, out consultas);
        }
        catch (Exception ex)
        {
            LogLinea("Error inesperado: " + ex.Message, "error");
            return;
        }

        var salida = new List<LineaSalida> { new LineaSalida($"— Paso {paso.Numero}: {paso.Titulo} —", "sql") };
        foreach (var linea in sql.Split('\n'))
        {
            salida.Add(new LineaSalida("  " + linea, "sql"));
        }
        salida.AddRange(lineas);
        LogVarias(salida);

        if (lineas.Any(l => l.Clase == "error"))
        {
            LogLinea($"El paso {paso.Numero} produjo un error SQL: no se da por completado. Revisa los huecos y vuelve a intentarlo.", "error");
            return;
        }

        paso.Completado = true;
        var indice = Pasos.IndexOf(paso);
        if (indice >= 0 && indice + 1 < Pasos.Count)
        {
            Pasos[indice + 1].Habilitado = true;
        }

        RefrescarTablas();
        RefrescarEsquema();

        var nuevos = EvaluarObjetivos(consultas);
        ResumenProgreso(nuevos, consultas.Count > 0);
        IntentarFinalizar();

        if (!_finalizada && Pasos.All(p => p.Completado) && !Objetivos.All(o => o.Completado))
        {
            LogLinea("Completaste todos los pasos, pero algún objetivo no se cumple. Pulsa ♻ Restaurar base y repite los pasos.", "pista");
        }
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
        _monedasGastadas += CosteHueco;
        _main.Perfil.Guardar();

        hueco.Respuesta = hueco.Respuestas[0];
        LogLinea($"HUECO REVELADO en el paso {paso.Numero}: {hueco.Respuestas[0]}  (-{CosteHueco} monedas)", "pista");
        OnPropertyChanged(nameof(MonedasTexto));
    }

    private void ComprarPista()
    {
        if (_finalizada) return;
        if (_pistasReveladas >= _mision.Pistas.Count)
        {
            LogLinea("No quedan más pistas para esta misión.", "info");
            return;
        }
        if (_main.Perfil.Monedas < CostePista)
        {
            LogLinea($"No tienes monedas suficientes (necesitas {CostePista} y tienes {_main.Perfil.Monedas}).", "error");
            return;
        }

        _main.Perfil.Monedas -= CostePista;
        _monedasGastadas += CostePista;
        _main.Perfil.Guardar();

        var pista = _mision.Pistas[_pistasReveladas];
        _pistasReveladas++;
        LogLinea("PISTA: " + pista, "pista");

        OnPropertyChanged(nameof(TextoPista));
        OnPropertyChanged(nameof(MonedasTexto));
    }

    private void RevelarSolucion()
    {
        if (_finalizada) return;
        if (_solucionRevelada)
        {
            LogLinea("La solución ya está revelada (mira arriba en el log).", "info");
            return;
        }
        if (_main.Perfil.Monedas < CosteSolucion)
        {
            LogLinea($"No tienes monedas suficientes (necesitas {CosteSolucion} y tienes {_main.Perfil.Monedas}).", "error");
            return;
        }

        _main.Perfil.Monedas -= CosteSolucion;
        _monedasGastadas += CosteSolucion;
        _solucionRevelada = true;
        _main.Perfil.Guardar();

        LogLinea("SOLUCIÓN (puedes estudiarla y escribirla tú):", "pista");
        foreach (var linea in _mision.Solucion.Split('\n'))
        {
            LogLinea(linea, "sql");
        }

        OnPropertyChanged(nameof(TextoSolucion));
        OnPropertyChanged(nameof(MonedasTexto));
    }

    private void ReiniciarMision()
    {
        if (_finalizada) return;

        _motor.Dispose();
        _motor = CrearMotor();
        Log.Clear();
        RefrescarTablas();
        RefrescarEsquema();

        foreach (var item in Objetivos)
        {
            item.Completado = false;
        }
        for (var i = 0; i < Pasos.Count; i++)
        {
            Pasos[i].Reiniciar(i == 0);
        }

        LogLinea(_motor.RutaArchivo is null
            ? "Base de datos REINICIADA: el escenario vuelve a su estado inicial."
            : $"Base de datos REINICIADA (archivo nuevo): {_motor.RutaArchivo}", "info");
        LogLinea("Las pistas que compraste siguen visibles en tu memoria (y gastadas).", "info");
        for (var i = 0; i < _pistasReveladas; i++)
        {
            LogLinea("PISTA: " + _mision.Pistas[i], "pista");
        }
    }

    private void FinalizarMision()
    {
        Finalizada = true;

        var xp = Math.Max(
            (int)(_mision.XpRecompensa * 0.4),
            _mision.XpRecompensa
                - PenalizacionPistaXp * _pistasReveladas
                - (_solucionRevelada ? PenalizacionSolucionXp : 0));

        var primeraVez = !_main.Perfil.NivelesCompletados.Contains(_mision.Id);
        var monedas = primeraVez ? _mision.MonedasRecompensa : 10;

        var rangoAnterior = RankCalculator.NombreRango(_main.Perfil.XpTotal);

        _main.Perfil.XpTotal += xp;
        _main.Perfil.Monedas += monedas;
        _main.Perfil.ObjetivosCompletados += _mision.Objetivos.Count;
        _main.Perfil.EjecucionesRealizadas += _ejecuciones;
        if (primeraVez)
        {
            _main.Perfil.NivelesCompletados.Add(_mision.Id);
        }
        if (_main.Perfil.NivelDesbloqueado < Math.Min(_mision.Id + 1, 8))
        {
            _main.Perfil.NivelDesbloqueado = Math.Min(_mision.Id + 1, 8);
        }
        _main.Perfil.Guardar();

        var rangoNuevo = RankCalculator.NombreRango(_main.Perfil.XpTotal);
        Log.Insert(0, new LogLineaVm(new LineaSalida(
            $"MISIÓN CUMPLIDA — las {_mision.Objetivos.Count} verificaciones del banco pasan. +{xp} XP, +{monedas} monedas.",
            "exito")));

        var sesion = new GameSession
        {
            Nivel = _mision.Id,
            TituloNivel = _mision.Titulo,
            Modo = ModoTexto,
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

        _motor.Dispose();
        _main.MostrarResultado(sesion);
    }

    private void RefrescarTablas()
    {
        Tablas.Clear();
        try
        {
            foreach (var tabla in _motor.NombresTablas())
            {
                var conteo = _motor.Consultar($"SELECT COUNT(*) FROM \"{tabla}\"");
                var filas = conteo is not null && conteo.Filas.Count == 1
                    ? (int.TryParse(conteo.Filas[0][0], out var n) ? n : 0)
                    : 0;
                Tablas.Add(new TablaVm(tabla, filas, _motor.ContenidoTabla(tabla)));
            }
        }
        catch (Exception ex)
        {
            LogLinea("Error al refrescar las tablas: " + ex.Message, "error");
        }
        if (Tablas.Count == 0)
        {
            Tablas.Add(new TablaVm("(sin tablas)", 0, "La base de datos está vacía: crea tu primera tabla con CREATE TABLE."));
        }
        OnPropertyChanged(nameof(Tablas));
    }

    private void LogLinea(string texto, string clase)
    {
        Log.Insert(0, new LogLineaVm(new LineaSalida(texto, clase)));
    }

    /// <summary>El log muestra lo ultimo arriba: se inserta en orden inverso para leerlo de arriba abajo.</summary>
    private void LogVarias(List<LineaSalida> lineas)
    {
        for (var i = lineas.Count - 1; i >= 0; i--)
        {
            Log.Insert(0, new LogLineaVm(lineas[i]));
        }
    }

    // ------------------------------------------------------------------
    //  Herramientas de operador del modo Empresa (IDE de base de datos)
    // ------------------------------------------------------------------

    /// <summary>Explorador de esquemas: tablas, columnas y conteo de filas.</summary>
    private void RefrescarEsquema()
    {
        Esquema.Clear();
        try
        {
            foreach (var tabla in _motor.NombresTablas())
            {
                var info = _motor.Consultar($"PRAGMA table_info('{tabla.Replace("'", "''")}')");
                var columnas = info is null
                    ? "(?)"
                    : string.Join(" · ", info.Filas.Select(f => f.Length > 1 ? f[1] : "?"));

                var conteo = _motor.Consultar($"SELECT COUNT(*) FROM \"{tabla.Replace("\"", "\"\"")}\"");
                var filas = conteo is not null && conteo.Filas.Count == 1 &&
                            int.TryParse(conteo.Filas[0][0], out var n) ? n : 0;

                Esquema.Add(new EsquemaVm(tabla, filas, columnas));
            }
        }
        catch (Exception ex)
        {
            LogLinea("Error al leer el esquema: " + ex.Message, "error");
        }
        if (Esquema.Count == 0)
        {
            Esquema.Add(new EsquemaVm("(sin esquema)", 0, "La base no tiene tablas aún: crea la primera con CREATE TABLE."));
        }
        OnPropertyChanged(nameof(Esquema));
    }

    /// <summary>Carga masiva del turno: ejecuta el script CSV de la central (zona de staging).</summary>
    private void CargarLote()
    {
        if (_finalizada) return;
        if (string.IsNullOrWhiteSpace(_mision.CargaSql))
        {
            LogLinea("La central no envió ningún lote CSV para esta misión.", "info");
            return;
        }

        LogLinea("CARGA MASIVA: ejecutando el lote CSV del turno (zona de staging)...", "sql");
        try
        {
            _motor.EjecutarSetup(_mision.CargaSql);
            LogLinea("Carga completada: lote disponible en la tabla staging_lotes. Revísala con SELECT * FROM staging_lotes;", "exito");
        }
        catch (Exception ex)
        {
            LogLinea("ERROR en la carga masiva: " + ex.Message, "error");
            return;
        }

        RefrescarTablas();
        RefrescarEsquema();
        EvaluarObjetivos(new List<ResultadoConsulta>());
        IntentarFinalizar();
    }

    /// <summary>
    /// Genera un backup .sql del esquema y los datos (CREATE + INSERT) y lo
    /// guarda junto al ejecutable, como haría un DBA antes de una migración.
    /// </summary>
    private void GenerarBackup()
    {
        if (_finalizada) return;

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("-- BACKUP Bancomax generado por SQLQuest (modo empresa)");
            sb.AppendLine("-- Fecha: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("-- Incluye esquema (CREATE TABLE) y datos (INSERT) de todas las tablas.");
            sb.AppendLine();

            var tablas = _motor.NombresTablas();
            if (tablas.Count == 0)
            {
                LogLinea("Backup vacío: la base de datos no tiene tablas todavía. Crea el esquema primero.", "pista");
                return;
            }

            var totalFilas = 0;
            foreach (var tabla in tablas)
            {
                var seg = tabla.Replace("'", "''");
                var creacion = _motor.Consultar(
                    $"SELECT sql FROM sqlite_master WHERE type='table' AND name='{seg}'");
                if (creacion is not null && creacion.Filas.Count == 1)
                {
                    sb.AppendLine(creacion.Filas[0][0] + ";");
                }

                var datos = _motor.Consultar($"SELECT * FROM \"{tabla.Replace("\"", "\"\"")}\"");
                if (datos is null) continue;
                foreach (var fila in datos.Filas)
                {
                    var valores = string.Join(", ", fila.Select(ValorSql));
                    sb.AppendLine($"INSERT INTO \"{tabla}\" VALUES ({valores});");
                }
                sb.AppendLine();
                totalFilas += datos.Filas.Count;
            }

            var archivo = $"backup_bancomax_{DateTime.Now:yyyyMMdd_HHmmss}.sql";
            var carpetaBackups = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest", "backups");
            Directory.CreateDirectory(carpetaBackups);
            var rutaBackup = Path.Combine(carpetaBackups, archivo);
            File.WriteAllText(rutaBackup, sb.ToString());

            LogLinea($"BACKUP generado: {rutaBackup} ({tablas.Count} tabla(s), {totalFilas} fila(s)).", "exito");
            LogLinea("Sirve para restaurar la base con: sqlite3 nueva.db < archivo.sql", "info");
            Log.Insert(0, new LogLineaVm(new LineaSalida("-- Extracto del backup:", "sql")));
            foreach (var linea in sb.ToString().Split('\n').Skip(4).Take(8))
            {
                if (linea.Length > 0)
                {
                    Log.Insert(0, new LogLineaVm(new LineaSalida(linea.TrimEnd(), "sql")));
                }
            }
        }
        catch (Exception ex)
        {
            LogLinea("ERROR generando el backup: " + ex.Message, "error");
        }
    }

    /// <summary>Convierte una celda de resultado en un literal SQL seguro.</summary>
    private static string ValorSql(string celda)
    {
        if (celda == "NULL") return "NULL";
        if (double.TryParse(celda, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            return celda;
        }
        return "'" + celda.Replace("'", "''") + "'";
    }
}

/// <summary>Un trozo de una linea de plantilla: texto fijo o un hueco que el jugador escribe.</summary>
public class HuecoVm : ViewModelBase
{
    private static readonly IBrush PincelNeutro = new SolidColorBrush(Avalonia.Media.Color.Parse("#475569"));
    private static readonly IBrush PincelCorrecto = new SolidColorBrush(Avalonia.Media.Color.Parse("#34D399"));
    private static readonly IBrush PincelError = new SolidColorBrush(Avalonia.Media.Color.Parse("#F87171"));

    private string _respuesta = string.Empty;
    private bool _marcarError;

    /// <summary>Trozo de texto fijo (no editable).</summary>
    public HuecoVm(string texto)
    {
        Texto = texto;
        EsHueco = false;
        Respuestas = new List<string>();
        Ancho = 0;
        Marca = string.Empty;
    }

    /// <summary>Hueco editable con una o varias respuestas validas.</summary>
    public HuecoVm(List<string> respuestas)
    {
        Texto = string.Empty;
        EsHueco = true;
        Respuestas = respuestas;
        var maximo = respuestas.Max(r => r.Length);
        Ancho = Math.Max(64, maximo * 9 + 26);
        Marca = new string('·', Math.Min(maximo, 12));
    }

    public string Texto { get; }

    /// <summary>Texto para mostrar sin espacios en los bordes (se dibujan como margen: Avalonia no mide bien los espacios finales).</summary>
    public string TextoVisible => Texto.Trim(' ');

    /// <summary>Margen izquierdo/derecho equivalente a los espacios del borde del texto (fuente monoespaciada).</summary>
    public Avalonia.Thickness Margen
    {
        get
        {
            const double AnchoCaracter = 8.4;
            var sinInicio = Texto.TrimStart(' ');
            var izquierda = Texto.Length - sinInicio.Length;
            var derecha = sinInicio.Length - sinInicio.TrimEnd(' ').Length;
            return new Avalonia.Thickness(izquierda * AnchoCaracter, 0, derecha * AnchoCaracter, 0);
        }
    }

    public bool EsHueco { get; }
    public bool EsTexto => !EsHueco;
    public List<string> Respuestas { get; }
    public double Ancho { get; }
    public string Marca { get; }

    public string Respuesta
    {
        get => _respuesta;
        set
        {
            if (SetProperty(ref _respuesta, value ?? string.Empty))
            {
                _marcarError = false;
                OnPropertyChanged(nameof(Borde));
            }
        }
    }

    /// <summary>La respuesta valida que coincide con lo escrito (o null).</summary>
    public string? Canonico => EsHueco
        ? Respuestas.FirstOrDefault(r => Normalizar(r) == Normalizar(_respuesta))
        : null;

    public bool Correcto => EsHueco && !string.IsNullOrWhiteSpace(_respuesta) && Canonico is not null;

    /// <summary>Verde si esta bien, rojo si se intento ejecutar con el hueco mal, gris si no.</summary>
    public IBrush Borde => !EsHueco ? PincelNeutro : Correcto ? PincelCorrecto : _marcarError ? PincelError : PincelNeutro;

    public void MarcarSiIncorrecto()
    {
        if (EsHueco && !Correcto)
        {
            _marcarError = true;
            OnPropertyChanged(nameof(Borde));
        }
    }

    public void Limpiar()
    {
        _marcarError = false;
        Respuesta = string.Empty;
        OnPropertyChanged(nameof(Borde));
    }

    /// <summary>
    /// Compara sin distinguir mayusculas, ignorando espacios repetidos y los
    /// espacios alrededor de signos como ( ) , = &lt; &gt; + - * / y un ';' final.
    /// </summary>
    public static string Normalizar(string? texto)
    {
        var t = (texto ?? string.Empty).Trim().TrimEnd(';').Trim().ToLowerInvariant();
        t = Regex.Replace(t, @"\s+", " ");
        t = Regex.Replace(t, @"\s*([(),=<>+\-*/])\s*", "$1");
        return t;
    }
}

/// <summary>Una linea de la plantilla: una fila de trozos (texto y huecos).</summary>
public class LineaPlantillaVm
{
    public List<HuecoVm> Segmentos { get; } = new();
}

/// <summary>Un paso del modo guiado: explicacion + plantilla SQL con huecos + boton de ejecutar.</summary>
public class PasoVm : ViewModelBase
{
    private static readonly Regex PatronHueco = new Regex(@"\[\[(.+?)\]\]");

    private bool _habilitado;
    private bool _completado;

    public PasoVm(int numero, PasoGuiado origen, Action<PasoVm> ejecutar, Action<PasoVm> revelar)
    {
        Numero = numero;
        Titulo = origen.Titulo;
        Explicacion = origen.Explicacion;
        Lineas = ParsearPlantilla(origen.Plantilla);
        Huecos = Lineas.SelectMany(l => l.Segmentos).Where(sg => sg.EsHueco).ToList();
        EjecutarCommand = new RelayCommand(() => ejecutar(this));
        RevelarCommand = new RelayCommand(() => revelar(this));
    }

    public int Numero { get; }
    public string Titulo { get; }
    public string Explicacion { get; }
    public List<LineaPlantillaVm> Lineas { get; }
    public List<HuecoVm> Huecos { get; }
    public RelayCommand EjecutarCommand { get; }
    public RelayCommand RevelarCommand { get; }

    public bool Habilitado
    {
        get => _habilitado;
        set
        {
            if (SetProperty(ref _habilitado, value))
            {
                NotificarEstado();
            }
        }
    }

    public bool Completado
    {
        get => _completado;
        set
        {
            if (SetProperty(ref _completado, value))
            {
                NotificarEstado();
            }
        }
    }

    public bool PuedeEjecutar => _habilitado && !_completado;
    public string Marcador => _completado ? "✓" : _habilitado ? "▶" : "🔒";
    public string Cabecera => $"{Marcador}  PASO {Numero} · {Titulo}";
    public double Opacidad => _habilitado || _completado ? 1.0 : 0.5;
    public string TextoBoton => _completado ? "Paso completado" : "▶ Ejecutar paso";

    private void NotificarEstado()
    {
        OnPropertyChanged(nameof(PuedeEjecutar));
        OnPropertyChanged(nameof(Marcador));
        OnPropertyChanged(nameof(Cabecera));
        OnPropertyChanged(nameof(Opacidad));
        OnPropertyChanged(nameof(TextoBoton));
    }

    public List<HuecoVm> HuecosIncorrectos() => Huecos.Where(h => !h.Correcto).ToList();

    public HuecoVm? PrimerHuecoIncorrecto() => Huecos.FirstOrDefault(h => !h.Correcto);

    /// <summary>El SQL final: texto fijo + la respuesta valida de cada hueco.</summary>
    public string SqlCompleto() =>
        string.Join("\n", Lineas.Select(l =>
            string.Concat(l.Segmentos.Select(sg => sg.EsHueco ? (sg.Canonico ?? sg.Respuesta) : sg.Texto))));

    public void Reiniciar(bool primero)
    {
        foreach (var hueco in Huecos)
        {
            hueco.Limpiar();
        }
        Completado = false;
        Habilitado = primero;
    }

    private static List<LineaPlantillaVm> ParsearPlantilla(string plantilla)
    {
        var lineas = new List<LineaPlantillaVm>();
        foreach (var cruda in plantilla.Replace("\r", string.Empty).Split('\n'))
        {
            var linea = new LineaPlantillaVm();
            var pos = 0;
            foreach (Match m in PatronHueco.Matches(cruda))
            {
                if (m.Index > pos)
                {
                    linea.Segmentos.Add(new HuecoVm(cruda.Substring(pos, m.Index - pos)));
                }
                linea.Segmentos.Add(new HuecoVm(m.Groups[1].Value.Split('|').ToList()));
                pos = m.Index + m.Length;
            }
            if (pos < cruda.Length)
            {
                linea.Segmentos.Add(new HuecoVm(cruda.Substring(pos)));
            }
            if (linea.Segmentos.Count == 0)
            {
                linea.Segmentos.Add(new HuecoVm(" "));
            }
            lineas.Add(linea);
        }
        return lineas;
    }
}
