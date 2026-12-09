namespace SQLQuest.Models;

/// <summary>
/// Los dos modos de juego. Las mismas misiones se juegan de dos formas:
/// - Guiado: SQL real paso a paso, completando huecos (plug and play con algo de escritura).
/// - Empresa: consola IDE de base de datos con SQL libre sobre SQLite.
/// </summary>
public enum ModoJuego
{
    Guiado,
    Empresa
}
