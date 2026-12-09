// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using SQLQuest.Models;
using SQLQuest.Services.Sandbox;
using MySqlConnector;
using Npgsql;

namespace SQLQuest.Services;

public static class MotorFactory
{
    public const string VariablePostgres = "SQLQUEST_POSTGRES";
    public const string VariableMySql = "SQLQUEST_MYSQL";

    /// <summary>Crea el motor que pide la misión (SQLite, PostgreSQL, MySQL, Redis o Nexo→SQLite).</summary>
    public static IMotorSql Crear(Mission mission, string? rutaSqlite = null)
    {
        var dialecto = Dialectos.Normalizar(mission.Motor);
        // Las misiones PostgreSQL clásicas (modo Banco) usan el rol sin privilegios: así RLS y los
        // permisos se comportan como en producción (un superusuario se saltaría las políticas).
        if (dialecto == Dialectos.Postgres && mission.Campana == "banco")
            return CrearPorDialecto(dialecto, rutaSqlite, SandboxManager.UsuarioApp, SandboxManager.Clave);
        return CrearPorDialecto(dialecto, rutaSqlite);
    }

    public static IMotorSql CrearPorDialecto(string dialecto, string? rutaSqlite = null, string? usuario = null, string? clave = null) =>
        dialecto switch
        {
            Dialectos.Postgres => new MotorPostgres(ObtenerConexionPostgres(usuario, clave)),
            Dialectos.MySql => new MotorMySql(ObtenerConexionMySql(usuario, clave)),
            Dialectos.Redis => MotorRedis.CrearPorDefecto(1),
            _ => new MotorSql(rutaSqlite)
        };

    /// <summary>True si el motor que pide la misión puede abrirse ahora mismo.</summary>
    /// <remarks>
    /// PostgreSQL y MySQL se usan SOLO en los contenedores del juego. Antes existía un «plan B» con las
    /// variables SQLQUEST_POSTGRES / SQLQUEST_MYSQL que podía acabar ejecutando misiones (DROP, TRUNCATE…)
    /// en un servidor del jugador fuera del contenedor; ya no se leen.
    /// </remarks>
    public static bool Disponible(string dialecto, out string motivo)
    {
        motivo = "";
        switch (Dialectos.Normalizar(dialecto))
        {
            case Dialectos.Postgres:
                if (SandboxManager.Postgres.Estado == EstadoServicio.Listo) return true;
                motivo = SandboxManager.DockerDisponible
                    ? "El contenedor PostgreSQL del juego no está listo. Ábrelo desde ⚙ Entorno virtual."
                    : "Las misiones PostgreSQL necesitan Docker o Podman: el juego nunca usa un PostgreSQL de tu PC fuera del contenedor.";
                return false;
            case Dialectos.MySql:
                if (SandboxManager.MySql.Estado == EstadoServicio.Listo) return true;
                motivo = SandboxManager.DockerDisponible
                    ? "El contenedor MySQL del juego no está listo. Ábrelo desde ⚙ Entorno virtual."
                    : "Las misiones MySQL necesitan Docker o Podman: el juego nunca usa un MySQL de tu PC fuera del contenedor.";
                return false;
            default:
                return true;
        }
    }

    public static string ObtenerConexionPostgres(string? usuario = null, string? clave = null)
    {
        var connectionString = SandboxManager.Postgres.Estado == EstadoServicio.Listo ? SandboxManager.ConexionPostgres(usuario, clave) : null;
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Esta misión requiere el contenedor PostgreSQL del juego (sqlquest-pg). Arráncalo desde ⚙ Entorno virtual. " +
                "Por seguridad SQLQuest no se conecta a servidores PostgreSQL de tu PC fuera del contenedor.");
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (usuario is not null) { builder.Username = usuario; builder.Password = clave; }
        if (builder.Port != SandboxManager.Postgres.PuertoHost || !string.Equals(builder.Database, SandboxManager.BaseLab, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Por seguridad, SQLQuest solo trabaja en la base 'sqlquest_lab' del contenedor del juego.");
        return builder.ConnectionString;
    }

    public static string ObtenerConexionMySql(string? usuario = null, string? clave = null)
    {
        var cs = SandboxManager.MySql.Estado == EstadoServicio.Listo ? SandboxManager.ConexionMySql(usuario, clave) : null;
        if (string.IsNullOrWhiteSpace(cs))
            throw new InvalidOperationException(
                "Esta misión requiere el contenedor MySQL del juego (sqlquest-mysql). Arráncalo desde ⚙ Entorno virtual. " +
                "Por seguridad SQLQuest no se conecta a servidores MySQL de tu PC fuera del contenedor.");
        var b = new MySqlConnectionStringBuilder(cs);
        if (usuario is not null) { b.UserID = usuario; b.Password = clave; }
        if (b.Port != (uint)SandboxManager.MySql.PuertoHost || !string.Equals(b.Database, SandboxManager.BaseLab, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Por seguridad, SQLQuest solo trabaja en la base MySQL 'sqlquest_lab' del contenedor del juego.");
        return b.ConnectionString;
    }
}
