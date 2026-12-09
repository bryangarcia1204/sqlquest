// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SQLQuest.Services;

/// <summary>
/// Separa scripts SQL respetando comillas, comentarios y cuerpos dollar-quoted
/// de PostgreSQL (por ejemplo, funciones PL/pgSQL con varios punto y coma), y el cuerpo
/// <c>BEGIN … END</c> de <c>CREATE TRIGGER</c> (SQLite no tiene DELIMITER: el trigger va entero).
/// </summary>
public static class SqlScriptSplitter
{
    /// <param name="barraEscapa">true en MySQL, donde «\'» escapa la comilla dentro de un texto. En PostgreSQL y
    /// SQLite la barra es un carácter normal ('C:\dir\' termina en la comilla), salvo en los textos E'…' de PostgreSQL.
    /// En MySQL además «#» abre un comentario de línea y no existen los textos $$…$$.</param>
    public static List<string> Split(string? sql, bool barraEscapa = false)
    {
        var mysql = barraEscapa;
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(sql)) return result;

        var current = new StringBuilder();
        var single = false;
        var singleConEscape = false;
        var doubleQuoted = false;
        var backtick = false;
        var bracket = false;
        var lineComment = false;
        var blockCommentDepth = 0;
        string? dollarTag = null;
        // primeras palabras de la sentencia actual (para reconocer CREATE [TEMP] TRIGGER) y profundidad BEGIN/CASE … END
        var palabras = new List<string>(3);
        var profundidad = 0;

        for (var i = 0; i < sql.Length; i++)
        {
            var c = sql[i];
            var next = i + 1 < sql.Length ? sql[i + 1] : '\0';

            if (lineComment)
            {
                current.Append(c);
                if (c == '\n') lineComment = false;
                continue;
            }

            if (blockCommentDepth > 0)
            {
                current.Append(c);
                if (c == '/' && next == '*')
                {
                    current.Append(next);
                    i++;
                    blockCommentDepth++;
                }
                else if (c == '*' && next == '/')
                {
                    current.Append(next);
                    i++;
                    blockCommentDepth--;
                }
                continue;
            }

            if (dollarTag is not null)
            {
                if (sql.AsSpan(i).StartsWith(dollarTag.AsSpan(), StringComparison.Ordinal))
                {
                    current.Append(dollarTag);
                    i += dollarTag.Length - 1;
                    dollarTag = null;
                }
                else current.Append(c);
                continue;
            }

            if (single)
            {
                current.Append(c);
                if (singleConEscape && c == '\\' && next != '\0')
                {
                    current.Append(next);
                    i++;
                }
                else if (c == '\'' && next == '\'')
                {
                    current.Append(next);
                    i++;
                }
                else if (c == '\'') single = false;
                continue;
            }

            if (doubleQuoted)
            {
                current.Append(c);
                if (c == '"' && next == '"')
                {
                    current.Append(next);
                    i++;
                }
                else if (c == '"') doubleQuoted = false;
                continue;
            }

            if (backtick)
            {
                current.Append(c);
                if (c == '`' && next == '`')
                {
                    current.Append(next);
                    i++;
                }
                else if (c == '`') backtick = false;
                continue;
            }

            if (bracket)
            {
                current.Append(c);
                if (c == ']') bracket = false;
                continue;
            }

            if (mysql && c == '#')
            {
                current.Append(c);
                lineComment = true;
                continue;
            }
            if (c == '-' && next == '-')
            {
                current.Append(c).Append(next);
                i++;
                lineComment = true;
                continue;
            }
            if (c == '/' && next == '*')
            {
                current.Append(c).Append(next);
                i++;
                blockCommentDepth = 1;
                continue;
            }
            if (c == '\'')
            {
                current.Append(c);
                single = true;
                // E'…' (PostgreSQL) sí usa la barra como escape
                var prefijoE = i > 0 && sql[i - 1] is 'E' or 'e' && (i < 2 || !(char.IsLetterOrDigit(sql[i - 2]) || sql[i - 2] == '_'));
                singleConEscape = barraEscapa || prefijoE;
                continue;
            }
            if (c == '"') { current.Append(c); doubleQuoted = true; continue; }
            if (c == '`') { current.Append(c); backtick = true; continue; }
            if (c == '[') { current.Append(c); bracket = true; continue; }

            if (IsIdentifierStart(c) && (i == 0 || !IsIdentifierPart(sql[i - 1])))
            {
                var fin = i + 1;
                while (fin < sql.Length && IsIdentifierPart(sql[fin])) fin++;
                var palabra = sql.Substring(i, fin - i);
                // «NEW.end» o «t.case» son columnas, no palabras clave
                var esColumna = i > 0 && sql[i - 1] == '.';
                current.Append(palabra);
                i = fin - 1;
                var mayus = palabra.ToUpperInvariant();
                if (palabras.Count < 3) palabras.Add(mayus);
                if (EsTrigger(palabras) && !esColumna)
                {
                    if (mayus is "BEGIN" or "CASE") profundidad++;
                    else if (mayus == "END" && profundidad > 0) profundidad--;
                }
                continue;
            }

            if (c == '$' && !mysql)
            {
                var end = sql.IndexOf('$', i + 1);
                if (end >= 0)
                {
                    var candidate = sql.Substring(i, end - i + 1);
                    var tagBody = candidate.Length >= 2 ? candidate[1..^1] : string.Empty;
                    if (tagBody.Length == 0 || (IsIdentifierStart(tagBody[0]) && tagBody.Skip(1).All(IsIdentifierPart)))
                    {
                        current.Append(candidate);
                        i = end;
                        dollarTag = candidate;
                        continue;
                    }
                }
            }

            if (c == ';' && profundidad == 0)
            {
                AddIfCode(result, current, mysql);
                current.Clear();
                palabras.Clear();
                continue;
            }

            current.Append(c);
        }

        AddIfCode(result, current, mysql);
        return result;
    }

    private static bool IsIdentifierStart(char c) => char.IsLetter(c) || c == '_';
    private static bool IsIdentifierPart(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static bool EsTrigger(List<string> p) =>
        p.Count >= 2 && p[0] == "CREATE" &&
        (p[1] == "TRIGGER" || (p.Count >= 3 && p[1] is "TEMP" or "TEMPORARY" && p[2] == "TRIGGER"));

    private static void AddIfCode(List<string> result, StringBuilder current, bool mysql)
    {
        var text = current.ToString().Trim();
        if (text.Length == 0) return;

        // Se descartan bloques que sólo contienen comentarios.
        var visible = text;
        while (true)
        {
            var trimmed = visible.TrimStart();
            if (trimmed.StartsWith("--", StringComparison.Ordinal) || (mysql && trimmed.StartsWith('#')))
            {
                var newline = trimmed.IndexOf('\n');
                visible = newline >= 0 ? trimmed[(newline + 1)..] : string.Empty;
                continue;
            }
            if (trimmed.StartsWith("/*", StringComparison.Ordinal))
            {
                var end = trimmed.IndexOf("*/", StringComparison.Ordinal);
                visible = end >= 0 ? trimmed[(end + 2)..] : string.Empty;
                continue;
            }
            visible = trimmed;
            break;
        }
        if (visible.Trim().Length > 0) result.Add(text);
    }
}
