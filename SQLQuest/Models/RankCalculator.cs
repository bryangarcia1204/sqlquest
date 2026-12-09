// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;

namespace SQLQuest.Models;

/// <summary>
/// Rangos de carrera del becario del banco. Cada rango se alcanza por umbral de XP
/// y desbloquea niveles del juego.
/// </summary>
public static class RankCalculator
{
    public static readonly (string Nombre, int XpMinimo)[] Rangos =
    {
        ("Becario", 0),
        ("Junior", 60),
        ("Analista", 140),
        ("Senior", 240),
        ("Arquitecto", 340),
        ("DBA Maestro", 450),
    };

    /// <summary>Umbral de XP para la campaña clásica inicial (niveles 1..8).</summary>
    public static readonly int[] XpParaNivel = { 0, 0, 60, 105, 150, 205, 260, 320 };

    /// <summary>Nombre del rango correspondiente a una cantidad de XP.</summary>
    public static string NombreRango(int xp)
    {
        var rango = Rangos[0].Nombre;
        foreach (var r in Rangos)
        {
            if (xp >= r.XpMinimo) rango = r.Nombre;
        }
        return rango;
    }

    /// <summary>Indice del rango actual (0..Rangos.Length-1).</summary>
    public static int IndiceRango(int xp)
    {
        var indice = 0;
        for (var i = 0; i < Rangos.Length; i++)
        {
            if (xp >= Rangos[i].XpMinimo) indice = i;
        }
        return indice;
    }

    /// <summary>
    /// XP del siguiente umbral de rango; si ya es DBA Maestro, devuelve el XP actual.
    /// </summary>
    public static int XpSiguienteRango(int xp)
    {
        var indice = IndiceRango(xp);
        return indice + 1 < Rangos.Length ? Rangos[indice + 1].XpMinimo : xp;
    }

    /// <summary>Indica si un nivel esta desbloqueado segun el XP del jugador.</summary>
    public static bool NivelDesbloqueado(int nivel, int xp) =>
        nivel >= 1 && nivel <= 8 && xp >= XpParaNivel[nivel - 1];
}
