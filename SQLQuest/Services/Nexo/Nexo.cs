// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Data.Common;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Text;
using SQLQuest.Services.Redis;

namespace SQLQuest.Services.Nexo;

/// <summary>
/// Configuración que el juego (anfitrión) entrega al intérprete de Nexo para una ejecución.
/// </summary>
public sealed class NexoHost
{
    /// <summary>Carpeta de la misión. <c>fs</c> y las bases SQLite (<c>sqlite://banco.db</c>) son relativas a ella; nada puede salir de aquí.</summary>
    public string RaizSandbox { get; init; } = "";

    /// <summary>Características desbloqueadas (ver <see cref="NexoCaracteristicas.Todas"/>). <c>null</c> = todo permitido.</summary>
    public HashSet<string>? Permitidos { get; init; }

    /// <summary>Fábrica del servidor Redis para el módulo <c>redis</c> y los middlewares de Forja. Por defecto, <see cref="RedisEmulador"/>. El backend creado se libera al terminar.</summary>
    public Func<IRedisBackend>? Redis { get; init; }

    /// <summary>Conexiones con nombre: nombre → URL (<c>"principal"</c>, <c>"replica"</c>...). Se usan con <c>db.principal()</c> y <c>db.nombrada("replica")</c>.</summary>
    public Dictionary<string, string> Conexiones { get; } = new();

    /// <summary>Nombres de conexiones que simulan un servidor caído: conectar lanza <c>ErrorConexion("servidor no responde")</c>.</summary>
    public HashSet<string> ConexionesCaidas { get; } = new();

    /// <summary>Valores que devolverá <c>input()</c>, en orden (si se acaban, devuelve "").</summary>
    public Queue<string> Entrada { get; } = new();

    /// <summary>Presupuesto de pasos de ejecución; al superarlo se aborta con ErrorLimite ("posible bucle infinito").</summary>
    public int LimitePasos { get; init; } = 5_000_000;

    /// <summary>Semilla de <c>mates.aleatorio</c> para resultados reproducibles (null = aleatorio).</summary>
    public int? Semilla { get; init; }

    /// <summary>
    /// Opcional: fábrica de la conexión por defecto que devuelve <c>db.principal()</c> (tiene prioridad sobre <c>Conexiones["principal"]</c>).
    /// Si la conexión llega ya abierta, el intérprete no la cierra; si llega cerrada, la abre y la cierra al terminar.
    /// </summary>
    public Func<DbConnection>? ConexionPorDefecto { get; init; }

    /// <summary>Máximo de llamadas anidadas antes de lanzar ErrorRecursion.</summary>
    public int ProfundidadMaxima { get; init; } = 400;

    /// <summary>Máximo de caracteres de salida (el resto se trunca).</summary>
    public int LimiteSalida { get; init; } = 200_000;

    /// <summary>Permite cancelar la ejecución desde el juego (botón «Detener»).</summary>
    public CancellationToken Cancelacion { get; init; }

    /// <summary>Opcional: se invoca con cada fragmento de salida (para mostrarla en vivo). Puede llamarse desde otro hilo.</summary>
    public Action<string>? AlEscribir { get; init; }

    /// <summary>Hosts permitidos para PostgreSQL/MySQL (por seguridad solo la máquina local).</summary>
    public HashSet<string> HostsPermitidos { get; } = new(StringComparer.OrdinalIgnoreCase) { "127.0.0.1", "localhost", "::1" };

    /// <summary>
    /// Usuarios con los que un programa puede entrar en PostgreSQL/MySQL: solo el de Nexo, sin privilegios.
    /// La clave del administrador es fija y conocida; sin esta lista, un script podría escribir su URL a mano
    /// y recuperar el superusuario (COPY … TO PROGRAM, INTO OUTFILE…). null = cualquiera (solo pruebas).
    /// </summary>
    public HashSet<string>? UsuariosBdPermitidos { get; init; } = new(StringComparer.Ordinal) { SQLQuest.Services.Sandbox.SandboxManager.UsuarioNexo };
}

/// <summary>Error detectado al analizar o ejecutar código Nexo.</summary>
public sealed class NexoErrorInfo
{
    /// <summary>Línea (1 = primera). 0 si no se conoce.</summary>
    public int Linea { get; init; }
    /// <summary>Columna (1 = primera). 0 si no se conoce.</summary>
    public int Columna { get; init; }
    /// <summary>Mensaje en español (sin el tipo).</summary>
    public string Mensaje { get; init; } = "";
    /// <summary>Archivo donde ocurrió (relativo al proyecto, p. ej. "app/modelos/Cuenta.nx").</summary>
    public string Archivo { get; init; } = "";
    /// <summary>Tipo de error: ErrorSintaxis, ErrorBloqueo, ErrorValor, ErrorDB, ErrorLimite...</summary>
    public string Tipo { get; init; } = "Error";
    /// <summary>Traza corta de llamadas (una línea por marco), o null.</summary>
    public string? Traza { get; init; }

    /// <summary>Texto completo listo para mostrar en la consola del juego.</summary>
    public string Descripcion =>
        $"{Tipo} en {Archivo}, línea {Linea}: {Mensaje}" + (string.IsNullOrEmpty(Traza) ? "" : "\n" + Traza);

    public override string ToString() => Descripcion;
}

/// <summary>Resultado de una ejecución.</summary>
public sealed class NexoResultado
{
    /// <summary>true si terminó sin errores no capturados.</summary>
    public bool Exito { get; set; }
    /// <summary>Todo lo que el programa imprimió.</summary>
    public string Salida { get; set; } = "";
    /// <summary>Errores (normalmente 0 o 1 en ejecución; puede haber varios de desbloqueo).</summary>
    public List<NexoErrorInfo> Errores { get; set; } = new();
    /// <summary>Cada sentencia SQL ejecutada por <c>db</c> u <c>orm</c>, en orden (para mostrarla al jugador).</summary>
    public List<string> SqlEjecutado { get; set; } = new();
    /// <summary>Tiempo total de ejecución.</summary>
    public TimeSpan Duracion { get; set; }
}

/// <summary>Una característica desbloqueable del lenguaje.</summary>
/// <param name="Id">Identificador (p. ej. "class", "db").</param>
/// <param name="Tipo">"palabra" (palabra clave) o "modulo" (módulo de la biblioteca).</param>
/// <param name="Descripcion">Descripción corta en español.</param>
public sealed record NexoCaracteristica(string Id, string Tipo, string Descripcion);

/// <summary>Catálogo de características desbloqueables (para el panel de documentación del juego).</summary>
public static class NexoCaracteristicas
{
    public static readonly IReadOnlyList<NexoCaracteristica> Todas = new List<NexoCaracteristica>
    {
        new("class", "palabra", "Clases y objetos: class, campos, métodos, __init, pub/priv."),
        new("interface", "palabra", "Interfaces (contratos de métodos) e «implements»."),
        new("extends", "palabra", "Herencia entre clases con «extends» y «super»."),
        new("try", "palabra", "Manejo de errores: try / catch / finally y throw."),
        new("match", "palabra", "Expresión «match» para elegir entre varios casos."),
        new("lambda", "palabra", "Funciones anónimas fn(x) => ... y closures."),
        new("const", "palabra", "Constantes con «const» que no se pueden reasignar."),
        new("static", "palabra", "Campos y métodos estáticos (de la clase, no del objeto)."),
        new("db", "modulo", "Conexión a bases de datos SQLite, PostgreSQL y MySQL con SQL y parámetros."),
        new("fs", "modulo", "Archivos: leer y escribir en la carpeta de la misión (memoria persistente)."),
        new("json", "modulo", "Convertir datos a texto JSON y viceversa."),
        new("csv", "modulo", "Leer y escribir archivos CSV (tablas en texto)."),
        new("tiempo", "modulo", "Fecha y hora actual, marcas de tiempo y pausas."),
        new("mates", "modulo", "Funciones matemáticas y números aleatorios."),
        new("redis", "modulo", "Caché y estructuras en memoria con Redis."),
        new("orm", "modulo", "ORM Active Record: tablas como clases (Modelo) sin escribir SQL a mano."),
        new("forja", "modulo", "Framework web Forja: rutas, controladores, middlewares, migraciones y comandos."),
        new("http", "modulo", "Tipos Solicitud/Respuesta HTTP usados por Forja."),
        new("seguridad", "modulo", "Hash de contraseñas, escapado de HTML y validación de entradas."),
        new("log", "modulo", "Registro de mensajes con niveles [INFO], [AVISO], [ERROR]."),
        new("entorno", "modulo", "Configuración y secretos desde el archivo .env (entorno.requerir, entorno.obtener)."),
    };

    /// <summary>Descripción de una característica por id, o null.</summary>
    public static string? Descripcion(string id) => Todas.FirstOrDefault(c => c.Id == id)?.Descripcion;

    /// <summary>Mensaje estándar cuando se usa algo bloqueado.</summary>
    public static string MensajeBloqueo(string id) => $"Aún no has desbloqueado «{id}». Completa más misiones para usarlo.";
}

/// <summary>Punto de entrada del intérprete para el juego.</summary>
public static class Nexo
{
    /// <summary>Ejecuta un único archivo de código. Los <c>use app.x.Y</c> se resuelven desde <see cref="NexoHost.RaizSandbox"/>.</summary>
    public static NexoResultado EjecutarCodigo(string codigo, NexoHost host, string nombreArchivo = "main.nx")
    {
        var it = new Interprete(host, string.IsNullOrWhiteSpace(host.RaizSandbox) ? null : host.RaizSandbox);
        return Correr(it, i =>
        {
            var prog = Parser.Analizar(codigo, nombreArchivo);
            VerificarPermisos(prog, host.Permitidos);
            var mod = new NxModulo(Path.GetFileNameWithoutExtension(nombreArchivo)) { Cargando = true };
            i.RegistrarModuloArchivo(nombreArchivo, mod);
            i.EjecutarModulo(prog, mod);
            mod.Cargando = false;
        }, liberar: true, permitidos: host.Permitidos);
    }

    /// <summary>
    /// Ejecuta un proyecto (carpeta con varios .nx). <paramref name="archivoEntrada"/> es relativo a la raíz (p. ej. "main.nx").
    /// <c>use app.modelos.Cuenta;</c> carga «app/modelos/Cuenta.nx». Si <see cref="NexoHost.RaizSandbox"/> está vacío se usa la raíz del proyecto.
    /// </summary>
    public static NexoResultado EjecutarProyecto(string raizProyecto, string archivoEntrada, NexoHost host)
    {
        var it = new Interprete(host, raizProyecto);
        return Correr(it, i => i.CargarArchivo(archivoEntrada.Replace('\\', '/')), liberar: true, permitidos: host.Permitidos);
    }

    /// <summary>Solo analiza (sintaxis + desbloqueos) sin ejecutar: para diagnósticos en vivo en el editor.</summary>
    public static List<NexoErrorInfo> Analizar(string codigo, HashSet<string>? permitidos, string nombreArchivo = "main.nx")
    {
        try
        {
            var prog = EnHilo(() => Parser.Analizar(codigo, nombreArchivo));
            return ErroresPermiso(prog, permitidos);
        }
        catch (NexoSintaxisError e)
        {
            return new List<NexoErrorInfo> { new() { Linea = e.Linea, Columna = e.Columna, Mensaje = e.Mensaje, Archivo = e.Archivo, Tipo = EsBloqueo(e) ? "ErrorBloqueo" : "ErrorSintaxis" } };
        }
    }

    private static bool EsBloqueo(NexoSintaxisError e) => e.Mensaje.StartsWith("Aún no has desbloqueado", StringComparison.Ordinal);

    internal static List<NexoErrorInfo> ErroresPermiso(Programa prog, HashSet<string>? permitidos)
    {
        var l = new List<NexoErrorInfo>();
        if (permitidos == null) return l;
        var vistos = new HashSet<(string, int)>();
        foreach (var (id, linea, col) in prog.Usos)
        {
            if (permitidos.Contains(id) || !vistos.Add((id, linea))) continue;
            l.Add(new NexoErrorInfo { Linea = linea, Columna = col, Archivo = prog.Archivo, Mensaje = NexoCaracteristicas.MensajeBloqueo(id), Tipo = "ErrorBloqueo" });
        }
        return l;
    }

    /// <summary>Lanza NexoSintaxisError con el primer uso de una característica bloqueada.</summary>
    internal static void VerificarPermisos(Programa prog, HashSet<string>? permitidos)
    {
        var errores = ErroresPermiso(prog, permitidos);
        if (errores.Count > 0)
        {
            var e = errores[0];
            throw new NexoSintaxisError(e.Mensaje, e.Linea, e.Columna, e.Archivo);
        }
    }

    internal static NexoResultado Correr(Interprete it, Action<Interprete> accion, bool liberar, HashSet<string>? permitidos)
    {
        var sw = Stopwatch.StartNew();
        var res = new NexoResultado();
        int sqlInicio = it.SqlEjecutado.Count;
        try
        {
            it.ReiniciarPasos();
            EnHilo(() => { accion(it); return 0; });
            res.Exito = true;
        }
        catch (Exception ex)
        {
            res.Errores.Add(InfoDe(ex, it));
        }
        finally
        {
            if (liberar) it.Liberar();
        }
        res.Salida = it.Salida.ToString();
        res.SqlEjecutado = it.SqlEjecutado.Skip(sqlInicio).ToList();
        res.Duracion = sw.Elapsed;
        return res;
    }

    internal static NexoErrorInfo InfoDe(Exception ex, Interprete it)
    {
        switch (ex)
        {
            case NexoError ne:
                return new NexoErrorInfo
                {
                    Tipo = ne.Tipo, Mensaje = ne.Mensaje, Linea = ne.Linea, Archivo = ne.Archivo,
                    Traza = ne.Traza.Count > 0 ? string.Join("\n", ne.Traza.Select(t => "  " + t)) : null,
                };
            case NexoSintaxisError se:
                return new NexoErrorInfo { Tipo = EsBloqueo(se) ? "ErrorBloqueo" : "ErrorSintaxis", Mensaje = se.Mensaje, Linea = se.Linea, Columna = se.Columna, Archivo = se.Archivo };
            case NexoAbortar ab:
                return new NexoErrorInfo
                {
                    // los abortos lanzados desde código sin intérprete (p. ej. Ops.Iguales) no traen posición
                    Tipo = ab.Tipo, Mensaje = ab.Message,
                    Linea = ab.Linea > 0 ? ab.Linea : it.Actual.Linea,
                    Archivo = ab.Linea > 0 ? ab.Archivo : it.Actual.Archivo,
                    Traza = string.Join("\n", ab.Traza.Select(t => "  " + t)),
                };
            case FlujoEnMatch:
                return new NexoErrorInfo { Tipo = "ErrorSintaxis", Mensaje = "«break»/«continue» dentro de un match usado como expresión.", Linea = it.Actual.Linea, Archivo = it.Actual.Archivo };
            default:
                return new NexoErrorInfo { Tipo = "ErrorInterno", Mensaje = "Error interno del intérprete: " + ex.Message, Linea = it.Actual.Linea, Archivo = it.Actual.Archivo };
        }
    }

    /// <summary>Ejecuta en un hilo con pila grande (permite recursión profunda sin desbordar la pila del juego).</summary>
    internal static T EnHilo<T>(Func<T> f)
    {
        T r = default!;
        Exception? error = null;
        var hilo = new Thread(() =>
        {
            try { r = f(); }
            catch (Exception e) { error = e; }
        }, 256 * 1024 * 1024) { IsBackground = true, Name = "Nexo" };
        hilo.Start();
        hilo.Join();
        if (error != null) ExceptionDispatchInfo.Capture(error).Throw();
        return r;
    }
}
