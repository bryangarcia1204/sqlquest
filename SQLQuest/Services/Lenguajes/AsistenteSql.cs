// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using SQLQuest.Controls.Editor;
using SQLQuest.Models;

namespace SQLQuest.Services.Lenguajes;

/// <summary>
/// Linter, autocompletado y colores para SQL (SQLite, PostgreSQL y MySQL), usando el esquema real de la base.
/// Es deliberadamente prudente: marca como error solo lo que el motor también rechazará con seguridad.
/// </summary>
public sealed class AsistenteSql : IAsistenteCodigo
{
    // ---------------- colores (paleta Dark+ de VS Code) ----------------
    private static readonly Color CPalabra = Color.Parse("#569CD6");
    private static readonly Color CFuncion = Color.Parse("#DCDCAA");
    private static readonly Color CTabla = Color.Parse("#4EC9B0");
    private static readonly Color CColumna = Color.Parse("#9CDCFE");
    private static readonly Color CCadena = Color.Parse("#CE9178");
    private static readonly Color CNumero = Color.Parse("#B5CEA8");
    private static readonly Color CComentario = Color.Parse("#6A9955");
    private static readonly Color CControl = Color.Parse("#C586C0");

    private static readonly HashSet<string> Palabras = new(StringComparer.OrdinalIgnoreCase)
    {
        "SELECT","FROM","WHERE","AND","OR","NOT","IN","IS","NULL","LIKE","ILIKE","BETWEEN","EXISTS","AS","ON","USING","JOIN","INNER","LEFT","RIGHT",
        "FULL","OUTER","CROSS","NATURAL","GROUP","BY","ORDER","ASC","DESC","HAVING","LIMIT","OFFSET","FETCH","FIRST","NEXT","ROWS","ROW","ONLY","DISTINCT","ALL","ANY","SOME",
        "UNION","INTERSECT","EXCEPT","INSERT","INTO","VALUES","UPDATE","SET","DELETE","RETURNING","CREATE","TABLE","VIEW","INDEX","UNIQUE","PRIMARY","KEY",
        "FOREIGN","REFERENCES","DEFAULT","CHECK","CONSTRAINT","DROP","ALTER","ADD","COLUMN","RENAME","TO","IF","CASCADE","RESTRICT","TRUNCATE","BEGIN",
        "COMMIT","ROLLBACK","SAVEPOINT","RELEASE","TRANSACTION","START","WORK","CASE","WHEN","THEN","ELSE","END","WITH","RECURSIVE","OVER","PARTITION",
        "WINDOW","FILTER","GRANT","REVOKE","ROLE","USER","SCHEMA","DATABASE","TRIGGER","FUNCTION","PROCEDURE","RETURNS","RETURN","LANGUAGE","DECLARE","EXECUTE",
        "FOR","EACH","BEFORE","AFTER","INSTEAD","OF","NEW","OLD","AUTOINCREMENT","AUTO_INCREMENT","SERIAL","BIGSERIAL","INTEGER","INT","BIGINT","SMALLINT",
        "TEXT","VARCHAR","CHAR","BOOLEAN","BOOL","REAL","NUMERIC","DECIMAL","FLOAT","DOUBLE","PRECISION","DATE","TIME","TIMESTAMP","TIMESTAMPTZ","INTERVAL","JSON",
        "JSONB","BLOB","BYTEA","UUID","ENUM","TRUE","FALSE","COLLATE","EXPLAIN","ANALYZE","VACUUM","PRAGMA","SHOW","DESCRIBE","USE","REPLACE","IGNORE",
        "CONFLICT","DO","NOTHING","DUPLICATE","LATERAL","TEMP","TEMPORARY","MATERIALIZED","REFRESH","CALL","COPY","LOCK","NOWAIT","SKIP","LOCKED","SHARE",
        "ISOLATION","LEVEL","READ","WRITE","COMMITTED","UNCOMMITTED","REPEATABLE","SERIALIZABLE","ENGINE","CHARSET","CHARACTER","GENERATED","ALWAYS","STORED",
        "VIRTUAL","IDENTITY","UNSIGNED","ZEROFILL","COMMENT","POLICY","ENABLE","DISABLE","SECURITY","LEVEL","OWNER","PUBLIC","PRIVILEGES","IDENTIFIED","PASSWORD",
        "EVENT","SCHEDULE","EVERY","AT","DELIMITER","LOOP","WHILE","REPEAT","UNTIL","LEAVE","ITERATE","ELSEIF","ELSIF","OPEN","CLOSE","CURSOR","HANDLER","CONTINUE","EXIT",
        "SIGNAL","SQLSTATE","PERFORM","RAISE","NOTICE","EXCEPTION","STRICT","VOLATILE","STABLE","IMMUTABLE","SETOF","VARIADIC","OUT","INOUT","DEFINER","INVOKER",
        "TABLESPACE","EXTENSION","SEQUENCE","NULLS","LAST","ESCAPE","SIMILAR","ARRAY","WITHIN","ORDINALITY","PARTITIONED","RANGE","LIST","HASH","MODULUS","REMAINDER",
        "INHERIT","CONCURRENTLY","INCLUDE","BTREE","GIN","GIST","BRIN","FULLTEXT","SPATIAL","STRAIGHT_JOIN","FORCE","LOW_PRIORITY","HIGH_PRIORITY","QUICK",
        "WITHOUT","ZONE","LOCAL","GLOBAL","SESSION","VALUE","DATA","MATCH","SIMPLE","PARTIAL","DEFERRABLE","INITIALLY","DEFERRED","IMMEDIATE","EXCLUDE",
        // SHOW / información (MySQL)
        "TABLES","DATABASES","SCHEMAS","COLUMNS","FIELDS","INDEXES","KEYS","STATUS","VARIABLES","PROCESSLIST","GRANTS","WARNINGS","ERRORS","ENGINES","PLUGINS",
        "TRIGGERS","EVENTS","PROFILES","PROFILE","MASTER","REPLICA","REPLICAS","SLAVE","BINARY","LOGS","BINLOG","PROCEDURES","FUNCTIONS","COLLATION","OPEN",
        "EXTENDED","STORAGE","INNODB","MYISAM","MEMORY","ROW_FORMAT","COMPRESSED","DYNAMIC","ALGORITHM","INPLACE","INSTANT","SHARED","EXCLUSIVE","NONE",
        "VISIBLE","INVISIBLE","NAMES","AUTOCOMMIT","PERSIST","CONSISTENT","SNAPSHOT","CHAIN","QUERY","CONNECTION","OPTION","ADMIN","USAGE","FILE","PROCESS",
        "RELOAD","SHUTDOWN","SUPER","ROUTINE","REQUIRE","SSL","ACCOUNT","UNLOCK","LOCK","TABLES","FLUSH","HOSTS","OPTIMIZE","REPAIR","DIV","XOR","REGEXP","RLIKE",
        "SOUNDS","SIGNED","TINYINT","MEDIUMINT","MEDIUMTEXT","LONGTEXT","TINYTEXT","LONGBLOB","MEDIUMBLOB","TINYBLOB","YEAR","DATETIME","BIT","VARBINARY",
        "GEOMETRY","POINT","FIXED","SQL_CALC_FOUND_ROWS","SQL_NO_CACHE","HIGH","LOW","DETERMINISTIC","CONTAINS","MODIFIES","READS","SQL","NO","ACTION",
        "THAN","LESS","MAXVALUE","MINVALUE","SUBPARTITION","PARTITIONS","LINEAR","COALESCE","REORGANIZE","EXCHANGE","INFILE","OUTFILE","DUMPFILE","LINES",
        "TERMINATED","ENCLOSED","ESCAPED","OPTIONALLY","STARTING","LOCAL","CONCURRENT","DUAL","INTERVAL","DAY","HOUR","MINUTE","SECOND","MONTH","WEEK","QUARTER",
        "MICROSECOND","DAY_HOUR","YEAR_MONTH","EPOCH","DOW","DOY","CURRENT","PRIOR","ABSOLUTE","RELATIVE","FORWARD","BACKWARD","SCROLL","HOLD","INSENSITIVE",
        // agrupación avanzada y ventanas
        "GROUPING","SETS","ROLLUP","CUBE","PRECEDING","FOLLOWING","UNBOUNDED","GROUPS","TIES","PERCENT","RESPECT","NULLS",
        // PostgreSQL
        "VERBOSE","COSTS","BUFFERS","TIMING","SUMMARY","SETTINGS","WAL","FORMAT","INHERITS","UNLOGGED","DOMAIN","TYPE","AGGREGATE","OPERATOR","OWNED","INCREMENT",
        "CYCLE","CACHE","RESTART","VALID","LOGIN","NOLOGIN","SUPERUSER","NOSUPERUSER","CREATEDB","CREATEROLE","REPLICATION","BYPASSRLS","NOINHERIT","CONNECT",
        "SEQUENCES","ROUTINES","PUBLICATION","SUBSCRIPTION","ENCRYPTED","AUTHORIZATION","SEARCH_PATH","ROWTYPE","RECORD","DIAGNOSTICS","STACKED","MESSAGE_TEXT",
        "ATOMIC","OFF","ROLES","ACCESS","METHOD","SMALLSERIAL","INT2","INT4","INT8","FLOAT4","FLOAT8","VARYING","NATIONAL","NCHAR","NVARCHAR","CLOB","INET","CIDR",
        "MACADDR","MONEY","TSVECTOR","TSQUERY","XML","HSTORE","CITEXT","OID","REGCLASS","REGTYPE","LISTEN","NOTIFY","UNLISTEN","DISCARD","REINDEX","CLUSTER",
        "CHECKPOINT","PREPARED","DEALLOCATE","PREPARE","MOVE","FREEZE","FULLTEXT","PARSER","DICTIONARY","CONFIGURATION","TEMPLATE","ENCODING","LC_COLLATE",
        "LC_CTYPE","LOCALE","OWNER","ALLOW_CONNECTIONS","CONNECTION_LIMIT","IS_TEMPLATE","FORCE","ROW_SECURITY","POLICIES","PERMISSIVE","RESTRICTIVE","PARALLEL",
        "SAFE","UNSAFE","RESTRICTED","COST","SUPPORT","LEAKPROOF","CALLED","INPUT","RETURNS","TRANSFORM","WRAPPER","SERVER","OPTIONS","MAPPING","FOREIGN",
        "EXTENSIONS","VERSION","CASCADED","RECHECK","INCLUDING","EXCLUDING","DEFAULTS","CONSTRAINTS","STATISTICS","STORAGE","PLAIN","EXTERNAL","MAIN",
        "SKIP","LOCKED","KEY","SHARE","NOWAIT","BEGIN","NORMALIZE",
        // SQLite
        "ROWID","WITHOUT","STRICT","ABORT","FAIL","GLOB","INDEXED","NOTNULL","ISNULL","ATTACH","DETACH","VIRTUAL","USING","FTS5","RTREE","PLAN","QUERY"
    };

    private static readonly HashSet<string> Funciones = new(StringComparer.OrdinalIgnoreCase)
    {
        "COUNT","SUM","AVG","MIN","MAX","ROUND","COALESCE","IFNULL","NULLIF","UPPER","LOWER","LENGTH","CHAR_LENGTH","SUBSTR","SUBSTRING","TRIM","LTRIM","RTRIM",
        "REPLACE","CONCAT","CONCAT_WS","ABS","CEIL","CEILING","FLOOR","POWER","SQRT","MOD","RANDOM","RAND","NOW","CURRENT_DATE","CURRENT_TIME","CURRENT_TIMESTAMP",
        "DATE","TIME","DATETIME","STRFTIME","JULIANDAY","EXTRACT","DATE_TRUNC","DATE_PART","AGE","TO_CHAR","TO_DATE","DATE_FORMAT","DATE_ADD","DATE_SUB","DATEDIFF",
        "CAST","CONVERT","ROW_NUMBER","RANK","DENSE_RANK","NTILE","LAG","LEAD","FIRST_VALUE","LAST_VALUE","STRING_AGG","GROUP_CONCAT","ARRAY_AGG","JSON_EXTRACT",
        "JSON_OBJECT","JSON_ARRAY","JSONB_BUILD_OBJECT","JSON_BUILD_OBJECT","JSONB_SET","JSON_AGG","JSONB_AGG","GREATEST","LEAST","POSITION","INSTR","LOCATE",
        "LEFT","RIGHT","LPAD","RPAD","REVERSE","PRINTF","FORMAT","HEX","MD5","SHA2","UUID","GEN_RANDOM_UUID","NEXTVAL","CURRVAL","SETVAL","LASTVAL","LAST_INSERT_ID",
        "LAST_INSERT_ROWID","CHANGES","TOTAL","TYPEOF","IIF","IF","EXISTS","UNNEST","GENERATE_SERIES","REGEXP_REPLACE","REGEXP_MATCHES","SPLIT_PART","TO_TIMESTAMP",
        "PG_SLEEP","SLEEP","CURRENT_USER","SESSION_USER","VERSION","DATABASE","USER","ROW_COUNT","FOUND_ROWS","JSON_VALUE","JSON_UNQUOTE","JSON_CONTAINS",
        "LOCALTIME","LOCALTIMESTAMP","CLOCK_TIMESTAMP","STATEMENT_TIMESTAMP","TRANSACTION_TIMESTAMP","CURDATE","CURTIME","SYSDATE","UTC_TIMESTAMP","UNIX_TIMESTAMP",
        "FROM_UNIXTIME","STR_TO_DATE","TIMESTAMPDIFF","TIMESTAMPADD","DAYNAME","MONTHNAME","DAYOFWEEK","DAYOFMONTH","DAYOFYEAR","WEEKDAY","LAST_DAY","MAKEDATE",
        "JUSTIFY_DAYS","MAKE_INTERVAL","MAKE_DATE","TO_NUMBER","INITCAP","BTRIM","STRPOS","STARTS_WITH","TRANSLATE","ASCII","CHR","CHAR","REPEAT","SPACE",
        "SUBSTRING_INDEX","FIELD","FIND_IN_SET","ELT","MID","UCASE","LCASE","OCTET_LENGTH","BIT_LENGTH","QUOTE","QUOTE_IDENT","QUOTE_LITERAL","QUOTE_NULLABLE",
        "REGEXP_LIKE","REGEXP_SUBSTR","REGEXP_INSTR","REGEXP_SPLIT_TO_TABLE","REGEXP_SPLIT_TO_ARRAY","STRING_TO_ARRAY","ARRAY_TO_STRING","ARRAY_LENGTH",
        "ARRAY_APPEND","ARRAY_REMOVE","CARDINALITY","JSONB_EACH","JSONB_ARRAY_ELEMENTS","JSON_EACH","JSON_ARRAY_ELEMENTS","JSONB_OBJECT_KEYS","JSON_OBJECT_KEYS",
        "JSONB_PRETTY","JSONB_TYPEOF","JSONB_STRIP_NULLS","JSONB_INSERT","JSONB_PATH_QUERY","TO_JSON","TO_JSONB","ROW_TO_JSON","JSON_TABLE","JSON_KEYS","JSON_SET",
        "JSON_INSERT","JSON_REMOVE","JSON_LENGTH","JSON_ARRAYAGG","JSON_OBJECTAGG","JSON_MERGE_PATCH","JSON_SEARCH","JSON_TYPE","JSON_VALID","JSON_QUOTE",
        "PERCENTILE_CONT","PERCENTILE_DISC","MODE","STDDEV","STDDEV_POP","STDDEV_SAMP","VARIANCE","VAR_POP","VAR_SAMP","CORR","BOOL_AND","BOOL_OR","EVERY",
        "BIT_AND","BIT_OR","CUME_DIST","PERCENT_RANK","NTH_VALUE","EXP","LN","LOG","LOG10","LOG2","PI","SIGN","TRUNC","TRUNCATE","DIV","DEGREES","RADIANS",
        "SIN","COS","TAN","ATAN","ATAN2","WIDTH_BUCKET","SETSEED","SHA1","SHA256","DIGEST","CRYPT","GEN_SALT","ENCODE","DECODE","TO_BASE64","FROM_BASE64",
        "UUID_GENERATE_V4","UUID_SHORT","CONNECTION_ID","PG_BACKEND_PID","PG_CANCEL_BACKEND","PG_TERMINATE_BACKEND","PG_SIZE_PRETTY","PG_TOTAL_RELATION_SIZE",
        "PG_RELATION_SIZE","PG_DATABASE_SIZE","PG_TABLE_SIZE","PG_INDEXES_SIZE","PG_GET_SERIAL_SEQUENCE","PG_GET_VIEWDEF","PG_GET_INDEXDEF","PG_TYPEOF",
        "CURRENT_SCHEMA","CURRENT_DATABASE","CURRENT_SETTING","SET_CONFIG","TXID_CURRENT","PG_ADVISORY_LOCK","PG_ADVISORY_UNLOCK","PG_TRY_ADVISORY_LOCK",
        "GET_LOCK","RELEASE_LOCK","BENCHMARK","SCHEMA","FORMAT_BYTES","INET_ATON","INET_NTOA","ISNULL","IFNULL","NVL","IIF","LIKELY","UNLIKELY","ZEROBLOB",
        "RANDOMBLOB","UNICODE","SOUNDEX","DIFFERENCE","LEVENSHTEIN","SIMILARITY","TO_TSVECTOR","TO_TSQUERY","PLAINTO_TSQUERY","TS_RANK","SETWEIGHT","ROW"
    };

    /// <summary>Palabras con las que empieza una sentencia (o una instrucción dentro de un procedimiento).</summary>
    private static readonly HashSet<string> Inicios = new(StringComparer.OrdinalIgnoreCase)
    {
        "SELECT","INSERT","UPDATE","DELETE","CREATE","DROP","ALTER","WITH","BEGIN","COMMIT","ROLLBACK","SAVEPOINT","RELEASE","START","END","SHOW","EXPLAIN","DESCRIBE",
        "DESC","GRANT","REVOKE","TRUNCATE","SET","USE","PRAGMA","VACUUM","ANALYZE","CALL","DO","COPY","LOCK","REPLACE","MERGE","RESET","DECLARE","PREPARE","EXECUTE",
        "DEALLOCATE","REINDEX","CLUSTER","COMMENT","VALUES","TABLE","IF","ELSE","ELSEIF","ELSIF","LOOP","WHILE","REPEAT","LEAVE","ITERATE","RETURN","OPEN","FETCH","CLOSE",
        "CASE","WHEN","RAISE","PERFORM","DELIMITER","LISTEN","NOTIFY","UNLISTEN","REFRESH","SECURITY","ATTACH","DETACH","FLUSH","OPTIMIZE","CHECK","REPAIR","KILL",
        "INSTALL","LOAD","HANDLER","SIGNAL","RESIGNAL","GET","XA","CHECKPOINT","DISCARD","IMPORT","SOURCE","UNTIL","EXCEPTION","FOR","FOREACH","NULL","CONTINUE","EXIT",
        "RENAME","UNLOCK","ABORT","MOVE","SECURITY","UNINSTALL","CACHE","PURGE","RESTART","CHANGE","STOP","CLONE","HELP","BINLOG","REPLACE","UPSERT","STATUS"
    };

    /// <summary>Palabras de cláusula con las que suelen empezar los FRAGMENTOS (ejemplos del archivador): no son sentencias completas, pero tampoco errores.</summary>
    private static readonly HashSet<string> Fragmentos = new(StringComparer.OrdinalIgnoreCase)
    {
        "WHERE","FROM","JOIN","INNER","LEFT","RIGHT","FULL","CROSS","NATURAL","ON","USING","GROUP","ORDER","HAVING","LIMIT","OFFSET","FETCH","UNION","INTERSECT",
        "EXCEPT","RETURNING","AND","OR","NOT","PRIMARY","FOREIGN","UNIQUE","CONSTRAINT","REFERENCES","DEFAULT","INTO","OVER","PARTITION","WINDOW","FILTER",
        "AS","ADD","MODIFY","LIKE","ILIKE","IN","BETWEEN","IS","EXISTS","DISTINCT","ALL","ANY","NULLS","COLLATE","LATERAL","ESCAPE"
    };

    /// <summary>Palabras de cláusula contra las que se buscan erratas (FORM → FROM, WHRE → WHERE…).</summary>
    private static readonly string[] Clausulas =
    {
        "SELECT","FROM","WHERE","GROUP","ORDER","HAVING","LIMIT","JOIN","INNER","LEFT","RIGHT","OUTER","VALUES","INTO","SET","UPDATE","DELETE","INSERT",
        "DISTINCT","BETWEEN","OFFSET","UNION","RETURNING","TABLE","PRIMARY","FOREIGN","REFERENCES","DEFAULT","UNIQUE","CONSTRAINT","INDEX","NULL","CASCADE",
        "CREATE","DROP","ALTER","BEGIN","COMMIT","ROLLBACK","WHEN","THEN","ELSE","CASE","EXISTS","LIKE","INTEGER","VARCHAR","BOOLEAN","TIMESTAMP","NOT","AND"
    };

    /// <summary>Sugerencias del autocompletado, de más a menos frecuentes (incluye pares de palabras).</summary>
    private static readonly string[] Sugerencias =
    {
        "SELECT","FROM","WHERE","ORDER BY","GROUP BY","HAVING","LIMIT","INNER JOIN","LEFT JOIN","RIGHT JOIN","JOIN","ON","AND","OR","NOT","IN","IS NULL","IS NOT NULL",
        "LIKE","BETWEEN","DISTINCT","AS","ASC","DESC","INSERT INTO","VALUES","UPDATE","SET","DELETE FROM","RETURNING","CREATE TABLE","CREATE INDEX","CREATE VIEW",
        "DROP TABLE","ALTER TABLE","ADD COLUMN","PRIMARY KEY","FOREIGN KEY","REFERENCES","NOT NULL","DEFAULT","UNIQUE","CHECK","CONSTRAINT","CASCADE","BEGIN","COMMIT",
        "ROLLBACK","SAVEPOINT","CASE","WHEN","THEN","ELSE","END","EXISTS","UNION","UNION ALL","WITH","OVER","PARTITION BY","OFFSET","INTEGER","TEXT","VARCHAR","BOOLEAN",
        "NUMERIC","DECIMAL","TIMESTAMP","DATE","SERIAL","AUTOINCREMENT","AUTO_INCREMENT","EXPLAIN","TRUNCATE","GRANT","REVOKE","TRANSACTION"
    };

    private static readonly HashSet<string> TablasSistema = new(StringComparer.OrdinalIgnoreCase)
    { "sqlite_master","sqlite_schema","sqlite_sequence","information_schema","pg_catalog","pg_tables","pg_stat_activity","pg_indexes","pg_roles","pg_policies","dual","mysql","performance_schema","sys" };

    private readonly Func<SchemaGraph?> _esquema;
    private readonly bool _mysql;

    public AsistenteSql(Func<SchemaGraph?> esquema, string dialecto)
    {
        _esquema = esquema;
        _mysql = dialecto == Dialectos.MySql;
    }

    // =====================================================================
    //  Tokens
    // =====================================================================

    private enum TT { Palabra, Numero, Cadena, Cita, Comentario, Simbolo }

    private sealed record Tok(TT Tipo, int Ini, int Len, string Texto, bool SinCerrar = false, bool Meta = false, bool Corte = false)
    {
        public int Fin => Ini + Len;
        public bool Es(string p) => Tipo == TT.Palabra && Texto.Equals(p, StringComparison.OrdinalIgnoreCase);
        public string Mayus => Texto.ToUpperInvariant();
    }

    private List<Tok> Tokenizar(string s)
    {
        var l = new List<Tok>();
        var i = 0;
        var delimitador = ";";
        while (i < s.Length)
        {
            var c = s[i];
            var sig = i + 1 < s.Length ? s[i + 1] : '\0';
            if (char.IsWhiteSpace(c)) { i++; continue; }
            var inicioLinea = i == 0 || s.LastIndexOf('\n', i - 1) is var nl && s[(nl + 1)..i].Trim().Length == 0;
            // metacomandos de psql / cliente mysql (\dt, \d tabla, \c base, \G…): ocupan la línea y no llevan ';'
            if (c == '\\' && inicioLinea)
            {
                var f = s.IndexOf('\n', i); if (f < 0) f = s.Length;
                l.Add(new Tok(TT.Comentario, i, f - i, s[i..f], Meta: true)); i = f; continue;
            }
            // DELIMITER // (MySQL): a partir de aquí las sentencias acaban en ese símbolo
            if (inicioLinea && (c == 'D' || c == 'd') && i + 9 < s.Length && s.Substring(i, 9).Equals("DELIMITER", StringComparison.OrdinalIgnoreCase) && char.IsWhiteSpace(s[i + 9]))
            {
                var f = s.IndexOf('\n', i); if (f < 0) f = s.Length;
                var d = s[(i + 9)..f].Trim();
                if (d.Length > 0) delimitador = d;
                l.Add(new Tok(TT.Comentario, i, f - i, s[i..f], Meta: true)); i = f; continue;
            }
            if (delimitador != ";" && string.CompareOrdinal(s, i, delimitador, 0, delimitador.Length) == 0)
            {
                l.Add(new Tok(TT.Simbolo, i, delimitador.Length, ";", Corte: true)); i += delimitador.Length; continue;
            }
            if (c == '-' && sig == '-' || _mysql && c == '#')
            {
                var f = s.IndexOf('\n', i); if (f < 0) f = s.Length;
                l.Add(new Tok(TT.Comentario, i, f - i, s[i..f])); i = f; continue;
            }
            if (c == '/' && sig == '*')
            {
                var f = s.IndexOf("*/", i + 2, StringComparison.Ordinal); f = f < 0 ? s.Length : f + 2;
                l.Add(new Tok(TT.Comentario, i, f - i, s[i..f])); i = f; continue;
            }
            if (c == '\'' || c == '"' && _mysql)
            {
                var j = i + 1; var cerrada = false;
                while (j < s.Length)
                {
                    if (s[j] == c) { if (j + 1 < s.Length && s[j + 1] == c) { j += 2; continue; } cerrada = true; j++; break; }
                    if (s[j] == '\\' && _mysql) j++;
                    j++;
                }
                j = Math.Min(j, s.Length);
                l.Add(new Tok(TT.Cadena, i, j - i, s[i..j], !cerrada)); i = j; continue;
            }
            if (c == '$' && (sig == '$' || char.IsLetter(sig)))
            {
                // cadenas con dólar de PostgreSQL: $$ … $$ o $etiqueta$ … $etiqueta$
                var cierreEtiqueta = s.IndexOf('$', i + 1);
                if (cierreEtiqueta > 0 && s[(i + 1)..cierreEtiqueta].All(ch => char.IsLetterOrDigit(ch) || ch == '_'))
                {
                    var etiqueta = s[i..(cierreEtiqueta + 1)];
                    var f = s.IndexOf(etiqueta, cierreEtiqueta + 1, StringComparison.Ordinal);
                    var fin = f < 0 ? s.Length : f + etiqueta.Length;
                    l.Add(new Tok(TT.Cadena, i, fin - i, s[i..fin], f < 0)); i = fin; continue;
                }
            }
            if (c == '"' || c == '`' || c == '[' && !_mysql)
            {
                var cierre = c == '[' ? ']' : c;
                var f = s.IndexOf(cierre, i + 1); var fin = f < 0 ? s.Length : f + 1;
                l.Add(new Tok(TT.Cita, i, fin - i, s[(i + 1)..Math.Max(i + 1, fin - 1)], f < 0)); i = fin; continue;
            }
            if (char.IsDigit(c) || c == '.' && char.IsDigit(sig))
            {
                var j = i; while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '.')) j++;
                l.Add(new Tok(TT.Numero, i, j - i, s[i..j])); i = j; continue;
            }
            if (char.IsLetter(c) || c == '_' || c == '@')
            {
                var j = i + 1; while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_' || s[j] == '$')) j++;
                l.Add(new Tok(TT.Palabra, i, j - i, s[i..j])); i = j; continue;
            }
            l.Add(new Tok(TT.Simbolo, i, 1, c.ToString())); i++;
        }
        return l;
    }

    // =====================================================================
    //  Esquema y ámbito de cada sentencia
    // =====================================================================

    private sealed class Ambito
    {
        public readonly Dictionary<string, string> Alias = new(StringComparer.OrdinalIgnoreCase); // alias → tabla
        public readonly List<string> Tablas = new();
        public readonly HashSet<string> AliasColumna = new(StringComparer.OrdinalIgnoreCase);
    }

    private Dictionary<string, SchemaTable> Esquema()
    {
        var d = new Dictionary<string, SchemaTable>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var t in _esquema()?.Tablas ?? new List<SchemaTable>())
                if (!t.EnConstruccion) d[t.Nombre] = t;
        }
        catch { /* sin esquema */ }
        return d;
    }

    /// <summary>Divide en sentencias por ';' (fuera de literales); cada sentencia es una lista de tokens sin comentarios.</summary>
    private static List<List<Tok>> Sentencias(List<Tok> toks)
    {
        var r = new List<List<Tok>>();
        var act = new List<Tok>();
        var profundidadBloque = 0;
        var delimitadorPropio = false;
        foreach (var t in toks)
        {
            if (t.Meta && t.Texto.TrimStart().StartsWith("DELIMITER", StringComparison.OrdinalIgnoreCase))
                delimitadorPropio = !t.Texto.Trim().EndsWith(" ;");
            Procesar(t);
        }
        if (act.Count > 0) r.Add(act);
        return r;

        void Procesar(Tok t)
        {
            if (t.Tipo == TT.Comentario) return;
            // cuerpos BEGIN … END de procedimientos/disparadores (MySQL) no se cortan en sus ';' internos
            if (t.Es("BEGIN") && act.Any(x => x.Es("PROCEDURE") || x.Es("FUNCTION") || x.Es("TRIGGER") || x.Es("EVENT"))) profundidadBloque++;
            if (t.Es("END") && profundidadBloque > 0 && !act.LastOrDefault()?.Es("CASE") == true) profundidadBloque--;
            if (t.Corte) { if (act.Count > 0) r.Add(act); act = new List<Tok>(); profundidadBloque = 0; return; }
            if (t.Tipo == TT.Simbolo && t.Texto == ";" && (profundidadBloque == 0 && !delimitadorPropio))
            {
                if (act.Count > 0) r.Add(act);
                act = new List<Tok>();
                return;
            }
            act.Add(t);
        }
    }

    private static Ambito Analizar(List<Tok> st, Dictionary<string, SchemaTable> esquema, HashSet<string> creadas)
    {
        var a = new Ambito();
        for (var i = 0; i < st.Count; i++)
        {
            var t = st[i];
            if (t.Tipo != TT.Palabra) continue;
            if (t.Es("AS") && i + 1 < st.Count && st[i + 1].Tipo is TT.Palabra or TT.Cita && !(i + 2 < st.Count && st[i + 2].Texto == "("))
                a.AliasColumna.Add(st[i + 1].Texto);
            if (!(t.Es("FROM") || t.Es("JOIN") || t.Es("UPDATE") || t.Es("INTO") || t.Es("TABLE") && i > 0 && (st[i - 1].Es("ALTER") || st[i - 1].Es("TRUNCATE")))) continue;
            var j = i + 1;
            while (j < st.Count)
            {
                if (st[j].Es("ONLY") || st[j].Es("LATERAL")) j++;
                if (j >= st.Count || st[j].Tipo is not (TT.Palabra or TT.Cita) || Palabras.Contains(st[j].Texto) && st[j].Tipo == TT.Palabra && !esquema.ContainsKey(st[j].Texto)) break;
                var nombre = st[j].Texto;
                // esquema.tabla → tabla
                if (j + 2 < st.Count && st[j + 1].Texto == "." && st[j + 2].Tipo is TT.Palabra or TT.Cita) { j += 2; nombre = st[j].Texto; }
                if (!a.Tablas.Contains(nombre, StringComparer.OrdinalIgnoreCase)) a.Tablas.Add(nombre);
                j++;
                if (j < st.Count && st[j].Es("AS")) j++;
                if (j < st.Count && st[j].Tipo is TT.Palabra or TT.Cita && (!Palabras.Contains(st[j].Texto) || st[j].Tipo == TT.Cita) && st[j].Texto != "(" &&
                    !(st[j].Tipo == TT.Palabra && st[j].Len >= 3 && Clausulas.Any(c => c.StartsWith(st[j].Texto, StringComparison.OrdinalIgnoreCase)))) // «ORD» a medio escribir no es un alias
                {
                    a.Alias[st[j].Texto] = nombre;
                    j++;
                }
                if (j < st.Count && st[j].Texto == "," && (t.Es("FROM"))) { j++; continue; }
                break;
            }
        }
        foreach (var n in a.Tablas) a.Alias.TryAdd(n, n);
        return a;
    }

    /// <summary>Tablas que el propio script crea (CREATE TABLE/VIEW) y nombres de CTE (WITH x AS).</summary>
    private static HashSet<string> Creadas(List<Tok> toks)
    {
        var h = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sin = toks.Where(t => t.Tipo != TT.Comentario).ToList();
        for (var i = 0; i < sin.Count; i++)
        {
            if (sin[i].Es("CREATE"))
            {
                var j = i + 1;
                while (j < sin.Count && (sin[j].Es("TEMP") || sin[j].Es("TEMPORARY") || sin[j].Es("OR") || sin[j].Es("REPLACE") || sin[j].Es("UNLOGGED") || sin[j].Es("MATERIALIZED") || sin[j].Es("GLOBAL") || sin[j].Es("LOCAL"))) j++;
                if (j < sin.Count && (sin[j].Es("TABLE") || sin[j].Es("VIEW")))
                {
                    j++;
                    if (j + 2 < sin.Count && sin[j].Es("IF")) j += 3;
                    if (j < sin.Count)
                    {
                        var n = sin[j].Texto;
                        if (j + 2 < sin.Count && sin[j + 1].Texto == ".") n = sin[j + 2].Texto;
                        h.Add(n);
                    }
                }
            }
            if ((sin[i].Es("WITH") || sin[i].Texto == ",") && i + 2 < sin.Count && sin[i + 1].Tipo is TT.Palabra or TT.Cita && (sin[i + 2].Es("AS") || sin[i + 2].Texto == "("))
                h.Add(sin[i + 1].Texto);
            if (sin[i].Es("RENAME") && i + 2 < sin.Count && sin[i + 1].Es("TO")) h.Add(sin[i + 2].Texto);
        }
        return h;
    }

    /// <summary>
    /// ¿Esta palabra está en posición de nombre (columna, alias, tabla) y no de palabra clave? Una errata de palabra clave
    /// en minúsculas solo se señala si está a 1 letra (form, whre, slect); «referencia», «creado» o «limite» son nombres.
    /// </summary>
    private static bool EsNombre(Tok t, Tok? prev, Tok? sig)
    {
        if (prev is { Texto: "," or "(" or "." or ":" } || prev is { Tipo: TT.Palabra } && prev.Mayus is "AS" or "TABLE" or "COLUMN" or "INDEX" or "VIEW") return true;
        if (sig is { Texto: "," or ")" or "=" or "." or "<" or ">" or ":" or "+" or "-" or "*" or "/" }) return true;
        if (sig is { Tipo: TT.Palabra } && (Tipos.Contains(sig.Mayus) || sig.Mayus is "IS" or "IN" or "LIKE" or "ILIKE" or "BETWEEN" or "ASC" or "DESC" or "NOT" or "AS")) return true;
        var mayus = t.Texto == t.Mayus;
        if (!mayus && Clausulas.All(c => Textos.Distancia(t.Texto.ToUpperInvariant(), c) > 1)) return true;
        return false;
    }

    private static readonly HashSet<string> Tipos = new(StringComparer.OrdinalIgnoreCase)
    {
        "INTEGER","INT","BIGINT","SMALLINT","TINYINT","MEDIUMINT","SERIAL","BIGSERIAL","SMALLSERIAL","TEXT","VARCHAR","CHAR","BOOLEAN","BOOL","REAL","NUMERIC",
        "DECIMAL","FLOAT","DOUBLE","DATE","TIME","TIMESTAMP","TIMESTAMPTZ","DATETIME","INTERVAL","JSON","JSONB","BLOB","BYTEA","UUID","ENUM","MONEY","INET",
        "LONGTEXT","MEDIUMTEXT","TINYTEXT","YEAR","BIT","VARBINARY","CITEXT","XML","POINT","GEOMETRY"
    };

    private static IEnumerable<string> ColumnasDe(Dictionary<string, SchemaTable> esquema, string tabla) =>
        esquema.TryGetValue(tabla, out var t) ? t.Columnas.Select(c => c.Nombre) : Enumerable.Empty<string>();

    // =====================================================================
    //  Linter
    // =====================================================================

    public List<Diagnostico> Diagnosticar(string texto)
    {
        var res = new List<Diagnostico>();
        var toks = Tokenizar(texto);
        var esquema = Esquema();
        var creadas = Creadas(toks);
        var todasColumnas = esquema.Values.SelectMany(t => t.Columnas.Select(c => c.Nombre)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        foreach (var t in toks.Where(t => t.SinCerrar))
            res.Add(new Diagnostico(t.Ini, Math.Min(t.Len, 40), Gravedad.Error,
                t.Tipo == TT.Cadena ? "Falta cerrar la comilla de este texto." : "Falta cerrar este nombre entre comillas."));

        foreach (var st in Sentencias(toks))
        {
            if (st.Count == 0) continue;
            var primero = st[0];
            if (primero.Tipo == TT.Simbolo && primero.Texto is "\\" or "." or "(") continue; // metacomandos y subconsultas sueltas
            var amb = Analizar(st, esquema, creadas);
            var cab = primero.Mayus;

            // 1) palabra inicial
            if (primero.Tipo == TT.Palabra && !Inicios.Contains(cab))
            {
                var p = Fragmentos.Contains(cab) || Palabras.Contains(cab) || Funciones.Contains(cab) ? null : Textos.Parecida(primero.Texto, Inicios.Where(x => x.Length > 2)) ?? Textos.Parecida(primero.Texto, Clausulas);
                if (p is not null)
                    res.Add(new Diagnostico(primero.Ini, primero.Len, Gravedad.Error, $"«{primero.Texto}» no es una orden SQL. ¿Quisiste decir {p}?"));
                else
                    res.Add(new Diagnostico(primero.Ini, primero.Len, Gravedad.Info,
                        $"Esto es un fragmento: «{primero.Texto} …» va dentro de una sentencia completa (SELECT …, CREATE TABLE …). Solo no se puede ejecutar."));
                if (p is null) continue; // un fragmento no se analiza como sentencia
            }

            // 2) paréntesis
            var pila = new Stack<Tok>();
            foreach (var t in st.Where(x => x.Tipo == TT.Simbolo && x.Texto is "(" or ")"))
            {
                if (t.Texto == "(") pila.Push(t);
                else if (pila.Count > 0) pila.Pop();
                else res.Add(new Diagnostico(t.Ini, 1, Gravedad.Error, "Este paréntesis «)» no tiene su «(» de apertura."));
            }
            foreach (var t in pila) res.Add(new Diagnostico(t.Ini, 1, Gravedad.Error, "Falta cerrar este paréntesis «(»."));

            // 3) palabras: erratas, tablas y columnas
            var esCreacion = cab is "CREATE" or "ALTER" or "DROP" or "GRANT" or "REVOKE" or "COMMENT";
            for (var i = 0; i < st.Count; i++)
            {
                var t = st[i];
                var prev = i > 0 ? st[i - 1] : null;
                var sigT = i + 1 < st.Count ? st[i + 1] : null;

                // tabla.columna / alias.columna
                if (t.Tipo is TT.Palabra or TT.Cita && prev is { Texto: "." } && i >= 2 && st[i - 2].Tipo is TT.Palabra or TT.Cita)
                {
                    var calif = st[i - 2].Texto;
                    if (amb.Alias.TryGetValue(calif, out var tabla) && esquema.TryGetValue(tabla, out var et) && t.Texto != "*" &&
                        !et.Columnas.Any(c => c.Nombre.Equals(t.Texto, StringComparison.OrdinalIgnoreCase)))
                    {
                        var p = Textos.Parecida(t.Texto, et.Columnas.Select(c => c.Nombre));
                        res.Add(new Diagnostico(t.Ini, t.Len, Gravedad.Error, $"La tabla {et.Nombre} no tiene la columna «{t.Texto}»." +
                            (p is not null ? $" ¿Quisiste decir «{p}»?" : $" Columnas: {string.Join(", ", et.Columnas.Select(c => c.Nombre).Take(10))}.")));
                    }
                    continue;
                }
                if (t.Tipo != TT.Palabra) continue;
                if (sigT is { Texto: "." }) continue; // calificador
                var u = t.Mayus;
                var conocida = Palabras.Contains(u) || Funciones.Contains(u) || esquema.ContainsKey(t.Texto) || creadas.Contains(t.Texto) ||
                               amb.Alias.ContainsKey(t.Texto) || amb.AliasColumna.Contains(t.Texto) || todasColumnas.Contains(t.Texto, StringComparer.OrdinalIgnoreCase) ||
                               t.Texto.StartsWith('@') || TablasSistema.Contains(t.Texto);

                // contexto de tabla: FROM x, JOIN x, INTO x, UPDATE x
                var tras = prev is { Tipo: TT.Palabra } ? prev.Mayus : "";
                var esperaTabla = tras is "FROM" or "JOIN" or "INTO" or "UPDATE" ||
                                  tras == "TABLE" && i >= 2 && st[i - 2].Mayus is "TRUNCATE" or "ALTER" ||
                                  tras == "," && false;
                if (esperaTabla && !esCreacion && esquema.Count > 0 && !(sigT is { Texto: "(" } && tras != "INTO") && !(sigT is { Texto: "." }))
                {
                    if (!esquema.ContainsKey(t.Texto) && !creadas.Contains(t.Texto) && !TablasSistema.Contains(t.Texto) && !Palabras.Contains(u))
                    {
                        var p = Textos.Parecida(t.Texto, esquema.Keys);
                        res.Add(new Diagnostico(t.Ini, t.Len, Gravedad.Error, $"La tabla «{t.Texto}» no existe." +
                            (p is not null ? $" ¿Quisiste decir «{p}»?" : $" Tablas: {string.Join(", ", esquema.Keys.Take(10))}.")));
                    }
                    continue;
                }
                if (conocida) continue;
                // ¿errata de una palabra clave?
                if (i == 0) continue; // la primera palabra ya la ha revisado la comprobación de inicio
                var clave = sigT is { Texto: "(" } || EsNombre(t, prev, sigT) ? null : Textos.Parecida(t.Texto, Clausulas);
                if (clave is not null && !(prev is { Tipo: TT.Palabra } && prev.Es("AS")))
                {
                    res.Add(new Diagnostico(t.Ini, t.Len, Gravedad.Error, $"«{t.Texto}» no es una palabra de SQL. ¿Quisiste decir {clave}?"));
                    continue;
                }
                // ¿errata de una columna de las tablas de la sentencia?
                var colsAmbito = amb.Tablas.SelectMany(x => ColumnasDe(esquema, x)).ToList();
                if (colsAmbito.Count > 0 && !(prev is { Tipo: TT.Palabra } && prev.Es("AS")) && sigT is not { Texto: "(" })
                {
                    var col = Textos.Parecida(t.Texto, colsAmbito);
                    if (col is not null)
                        res.Add(new Diagnostico(t.Ini, t.Len, Gravedad.Aviso, $"«{t.Texto}» no es una columna de {string.Join(", ", amb.Tablas)}. ¿Quisiste decir «{col}»?"));
                }
            }

            // 4) UPDATE / DELETE sin WHERE
            if ((cab == "UPDATE" || cab == "DELETE") && !st.Any(x => x.Es("WHERE")))
                res.Add(new Diagnostico(primero.Ini, primero.Len, Gravedad.Aviso,
                    $"{cab} sin WHERE afecta a TODAS las filas de la tabla. Si no es lo que quieres, añade WHERE."));

            // 5) SELECT *
            for (var i = 1; i < st.Count; i++)
                if (st[i].Texto == "*" && st[i - 1].Tipo == TT.Palabra && (st[i - 1].Es("SELECT") || st[i - 1].Es("DISTINCT")))
                    res.Add(new Diagnostico(st[i].Ini, 1, Gravedad.Info, "SELECT * trae todas las columnas. En informes es mejor nombrar solo las que necesitas."));

            // 6) = NULL
            for (var i = 1; i < st.Count; i++)
                if (st[i].Es("NULL") && st[i - 1].Tipo == TT.Simbolo && st[i - 1].Texto is "=" or ">" or "<" && !(i >= 2 && st[i - 2].Texto is ":" or "!" or "<" ) && !(cab is "UPDATE" or "SET" or "INSERT") )
                    res.Add(new Diagnostico(st[i - 1].Ini, st[i].Fin - st[i - 1].Ini, Gravedad.Aviso, "Comparar con = NULL nunca es verdadero. Usa IS NULL (o IS NOT NULL)."));

            // 7) comillas dobles usadas como texto (PostgreSQL / SQLite)
            if (!_mysql)
                for (var i = 1; i < st.Count; i++)
                    if (st[i].Tipo == TT.Cita && st[i].Texto.Length > 0 && st[i - 1].Texto is "=" or "<" or ">" or "(" or "," or "LIKE" &&
                        !esquema.ContainsKey(st[i].Texto) && !todasColumnas.Contains(st[i].Texto, StringComparer.OrdinalIgnoreCase) && !amb.Alias.ContainsKey(st[i].Texto) &&
                        !(cab is "CREATE" or "ALTER"))
                        res.Add(new Diagnostico(st[i].Ini, st[i].Len, Gravedad.Aviso,
                            $"Las comillas dobles son para nombres de tablas o columnas. Para texto usa comillas simples: '{st[i].Texto}'."));

            // 8) falta ';' entre sentencias (una sentencia nueva empieza en otra línea)
            if (cab is "SELECT" or "INSERT" or "UPDATE" or "DELETE" && !st.Any(x => x.Es("TRIGGER") || x.Es("PROCEDURE") || x.Es("FUNCTION")))
                for (var i = 1; i < st.Count; i++)
                {
                    var t = st[i];
                    if (t.Tipo != TT.Palabra || t.Mayus is not ("SELECT" or "INSERT" or "UPDATE" or "DELETE" or "CREATE" or "DROP" or "ALTER" or "BEGIN" or "COMMIT")) continue;
                    var antes = st[i - 1];
                    if (antes.Texto is "(" or "," || antes.Tipo == TT.Palabra && antes.Mayus is "UNION" or "ALL" or "EXCEPT" or "INTERSECT" or "AS" or "EXISTS" or "IN" or "THEN" or "ELSE" or "ON" or "DO" or "FOR") continue;
                    if (cab == "INSERT" && t.Mayus == "SELECT") continue;
                    if (!EmpiezaLinea(texto, t.Ini)) continue;
                    res.Add(new Diagnostico(antes.Fin - 1, 1, Gravedad.Aviso, $"Falta «;» al final de esta sentencia: la siguiente ({t.Mayus}) empieza en otra línea."));
                    break;
                }
        }
        return res;
    }

    private static bool EmpiezaLinea(string s, int pos)
    {
        for (var i = pos - 1; i >= 0; i--)
        {
            if (s[i] == '\n') return true;
            if (!char.IsWhiteSpace(s[i])) return false;
        }
        return true;
    }

    // =====================================================================
    //  Colores
    // =====================================================================

    public List<TokenColor> Colorear(string texto)
    {
        var r = new List<TokenColor>();
        var toks = Tokenizar(texto);
        var esquema = Esquema();
        var creadas = Creadas(toks);
        var columnas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in esquema.Values)
        foreach (var c in t.Columnas)
            columnas.TryAdd(c.Nombre, $"columna {t.Nombre}.{c.Nombre}{(c.Tipo.Length > 0 ? " · " + c.Tipo : "")}{(c.EsPk ? " · clave primaria" : c.EsFk ? " · clave foránea" : "")}");

        foreach (var t in toks.Where(x => x.Tipo == TT.Comentario))
            r.Add(new TokenColor(t.Ini, t.Len, CComentario, Cursiva: true));

        foreach (var st in Sentencias(toks))
        {
            var amb = Analizar(st, esquema, creadas);
            for (var i = 0; i < st.Count; i++)
            {
                var t = st[i];
                var sigT = i + 1 < st.Count ? st[i + 1] : null;
                switch (t.Tipo)
                {
                    case TT.Cadena: r.Add(new TokenColor(t.Ini, t.Len, CCadena, "texto (literal)")); break;
                    case TT.Numero: r.Add(new TokenColor(t.Ini, t.Len, CNumero, "número")); break;
                    case TT.Cita when _mysql && t.Texto.Length > 0 && false: break;
                    case TT.Cita:
                    case TT.Palabra:
                        var n = t.Texto;
                        if (esquema.TryGetValue(n, out var tabla))
                            r.Add(new TokenColor(t.Ini, t.Len, CTabla, $"tabla {tabla.Nombre} · {tabla.Filas} fila(s) · {string.Join(", ", tabla.Columnas.Select(c => c.Nombre).Take(8))}"));
                        else if (creadas.Contains(n) && t.Tipo == TT.Palabra && !Palabras.Contains(n))
                            r.Add(new TokenColor(t.Ini, t.Len, CTabla, "tabla creada por este script"));
                        else if (amb.Alias.TryGetValue(n, out var real) && !real.Equals(n, StringComparison.OrdinalIgnoreCase))
                            r.Add(new TokenColor(t.Ini, t.Len, CTabla, $"alias de la tabla {real}", Cursiva: true));
                        else if (columnas.TryGetValue(n, out var desc) && !(t.Tipo == TT.Palabra && Palabras.Contains(n) && sigT is not { Texto: "," }))
                            r.Add(new TokenColor(t.Ini, t.Len, CColumna, desc));
                        else if (t.Tipo == TT.Palabra && Funciones.Contains(n) && sigT is { Texto: "(" })
                            r.Add(new TokenColor(t.Ini, t.Len, CFuncion, $"función {n.ToUpperInvariant()}()"));
                        else if (t.Tipo == TT.Palabra && t.Mayus is "BEGIN" or "COMMIT" or "ROLLBACK" or "SAVEPOINT" or "CASE" or "WHEN" or "THEN" or "ELSE" or "END" or "IF")
                            r.Add(new TokenColor(t.Ini, t.Len, CControl));
                        else if (t.Tipo == TT.Palabra && Palabras.Contains(n))
                            r.Add(new TokenColor(t.Ini, t.Len, CPalabra));
                        else if (amb.AliasColumna.Contains(n))
                            r.Add(new TokenColor(t.Ini, t.Len, CColumna, "alias de columna (AS)", Cursiva: true));
                        else if (t.Tipo == TT.Cita)
                            r.Add(new TokenColor(t.Ini, t.Len, _mysql ? CCadena : CColumna));
                        break;
                }
            }
        }
        return r;
    }

    // =====================================================================
    //  Autocompletado
    // =====================================================================

    public string? Sugerir(string texto, int cursor)
    {
        if (Textos.EnLiteralOComentario(texto, cursor, _mysql)) return null;
        var (palabra, ini) = Textos.PalabraAntes(texto, cursor);
        if (palabra.Length == 0 || char.IsDigit(palabra[0])) return null;
        var esquema = Esquema();
        var toks = Tokenizar(texto);
        var creadas = Creadas(toks);

        // sentencia que contiene el cursor
        var sentencia = Sentencias(toks).FirstOrDefault(s => s.Count > 0 && s[0].Ini <= cursor && cursor <= s[^1].Fin + 1) ?? new List<Tok>();
        var amb = Analizar(sentencia, esquema, creadas);

        // alias.col
        if (ini > 0 && texto[ini - 1] == '.')
        {
            var (calif, _) = Textos.PalabraAntes(texto, ini - 1);
            var tabla = amb.Alias.TryGetValue(calif, out var t) ? t : calif;
            return Textos.Completar(palabra, ColumnasDe(esquema, tabla), false);
        }

        // palabra anterior
        var j = ini - 1;
        while (j >= 0 && char.IsWhiteSpace(texto[j])) j--;
        var (anterior, _) = j >= 0 ? Textos.PalabraAntes(texto, j + 1) : ("", 0);
        var ant = anterior.ToUpperInvariant();
        if (ant is "FROM" or "JOIN" or "INTO" or "UPDATE" or "TABLE")
            return Textos.Completar(palabra, esquema.Keys.Concat(creadas).OrderBy(x => x.Length), false);

        // una palabra clave ya completa solo se amplía a su pareja (ORDER → ORDER BY)
        var exacta = Palabras.Contains(palabra) || esquema.ContainsKey(palabra);
        var cols = (amb.Tablas.Count > 0 ? amb.Tablas : esquema.Keys.ToList()).SelectMany(x => ColumnasDe(esquema, x)).Distinct(StringComparer.OrdinalIgnoreCase);
        var candidatas = new List<string>();
        if (!exacta) candidatas.AddRange(cols);
        candidatas.AddRange(Sugerencias.Where(s => !exacta || s.StartsWith(palabra + " ", StringComparison.OrdinalIgnoreCase)));
        if (!exacta)
        {
            candidatas.AddRange(Funciones.OrderBy(f => f.Length).Select(f => f + "("));
            candidatas.AddRange(esquema.Keys);
        }
        if (palabra.Length < 2 && candidatas.Count > 0 && !cols.Any(c => c.StartsWith(palabra, StringComparison.OrdinalIgnoreCase))) return null;
        return Textos.Completar(palabra, candidatas);
    }
}
