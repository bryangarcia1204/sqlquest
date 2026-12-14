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
/// Un servidor del mapa de red de retos: una empresa de ficción con su web (incompleta o atacada), su repositorio y su
/// producción. Los cinco del primer anillo cuelgan de tu PC; cada uno abre dos más (15 en total).
/// </summary>
public sealed class ServidorRed
{
    public string Id { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Sector { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    /// <summary>Servidor del que cuelga (null = primer anillo, conectado a tu PC).</summary>
    public string? Padre { get; set; }
    public string Ip { get; set; } = string.Empty;
    public string Icono { get; set; } = "🖥";
    /// <summary>Misiones del servidor, de menos a más difíciles.</summary>
    public List<int> Misiones { get; set; } = new();
    public int Anillo => Padre is null ? 1 : 2;
}

/// <summary>Reglas del mapa de red: cuándo se ve, qué servidores están conectados y qué misiones se pueden jugar.</summary>
public static class RedRetos
{
    /// <summary>Misiones completadas de un servidor que abren sus dos enlaces hijos.</summary>
    public const int ParaAbrirHijos = 5;

    private static List<ServidorRed>? _servidores;

    /// <summary>Servidores del mapa (recurso Data/Retos/servidores.json).</summary>
    public static IReadOnlyList<ServidorRed> Servidores => _servidores ??= Cargar();

    private static List<ServidorRed> Cargar()
    {
        var asm = Assembly.GetExecutingAssembly();
        using var st = asm.GetManifestResourceStream("SQLQuest.Data.Retos.servidores.json");
        if (st is null) return new List<ServidorRed>();
        using var rd = new StreamReader(st);
        return JsonSerializer.Deserialize<List<ServidorRed>>(rd.ReadToEnd(), MissionBank.OpcionesJson) ?? new List<ServidorRed>();
    }

    public static ServidorRed? Servidor(string id) => Servidores.FirstOrDefault(s => s.Id == id);

    public static List<Mission> MisionesDe(ServidorRed s, MissionBank banco) =>
        s.Misiones.Select(id => banco.Misiones.FirstOrDefault(m => m.Id == id)).Where(m => m is not null).Cast<Mission>().ToList();

    public static int Completadas(ServidorRed s, PlayerProfile perfil) => s.Misiones.Count(perfil.NivelesCompletados.Contains);

    /// <summary>
    /// El mapa solo aparece en la sub-etapa 4 de Scripting: cuando la primera misión de la sub-etapa 4 ya se puede jugar
    /// (o ya se ha jugado alguna).
    /// </summary>
    public static bool Visible(MissionBank banco, PlayerProfile perfil)
    {
        if (Servidores.Count == 0) return false;
        if (perfil.ModoDebug) return true;
        var s4 = banco.DeEtapa("scripting").Where(m => m.Subetapa == 4 && !m.EsDesafio).ToList();
        if (s4.Count == 0) return false;
        return s4.Any(m => perfil.NivelesCompletados.Contains(m.Id)) || Carrera.MisionDesbloqueada(s4[0], banco, perfil);
    }

    /// <summary>¿Hay conexión con el servidor? Primer anillo: en cuanto se ve el mapa. Segundo: al completar media parte del padre.</summary>
    public static bool Conectado(ServidorRed s, MissionBank banco, PlayerProfile perfil)
    {
        if (!Visible(banco, perfil)) return false;
        if (perfil.ModoDebug || s.Padre is null) return true;
        return Servidor(s.Padre) is { } p && Completadas(p, perfil) >= Math.Min(ParaAbrirHijos, p.Misiones.Count);
    }

    /// <summary>Dentro de un servidor las misiones van en orden.</summary>
    public static bool MisionAbierta(Mission m, MissionBank banco, PlayerProfile perfil)
    {
        var s = Servidor(m.ServidorRed);
        if (s is null || !Conectado(s, banco, perfil)) return false;
        if (perfil.ModoDebug || perfil.NivelesCompletados.Contains(m.Id)) return true;
        var i = s.Misiones.IndexOf(m.Id);
        return i <= 0 || perfil.NivelesCompletados.Contains(s.Misiones[i - 1]);
    }

    public static string Estrellas(int n) => new string('★', Math.Clamp(n, 1, 5)) + new string('☆', 5 - Math.Clamp(n, 1, 5));
}
