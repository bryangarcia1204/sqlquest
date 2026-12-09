using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace SQLQuest.Services;

/// <summary>Resultado de una consulta SELECT: columnas y filas como texto.</summary>
public class ResultadoConsulta
{
    public List<string> Columnas { get; }
    public List<string[]> Filas { get; }

    public ResultadoConsulta(List<string> columnas, List<string[]> filas)
    {
        Columnas = columnas;
        Filas = filas;
    }
}

/// <summary>Una linea de salida del motor para el log del juego.</summary>
public class LineaSalida
{
    public string Texto { get; }
    /// <summary>Clase de la linea: "info", "exito", "error", "pista", "sql", "tabla".</summary>
    public string Clase { get; }

    public LineaSalida(string texto, string clase)
    {
        Texto = texto;
        Clase = clase;
    }
}

/// <summary>
/// Motor del juego: una base de datos SQLite REAL en memoria sobre la que el
/// jugador ejecuta su SQL. Es el mismo motor que usan las bases reales, asi
/// que todo lo aprendido aqui funciona igual en SQLite/MariaDB/etc.
/// </summary>
public class MotorSql : IDisposable
{
    private const int MaxFilasMostradas = 15;
    private const int AnchoMaximoColumna = 30;

    private readonly SqliteConnection _conexion;
    private bool _transaccionAbierta;

    /// <summary>Ruta del archivo .db real; null si la base esta en memoria.</summary>
    public string? RutaArchivo { get; }

    /// <summary>True si el jugador hizo BEGIN y todavia no COMMIT/ROLLBACK.</summary>
    public bool TransaccionAbierta => _transaccionAbierta;

    /// <summary>Base de datos en memoria.</summary>
    public MotorSql() : this(null)
    {
    }

    /// <summary>
    /// Crea la base de datos. Con ruta, se crea un archivo SQLite REAL (nuevo,
    /// vacio) que luego se puede abrir con sqlite3 o DB Browser; si no se puede
    /// crear el archivo, se usa memoria para que el juego nunca se rompa.
    /// </summary>
    public MotorSql(string? rutaArchivo)
    {
        SqliteConnection? conexion = null;
        string? ruta = null;

        if (!string.IsNullOrWhiteSpace(rutaArchivo))
        {
            try
            {
                var carpeta = Path.GetDirectoryName(rutaArchivo);
                if (!string.IsNullOrEmpty(carpeta)) Directory.CreateDirectory(carpeta);
                if (File.Exists(rutaArchivo)) File.Delete(rutaArchivo);
                if (File.Exists(rutaArchivo + "-journal")) File.Delete(rutaArchivo + "-journal");

                conexion = new SqliteConnection($"Data Source={rutaArchivo};Pooling=False");
                conexion.Open();
                ruta = rutaArchivo;
            }
            catch (Exception)
            {
                conexion?.Dispose();
                conexion = null;
            }
        }

        if (conexion is null)
        {
            conexion = new SqliteConnection("Data Source=:memory:");
            conexion.Open();
        }

        _conexion = conexion;
        RutaArchivo = ruta;

        // En el banco se respetan las claves ajenas: activamos el pragma.
        EjecutarPrivado("PRAGMA foreign_keys = ON;");
    }

    /// <summary>Cierra la conexion (libera el archivo .db para poder recrearlo).</summary>
    public void Dispose()
    {
        _conexion.Dispose();
    }

    // ------------------------------------------------------------------
    //  Ejecucion del SQL del jugador
    // ------------------------------------------------------------------

    /// <summary>
    /// Ejecuta el script del jugador sentencia a sentencia. Si una sentencia
    /// falla, se detiene (como una transaccion fallida) y se explica el error.
    /// Devuelve las lineas para el log y, por referencia, el resultado de TODAS
    /// las consultas del script (para los objetivos tipo "consulta": basta con
    /// que alguna de ellas coincida, no solo la ultima).
    /// </summary>
    public List<LineaSalida> EjecutarJugador(string sql, out List<ResultadoConsulta> consultas)
    {
        var lineas = new List<LineaSalida>();
        consultas = new List<ResultadoConsulta>();

        var sentencias = DividirSentencias(sql);
        if (sentencias.Count == 0)
        {
            lineas.Add(new LineaSalida("No se detectó ninguna sentencia SQL (¿solo comentarios?)", "info"));
            return lineas;
        }

        foreach (var sentencia in sentencias)
        {
            try
            {
                var (resultado, cambios) = EjecutarUna(sentencia);
                if (resultado is not null)
                {
                    consultas.Add(resultado);
                    lineas.Add(new LineaSalida(
                        FormatearTabla(resultado.Columnas, resultado.Filas, MaxFilasMostradas), "tabla"));
                    if (resultado.Filas.Count == 0)
                    {
                        lineas.Add(new LineaSalida("(la consulta devolvió 0 filas)", "info"));
                    }
                }
                else if (cambios > 0)
                {
                    lineas.Add(new LineaSalida($"OK — {cambios} fila(s) afectadas", "exito"));
                }
                else
                {
                    lineas.Add(new LineaSalida("OK — comando ejecutado", "exito"));
                }
            }
            catch (SqliteException ex)
            {
                lineas.Add(new LineaSalida("ERROR: " + MensajeAmigable(ex.Message), "error"));
                lineas.Add(new LineaSalida("Se detuvo la ejecución: corrige el error y vuelve a ejecutar.", "info"));
                return lineas;
            }
        }

        return lineas;
    }

    /// <summary>Ejecuta un script de preparacion interno (setup de la mision).</summary>
    public void EjecutarSetup(string sql)
    {
        foreach (var sentencia in DividirSentencias(sql))
        {
            EjecutarUna(sentencia);
        }
    }

    /// <summary>
    /// Ejecuta una consulta de verificacion (objetivo) y devuelve su resultado;
    /// null si no es una consulta o falla.
    /// </summary>
    public ResultadoConsulta? Consultar(string sql)
    {
        try
        {
            var (resultado, _) = EjecutarUna(sql);
            return resultado;
        }
        catch (SqliteException)
        {
            return null;
        }
    }

    /// <summary>Nombres de las tablas visibles del jugador (sin las internas de SQLite).</summary>
    public List<string> NombresTablas()
    {
        var res = Consultar("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name");
        return res?.Filas.Select(f => f[0]).ToList() ?? new List<string>();
    }

    /// <summary>Contenido de una tabla formateado como tabla ASCII.</summary>
    public string ContenidoTabla(string tabla)
    {
        var res = Consultar($"SELECT * FROM \"{tabla.Replace("\"", "\"\"")}\" LIMIT {MaxFilasMostradas}");
        var conteo = Consultar($"SELECT COUNT(*) FROM \"{tabla.Replace("\"", "\"\"")}\"");
        if (res is null) return "(no se pudo leer la tabla)";

        var sb = new StringBuilder();
        sb.AppendLine(FormatearTabla(res.Columnas, res.Filas, MaxFilasMostradas));
        if (conteo is not null && conteo.Filas.Count == 1 &&
            long.TryParse(conteo.Filas[0][0], out var total) && total > MaxFilasMostradas)
        {
            sb.AppendLine($"… {total - MaxFilasMostradas} fila(s) más en la tabla");
        }
        return sb.ToString().TrimEnd();
    }

    // ------------------------------------------------------------------
    //  Evaluacion de objetivos (misma normalizacion que usa el validador)
    // ------------------------------------------------------------------

    /// <summary>
    /// Comprueba si el resultado obtenido coincide con las filas esperadas.
    /// Los numeros se comparan por valor (3 == 3.0) y el texto, sin distinguir
    /// mayusculas. Si ordenExacto es false, el orden de las filas no importa.
    /// </summary>
    public static bool Coincide(ResultadoConsulta? obtenida, List<List<string>> esperadas, bool ordenExacto)
    {
        if (obtenida is null) return false;
        if (obtenida.Filas.Count != esperadas.Count) return false;
        if (esperadas.Count > 0 && obtenida.Filas[0].Length != esperadas[0].Count) return false;

        var obs = obtenida.Filas.Select(f => f.Select(Normalizar).ToList()).ToList();
        var exp = esperadas.Select(f => f.Select(Normalizar).ToList()).ToList();

        if (ordenExacto)
        {
            for (var i = 0; i < obs.Count; i++)
            {
                if (!FilaIgual(obs[i], exp[i])) return false;
            }
            return true;
        }

        return obs.OrderBy(f => string.Join("\u0001", f), StringComparer.Ordinal).ToList()
            .Zip(exp.OrderBy(f => string.Join("\u0001", f), StringComparer.Ordinal).ToList(),
                (a, b) => FilaIgual(a, b)).All(x => x);
    }

    private static bool FilaIgual(List<string> a, List<string> b)
    {
        for (var i = 0; i < a.Count; i++)
        {
            if (!CeldaIgual(a[i], b[i])) return false;
        }
        return true;
    }

    private static bool CeldaIgual(string a, string b)
    {
        var numA = ParsearNumero(a);
        var numB = ParsearNumero(b);
        if (numA.HasValue && numB.HasValue)
        {
            return Math.Abs(numA.Value - numB.Value) < 0.000001;
        }
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private static double? ParsearNumero(string texto)
    {
        return double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
            ? n
            : (double?)null;
    }

    private static string Normalizar(string celda)
    {
        var num = ParsearNumero(celda.Trim());
        return num.HasValue ? num.Value.ToString("0.######", CultureInfo.InvariantCulture)
                            : celda.Trim().ToLowerInvariant();
    }

    // ------------------------------------------------------------------
    //  Ejecucion interna
    // ------------------------------------------------------------------

    private (ResultadoConsulta?, int) EjecutarUna(string sentencia)
    {
        using var cmd = _conexion.CreateCommand();
        cmd.CommandText = sentencia;

        var cabeceraSql = Cabecera(sentencia);
        if (EsConsulta(cabeceraSql))
        {
            using var reader = cmd.ExecuteReader();
            var columnas = new List<string>();
            for (var i = 0; i < reader.FieldCount; i++)
            {
                columnas.Add(reader.GetName(i));
            }
            var filas = new List<string[]>();
            while (reader.Read())
            {
                var fila = new string[reader.FieldCount];
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    fila[i] = reader.IsDBNull(i) ? "NULL" : Texto(reader.GetValue(i));
                }
                filas.Add(fila);
            }
            return (new ResultadoConsulta(columnas, filas), filas.Count);
        }

        var cambios = cmd.ExecuteNonQuery();
        ActualizarTransaccion(cabeceraSql);
        return (null, cambios);
    }

    /// <summary>Lleva la cuenta de si hay una transaccion abierta (BEGIN sin COMMIT/ROLLBACK).</summary>
    private void ActualizarTransaccion(string cabecera)
    {
        var c = cabecera.Trim().ToUpperInvariant();
        if (c.StartsWith("BEGIN", StringComparison.Ordinal))
        {
            _transaccionAbierta = true;
        }
        else if (c.StartsWith("COMMIT", StringComparison.Ordinal) ||
                 c.StartsWith("END", StringComparison.Ordinal))
        {
            _transaccionAbierta = false;
        }
        else if (c.StartsWith("ROLLBACK", StringComparison.Ordinal) &&
                 !c.Contains(" TO ", StringComparison.Ordinal))
        {
            _transaccionAbierta = false;
        }
    }

    private void EjecutarPrivado(string sentencia)
    {
        using var cmd = _conexion.CreateCommand();
        cmd.CommandText = sentencia;
        cmd.ExecuteNonQuery();
    }

    private static string Cabecera(string sentencia)
    {
        // Quita comentarios iniciales para detectar el tipo de sentencia.
        var s = sentencia.TrimStart();
        string anterior;
        do
        {
            anterior = s;
            if (s.StartsWith("--", StringComparison.Ordinal))
            {
                var idx = s.IndexOf('\n');
                s = idx >= 0 ? s[(idx + 1)..].TrimStart() : string.Empty;
            }
            else if (s.StartsWith("/*", StringComparison.Ordinal))
            {
                var fin = s.IndexOf("*/", StringComparison.Ordinal);
                s = fin >= 0 && fin + 2 <= s.Length ? s[(fin + 2)..].TrimStart() : string.Empty;
            }
        } while (s != anterior && s.Length > 0);
        return s;
    }

    private static bool EsConsulta(string cabecera) =>
        cabecera.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) ||
        cabecera.StartsWith("PRAGMA", StringComparison.OrdinalIgnoreCase) ||
        cabecera.StartsWith("WITH", StringComparison.OrdinalIgnoreCase) ||
        cabecera.StartsWith("VALUES", StringComparison.OrdinalIgnoreCase);

    private static string Texto(object valor) => valor switch
    {
        null => "NULL",
        long l => l.ToString(),
        int i => i.ToString(),
        double d => d.ToString("0.######", CultureInfo.InvariantCulture),
        decimal m => m.ToString("0.######", CultureInfo.InvariantCulture),
        string s => s,
        _ => valor.ToString() ?? string.Empty
    };

    // ------------------------------------------------------------------
    //  Divisor de sentencias (respeta cadenas y comentarios)
    // ------------------------------------------------------------------

    public static List<string> DividirSentencias(string sql)
    {
        var sentencias = new List<string>();
        var sb = new StringBuilder();
        var enCadena = false;
        var enLinea = false;
        var enBloque = false;

        for (var i = 0; i < sql.Length; i++)
        {
            var c = sql[i];
            var haySiguiente = i + 1 < sql.Length;
            var siguiente = haySiguiente ? sql[i + 1] : '\0';

            if (enLinea)
            {
                sb.Append(c);
                if (c == '\n') enLinea = false;
                continue;
            }
            if (enBloque)
            {
                sb.Append(c);
                if (c == '*' && siguiente == '/')
                {
                    sb.Append('/');
                    i++;
                    enBloque = false;
                }
                continue;
            }
            if (enCadena)
            {
                sb.Append(c);
                if (c == '\'')
                {
                    if (siguiente == '\'')   // '' es una comilla escapada dentro de la cadena
                    {
                        sb.Append('\'');
                        i++;
                    }
                    else
                    {
                        enCadena = false;
                    }
                }
                continue;
            }

            if (c == '-' && siguiente == '-')
            {
                enLinea = true;
                sb.Append(c);
                continue;
            }
            if (c == '/' && siguiente == '*')
            {
                enBloque = true;
                sb.Append(c);
                continue;
            }
            if (c == '\'')
            {
                enCadena = true;
                sb.Append(c);
                continue;
            }
            if (c == ';')
            {
                sentencias.Add(sb.ToString());
                sb.Clear();
                continue;
            }
            sb.Append(c);
        }
        sentencias.Add(sb.ToString());

        return sentencias.Where(TieneCodigo).ToList();
    }

    private static bool TieneCodigo(string s)
    {
        var sinComentarios = Regex.Replace(s, @"--[^\n]*|/\*.*?\*/", " ", RegexOptions.Singleline);
        return sinComentarios.Trim().Length > 0;
    }

    // ------------------------------------------------------------------
    //  Mensajes de error y formato de tablas
    // ------------------------------------------------------------------

    private static string MensajeAmigable(string mensaje)
    {
        var detalle = mensaje.Length > 160 ? mensaje[..160] + "…" : mensaje;
        string? nombre = null;
        var idx = mensaje.IndexOf('\'');
        if (idx >= 0)
        {
            var fin = mensaje.IndexOf('\'', idx + 1);
            if (fin > idx) nombre = mensaje[(idx + 1)..fin];
        }

        if (mensaje.Contains("no such table"))
            return $"La tabla '{nombre}' no existe. ¿La creaste con CREATE TABLE o revisaste el nombre? [{detalle}]";
        if (mensaje.Contains("no such column"))
            return $"La columna '{nombre}' no existe. Revisa el nombre o haz SELECT * para ver las columnas. [{detalle}]";
        if (mensaje.Contains("syntax error"))
            return $"Error de SINTAXIS SQL cerca de '{nombre}'. Revisa comas, paréntesis y comillas. [{detalle}]";
        if (mensaje.Contains("UNIQUE constraint"))
            return $"Valor duplicado en una columna única: '{nombre}' ya existe. [{detalle}]";
        if (mensaje.Contains("NOT NULL constraint"))
            return $"La columna '{nombre}' es NOT NULL: no admite valores nulos o vacíos. [{detalle}]";
        if (mensaje.Contains("FOREIGN KEY constraint"))
            return "Violación de clave ajena: el valor referenciado no existe en la tabla padre. [detalle: " + detalle + "]";
        if (mensaje.Contains("within a transaction"))
            return "Ya hay una transacción abierta: haz COMMIT o ROLLBACK antes de abrir otra. [" + detalle + "]";
        if (mensaje.Contains("no transaction is active"))
            return "No hay ninguna transacción activa: falta el BEGIN inicial. [" + detalle + "]";
        if (mensaje.Contains("no such function"))
            return $"La función '{nombre}' no existe en SQLite. Revisa la lista de funciones. [{detalle}]";
        return mensaje;
    }

    /// <summary>Formatea un resultado como tabla ASCII con cajas (estilo terminal).</summary>
    public static string FormatearTabla(List<string> columnas, List<string[]> filas, int maxFilas)
    {
        var n = columnas.Count;
        var anchos = new int[n];
        for (var i = 0; i < n; i++)
        {
            var ancho = columnas[i].Length;
            foreach (var fila in filas)
            {
                if (i < fila.Length) ancho = Math.Max(ancho, (fila[i] ?? "").Length);
            }
            anchos[i] = Math.Min(AnchoMaximoColumna, Math.Max(3, ancho));
        }

        string Separador(char izq, char medio, char der)
        {
            var b = new StringBuilder();
            b.Append(izq);
            for (var i = 0; i < n; i++)
            {
                b.Append('─', anchos[i] + 2);
                b.Append(i == n - 1 ? der : medio);
            }
            return b.ToString();
        }

        string Fila(string[] valores)
        {
            var b = new StringBuilder();
            b.Append('│');
            for (var i = 0; i < n; i++)
            {
                b.Append(' ').Append(Celda(valores != null && i < valores.Length ? valores[i] : "", anchos[i])).Append(" │");
            }
            return b.ToString();
        }

        var sb = new StringBuilder();
        sb.AppendLine(Separador('┌', '┬', '┐'));
        sb.AppendLine(Fila(columnas.ToArray()));
        sb.AppendLine(Separador('├', '┼', '┤'));

        var mostradas = Math.Min(filas.Count, maxFilas);
        for (var r = 0; r < mostradas; r++)
        {
            sb.AppendLine(Fila(filas[r]));
        }
        sb.Append(Separador('└', '┴', '┘'));

        if (filas.Count > maxFilas)
        {
            sb.AppendLine();
            sb.Append($"… {filas.Count - maxFilas} fila(s) más");
        }
        if (filas.Count == 0)
        {
            sb.AppendLine();
            sb.Append("(tabla vacía)");
        }
        return sb.ToString();
    }

    private static string Celda(string s, int ancho)
    {
        s = (s ?? "").Replace("\r", " ").Replace("\n", " ");
        if (s.Length > ancho) s = s[..(ancho - 1)] + "…";
        return s.PadRight(ancho);
    }
}
