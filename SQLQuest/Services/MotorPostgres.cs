// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Npgsql;

namespace SQLQuest.Services;

/// <summary>
/// Motor PostgreSQL para las misiones DBA avanzadas. Cada misión utiliza un
/// esquema de laboratorio independiente dentro de una base dedicada a SQLQuest.
/// </summary>
public sealed class MotorPostgres : IMotorSql
{
    private const int MaxFilasMostradas = 15;
    private readonly NpgsqlConnection _conexion;
    private bool _transaccionAbierta;

    public string Dialecto => Dialectos.Postgres;
    public string? RutaArchivo => null;
    public bool TransaccionAbierta => _transaccionAbierta;
    public bool LecturasEnPausa => _transaccionAbierta && _soloControl;
    /// <summary>En la transacción abierta el jugador solo ha dado órdenes de control (ver <see cref="IMotorSql.LecturasEnPausa"/>).</summary>
    private bool _soloControl;

    public MotorPostgres(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "No hay conexión PostgreSQL: arranca el contenedor del juego desde ⚙ Entorno virtual.");

        try
        {
            var connection = new NpgsqlConnection(connectionString);
            try
            {
                connection.Open();
                _conexion = connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "No se pudo conectar con el contenedor PostgreSQL del juego (sqlquest-pg). Revísalo en ⚙ Entorno virtual. Detalle: " + ex.Message,
                ex);
        }
    }

    public void Dispose() => _conexion.Dispose();

    public List<LineaSalida> EjecutarJugador(string sql, out List<ResultadoConsulta> consultas)
    {
        var lineas = new List<LineaSalida>();
        consultas = new List<ResultadoConsulta>();
        var sentencias = SqlScriptSplitter.Split(sql);
        if (sentencias.Count == 0)
        {
            lineas.Add(new LineaSalida("No se detectó ninguna sentencia SQL (¿solo comentarios?).", "info"));
            return lineas;
        }

        foreach (var sentencia in sentencias)
        {
            try
            {
                var (resultado, cambios) = EjecutarUna(sentencia);
                AnotarSentenciaJugador(sentencia);
                if (resultado is not null)
                {
                    consultas.Add(resultado);
                    lineas.Add(new LineaSalida(MotorSql.FormatearTabla(resultado.Columnas, resultado.Filas, MaxFilasMostradas), "tabla"));
                    if (resultado.Filas.Count == 0)
                        lineas.Add(new LineaSalida("La consulta devolvió 0 filas.", "info"));
                }
                else if (cambios > 0)
                {
                    lineas.Add(new LineaSalida($"OK — {cambios} fila(s) afectadas.", "exito"));
                }
                else
                {
                    lineas.Add(new LineaSalida("OK — comando PostgreSQL ejecutado.", "exito"));
                }
            }
            // también los errores al leer los valores (como en MotorMySql): SELECT 'NaN'::numeric o factorial(30)
            // no caben en un decimal de .NET y Npgsql lanza InvalidCastException/OverflowException al convertirlos
            catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or ArgumentException or InvalidCastException
                                           or FormatException or OverflowException or System.IO.IOException)
            {
                AnotarSentenciaJugador(sentencia);
                lineas.Add(new LineaSalida("ERROR PostgreSQL: " + MensajeAmigable(ex.Message), "error"));
                lineas.Add(new LineaSalida("La ejecución se detuvo. Corrige el SQL y reinicia el escenario para descartar cambios parciales.", "info"));
                return lineas;
            }
        }

        return lineas;
    }

    public void EjecutarSetup(string sql)
    {
        foreach (var sentencia in SqlScriptSplitter.Split(sql))
            EjecutarUna(sentencia);
    }

    /// <summary>
    /// Lectura interna del juego (paneles, oficina, objetivos). Dentro de la transacción del jugador va en un SAVEPOINT:
    /// en PostgreSQL un error (tabla sin permiso, política RLS…) aborta la transacción entera, y el jugador
    /// perdería su trabajo por una consulta que ni siquiera escribió.
    /// </summary>
    public ResultadoConsulta? Consultar(string sql)
    {
        var protegida = _transaccionAbierta && Interna("SAVEPOINT sqlquest_lectura");
        try
        {
            ResultadoConsulta? ultima = null;
            foreach (var sentencia in SqlScriptSplitter.Split(sql))
            {
                var (resultado, _) = EjecutarUna(sentencia);
                if (resultado is not null) ultima = resultado;
            }
            if (protegida) Interna("RELEASE SAVEPOINT sqlquest_lectura");
            return ultima;
        }
        catch
        {
            if (protegida && Interna("ROLLBACK TO SAVEPOINT sqlquest_lectura")) Interna("RELEASE SAVEPOINT sqlquest_lectura");
            return null;
        }
    }

    /// <summary>Orden interna sin resultado; false si falla (p. ej. la transacción ya estaba abortada).</summary>
    private bool Interna(string sql)
    {
        try
        {
            using var command = _conexion.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
            return true;
        }
        catch { return false; }
    }

    /// <summary>Tras cada sentencia del jugador: ¿sigue sin haber leído ni cambiado datos en su transacción?</summary>
    private void AnotarSentenciaJugador(string sentencia)
    {
        var c = Cabecera(sentencia).ToUpperInvariant();
        if (!_transaccionAbierta) _soloControl = false;
        else if (ControlTransaccion.Abre(c)) _soloControl = true;
        else if (!ControlTransaccion.SoloControl(c)) _soloControl = false;
    }

    public List<string> NombresTablas()
    {
        const string sql = @"
            SELECT table_name
            FROM information_schema.tables
            WHERE table_schema = current_schema()
              AND table_type IN ('BASE TABLE', 'VIEW', 'FOREIGN')
            ORDER BY table_name;";
        var result = Consultar(sql);
        return result?.Filas.Select(row => row[0]).ToList() ?? new List<string>();
    }

    public string ContenidoTabla(string tabla)
    {
        var identificador = "\"" + tabla.Replace("\"", "\"\"") + "\"";
        var result = Consultar($"SELECT * FROM {identificador} LIMIT {MaxFilasMostradas}");
        var count = Consultar($"SELECT COUNT(*) FROM {identificador}");
        if (result is null) return "(no se pudo leer la tabla)";

        var text = MotorSql.FormatearTabla(result.Columnas, result.Filas, MaxFilasMostradas);
        if (count is not null && count.Filas.Count == 1 && long.TryParse(count.Filas[0][0], out var total) && total > MaxFilasMostradas)
            text += Environment.NewLine + $"… {total - MaxFilasMostradas} fila(s) más en la tabla";
        return text;
    }

    private static readonly System.Text.RegularExpressions.Regex OrdenLenta = new(
        @"^\s*(?:(?:CREATE|DROP|ALTER)\s+DATABASE|CHECKPOINT|VACUUM|REINDEX\s+DATABASE|CLUSTER)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    private (ResultadoConsulta?, int) EjecutarUna(string sentencia)
    {
        using var command = _conexion.CreateCommand();
        command.CommandText = sentencia;
        var header = Cabecera(sentencia);
        // CREATE/DROP DATABASE, CHECKPOINT y VACUUM esperan a un checkpoint: con el disco del contenedor lento
        // pueden tardar más de los 30 s por defecto (se vio sync=23 s) y abortar la preparación de la misión
        if (OrdenLenta.IsMatch(header)) command.CommandTimeout = 120;

        if (EsConsulta(header))
        {
            using var reader = command.ExecuteReader();
            if (reader.FieldCount == 0)
            {
                ActualizarTransaccion(header);
                return (null, 0);
            }

            var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
            var rows = new List<string[]>();
            while (reader.Read())
            {
                var row = new string[reader.FieldCount];
                for (var i = 0; i < reader.FieldCount; i++)
                    row[i] = reader.IsDBNull(i) ? "NULL"
                        // Npgsql devuelve un DATE como DateTime: sin esto salía «2026-12-01 00:00:00» y no
                        // coincidía con lo que muestra psql ni con lo que esperan las misiones (p. ej. la 208)
                        : reader.GetDataTypeName(i) == "date" && reader.GetValue(i) is DateTime dia
                            ? dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                            : Texto(reader.GetValue(i));
                rows.Add(row);
            }
            ActualizarTransaccion(header);
            return (new ResultadoConsulta(columns, rows), rows.Count);
        }

        var affected = command.ExecuteNonQuery();
        ActualizarTransaccion(header);
        return (null, affected);
    }

    private void ActualizarTransaccion(string header)
    {
        var c = header.Trim().ToUpperInvariant();
        if (ControlTransaccion.Abre(c)) _transaccionAbierta = true;
        else if (c.StartsWith("COMMIT", StringComparison.Ordinal) || c.StartsWith("END", StringComparison.Ordinal) ||
                 c.StartsWith("ABORT", StringComparison.Ordinal)) _transaccionAbierta = false;
        else if (c.StartsWith("ROLLBACK", StringComparison.Ordinal) && !c.Contains(" TO ", StringComparison.Ordinal)) _transaccionAbierta = false;
    }

    private static bool EsConsulta(string header)
    {
        var sql = header.TrimStart();
        if (sql.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) ||
            sql.StartsWith("WITH", StringComparison.OrdinalIgnoreCase) ||
            sql.StartsWith("VALUES", StringComparison.OrdinalIgnoreCase) ||
            sql.StartsWith("SHOW", StringComparison.OrdinalIgnoreCase) ||
            sql.StartsWith("TABLE", StringComparison.OrdinalIgnoreCase) ||
            sql.StartsWith("EXPLAIN", StringComparison.OrdinalIgnoreCase)) return true;

        return (sql.StartsWith("INSERT", StringComparison.OrdinalIgnoreCase) ||
                sql.StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase) ||
                sql.StartsWith("DELETE", StringComparison.OrdinalIgnoreCase) ||
                sql.StartsWith("MERGE", StringComparison.OrdinalIgnoreCase)) &&
               sql.Contains("RETURNING", StringComparison.OrdinalIgnoreCase);
    }

    private static string Cabecera(string statement)
    {
        var text = statement.TrimStart();
        while (true)
        {
            if (text.StartsWith("--", StringComparison.Ordinal))
            {
                var end = text.IndexOf('\n');
                text = end >= 0 ? text[(end + 1)..].TrimStart() : string.Empty;
            }
            else if (text.StartsWith("/*", StringComparison.Ordinal))
            {
                var end = text.IndexOf("*/", StringComparison.Ordinal);
                text = end >= 0 ? text[(end + 2)..].TrimStart() : string.Empty;
            }
            else return text;
        }
    }

    private static string Texto(object value) => value switch
    {
        null => "NULL",
        bool b => b ? "TRUE" : "FALSE",
        DateTime date => date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset date => date.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
        byte[] bytes => "\\x" + Convert.ToHexString(bytes).ToLowerInvariant(),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty,
        _ => value.ToString() ?? string.Empty
    };

    private static string MensajeAmigable(string message)
    {
        var firstLine = message.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "Error SQL desconocido.";
        return firstLine.Length > 220 ? firstLine[..220] + "…" : firstLine;
    }
}
