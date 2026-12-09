// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Models;
using SQLQuest.Services.Sandbox;

namespace NexoPruebas;

/// <summary>Contraseña de los servidores propia de cada instalación (primer arranque y migración).</summary>
public static partial class Pruebas
{
    private static void Credenciales()
    {
        Seccion("Contraseña de los servidores por instalación");
        Check("validación: corta, con tildes/espacios, «sqlquest» → rechazadas; una buena → aceptada",
            CredencialesServidores.Validar("corta1") is not null
            && CredencialesServidores.Validar("contraseña larga") is not null
            && CredencialesServidores.Validar("clave'; DROP") is not null
            && CredencialesServidores.Validar("SQLQuest") is not null
            && CredencialesServidores.Validar("mi-clave_2026.ok") is null);

        // %AppData% en Linux/macOS sale de XDG_CONFIG_HOME: se apunta a carpetas temporales para simular instalaciones
        if (OperatingSystem.IsWindows()) { Console.WriteLine("  (omitido en Windows: AppData no se puede redirigir)"); return; }
        var anterior = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        try
        {
            var nueva = Temp();
            Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", nueva);
            CredencialesServidores.Cargar();
            Check("instalación nueva: el arranque pide la contraseña", CredencialesServidores.Pendiente);

            CredencialesServidores.Establecer("clave-de-prueba1");
            var archivo = Path.Combine(nueva, "SQLQuest", "servidores.json");
            Check("la contraseña elegida se aplica y se guarda solo para el usuario",
                !CredencialesServidores.Pendiente && SandboxManager.Clave == "clave-de-prueba1" && File.Exists(archivo)
                && (File.GetUnixFileMode(archivo) & (UnixFileMode.GroupRead | UnixFileMode.OtherRead)) == 0);

            var banco = MissionBank.Cargar();
            var m201 = banco.Misiones.FirstOrDefault(m => m.Id == 201);
            var m222 = banco.Misiones.FirstOrDefault(m => m.Id == 222);
            Check("las misiones llevan la contraseña de la instalación ({{CLAVE}} sustituido)",
                m201 is not null && m201.Briefing.Contains("clave-de-prueba1") && m222 is not null && m222.SetupSql.Contains("password=clave-de-prueba1")
                && !banco.Misiones.Any(m => m.Briefing.Contains("{{CLAVE}}") || m.SetupSql.Contains("{{CLAVE}}") || m.Pistas.Any(p => p.Contains("{{CLAVE}}"))));

            CredencialesServidores.Cargar();
            Check("al volver a arrancar se lee la guardada (no se vuelve a pedir)",
                !CredencialesServidores.Pendiente && SandboxManager.Clave == "clave-de-prueba1");

            // instalación de la 6.4 o anterior: ya hay perfil → se conserva la clave de siempre
            var antigua = Temp();
            Directory.CreateDirectory(Path.Combine(antigua, "SQLQuest"));
            File.WriteAllText(Path.Combine(antigua, "SQLQuest", "perfil.json"), "{}");
            Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", antigua);
            CredencialesServidores.Cargar();
            Check("instalación anterior: conserva «sqlquest» sin preguntar y la deja guardada",
                !CredencialesServidores.Pendiente && SandboxManager.Clave == CredencialesServidores.ClaveHeredada
                && File.Exists(Path.Combine(antigua, "SQLQuest", "servidores.json")));
        }
        finally
        {
            Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", anterior);
        }
    }
}
