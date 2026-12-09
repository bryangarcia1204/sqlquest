// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Collections.Generic;
using System.Linq;
using SQLQuest.Services.Redis;

namespace SQLQuest.Services.Lenguajes;

/// <summary>
/// Comandos SQL que enseña el juego, por dialecto (SQLite, PostgreSQL, MySQL), agrupados en «archivadores»
/// desplegables. Reutiliza <see cref="ComandoRedis"/> como ficha (nombre, grupo, sintaxis, qué hace, ejemplo, cuidado).
/// </summary>
public static partial class CatalogoSql
{
    private static ComandoRedis C(string nombre, string grupo, string sintaxis, string que, string ejemplo, string cuidado = "") =>
        new(nombre, grupo, sintaxis, que, ejemplo, "", 0, -1, false, cuidado);

    public static readonly string[] Grupos =
    {
        "Explorar la base", "Consultar", "Filtrar", "Agrupar y resumir", "Unir tablas", "Funciones", "Fechas y horas",
        "Tipos de datos", "Modificar datos", "Estructura (DDL)", "Índices y vistas", "Transacciones", "Usuarios y permisos",
        "Avanzado", "Programar en la base", "JSON", "Terminal y copias"
    };

    public static string ColorGrupo(string g) => g switch
    {
        "Explorar la base" => "#94A3B8", "Consultar" => "#22D3EE", "Filtrar" => "#38BDF8", "Agrupar y resumir" => "#A78BFA",
        "Unir tablas" => "#34D399", "Funciones" => "#DCDCAA", "Modificar datos" => "#FBBF24", "Estructura (DDL)" => "#FB923C",
        "Índices y vistas" => "#F472B6", "Transacciones" => "#F87171", "Usuarios y permisos" => "#C084FC", "Avanzado" => "#60A5FA",
        "Programar en la base" => "#4EC9B0", "JSON" => "#E9A06F",
        "Fechas y horas" => "#FDE68A", "Tipos de datos" => "#86EFAC", "Terminal y copias" => "#CBD5E1", _ => "#E2E8F0"
    };

    // ---------------- comunes a los tres motores ----------------
    private static IEnumerable<ComandoRedis> Comunes(string d)
    {
        var pg = d == Dialectos.Postgres; var my = d == Dialectos.MySql;
        yield return C("SELECT", "Consultar", "SELECT columna1, columna2 FROM tabla;", "Lee datos. Pon las columnas que quieres ver separadas por comas, o * para todas.", "SELECT nombre, saldo FROM clientes;");
        yield return C("FROM", "Consultar", "… FROM tabla [alias]", "Dice de qué tabla salen los datos. Un alias corto (c) ahorra escribir.", "SELECT c.nombre FROM clientes c;");
        yield return C("*", "Consultar", "SELECT * FROM tabla;", "Todas las columnas. Cómodo para explorar; en informes mejor nombra las columnas.", "SELECT * FROM cuentas;");
        yield return C("AS", "Consultar", "expresión AS alias", "Pone un nombre a una columna calculada o a una tabla.", "SELECT saldo * 0.05 AS interes FROM cuentas;");
        yield return C("DISTINCT", "Consultar", "SELECT DISTINCT columna FROM tabla;", "Quita las filas repetidas del resultado.", "SELECT DISTINCT ciudad FROM clientes;");
        yield return C("ORDER BY", "Consultar", "… ORDER BY columna [ASC|DESC]", "Ordena el resultado (ASC de menor a mayor, DESC al revés).", "SELECT nombre, saldo FROM cuentas ORDER BY saldo DESC;");
        yield return C("LIMIT", "Consultar", "… LIMIT n [OFFSET m]", "Devuelve como mucho n filas (OFFSET salta las m primeras: paginación).", "SELECT * FROM movimientos ORDER BY fecha DESC LIMIT 10;");

        yield return C("WHERE", "Filtrar", "… WHERE condición", "Solo las filas que cumplen la condición. En UPDATE y DELETE decide qué filas cambian.", "SELECT * FROM clientes WHERE ciudad = 'Madrid';", "Sin WHERE, UPDATE y DELETE afectan a TODAS las filas.");
        yield return C("AND", "Filtrar", "condición1 AND condición2", "Se tienen que cumplir las dos.", "WHERE saldo > 1000 AND tipo = 'ahorro'");
        yield return C("OR", "Filtrar", "condición1 OR condición2", "Basta con que se cumpla una. Usa paréntesis al mezclar con AND.", "WHERE ciudad = 'Madrid' OR ciudad = 'Sevilla'");
        yield return C("IN", "Filtrar", "columna IN (v1, v2, …)", "La columna vale alguno de los valores de la lista (o de una subconsulta).", "WHERE ciudad IN ('Madrid', 'Valencia')");
        yield return C("BETWEEN", "Filtrar", "columna BETWEEN a AND b", "Entre dos valores, ambos incluidos.", "WHERE saldo BETWEEN 100 AND 500");
        yield return C("LIKE", "Filtrar", "columna LIKE 'patrón'", "Busca texto: % = cualquier cosa, _ = un carácter." + (pg ? " ILIKE no distingue mayúsculas." : ""), "WHERE email LIKE '%@gmail.com'");
        yield return C("IS NULL", "Filtrar", "columna IS NULL / IS NOT NULL", "Comprueba si falta el valor. NUNCA uses = NULL (siempre da desconocido).", "WHERE telefono IS NULL");
        if (pg) yield return C("ILIKE", "Filtrar", "columna ILIKE 'patrón'", "LIKE sin distinguir mayúsculas y minúsculas (solo PostgreSQL).", "WHERE nombre ILIKE 'ana%'");

        yield return C("COUNT", "Agrupar y resumir", "COUNT(*) / COUNT(columna)", "Cuenta filas (COUNT(columna) no cuenta los NULL).", "SELECT COUNT(*) FROM clientes;");
        yield return C("SUM", "Agrupar y resumir", "SUM(columna)", "Suma los valores.", "SELECT SUM(saldo) FROM cuentas;");
        yield return C("AVG", "Agrupar y resumir", "AVG(columna)", "Media.", "SELECT AVG(saldo) FROM cuentas;");
        yield return C("MIN", "Agrupar y resumir", "MIN(columna) / MAX(columna)", "Valor mínimo (MAX: máximo).", "SELECT MIN(saldo), MAX(saldo) FROM cuentas;");
        yield return C("GROUP BY", "Agrupar y resumir", "… GROUP BY columna", "Junta las filas con el mismo valor para resumirlas con COUNT, SUM… Toda columna del SELECT que no sea un resumen debe ir en el GROUP BY.", "SELECT ciudad, COUNT(*) FROM clientes GROUP BY ciudad;");
        yield return C("HAVING", "Agrupar y resumir", "… GROUP BY x HAVING condición", "Como WHERE pero para los grupos (filtra por el resultado del resumen).", "SELECT ciudad, COUNT(*) FROM clientes GROUP BY ciudad HAVING COUNT(*) > 1;");

        yield return C("INNER JOIN", "Unir tablas", "FROM a INNER JOIN b ON a.id = b.a_id", "Une filas de dos tablas que encajan por la condición ON. Las que no tienen pareja desaparecen.", "SELECT c.nombre, cu.saldo FROM clientes c INNER JOIN cuentas cu ON cu.cliente_id = c.id;");
        yield return C("LEFT JOIN", "Unir tablas", "FROM a LEFT JOIN b ON …", "Todas las filas de la izquierda, aunque no tengan pareja (sus columnas de b salen NULL). Con WHERE b.id IS NULL encuentras «los que no tienen».", "SELECT c.nombre FROM clientes c LEFT JOIN cuentas cu ON cu.cliente_id = c.id WHERE cu.id IS NULL;");
        yield return C("RIGHT JOIN", "Unir tablas", "FROM a RIGHT JOIN b ON …", "Todas las filas de la derecha. Casi siempre se escribe como LEFT JOIN dando la vuelta a las tablas.", "SELECT * FROM cuentas cu RIGHT JOIN clientes c ON cu.cliente_id = c.id;");
        if (!my) yield return C("FULL JOIN", "Unir tablas", "FROM a FULL OUTER JOIN b ON …", "Todas las filas de las dos tablas, tengan pareja o no.", "SELECT * FROM a FULL JOIN b ON a.id = b.a_id;");
        yield return C("CROSS JOIN", "Unir tablas", "FROM a CROSS JOIN b", "Todas las combinaciones posibles (producto cartesiano).", "SELECT * FROM tallas CROSS JOIN colores;");
        yield return C("ON", "Unir tablas", "JOIN tabla ON condición", "Condición que dice cómo encajan las filas al unir.", "JOIN cuentas cu ON cu.cliente_id = c.id");
        yield return C("UNION", "Unir tablas", "consulta1 UNION [ALL] consulta2", "Pone los resultados uno debajo de otro (UNION quita repetidos, UNION ALL no).", "SELECT email FROM clientes UNION SELECT email FROM empleados;");
        yield return C("EXISTS", "Unir tablas", "WHERE EXISTS (subconsulta)", "Verdadero si la subconsulta devuelve alguna fila.", "SELECT * FROM clientes c WHERE EXISTS (SELECT 1 FROM cuentas cu WHERE cu.cliente_id = c.id);");

        yield return C("CASE", "Funciones", "CASE WHEN cond THEN v1 ELSE v2 END", "Un «si… entonces…» dentro de la consulta.", "SELECT nombre, CASE WHEN saldo < 0 THEN 'descubierto' ELSE 'ok' END AS estado FROM cuentas;");
        yield return C("COALESCE", "Funciones", "COALESCE(a, b, …)", "El primer valor que no sea NULL (valor por defecto).", "SELECT COALESCE(telefono, 'sin teléfono') FROM clientes;");
        yield return C("ROUND", "Funciones", "ROUND(número, decimales)", "Redondea.", "SELECT ROUND(AVG(saldo), 2) FROM cuentas;");
        yield return C("UPPER", "Funciones", "UPPER(texto) / LOWER(texto)", "Pasa a mayúsculas (LOWER a minúsculas).", "SELECT UPPER(nombre) FROM clientes;");
        yield return C("LENGTH", "Funciones", my ? "CHAR_LENGTH(texto)" : "LENGTH(texto)", "Número de caracteres.", my ? "SELECT CHAR_LENGTH(nombre) FROM clientes;" : "SELECT LENGTH(nombre) FROM clientes;");
        yield return C(my ? "CONCAT" : "||", "Funciones", my ? "CONCAT(a, b, …)" : "a || b", "Junta textos.", my ? "SELECT CONCAT(nombre, ' (', ciudad, ')') FROM clientes;" : "SELECT nombre || ' (' || ciudad || ')' FROM clientes;");
        yield return C(d == Dialectos.Sqlite ? "date('now')" : "NOW()", "Funciones", d == Dialectos.Sqlite ? "date('now'), datetime('now')" : "NOW(), CURRENT_DATE", "Fecha y hora actuales.", d == Dialectos.Sqlite ? "SELECT * FROM movimientos WHERE fecha >= date('now', '-7 days');" : pg ? "SELECT * FROM movimientos WHERE fecha >= NOW() - INTERVAL '7 days';" : "SELECT * FROM movimientos WHERE fecha >= NOW() - INTERVAL 7 DAY;");
        yield return C("CAST", "Funciones", "CAST(valor AS tipo)", "Convierte de un tipo a otro." + (pg ? " En PostgreSQL también valor::tipo." : ""), pg ? "SELECT '42'::int;" : "SELECT CAST('42' AS " + (my ? "SIGNED" : "INTEGER") + ");");

        yield return C("INSERT INTO", "Modificar datos", "INSERT INTO tabla (col1, col2) VALUES (v1, v2);", "Añade filas nuevas. Nombra siempre las columnas.", "INSERT INTO clientes (nombre, ciudad) VALUES ('Ana', 'Madrid');");
        yield return C("VALUES", "Modificar datos", "VALUES (…), (…)", "Los valores a insertar; varias filas separadas por comas.", "INSERT INTO tags (nombre) VALUES ('vip'), ('nuevo');");
        yield return C("UPDATE", "Modificar datos", "UPDATE tabla SET col = valor WHERE condición;", "Cambia valores de filas existentes.", "UPDATE cuentas SET saldo = saldo - 100 WHERE id = 1;", "Sin WHERE cambias TODAS las filas.");
        yield return C("SET", "Modificar datos", "SET col1 = v1, col2 = v2", "Las columnas que cambia el UPDATE.", "UPDATE clientes SET ciudad = 'Bilbao' WHERE id = 3;");
        yield return C("DELETE FROM", "Modificar datos", "DELETE FROM tabla WHERE condición;", "Borra filas.", "DELETE FROM sesiones WHERE caducada = 1;", "Sin WHERE borras la tabla entera.");
        if (pg) yield return C("RETURNING", "Modificar datos", "INSERT/UPDATE/DELETE … RETURNING columnas", "Devuelve las filas afectadas (por ejemplo el id generado).", "INSERT INTO clientes (nombre) VALUES ('Ana') RETURNING id;");
        if (pg) yield return C("ON CONFLICT", "Modificar datos", "INSERT … ON CONFLICT (col) DO UPDATE SET … | DO NOTHING", "«Upsert»: si ya existe la fila (clave única) la actualiza o la ignora.", "INSERT INTO saldos (cuenta, total) VALUES (1, 50) ON CONFLICT (cuenta) DO UPDATE SET total = EXCLUDED.total;");
        if (my) yield return C("ON DUPLICATE KEY UPDATE", "Modificar datos", "INSERT … ON DUPLICATE KEY UPDATE col = valor", "«Upsert» de MySQL: si choca con una clave única, actualiza.", "INSERT INTO saldos (cuenta, total) VALUES (1, 50) ON DUPLICATE KEY UPDATE total = VALUES(total);");
        if (!(d == Dialectos.Sqlite)) yield return C("TRUNCATE", "Modificar datos", "TRUNCATE TABLE tabla;", "Vacía la tabla entera de golpe (más rápido que DELETE).", "TRUNCATE TABLE registro_temporal;", "No se puede filtrar con WHERE.");

        yield return C("CREATE TABLE", "Estructura (DDL)", "CREATE TABLE nombre (col tipo restricciones, …);", "Crea una tabla nueva.", pg
            ? "CREATE TABLE clientes (\n  id SERIAL PRIMARY KEY,\n  nombre TEXT NOT NULL,\n  email TEXT UNIQUE\n);"
            : my ? "CREATE TABLE clientes (\n  id INT AUTO_INCREMENT PRIMARY KEY,\n  nombre VARCHAR(100) NOT NULL,\n  email VARCHAR(120) UNIQUE\n) ENGINE=InnoDB;"
                 : "CREATE TABLE clientes (\n  id INTEGER PRIMARY KEY AUTOINCREMENT,\n  nombre TEXT NOT NULL\n);");
        yield return C("PRIMARY KEY", "Estructura (DDL)", "columna … PRIMARY KEY", "Identificador único de cada fila (no se repite ni es NULL).", "id " + (pg ? "SERIAL" : my ? "INT AUTO_INCREMENT" : "INTEGER") + " PRIMARY KEY");
        yield return C("FOREIGN KEY", "Estructura (DDL)", "FOREIGN KEY (col) REFERENCES otra(id) [ON DELETE CASCADE]", "Clave foránea: la columna tiene que apuntar a una fila que exista en la otra tabla.", "cliente_id INT REFERENCES clientes(id) ON DELETE CASCADE");
        yield return C("NOT NULL", "Estructura (DDL)", "columna tipo NOT NULL", "La columna es obligatoria.", "nombre TEXT NOT NULL");
        yield return C("UNIQUE", "Estructura (DDL)", "columna tipo UNIQUE", "No puede haber dos filas con el mismo valor.", "email TEXT UNIQUE");
        yield return C("DEFAULT", "Estructura (DDL)", "columna tipo DEFAULT valor", "Valor que se pone si no lo indicas al insertar.", "activo BOOLEAN DEFAULT TRUE");
        yield return C("CHECK", "Estructura (DDL)", "CHECK (condición)", "Regla que deben cumplir los datos.", "saldo NUMERIC CHECK (saldo >= 0)");
        yield return C("ALTER TABLE", "Estructura (DDL)", "ALTER TABLE t ADD COLUMN … | DROP COLUMN … | RENAME …", "Cambia una tabla existente.", "ALTER TABLE clientes ADD COLUMN telefono TEXT;");
        yield return C("DROP TABLE", "Estructura (DDL)", "DROP TABLE [IF EXISTS] tabla;", "Borra la tabla con todos sus datos.", "DROP TABLE IF EXISTS pruebas;", "No se puede deshacer (salvo dentro de una transacción en PostgreSQL).");
        if (pg) yield return C("SERIAL", "Estructura (DDL)", "id SERIAL / GENERATED ALWAYS AS IDENTITY", "Número que se genera solo al insertar.", "id INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY");
        if (my) yield return C("AUTO_INCREMENT", "Estructura (DDL)", "id INT AUTO_INCREMENT", "Número que se genera solo al insertar.", "id INT AUTO_INCREMENT PRIMARY KEY");
        if (pg) yield return C("CREATE SCHEMA", "Estructura (DDL)", "CREATE SCHEMA nombre;", "Crea un esquema (una «carpeta» de tablas dentro de la base).", "CREATE SCHEMA auditoria;");
        if (my || pg) yield return C("CREATE DATABASE", "Estructura (DDL)", "CREATE DATABASE nombre;", "Crea una base de datos nueva.", "CREATE DATABASE bancomax_pruebas;");

        yield return C("CREATE INDEX", "Índices y vistas", "CREATE [UNIQUE] INDEX nombre ON tabla (columnas);", "Índice: hace mucho más rápidas las búsquedas por esa columna (a cambio, las escrituras son algo más lentas).", "CREATE INDEX idx_mov_cuenta ON movimientos (cuenta_id);");
        yield return C("CREATE VIEW", "Índices y vistas", "CREATE VIEW nombre AS SELECT …;", "Vista: una consulta guardada que se usa como si fuera una tabla.", "CREATE VIEW clientes_vip AS SELECT * FROM clientes WHERE vip;");
        if (pg) yield return C("MATERIALIZED VIEW", "Índices y vistas", "CREATE MATERIALIZED VIEW … ; REFRESH MATERIALIZED VIEW …;", "Vista que guarda el resultado (rápida de leer; se refresca a mano).", "REFRESH MATERIALIZED VIEW resumen_diario;");
        yield return C("EXPLAIN", "Índices y vistas", pg ? "EXPLAIN [ANALYZE] consulta;" : my ? "EXPLAIN consulta;" : "EXPLAIN QUERY PLAN consulta;", "Muestra cómo ejecutará el motor la consulta (si usa índices o recorre toda la tabla).", (d == Dialectos.Sqlite ? "EXPLAIN QUERY PLAN " : "EXPLAIN ") + "SELECT * FROM movimientos WHERE cuenta_id = 7;");

        yield return C(my ? "START TRANSACTION" : "BEGIN", "Transacciones", my ? "START TRANSACTION;" : "BEGIN;", "Empieza una transacción: los cambios no son definitivos hasta COMMIT.", (my ? "START TRANSACTION;" : "BEGIN;") + "\nUPDATE cuentas SET saldo = saldo - 100 WHERE id = 1;\nUPDATE cuentas SET saldo = saldo + 100 WHERE id = 2;\nCOMMIT;");
        yield return C("COMMIT", "Transacciones", "COMMIT;", "Confirma la transacción: los cambios quedan guardados.", "COMMIT;");
        yield return C("ROLLBACK", "Transacciones", "ROLLBACK; / ROLLBACK TO SAVEPOINT p;", "Deshace todo lo hecho desde BEGIN (o hasta el savepoint).", "ROLLBACK;");
        yield return C("SAVEPOINT", "Transacciones", "SAVEPOINT nombre;", "Punto intermedio al que puedes volver con ROLLBACK TO.", "SAVEPOINT antes_del_cargo;");
        if (!(d == Dialectos.Sqlite)) yield return C("FOR UPDATE", "Transacciones", "SELECT … FOR UPDATE", "Bloquea las filas leídas hasta el COMMIT para que nadie las cambie a la vez (evita dobles cargos).", "SELECT saldo FROM cuentas WHERE id = 1 FOR UPDATE;");
        if (!(d == Dialectos.Sqlite)) yield return C("ISOLATION LEVEL", "Transacciones", "SET TRANSACTION ISOLATION LEVEL READ COMMITTED | REPEATABLE READ | SERIALIZABLE;", "Cuánto se aísla tu transacción de las demás.", "SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;");

        yield return C("WITH", "Avanzado", "WITH nombre AS (SELECT …) SELECT … FROM nombre;", "CTE: una subconsulta con nombre para escribir consultas largas por pasos.", "WITH ricos AS (SELECT * FROM cuentas WHERE saldo > 5000)\nSELECT COUNT(*) FROM ricos;");
        yield return C("WITH RECURSIVE", "Avanzado", "WITH RECURSIVE r AS (base UNION ALL paso) …", "CTE que se llama a sí misma: jerarquías y árboles (jefes, categorías…).", "WITH RECURSIVE jefes AS (SELECT id, jefe_id FROM empleados WHERE id = 7\n  UNION ALL SELECT e.id, e.jefe_id FROM empleados e JOIN jefes j ON e.id = j.jefe_id)\nSELECT * FROM jefes;");
        yield return C("OVER", "Avanzado", "función() OVER (PARTITION BY … ORDER BY …)", "Funciones de ventana: calculan sobre un grupo de filas SIN juntarlas (rankings, acumulados).", "SELECT nombre, saldo, RANK() OVER (ORDER BY saldo DESC) FROM cuentas;");
        yield return C("ROW_NUMBER", "Avanzado", "ROW_NUMBER() OVER (…)", "Número de fila dentro de cada grupo.", "SELECT *, ROW_NUMBER() OVER (PARTITION BY cliente_id ORDER BY fecha DESC) AS n FROM movimientos;");
        yield return C("PARTITION BY", "Avanzado", "OVER (PARTITION BY columna)", "Divide las filas en grupos para la función de ventana.", "SUM(importe) OVER (PARTITION BY cuenta_id ORDER BY fecha)");
    }

    // ---------------- propios de cada motor ----------------
    private static IEnumerable<ComandoRedis> Postgres()
    {
        yield return C("\\l", "Explorar la base", "\\l", "Lista las bases de datos del servidor (metacomando de psql).", "\\l");
        yield return C("\\c", "Explorar la base", "\\c base", "Cambia a otra base de datos.", "\\c bancomax");
        yield return C("\\dn", "Explorar la base", "\\dn", "Lista los esquemas.", "\\dn");
        yield return C("\\dt", "Explorar la base", "\\dt [esquema.*]", "Lista las tablas.", "\\dt laboratorio.*");
        yield return C("\\d", "Explorar la base", "\\d tabla", "Describe una tabla: columnas, tipos, índices y claves.", "\\d clientes");
        yield return C("\\di", "Explorar la base", "\\di", "Lista los índices.", "\\di");
        yield return C("\\dv", "Explorar la base", "\\dv", "Lista las vistas.", "\\dv");
        yield return C("\\df", "Explorar la base", "\\df", "Lista las funciones.", "\\df");
        yield return C("\\du", "Explorar la base", "\\du", "Lista los roles (usuarios) y sus atributos.", "\\du");
        yield return C("\\dp", "Explorar la base", "\\dp tabla", "Permisos de una tabla (quién puede SELECT, INSERT…).", "\\dp clientes");
        yield return C("\\x", "Explorar la base", "\\x", "Activa/desactiva la vista expandida (una columna por línea).", "\\x");
        yield return C("\\q", "Explorar la base", "\\q", "Sale de psql.", "\\q");
        yield return C("SET search_path", "Explorar la base", "SET search_path TO esquema, public;", "En qué esquemas busca las tablas cuando no pones el prefijo.", "SET search_path TO laboratorio, public;");
        yield return C("SHOW", "Explorar la base", "SHOW parámetro;", "Muestra un parámetro de configuración.", "SHOW search_path;");

        yield return C("CREATE ROLE", "Usuarios y permisos", "CREATE ROLE nombre [LOGIN PASSWORD '…'];", "Crea un rol (usuario si tiene LOGIN, o grupo de permisos).", "CREATE ROLE analista LOGIN PASSWORD 'segura';");
        yield return C("GRANT", "Usuarios y permisos", "GRANT privilegios ON objeto TO rol;", "Da permisos (SELECT, INSERT, UPDATE, DELETE, USAGE…).", "GRANT SELECT ON clientes TO analista;");
        yield return C("REVOKE", "Usuarios y permisos", "REVOKE privilegios ON objeto FROM rol;", "Quita permisos.", "REVOKE DELETE ON cuentas FROM becario;");
        yield return C("ALTER ROLE", "Usuarios y permisos", "ALTER ROLE nombre …;", "Cambia un rol (contraseña, atributos).", "ALTER ROLE analista PASSWORD 'nueva';");
        yield return C("ROW LEVEL SECURITY", "Usuarios y permisos", "ALTER TABLE t ENABLE ROW LEVEL SECURITY; CREATE POLICY …", "Seguridad por filas: cada usuario solo ve las filas que permite la política.", "CREATE POLICY propias ON cuentas USING (sucursal = current_user);");

        yield return C("CREATE FUNCTION", "Programar en la base", "CREATE FUNCTION f(args) RETURNS tipo LANGUAGE plpgsql AS $$ … $$;", "Función guardada en la base (PL/pgSQL).", "CREATE FUNCTION iva(x numeric) RETURNS numeric LANGUAGE sql AS $$ SELECT x * 1.21 $$;");
        yield return C("CREATE TRIGGER", "Programar en la base", "CREATE TRIGGER t AFTER INSERT ON tabla FOR EACH ROW EXECUTE FUNCTION f();", "Disparador: ejecuta una función sola cuando ocurre un INSERT/UPDATE/DELETE.", "CREATE TRIGGER auditar AFTER UPDATE ON cuentas FOR EACH ROW EXECUTE FUNCTION registrar_cambio();");
        yield return C("CREATE PROCEDURE", "Programar en la base", "CREATE PROCEDURE p(args) LANGUAGE plpgsql AS $$ … $$; CALL p(…);", "Procedimiento: como una función pero puede hacer COMMIT y se llama con CALL.", "CALL cerrar_dia('2026-12-07');");
        yield return C("DO", "Programar en la base", "DO $$ BEGIN … END $$;", "Bloque PL/pgSQL anónimo que se ejecuta una vez.", "DO $$ BEGIN RAISE NOTICE 'hola'; END $$;");

        yield return C("JSONB", "JSON", "columna JSONB", "Tipo JSON binario de PostgreSQL (indexable).", "ALTER TABLE clientes ADD COLUMN extra JSONB;");
        yield return C("->>", "JSON", "json -> 'clave' / json ->> 'clave'", "-> devuelve JSON, ->> devuelve texto.", "SELECT extra ->> 'pais' FROM clientes;");
        yield return C("@>", "JSON", "json @> '{…}'", "¿El JSON contiene este otro?", "SELECT * FROM clientes WHERE extra @> '{\"vip\": true}';");
    }

    private static IEnumerable<ComandoRedis> MySql()
    {
        yield return C("SHOW DATABASES", "Explorar la base", "SHOW DATABASES;", "Lista las bases de datos.", "SHOW DATABASES;");
        yield return C("USE", "Explorar la base", "USE base;", "Elige la base de datos con la que trabajar.", "USE bancomax;");
        yield return C("SHOW TABLES", "Explorar la base", "SHOW TABLES;", "Lista las tablas de la base actual.", "SHOW TABLES;");
        yield return C("DESCRIBE", "Explorar la base", "DESCRIBE tabla;", "Columnas de una tabla con su tipo, si admiten NULL y sus claves.", "DESCRIBE clientes;");
        yield return C("SHOW CREATE TABLE", "Explorar la base", "SHOW CREATE TABLE tabla;", "El CREATE TABLE completo (motor, índices, claves foráneas).", "SHOW CREATE TABLE cuentas;");
        yield return C("SHOW INDEX", "Explorar la base", "SHOW INDEX FROM tabla;", "Índices de la tabla.", "SHOW INDEX FROM movimientos;");
        yield return C("SHOW PROCESSLIST", "Explorar la base", "SHOW PROCESSLIST;", "Conexiones y consultas en marcha (para ver bloqueos).", "SHOW PROCESSLIST;");
        yield return C("SHOW VARIABLES", "Explorar la base", "SHOW VARIABLES LIKE 'patrón';", "Configuración del servidor.", "SHOW VARIABLES LIKE 'max_connections';");
        yield return C("SELECT DATABASE()", "Explorar la base", "SELECT DATABASE();", "Qué base estás usando.", "SELECT DATABASE();");

        yield return C("CREATE USER", "Usuarios y permisos", "CREATE USER 'nombre'@'host' IDENTIFIED BY 'clave';", "Crea un usuario (el host dice desde dónde puede entrar).", "CREATE USER 'analista'@'localhost' IDENTIFIED BY 'segura';");
        yield return C("GRANT", "Usuarios y permisos", "GRANT privilegios ON base.tabla TO 'usuario'@'host';", "Da permisos.", "GRANT SELECT ON bancomax.clientes TO 'analista'@'localhost';");
        yield return C("REVOKE", "Usuarios y permisos", "REVOKE privilegios ON base.tabla FROM 'usuario'@'host';", "Quita permisos.", "REVOKE DELETE ON bancomax.* FROM 'becario'@'localhost';");
        yield return C("SHOW GRANTS", "Usuarios y permisos", "SHOW GRANTS FOR 'usuario'@'host';", "Qué permisos tiene un usuario.", "SHOW GRANTS FOR 'analista'@'localhost';");
        yield return C("CREATE ROLE", "Usuarios y permisos", "CREATE ROLE nombre; GRANT rol TO usuario;", "Grupo de permisos reutilizable.", "CREATE ROLE lectura;");

        yield return C("DELIMITER", "Programar en la base", "DELIMITER //  …  //  DELIMITER ;", "Cambia el fin de sentencia para poder escribir procedimientos con ';' dentro.", "DELIMITER //\nCREATE PROCEDURE hola() BEGIN SELECT 'hola'; END //\nDELIMITER ;");
        yield return C("CREATE PROCEDURE", "Programar en la base", "CREATE PROCEDURE p(IN x INT) BEGIN … END;  CALL p(1);", "Procedimiento almacenado.", "CALL cerrar_dia('2026-12-07');");
        yield return C("CREATE FUNCTION", "Programar en la base", "CREATE FUNCTION f(x INT) RETURNS INT DETERMINISTIC RETURN …;", "Función almacenada.", "CREATE FUNCTION iva(x DECIMAL(10,2)) RETURNS DECIMAL(10,2) DETERMINISTIC RETURN x * 1.21;");
        yield return C("CREATE TRIGGER", "Programar en la base", "CREATE TRIGGER t BEFORE INSERT ON tabla FOR EACH ROW …;", "Disparador: se ejecuta solo con cada INSERT/UPDATE/DELETE (NEW y OLD son la fila).", "CREATE TRIGGER no_negativo BEFORE UPDATE ON cuentas FOR EACH ROW\n  SET NEW.saldo = GREATEST(NEW.saldo, 0);");
        yield return C("CREATE EVENT", "Programar en la base", "CREATE EVENT e ON SCHEDULE EVERY 1 DAY DO …;", "Tarea programada dentro de MySQL.", "CREATE EVENT limpiar ON SCHEDULE EVERY 1 DAY DO DELETE FROM sesiones WHERE caduca < NOW();");

        yield return C("JSON_EXTRACT", "JSON", "JSON_EXTRACT(col, '$.clave') / col->>'$.clave'", "Saca un valor de una columna JSON.", "SELECT extra->>'$.pais' FROM clientes;");
        yield return C("JSON_OBJECT", "JSON", "JSON_OBJECT('k', v, …)", "Construye un objeto JSON.", "SELECT JSON_OBJECT('id', id, 'nombre', nombre) FROM clientes;");
    }

    private static IEnumerable<ComandoRedis> Sqlite()
    {
        yield return C(".tables", "Explorar la base", ".tables", "Lista las tablas (comando de la consola sqlite3).", ".tables");
        yield return C(".schema", "Explorar la base", ".schema [tabla]", "Muestra el CREATE TABLE.", ".schema clientes");
        yield return C("PRAGMA table_info", "Explorar la base", "PRAGMA table_info(tabla);", "Columnas de una tabla.", "PRAGMA table_info(clientes);");
        yield return C("sqlite_master", "Explorar la base", "SELECT name FROM sqlite_master WHERE type = 'table';", "Catálogo interno con todas las tablas, índices y vistas.", "SELECT name, sql FROM sqlite_master WHERE type = 'table';");
        yield return C("CREATE TRIGGER", "Programar en la base", "CREATE TRIGGER t AFTER INSERT ON tabla BEGIN … END;", "Disparador que se ejecuta solo.", "CREATE TRIGGER log_alta AFTER INSERT ON clientes BEGIN INSERT INTO log (msg) VALUES ('alta ' || NEW.nombre); END;");
        yield return C("json_extract", "JSON", "json_extract(col, '$.clave')", "Saca un valor de un texto JSON.", "SELECT json_extract(extra, '$.pais') FROM clientes;");
    }

    public static List<ComandoRedis> Para(string dialecto)
    {
        var propios = dialecto switch
        {
            Dialectos.Postgres => Postgres().Concat(MasPostgres()),
            Dialectos.MySql => MySql().Concat(MasMySql()),
            _ => Sqlite().Concat(MasSqlite())
        };
        return propios.Concat(Comunes(dialecto)).Concat(MasComunes(dialecto)).GroupBy(c => c.Nombre).Select(g => g.First()).ToList();
    }

    /// <summary>Archivadores (grupos) para el panel; los que usa la misión quedan resaltados y abiertos.</summary>
    public static List<GrupoComandos> Panel(string dialecto, string textoMision)
    {
        var mayus = (textoMision ?? "").ToUpperInvariant();
        bool Relevante(ComandoRedis c)
        {
            var n = c.Nombre.ToUpperInvariant();
            if (n.Length <= 1) return false;
            if (!char.IsLetter(n[0])) return System.Text.RegularExpressions.Regex.IsMatch(mayus, System.Text.RegularExpressions.Regex.Escape(n) + "(?![A-Z_])"); // \dt, ->>, .tables (pero \c no casa con \conninfo)
            return System.Text.RegularExpressions.Regex.IsMatch(mayus, $@"(?<![A-Z_]){System.Text.RegularExpressions.Regex.Escape(n)}(?![A-Z_])")
                   && (textoMision ?? "").Contains(c.Nombre.Split(' ')[0]); // tiene que aparecer en MAYÚSCULAS en el ticket
        }
        var todos = Para(dialecto);
        return Grupos
            .Select(g => new GrupoComandos(g, ColorGrupo(g), todos.Where(c => c.Grupo == g)
                .Select(c => new FichaComando { Comando = c, Relevante = Relevante(c) }).OrderByDescending(f => f.Relevante).ToList()))
            .Where(g => g.Comandos.Count > 0)
            .ToList();
    }
}
