// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using Avalonia.Media;
using System;
using System.Collections.ObjectModel;
using System.IO;

namespace SQLQuest.ViewModels;

/// <summary>Elemento visual de una ruta, mapa de conceptos o lista de prácticas.</summary>
public sealed class GuideCardViewModel
{
    public string Number { get; }
    public string Title { get; }
    public string Description { get; }

    public GuideCardViewModel(string number, string title, string description)
    {
        Number = number;
        Title = title;
        Description = description;
    }
}

/// <summary>Una línea del documento original, presentada con formato de lectura.</summary>
public sealed class GuideDocumentLineViewModel
{
    public string Text { get; }
    public IBrush Background { get; }
    public IBrush Foreground { get; }
    public double FontSize { get; }
    public FontFamily FontFamily { get; }
    public FontWeight Weight { get; }
    public bool IsCode { get; }

    public GuideDocumentLineViewModel(string text, string background, string foreground,
        double fontSize, bool isBold, bool isCode)
    {
        Text = text;
        Background = new SolidColorBrush(Color.Parse(background));
        Foreground = new SolidColorBrush(Color.Parse(foreground));
        FontSize = fontSize;
        IsCode = isCode;
        FontFamily = new FontFamily(isCode ? "DejaVu Sans Mono, Consolas, Menlo, Courier New" : "Inter");
        Weight = isBold ? FontWeight.Bold : FontWeight.Normal;
    }
}

/// <summary>Información curricular derivada de un módulo del curso entregado.</summary>
public sealed class GuideModuleViewModel
{
    public string Code { get; }
    public string Directory { get; }
    public string Title { get; }
    public string ShortTitle { get; }
    public string Area { get; }
    public string Summary { get; }
    public string Objective { get; }
    public string BankConnection { get; }
    public string ExampleCaption { get; }
    public string ExampleCode { get; }
    public string ReadmeFile => Path.Combine(Directory, "README.md");
    public bool HasTasksFile { get; }
    public ObservableCollection<GuideCardViewModel> Route { get; } = new();
    public ObservableCollection<GuideCardViewModel> Concepts { get; } = new();
    public ObservableCollection<GuideCardViewModel> Practices { get; } = new();

    public GuideModuleViewModel(string code, string directory, string title, string shortTitle,
        string area, string summary, string objective, string bankConnection,
        string exampleCaption, string exampleCode, bool hasTasksFile)
    {
        Code = code;
        Directory = directory;
        Title = title;
        ShortTitle = shortTitle;
        Area = area;
        Summary = summary;
        Objective = objective;
        BankConnection = bankConnection;
        ExampleCaption = exampleCaption;
        ExampleCode = exampleCode;
        HasTasksFile = hasTasksFile;
    }
}

/// <summary>
/// Guía visual de estudio basada en los módulos 00–08 del curso adjunto.
/// Mantiene acceso a los README y tareas originales empaquetados con el juego.
/// </summary>
public sealed class GuideViewModel : ViewModelBase
{
    private readonly MainWindowViewModel _main;
    private GuideModuleViewModel _selectedModule;
    private bool _mostrarApuntes;
    private string _documentTitle = string.Empty;
    private string _documentHint = string.Empty;

    public ObservableCollection<GuideModuleViewModel> Modules { get; } = BuildModules();
    public ObservableCollection<GuideCardViewModel> StudyMethod { get; } = new()
    {
        new("01", "Lee la teoría", "Comprende los conceptos y el vocabulario del módulo antes de ejecutar código."),
        new("02", "Ejecuta el ejemplo", "Prueba el script del módulo y observa qué cambia en la base de datos."),
        new("03", "Resuelve las tareas", "Intenta los ejercicios por tu cuenta y respeta sus criterios de aceptación."),
        new("04", "Compara soluciones", "Usa las soluciones y verificadores para localizar diferencias, no para copiar primero."),
        new("05", "Llévalo a BANCOMAX", "Aplica lo aprendido en un caso bancario completo y comprueba los resultados.")
    };

    public ObservableCollection<GuideDocumentLineViewModel> DocumentLines { get; } = new();

    /// <summary>Abre la lección en una ventana aparte donde se puede seleccionar todo y copiar (código incluido).</summary>
    public RelayCommand VerDocumentoCommand => _verDocumento ??= new RelayCommand(() =>
        SQLQuest.Services.Dialogos.Copiar("la lección", DocumentTitle + "\n\n" + SQLQuest.Services.Dialogos.Unir(DocumentLines.Select(l => l.Text))));
    private RelayCommand? _verDocumento;

    public GuideModuleViewModel SelectedModule
    {
        get => _selectedModule;
        private set => SetProperty(ref _selectedModule, value);
    }

    public bool MostrarApuntes
    {
        get => _mostrarApuntes;
        private set
        {
            if (SetProperty(ref _mostrarApuntes, value))
                OnPropertyChanged(nameof(MostrarGuiaVisual));
        }
    }

    public bool MostrarGuiaVisual => !MostrarApuntes;
    public bool MostrarMapaBanco => SelectedModule.Code == "08";

    /// <summary>
    /// Mapa del modo Banco del módulo 08: sus misiones principales en orden, con el tramo del curso de cada una.
    /// La vista ya lo enlazaba pero la propiedad no existía, y la tarjeta salía vacía.
    /// </summary>
    public List<GuideCardViewModel> BankStages => _bankStages ??= _main.Misiones.BancoPrincipales()
        .Select((m, i) => new GuideCardViewModel((i + 1).ToString("00"), m.Titulo, BankCurriculum.TrackFor(m)))
        .ToList();
    private List<GuideCardViewModel>? _bankStages;

    public string TituloMapaBanco => $"Progresión visual del modo Banco · {BankStages.Count} misiones";
    public string DocumentTitle { get => _documentTitle; private set => SetProperty(ref _documentTitle, value); }
    public string DocumentHint { get => _documentHint; private set => SetProperty(ref _documentHint, value); }

    public RelayCommand SelectModuleCommand { get; }
    public RelayCommand OpenTheoryCommand { get; }
    public RelayCommand OpenTasksCommand { get; }
    public RelayCommand CloseDocumentCommand { get; }
    public RelayCommand BackCommand { get; }

    public GuideViewModel(MainWindowViewModel main)
    {
        _main = main;
        _selectedModule = Modules[0];
        SelectModuleCommand = new RelayCommand(p => SelectModule(p as GuideModuleViewModel));
        OpenTheoryCommand = new RelayCommand(() => OpenDocument("README.md"));
        OpenTasksCommand = new RelayCommand(() => OpenDocument(SelectedModule.Code == "08" ? "enunciado.md" : "tareas.md"), () => SelectedModule.HasTasksFile);
        CloseDocumentCommand = new RelayCommand(() => MostrarApuntes = false);
        BackCommand = new RelayCommand(_main.VolverDeGuia);
    }

    private void SelectModule(GuideModuleViewModel? module)
    {
        if (module is null) return;
        SelectedModule = module;
        OnPropertyChanged(nameof(MostrarMapaBanco));
        MostrarApuntes = false;
        OpenTasksCommand.RaiseCanExecuteChanged();
    }

    private void OpenDocument(string fileName)
    {
        DocumentLines.Clear();
        if (SelectedModule.Directory.StartsWith("etapa:", StringComparison.Ordinal))
        {
            DocumentTitle = $"CLASES · {SelectedModule.ShortTitle}";
            DocumentHint = "Lecciones de las misiones de esta etapa, en orden de la campaña.";
            foreach (var l in MarkdownLineas.Renderizar(DocumentoDeEtapa(SelectedModule.Directory[6..]))) DocumentLines.Add(l);
            MostrarApuntes = true;
            return;
        }
        var root = Path.Combine(AppContext.BaseDirectory, "LearningContent", "curso-bases-de-datos");
        var path = Path.Combine(root, SelectedModule.Directory, fileName);
        DocumentTitle = fileName != "README.md"
            ? $"TAREAS · MÓDULO {SelectedModule.Code} · {SelectedModule.ShortTitle}"
            : $"APUNTES · MÓDULO {SelectedModule.Code} · {SelectedModule.ShortTitle}";

        if (!File.Exists(path))
        {
            DocumentHint = "El documento original no está disponible en esta instalación. Revisa la carpeta LearningContent/curso-bases-de-datos.";
            DocumentLines.Add(new GuideDocumentLineViewModel(DocumentHint, "#172033", "#FCA5A5", 13, true, false));
            MostrarApuntes = true;
            return;
        }

        DocumentHint = "Documento original del curso incluido con SQLQuest. Desplázate para consultar teoría, ejemplos, criterios y pistas.";
        var inCode = false;
        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.TrimEnd();
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                inCode = !inCode;
                continue;
            }
            if (string.IsNullOrWhiteSpace(line)) continue;

            if (inCode)
            {
                DocumentLines.Add(new GuideDocumentLineViewModel(line, "#0B1220", "#A7F3D0", 11, false, true));
            }
            else if (line.StartsWith("### ", StringComparison.Ordinal))
            {
                DocumentLines.Add(new GuideDocumentLineViewModel(line[4..], "#172A43", "#7DD3FC", 14, true, false));
            }
            else if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                DocumentLines.Add(new GuideDocumentLineViewModel(line[3..], "#1E3553", "#F8FAFC", 16, true, false));
            }
            else if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                DocumentLines.Add(new GuideDocumentLineViewModel(line[2..], "#1D4ED8", "#FFFFFF", 18, true, false));
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal))
            {
                DocumentLines.Add(new GuideDocumentLineViewModel("• " + line[2..], "#1E293B", "#DCE7F5", 12, false, false));
            }
            else if (line.StartsWith("|", StringComparison.Ordinal))
            {
                DocumentLines.Add(new GuideDocumentLineViewModel(line, "#0F1B2D", "#BFDBFE", 10, false, true));
            }
            else
            {
                var clean = line.Replace("**", string.Empty).Replace("`", string.Empty).Replace("_", "");
                DocumentLines.Add(new GuideDocumentLineViewModel(clean, "#1E293B", "#CBD5E1", 12, false, false));
            }
        }

        MostrarApuntes = true;
    }

    private static ObservableCollection<GuideModuleViewModel> BuildModules()
    {
        var list = new ObservableCollection<GuideModuleViewModel>();

        // Clase 0 conceptual (como la primera clase de programación): qué es una base de datos, antes de instalar nada
        list.Add(Module("IN", "intro_que_es_una_base_de_datos", "Introducción: ¿qué es una base de datos?", "¿Qué es una BD?", "CONCEPTOS · PUNTO DE PARTIDA",
            "Una base de datos es un conjunto organizado de datos relacionados, persistente y pensado para que muchos usuarios lo consulten y modifiquen a la vez sin estropearlo. Esta clase da el vocabulario y el mapa mental de todo el curso.",
            "Distinguir dato, información y conocimiento; explicar qué problemas resuelve una base de datos frente a archivos u hojas de cálculo; diferenciar base de datos, SGBD y servidor; reconocer tabla, fila, columna, PK y FK; saber qué es SQL, una transacción (ACID) y las familias NoSQL.",
            "En BANCOMAX, el dinero de cada cliente vive en tablas relacionadas (clientes → cuentas → movimientos). Todo lo que harás en el juego, desde tu primer SELECT hasta ascender a DBA, parte de estas ideas.",
            "Dos tablas relacionadas", "clientes                     cuentas\n id | nombre     | ciudad     id   | cliente_id | saldo\n  1 | Ana Torres | Quito  ◀── 1001 |          1 | 1250.50\n  2 | Luis Gómez | Lima   ◀── 1002 |          2 |  300.00\n\n-- SQL: di QUÉ quieres, el motor decide CÓMO\nSELECT nombre, ciudad FROM clientes WHERE ciudad = 'Quito';", false,
            new[] { C("01", "Datos e información", "Un dato es un hecho suelto; la información es el dato con contexto que responde una pregunta."), C("02", "Por qué una BD", "Archivos y hojas de cálculo fallan con duplicados, accesos simultáneos, búsquedas lentas, cortes a mitad y permisos."), C("03", "BD, SGBD y servidor", "Los datos, el programa que los gestiona (PostgreSQL, MySQL, SQLite…) y dónde corre."), C("04", "El modelo relacional", "Tablas, filas y columnas unidas por claves primarias y foráneas."), C("05", "SQL", "El idioma declarativo para consultar, cambiar y definir datos."), C("06", "Transacciones y NoSQL", "ACID (todo o nada) y las familias clave-valor, documental y de grafos.") },
            new[] { C("A", "Tabla · fila · columna", "Entidad, registro y atributo: clientes, «Ana Torres», nombre."), C("B", "Clave primaria", "Identifica cada fila sin repetirse (clientes.id)."), C("C", "Clave foránea", "Apunta a la clave primaria de otra tabla (cuentas.cliente_id → clientes.id): el dato se guarda en un solo sitio."), C("D", "ACID", "Atomicidad, Consistencia, aIslamiento y Durabilidad: lo que garantiza una transacción."), C("E", "Familias", "Relacional para integridad; Redis (clave-valor) para caché y sesiones; MongoDB (documentos) para datos flexibles.") },
            new[] { C("01", "Lee la teoría", "Pulsa «Leer teoría»: clase completa con ejemplos del banco y un mapa del curso."), C("02", "Autoevaluación", "Responde las cinco preguntas del final de la clase antes de mirar las respuestas."), C("03", "Siguiente paso", "Continúa con 00 · Instalación para preparar tu primer motor.") }));

        list.Add(Module("00", "00_instalacion", "Instalación: tu primer motor de bases de datos", "Instalación y motores", "PREPARACIÓN",
            "Antes de escribir SQL, identifica qué es una base de datos, qué hace el SGBD y qué motor se ajusta al tipo de información y al uso.",
            "Distinguir base de datos, SGBD y servidor; reconocer las familias relacional, documental y clave-valor; instalar y verificar al menos SQLite.",
            "Prepara el entorno de práctica. SQLQuest utiliza SQLite en las primeras operaciones y PostgreSQL en las misiones DBA avanzadas; el curso también compara MySQL, MongoDB y Redis.",
            "Verificación inicial", "python3 -c \"import sqlite3; print(sqlite3.sqlite_version)\"", false,
            new[] { C("01", "Vocabulario", "Base de datos, motor/SGBD y servidor no significan lo mismo."), C("02", "Familias", "Relacional frente a NoSQL; documental y clave-valor."), C("03", "Cinco motores", "SQLite, MySQL/MariaDB, PostgreSQL, MongoDB y Redis."), C("04", "Verificación", "Comprueba que el motor elegido responde antes de continuar.") },
            new[] { C("A", "Relacional", "Tablas, filas, columnas, claves y relaciones."), C("B", "Documental", "MongoDB almacena documentos BSON en colecciones."), C("C", "Clave-valor", "Redis maneja cadenas, hashes, listas, conjuntos y conjuntos ordenados."), C("D", "Decisión", "El curso reserva SQL para datos relacionados y contabilidad; MongoDB para documentos flexibles; Redis para caché, sesiones, colas y rankings.") },
            new[] { C("01", "Instala o verifica", "Usa SQLite como punto de partida; los servidores adicionales son opcionales para las comparaciones."), C("02", "Consulta la tabla comparativa", "Compara familia, tipo de servicio, uso ideal y límites de cada motor."), C("03", "Resuelve incidencias", "Revisa errores típicos: servicio detenido, credenciales, puertos y autenticación.") }));

        list.Add(Module("01", "01_fundamentos_sql", "Fundamentos de SQL: tablas, consultas y cambios de datos", "Fundamentos SQL", "SQL RELACIONAL · INICIAL",
            "El módulo central para aprender a leer y modificar información. Trabaja con la tienda del curso: 20 clientes, 15 productos y 60 ventas.",
            "Comprender tablas, filas y columnas; usar PK y tipos; consultar con SELECT/WHERE/ORDER BY/LIMIT; cambiar datos con INSERT, UPDATE y DELETE; crear tablas con restricciones.",
            "BANCOMAX · Misiones 01–07: lectura de clientes, filtros, orden, altas, cambios, bajas y creación de tablas.",
            "Consulta básica", "SELECT nombre, ciudad\nFROM clientes\nWHERE ciudad = 'Quito'\nORDER BY nombre;", true,
            new[] { C("01", "Estructura", "Tabla = entidad; fila = registro; columna = atributo."), C("02", "Identidad", "La PK identifica cada fila; una FK conecta registros relacionados."), C("03", "Tipos", "INTEGER, DECIMAL(10,2), VARCHAR(n) y DATE."), C("04", "Lectura", "SELECT elige columnas; WHERE filtra; ORDER BY ordena; LIMIT recorta."), C("05", "Escritura", "INSERT agrega; UPDATE modifica; DELETE elimina."), C("06", "Integridad", "CREATE TABLE define PRIMARY KEY, NOT NULL, UNIQUE, DEFAULT y CHECK.") },
            new[] { C("01", "Proyectar", "Consultar todas las columnas o seleccionar nombre y ciudad."), C("02", "Filtrar y ordenar", "WHERE con comparadores, AND/OR, LIKE y BETWEEN; luego ORDER BY y LIMIT."), C("03", "Modificar", "Insertar un producto, actualizar stock y borrar con filtro revisado."), C("04", "Definir reglas", "Crear una tabla con restricciones para impedir datos inválidos.") },
            new[] { C("8 tareas", "Tareas del módulo 01", "Ocho ejercicios de dificultad creciente sobre la tienda. Los criterios de aceptación y las soluciones comentadas están en el material original.") }));

        list.Add(Module("02", "02_sql_intermedio", "SQL intermedio: unir tablas, resumir datos y trabajar con transacciones", "SQL intermedio", "CONSULTAS · RELACIONES",
            "Pasa de consultar una tabla a combinar información relacionada, preparar informes y agrupar operaciones que deben confirmarse juntas.",
            "Dominar INNER/LEFT/RIGHT JOIN, COUNT/SUM/AVG/MIN/MAX, GROUP BY, HAVING, subconsultas, UNION, vistas y transacciones COMMIT/ROLLBACK.",
            "BANCOMAX · Misiones 08–12 y 14: relaciones entre clientes y cuentas, consultas analíticas, subconsultas, vistas y transferencia atómica.",
            "JOIN de tres tablas", "SELECT c.nombre, p.nombre AS producto, v.total\nFROM ventas v\nJOIN clientes c ON c.id_cliente = v.id_cliente\nJOIN productos p ON p.id_producto = v.id_producto;", true,
            new[] { C("01", "JOIN", "INNER JOIN conserva coincidencias; LEFT JOIN conserva toda la tabla izquierda; RIGHT JOIN es el espejo."), C("02", "Agregaciones", "COUNT, SUM, AVG, MIN y MAX resumen filas."), C("03", "Grupos", "GROUP BY forma grupos y HAVING filtra los grupos calculados."), C("04", "Subconsultas", "Un SELECT puede alimentar otra consulta."), C("05", "UNION", "Apila resultados compatibles; UNION elimina duplicados y UNION ALL los conserva."), C("06", "Vistas", "CREATE VIEW guarda una consulta reutilizable, no los datos del resultado."), C("07", "Transacciones", "BEGIN, COMMIT y ROLLBACK dan comportamiento de todo o nada.") },
            new[] { C("01", "Cruzar", "Une ventas con clientes y productos usando claves."), C("02", "Detectar ausencias", "Usa LEFT JOIN y NULL para encontrar clientes sin compras."), C("03", "Informar", "Agrupa por categoría y calcula ingresos; aplica HAVING."), C("04", "Atómico", "Registra una venta o transferencia sin dejar escrituras parciales.") },
            new[] { C("8 tareas", "Tareas del módulo 02", "Incluyen JOIN de tres tablas, LEFT JOIN, GROUP BY, HAVING, Top-N, subconsulta, vista y transacción de venta.") }));

        list.Add(Module("03", "03_diseno_normalizacion", "Diseño de bases de datos y normalización", "Diseño y normalización", "MODELADO · INTEGRIDAD",
            "Diseña antes de crear tablas. El módulo muestra cómo las claves, las relaciones y la normalización reducen duplicidad y anomalías.",
            "Recorrer el ciclo de diseño; elegir claves naturales o sustitutas; modelar 1:1, 1:N y N:M; detectar anomalías; aplicar 1FN, 2FN y 3FN; justificar índices y leer diagramas ER.",
            "BANCOMAX · Misiones 13 y 21: construir entidades normalizadas, claves, relaciones, restricciones e índices coherentes.",
            "Relación cliente–venta", "CREATE TABLE ventas (\n    id_venta INTEGER PRIMARY KEY,\n    id_cliente INTEGER NOT NULL REFERENCES clientes(id_cliente),\n    cantidad INTEGER NOT NULL CHECK (cantidad > 0)\n);", true,
            new[] { C("01", "Ciclo de diseño", "Requisitos → modelo ER → modelo lógico → modelo físico."), C("02", "Claves", "Claves naturales, sustitutas y foráneas."), C("03", "Cardinalidad", "Relaciones 1:1, 1:N y N:M; la N:M necesita tabla de unión."), C("04", "Anomalías", "Actualización, inserción y borrado causadas por redundancia."), C("05", "Normalización", "1FN: valores atómicos; 2FN: sin dependencias parciales; 3FN: sin dependencias transitivas."), C("06", "Índices", "Aceleran búsquedas, JOIN y ordenación; consumen espacio y encarecen escrituras."), C("07", "Diagrama ER", "Representa entidades, PK, FK y cardinalidades.") },
            new[] { C("01", "Normaliza", "Separa atributos según de qué clave dependen."), C("02", "Busca anomalías", "Comprueba qué ocurre al insertar, actualizar o borrar en una tabla redundante."), C("03", "Dibuja", "Representa el esquema de la tienda y el esquema BANCOMAX."), C("04", "Mide", "Justifica índices y contrasta el plan con EXPLAIN QUERY PLAN en el ejemplo SQLite.") },
            new[] { C("6 tareas", "Tareas del módulo 03", "Normalizar una tabla, hallar anomalías, dibujar un ER, elegir PK, justificar índices y diseñar una relación N:M.") }));

        list.Add(Module("04", "04_orm_python", "ORM en Python con SQLAlchemy", "ORM con Python", "CAPA DE APLICACIÓN · PYTHON",
            "Conecta el modelo relacional con objetos de Python. El curso usa SQLAlchemy 2.x y compara el ORM con SQL puro.",
            "Declarar modelos con DeclarativeBase, Mapped y mapped_column; administrar Session; hacer CRUD, relaciones 1:N y N:M, JOIN y agregaciones desde el ORM.",
            "Complemento del proyecto final BANCOMAX: los retos 9 y 10 del curso construyen modelos y una transferencia con SQLAlchemy. El IDE Banco practica SQL/DBA y no sustituye estas tareas de Python.",
            "Modelo SQLAlchemy 2.x", "class Cliente(Base):\n    __tablename__ = \"clientes\"\n    id_cliente: Mapped[int] = mapped_column(primary_key=True)\n    nombre: Mapped[str] = mapped_column(String(100))", true,
            new[] { C("01", "Qué es ORM", "Traduce entre tablas/filas y clases/objetos."), C("02", "Modelos", "DeclarativeBase, __tablename__, Mapped y mapped_column."), C("03", "Sesión", "Session agrupa el trabajo; commit confirma y rollback deshace."), C("04", "CRUD", "Crear, consultar, actualizar y borrar entidades."), C("05", "Relaciones", "relationship y ForeignKey para 1:N y N:M."), C("06", "Consultas", "select, join, group_by y funciones func.count/func.sum."), C("07", "Límites", "El módulo compara SQL puro y ORM y explica cuándo no usar ORM.") },
            new[] { C("01", "Levanta modelos", "Migra los CSV de tienda a tienda_orm.db con el ejemplo base."), C("02", "Usa sesiones", "Crea, consulta, actualiza y elimina con Session."), C("03", "Relaciona", "Navega cliente.ventas y construye un modelo N:M con tabla intermedia."), C("04", "Compara", "Ejecuta la misma consulta en SQL crudo y SQLAlchemy y verifica igualdad de resultados.") },
            new[] { C("7 tareas", "Tareas del módulo 04", "Alta y validación, búsqueda flexible, venta atómica, agregaciones, LEFT JOIN, relación N:M y comparación SQL vs ORM.") }));

        list.Add(Module("05", "05_orm_php", "Bases de datos con PHP: PDO y Eloquent", "PDO y Eloquent", "CAPA DE APLICACIÓN · PHP",
            "El curso muestra el acceso a bases de datos desde PHP, desde PDO con SQL preparado hasta Eloquent y Doctrine DBAL.",
            "Usar PDO, prepared statements, distinguir Active Record y Data Mapper, crear modelos y relaciones Eloquent, CRUD, transacciones y una mini API REST JSON.",
            "Complemento de BANCOMAX en el curso: el reto 12 propone una API PHP PDO segura. El modo Banco mantiene su práctica centrada en sentencias SQL y tareas DBA.",
            "PDO con parámetros", "$sent = $pdo->prepare(\n    'SELECT * FROM clientes WHERE id_cliente = :id'\n);\n$sent->execute([':id' => $id]);", true,
            new[] { C("01", "PDO", "Conexión, configuración de errores, FETCH_ASSOC y operaciones CRUD."), C("02", "Prepared statements", "Los valores se envían como parámetros, no se concatenan al SQL."), C("03", "Patrones ORM", "Active Record frente a Data Mapper."), C("04", "Eloquent", "Modelos, relaciones hasMany/belongsTo y CRUD."), C("05", "Doctrine DBAL", "Query builder y parámetros preparados."), C("06", "API REST", "GET/POST/PUT/DELETE con JSON, validación y respuestas HTTP."), C("07", "Transacciones", "beginTransaction, commit y rollBack.") },
            new[] { C("01", "PDO", "Completa un CRUD de clientes con consultas preparadas."), C("02", "API", "Valida las entradas, devuelve códigos HTTP adecuados y oculta errores internos."), C("03", "Eloquent", "Construye modelos y relaciones para listar ventas y totales."), C("04", "DBAL", "Compara una consulta con el Query Builder y con PDO.") },
            new[] { C("7 tareas", "Tareas del módulo 05", "CRUD PDO, validación de API, JOIN, Eloquent, relaciones, transacción de stock y Doctrine DBAL.") }));

        list.Add(Module("06", "06_seguridad_sql_injection", "Seguridad: inyección SQL y cómo prevenirla", "Seguridad SQL", "SEGURIDAD · DEFENSA EN PROFUNDIDAD",
            "Aprende cómo se produce la inyección cuando un dato del usuario se interpreta como SQL y cómo defender cada capa de la aplicación y la base de datos.",
            "Reconocer inyección clásica, blind y time-based; parametrizar consultas; validar con listas blancas; conocer los límites del ORM; aplicar mínimo privilegio, hashes seguros y manejo genérico de errores.",
            "BANCOMAX · Las misiones DBA de auditoría y RLS se relacionan con administración y control de acceso; el módulo 06 aporta la metodología de seguridad aplicativa del curso.",
            "Parámetros en SQLite", "cur.execute(\n    \"SELECT * FROM usuarios WHERE usuario = ? AND clave = ?\",\n    (usuario, clave)\n)", true,
            new[] { C("01", "Amenaza", "La vulnerabilidad aparece cuando el dato modifica la estructura del SQL."), C("02", "Tipos", "Clásica, blind y basada en tiempo."), C("03", "Consultas preparadas", "Usa ? o :nombre; separa consulta y valores."), C("04", "Validación", "Convierte tipos y usa listas blancas para columnas, tablas y orden."), C("05", "ORM", "Protege muchos valores, pero el SQL crudo y los identificadores dinámicos aún requieren cuidado."), C("06", "Mínimo privilegio", "Cada aplicación debe tener solo los permisos que necesita."), C("07", "Credenciales", "Usa hash lento con sal; no almacenes contraseñas en claro ni MD5/SHA1."), C("08", "Errores", "Registra detalles internamente y muestra mensajes genéricos."), C("09", "Capas", "Prepared statements, validación, privilegios, hash, ocultar errores y WAF.") },
            new[] { C("01", "Compara", "Ejecuta el laboratorio vulnerable y el seguro únicamente sobre la base local del curso."), C("02", "Parametriza", "Corrige las consultas y añade pruebas de entradas maliciosas."), C("03", "Valida", "Rechaza nombres de columnas no incluidos en listas blancas."), C("04", "Reduce privilegios", "Crea un usuario de aplicación con permisos mínimos."), C("05", "Protege claves", "Migra usuarios a hash con sal y comprueba el cambio de contraseña.") },
            new[] { C("6 tareas", "Tareas del módulo 06", "Auditar código vulnerable, corregir login, ampliar laboratorio blind, validar ORDER BY, crear usuario mínimo y migrar hashing.") }));

        list.Add(Module("07", "07_mongodb_redis", "Bases de datos NoSQL: MongoDB y Redis", "MongoDB y Redis", "OTROS MODELOS DE DATOS · NOSQL",
            "Compara otros modelos de datos y aprende dónde encajan. El módulo contempla modo simulado para practicar sin servidores locales.",
            "Reconocer modelos documental y clave-valor; hacer CRUD y agregaciones en MongoDB; trabajar con índices y PyMongo; usar Redis, TTL, caché y sorted sets.",
            "Es una extensión del mapa de bases de datos del curso, no una sustitución de SQL para el núcleo financiero relacional de BANCOMAX.",
            "MongoDB · consulta", "db.empleados.find(\n    { salario: { $gt: 3000 } },\n    { nombre: 1, _id: 0 }\n)", true,
            new[] { C("01", "Modelos NoSQL", "Documental, clave-valor, columnas anchas y grafos."), C("02", "MongoDB", "Documentos BSON y colecciones."), C("03", "CRUD", "insertOne, find, updateOne y deleteOne."), C("04", "Agregaciones", "$unwind, $match, $group, $sort y $limit."), C("05", "Índices", "Compara COLLSCAN e IXSCAN con explain."), C("06", "Redis", "Strings, hashes, listas, sets y sorted sets."), C("07", "TTL y caché", "Expiración de datos, sesiones, colas, contadores y rankings.") },
            new[] { C("01", "CRUD documental", "Añade, consulta, actualiza y elimina un empleado."), C("02", "Pipeline", "Calcula rankings y horas agrupadas con etapas de agregación."), C("03", "Caché", "Combina una consulta SQL con Redis y TTL de 30 segundos."), C("04", "Ranking", "Construye un leaderboard con sorted sets y comprueba sus cambios.") },
            new[] { C("6 tareas", "Tareas del módulo 07", "CRUD MongoDB, ranking de habilidades, analítica de proyectos, índices, caché TTL y leaderboard.") }));

        list.Add(Module("08", "08_proyecto_final_banco", "Proyecto final: BANCOMAX", "Proyecto BANCOMAX", "INTEGRACIÓN · PROYECTO FINAL",
            "El cierre del curso reúne analítica, transferencias seguras, ORM, índices y API dentro de un esquema bancario empresarial con datos de práctica.",
            "Explorar el esquema, resolver consultas de negocio, mantener la atomicidad de una transferencia, medir índices, mapear entidades con ORM y exponer una API segura.",
            "Es la base temática del modo Banco. La campaña de SQLQuest ordena el aprendizaje SQL y DBA de forma progresiva; los 12 retos del curso son el proyecto final de referencia.",
            "Tablas del esquema", "sucursales · clientes_banco · cuentas\ntransacciones · prestamos", true,
            new[] { C("01", "Infraestructura", "El esquema tiene cinco tablas: sucursales, clientes_banco, cuentas, transacciones y prestamos."), C("02", "Datos de práctica", "3 sucursales, 12 clientes, entre 1 y 3 cuentas por cliente, 300 movimientos y 8 préstamos."), C("03", "Analítica", "Saldos por sucursal, morosidad, transacciones por mes, top de clientes y operaciones por sucursal."), C("04", "Transferencias", "Validar cuentas y saldo; débito, crédito y asientos deben confirmarse juntos."), C("05", "Rendimiento", "Crear índice sobre un filtro frecuente y comparar el plan antes y después."), C("06", "Aplicación", "SQLAlchemy para modelos y transacciones; API PHP PDO con parámetros y respuestas JSON."), C("07", "Evaluación", "Rúbrica de 100 puntos; aprobado desde 55 y destacado desde 80.") },
            new[] { C("Día 1", "Preparar y explorar", "Genera banco.db, revisa el esquema y resuelve los retos 1–3."), C("Día 2", "Analítica", "Resuelve los retos 4, 5, 6 y 11."), C("Día 3", "Integridad y rendimiento", "Resuelve la transferencia del reto 7 y el índice/EXPLAIN del reto 8."), C("Día 4", "ORM", "Resuelve los retos 9 y 10 y compara sus resultados con SQL."), C("Día 5", "API y entrega", "Resuelve el reto 12, documenta decisiones y repasa el checklist de seguridad.") },
            new[] { C("12 retos", "Enunciado del proyecto final", "Saldos por sucursal; morosos; transacciones mensuales; top clientes; depósitos/retiros; cuentas bloqueadas; transferencia segura; índice/EXPLAIN; ORM de tres tablas; transferencia ORM; informe de riesgo; mini API PDO segura."), C("Rúbrica", "Rúbrica de evaluación", "SQL 30 · transferencia 25 · ORM 15 · índices/EXPLAIN 10 · API segura 15 · calidad 5 puntos. El curso fija aprobado en 55 y destacado en 80+."), C("Comparación", "Autocorrección", "El proyecto interactivo del curso sirve como corrector final; primero intenta resolver cada reto sin mirar las soluciones.") }));

        list.Add(Module("09", "etapa:postgres", "Etapa PostgreSQL: del primer psql al DBA de producción", "PostgreSQL DBA", "ETAPA 2 · SERVIDOR REAL",
            "Servidor PostgreSQL en un contenedor aislado. Conexión manual con psql, esquemas, tipos, JSONB, búsqueda de texto, PL/pgSQL, seguridad, particiones, copias con pg_dump y recuperación de caídas.",
            "Administrar un PostgreSQL real como en una empresa: diseñar, asegurar, optimizar, respaldar y restaurar.",
            "Al terminar se abre la etapa Redis y las misiones de modo Estudiante/Empresarial de PostgreSQL.",
            "Conexión manual", "psql -h 127.0.0.1 -p 55432 -U sqlquest -d sqlquest_lab\n\\dt\n\\d cuentas", true,
            new[] { C("01", "Conectar", "Host, puerto, usuario, base y contraseña: así abre sesión un DBA."), C("02", "Modelar", "Esquemas, tipos y restricciones."), C("03", "Consultar", "CTE, ventanas, JSONB, texto completo."), C("04", "Programar", "Funciones, procedimientos y triggers."), C("05", "Proteger", "Roles, GRANT y RLS."), C("06", "Operar", "Índices, mantenimiento, backups y recuperación.") },
            new[] { C("psql", "Cliente", "\\dt, \\d, \\di, \\du, \\conninfo."), C("pg_dump", "Copias", "Volcados SQL o formato custom y pg_restore.") },
            new[] { C("Clases", "Lecciones de la etapa", "Pulsa «Leer teoría completa» para leer todas las clases de las misiones PostgreSQL.") }));

        list.Add(Module("10", "etapa:redis", "Etapa Redis: memoria compartida del banco", "Redis en producción", "ETAPA 3 · CLAVE-VALOR",
            "Redis complementa a la base relacional: caché, sesiones, colas, rankings, límites de peticiones, locks distribuidos, streams y persistencia.",
            "Saber qué estructura de Redis usar en cada caso y qué datos NUNCA deben vivir solo en Redis.",
            "Al terminar se abre la etapa MySQL.",
            "Rate limiting", "INCR limite:ip:10.0.0.5\nEXPIRE limite:ip:10.0.0.5 60 NX", true,
            new[] { C("01", "Tipos", "String, hash, lista, set, sorted set, stream."), C("02", "Claves", "Convenciones objeto:id:campo."), C("03", "Patrones", "Cache-aside, colas fiables, idempotencia, locks."), C("04", "Operación", "TTL, persistencia RDB/AOF y eviction.") },
            new[] { C("redis-cli", "Cliente", "Conecta con -h -p -n."), C("TTL", "Caducidad", "EXPIRE, TTL, PERSIST.") },
            new[] { C("Clases", "Lecciones de la etapa", "Pulsa «Leer teoría completa» para leer todas las clases de las misiones Redis.") }));

        list.Add(Module("11", "etapa:mysql", "Etapa MySQL: la fintech adquirida", "MySQL DBA", "ETAPA 4 · SERVIDOR REAL",
            "MySQL 8.4 con InnoDB: diferencias con PostgreSQL, JSON, procedimientos, eventos, usuarios y roles, mysqldump y recuperación.",
            "Administrar MySQL en producción y saber traducir lo aprendido en PostgreSQL.",
            "Al terminar se abre la etapa de Scripting con el lenguaje Nexo.",
            "Conexión manual", "mysql -h 127.0.0.1 -P 53306 -u root -p sqlquest_lab\nSHOW TABLES;", true,
            new[] { C("01", "Motor", "InnoDB, transacciones y claves foráneas."), C("02", "SQL MySQL", "ON DUPLICATE KEY, JSON, columnas generadas."), C("03", "Programación", "Procedimientos, triggers y eventos."), C("04", "Operación", "Usuarios, mysqldump, binlog y recuperación.") },
            new[] { C("mysql", "Cliente", "SHOW, DESCRIBE, USE."), C("mysqldump", "Copias", "Volcado y restauración.") },
            new[] { C("Clases", "Lecciones de la etapa", "Pulsa «Leer teoría completa» para leer todas las clases de las misiones MySQL.") }));

        list.Add(Module("12", "etapa:scripting", "Etapa Scripting: el lenguaje Nexo, frameworks y ORM", "Nexo · programar con BD", "ETAPA 5 · DESARROLLO REAL",
            "Nexo es el lenguaje del juego: tipado dinámico con anotaciones opcionales, llaves y punto y coma como un lenguaje compilado, POO completa, módulos db, orm, redis, csv, forja y http.",
            "Entender cómo usan las bases de datos las aplicaciones reales: scripts de automatización, apps con framework, ORM, repoblación desde archivos y backends web bajo ataque.",
            "Cuatro sub-etapas: 1 scripts y memoria persistente · 2 apps y framework Forja · 3 ORM · 4 la web del banco.",
            "Nexo", "use db;\nlet c = db.conectar(\"sqlite://banco.db\");\nfor fila in c.consultar(\"SELECT nombre FROM clientes\") {\n    print(fila[\"nombre\"]);\n}", true,
            new[] { C("01", "Persistencia", "Las variables mueren con el programa; archivos y bases de datos sobreviven."), C("02", "Framework", "Forja: modelos, controladores, rutas, migraciones y semillas."), C("03", "ORM", "Clases que se convierten en SQL: ver siempre el SQL generado."), C("04", "Web", "Inyección SQL, caché, límites, múltiples BD y caídas.") },
            new[] { C("REFERENCIA", "Lenguaje", "Sintaxis completa y biblioteca estándar en «Leer teoría completa».") },
            new[] { C("Clases", "Referencia + lecciones", "La teoría completa incluye la referencia del lenguaje y las clases de las misiones.") }));

        return list;
    }

    /// <summary>Documento generado para las etapas nuevas: clases de sus misiones (y referencia Nexo).</summary>
    private string DocumentoDeEtapa(string etapa)
    {
        var sb = new System.Text.StringBuilder();
        if (etapa == "scripting")
        {
            var refe = Path.Combine(AppContext.BaseDirectory, "Docs", "REFERENCIA_NEXO.md");
            if (File.Exists(refe)) sb.AppendLine(File.ReadAllText(refe)).AppendLine();
        }
        foreach (var m in _main.Misiones.DeEtapa(etapa))
        {
            if (m.Clase is null) continue;
            sb.AppendLine("# " + m.Titulo);
            sb.AppendLine(m.Clase.Contenido.Replace("\r", ""));
            sb.AppendLine();
        }
        return sb.Length == 0 ? "# Sin clases todavía\nEsta etapa aún no tiene lecciones instaladas." : sb.ToString();
    }

    private static GuideModuleViewModel Module(string code, string directory, string title, string shortTitle,
        string area, string summary, string objective, string bankConnection, string exampleCaption,
        string exampleCode, bool hasTasks, GuideCardViewModel[] route, GuideCardViewModel[] concepts,
        GuideCardViewModel[] practices)
    {
        var module = new GuideModuleViewModel(code, directory, title, shortTitle, area, summary,
            objective, bankConnection, exampleCaption, exampleCode, hasTasks);
        foreach (var item in route) module.Route.Add(item);
        foreach (var item in concepts) module.Concepts.Add(item);
        foreach (var item in practices) module.Practices.Add(item);
        return module;
    }

    private static GuideCardViewModel C(string number, string title, string description) =>
        new(number, title, description);
}
