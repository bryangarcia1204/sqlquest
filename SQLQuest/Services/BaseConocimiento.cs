// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using SQLQuest.Models;

namespace SQLQuest.Services;

/// <summary>Una sección de documentación (apuntes, clase, ayuda o referencia).</summary>
public sealed class SeccionDoc
{
    public required string Fuente { get; init; }
    public required string Titulo { get; init; }
    public required string Texto { get; init; }
    public HashSet<string> Terminos { get; init; } = new();
}

/// <summary>
/// Base de conocimiento de la ayuda interactiva. Indexa por secciones los apuntes del curso
/// (LearningContent/*.md), la referencia del lenguaje Nexo, las clases y ayudas de todas las
/// misiones y la documentación de los bloques SQL. Responde preguntas libres con las secciones
/// más relevantes (búsqueda por términos sin tildes, con prioridad al tema de la misión).
/// </summary>
public static class BaseConocimiento
{
    private static List<SeccionDoc>? _secciones;
    private static readonly object Cerrojo = new();

    private static readonly HashSet<string> Vacias = new(StringComparer.Ordinal)
    {
        "el","la","los","las","un","una","unos","unas","de","del","al","a","en","y","o","u","que","como","para","por","con","sin",
        "es","son","se","su","sus","lo","le","les","mi","tu","me","te","mas","pero","si","no","ya","este","esta","esto","ese","esa",
        "hay","puedo","puede","hago","hacer","debo","cual","cuales","cuando","donde","porque","por que","que es","sobre","entre",
        "the","and","of","to","in","is","for","como","usar","uso","sirve","quiero","necesito","favor","ayuda"
    };

    /// <summary>Normaliza: minúsculas y sin tildes.</summary>
    public static string Normalizar(string texto)
    {
        var d = texto.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var c in d)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString();
    }

    public static HashSet<string> Terminos(string texto) =>
        Regex.Matches(Normalizar(texto), @"[a-z0-9_\-\>\@\$]{2,}")
            .Select(m => m.Value.Trim('-'))
            .Where(t => t.Length >= 2 && !Vacias.Contains(t))
            .ToHashSet();

    /// <summary>Carga perezosa del índice.</summary>
    public static List<SeccionDoc> Secciones(MissionBank? banco = null)
    {
        lock (Cerrojo)
        {
            if (_secciones is not null) return _secciones;
            var lista = new List<SeccionDoc>();
            try
            {
                var raiz = Path.Combine(AppContext.BaseDirectory, "LearningContent", "curso-bases-de-datos");
                if (Directory.Exists(raiz))
                {
                    foreach (var archivo in Directory.EnumerateFiles(raiz, "*.md", SearchOption.AllDirectories))
                    {
                        if (archivo.Contains("juego_csharp", StringComparison.Ordinal)) continue;
                        var modulo = Path.GetFileName(Path.GetDirectoryName(archivo)) ?? "";
                        lista.AddRange(DividirMarkdown(File.ReadAllText(archivo), $"Apuntes {modulo}/{Path.GetFileName(archivo)}"));
                    }
                }
                var referencia = Path.Combine(AppContext.BaseDirectory, "Docs", "REFERENCIA_NEXO.md");
                if (File.Exists(referencia)) lista.AddRange(DividirMarkdown(File.ReadAllText(referencia), "Referencia Nexo"));
            }
            catch
            {
                // sin apuntes: seguimos con lo embebido
            }

            if (banco is not null)
            {
                // las misiones de los retos de red repiten clase y ayudas en cada servidor: cada texto entra una sola vez
                var vistos = new HashSet<string>(StringComparer.Ordinal);
                foreach (var m in banco.Misiones)
                {
                    if (m.Clase is { Contenido.Length: > 0 } c && vistos.Add(c.Contenido))
                        lista.AddRange(DividirMarkdown(c.Contenido, $"Clase · {c.Titulo}"));
                    foreach (var a in m.Ayuda)
                        if (vistos.Add(a.Pregunta + "\n" + a.Respuesta))
                            lista.Add(Crear($"Ayuda · {m.Titulo}", a.Pregunta, a.Respuesta));
                }
            }

            foreach (var b in DocBloques.Todos)
                lista.Add(Crear("Documentación de bloques", b.Titulo, b.TextoCompleto));

            _secciones = lista;
            return lista;
        }
    }

    private static SeccionDoc Crear(string fuente, string titulo, string texto) => new()
    {
        Fuente = fuente,
        Titulo = titulo,
        Texto = texto.Trim(),
        Terminos = Terminos(titulo + " " + titulo + " " + texto)
    };

    /// <summary>Divide un Markdown en secciones por encabezados ## / ###.</summary>
    public static IEnumerable<SeccionDoc> DividirMarkdown(string md, string fuente)
    {
        var titulo = fuente;
        var sb = new StringBuilder();
        foreach (var linea in md.Replace("\r", "").Split('\n'))
        {
            var m = Regex.Match(linea, @"^#{1,4}\s+(.*)$");
            if (m.Success)
            {
                if (sb.ToString().Trim().Length > 0) yield return Crear(fuente, titulo, sb.ToString());
                sb.Clear();
                titulo = m.Groups[1].Value.Trim();
                continue;
            }
            sb.AppendLine(linea);
        }
        if (sb.ToString().Trim().Length > 0) yield return Crear(fuente, titulo, sb.ToString());
    }

    /// <summary>Busca las secciones más relevantes para una pregunta.</summary>
    public static List<(SeccionDoc Seccion, double Puntos)> Buscar(string pregunta, IEnumerable<string>? contexto = null, int maximo = 4, MissionBank? banco = null)
    {
        var q = Terminos(pregunta);
        if (q.Count == 0) return new();
        var ctx = contexto is null ? new HashSet<string>() : Terminos(string.Join(' ', contexto));
        var res = new List<(SeccionDoc, double)>();
        foreach (var s in Secciones(banco))
        {
            double p = 0;
            var tituloN = Normalizar(s.Titulo);
            foreach (var t in q)
            {
                if (s.Terminos.Contains(t)) p += 1.0 + (tituloN.Contains(t) ? 1.5 : 0);
                else if (t.Length >= 5 && s.Terminos.Any(x => x.StartsWith(t[..^1], StringComparison.Ordinal))) p += 0.5;
            }
            if (p <= 0) continue;
            p += 0.25 * ctx.Count(s.Terminos.Contains);
            if (s.Fuente.StartsWith("Ayuda", StringComparison.Ordinal)) p *= 1.15;
            p /= Math.Log(8 + s.Texto.Length / 400.0);
            res.Add((s, p));
        }
        return res.OrderByDescending(x => x.Item2).Take(maximo).ToList();
    }

    /// <summary>
    /// Clase por defecto para misiones antiguas (sin "clase"): elige el módulo del curso
    /// relacionado y devuelve sus secciones más cercanas al tema de la misión.
    /// </summary>
    public static ClaseMision ClasePorDefecto(Mission m)
    {
        var modulo = m.Campana == "banco"
            ? (m.Id <= 106 ? "01_fundamentos_sql" : m.Id <= 112 ? "02_sql_intermedio" : m.Id <= 114 ? "03_diseno_normalizacion" : "08_proyecto_final_banco")
            : m.Id switch
            {
                <= 4 => "01_fundamentos_sql",
                <= 7 => "02_sql_intermedio",
                8 => "03_diseno_normalizacion",
                14 => "06_seguridad_sql_injection",
                _ => "02_sql_intermedio"
            };
        var consulta = m.Titulo + " " + m.Briefing;
        var secciones = Buscar(consulta, null, 12)
            .Where(x => x.Seccion.Fuente.Contains(modulo, StringComparison.Ordinal))
            .Take(3)
            .Select(x => $"## {x.Seccion.Titulo}\n{x.Seccion.Texto}")
            .ToList();
        if (secciones.Count == 0)
        {
            var todo = Secciones().Where(s => s.Fuente.Contains(modulo, StringComparison.Ordinal)).Take(3);
            secciones = todo.Select(s => $"## {s.Titulo}\n{s.Texto}").ToList();
        }
        return new ClaseMision
        {
            Titulo = "Clase del módulo " + modulo.Replace('_', ' '),
            Modulo = modulo,
            Contenido = $"# {m.Titulo}\n{m.Briefing}\n\n" + string.Join("\n\n", secciones)
        };
    }
}

/// <summary>Documentación detallada de un bloque/palabra clave (plug-and-play y editor).</summary>
public sealed record DocBloque(string Clave, string Titulo, string Sintaxis, string Explicacion, string Ejemplo, string Cuidado)
{
    public string TextoCompleto => $"Sintaxis: {Sintaxis}\n{Explicacion}\nEjemplo:\n{Ejemplo}\nCuidado: {Cuidado}";
}

/// <summary>Catálogo de documentación de bloques SQL usado por el IDE plug-and-play y la ayuda.</summary>
public static class DocBloques
{
    public static readonly IReadOnlyList<DocBloque> Todos = new List<DocBloque>
    {
        new("SELECT", "SELECT · leer datos", "SELECT col1, col2 FROM tabla [WHERE …] [ORDER BY …] [LIMIT n];",
            "Lee filas sin modificarlas. Elige solo las columnas que necesitas: en producción SELECT * trae datos de más y rompe cuando cambia el esquema.",
            "SELECT nombre, saldo FROM cuentas WHERE saldo > 1000 ORDER BY saldo DESC;", "Sin ORDER BY el orden de las filas no está garantizado."),
        new("FROM", "FROM · origen de datos", "… FROM tabla [AS alias]", "Indica de qué tabla, vista o subconsulta salen las filas.", "SELECT c.nombre FROM clientes AS c;", "Usa alias cortos cuando unas varias tablas."),
        new("WHERE", "WHERE · filtrar filas", "… WHERE condición [AND|OR condición]", "Filtra filas ANTES de agrupar. Admite =, <>, <, >, BETWEEN, IN, LIKE, IS NULL.",
            "SELECT * FROM cuentas WHERE estado = 'activa' AND saldo < 0;", "Un UPDATE o DELETE sin WHERE afecta a TODA la tabla."),
        new("JOIN", "JOIN · unir tablas", "FROM a [INNER|LEFT] JOIN b ON a.id = b.a_id",
            "Combina filas de dos tablas relacionadas por una clave. INNER devuelve solo coincidencias; LEFT conserva todas las filas de la izquierda (NULL si no hay pareja).",
            "SELECT c.nombre, cu.iban FROM clientes c JOIN cuentas cu ON cu.cliente_id = c.id;", "Olvidar el ON produce un producto cartesiano gigante."),
        new("GROUP BY", "GROUP BY · agrupar", "SELECT col, AGREGADO(x) FROM t GROUP BY col [HAVING condición]",
            "Agrupa filas para calcular COUNT, SUM, AVG, MIN y MAX por grupo. HAVING filtra grupos ya agregados.",
            "SELECT sucursal_id, SUM(saldo) FROM cuentas GROUP BY sucursal_id HAVING SUM(saldo) > 10000;", "Toda columna del SELECT que no esté agregada debe estar en el GROUP BY."),
        new("INSERT INTO", "INSERT · crear filas", "INSERT INTO tabla (col1, col2) VALUES (v1, v2), (…);",
            "Añade filas nuevas. Nombra siempre las columnas: protege tu código si alguien añade columnas a la tabla.",
            "INSERT INTO clientes (nombre, email) VALUES ('Ana', 'ana@bancomax.es');", "Desde una aplicación usa parámetros (?, $1, :nombre), nunca concatenes texto del usuario."),
        new("UPDATE", "UPDATE · modificar filas", "UPDATE tabla SET col = valor [, …] WHERE condición;",
            "Modifica filas existentes. Ejecuta primero un SELECT con el mismo WHERE para ver qué filas cambiarán.",
            "UPDATE cuentas SET estado = 'bloqueada' WHERE id = 42;", "Sin WHERE cambias todas las filas; dentro de una transacción puedes deshacerlo con ROLLBACK."),
        new("DELETE FROM", "DELETE · borrar filas", "DELETE FROM tabla WHERE condición;",
            "Elimina filas. En banca casi nunca se borra: se marca como inactivo (borrado lógico) por auditoría.",
            "DELETE FROM tarjetas WHERE estado = 'cancelada' AND caducidad < '2024-01-01';", "Las claves foráneas pueden impedir el borrado o propagarlo (ON DELETE CASCADE)."),
        new("CREATE TABLE", "CREATE TABLE · diseñar", "CREATE TABLE nombre (col TIPO [restricciones], …, PRIMARY KEY (…), FOREIGN KEY (…) REFERENCES …);",
            "Define una tabla con sus columnas, tipos y reglas de integridad. El buen diseño evita datos duplicados (normalización).",
            "CREATE TABLE cuentas (\n  id INTEGER PRIMARY KEY,\n  cliente_id INTEGER NOT NULL REFERENCES clientes(id),\n  saldo NUMERIC(14,2) NOT NULL DEFAULT 0 CHECK (saldo >= 0)\n);", "Usa NUMERIC/DECIMAL para dinero, nunca REAL/FLOAT."),
        new("PRIMARY KEY", "PRIMARY KEY · identidad", "col TIPO PRIMARY KEY  |  PRIMARY KEY (col1, col2)", "Identifica cada fila de forma única y no nula. Es lo que referencian las claves foráneas.", "id BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY", "No uses datos de negocio que puedan cambiar (DNI, email) como PK."),
        new("REFERENCES", "REFERENCES / FOREIGN KEY · relaciones", "col TIPO REFERENCES otra(id) [ON DELETE CASCADE|RESTRICT|SET NULL]",
            "Garantiza que el valor existe en la otra tabla (integridad referencial). Es la línea que ves entre tablas en el diagrama.", "cliente_id INTEGER NOT NULL REFERENCES clientes(id) ON DELETE RESTRICT", "En SQLite hay que activar PRAGMA foreign_keys = ON."),
        new("BEGIN", "Transacciones · BEGIN/COMMIT/ROLLBACK", "BEGIN; …sentencias…; COMMIT;  (o ROLLBACK;)",
            "Agrupa operaciones en una unidad atómica: o se aplican todas o ninguna. Imprescindible en transferencias.",
            "BEGIN;\nUPDATE cuentas SET saldo = saldo - 100 WHERE id = 1;\nUPDATE cuentas SET saldo = saldo + 100 WHERE id = 2;\nCOMMIT;", "Una transacción abierta bloquea filas: ciérrala siempre."),
        new("CREATE INDEX", "CREATE INDEX · rendimiento", "CREATE [UNIQUE] INDEX nombre ON tabla (col1, col2);",
            "Acelera búsquedas y JOIN sobre esas columnas a cambio de espacio y escrituras algo más lentas. Compruébalo con EXPLAIN.", "CREATE INDEX idx_mov_cuenta_fecha ON movimientos (cuenta_id, fecha);", "Indexar todo empeora los INSERT; indexa lo que filtras de verdad."),
        new("CREATE VIEW", "CREATE VIEW · consultas guardadas", "CREATE VIEW nombre AS SELECT …;", "Guarda una consulta con nombre. Simplifica informes y permite dar acceso a una vista sin dar acceso a la tabla.", "CREATE VIEW v_saldo_sucursal AS SELECT sucursal_id, SUM(saldo) total FROM cuentas GROUP BY sucursal_id;", "Una vista normal no guarda datos: se recalcula en cada consulta."),
        new("EXPLAIN", "EXPLAIN · plan de ejecución", "EXPLAIN [ANALYZE] SELECT …;", "Muestra cómo el motor ejecutará la consulta: escaneo completo (Seq Scan) o con índice (Index Scan).", "EXPLAIN SELECT * FROM movimientos WHERE cuenta_id = 7;", "EXPLAIN ANALYZE ejecuta de verdad la consulta."),
        new("GRANT", "GRANT/REVOKE · permisos", "GRANT SELECT, INSERT ON tabla TO rol;  REVOKE … FROM rol;", "Aplica el principio de mínimo privilegio: cada aplicación o empleado solo puede lo que necesita.", "GRANT SELECT ON v_saldo_sucursal TO auditor;", "Nunca conectes una aplicación con el superusuario."),
        new("WITH", "WITH (CTE) · consultas por pasos", "WITH paso AS (SELECT …) SELECT … FROM paso;", "Divide una consulta compleja en pasos con nombre. WITH RECURSIVE recorre jerarquías.", "WITH grandes AS (SELECT * FROM cuentas WHERE saldo > 50000)\nSELECT COUNT(*) FROM grandes;", "En algunos motores una CTE puede materializarse y perder índices."),
        new("OVER", "Funciones de ventana · OVER()", "AGREGADO(x) OVER (PARTITION BY a ORDER BY b)", "Calcula rankings, acumulados o comparaciones con la fila anterior sin colapsar filas como GROUP BY.", "SELECT id, fecha, SUM(importe) OVER (PARTITION BY cuenta_id ORDER BY fecha) AS saldo_acumulado FROM movimientos;", "ROW_NUMBER, RANK, LAG y LEAD solo existen como funciones de ventana."),
        new("ON CONFLICT", "UPSERT · ON CONFLICT / ON DUPLICATE KEY", "INSERT … ON CONFLICT (clave) DO UPDATE SET col = EXCLUDED.col;", "Inserta o actualiza si la clave ya existe; base de las cargas idempotentes.", "INSERT INTO saldos (cuenta_id, saldo) VALUES (1, 50)\nON CONFLICT (cuenta_id) DO UPDATE SET saldo = EXCLUDED.saldo;", "MySQL usa ON DUPLICATE KEY UPDATE."),
        new("pg_dump", "pg_dump / mysqldump · copias de seguridad", "pg_dump -U usuario -d base [-n esquema] -f backups/archivo.sql", "Genera un volcado lógico (SQL) que permite recrear el esquema y los datos en otro servidor o tras un desastre.", "pg_dump -U sqlquest -d sqlquest_lab -n q210 -f backups/q210.sql\npsql -U sqlquest -d sqlquest_lab -f backups/q210.sql", "Una copia que nunca se ha probado restaurar no es una copia."),
        new("SET", "Redis · SET/GET", "SET clave valor [EX segundos] [NX|XX]  ·  GET clave", "Guarda texto o números bajo una clave. EX pone caducidad; NX solo si no existe (locks, idempotencia).", "SET sesion:abc123 cliente:42 EX 1800", "Redis vive en memoria: no lo uses como única copia de datos críticos."),
        new("HSET", "Redis · hashes", "HSET clave campo valor [campo valor …] · HGET · HGETALL", "Un hash es un objeto con campos: ideal para perfiles o cachés de una fila.", "HSET cliente:42 nombre Ana saldo 1500", "Los valores siempre son texto."),
        new("ZADD", "Redis · sorted sets", "ZADD clave puntuación miembro · ZREVRANGE clave 0 9 WITHSCORES", "Conjunto ordenado por puntuación: rankings, top N, eventos por tiempo.", "ZADD ranking:ahorro 15200 cliente:42", "Si dos miembros empatan se ordenan alfabéticamente."),
    };

    public static DocBloque? Buscar(string etiqueta)
    {
        var e = etiqueta.Trim().TrimEnd('(', ')').ToUpperInvariant();
        return Todos.FirstOrDefault(b => b.Clave.Equals(e, StringComparison.OrdinalIgnoreCase))
               ?? Todos.FirstOrDefault(b => e.StartsWith(b.Clave, StringComparison.OrdinalIgnoreCase) || b.Clave.StartsWith(e, StringComparison.OrdinalIgnoreCase))
               ?? Todos.FirstOrDefault(b => e.Contains(b.Clave, StringComparison.OrdinalIgnoreCase));
    }
}
