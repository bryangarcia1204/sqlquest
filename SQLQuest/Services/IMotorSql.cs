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

/// <summary>Reconoce las órdenes de control de transacciones (cabecera de la sentencia en mayúsculas).</summary>
public static class ControlTransaccion
{
    /// <summary>BEGIN / START TRANSACTION.</summary>
    public static bool Abre(string cabecera) =>
        cabecera.StartsWith("BEGIN", StringComparison.Ordinal) || cabecera.StartsWith("START TRANSACTION", StringComparison.Ordinal);

    /// <summary>Órdenes que ni leen ni cambian datos (no fijan la foto de la transacción).</summary>
    public static bool SoloControl(string cabecera) =>
        Abre(cabecera) || cabecera.StartsWith("SET ", StringComparison.Ordinal) ||
        cabecera.StartsWith("SAVEPOINT", StringComparison.Ordinal) || cabecera.StartsWith("RELEASE", StringComparison.Ordinal);
}

/// <summary>Contrato común para los motores que utiliza el simulador.</summary>
public interface IMotorSql : IDisposable
{
    /// <summary>Dialecto del motor (ver <see cref="Dialectos"/>).</summary>
    string Dialecto => Dialectos.Sqlite;
    string? RutaArchivo { get; }
    bool TransaccionAbierta { get; }

    /// <summary>
    /// true mientras el jugador ha abierto una transacción y solo ha dado órdenes de control (BEGIN, SET, SAVEPOINT):
    /// el juego no debe leer nada en su conexión (oficina, paneles, objetivos). En PostgreSQL una lectura ahí fija
    /// la foto de la transacción y hace fallar «SET TRANSACTION ISOLATION LEVEL …», que debe ir antes de cualquier
    /// consulta; y los datos no pueden haber cambiado, así que no hay nada nuevo que leer.
    /// </summary>
    bool LecturasEnPausa => false;
    List<LineaSalida> EjecutarJugador(string sql, out List<ResultadoConsulta> consultas);
    void EjecutarSetup(string sql);
    ResultadoConsulta? Consultar(string sql);
    List<string> NombresTablas();
    string ContenidoTabla(string tabla);
}
