// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace SQLQuest.Services;

/// <summary>Volcado .sql de una base SQLite (botón «Backup» del modo Empresa). Antes vivía dentro de MissionViewModel.</summary>
public static class CopiaSeguridadSqlite
{
    public sealed record Resultado(int Tablas, int Filas, string Sql);

    /// <summary>Genera el volcado: esquema, datos (con quote() para no perder tipos) e índices/vistas/triggers.
    /// Devuelve null si la base no tiene tablas.</summary>
    public static Resultado? Volcar(IMotorSql motor, DateTime fecha)
    {
        var tablas = motor.NombresTablas();
        if (tablas.Count == 0) return null;
        var sb = new StringBuilder();
        sb.AppendLine("-- BACKUP Bancomax generado por SQLQuest (modo empresarial)");
        sb.AppendLine("-- Fecha: " + fecha.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("-- Incluye esquema (CREATE TABLE), datos (INSERT) e índices, vistas y triggers.");
        sb.AppendLine();
        var totalFilas = 0;
        foreach (var tabla in tablas)
        {
            var creacion = motor.Consultar($"SELECT sql FROM sqlite_master WHERE type='table' AND name='{tabla.Replace("'", "''")}'");
            if (creacion is not null && creacion.Filas.Count == 1) sb.AppendLine(creacion.Filas[0][0] + ";");
            // quote() de SQLite escribe cada valor como literal exacto: '00123' sigue siendo texto,
            // 'NULL' no se convierte en NULL y los BLOB salen como X'..'
            var columnas = motor.Consultar($"SELECT name FROM pragma_table_info('{tabla.Replace("'", "''")}')");
            if (columnas is null || columnas.Filas.Count == 0) continue;
            var lista = string.Join(", ", columnas.Filas.Select(c => $"quote(\"{c[0].Replace("\"", "\"\"")}\")"));
            var datos = motor.Consultar($"SELECT {lista} FROM \"{tabla.Replace("\"", "\"\"")}\"");
            if (datos is null) continue;
            foreach (var fila in datos.Filas)
                sb.AppendLine($"INSERT INTO \"{tabla.Replace("\"", "\"\"")}\" VALUES ({string.Join(", ", fila)});");
            sb.AppendLine();
            totalFilas += datos.Filas.Count;
        }
        var extras = motor.Consultar("SELECT sql FROM sqlite_master WHERE sql IS NOT NULL AND type IN ('index', 'view', 'trigger') AND name NOT LIKE 'sqlite\\_%' ESCAPE '\\'");
        if (extras is not null)
            foreach (var e in extras.Filas) sb.AppendLine(e[0] + ";");
        return new Resultado(tablas.Count, totalFilas, sb.ToString());
    }

    /// <summary>Escribe el volcado en un ÚNICO archivo que se reescribe en cada copia (y borra los antiguos con fecha).</summary>
    public static string Guardar(string sql, string? carpeta = null)
    {
        carpeta ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest", "backups");
        Directory.CreateDirectory(carpeta);
        foreach (var viejo in Directory.GetFiles(carpeta, "backup_bancomax_*.sql"))
            try { File.Delete(viejo); } catch { }
        var ruta = Path.Combine(carpeta, "backup_bancomax.sql");
        ArchivoSeguro.Escribir(ruta, sql, conCopia: false);
        return ruta;
    }
}
