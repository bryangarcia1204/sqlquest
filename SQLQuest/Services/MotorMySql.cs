// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MySqlConnector;

namespace SQLQuest.Services;

/// <summary>
/// Motor MySQL 8 para la etapa MySQL. Se conecta al contenedor del sandbox
/// (nunca a un servidor del jugador fuera del contenedor) y admite scripts con DELIMITER como el cliente mysql.
/// </summary>
public sealed class MotorMySql : IMotorSql
{
    private const int MaxFilasMostradas = 15;
    private readonly MySqlConnection _conexion;
    private bool _transaccionAbierta;

    public string Dialecto => Dialectos.MySql;
    public string? RutaArchivo => null;
    public bool TransaccionAbierta => _transaccionAbierta;
    public bool LecturasEnPausa => _transaccionAbierta && _soloControl;
    /// <summary>En la transacción abierta el jugador solo ha dado órdenes de control (ver <see cref="IMotorSql.LecturasEnPausa"/>).</summary>
    private bool _soloControl;

    /// <summary>Descripción de la sesión: usuario@host:puerto/base.</summary>
    public string Descripcion { get; }

    public MotorMySql(string connectionString)
    {
        try
        {
            var c = new MySqlConnection(connectionString);
            try
            {
                c.Open();
                _conexion = c;
            }
            catch
            {
                c.Dispose();
                throw;
            }
            var b = new MySqlConnectionStringBuilder(connectionString);
            Descripcion = $"{b.UserID}@{b.Server}:{b.Port}/{b.Database}";
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "No se pudo conectar con MySQL. Comprueba que el contenedor sqlquest-mysql esté activo (Configuración del entorno) y que usuario/clave sean correctos. Detalle: " + ex.Message, ex);
        }
    }

    public void Dispose() => _conexion.Dispose();

    /// <summary>
    /// Corta por un DELIMITER propio («//», «$$»…) fuera de textos, identificadores y comentarios, como el
    /// cliente mysql. Con un Split simple, un 'a//b' dentro de un procedimiento partía la sentencia.
    /// </summary>
    internal static List<string> PartirPorDelimitador(string texto, string delim)
    {
        var partes = new List<string>();
        var inicio = 0;
        char comilla = '\0';          // ' " ` en curso
        var comentarioLinea = false;
        var comentarioBloque = false;
        for (var i = 0; i < texto.Length; i++)
        {
            var c = texto[i];
            var sig = i + 1 < texto.Length ? texto[i + 1] : '\0';
            if (comentarioLinea) { if (c == '\n') comentarioLinea = false; continue; }
            if (comentarioBloque) { if (c == '*' && sig == '/') { comentarioBloque = false; i++; } continue; }
            if (comilla != '\0')
            {
                if (c == '\\' && comilla != '`') i++;                         // \' escapa en MySQL
                else if (c == comilla && sig == comilla) i++;                  // '' doblada
                else if (c == comilla) comilla = '\0';
                continue;
            }
            if (c is '\'' or '"' or '`') { comilla = c; continue; }
            if (c == '#' || (c == '-' && sig == '-' && (i + 2 >= texto.Length || char.IsWhiteSpace(texto[i + 2])))) { comentarioLinea = true; continue; }
            if (c == '/' && sig == '*') { comentarioBloque = true; i++; continue; }
            if (string.CompareOrdinal(texto, i, delim, 0, delim.Length) == 0)
            {
                partes.Add(texto[inicio..i]);
                i += delim.Length - 1;
                inicio = i + 1;
            }
        }
        if (inicio < texto.Length) partes.Add(texto[inicio..]);
        return partes;
    }

    /// <summary>Divide un script respetando DELIMITER (procedimientos, triggers, eventos).</summary>
    public static List<string> Dividir(string? sql)
    {
        var res = new List<string>();
        if (string.IsNullOrWhiteSpace(sql)) return res;
        var delimitador = ";";
        var bloque = new StringBuilder();

        void Volcar()
        {
            if (bloque.Length == 0) return;
            var texto = bloque.ToString();
            bloque.Clear();
            if (delimitador == ";") res.AddRange(SqlScriptSplitter.Split(texto, barraEscapa: true));
            else
            {
                foreach (var parte in PartirPorDelimitador(texto, delimitador))
                    if (!string.IsNullOrWhiteSpace(parte) && TieneCodigo(parte)) res.Add(parte.Trim());
            }
        }

        foreach (var linea in sql.Replace("\r", "").Split('\n'))
        {
            var m = Regex.Match(linea, @"^\s*DELIMITER\s+(\S+)\s*$", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                Volcar();
                delimitador = m.Groups[1].Value;
                continue;
            }
            bloque.Append(linea).Append('\n');
        }
        Volcar();
        return res;
    }

    private static bool TieneCodigo(string s) =>
        s.Split('\n').Any(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith("--", StringComparison.Ordinal));

    public List<LineaSalida> EjecutarJugador(string sql, out List<ResultadoConsulta> consultas)
    {
        var lineas = new List<LineaSalida>();
        consultas = new List<ResultadoConsulta>();
        var sentencias = Dividir(sql);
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
                    lineas.Add(new LineaSalida(resultado.Filas.Count == 0 ? "Empty set" : $"{resultado.Filas.Count} row(s) in set", "info"));
                }
                else
                {
                    lineas.Add(new LineaSalida($"Query OK, {Math.Max(0, cambios)} row(s) affected", "exito"));
                }
            }
            catch (MySqlException ex)
            {
                lineas.Add(new LineaSalida($"ERROR {ex.Number} ({ex.SqlState}): {ex.Message}", "error"));
                lineas.Add(new LineaSalida("La ejecución se detuvo. Corrige el SQL; si dejaste una transacción a medias usa ROLLBACK.", "info"));
                return lineas;
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or InvalidCastException or FormatException or OverflowException or System.IO.IOException)
            {
                lineas.Add(new LineaSalida("ERROR MySQL: " + ex.Message, "error"));
                return lineas;
            }
        }
        return lineas;
    }

    public void EjecutarSetup(string sql)
    {
        foreach (var s in Dividir(sql)) EjecutarUna(s);
    }

    public ResultadoConsulta? Consultar(string sql)
    {
        try
        {
            ResultadoConsulta? ultima = null;
            foreach (var s in Dividir(sql))
            {
                var (r, _) = EjecutarUna(s);
                if (r is not null) ultima = r;
            }
            return ultima;
        }
        catch
        {
            return null;
        }
    }

    public List<string> NombresTablas()
    {
        var r = Consultar("SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() ORDER BY TABLE_NAME");
        return r?.Filas.Select(f => f[0]).ToList() ?? new List<string>();
    }

    public string ContenidoTabla(string tabla)
    {
        var id = "`" + tabla.Replace("`", "``") + "`";
        var r = Consultar($"SELECT * FROM {id} LIMIT {MaxFilasMostradas}");
        var n = Consultar($"SELECT COUNT(*) FROM {id}");
        if (r is null) return "(no se pudo leer la tabla)";
        var texto = MotorSql.FormatearTabla(r.Columnas, r.Filas, MaxFilasMostradas);
        if (n is not null && n.Filas.Count == 1 && long.TryParse(n.Filas[0][0], out var total) && total > MaxFilasMostradas)
            texto += Environment.NewLine + $"… {total - MaxFilasMostradas} fila(s) más en la tabla";
        return texto;
    }

    private (ResultadoConsulta?, int) EjecutarUna(string sentencia)
    {
        using var cmd = _conexion.CreateCommand();
        cmd.CommandText = sentencia;
        cmd.CommandTimeout = 90; // el disco del contenedor puede ser lento con DDL
        using var reader = cmd.ExecuteReader();
        ResultadoConsulta? ultimo = null;
        do
        {
            if (reader.FieldCount == 0) continue;
            var columnas = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
            var filas = new List<string[]>();
            while (reader.Read())
            {
                var fila = new string[reader.FieldCount];
                for (var i = 0; i < reader.FieldCount; i++)
                    fila[i] = reader.IsDBNull(i) ? "NULL" : Texto(reader.GetValue(i), reader.GetDataTypeName(i));
                filas.Add(fila);
            }
            ultimo = new ResultadoConsulta(columnas, filas);
        } while (reader.NextResult());
        var afectadas = reader.RecordsAffected;
        ActualizarTransaccion(sentencia);
        return (ultimo, afectadas);
    }

    /// <summary>Tras cada sentencia del jugador: ¿sigue sin haber leído ni cambiado datos en su transacción?</summary>
    private void AnotarSentenciaJugador(string sentencia)
    {
        var c = Regex.Replace(sentencia, @"^(\s*(--[^\n]*\n|/\*.*?\*/))*\s*", "", RegexOptions.Singleline).ToUpperInvariant();
        if (!_transaccionAbierta) _soloControl = false;
        else if (ControlTransaccion.Abre(c)) _soloControl = true;
        else if (!ControlTransaccion.SoloControl(c)) _soloControl = false;
    }

    private void ActualizarTransaccion(string sentencia)
    {
        var c = Regex.Replace(sentencia, @"^(\s*(--[^\n]*\n|/\*.*?\*/))*\s*", "", RegexOptions.Singleline).ToUpperInvariant();
        if (c.StartsWith("BEGIN") || c.StartsWith("START TRANSACTION")) _transaccionAbierta = true;
        else if (c.StartsWith("COMMIT")) _transaccionAbierta = false;
        else if (c.StartsWith("ROLLBACK") && !c.Contains(" TO ")) _transaccionAbierta = false;
        // MySQL confirma la transacción en curso antes del DDL (commit implícito): ya no hay nada pendiente.
        // Las tablas TEMPORARY son la excepción documentada.
        else if (CommitImplicito.IsMatch(c) && !c.Contains(" TEMPORARY ")) _transaccionAbierta = false;
    }

    private static readonly Regex CommitImplicito = new(
        @"^(CREATE|ALTER|DROP|RENAME|TRUNCATE|GRANT|REVOKE|LOCK\s+TABLES|UNLOCK\s+TABLES|ANALYZE|OPTIMIZE|REPAIR)\b",
        RegexOptions.Compiled);

    /// <summary>
    /// Valor como texto. Las fechas se formatean según el tipo de la columna (como el cliente mysql): un DATE
    /// sale «2026-12-01» y un DATETIME a medianoche conserva «00:00:00» (antes la perdía y no coincidía).
    /// </summary>
    private static string Texto(object v, string tipo = "") => v switch
    {
        bool b => b ? "1" : "0",
        DateTime d => tipo.Equals("DATE", StringComparison.OrdinalIgnoreCase)
            ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        byte[] bytes => "0x" + Convert.ToHexString(bytes),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture) ?? "",
        _ => v.ToString() ?? ""
    };
}
