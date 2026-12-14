// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Collections.Generic;

namespace SQLQuest.Models;

// ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────
//  Trabajo en equipo (misiones de Nexo): repositorio git simulado, commits de compañeros, producción y tickets.
//  Todo es del JSON de la misión (snake_case); el motor está en Services/Nexo/Equipo.
// ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Repositorio de la misión. Al crear el proyecto se hace un commit con los archivos iniciales (etiquetado
/// <c>referencia</c>), precedido de <see cref="Historial"/>; <see cref="Remotos"/> quedan en el remoto esperando un
/// <c>git pull</c>.
/// </summary>
public class RepositorioMision
{
    /// <summary>Commits anteriores al estado inicial (para que «git log» cuente una historia). Se aplican en orden.</summary>
    public List<CommitCompanero> Historial { get; set; } = new();

    /// <summary>Mensaje del commit con los archivos iniciales de la misión.</summary>
    public string MensajeInicial { get; set; } = "Estado del proyecto al recibir el ticket";

    /// <summary>Autor del commit inicial.</summary>
    public string AutorInicial { get; set; } = "Irene Vidal";

    /// <summary>
    /// Commits de compañeros POSTERIORES al estado inicial que ya están en el repositorio y en tu carpeta (p. ej. el
    /// commit que acaba de romper producción). Van como parches sobre los archivos iniciales.
    /// </summary>
    public List<CommitCompanero> Aplicados { get; set; } = new();

    /// <summary>Commits de compañeros que están en el remoto y llegan con «git pull» (pueden romper cosas).</summary>
    public List<CommitCompanero> Remotos { get; set; } = new();

    /// <summary>El estado inicial ya está subido al remoto (true) o son commits locales sin subir (false).</summary>
    public bool InicialSubido { get; set; } = true;
}

/// <summary>Commit de un compañero: quién, qué dice y qué cambia.</summary>
public class CommitCompanero
{
    public string Autor { get; set; } = "Irene Vidal";
    public string Mensaje { get; set; } = string.Empty;
    public List<CambioArchivo> Cambios { get; set; } = new();
}

/// <summary>
/// Un cambio de un commit de compañero: <see cref="Contenido"/> (archivo entero), <see cref="Buscar"/> →
/// <see cref="Reemplazar"/> (parche sobre la versión actual; si no encaja, hay conflicto) o <see cref="Borrar"/>.
/// </summary>
public class CambioArchivo
{
    public string Archivo { get; set; } = string.Empty;
    public string? Contenido { get; set; }
    public string? Buscar { get; set; }
    public string? Reemplazar { get; set; }
    public bool Borrar { get; set; }
}

/// <summary>Producción de la misión: lo que ya está desplegado al empezar, su estado y el tráfico de usuarios.</summary>
public class ProduccionMision
{
    /// <summary>Al empezar, producción ya ejecuta el commit inicial (si no, el primer «forja desplegar» la crea).</summary>
    public bool Desplegada { get; set; } = true;

    /// <summary>
    /// Cuántos de los últimos commits se han desplegado, uno tras otro, al empezar (2 = el anterior y el último): así
    /// «forja rollback» tiene una versión a la que volver.
    /// </summary>
    public int Versiones { get; set; } = 1;

    /// <summary>Producción empieza caída con este motivo (vacío = en línea). Se recupera cuando pasa la comprobación de salud.</summary>
    public string Caida { get; set; } = string.Empty;

    /// <summary>Variables del .env de producción que difieren del .env del proyecto (p. ej. un DB_URL mal puesto).</summary>
    public Dictionary<string, string> Config { get; set; } = new();

    /// <summary>Peticiones de la comprobación de salud tras cada despliegue o reinicio (por defecto GET /salud o GET /).</summary>
    public List<PeticionSimulada> Salud { get; set; } = new();

    /// <summary>Peticiones que hacen los usuarios (y bots) contra producción mientras juegas; por defecto GET /.</summary>
    public List<PeticionSimulada> Trafico { get; set; } = new();

    /// <summary>Líneas que ya están en «servidor logs» al empezar (pistas de un ataque o de la caída).</summary>
    public List<string> Logs { get; set; } = new();
}

/// <summary>Ticket que llega a la bandeja: quién lo pide, prioridad, plazo y lo que hay que hacer.</summary>
public class TicketMision
{
    public string Codigo { get; set; } = string.Empty;
    /// <summary>Nombre de quien lo pide (gerente, marketing, seguridad, soporte, auditoría…).</summary>
    public string De { get; set; } = string.Empty;
    /// <summary>gerente | marketing | seguridad | soporte | auditoria | desarrollo | sistemas</summary>
    public string Rol { get; set; } = "gerente";
    /// <summary>baja | media | alta | critica</summary>
    public string Prioridad { get; set; } = "media";
    /// <summary>Plazo en minutos desde que se abre la misión (0 = sin plazo). Cumplirlo da un 10 % más de XP.</summary>
    public int PlazoMin { get; set; }
    public string Asunto { get; set; } = string.Empty;
    public string Texto { get; set; } = string.Empty;
}
