// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace SQLQuest.Models;

/// <summary>
/// Incidente de una misión de Scripting (desde mitad de la sub-etapa 3): la jefa de seguridad (o el jefe de guardia)
/// da la alarma sin decir dónde está el fallo; el jugador investiga los logs y el tráfico y parchea.
/// </summary>
public class IncidenteMision
{
    /// <summary>"ciberataque" o "evento" (caída, borrado masivo, base lenta…).</summary>
    public string Tipo { get; set; } = "ciberataque";
    public string Codigo { get; set; } = "INC";
    public string Severidad { get; set; } = "ALTA";
    /// <summary>Quién da la alarma ("la jefa de seguridad", "el jefe de guardia de sistemas"…).</summary>
    public string Quien { get; set; } = "la jefa de seguridad";
    /// <summary>Lo que dice al abrir la misión.</summary>
    public string Alerta { get; set; } = string.Empty;
    /// <summary>Líneas de tráfico/log que aparecen en la terminal como «en directo».</summary>
    public List<string> Trafico { get; set; } = new();
    /// <summary>Lo que dice cuando el jugador lo resuelve.</summary>
    public string Cierre { get; set; } = string.Empty;
    public bool EsCiberataque => Tipo == "ciberataque";
}

/// <summary>Un objetivo verificable de una mision. Dos tipos:
/// - "consulta": el resultado del ultimo SELECT del jugador debe coincidir con FilasEsperadas.
/// - "verificacion": se ejecuta CheckSql (oculto) contra la base y debe coincidir con FilasEsperadas.
/// </summary>
public class MissionObjective
{
    public string Descripcion { get; set; } = string.Empty;
    public string Tipo { get; set; } = "verificacion";
    public string CheckSql { get; set; } = string.Empty;
    public List<List<string>> FilasEsperadas { get; set; } = new();
    public bool OrdenExacto { get; set; }

    public bool EsConsulta => Tipo == "consulta";

    /// <summary>"salida": el texto que imprime el programa Nexo debe contener cada celda esperada.</summary>
    public bool EsSalida => Tipo == "salida";

    /// <summary>"consola": se ejecuta CheckSql como comando de la consola del juego y su salida debe contener cada celda.</summary>
    public bool EsConsola => Tipo == "consola";

    /// <summary>"http": el simulador envía Peticion a la app Forja del jugador.</summary>
    public bool EsHttp => Tipo == "http";

    /// <summary>
    /// "pagina": se pide <see cref="Peticion"/> a la app Forja y se comprueba el HTML: <see cref="Contiene"/>,
    /// <see cref="NoContiene"/> y, opcionalmente, <see cref="Selector"/> con <see cref="Cantidad"/>, <see cref="Minimo"/> o <see cref="Texto"/>.
    /// </summary>
    public bool EsPagina => Tipo == "pagina";

    /// <summary>Objetivos que envían una petición a la app Forja ("http" y "pagina").</summary>
    public bool EsPeticion => EsHttp || EsPagina;

    /// <summary>Petición simulada para objetivos "http" y "pagina" (etapa web).</summary>
    public PeticionSimulada? Peticion { get; set; }

    /// <summary>"pagina": textos que deben aparecer en el HTML, tal cual (sin normalizar: «&amp;lt;b&amp;gt;» no es «&lt;b&gt;»).</summary>
    public List<string> Contiene { get; set; } = new();

    /// <summary>"pagina": textos que NO deben aparecer en el HTML (p. ej. «&lt;script&gt;» sin escapar).</summary>
    public List<string> NoContiene { get; set; } = new();

    /// <summary>"pagina": selector CSS sencillo (etiqueta, .clase, #id, [atributo=valor], descendiente y «&gt;»).</summary>
    public string Selector { get; set; } = string.Empty;

    /// <summary>"pagina": número exacto de elementos que casan con <see cref="Selector"/>.</summary>
    public int? Cantidad { get; set; }

    /// <summary>"pagina": número mínimo de elementos que casan con <see cref="Selector"/>.</summary>
    public int? Minimo { get; set; }

    /// <summary>"pagina": texto que debe tener alguno de los elementos del <see cref="Selector"/>.</summary>
    public string Texto { get; set; } = string.Empty;

    /// <summary>Estado HTTP esperado en objetivos "http" (las celdas de FilasEsperadas deben aparecer en el cuerpo).</summary>
    public int EstadoEsperado { get; set; } = 200;

    /// <summary>Si true, el texto de FilasEsperadas NO debe aparecer (p.ej. datos filtrados por inyección).</summary>
    public bool Negado { get; set; }

    /// <summary>"archivo": el archivo <see cref="Archivo"/> del proyecto debe contener (o, con Negado, NO contener) cada celda.</summary>
    public bool EsArchivo => Tipo == "archivo";

    /// <summary>Ruta relativa al proyecto para objetivos "archivo".</summary>
    public string Archivo { get; set; } = string.Empty;

    /// <summary>CheckSql alternativo cuando la misión corre en PostgreSQL / MySQL (si el traducido automáticamente no vale).</summary>
    public string CheckSqlPostgres { get; set; } = string.Empty;
    public string CheckSqlMysql { get; set; } = string.Empty;

    /// <summary>Objetivo que solo existe si la misión corre en ese motor ("sqlite", "postgres", "mysql"); vacío = siempre.</summary>
    public string SoloMotor { get; set; } = string.Empty;

    // ---- trabajo en equipo (misiones de Nexo con repositorio y producción) ----

    /// <summary>"git": estado del repositorio simulado (<see cref="Limpio"/>, <see cref="Subido"/>, <see cref="NoEnHistorial"/>…).</summary>
    public bool EsGit => Tipo == "git";

    /// <summary>"despliegue": producción en línea y, si hay <see cref="Peticion"/>, su respuesta (estado y filas_esperadas en el cuerpo).</summary>
    public bool EsDespliegue => Tipo == "despliegue";

    /// <summary>"servidor": estado del servidor de producción (<see cref="EnLinea"/>, <see cref="IpBloqueada"/>, <see cref="SecretoRotado"/>).</summary>
    public bool EsServidor => Tipo == "servidor";

    /// <summary>Objetivos que se comprueban contra el repositorio o producción, no contra la app de desarrollo.</summary>
    public bool EsEquipo => EsGit || EsDespliegue || EsServidor;

    /// <summary>"git": sin cambios pendientes de commit (archivos sin seguimiento aparte).</summary>
    public bool Limpio { get; set; }
    /// <summary>"git": todos tus commits están subidos (git push).</summary>
    public bool Subido { get; set; }
    /// <summary>"git": ya has bajado los commits de tus compañeros (git pull).</summary>
    public bool SinPendientes { get; set; }
    /// <summary>"git": commits tuyos como mínimo (hechos en esta misión).</summary>
    public int? CommitsMinimos { get; set; }
    /// <summary>"git": alguno de tus commits tiene este texto en el mensaje (sin distinguir mayúsculas).</summary>
    public string MensajeContiene { get; set; } = string.Empty;
    /// <summary>"git": estos archivos no están en ningún commit de la historia actual (p. ej. .env).</summary>
    public List<string> NoEnHistorial { get; set; } = new();
    /// <summary>"git": estos archivos no están en el último commit (dejaron de estar en el repositorio).</summary>
    public List<string> NoEnHead { get; set; } = new();
    /// <summary>"servidor"/"despliegue": producción en línea (pasa la comprobación de salud).</summary>
    public bool EnLinea { get; set; }
    /// <summary>"despliegue": producción ejecuta tu último commit subido.</summary>
    public bool DesplegadoUltimo { get; set; }
    /// <summary>"servidor": IPs bloqueadas en el firewall de producción.</summary>
    public List<string> IpBloqueada { get; set; } = new();
    /// <summary>"servidor": secretos del .env de producción que se han rotado (secretos rotar CLAVE).</summary>
    public List<string> SecretoRotado { get; set; } = new();
}

/// <summary>Petición HTTP simulada que el juego envía al backend Forja del jugador.</summary>
public class PeticionSimulada
{
    public string Metodo { get; set; } = "GET";
    public string Ruta { get; set; } = "/";
    public Dictionary<string, string> Cuerpo { get; set; } = new();
    public Dictionary<string, string> Cabeceras { get; set; } = new();
    public string Ip { get; set; } = "10.0.0.1";
    /// <summary>Repeticiones (para pruebas de carga / limitación de peticiones).</summary>
    public int Repetir { get; set; } = 1;
}

/// <summary>Clase (lección) asociada a una misión, basada en los apuntes del curso.</summary>
public class ClaseMision
{
    public string Titulo { get; set; } = string.Empty;
    /// <summary>Carpeta del curso (LearningContent) relacionada, p.ej. "02_sql_intermedio".</summary>
    public string Modulo { get; set; } = string.Empty;
    /// <summary>Lección en Markdown sencillo (#, ##, -, ``` bloques de código).</summary>
    public string Contenido { get; set; } = string.Empty;
}

/// <summary>Entrada de la ayuda interactiva: pregunta frecuente con respuesta.</summary>
public class AyudaMision
{
    public string Pregunta { get; set; } = string.Empty;
    public string Respuesta { get; set; } = string.Empty;
}

// ======================================================================
//  MODO GUIADO: SQL paso a paso con huecos por completar
// ======================================================================

/// <summary>
/// Un paso del modo guiado. La plantilla es SQL real donde las partes que hay
/// que escribir van entre dobles corchetes: [[SELECT]] nombre [[FROM]] clientes;
/// Dentro del hueco se pueden dar alternativas validas separadas por | :
/// [[COMMIT|END]]. El jugador completa los huecos, el juego ejecuta el SQL
/// resultante contra la base real y valida los objetivos de la mision.
/// </summary>
public class PasoGuiado
{
    public string Titulo { get; set; } = string.Empty;
    public string Explicacion { get; set; } = string.Empty;
    public string Plantilla { get; set; } = string.Empty;
}

/// <summary>
/// Una mision del juego. Se juega en dos modos con las mismas misiones:
/// - Modo Empresa: SQL real sobre SQLite (consola IDE de base de datos).
/// - Modo Guiado: SQL real paso a paso, completando huecos (plug and play).
/// </summary>
public class Mission
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Historia { get; set; } = string.Empty;
    public string Briefing { get; set; } = string.Empty;
    public string SetupSql { get; set; } = string.Empty;
    public string SqlInicial { get; set; } = string.Empty;
    public int XpRecompensa { get; set; }
    public int MonedasRecompensa { get; set; }
    public List<string> Pistas { get; set; } = new();
    public string Solucion { get; set; } = string.Empty;
    public List<MissionObjective> Objetivos { get; set; } = new();

    /// <summary>Script opcional de carga masiva de datos para el modo Empresa (boton CARGAR).</summary>
    public string CargaSql { get; set; } = string.Empty;

    /// <summary>Pasos del modo Guiado (plantillas SQL con huecos).</summary>
    public List<PasoGuiado> Guiado { get; set; } = new();

    /// <summary>Motor requerido por la misión: sqlite (local) o postgres (DBA avanzado).</summary>
    public string Motor { get; set; } = "sqlite";

    public string Campana { get; set; } = "clasico";

    // ------------------------------------------------------------------
    //  Etapas (6.0): sqlite → postgres → redis → mysql → scripting
    // ------------------------------------------------------------------

    /// <summary>Etapa de la carrera: sqlite, postgres, redis, mysql o scripting.</summary>
    public string Etapa { get; set; } = "sqlite";

    /// <summary>Sub-etapa de scripting: 1 scripts/persistencia, 2 escritorio+framework, 3 ORM, 4 web.</summary>
    public int Subetapa { get; set; }

    /// <summary>tutorial, principal o desafio.</summary>
    public string TipoMision { get; set; } = "principal";

    /// <summary>Si true, el jugador debe conectarse a mano desde la consola (psql/mysql/redis-cli) antes de trabajar.</summary>
    public bool ConexionManual { get; set; }

    /// <summary>Lección de la misión.</summary>
    public ClaseMision? Clase { get; set; }

    /// <summary>Ayuda interactiva (preguntas y respuestas) además de las pistas.</summary>
    public List<AyudaMision> Ayuda { get; set; } = new();

    /// <summary>Conceptos/palabras clave para buscar documentación relacionada.</summary>
    public List<string> Conceptos { get; set; } = new();

    /// <summary>Ejemplo de código real (Python, PHP, JS...) que muestra cómo se usa esto fuera del juego.</summary>
    public string EjemploReal { get; set; } = string.Empty;

    /// <summary>Lenguaje del ejemplo real (python, php, javascript, nexo...).</summary>
    public string EjemploLenguaje { get; set; } = string.Empty;

    // ---- Scripting (Nexo) ----

    /// <summary>Archivos iniciales del proyecto Nexo (ruta → contenido).</summary>
    public Dictionary<string, string> Archivos { get; set; } = new();

    /// <summary>Archivos de la solución oficial (ruta → contenido); se superponen a Archivos.</summary>
    public Dictionary<string, string> SolucionArchivos { get; set; } = new();

    /// <summary>Archivo de entrada del proyecto Nexo.</summary>
    public string Entrada { get; set; } = "main.nx";

    /// <summary>Características Nexo permitidas en esta misión (palabras clave y módulos). Vacío = todas.</summary>
    public List<string> Permitidos { get; set; } = new();

    /// <summary>Características que esta misión desbloquea al completarse (para mostrarlo al jugador).</summary>
    public List<string> Desbloquea { get; set; } = new();

    /// <summary>Conexiones con nombre para Nexo (principal, replica...) → URL; sqlite:// relativo al sandbox.</summary>
    public Dictionary<string, string> Conexiones { get; set; } = new();

    /// <summary>Conexiones que simulan un servidor caído.</summary>
    public List<string> ConexionesCaidas { get; set; } = new();

    /// <summary>Valores para input() del programa.</summary>
    public List<string> EntradaEstandar { get; set; } = new();

    /// <summary>Comandos de consola de la solución (backups, restauraciones...) que se ejecutan antes que Solucion.</summary>
    public List<string> SolucionConsola { get; set; } = new();

    /// <summary>Archivos que cambian según el motor del proyecto (postgres / mysql → ruta → contenido); se superponen a Archivos.</summary>
    public Dictionary<string, Dictionary<string, string>> ArchivosPorMotor { get; set; } = new();

    /// <summary>Como <see cref="ArchivosPorMotor"/> pero para la solución oficial.</summary>
    public Dictionary<string, Dictionary<string, string>> SolucionArchivosPorMotor { get; set; } = new();

    /// <summary>Posición dentro de su sub-etapa (para intercalar misiones nuevas); null = el id.</summary>
    public double? Orden { get; set; }

    /// <summary>Repositorio git simulado del proyecto (commits iniciales y de compañeros); null = sin repositorio (hasta «git init»).</summary>
    public RepositorioMision? Repositorio { get; set; }

    /// <summary>Servidor de producción de la misión (versión desplegada, caída inicial, tráfico); null = sin producción hasta el primer despliegue.</summary>
    public ProduccionMision? Produccion { get; set; }

    /// <summary>Tickets de la bandeja (quién lo pide, prioridad y plazo).</summary>
    public List<TicketMision> Tickets { get; set; } = new();

    /// <summary>
    /// Proyecto compartido de la campaña (p. ej. "bancomax"): las misiones con el mismo proyecto trabajan sobre la
    /// misma carpeta y la misma historia de git. Vacío = carpeta propia de la misión.
    /// </summary>
    public string Proyecto { get; set; } = string.Empty;

    /// <summary>"sqlite": la base de la misión es SQLite aunque sea de la sub-etapa 3 o 4 (vacío = la de su sub-etapa).</summary>
    public string MotorNexo { get; set; } = string.Empty;

    /// <summary>Misión del mapa de red de retos: id del servidor (empresa de ficción) al que pertenece. Vacío = misión normal.</summary>
    public string ServidorRed { get; set; } = string.Empty;
    public bool EsDeRed => ServidorRed.Length > 0;

    /// <summary>Dificultad de 1 a 5 estrellas (retos de red y eventos). 0 = sin indicar.</summary>
    public int Dificultad { get; set; }

    /// <summary>Incidente sorpresa (ciberataque o evento de empresa) que dispara esta misión; null = misión normal.</summary>
    public IncidenteMision? Incidente { get; set; }
    public bool EsIncidente => Incidente is not null;

    public bool EsTutorial => TipoMision == "tutorial";
    public bool EsDesafio => TipoMision == "desafio";
    public bool EsScripting => Etapa == "scripting";
    public bool Aleatoria { get; set; }
    public bool JefeFinal { get; set; }
    public bool EsJefeFinal => JefeFinal || (Campana == "clasico" && Id == 8);
    /// <summary>Modo Banco: el encargo deja usar todos los bloques SQL (jefe final y último contrato).</summary>
    public bool CatalogoCompleto { get; set; }

    /// <summary>True para misiones de las etapas nuevas (no la campaña clásica/banco).</summary>
    public bool EsDeEtapa => Campana == "etapa";
}

/// <summary>
/// Banco de misiones cargado desde el recurso embebido "SQLQuest.Data.Missions.json".
/// </summary>
public class MissionBank
{
    private const string NombreRecurso = "SQLQuest.Data.Missions.json";

    internal static readonly JsonSerializerOptions OpcionesJson = new()
    {
        // CAUSA DEL BUG "la validacion no hace nada": el JSON usa claves
        // snake_case ("setup_sql", "check_sql", "filas_esperadas"...) y el
        // modelo tiene propiedades PascalCase. Sin esta politica esas claves
        // no se mapeaban: la base arrancaba vacia, los objetivos no tenian
        // filas esperadas ni SQL de comprobacion y ninguno se cumplia nunca.
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    public List<Mission> Misiones { get; private set; } = new();

    /// <summary>
    /// {{CLAVE}} en enunciados, pistas, setup y objetivos = contraseña de los servidores de esta instalación.
    /// Solo admite letras, números y _ . - (CredencialesServidores.Validar): no necesita escaparse en el JSON.
    /// </summary>
    private static string ConClave(string json) => json.Replace("{{CLAVE}}", SQLQuest.Services.Sandbox.SandboxManager.Clave);

    public static MissionBank Cargar()
    {
        var banco = new MissionBank();
        var assembly = Assembly.GetExecutingAssembly();

        using var stream = assembly.GetManifestResourceStream(NombreRecurso);
        if (stream is null)
        {
            throw new FileNotFoundException(
                $"No se encontró el recurso embebido '{NombreRecurso}'. " +
                "Verifica que Missions.json esté incluido como EmbeddedResource en el .csproj.");
        }

        using var reader = new StreamReader(stream);
        var json = ConClave(reader.ReadToEnd());

        var misiones = JsonSerializer.Deserialize<List<Mission>>(json, OpcionesJson) ?? new List<Mission>();

        // Etapas nuevas: un recurso por etapa (Data/Etapas/*.json).
        foreach (var recurso in assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith("SQLQuest.Data.Etapas.", StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
                     .OrderBy(n => n, StringComparer.Ordinal))
        {
            using var st = assembly.GetManifestResourceStream(recurso)!;
            using var rd = new StreamReader(st);
            var extra = JsonSerializer.Deserialize<List<Mission>>(ConClave(rd.ReadToEnd()), OpcionesJson) ?? new List<Mission>();
            foreach (var m in extra)
            {
                m.Campana = "etapa";
                if (misiones.Any(x => x.Id == m.Id))
                    throw new InvalidOperationException($"Id de misión duplicado {m.Id} en {recurso}.");
                misiones.Add(m);
            }
        }

        // Retos de red (sub-etapa 4): Data/Retos/<servidor>.json, fuera de la campaña y del entrenamiento
        foreach (var recurso in assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith("SQLQuest.Data.Retos.", StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal)
                                 && !n.EndsWith(".servidores.json", StringComparison.Ordinal))
                     .OrderBy(n => n, StringComparer.Ordinal))
        {
            using var st = assembly.GetManifestResourceStream(recurso)!;
            using var rd = new StreamReader(st);
            foreach (var m in JsonSerializer.Deserialize<List<Mission>>(ConClave(rd.ReadToEnd()), OpcionesJson) ?? new List<Mission>())
            {
                m.Campana = "red";
                if (misiones.Any(x => x.Id == m.Id))
                    throw new InvalidOperationException($"Id de misión duplicado {m.Id} en {recurso}.");
                misiones.Add(m);
            }
        }

        banco.Misiones = misiones.OrderBy(m => m.Id).ToList();

        if (banco.Misiones.Count == 0)
        {
            throw new InvalidOperationException(
                "Missions.json se cargó pero no se pudo mapear ninguna misión. " +
                "Comprueba que las claves del JSON coinciden con las propiedades del modelo.");
        }

        var objetivosTotales = banco.Misiones.Sum(m => m.Objetivos.Count);
        if (objetivosTotales == 0)
        {
            throw new InvalidOperationException(
                "Missions.json no mapeó ningún objetivo (revisa 'objetivos' y 'filasEsperadas').");
        }

        // Red de seguridad: cualquier clave mal mapeada debe fallar AQUI, en voz
        // alta, y no convertirse en una validacion que "no hace nada".
        var descartadas = new List<Mission>();
        foreach (var m in banco.Misiones)
        {
            if (m.EsDeEtapa || m.EsDeRed)
            {
                // Una misión de etapa defectuosa se descarta (y se avisa) en vez de impedir arrancar el juego.
                var problema = ValidarEtapa(m);
                if (problema is not null)
                {
                    banco.Avisos.Add(problema);
                    descartadas.Add(m);
                    continue;
                }
                if (m.Guiado.Count == 0 && !m.EsScripting) m.Guiado = GuiadoAutomatico.Generar(m);
                continue;
            }
            if (m.XpRecompensa <= 0 || string.IsNullOrWhiteSpace(m.Solucion) || m.Guiado.Count == 0)
            {
                throw new InvalidOperationException(
                    $"La misión {m.Id} se cargó incompleta (xp_recompensa, solucion o guiado vacíos). " +
                    "Revisa que las claves de Missions.json coincidan con el modelo (snake_case).");
            }
            foreach (var o in m.Objetivos)
            {
                var sinCheck = !o.EsConsulta && string.IsNullOrWhiteSpace(o.CheckSql);
                var sinFilas = !o.EsConsulta && o.FilasEsperadas.Count == 0;
                if (sinCheck || sinFilas)
                {
                    throw new InvalidOperationException(
                        $"Un objetivo de la misión {m.Id} no tiene check_sql o filas_esperadas: '{o.Descripcion}'.");
                }
            }
        }

        if (descartadas.Count > 0)
            banco.Misiones = banco.Misiones.Except(descartadas).ToList();
        foreach (var a in banco.Avisos) System.Diagnostics.Debug.WriteLine("[SQLQuest] " + a);
        return banco;
    }

    /// <summary>Problemas que se encuentran al cargar (misiones de etapa descartadas). La pantalla de carga los muestra.</summary>
    public List<string> Avisos { get; } = new();

    /// <summary>
    /// Validación de una misión de etapa. La usan el juego al cargar y el verificador, para que
    /// ambos acepten y rechacen exactamente lo mismo. Devuelve null si es válida.
    /// </summary>
    public static string? ValidarEtapa(Mission m)
    {
        if (m.XpRecompensa <= 0)
            return $"La misión {m.Id} (etapa {m.Etapa}) no tiene xp_recompensa.";
        if (string.IsNullOrWhiteSpace(m.Solucion) && m.SolucionArchivos.Count == 0 && m.SolucionConsola.Count == 0)
            return $"La misión {m.Id} (etapa {m.Etapa}) no tiene solución (solucion, solucion_consola ni solucion_archivos).";
        if (m.Objetivos.Count == 0)
            return $"La misión {m.Id} (etapa {m.Etapa}) no tiene objetivos.";
        foreach (var o in m.Objetivos)
        {
            if (o.EsPeticion && o.Peticion is null)
                return $"Objetivo {o.Tipo} sin peticion en la misión {m.Id}: '{o.Descripcion}'.";
            if (o.EsPagina && o.Contiene.Count == 0 && o.NoContiene.Count == 0 && string.IsNullOrWhiteSpace(o.Selector))
                return $"Objetivo pagina sin contiene, no_contiene ni selector en la misión {m.Id}: '{o.Descripcion}'.";
            if ((o.Tipo == "verificacion" || o.EsConsola) && string.IsNullOrWhiteSpace(o.CheckSql))
                return $"Objetivo sin check_sql en la misión {m.Id}: '{o.Descripcion}'.";
            if (o.EsGit && !o.Limpio && !o.Subido && !o.SinPendientes && o.CommitsMinimos is null && o.MensajeContiene.Length == 0
                && o.NoEnHistorial.Count == 0 && o.NoEnHead.Count == 0)
                return $"Objetivo git sin condiciones en la misión {m.Id}: '{o.Descripcion}'.";
            if (o.EsServidor && !o.EnLinea && o.IpBloqueada.Count == 0 && o.SecretoRotado.Count == 0)
                return $"Objetivo servidor sin condiciones en la misión {m.Id}: '{o.Descripcion}'.";
            if (o.EsEquipo && m.Repositorio is null && m.Produccion is null && m.Proyecto.Length == 0)
                return $"Objetivo {o.Tipo} en la misión {m.Id} sin repositorio ni produccion: '{o.Descripcion}'.";
        }
        return null;
    }

    /// <summary>Misión de la campaña clásica o de una etapa; null si no existe.</summary>
    public Mission? DeNivel(int nivel) => Misiones.FirstOrDefault(m => m.Id == nivel && m.Campana != "banco");

    /// <summary>Misiones de una etapa en orden: tutoriales, principales y desafíos.</summary>
    public List<Mission> DeEtapa(string etapa) => Misiones
        .Where(m => m.EsDeEtapa && m.Etapa == etapa)
        .OrderBy(m => m.Subetapa)                  // Scripting: sub-etapa 1 → 4 (las demás etapas usan 0)
        .ThenBy(m => m.TipoMision == "tutorial" ? 0 : m.TipoMision == "principal" ? 1 : 2)
        .ThenBy(m => m.Orden ?? m.Id)
        .ToList();

    public Mission? DeNivel(int nivel, ModoJuego modo) => modo == ModoJuego.Banco
        ? Misiones.FirstOrDefault(m => m.Id == nivel && m.Campana == "banco")
        : DeNivel(nivel);

    public List<Mission> DeModo(ModoJuego modo) => modo == ModoJuego.Banco
        ? Misiones.Where(m => m.Campana == "banco").OrderBy(m => m.Aleatoria).ThenBy(m => m.Id).ToList()
        : Misiones.Where(m => m.Campana == "clasico").OrderBy(m => m.Id).ToList();

    public int ConteoObjetivos(int nivel) => DeNivel(nivel)?.Objetivos.Count ?? 0;

    public int XpDeNivel(int nivel) => DeNivel(nivel)?.XpRecompensa ?? 0;

    public int TotalMisiones => Misiones.Count;

    // ───────── campaña SQLite (clásica + Banco): posiciones calculadas a partir de los datos ─────────
    // Antes estaban escritas a mano en varias pantallas (Id - 100, Id - 122, «/22», «/12», ids 8/114/122…):
    // añadir o reordenar una misión rompía etiquetas y desbloqueos.

    public List<Mission> BancoPrincipales() => Misiones.Where(m => m.Campana == "banco" && !m.Aleatoria).OrderBy(m => m.Id).ToList();
    public List<Mission> BancoContratos() => Misiones.Where(m => m.Campana == "banco" && m.Aleatoria).OrderBy(m => m.Id).ToList();

    /// <summary>Posición (1..total) de una misión del modo Banco entre las principales o entre los contratos.</summary>
    public (int Numero, int Total) PosicionBanco(Mission m)
    {
        var lista = m.Aleatoria ? BancoContratos() : BancoPrincipales();
        return (lista.FindIndex(x => x.Id == m.Id) + 1, lista.Count);
    }

    /// <summary>Última misión de la campaña clásica (el modo Estudiante/Empresa de SQLite).</summary>
    public int UltimaClasica => Misiones.Where(m => m.Campana == "clasico").Select(m => m.Id).DefaultIfEmpty(0).Max();

    /// <summary>
    /// Misiones que cierran la etapa SQLite: los jefes finales (clásico y Banco) y la última misión principal del
    /// Banco que se juega en SQLite (las siguientes del Banco ya son PostgreSQL).
    /// </summary>
    public HashSet<int> CierresEtapaSqlite()
    {
        var ids = Misiones.Where(m => !m.EsDeEtapa && m.EsJefeFinal).Select(m => m.Id).ToHashSet();
        var ultimaSqlite = BancoPrincipales().LastOrDefault(m => string.IsNullOrEmpty(m.Motor) || m.Motor == "sqlite");
        if (ultimaSqlite is not null) ids.Add(ultimaSqlite.Id);
        return ids;
    }

    /// <summary>Etiqueta corta de una misión de la campaña SQLite para listas y títulos.</summary>
    public string EtiquetaSqlite(Mission m)
    {
        if (m.EsJefeFinal) return "JEFE FINAL";
        if (m.Campana != "banco") return $"Misión {m.Id}";
        var (n, total) = PosicionBanco(m);
        return m.Aleatoria ? $"CONTRATO ALEATORIO {n}/{total}" : $"MISIÓN {n}/{total}";
    }
}

/// <summary>
/// Genera los pasos del modo Estudiante (huecos) a partir de la solución cuando una misión
/// de etapa no trae pasos propios: las palabras clave SQL/Redis se convierten en huecos.
/// </summary>
public static class GuiadoAutomatico
{
    private static readonly string[] Claves =
    {
        "SELECT", "FROM", "WHERE", "GROUP BY", "ORDER BY", "HAVING", "INSERT INTO", "VALUES", "UPDATE", "SET",
        "DELETE FROM", "CREATE TABLE", "ALTER TABLE", "CREATE INDEX", "CREATE VIEW", "PRIMARY KEY", "REFERENCES",
        "INNER JOIN", "LEFT JOIN", "JOIN", "ON", "BEGIN", "COMMIT", "ROLLBACK", "SAVEPOINT", "RETURNING",
        "GRANT", "REVOKE", "CREATE ROLE", "CREATE USER", "EXPLAIN", "LIMIT", "DISTINCT", "UNION", "WITH",
        "HSET", "HGET", "HGETALL", "LPUSH", "RPUSH", "LRANGE", "SADD", "SMEMBERS", "ZADD", "ZRANGE", "ZREVRANGE",
        "EXPIRE", "TTL", "INCR", "INCRBY", "MULTI", "EXEC", "GET", "DEL"
    };

    public static List<PasoGuiado> Generar(Mission m)
    {
        var pasos = new List<PasoGuiado>();
        var sentencias = m.Etapa == "redis"
            ? m.Solucion.Replace("\r", "").Split('\n').Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('#')).Select(l => l.Trim()).ToList()
            : m.Etapa == "mysql"
                ? SQLQuest.Services.MotorMySql.Dividir(m.Solucion)
                    .Select(x => x.TrimEnd().TrimEnd(';').Contains(';') ? "DELIMITER //\n" + x.Trim() + " //\nDELIMITER " : x).ToList()
                : SQLQuest.Services.SqlScriptSplitter.Split(m.Solucion);
        // Agrupa en bloques de hasta 3 sentencias para que cada paso tenga sentido.
        for (var i = 0; i < sentencias.Count; i += 3)
        {
            var grupo = sentencias.Skip(i).Take(3).ToList();
            var texto = string.Join(m.Etapa == "redis" ? "\n" : ";\n", grupo.Select(g => g.TrimEnd(';'))) + (m.Etapa == "redis" ? "" : ";");
            var huecos = 0;
            foreach (var clave in Claves)
            {
                if (huecos >= 4) break;
                var rx = new System.Text.RegularExpressions.Regex(@"(?<![\w\[])" + System.Text.RegularExpressions.Regex.Escape(clave).Replace("\\ ", "\\s+") + @"(?![\w\]])",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                var match = rx.Match(texto);
                if (!match.Success || EnCadena(texto, match.Index)) continue;
                texto = texto[..match.Index] + "[[" + match.Value + "]]" + texto[(match.Index + match.Length)..];
                huecos++;
            }
            pasos.Add(new PasoGuiado
            {
                Titulo = $"Bloque {i / 3 + 1}",
                Explicacion = "Completa las palabras clave que faltan; el resto del código ya está escrito. Ejecútalo y observa el resultado.",
                Plantilla = texto
            });
        }
        if (pasos.Count == 0)
            pasos.Add(new PasoGuiado { Titulo = "Ejecuta", Explicacion = "Ejecuta la operación.", Plantilla = m.Solucion });
        return pasos;
    }

    private static bool EnCadena(string texto, int indice)
    {
        var comillas = 0;
        for (var i = 0; i < indice; i++) if (texto[i] == '\'') comillas++;
        if (comillas % 2 == 1) return true;
        var abre = texto.LastIndexOf("[[", indice, StringComparison.Ordinal);
        var cierra = texto.LastIndexOf("]]", indice, StringComparison.Ordinal);
        return abre > cierra;
    }
}
