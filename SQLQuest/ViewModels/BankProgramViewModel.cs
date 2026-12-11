// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SQLQuest.Models;
using SQLQuest.Services;
using SQLQuest.Services.Oficina;

namespace SQLQuest.ViewModels;

/// <summary>
/// IDE de bloques del modo Banco. El jugador arrastra fragmentos SQL atómicos
/// hasta el editor, escribe identificadores/columnas/valores y ve una vista
/// previa del esquema antes de ejecutar las sentencias contra el motor real.
/// </summary>
public sealed class BankProgramViewModel : ViewModelBase, IDisposable
{
    private readonly MainWindowViewModel _main;
    private readonly List<Mission> _missions;
    private Mission _mission = null!;
    private IMotorSql? _motor;
    private List<string> _statements = new();
    private int _workerStep;
    private bool _running;
    private bool _failed;
    private bool _cerrado;
    /// <summary>Último esquema leído del motor (el que se muestra mientras sus lecturas están en pausa).</summary>
    private SchemaGraph? _esquemaReal;
    private bool _completed;
    private bool _engineReady;
    private string _sqlDraft = string.Empty;
    private string _status = "Espera el encargo del supervisor.";
    private string _worker = "🧑‍💻";
    private string _workerAction = "Esperando instrucciones";
    private string _currentStation = "Recepción de operaciones";
    private double _workerOpacity = 1.0;
    private string _schemaPreview = "El esquema aparecerá aquí antes de ejecutar.";
    private string _schemaPolicy = string.Empty;
    private readonly List<ResultadoConsulta> _consultas = new();

    public ObservableCollection<SqlPaletteBlockViewModel> Palette { get; } = new();
    public ObservableCollection<SchemaTablePreviewViewModel> SchemaTables { get; } = new();

    private SchemaGraph? _grafo;
    /// <summary>Diagrama 2D: tablas reales del motor + tablas planificadas en el editor.</summary>
    public SchemaGraph? Grafo { get => _grafo; private set => SetProperty(ref _grafo, value); }

    private Controls.Editor.IAsistenteCodigo? _asistente;
    public Controls.Editor.IAsistenteCodigo AsistenteEditor => _asistente ??= new Services.Lenguajes.AsistenteSql(() => Grafo, Dialectos.Sqlite);

    private SqlPaletteBlockViewModel? _bloqueDoc;
    public bool HayDocBloque => _bloqueDoc is not null;
    public string DocTitulo => _bloqueDoc?.Doc?.Titulo ?? _bloqueDoc?.Label ?? "";
    public string DocSintaxis => _bloqueDoc?.Doc?.Sintaxis ?? _bloqueDoc?.Token.Trim() ?? "";
    public string DocExplicacion => _bloqueDoc?.Doc?.Explicacion ?? _bloqueDoc?.Hint ?? "";
    public string DocEjemplo => _bloqueDoc?.Doc?.Ejemplo ?? $"-- Inserta «{_bloqueDoc?.Token.Trim()}» y completa tú los nombres y valores.";
    public string DocCuidado => _bloqueDoc?.Doc is { } d ? "⚠ " + d.Cuidado : "";
    /// <summary>Fragmento que inserta el botón «Insertar en el editor» de la guía del bloque.</summary>
    public string DocToken => _bloqueDoc?.Token ?? "";
    /// <summary>Para qué sirve el bloque, en una frase (la pista corta de la bandeja).</summary>
    public string DocPista => _bloqueDoc?.Hint ?? "";

    /// <summary>Muestra la documentación de un bloque de la bandeja en el inspector.</summary>
    public void MostrarDocumentacion(SqlPaletteBlockViewModel? bloque)
    {
        if (ReferenceEquals(_bloqueDoc, bloque)) return;
        _bloqueDoc = bloque;
        OnPropertyChanged(nameof(HayDocBloque));
        OnPropertyChanged(nameof(DocTitulo));
        OnPropertyChanged(nameof(DocSintaxis));
        OnPropertyChanged(nameof(DocExplicacion));
        OnPropertyChanged(nameof(DocEjemplo));
        OnPropertyChanged(nameof(DocCuidado));
        OnPropertyChanged(nameof(DocToken));
        OnPropertyChanged(nameof(DocPista));
    }
    public ObservableCollection<string> SchemaRelations { get; } = new();
    public ObservableCollection<string> Trace { get; } = new();
    public ObservableCollection<string> Output { get; } = new();
    public string SchemaStateText => SchemaTables.Count == 0
        ? "Sin tablas detectadas · empieza con CREATE TABLE"
        : $"{SchemaTables.Count} tabla(s) en el diagrama · {SchemaTables.Count(t => t.IsPlanned)} en construcción";
    public string SchemaRelationsText => SchemaRelations.Count == 0
        ? "Las relaciones aparecerán cuando definas FOREIGN KEY / REFERENCES."
        : "RELACIONES ENTRE TABLAS";

    public RelayCommand InsertTokenCommand { get; }
    public RelayCommand RunCommand { get; }
    /// <summary>Abre la consola en una ventana aparte donde se puede seleccionar todo y copiar.</summary>
    public RelayCommand CopiarTerminalCommand { get; }
    public RelayCommand StepCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand NextCommand { get; }
    public RelayCommand ChallengesCommand { get; }
    public RelayCommand BackCommand { get; }
    public RelayCommand GuiaCommand { get; }

    /// <summary>
    /// Pestaña desde la que se abrió: Campaña (las principales del Banco, XP de campaña) o Retos (los contratos
    /// aleatorios, que también dan XP de campaña). «Siguiente» solo recorre las misiones de esa pestaña.
    /// </summary>
    private readonly ContextoJuego _contexto;

    public BankProgramViewModel(MainWindowViewModel main, int? nivel = null, ContextoJuego? contexto = null)
    {
        _main = main;
        var pedida = nivel.HasValue ? main.Misiones.DeNivel(nivel.Value, ModoJuego.Banco) : null;
        _contexto = contexto ?? (pedida is { Aleatoria: true } ? ContextoJuego.Desafio : ContextoJuego.Campana);
        _missions = _contexto == ContextoJuego.Desafio
            ? main.Misiones.BancoContratos().OrderBy(_ => Random.Shared.Next()).ToList()
            : main.Misiones.BancoPrincipales();

        InsertTokenCommand = new RelayCommand(p => AppendToken(p as string), p => PuedeEditar);
        CopiarTerminalCommand = new RelayCommand(() =>
            Dialogos.Copiar("la terminal", Dialogos.Unir(Output)));
        RunCommand = new RelayCommand(async () => await RunAll(), () => !_running && !_failed && !_completed && _engineReady && StatementCount > 0);
        StepCommand = new RelayCommand(async () => await RunOne(), () => !_running && !_failed && !_completed && _engineReady && StatementCount > 0);
        ResetCommand = new RelayCommand(Reset, () => !_running);
        ClearCommand = new RelayCommand(() => SqlDraft = string.Empty, () => PuedeEditar);
        NextCommand = new RelayCommand(Next, () => CanNext);
        ChallengesCommand = new RelayCommand(SalirAlMenu);
        BackCommand = new RelayCommand(SalirAlMenu);
        GuiaCommand = new RelayCommand(_main.MostrarGuia);

        var selected = (nivel.HasValue ? _missions.FirstOrDefault(m => m.Id == nivel.Value) : null)
                       ?? _missions.FirstOrDefault(m => !_main.Perfil.NivelesCompletados.Contains(m.Id))
                       ?? _missions.FirstOrDefault();

        if (selected is null)
            throw new InvalidOperationException("No hay misiones cargadas para el modo Banco.");

        LoadMission(selected);
    }

    public int StageNumber => _main.Misiones.PosicionBanco(_mission).Numero;
    public int StageTotal => _main.Misiones.PosicionBanco(_mission).Total;
    public string StageCounter => _mission.Aleatoria
        ? $"CONTRATO EXTRA {StageNumber:00}/{StageTotal:00}"
        : $"MISIÓN PRINCIPAL {StageNumber:00}/{StageTotal:00}";
    public string StageTitle => _mission.Titulo;
    public string TrackName => BankCurriculum.TrackFor(_mission);
    public string SupervisorDialogue => BankCurriculum.DialogueFor(_mission);
    public string Story => _mission.Historia;
    public string Briefing => _mission.Briefing;
    public string Goal => string.Join(Environment.NewLine, _mission.Objetivos.Select(o => "• " + o.Descripcion));
    public string SchemaPolicy => _schemaPolicy;
    public string CommandsInfo => BankCurriculum.CommandsInfo(_mission, Palette.Count);
    public string LockedInfo => BankCurriculum.LockedInfo(_mission);
    public string MotorLabel => EsPostgres ? "POSTGRESQL · LABORATORIO DBA" : "SQLITE · LABORATORIO LOCAL";
    public string MotorBadge => EsPostgres ? "🐘 PostgreSQL" : "🗃 SQLite";
    public bool EsPostgres => string.Equals(_mission.Motor, "postgres", StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(_mission.Motor, "postgresql", StringComparison.OrdinalIgnoreCase);
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public string Worker { get => _worker; private set => SetProperty(ref _worker, value); }
    public string WorkerAction { get => _workerAction; private set => SetProperty(ref _workerAction, value); }
    public string CurrentStation
    {
        get => _currentStation;
        private set
        {
            if (!SetProperty(ref _currentStation, value)) return;
            OnPropertyChanged(nameof(WorkerStationIndex));
            OnPropertyChanged(nameof(IsAtSchema));
            OnPropertyChanged(nameof(IsAtData));
            OnPropertyChanged(nameof(IsAtEngine));
            OnPropertyChanged(nameof(IsAtAudit));
        }
    }
    public int WorkerStationIndex
    {
        get
        {
            if (CurrentStation.Contains("Auditoría", StringComparison.OrdinalIgnoreCase)) return 3;
            if (CurrentStation.Contains("Ingreso", StringComparison.OrdinalIgnoreCase) ||
                CurrentStation.Contains("Operaciones", StringComparison.OrdinalIgnoreCase)) return 1;
            if (CurrentStation.Contains("Diseño", StringComparison.OrdinalIgnoreCase) ||
                CurrentStation.Contains("Recepción", StringComparison.OrdinalIgnoreCase)) return 0;
            return 2;
        }
    }
    public bool IsAtSchema => WorkerStationIndex == 0;
    public bool IsAtData => WorkerStationIndex == 1;
    public bool IsAtEngine => WorkerStationIndex == 2;
    public bool IsAtAudit => WorkerStationIndex == 3;
    public double WorkerOpacity { get => _workerOpacity; private set => SetProperty(ref _workerOpacity, value); }
    public string SchemaPreview { get => _schemaPreview; private set => SetProperty(ref _schemaPreview, value); }
    public string SqlDraft
    {
        get => _sqlDraft;
        set
        {
            if (!SetProperty(ref _sqlDraft, value ?? string.Empty)) return;
            RefreshSchemaPreview();
            OnPropertyChanged(nameof(StatementCount));
            OnPropertyChanged(nameof(StatementCountLabel));
            OnPropertyChanged(nameof(Progress));
            OnPropertyChanged(nameof(ProgressText));
            NotifyCommands();
        }
    }
    public int StatementCount => SqlScriptSplitter.Split(SqlDraft).Count;
    public string StatementCountLabel => $"{StatementCount} sentencia(s)";
    public double Progress => StatementCount == 0 ? 0 : Math.Min(100.0, 100.0 * _workerStep / StatementCount);
    public string ProgressText => $"Sentencia {_workerStep} / {StatementCount}";
    public bool CanNext => (_completed || _main.Perfil.ModoDebug) && SiguienteMision() is not null;
    public bool PuedeEditar => !_running && !_completed && _workerStep == 0;
    public string OutputHeader => EsPostgres ? "CONSOLA · POSTGRESQL" : "CONSOLA · SQLITE";
    public string CurrentStepText => _workerStep < _statements.Count
        ? _statements[_workerStep]
        : "No hay ninguna sentencia pendiente.";

    private void LoadMission(Mission mission)
    {
        _motor?.Dispose();
        _motor = null;
        _mission = mission;
        _workerStep = 0;
        _running = false;
        _failed = false;
        _completed = false;
        _engineReady = false;
        _statements.Clear();
        _consultas.Clear();
        Palette.Clear();
        Trace.Clear();
        Output.Clear();
        // al pasar a la siguiente misión: fuera la ficha del bloque de la bandeja anterior (ya no está en la
        // bandeja), la oficina de la misión anterior (si el motor no arranca se quedaba a la vista) y su discurso
        MostrarDocumentacion(null);
        Oficina = null;
        DiscursoDirector = new List<string>();

        foreach (var block in BankCurriculum.PaletteFor(_mission)) Palette.Add(block);
        _schemaPolicy = BankCurriculum.SchemaPolicy(_mission);
        SqlDraft = "-- SQL de la misión: escribe aquí tus consultas.\n";

        Worker = "🧑‍💻";
        WorkerAction = "Esperando instrucciones del supervisor";
        WorkerOpacity = 1.0;
        CurrentStation = "Recepción de operaciones";
        Status = "Lee el diálogo del supervisor y prepara el programa SQL en el editor.";

        TryCreateMotor();
        RefreshSchemaPreview();

        OnPropertyChanged(nameof(StageNumber));
        OnPropertyChanged(nameof(StageTotal));
        OnPropertyChanged(nameof(StageCounter));
        OnPropertyChanged(nameof(StageTitle));
        OnPropertyChanged(nameof(TrackName));
        OnPropertyChanged(nameof(SupervisorDialogue));
        OnPropertyChanged(nameof(Story));
        OnPropertyChanged(nameof(Briefing));
        OnPropertyChanged(nameof(Goal));
        OnPropertyChanged(nameof(SchemaPolicy));
        OnPropertyChanged(nameof(CommandsInfo));
        OnPropertyChanged(nameof(LockedInfo));
        OnPropertyChanged(nameof(MotorLabel));
        OnPropertyChanged(nameof(MotorBadge));
        OnPropertyChanged(nameof(EsPostgres));
        OnPropertyChanged(nameof(OutputHeader));
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(CanNext));
        OnPropertyChanged(nameof(PuedeEditar));
        OnPropertyChanged(nameof(CurrentStepText));
        NotifyCommands();
    }

    // ---------------- back-office animado del banco ----------------

    private PlanOficina? _oficina;
    /// <summary>Lo que el back-office debe representar (cada sentencia ejecutada).</summary>
    public PlanOficina? Oficina
    {
        get => _oficina;
        private set
        {
            var fotoNueva = !ReferenceEquals(value?.Despues, _oficina?.Despues);
            _oficina = value;
            OnPropertyChanged();
            if (fotoNueva) { FichasEsquema = Services.Oficina.FichasEsquema.Desde(value?.Despues); OnPropertyChanged(nameof(FichasEsquema)); }
        }
    }

    /// <summary>Tablas, columnas y valores reales como fichas para arrastrar al editor.</summary>
    public List<TablaFichas> FichasEsquema { get; private set; } = new();

    private List<string> _discurso = new();
    /// <summary>Lo que el director de la sucursal explica al abrir el encargo.</summary>
    public List<string> DiscursoDirector { get => _discurso; private set { _discurso = value; OnPropertyChanged(); } }

    /// <summary>La guía en vivo del modo Banco ya se mostró (se guarda en el perfil).</summary>
    public bool GuiaBancoVista
    {
        get => _main.Perfil.GuiaBancoVista;
        set { _main.Perfil.GuiaBancoVista = value; _main.Perfil.Guardar(); }
    }

    /// <summary>El director comenta el resultado (la vista lo muestra como bocadillo).</summary>
    public event Action<string, bool>? DirectorHabla;

    private void TryCreateMotor()
    {
        _motor?.Dispose();   // libera el archivo antes de recrearlo
        _motor = null;
        try
        {
            var path = EsPostgres ? null : RutaBaseDatos();
            _motor = MotorFactory.Crear(_mission, path);
            _motor.EjecutarSetup(_mission.SetupSql);
            _engineReady = true;
            Oficina = Planificador.SoloEstado(Instantanea.Tomar(_motor));
            if (DiscursoDirector.Count == 0)   // una vez por misión (TryCreateMotor también se usa al reiniciar)
            {
                var presentacion = !_main.Perfil.DirectorPresentado;
                DiscursoDirector = DirectorSucursal.Discurso(_mission, false, "", presentacion);
                if (presentacion) { _main.Perfil.DirectorPresentado = true; _main.Perfil.Guardar(); }
            }

            var engineText = EsPostgres
                ? "Conectado a PostgreSQL. El caso utiliza un esquema aislado del laboratorio."
                : $"SQLite listo. Archivo del escenario: {_motor.RutaArchivo ?? "memoria"}.";
            Output.Add(engineText);
            Status = "Laboratorio preparado. El supervisor te ha entregado el esquema indicado en la misión.";
        }
        catch (Exception ex)
        {
            _engineReady = false;
            _motor?.Dispose();
            _motor = null;
            Status = "No se pudo abrir el laboratorio. Revisa la consola para conocer el motivo.";
            Output.Add("MOTOR NO DISPONIBLE: " + ex.Message);
            if (EsPostgres)
                Output.Add("Arranca el contenedor PostgreSQL del juego desde ⚙ Entorno virtual. El juego nunca usa un PostgreSQL de tu PC fuera del contenedor.");
        }

        OnPropertyChanged(nameof(MotorLabel));
        OnPropertyChanged(nameof(MotorBadge));
        OnPropertyChanged(nameof(EsPostgres));
        OnPropertyChanged(nameof(OutputHeader));
        NotifyCommands();
    }

    /// <summary>Cierra la conexión al salir de la pantalla.</summary>
    public void Dispose()
    {
        // Si se sale con el programa en marcha, RunAll/RunOne ven _cerrado y paran en su próxima vuelta.
        _cerrado = true;
        _motor?.Dispose();
        _motor = null;
    }

    private string RutaBaseDatos()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest", "bases");
        // Una sola base para el modo Banco: se recrea en cada misión.
        return Path.Combine(folder, "bancomax_banco.db");
    }

    /// <summary>Inserta un fragmento SQL en el punto indicado por el cursor del editor.</summary>
    public int InsertToken(string token, int caretIndex)
    {
        if (!PuedeEditar || string.IsNullOrWhiteSpace(token)) return Math.Clamp(caretIndex, 0, SqlDraft.Length);

        var source = SqlDraft;
        var index = Math.Clamp(caretIndex, 0, source.Length);
        var left = source[..index];
        var right = source[index..];
        var insert = token.Trim();

        var punctuationPrefix = insert is "," or ")" or ";" or ".";
        var punctuationSuffix = insert is "(" or ".";
        if (left.Length > 0 && !char.IsWhiteSpace(left[^1]) && !punctuationPrefix)
            insert = " " + insert;
        if (right.Length > 0 && !char.IsWhiteSpace(right[0]) && !punctuationSuffix && right[0] is not ',' and not ')' and not ';' and not '.')
            insert += " ";
        if (insert == "(") insert += " ";
        if (insert == ",") insert += " ";

        SqlDraft = left + insert + right;
        return left.Length + insert.Length;
    }

    private void AppendToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || !PuedeEditar) return;
        InsertToken(token, SqlDraft.Length);
    }

    private void RefreshSchemaPreview()
    {
        SchemaTables.Clear();
        SchemaRelations.Clear();
        var existing = _motor?.NombresTablas() ?? new List<string>();

        foreach (var table in existing)
        {
            var content = _motor?.ContenidoTabla(table) ?? string.Empty;
            var header = content.Split('\n').FirstOrDefault(line => line.Contains('│'));
            var columns = header is null
                ? new List<string> { "Columnas disponibles en el explorador" }
                : header.Split('│', StringSplitOptions.RemoveEmptyEntries)
                    .Select(column => column.Trim())
                    .Where(column => column.Length > 0)
                    .ToList();
            SchemaTables.Add(new SchemaTablePreviewViewModel(table, "ENTREGADA", false, columns));
        }

        var planned = ParseTableBlueprints(SqlDraft);
        foreach (var table in planned)
        {
            SchemaTables.Add(new SchemaTablePreviewViewModel(table.Name, "PENDIENTE", true, table.Columns));
            foreach (var relation in table.Relations)
                if (!SchemaRelations.Contains(relation)) SchemaRelations.Add(relation);
        }

        try
        {
            // tras un BEGIN no se lee en la conexión de la transacción: se reutiliza el último esquema leído
            var real = _motor is null ? new SchemaGraph()
                     : _motor.LecturasEnPausa ? _esquemaReal ?? new SchemaGraph()
                     : _esquemaReal = SchemaIntrospector.Leer(_motor, 3);
            var planTablas = planned.Select(t => new SchemaTable
            {
                Nombre = t.Name,
                Tipo = "tabla",
                EnConstruccion = true,
                Columnas = t.Columns.Where(c => !c.StartsWith("[REGLA]", StringComparison.Ordinal)).Select(c =>
                {
                    var nombre = c.Split(':')[0].Trim();
                    var resto = c.Contains(':') ? c[(c.IndexOf(':') + 1)..].Trim() : "";
                    return new SchemaColumna
                    {
                        Nombre = nombre,
                        Tipo = resto.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "",
                        EsPk = c.Contains("PK", StringComparison.Ordinal),
                        EsFk = c.Contains("FK", StringComparison.Ordinal),
                        NoNulo = c.Contains("NOT NULL", StringComparison.Ordinal),
                        Unica = c.Contains("UNIQUE", StringComparison.Ordinal)
                    };
                }).ToList()
            }).ToList();
            var planRel = new List<SchemaRelacion>();
            foreach (var t in planned)
                foreach (var col in t.Columns)
                {
                    var m = Regex.Match(col, @"REFERENCES\s+(?<t>[\w\.]+)\s*\(\s*(?<c>\w+)", RegexOptions.IgnoreCase);
                    if (m.Success)
                        planRel.Add(new SchemaRelacion { TablaOrigen = t.Name, ColumnaOrigen = col.Split(':')[0].Trim(), TablaDestino = m.Groups["t"].Value, ColumnaDestino = m.Groups["c"].Value });
                }
            Grafo = SchemaIntrospector.Fusionar(real, planTablas, planRel);
        }
        catch
        {
            // El diagrama es una ayuda visual: nunca debe romper el editor.
        }

        if (SchemaTables.Count == 0)
            SchemaPreview = "Laboratorio sin tablas de negocio. Arrastra CREATE TABLE y escribe nombres, columnas y tipos.";
        else
            SchemaPreview = SchemaStateText;

        OnPropertyChanged(nameof(SchemaStateText));
        OnPropertyChanged(nameof(SchemaRelationsText));
    }

    private static List<TableBlueprint> ParseTableBlueprints(string sql)
    {
        var result = new List<TableBlueprint>();
        var pattern = new Regex(@"CREATE\s+(?:TEMP(?:ORARY)?\s+)?TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?(?<name>[\w\.]+)\s*\(", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        foreach (Match match in pattern.Matches(sql))
        {
            var open = match.Index + match.Length - 1;
            var close = FindMatchingParen(sql, open);
            if (close < 0) continue;
            var name = match.Groups["name"].Value.Trim('"', '`');
            var body = sql[(open + 1)..close];
            var blueprint = new TableBlueprint(name);
            foreach (var definition in SplitTopLevel(body))
            {
                var item = definition.Trim();
                if (item.Length == 0) continue;
                var refMatch = Regex.Match(item, @"REFERENCES\s+(?<table>[\w\.]+)\s*\(\s*(?<column>[\w]+)", RegexOptions.IgnoreCase);
                if (refMatch.Success)
                    blueprint.Relations.Add($"{name} → {refMatch.Groups["table"].Value.Trim('"', '`')}.{refMatch.Groups["column"].Value.Trim('"', '`')}");

                if (Regex.IsMatch(item, @"^(CONSTRAINT|PRIMARY\s+KEY|FOREIGN\s+KEY|UNIQUE|CHECK)\b", RegexOptions.IgnoreCase))
                {
                    blueprint.Columns.Add("[REGLA] " + item);
                    continue;
                }

                var first = item.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? item;
                var flags = new List<string>();
                if (item.Contains("PRIMARY KEY", StringComparison.OrdinalIgnoreCase)) flags.Add("PK");
                if (item.Contains("REFERENCES", StringComparison.OrdinalIgnoreCase)) flags.Add("FK");
                if (item.Contains("NOT NULL", StringComparison.OrdinalIgnoreCase)) flags.Add("NOT NULL");
                if (item.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)) flags.Add("UNIQUE");
                var rest = item.Length > first.Length ? item[first.Length..].Trim() : string.Empty;
                blueprint.Columns.Add(flags.Count == 0 ? $"{first} : {rest}" : $"{first} : {rest} [{string.Join(", ", flags)}]");
            }
            result.Add(blueprint);
        }
        return result;
    }

    private static int FindMatchingParen(string text, int open)
    {
        var depth = 0;
        var quote = '\0';
        for (var i = open; i < text.Length; i++)
        {
            var c = text[i];
            if (quote != '\0')
            {
                if (c == quote && (i + 1 >= text.Length || text[i + 1] != quote)) quote = '\0';
                else if (c == quote && i + 1 < text.Length && text[i + 1] == quote) i++;
                continue;
            }
            if (c is '\'' or '"' or '`') { quote = c; continue; }
            if (c == '(') depth++;
            else if (c == ')' && --depth == 0) return i;
        }
        return -1;
    }

    private static IEnumerable<string> SplitTopLevel(string text)
    {
        var start = 0;
        var depth = 0;
        var quote = '\0';
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quote != '\0')
            {
                if (c == quote && (i + 1 >= text.Length || text[i + 1] != quote)) quote = '\0';
                else if (c == quote && i + 1 < text.Length && text[i + 1] == quote) i++;
                continue;
            }
            if (c is '\'' or '"' or '`') { quote = c; continue; }
            if (c == '(') depth++;
            else if (c == ')') depth--;
            else if (c == ',' && depth == 0)
            {
                yield return text[start..i];
                start = i + 1;
            }
        }
        yield return text[start..];
    }

    private sealed class TableBlueprint
    {
        public string Name { get; }
        public List<string> Columns { get; } = new();
        public List<string> Relations { get; } = new();
        public TableBlueprint(string name) => Name = name;
    }

    private Task RunAll() => Ejecutar(async () =>
    {
        Status = "El trabajador está ejecutando el programa SQL, sentencia por sentencia.";
        // Sin la comprobación de _cerrado/_motor, salir a mitad dejaba este bucle girando para siempre:
        // ExecuteCurrentStatement no avanza sin motor y _failed nunca se pone a true.
        while (!_cerrado && _motor is not null && _workerStep < _statements.Count && !_failed)
        {
            ExecuteCurrentStatement();
            await Task.Delay(720);
        }
    });

    private Task RunOne() => Ejecutar(async () =>
    {
        ExecuteCurrentStatement();
        await Task.Delay(650);
    });

    /// <summary>
    /// Ejecuta el programa (todo o un paso) con <c>_running</c> activo. Pase lo que pase, al terminar se vuelve a poder
    /// restaurar, editar y salir: antes, una excepción no prevista del motor (p. ej. un valor que no cabe en un decimal)
    /// dejaba <c>_running</c> a true y la pantalla bloqueada, sin poder ni volver al menú.
    /// </summary>
    private async Task Ejecutar(Func<Task> trabajo)
    {
        if (!CanStartExecution()) return;
        try
        {
            PrepareExecution();
            _running = true;
            NotifyCommands();
            await trabajo();
            if (!_cerrado && !_failed && _workerStep >= _statements.Count) VerifyMission();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            if (!_cerrado)
            {
                Output.Add("ERROR inesperado al ejecutar: " + ex.Message);
                MostrarFallo("Algo falló al ejecutar esta sentencia. Lee el error, pulsa RESTAURAR y prueba otra vez.");
            }
        }
        finally
        {
            _running = false;
            if (!_cerrado)
            {
                OnPropertyChanged(nameof(PuedeEditar));
                NotifyCommands();
            }
        }
    }

    /// <summary>Deja la ejecución parada como fallida: hay que RESTAURAR para volver a intentarlo.</summary>
    private void MostrarFallo(string estado)
    {
        _failed = true;
        SQLQuest.Services.Audio.Sonido.Reproducir(SQLQuest.Services.Audio.Efecto.Error);
        Worker = "⚠️";
        WorkerAction = "Sentencia rechazada por el motor";
        Status = estado;
        DirectorHabla?.Invoke("El motor ha rechazado la sentencia. Lee el error de la consola, pulsa Restaurar y corrígela.", true);
    }

    private bool CanStartExecution()
    {
        if (_running || _completed || _failed || !_engineReady || _motor is null) return false;
        if (StatementCount == 0)
        {
            Status = "El editor está vacío. Arrastra bloques y escribe las partes que faltan antes de ejecutar.";
            return false;
        }
        return true;
    }

    private void PrepareExecution()
    {
        if (_workerStep == 0)
        {
            _consultas.Clear();
            _statements = SqlScriptSplitter.Split(SqlDraft);
            Trace.Clear();
            Output.Clear();
            Output.Add(EsPostgres ? "Sesión PostgreSQL preparada para la secuencia." : "Sesión SQLite preparada para la secuencia.");
        }
    }

    private void ExecuteCurrentStatement()
    {
        if (_motor is null || _workerStep >= _statements.Count) return;
        var statement = _statements[_workerStep];
        var upper = statement.TrimStart().ToUpperInvariant();
        CurrentStation = Station(upper);
        WorkerAction = ActionText(upper);
        Worker = WorkerFor(upper);
        WorkerOpacity = 0.42;
        Trace.Add($"{_workerStep + 1:00} · {Keyword(upper)} → {CurrentStation}");
        Output.Add($"SQL> {statement.Trim()}");

        var fotoAntes = Instantanea.Tomar(_motor);
        var lines = _motor.EjecutarJugador(statement, out var queries);
        _consultas.AddRange(queries);
        try { Oficina = Planificador.Crear(statement, fotoAntes, Instantanea.Tomar(_motor), queries, lines, _motor); }
        catch { /* la animación nunca impide ejecutar */ }
        var rechazada = false;
        foreach (var line in lines)
        {
            Output.Add(line.Texto);
            if (line.Clase == "error") rechazada = true;
        }

        if (rechazada) MostrarFallo("El motor rechazó esta sentencia. Lee el error, pulsa RESTAURAR y corrige el SQL.");
        else
        {
            _workerStep++;
            WorkerOpacity = 1.0;
            WorkerAction = ActionText(upper) + " · completado";
            Status = $"Sentencia {_workerStep} ejecutada. El trabajador pasó por {CurrentStation}.";
        }

        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(CurrentStepText));
        OnPropertyChanged(nameof(PuedeEditar));
        RefreshSchemaPreview();
        NotifyCommands();
    }

    private void VerifyMission()
    {
        if (_motor is null) return;
        var pending = new List<string>();
        foreach (var objective in _mission.Objetivos)
        {
            var passed = objective.EsConsulta
                ? _consultas.Any(result => MotorSql.Coincide(result, objective.FilasEsperadas, objective.OrdenExacto))
                : MotorSql.Coincide(_motor.Consultar(objective.CheckSql), objective.FilasEsperadas, objective.OrdenExacto);
            if (!passed) pending.Add(objective.Descripcion);
        }

        if (pending.Count > 0)
        {
            Status = "El SQL se ejecutó, pero el resultado aún no cumple el encargo. Revisa la salida y restaura el laboratorio para corregirlo.";
            Output.Add("SUPERVISOR · OBJETIVOS PENDIENTES: " + string.Join("; ", pending));
            if (_oficina is not null) Oficina = Planificador.ConVeredicto(_oficina, false);
            SQLQuest.Services.Audio.Sonido.Reproducir(SQLQuest.Services.Audio.Efecto.MisionFallida);
            DirectorHabla?.Invoke("Aún no: el resultado no cumple el encargo. Revisa los objetivos pendientes en la consola.", false);
            Worker = "🧐";
            WorkerAction = "Revisando los resultados";
            return;
        }

        _completed = true;
        SQLQuest.Services.Audio.Sonido.Reproducir(SQLQuest.Services.Audio.Efecto.MisionSuperada);
        Worker = "🏆";
        WorkerAction = "Operación validada y registrada";
        CurrentStation = "Auditoría aprobada";
        var etapasAntes = _main.EtapasAbiertas();
        var premio = Recompensas.Aplicar(_main.Perfil, _mission, _mission.XpRecompensa, _workerStep, _contexto);
        _main.Perfil.Guardar();
        _main.AvisarEtapasNuevas(etapasAntes);
        Status = premio.PrimeraVez
            ? $"MISIÓN APROBADA · El supervisor certificó todos los controles. {premio.TextoXp} · +{premio.Monedas} monedas."
            : $"MISIÓN SUPERADA OTRA VEZ · Todos los controles pasan. +{premio.Monedas} monedas (la XP solo se gana la primera vez).";
        Output.Add("SUPERVISOR · Excelente trabajo. El esquema y la operación cumplen los criterios del banco.");
        if (_oficina is not null) Oficina = Planificador.ConVeredicto(_oficina, true);
        DirectorHabla?.Invoke("¡Excelente! Operación validada. Así se trabaja en BANCOMAX.", false);
        OnPropertyChanged(nameof(CanNext));
        OnPropertyChanged(nameof(PuedeEditar));
        NotifyCommands();
    }

    private static string Keyword(string sql) =>
        sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "SQL";

    private static string Station(string sql)
    {
        if (sql.StartsWith("CREATE INDEX") || sql.StartsWith("EXPLAIN") || sql.StartsWith("ANALYZE")) return "Rendimiento y planes";
        if (sql.StartsWith("CREATE POLICY") || sql.StartsWith("GRANT") || sql.StartsWith("REVOKE") || sql.StartsWith("CREATE ROLE") || sql.StartsWith("ALTER ROLE")) return "Seguridad y permisos";
        if (sql.StartsWith("CREATE TRIGGER") || sql.StartsWith("CREATE OR REPLACE FUNCTION")) return "Auditoría automática";
        if (sql.StartsWith("CREATE TABLE") || sql.StartsWith("ALTER TABLE") || sql.StartsWith("CREATE TYPE")) return "Diseño del esquema";
        if (sql.StartsWith("INSERT") || sql.StartsWith("COPY")) return "Ingreso de datos";
        if (sql.StartsWith("UPDATE") || sql.StartsWith("DELETE") || sql.StartsWith("BEGIN") || sql.StartsWith("COMMIT") || sql.StartsWith("ROLLBACK") || sql.StartsWith("SAVEPOINT")) return "Operaciones y transacciones";
        if (sql.StartsWith("SELECT") || sql.StartsWith("WITH") || sql.StartsWith("CREATE VIEW") || sql.StartsWith("CREATE MATERIALIZED VIEW")) return "Consultas y analítica";
        return "Centro de datos";
    }

    private static string ActionText(string sql)
    {
        if (sql.StartsWith("CREATE TABLE")) return "Dibujando tablas y columnas";
        if (sql.StartsWith("ALTER TABLE")) return "Ajustando la estructura";
        if (sql.StartsWith("CREATE INDEX") || sql.StartsWith("EXPLAIN") || sql.StartsWith("ANALYZE")) return "Midiendo el rendimiento";
        if (sql.StartsWith("CREATE TRIGGER") || sql.StartsWith("CREATE OR REPLACE FUNCTION")) return "Conectando la automatización";
        if (sql.StartsWith("CREATE POLICY") || sql.StartsWith("GRANT") || sql.StartsWith("REVOKE")) return "Aplicando controles de acceso";
        if (sql.StartsWith("INSERT")) return "Escribiendo nuevos registros";
        if (sql.StartsWith("UPDATE") || sql.StartsWith("DELETE")) return "Actualizando registros existentes";
        if (sql.StartsWith("SELECT") || sql.StartsWith("WITH")) return "Leyendo y relacionando datos";
        if (sql.StartsWith("BEGIN") || sql.StartsWith("COMMIT") || sql.StartsWith("ROLLBACK") || sql.StartsWith("SAVEPOINT")) return "Protegiendo la transacción";
        return "Procesando sentencia SQL";
    }

    private static string WorkerFor(string sql)
    {
        if (sql.StartsWith("CREATE TABLE") || sql.StartsWith("ALTER TABLE")) return "🧑‍🔧";
        if (sql.StartsWith("INSERT") || sql.StartsWith("UPDATE") || sql.StartsWith("DELETE")) return "🧑‍💻";
        if (sql.StartsWith("CREATE INDEX") || sql.StartsWith("EXPLAIN")) return "🧑‍🔬";
        if (sql.StartsWith("CREATE TRIGGER") || sql.StartsWith("CREATE POLICY")) return "🧑‍💼";
        return "🚶‍♂️";
    }

    private void Reset()
    {
        if (_running) return;
        _motor?.Dispose();
        _motor = null;
        _workerStep = 0;
        _failed = false;
        _completed = false;
        _engineReady = false;
        _consultas.Clear();
        _statements.Clear();
        Trace.Clear();
        Output.Clear();
        Worker = "🧑‍💻";
        WorkerAction = "Volviendo al punto de partida";
        WorkerOpacity = 1.0;
        CurrentStation = "Recepción de operaciones";
        TryCreateMotor();
        Status = _engineReady
            ? "Laboratorio restaurado. El código se conservó para que puedas corregirlo y volver a ejecutar."
            : "No se pudo preparar el motor. Lee la consola para ver cómo conectarlo.";
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(CurrentStepText));
        OnPropertyChanged(nameof(PuedeEditar));
        RefreshSchemaPreview();
        NotifyCommands();
    }

    private Mission? SiguienteMision()
    {
        var index = _missions.FindIndex(m => m.Id == _mission.Id);
        if (index < 0) return null;
        // solo misiones de esta pestaña que ya estén abiertas (campaña en orden; retos con el umbral de entrenamiento)
        return _missions.Skip(index + 1).FirstOrDefault(m => !_main.Perfil.NivelesCompletados.Contains(m.Id)
                                                            && Carrera.MisionDesbloqueada(m, _main.Misiones, _main.Perfil, _contexto));
    }

    private void Next()
    {
        if (!CanNext) return;
        var next = SiguienteMision();
        if (next is not null) LoadMission(next);
    }

    private void SalirAlMenu()
    {
        if (_running) return;
        _motor?.Dispose();
        _motor = null;
        _main.MostrarEtapa("sqlite", _contexto.Pestana());
    }

    private void NotifyCommands()
    {
        InsertTokenCommand.RaiseCanExecuteChanged();
        RunCommand.RaiseCanExecuteChanged();
        StepCommand.RaiseCanExecuteChanged();
        ResetCommand.RaiseCanExecuteChanged();
        ClearCommand.RaiseCanExecuteChanged();
        NextCommand.RaiseCanExecuteChanged();
    }
}

/// <summary>Tarjeta visual del diagrama de esquema previo a la ejecución.</summary>
public sealed class SchemaTablePreviewViewModel
{
    public string Name { get; }
    public string OriginLabel { get; }
    public bool IsPlanned { get; }
    public ObservableCollection<string> Columns { get; }

    public SchemaTablePreviewViewModel(string name, string originLabel, bool isPlanned, IEnumerable<string> columns)
    {
        Name = name;
        OriginLabel = originLabel;
        IsPlanned = isPlanned;
        Columns = new ObservableCollection<string>(columns);
    }
}
