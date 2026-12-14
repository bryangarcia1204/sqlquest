// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using SQLQuest.Services;

namespace SQLQuest.Models;

/// <summary>
/// Perfil persistente del jugador. Se guarda como JSON en el directorio de
/// datos del usuario (ApplicationData + "SQLQuest/perfil.json").
/// </summary>
public class PlayerProfile : IJsonOnDeserializing
{
    /// <summary>
    /// Versión de las reglas de progreso con las que se guardó el perfil.
    ///   · 0/1: una sola XP para todo (XpTotal abría etapas).
    ///   · 2: XP de campaña (abre etapas) separada de la XP de entrenamiento por ámbito (abre los retos).
    /// Un perfil nuevo nace en la versión actual; un perfil.json antiguo no trae el campo y se lee como 0
    /// (ver <see cref="IJsonOnDeserializing.OnDeserializing"/>) para migrarlo con <see cref="Migrar"/>.
    /// </summary>
    public int VersionProgreso { get; set; } = VersionActual;
    public const int VersionActual = 2;

    /// <summary>Toda la XP ganada (campaña + entrenamiento). Solo decide el rango; no abre nada.</summary>
    public int XpTotal { get; set; }

    /// <summary>XP de campaña: pestaña Campaña, misiones principales del Banco (SQLite) y retos. Abre las ETAPAS.</summary>
    public int XpCampana { get; set; }

    /// <summary>
    /// XP de entrenamiento (pestañas Estudiante y Empresarial) por ámbito: la etapa ("sqlite", "postgres"…)
    /// o "scripting:N" para cada sub-etapa de Scripting. Abre los RETOS de ese ámbito; nunca abre etapas.
    /// </summary>
    public Dictionary<string, int> XpEntrenamiento { get; set; } = new();

    /// <summary>Misiones ya premiadas en entrenamiento: "estudiante:ID" y "empresa:ID" (cada modo premia una vez).</summary>
    public List<string> CompletadasEntrenamiento { get; set; } = new();

    public int Monedas { get; set; } = 30;
    /// <summary>Reputación como ingeniero (0–100): baja con los eventos en vivo que se resuelven tarde o se dejan pasar.</summary>
    public int Reputacion { get; set; } = 100;
    /// <summary>Eventos en vivo resueltos (ataques y caídas en producción).</summary>
    public int EventosResueltos { get; set; }
    public int NivelDesbloqueado { get; set; } = 1;
    /// <summary>Misiones completadas en la campaña o como reto (desafío). Las de entrenamiento van en <see cref="CompletadasEntrenamiento"/>.</summary>
    public List<int> NivelesCompletados { get; set; } = new();
    public int ObjetivosCompletados { get; set; }
    public int EjecucionesRealizadas { get; set; }
    public List<int> EtapasBancoCompletadas { get; set; } = new();

    /// <summary>Etapas abiertas manualmente (modo libre/profesor desde la configuración).</summary>
    public List<string> EtapasDesbloqueadasManual { get; set; } = new();

    /// <summary>Características del lenguaje Nexo desbloqueadas al completar misiones de scripting.</summary>
    public List<string> NexoDesbloqueado { get; set; } = new();

    /// <summary>Preferencia de entorno: usar el sandbox propio aunque haya Docker.</summary>
    public bool PreferirSandboxPropio { get; set; }

    /// <summary>Zoom elegido por el jugador (Ctrl +/−/0) sobre la escala automática de la interfaz.</summary>
    public double EscalaInterfaz { get; set; } = 1.0;

    /// <summary>El director de la sucursal ya se presentó (la presentación larga solo sale una vez).</summary>
    public bool DirectorPresentado { get; set; }

    /// <summary>Ya se mostró la guía en vivo de la pantalla de misión.</summary>
    public bool GuiaInterfazVista { get; set; }
    public bool GuiaBancoVista { get; set; }
    /// <summary>Tutoriales de jefe de departamento ya vistos (claves de TutorialesEtapa: sqlite, postgres, redis, mysql, scripting, scripting-3, scripting-4…).</summary>
    public List<string> TutorialesVistos { get; set; } = new();
    /// <summary>Beta: abre todas las etapas y misiones para probarlas (se activa en Entorno).</summary>
    public bool ModoDebug { get; set; }

    /// <summary>Motor de base de datos para Scripting desde la sub-etapa 3: "postgres" o "mysql" ("" = aún sin elegir → PostgreSQL).</summary>
    public string MotorScripting { get; set; } = "";

    /// <summary>Laboratorio: conservar lo que se crea al salir (bases, editor y proyecto Nexo). Preferencia, no progreso.</summary>
    public bool LaboratorioConservar { get; set; } = true;
    /// <summary>Motor de la base del laboratorio de Nexo: "sqlite" (por defecto), "postgres" o "mysql".</summary>
    public string MotorLaboratorioNexo { get; set; } = "sqlite";

    // ---- audio (no se reinician con el progreso: son preferencias del jugador) ----
    public bool MusicaActiva { get; set; } = true;
    public bool EfectosActivos { get; set; } = true;
    /// <summary>Volumen de la música, 0–1.</summary>
    public double VolumenMusica { get; set; } = 0.45;
    /// <summary>Volumen de los efectos de sonido, 0–1.</summary>
    public double VolumenEfectos { get; set; } = 0.7;

    /// <summary>XP de entrenamiento acumulada en un ámbito (0 si aún no hay).</summary>
    public int XpEntrenamientoDe(string ambito) => XpEntrenamiento.TryGetValue(ambito, out var xp) ? xp : 0;

    /// <summary>Suma de la XP de entrenamiento de todos los ámbitos (para la cabecera).</summary>
    [JsonIgnore] public int XpEntrenamientoTotal => XpEntrenamiento.Values.Sum();

    /// <summary>¿Se completó la misión en ese modo de entrenamiento ("estudiante" / "empresa")?</summary>
    public bool CompletadaEnEntrenamiento(ContextoJuego contexto, int id) =>
        CompletadasEntrenamiento.Contains(ClaveEntrenamiento(contexto, id));

    public static string ClaveEntrenamiento(ContextoJuego contexto, int id) => $"{contexto.Texto()}:{id}";

    /// <summary>¿Completada alguna vez, en cualquier pestaña (campaña, reto, Estudiante o Empresarial)?</summary>
    public bool CompletadaEnAlgunModo(int id) =>
        NivelesCompletados.Contains(id)
        || CompletadasEntrenamiento.Contains(ClaveEntrenamiento(ContextoJuego.Estudiante, id))
        || CompletadasEntrenamiento.Contains(ClaveEntrenamiento(ContextoJuego.Empresa, id));

    /// <summary>
    /// Pasa un perfil guardado con reglas anteriores a las actuales. Devuelve true si cambió algo (hay que guardarlo).
    /// Versión &lt; 2: toda la XP antigua cuenta como XP de campaña (ninguna etapa abierta se vuelve a cerrar),
    /// la de entrenamiento empieza vacía y NivelesCompletados se conserva como completadas de campaña.
    /// </summary>
    public bool Migrar()
    {
        if (VersionProgreso >= VersionActual) return false;
        if (VersionProgreso < 2)
        {
            XpCampana = XpTotal;
            XpEntrenamiento.Clear();
            CompletadasEntrenamiento.Clear();
        }
        VersionProgreso = VersionActual;
        return true;
    }

    /// <summary>System.Text.Json llama a esto antes de rellenar las propiedades: un JSON sin VersionProgreso es antiguo.</summary>
    void IJsonOnDeserializing.OnDeserializing() => VersionProgreso = 0;

    private static string RutaArchivo()
    {
        var dirDatos = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var carpeta = Path.Combine(dirDatos, "SQLQuest");
        Directory.CreateDirectory(carpeta);
        return Path.Combine(carpeta, "perfil.json");
    }

    private static readonly JsonSerializerOptions OpcionesLeer = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions OpcionesEscribir = new() { WriteIndented = true };

    /// <summary>true si perfil.json estaba dañado y se recuperó de la copia perfil.json.bak.</summary>
    [JsonIgnore] public bool RecuperadoDeCopia { get; private set; }

    /// <summary>Lee un perfil.json tal cual (sin migrar). Lo usan <see cref="Cargar"/> y las pruebas.</summary>
    public static PlayerProfile? DesdeJson(string json) => JsonSerializer.Deserialize<PlayerProfile>(json, OpcionesLeer);

    public static PlayerProfile Cargar()
    {
        try
        {
            var perfil = ArchivoSeguro.Leer<PlayerProfile>(RutaArchivo(), DesdeJson, out var deCopia);
            if (perfil is not null)
            {
                perfil.RecuperadoDeCopia = deCopia;
                // perfil de una versión anterior: se migra una vez y se guarda ya migrado
                if (perfil.Migrar()) perfil.Guardar();
                return perfil;
            }
        }
        catch
        {
            // Sin acceso a la carpeta de datos: se juega con un perfil en memoria.
        }

        return new PlayerProfile();
    }

    /// <summary>
    /// Guarda reescribiendo siempre perfil.json (escritura atómica) y deja UNA copia del guardado
    /// anterior en perfil.json.bak, por si el guardado se corta a mitad.
    /// </summary>
    public void Guardar()
    {
        try
        {
            ArchivoSeguro.Escribir(RutaArchivo(), JsonSerializer.Serialize(this, OpcionesEscribir));
        }
        catch
        {
            // No se puede persistir (permisos, disco lleno...): el juego sigue.
        }
    }

    public void Reiniciar()
    {
        XpTotal = 0;
        XpCampana = 0;
        XpEntrenamiento.Clear();
        CompletadasEntrenamiento.Clear();
        VersionProgreso = VersionActual;
        Monedas = 30;
        NivelDesbloqueado = 1;
        NivelesCompletados.Clear();
        ObjetivosCompletados = 0;
        EjecucionesRealizadas = 0;
        EtapasBancoCompletadas.Clear();
        EtapasDesbloqueadasManual.Clear();
        NexoDesbloqueado.Clear();
        // El progreso incluye lo que se abre o se ve al avanzar: modo debug, tutoriales y presentaciones.
        ModoDebug = false;
        TutorialesVistos.Clear();
        DirectorPresentado = false;
        GuiaInterfazVista = false;
        GuiaBancoVista = false;
        Guardar();
    }
}
