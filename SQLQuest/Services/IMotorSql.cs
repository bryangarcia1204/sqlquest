// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;

namespace SQLQuest.Services;

/// <summary>Dialectos/motores que entiende el simulador.</summary>
public static class Dialectos
{
    public const string Sqlite = "sqlite";
    public const string Postgres = "postgres";
    public const string MySql = "mysql";
    public const string Redis = "redis";
    public const string Nexo = "nexo";

    /// <summary>Normaliza el nombre de motor declarado en una misión.</summary>
    public static string Normalizar(string? motor) => (motor ?? Sqlite).Trim().ToLowerInvariant() switch
    {
        "postgres" or "postgresql" or "pg" => Postgres,
        "mysql" or "mariadb" => MySql,
        "redis" => Redis,
        "nexo" or "scripting" => Nexo,
        _ => Sqlite
    };

    public static string Nombre(string dialecto) => Normalizar(dialecto) switch
    {
        Postgres => "PostgreSQL",
        MySql => "MySQL",
        Redis => "Redis",
        Nexo => "Nexo + SQLite",
        _ => "SQLite"
    };
}

/// <summary>Contrato común para los motores que utiliza el simulador.</summary>
public interface IMotorSql : IDisposable
{
    /// <summary>Dialecto del motor (ver <see cref="Dialectos"/>).</summary>
    string Dialecto => Dialectos.Sqlite;
    string? RutaArchivo { get; }
    bool TransaccionAbierta { get; }
    List<LineaSalida> EjecutarJugador(string sql, out List<ResultadoConsulta> consultas);
    void EjecutarSetup(string sql);
    ResultadoConsulta? Consultar(string sql);
    List<string> NombresTablas();
    string ContenidoTabla(string tabla);
}
