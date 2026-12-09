using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace SQLQuest.Models;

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

    public bool EsJefeFinal => Id == 8;
}

/// <summary>
/// Banco de misiones cargado desde el recurso embebido "SQLQuest.Data.Missions.json".
/// </summary>
public class MissionBank
{
    private const string NombreRecurso = "SQLQuest.Data.Missions.json";

    private static readonly JsonSerializerOptions OpcionesJson = new()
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
        var json = reader.ReadToEnd();

        var misiones = JsonSerializer.Deserialize<List<Mission>>(json, OpcionesJson);
        banco.Misiones = (misiones ?? new List<Mission>()).OrderBy(m => m.Id).ToList();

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
        foreach (var m in banco.Misiones)
        {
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

        return banco;
    }

    /// <summary>Mision del nivel indicado (1 a 8); null si no existe.</summary>
    public Mission? DeNivel(int nivel) => Misiones.FirstOrDefault(m => m.Id == nivel);

    public int ConteoObjetivos(int nivel) => DeNivel(nivel)?.Objetivos.Count ?? 0;

    public int XpDeNivel(int nivel) => DeNivel(nivel)?.XpRecompensa ?? 0;

    public int TotalMisiones => Misiones.Count;
}
