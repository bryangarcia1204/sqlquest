using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace SQLQuest.Models;

/// <summary>
/// Perfil persistente del jugador. Se guarda como JSON en el directorio de
/// datos del usuario (ApplicationData + "SQLQuest/perfil.json").
/// </summary>
public class PlayerProfile
{
    public int XpTotal { get; set; }
    public int Monedas { get; set; } = 30;
    public int NivelDesbloqueado { get; set; } = 1;
    public List<int> NivelesCompletados { get; set; } = new();
    public int ObjetivosCompletados { get; set; }
    public int EjecucionesRealizadas { get; set; }

    private static string RutaArchivo()
    {
        var dirDatos = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var carpeta = Path.Combine(dirDatos, "SQLQuest");
        Directory.CreateDirectory(carpeta);
        return Path.Combine(carpeta, "perfil.json");
    }

    public static PlayerProfile Cargar()
    {
        try
        {
            var ruta = RutaArchivo();
            if (File.Exists(ruta))
            {
                var json = File.ReadAllText(ruta);
                var perfil = JsonSerializer.Deserialize<PlayerProfile>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                if (perfil is not null) return perfil;
            }
        }
        catch
        {
            // Si el perfil esta corrupto, se empieza de cero.
        }

        return new PlayerProfile();
    }

    public void Guardar()
    {
        try
        {
            var opciones = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(RutaArchivo(), JsonSerializer.Serialize(this, opciones));
        }
        catch
        {
            // No se puede persistir (permisos, disco lleno...): el juego sigue.
        }
    }

    public void Reiniciar()
    {
        XpTotal = 0;
        Monedas = 30;
        NivelDesbloqueado = 1;
        NivelesCompletados.Clear();
        ObjetivosCompletados = 0;
        EjecucionesRealizadas = 0;
        Guardar();
    }
}
