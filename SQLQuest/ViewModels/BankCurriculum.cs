// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using SQLQuest.Models;

namespace SQLQuest.ViewModels;

/// <summary>
/// Currículo del modo Banco basado en el curso adjunto: fundamentos SQL,
/// SQL intermedio, diseño/normalización, seguridad, proyecto BANCOMAX y DBA.
/// La paleta contiene fragmentos de sintaxis, nunca nombres de tablas/columnas
/// ni sentencias de solución completas.
/// </summary>
public static class BankCurriculum
{
    private static readonly IReadOnlyList<SqlPaletteBlockViewModel> AllBlocks = BuildAll();

    private static SqlPaletteBlockViewModel B(string group, string label, string token, string hint) =>
        new(group, label, token, hint);

    private static IReadOnlyList<SqlPaletteBlockViewModel> BuildAll() => new List<SqlPaletteBlockViewModel>
    {
        // Lectura y filtros
        B("CONSULTA", "SELECT", "SELECT ", "Indica las columnas que quieres consultar."),
        B("CONSULTA", "FROM", " FROM ", "Indica la tabla de origen."),
        B("CONSULTA", "TODAS (*)", "*", "Devuelve todas las columnas."),
        B("CONSULTA", "WHERE", " WHERE ", "Filtra filas antes de agrupar."),
        B("CONSULTA", "AND", " AND ", "Exige que ambas condiciones sean verdaderas."),
        B("CONSULTA", "OR", " OR ", "Acepta cualquiera de las condiciones."),
        B("CONSULTA", "LIKE", " LIKE ", "Busca patrones de texto con % y _."),
        B("CONSULTA", "BETWEEN", " BETWEEN ", "Filtra un rango inclusivo."),
        B("CONSULTA", "IN", " IN ", "Compara con una lista o una subconsulta."),
        B("CONSULTA", "IS NULL", " IS NULL", "Detecta valores ausentes."),
        B("CONSULTA", "ORDER BY", " ORDER BY ", "Ordena las filas del resultado."),
        B("CONSULTA", "ASC", " ASC", "Orden ascendente."),
        B("CONSULTA", "DESC", " DESC", "Orden descendente."),
        B("CONSULTA", "LIMIT", " LIMIT ", "Limita el número de filas."),
        B("CONSULTA", "OFFSET", " OFFSET ", "Salta filas para paginar."),
        B("CONSULTA", "AS", " AS ", "Asigna un alias a una tabla o columna."),
        B("CONSULTA", "JOIN", " JOIN ", "Une tablas por una condición."),
        B("CONSULTA", "INNER JOIN", " INNER JOIN ", "Devuelve solo coincidencias."),
        B("CONSULTA", "LEFT JOIN", " LEFT JOIN ", "Conserva todas las filas de la izquierda."),
        B("CONSULTA", "RIGHT JOIN", " RIGHT JOIN ", "Conserva todas las filas de la derecha."),
        B("CONSULTA", "ON", " ON ", "Define la condición de unión."),
        B("CONSULTA", "GROUP BY", " GROUP BY ", "Agrupa filas para calcular resúmenes."),
        B("CONSULTA", "HAVING", " HAVING ", "Filtra los grupos después de agregarlos."),
        B("CONSULTA", "COUNT()", "COUNT(", "Cuenta filas o valores; escribe el argumento y cierra )."),
        B("CONSULTA", "SUM()", "SUM(", "Suma una columna numérica."),
        B("CONSULTA", "AVG()", "AVG(", "Calcula el promedio."),
        B("CONSULTA", "MIN()", "MIN(", "Devuelve el valor mínimo."),
        B("CONSULTA", "MAX()", "MAX(", "Devuelve el valor máximo."),
        B("CONSULTA", "COALESCE()", "COALESCE(", "Sustituye NULL por otro valor."),
        B("CONSULTA", "UNION", " UNION ", "Combina consultas y elimina duplicados."),
        B("CONSULTA", "UNION ALL", " UNION ALL ", "Combina consultas conservando duplicados."),
        B("CONSULTA", "CASE WHEN", "CASE WHEN ", "Evalúa una condición y devuelve un resultado."),
        B("CONSULTA", "THEN", " THEN ", "Indica el resultado cuando se cumple WHEN."),
        B("CONSULTA", "ELSE", " ELSE ", "Define el resultado alternativo."),
        B("CONSULTA", "END", " END", "Cierra CASE."),
        B("CONSULTA", "WITH (CTE)", "WITH ", "Define una expresión de tabla común."),
        B("CONSULTA", "OVER()", " OVER (", "Convierte una función en función de ventana."),
        B("CONSULTA", "PARTITION BY", " PARTITION BY ", "Divide una ventana en grupos."),
        B("CONSULTA", "ROW_NUMBER()", "ROW_NUMBER()", "Numera las filas dentro de cada ventana."),
        B("CONSULTA", "RANK()", "RANK()", "Clasifica filas y conserva empates."),
        B("CONSULTA", "FILTER (WHERE)", " FILTER (WHERE ", "Filtra las filas que recibe una agregación."),
        B("CONSULTA", "GROUPING SETS", " GROUPING SETS ", "Calcula varios niveles de subtotal."),

        B("CONSULTA", "GROUPING()", "GROUPING(", "Indica si una fila procede de un subtotal o del total general."),
        B("CONSULTA", "NULLIF()", "NULLIF(", "Devuelve NULL cuando dos expresiones son iguales; útil para evitar división por cero."),
        B("CONSULTA", "TRIM()", "TRIM(", "Elimina espacios al inicio y al final del texto."),
        B("CONSULTA", "GENERATE_SERIES()", "generate_series(", "Genera una serie de filas en PostgreSQL para pruebas de volumen."),
        B("CONSULTA", "CURRENT_DATE", "CURRENT_DATE", "Devuelve la fecha actual de la sesión."),
        B("CONSULTA", "NOW()", "now()", "Devuelve la fecha y hora actual de la transacción."),
        B("CONSULTA", "CLOCK_TIMESTAMP()", "clock_timestamp()", "Devuelve la hora real al momento de la llamada."),
        B("CONSULTA", "CURRENT_SETTING()", "current_setting(", "Lee una variable de configuración de PostgreSQL."),
        B("CONSULTA", "SET_CONFIG()", "set_config(", "Establece una variable de configuración en PostgreSQL."),

        // Cambios de datos
        B("CAMBIOS", "INSERT INTO", "INSERT INTO ", "Indica la tabla donde se insertarán filas."),
        B("CAMBIOS", "VALUES", " VALUES ", "Escribe los valores de las nuevas filas."),
        B("CAMBIOS", "UPDATE", "UPDATE ", "Modifica registros existentes."),
        B("CAMBIOS", "SET", " SET ", "Define las columnas que cambiarán."),
        B("CAMBIOS", "DELETE FROM", "DELETE FROM ", "Elimina filas; revisa el WHERE."),
        B("CAMBIOS", "RETURNING", " RETURNING ", "Devuelve las filas modificadas (PostgreSQL)."),
        B("CAMBIOS", "ON CONFLICT", " ON CONFLICT ", "Controla colisiones de claves únicas."),
        B("CAMBIOS", "DO NOTHING", " DO NOTHING", "Ignora la fila que entra en conflicto."),
        B("CAMBIOS", "DO UPDATE SET", " DO UPDATE SET ", "Actualiza el registro que ya existía."),
        B("CAMBIOS", "EXCLUDED", "EXCLUDED.", "Accede al valor que intentabas insertar."),

        // Diseño, estructuras e integridad
        B("DISEÑO", "CREATE TABLE", "CREATE TABLE ", "Crea una tabla nueva."),
        B("DISEÑO", "ALTER TABLE", "ALTER TABLE ", "Modifica una tabla existente."),
        B("DISEÑO", "DROP TABLE", "DROP TABLE ", "Elimina una tabla."),
        B("DISEÑO", "INTEGER", "INTEGER", "Tipo entero."),
        B("DISEÑO", "BIGINT", "BIGINT", "Tipo entero de mayor capacidad."),
        B("DISEÑO", "TEXT", "TEXT", "Tipo de texto."),
        B("DISEÑO", "VARCHAR(100)", "VARCHAR(100)", "Texto con longitud máxima."),
        B("DISEÑO", "NUMERIC(14,2)", "NUMERIC(14,2)", "Decimal exacto, recomendado para importes."),
        B("DISEÑO", "DATE", "DATE", "Tipo fecha."),
        B("DISEÑO", "TIMESTAMPTZ", "TIMESTAMPTZ", "Fecha y hora con zona horaria (PostgreSQL)."),
        B("DISEÑO", "BOOLEAN", "BOOLEAN", "Tipo lógico TRUE/FALSE."),
        B("DISEÑO", "TRUE", "TRUE", "Valor lógico verdadero."),
        B("DISEÑO", "FALSE", "FALSE", "Valor lógico falso."),
        B("DISEÑO", "CHAR(3)", "CHAR(3)", "Texto de longitud fija, útil para códigos de moneda."),
        B("DISEÑO", "PRIMARY KEY", " PRIMARY KEY", "Define la clave primaria."),
        B("DISEÑO", "FOREIGN KEY", " FOREIGN KEY ", "Define una clave foránea."),
        B("DISEÑO", "REFERENCES", " REFERENCES ", "Conecta con una clave de otra tabla."),
        B("DISEÑO", "NOT NULL", " NOT NULL", "Impide valores nulos."),
        B("DISEÑO", "UNIQUE", " UNIQUE", "Impide valores duplicados."),
        B("DISEÑO", "CHECK", " CHECK ", "Define una regla que los datos deben cumplir."),
        B("DISEÑO", "DEFAULT", " DEFAULT ", "Asigna un valor si no se indica otro."),
        B("DISEÑO", "GENERATED IDENTITY", " GENERATED ALWAYS AS IDENTITY", "Genera claves numéricas en PostgreSQL."),
        B("DISEÑO", "CREATE VIEW", "CREATE VIEW ", "Guarda una consulta reutilizable."),
        B("DISEÑO", "CREATE MATERIALIZED VIEW", "CREATE MATERIALIZED VIEW ", "Guarda físicamente el resultado de una consulta."),
        B("DISEÑO", "REFRESH MATERIALIZED VIEW", "REFRESH MATERIALIZED VIEW ", "Actualiza una vista materializada."),
        B("DISEÑO", "CREATE INDEX", "CREATE INDEX ", "Crea un índice de búsqueda."),
        B("DISEÑO", "CREATE UNIQUE INDEX", "CREATE UNIQUE INDEX ", "Crea un índice que además evita duplicados."),
        B("DISEÑO", "USING GIN", " USING GIN", "Usa un índice GIN, por ejemplo para JSONB."),
        B("DISEÑO", "JSONB", "JSONB", "Tipo de documento JSON de PostgreSQL."),
        B("DISEÑO", "->>", " ->> ", "Extrae un valor JSONB como texto."),
        B("DISEÑO", "PARTITION BY RANGE", " PARTITION BY RANGE ", "Define particionamiento por rangos."),
        B("DISEÑO", "PARTITION OF", " PARTITION OF ", "Crea una tabla hija de una partición."),

        // Transacciones y administración
        B("DBA", "BEGIN", "BEGIN", "Inicia una transacción."),
        B("DBA", "COMMIT", "COMMIT", "Confirma todos los cambios de la transacción."),
        B("DBA", "ROLLBACK", "ROLLBACK", "Deshace los cambios pendientes."),
        B("DBA", "SAVEPOINT", "SAVEPOINT ", "Crea un punto de recuperación parcial."),
        B("DBA", "ROLLBACK TO SAVEPOINT", "ROLLBACK TO SAVEPOINT ", "Retrocede al punto de recuperación."),
        B("DBA", "EXPLAIN", "EXPLAIN ", "Muestra el plan que prepara el optimizador."),
        B("DBA", "EXPLAIN ANALYZE", "EXPLAIN (ANALYZE, BUFFERS) ", "Ejecuta y mide la consulta en PostgreSQL."),
        B("DBA", "ANALYZE", "ANALYZE ", "Actualiza estadísticas del optimizador."),
        B("DBA", "INTERVAL", " INTERVAL ", "Representa una duración temporal."),
        B("DBA", "DISTINCT ON", "DISTINCT ON (", "Conserva una fila por grupo en PostgreSQL."),
        B("DBA", "SET search_path", "SET search_path TO ", "Selecciona el esquema actual de PostgreSQL."),
        B("DBA", "CREATE OR REPLACE FUNCTION", "CREATE OR REPLACE FUNCTION ", "Define una función de base de datos."),
        B("DBA", "RETURNS TRIGGER", " RETURNS TRIGGER", "Declara una función para trigger."),
        B("DBA", "LANGUAGE plpgsql", " LANGUAGE plpgsql", "Usa el lenguaje procedural de PostgreSQL."),
        B("DBA", "AS $$", " AS $$", "Abre el cuerpo de una función PostgreSQL."),
        B("DBA", "END; $$;", "END; $$;", "Cierra el cuerpo de una función PostgreSQL."),
        B("DBA", "CREATE TRIGGER", "CREATE TRIGGER ", "Crea automatización por evento."),
        B("DBA", "AFTER", " AFTER ", "Ejecuta el trigger después del evento."),
        B("DBA", "BEFORE", " BEFORE ", "Ejecuta el trigger antes del evento."),
        B("DBA", "UPDATE OF", " UPDATE OF ", "Limita el trigger a columnas actualizadas."),
        B("DBA", "FOR EACH ROW", " FOR EACH ROW", "Ejecuta el trigger por cada fila afectada."),
        B("DBA", "EXECUTE FUNCTION", " EXECUTE FUNCTION ", "Asocia el trigger a su función."),
        B("DBA", "OLD.", "OLD.", "Lee la fila anterior dentro de un trigger."),
        B("DBA", "NEW.", "NEW.", "Lee la fila nueva dentro de un trigger."),
        B("DBA", "RETURN NEW", " RETURN NEW", "Devuelve la nueva fila desde el trigger."),
        B("DBA", "ENABLE ROW LEVEL SECURITY", " ENABLE ROW LEVEL SECURITY", "Activa seguridad por fila."),
        B("DBA", "FORCE ROW LEVEL SECURITY", " FORCE ROW LEVEL SECURITY", "Aplica RLS también al propietario cuando corresponda."),
        B("DBA", "CREATE POLICY", "CREATE POLICY ", "Define reglas de acceso por fila."),
        B("DBA", "FOR ALL", " FOR ALL", "Aplica una política a todas las operaciones."),
        B("DBA", "USING", " USING (", "Define qué filas se pueden ver o modificar."),
        B("DBA", "WITH CHECK", " WITH CHECK (", "Valida las filas nuevas o modificadas."),
        B("DBA", "GRANT", "GRANT ", "Concede privilegios."),
        B("DBA", "REVOKE", "REVOKE ", "Retira privilegios."),
        B("DBA", "CREATE ROLE", "CREATE ROLE ", "Crea un rol PostgreSQL."),
        B("DBA", "INCLUDE", " INCLUDE ", "Añade columnas de cobertura a un índice PostgreSQL."),
        B("DBA", "WHEN", " WHEN ", "Añade una condición a un trigger."),
        B("DBA", "IS DISTINCT FROM", " IS DISTINCT FROM ", "Compara valores tratando NULL de forma segura."),
        B("DBA", "FOR VALUES FROM", " FOR VALUES FROM ", "Define el límite inferior de una partición por rango."),
        B("DBA", "TO", " TO ", "Define el límite superior de una partición por rango."),

        // Sintaxis auxiliar: no contiene identificadores de negocio.
        B("SÍMBOLOS", "(", "(", "Abre una lista o expresión."),
        B("SÍMBOLOS", ")", ")", "Cierra una lista o expresión."),
        B("SÍMBOLOS", ",", ",", "Separa columnas, valores o expresiones."),
        B("SÍMBOLOS", ".", ".", "Califica una columna con el alias de su tabla."),
        B("SÍMBOLOS", "=", "=", "Compara igualdad o asigna valores."),
        B("SÍMBOLOS", ">", ">", "Compara si un valor es mayor."),
        B("SÍMBOLOS", "<", "<", "Compara si un valor es menor."),
        B("SÍMBOLOS", ">=", ">=", "Compara si un valor es mayor o igual."),
        B("SÍMBOLOS", "<=", "<=", "Compara si un valor es menor o igual."),
        B("SÍMBOLOS", "<>", "<>", "Compara si dos valores son distintos."),
        B("SÍMBOLOS", "+", "+", "Suma valores."),
        B("SÍMBOLOS", "-", "-", "Resta valores."),
        B("SÍMBOLOS", "::", "::", "Convierte un valor a otro tipo en PostgreSQL."),
        B("SÍMBOLOS", "||", " || ", "Concatena cadenas de texto."),
        B("SÍMBOLOS", "%", " % ", "Calcula el resto de una división."),
        B("SÍMBOLOS", ";", ";", "Cierra una sentencia SQL.")
    };

    public static string TrackFor(Mission mission)
    {
        if (mission.Aleatoria) return "CONTRATO EXTRA · ESPECIALIZACIÓN DBA";
        return mission.Id switch
        {
            <= 103 => "CURSO · MÓDULO 01 · FUNDAMENTOS Y CONSULTAS",
            <= 106 => "CURSO · MÓDULO 01 · INSERT, UPDATE Y DELETE",
            107 => "CURSO · MÓDULO 01 · CREATE TABLE Y RESTRICCIONES",
            108 or 109 => "CURSO · MÓDULO 02 · JOIN Y RELACIONES",
            110 or 111 => "CURSO · MÓDULO 02 · AGREGACIONES Y SUBCONSULTAS",
            112 => "CURSO · MÓDULO 02 · VISTAS",
            113 => "CURSO · MÓDULO 03 · DISEÑO Y NORMALIZACIÓN",
            114 => "CURSO · MÓDULO 02 / PROYECTO BANCOMAX · TRANSACCIONES",
            115 => "PROYECTO BANCOMAX · INFORME SQL 1–2",
            116 => "PROYECTO BANCOMAX · ÍNDICES Y EXPLAIN",
            117 => "DBA AVANZADO · TRIGGERS Y AUDITORÍA",
            118 => "DBA AVANZADO · SEGURIDAD POR FILAS (RLS)",
            119 => "DBA AVANZADO · INGESTA IDEMPOTENTE",
            120 => "DBA AVANZADO · SAVEPOINT Y RECUPERACIÓN",
            121 => "DBA AVANZADO · INTEGRIDAD Y MODELO RELACIONAL",
            _ => "PROYECTO FINAL · ARQUITECTURA COMPLETA BANCOMAX"
        };
    }

    public static string DialogueFor(Mission mission)
    {
        if (mission.Aleatoria)
            return "Supervisor de guardia: Este contrato llega de una unidad especializada. Prepara el SQL, revisa el esquema y demuestra que el resultado es reproducible. Solo dispones de los bloques habilitados para este caso.";

        return mission.Id switch
        {
            101 => "Supervisora: Bienvenido a Bancomax. Antes de tocar datos, aprende a leer el registro de clientes. La tabla ya está preparada; selecciona las columnas que necesita el equipo KYC.",
            102 => "Supervisora de cumplimiento: Necesito solo los expedientes de la sucursal Norte que alcancen el score mínimo. Las dos condiciones deben cumplirse al mismo tiempo.",
            103 => "Director de sucursales: Prepara el top tres de cuentas por saldo. La gerencia quiere ver el mayor saldo primero y no necesita el listado completo.",
            104 => "Supervisora de altas: Acaba de llegar un expediente aprobado. Inserta el nuevo cliente en la tabla existente y respeta los campos obligatorios y las restricciones UNIQUE.",
            105 => "Jefe de caja: Antifraude ordenó bloquear una cuenta concreta. Cambia solo ese registro. Un UPDATE sin el filtro correcto puede afectar a toda la sucursal.",
            106 => "Auditor: Hay una tarjeta cancelada cuyo período de retención terminó. Elimina únicamente las tarjetas que cumplan ambas condiciones; conserva las demás.",
            107 => "Arquitecta de datos: No hay tabla de beneficiarios. Diseña la estructura, define claves y restricciones y carga dos registros válidos. Esta vez tú construyes el esquema.",
            108 => "Supervisora de cuentas: Relaciona cada cuenta con su titular. El nombre está en clientes_banco y los saldos están en cuentas: usa la clave que conecta ambas tablas.",
            109 => "Jefa de experiencia: Necesito encontrar clientes que aún no tienen cuenta. Conserva todos los clientes en el cruce y detecta los que no tienen una fila relacionada.",
            110 => "Directora financiera: Resume las operaciones por sucursal. Cuenta movimientos, suma importes y elimina los grupos cuyo total no llega al umbral.",
            111 => "Analista de riesgo: Cruza dos señales: préstamo moroso o score bajo. Una subconsulta te dará el primer grupo; UNION combinará ambos sin duplicados.",
            112 => "Director de operaciones: Este informe se repite cada mañana. Publícalo como vista reutilizable, conserva clientes sin cuentas y devuelve saldo cero cuando la suma sea NULL.",
            113 => "Arquitecta principal: La nueva sucursal no tiene base de datos. Construye las tres entidades normalizadas, con PK, FK y restricciones, antes de insertar movimientos.",
            114 => "Jefe de tesorería: Completa una transferencia entre dos cuentas. El débito, el crédito y los asientos deben confirmarse juntos. Abre la transacción y ciérrala correctamente.",
            115 => "Directora de análisis: El equipo ya conecta a PostgreSQL. Construye el informe de depósitos por cliente y publícalo como vista para dirección.",
            116 => "DBA de rendimiento: Los extractos por cuenta y fecha tardan demasiado. Diseña un índice compuesto, actualiza estadísticas y compara el plan real con EXPLAIN ANALYZE.",
            117 => "Auditor interno: Cada cambio de saldo debe dejar evidencia automáticamente. Construye una función y un trigger que registren el antes y el después sin depender del operador.",
            118 => "Responsable de seguridad: El personal de cada sucursal solo puede ver sus propios clientes. Activa RLS y define una política con USING y WITH CHECK.",
            119 => "Jefe de integraciones: El proveedor reenvía extractos y repite referencias. Tu carga debe ser idempotente: conserva la última versión y no dupliques referencias.",
            120 => "DBA de guardia: Un ajuste de mantenimiento salió mal. Recupera el saldo hasta un SAVEPOINT, descarta solo el cambio incorrecto y confirma el ajuste correcto.",
            121 => "Arquitecta de datos: Diseña el núcleo relacional con claves, reglas de negocio, restricciones compuestas y un índice parcial para cuentas activas.",
            _ => "Directora de tecnología: Este es el examen final. Construye la infraestructura completa de BANCOMAX, carga datos coherentes y publica el panel materializado con CTE y funciones de ventana. Tienes todo el catálogo SQL disponible."
        };
    }

    public static string SchemaPolicy(Mission mission) => mission.Id switch
    {
        107 or 113 or >= 115 => "INFRAESTRUCTURA A TU CARGO · No hay tablas de negocio precreadas. Diseña nombres, columnas, tipos, claves, relaciones y restricciones.",
        _ => "ESQUEMA PREPARADO · El banco entregó las tablas y datos iniciales. Trabaja sobre ellas; no las recrees."
    };

    public static string CommandsInfo(Mission mission, int count) =>
        IsFullCatalog(mission)
            ? $"CATÁLOGO COMPLETO · {count} fragmentos SQL disponibles"
            : $"PALETA DEL ENCARGO · {count} fragmentos permitidos";

    public static string LockedInfo(Mission mission) => IsFullCatalog(mission)
        ? "Catálogo abierto: consulta, cambios, diseño, transacciones y operaciones DBA. Los nombres de tablas/columnas y los valores los escribes tú."
        : "Los comandos no autorizados para este encargo están ocultos. Se desbloquean con la progresión del curso y la carrera DBA.";

    private static bool IsFullCatalog(Mission mission) => mission.EsJefeFinal || mission.CatalogoCompleto;

    public static IReadOnlyList<SqlPaletteBlockViewModel> PaletteFor(Mission mission)
    {
        if (IsFullCatalog(mission)) return AllBlocks;
        var labels = mission.Aleatoria ? PaletteForContractLabels(mission.Id) : PaletteForMainLabels(mission.Id);
        var allowed = labels.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return AllBlocks.Where(block => allowed.Contains(block.Label)).ToList();
    }

    private static string[] PaletteForMainLabels(int id) => id switch
    {
        101 => new[] { "SELECT", "FROM", "TODAS (*)", ",", ";" },
        102 => new[] { "SELECT", "FROM", "WHERE", "AND", "OR", "=", ">=", "<", ",", ";" },
        103 => new[] { "SELECT", "FROM", "ORDER BY", "ASC", "DESC", "LIMIT", "OFFSET", ",", ";" },
        104 => new[] { "INSERT INTO", "VALUES", "(", ")", ",", ";" },
        105 => new[] { "UPDATE", "SET", "WHERE", "=", "+", "-", ";" },
        106 => new[] { "DELETE FROM", "WHERE", "AND", "=", "<", ";" },
        107 => new[] { "CREATE TABLE", "INTEGER", "TEXT", "VARCHAR(100)", "NUMERIC(14,2)", "PRIMARY KEY", "NOT NULL", "UNIQUE", "CHECK", "DEFAULT", "BETWEEN", "AND", "INSERT INTO", "VALUES", "(", ")", ",", ";" },
        108 => new[] { "SELECT", "FROM", "AS", "INNER JOIN", "ON", ".", ",", ";" },
        109 => new[] { "SELECT", "FROM", "AS", "LEFT JOIN", "ON", ".", "WHERE", "IS NULL", ";" },
        110 => new[] { "SELECT", "FROM", "AS", "COUNT()", "TODAS (*)", "SUM()", "GROUP BY", "HAVING", "ORDER BY", "ASC", "DESC", ">=", ",", "(", ")", ";" },
        111 => new[] { "SELECT", "FROM", "WHERE", "IN", "UNION", "UNION ALL", "=", "<", "(", ")", ";" },
        112 => new[] { "CREATE VIEW", "AS", "SELECT", "FROM", "LEFT JOIN", "ON", ".", "GROUP BY", "COUNT()", "SUM()", "COALESCE()", "ORDER BY", ",", "(", ")", ";" },
        113 => new[] { "CREATE TABLE", "INTEGER", "BIGINT", "TEXT", "VARCHAR(100)", "NUMERIC(14,2)", "PRIMARY KEY", "FOREIGN KEY", "REFERENCES", "NOT NULL", "UNIQUE", "CHECK", "DEFAULT", "=", ">=", "INSERT INTO", "VALUES", "(", ")", ",", ";" },
        114 => new[] { "BEGIN", "COMMIT", "ROLLBACK", "INSERT INTO", "VALUES", "UPDATE", "SET", "WHERE", "AND", "=", "+", "-", "(", ")", ",", ";" },
        115 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "TEXT", "NUMERIC(14,2)", "PRIMARY KEY", "FOREIGN KEY", "REFERENCES", "NOT NULL", "CHECK", "DEFAULT", "NOW()", "INSERT INTO", "VALUES", "CREATE VIEW", "AS", "SELECT", "FROM", "INNER JOIN", "ON", ".", "GROUP BY", "HAVING", "SUM()", "COUNT()", "ORDER BY", "DESC", ",", "(", ")", ";" },
        116 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "DATE", "TEXT", "NUMERIC(14,2)", "PRIMARY KEY", "NOT NULL", "INSERT INTO", "CREATE INDEX", "ON", "INCLUDE", "ANALYZE", "EXPLAIN ANALYZE", "SELECT", "FROM", "AS", "WHERE", "AND", ">=", "ORDER BY", "DESC", "GENERATE_SERIES()", "+", "%", "||", ",", "(", ")", ";" },
        117 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "NUMERIC(14,2)", "TIMESTAMPTZ", "PRIMARY KEY", "NOT NULL", "CHECK", "DEFAULT", "CLOCK_TIMESTAMP()", "CREATE OR REPLACE FUNCTION", "RETURNS TRIGGER", "LANGUAGE plpgsql", "AS $$", "END; $$;", "BEGIN", "INSERT INTO", "VALUES", "RETURN NEW", "OLD.", "NEW.", "CREATE TRIGGER", "AFTER", "UPDATE OF", "ON", "FOR EACH ROW", "WHEN", "IS DISTINCT FROM", "EXECUTE FUNCTION", "WHERE", "=", ",", "(", ")", ";" },
        118 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "INTEGER", "TEXT", "PRIMARY KEY", "NOT NULL", "INSERT INTO", "VALUES", "ALTER TABLE", "ENABLE ROW LEVEL SECURITY", "FORCE ROW LEVEL SECURITY", "CREATE POLICY", "FOR ALL", "USING", "WITH CHECK", "CURRENT_SETTING()", "SET_CONFIG()", "::", "GRANT", "REVOKE", "SELECT", "FROM", "WHERE", "ORDER BY", "=", ",", "(", ")", ";" },
        119 => new[] { "CREATE TABLE", "TEXT", "NUMERIC(14,2)", "TIMESTAMPTZ", "PRIMARY KEY", "NOT NULL", "INSERT INTO", "VALUES", "SELECT", "FROM", "DISTINCT ON", "ON CONFLICT", "DO UPDATE SET", "EXCLUDED", "DO NOTHING", "ORDER BY", "DESC", ",", "(", ")", ";" },
        120 => new[] { "CREATE TABLE", "BIGINT", "NUMERIC(14,2)", "PRIMARY KEY", "NOT NULL", "CHECK", "INSERT INTO", "VALUES", "BEGIN", "SAVEPOINT", "ROLLBACK TO SAVEPOINT", "UPDATE", "SET", "WHERE", "COMMIT", "ROLLBACK", "=", "+", ";" },
        121 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "TEXT", "NUMERIC(14,2)", "TIMESTAMPTZ", "PRIMARY KEY", "FOREIGN KEY", "REFERENCES", "NOT NULL", "UNIQUE", "CHECK", "DEFAULT", "NOW()", "INSERT INTO", "VALUES", "CREATE INDEX", "WHERE", "IN", "=", ">=", "(", ")", ",", ";" },
        _ => new[] { "SELECT", "FROM", "WHERE", "INSERT INTO", "VALUES", "UPDATE", "SET", "CREATE TABLE", "PRIMARY KEY", "FOREIGN KEY", "JOIN", "ON", "GROUP BY", "ORDER BY", "BEGIN", "COMMIT", "ROLLBACK", "EXPLAIN", ";" }
    };

    private static string[] PaletteForContractLabels(int id) => id switch
    {
        123 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "TEXT", "PRIMARY KEY", "UNIQUE", "NOT NULL", "INSERT INTO", "VALUES", "ON CONFLICT", "DO NOTHING", "(", ")", ",", ";" },
        124 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "TEXT", "NUMERIC(14,2)", "PRIMARY KEY", "NOT NULL", "INSERT INTO", "VALUES", "CREATE VIEW", "AS", "SELECT", "FROM", "CASE WHEN", "THEN", "ELSE", "END", "WHERE", "<", ";" },
        125 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "TEXT", "NUMERIC(14,2)", "PRIMARY KEY", "UNIQUE", "NOT NULL", "CHECK", "INSERT INTO", "VALUES", "BEGIN", "COMMIT", "ON CONFLICT", "DO NOTHING", "(", ")", ",", ";" },
        126 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "TEXT", "JSONB", "TIMESTAMPTZ", "PRIMARY KEY", "NOT NULL", "DEFAULT", "NOW()", "INSERT INTO", "VALUES", "CREATE VIEW", "AS", "SELECT", "FROM", "::", "->>", "(", ")", ",", ";" },
        127 => new[] { "CREATE TABLE", "TEXT", "NUMERIC(14,2)", "NOT NULL", "INSERT INTO", "VALUES", "CREATE VIEW", "AS", "SELECT", "FROM", "SUM()", "GROUPING()", "GROUPING SETS", "GROUP BY", "ORDER BY", "(", ")", ",", ";" },
        128 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "NUMERIC(14,2)", "DATE", "BOOLEAN", "TRUE", "FALSE", "PRIMARY KEY", "NOT NULL", "INSERT INTO", "VALUES", "CREATE VIEW", "AS", "SELECT", "FROM", "WHERE", "CURRENT_DATE", "INTERVAL", "BETWEEN", "AND", "+", ">=", "<=", ";" },
        129 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "TEXT", "PRIMARY KEY", "NOT NULL", "INSERT INTO", "VALUES", "CREATE VIEW", "AS", "SELECT", "FROM", "COUNT()", "TODAS (*)", "FILTER (WHERE)", "GROUP BY", "=", "(", ")", ";" },
        130 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "TEXT", "DATE", "PRIMARY KEY", "NOT NULL", "INSERT INTO", "VALUES", "UPDATE", "SET", "WHERE", "CURRENT_DATE", "INTERVAL", "RETURNING", "SELECT", "FROM", ">", "=", "-", ";" },
        131 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "TEXT", "NUMERIC(14,2)", "TIMESTAMPTZ", "DEFAULT", "NOW()", "NOT NULL", "CHECK", "UNIQUE", "INSERT INTO", "VALUES", "UPDATE", "SET", "WHERE", "IN", "=", "SELECT", "FROM", "PRIMARY KEY", "FOREIGN KEY", "REFERENCES", "(", ")", ",", ";" },
        132 => new[] { "CREATE TABLE", "BIGINT", "GENERATED IDENTITY", "TEXT", "NUMERIC(14,2)", "PRIMARY KEY", "NOT NULL", "INSERT INTO", "VALUES", "CREATE VIEW", "AS", "WITH (CTE)", "SELECT", "FROM", "AVG()", "NULLIF()", "OVER()", "PARTITION BY", "RANK()", "ORDER BY", "(", ")", ",", ";" },
        133 => new[] { "CREATE TABLE", "BIGINT", "DATE", "NUMERIC(14,2)", "NOT NULL", "PRIMARY KEY", "PARTITION BY RANGE", "PARTITION OF", "FOR VALUES FROM", "TO", "INSERT INTO", "VALUES", "CREATE INDEX", "ON", "(", ")", ",", ";" },
        _ => AllBlocks.Select(b => b.Label).ToArray()
    };
}

/// <summary>Un fragmento de SQL arrastrable desde la bandeja al editor.</summary>
public sealed class SqlPaletteBlockViewModel
{
    public string Group { get; }
    public string Label { get; }
    public string Token { get; }
    public string Hint { get; }

    public SqlPaletteBlockViewModel(string group, string label, string token, string hint)
    {
        Group = group;
        Label = label;
        Token = token;
        Hint = hint;
    }

    /// <summary>Documentación detallada del bloque (si existe en el catálogo).</summary>
    public SQLQuest.Services.DocBloque? Doc => SQLQuest.Services.DocBloques.Buscar(Label);

    public string DocTooltip => Doc is { } d ? $"{d.Titulo}\n{d.Sintaxis}\n\n{d.Explicacion}" : $"{Label}\n{Hint}";
}
