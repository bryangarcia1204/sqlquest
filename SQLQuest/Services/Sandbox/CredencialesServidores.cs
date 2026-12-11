// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SQLQuest.Services.Sandbox;

/// <summary>
/// Contraseña de los servidores del juego (administrador de PostgreSQL/MySQL y usuarios sqlquest_app y
/// sqlquest_nexo), propia de cada instalación y guardada en <c>servidores.json</c> junto al perfil.
///
/// Hasta la 6.4 era fija («sqlquest») y conocida: en un equipo compartido cualquiera podía entrar como
/// administrador en los servidores de otro jugador. Ahora:
///   · instalación nueva → el juego la pide en la pantalla de arranque antes de crear ningún servidor;
///   · instalación anterior (ya hay perfil, servidores o proyectos) → se conserva «sqlquest», porque los
///     servidores y contenedores existentes se crearon con ella.
/// </summary>
public static class CredencialesServidores
{
    /// <summary>Clave de las instalaciones anteriores a la 6.5 (y valor por defecto de pruebas y verificador).</summary>
    public const string ClaveHeredada = "sqlquest";
    public const int LongitudMinima = 8;

    // Solo caracteres seguros en una URL (DB_URL), en un literal SQL '…' y como argumento de un comando
    // (mysqldump -p…): así nunca hay que escaparla y no puede romper ni inyectar nada.
    private static readonly Regex Permitidos = new(@"^[A-Za-z0-9_.\-]+$", RegexOptions.Compiled);

    private static string Carpeta =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest");

    private static string Ruta => Path.Combine(Carpeta, "servidores.json");

    /// <summary>Instalación nueva sin contraseña elegida: la pantalla de arranque debe pedirla.</summary>
    public static bool Pendiente { get; private set; }

    private sealed record Archivo(int Version, string Clave);

    /// <summary>
    /// Lee la contraseña de esta instalación y la aplica a <see cref="SandboxManager.Clave"/>. Llamar al arrancar,
    /// ANTES de cargar el perfil (que crea perfil.json y haría parecer antigua una instalación nueva).
    /// </summary>
    public static void Cargar()
    {
        try
        {
            if (File.Exists(Ruta))
            {
                var a = JsonSerializer.Deserialize<Archivo>(File.ReadAllText(Ruta));
                if (a is { Clave: { } c } && Validar(c, permitirHeredada: true) is null)
                {
                    SandboxManager.Clave = c;
                    Pendiente = false;
                    return;
                }
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { /* se decide abajo */ }

        if (InstalacionAnterior())
        {
            Guardar(ClaveHeredada);
            SandboxManager.Clave = ClaveHeredada;
            Pendiente = false;
            return;
        }
        Pendiente = true;
    }

    /// <summary>Hay datos de una versión anterior: sus servidores se crearon con la clave heredada.</summary>
    private static bool InstalacionAnterior()
    {
        string[] rastros =
        {
            Path.Combine(Carpeta, "perfil.json"),
            Path.Combine(Carpeta, "perfil.json.bak"),
        };
        string[] carpetas = { ServidoresIncluidos.Datos, Path.Combine(Carpeta, "nexo"), Path.Combine(Carpeta, "laboratorio") };
        foreach (var r in rastros) if (File.Exists(r)) return true;
        foreach (var c in carpetas) if (Directory.Exists(c)) return true;
        return false;
    }

    /// <summary>null si la contraseña vale; si no, el motivo para enseñarlo al jugador.</summary>
    public static string? Validar(string? clave, bool permitirHeredada = false)
    {
        if (string.IsNullOrEmpty(clave)) return "Escribe una contraseña.";
        if (clave.Length < LongitudMinima) return $"Debe tener al menos {LongitudMinima} caracteres.";
        if (clave.Length > 64) return "Como mucho 64 caracteres.";
        if (!Permitidos.IsMatch(clave)) return "Usa solo letras sin tilde, números y los signos  _  .  -";
        if (!permitirHeredada && clave.Equals(ClaveHeredada, StringComparison.OrdinalIgnoreCase))
            return "«sqlquest» es la contraseña pública de versiones anteriores: elige otra.";
        return null;
    }

    /// <summary>Guarda la contraseña elegida en la pantalla de arranque y la aplica.</summary>
    public static void Establecer(string clave)
    {
        if (Validar(clave) is { } error) throw new ArgumentException(error, nameof(clave));
        Guardar(clave);
        SandboxManager.Clave = clave;
        Pendiente = false;
    }

    /// <summary>
    /// Usa la contraseña con la que se crearon los contenedores Docker existentes (de otra instalación o de antes
    /// de borrar la configuración): solo se aplica al crearlos, así que es la única que aceptan.
    /// </summary>
    public static void Adoptar(string clave)
    {
        if (Validar(clave, permitirHeredada: true) is { } error) throw new ArgumentException(error, nameof(clave));
        Guardar(clave);
        SandboxManager.Clave = clave;
        Pendiente = false;
    }

    private static void Guardar(string clave)
    {
        Directory.CreateDirectory(Carpeta);
        ArchivoSeguro.Escribir(Ruta, JsonSerializer.Serialize(new Archivo(1, clave)), conCopia: false);
        // solo el propio usuario puede leerla (en Windows, %AppData% ya es privada de cada usuario)
        if (!OperatingSystem.IsWindows())
            try { File.SetUnixFileMode(Ruta, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { /* sistema de archivos sin permisos Unix */ }
    }
}
