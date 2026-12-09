// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Collections.Generic;
using SQLQuest.Services.Redis;

namespace SQLQuest.Services.Lenguajes;

/// <summary>
/// Segunda parte del catálogo: tipos de datos, fechas, funciones de texto y de ventana, secuencias, mantenimiento,
/// PL/pgSQL, comandos de la terminal (copias de seguridad)… Todo lo que usan las misiones de PostgreSQL y MySQL y
/// no tenía ficha. Los metacomandos y comandos de terminal que aparecen aquí funcionan en la terminal del juego.
/// </summary>
public static partial class CatalogoSql
{
    // ---------------- comunes (con variantes por motor) ----------------
    private static IEnumerable<ComandoRedis> MasComunes(string d)
    {
        var pg = d == Dialectos.Postgres; var my = d == Dialectos.MySql; var lite = d == Dialectos.Sqlite;

        // Filtrar
        yield return C("NOT", "Filtrar", "NOT condición / NOT IN / NOT LIKE / NOT EXISTS", "Niega la condición.", "WHERE ciudad NOT IN ('Madrid', 'Sevilla')", "NOT IN con una subconsulta que devuelve algún NULL no devuelve nada: usa NOT EXISTS.");
        yield return C("Subconsulta", "Filtrar", "… WHERE col > (SELECT …) / col IN (SELECT …)", "Una consulta dentro de otra: su resultado se usa como valor o como lista.", "SELECT * FROM cuentas WHERE saldo > (SELECT AVG(saldo) FROM cuentas);");
        if (!lite) yield return C("ANY", "Filtrar", "col = ANY (subconsulta) / col > ALL (subconsulta)", "Compara con cada valor de la subconsulta: ANY basta con uno, ALL con todos.", "SELECT * FROM cuentas WHERE saldo > ALL (SELECT saldo FROM cuentas WHERE tipo = 'nomina');");
        if (pg) yield return C("IS DISTINCT FROM", "Filtrar", "a IS DISTINCT FROM b", "Como <> pero trata NULL como un valor normal (NULL vs 5 → distinto; NULL vs NULL → igual).", "WHERE nuevo.email IS DISTINCT FROM viejo.email");
        if (pg) yield return C("~", "Filtrar", "texto ~ 'regex' / ~* (sin mayúsculas)", "Busca con expresiones regulares.", "WHERE telefono ~ '^[0-9]{9}$'");
        if (my) yield return C("REGEXP", "Filtrar", "texto REGEXP 'patrón'", "Busca con expresiones regulares.", "WHERE telefono REGEXP '^[0-9]{9}$'");

        // Agrupar
        yield return C(pg ? "STRING_AGG" : "GROUP_CONCAT", "Agrupar y resumir",
            pg ? "STRING_AGG(col, ', ' ORDER BY col)" : my ? "GROUP_CONCAT(col ORDER BY col SEPARATOR ', ')" : "GROUP_CONCAT(col, ', ')",
            "Junta en un solo texto los valores de cada grupo.",
            pg ? "SELECT ciudad, STRING_AGG(nombre, ', ' ORDER BY nombre) FROM clientes GROUP BY ciudad;"
               : my ? "SELECT ciudad, GROUP_CONCAT(nombre ORDER BY nombre SEPARATOR ', ') FROM clientes GROUP BY ciudad;"
                    : "SELECT ciudad, GROUP_CONCAT(nombre, ', ') FROM clientes GROUP BY ciudad;");
        if (pg) yield return C("FILTER", "Agrupar y resumir", "COUNT(*) FILTER (WHERE condición)", "Resumen que solo cuenta las filas que cumplen la condición (varios recuentos en una consulta).", "SELECT COUNT(*) FILTER (WHERE saldo < 0) AS descubiertos, COUNT(*) AS total FROM cuentas;");
        if (!lite) yield return C("ROLLUP", "Agrupar y resumir", pg ? "GROUP BY ROLLUP (a, b)" : "GROUP BY a, b WITH ROLLUP", "Añade filas de subtotales y el total general.", pg ? "SELECT ciudad, SUM(saldo) FROM cuentas GROUP BY ROLLUP (ciudad);" : "SELECT ciudad, SUM(saldo) FROM cuentas GROUP BY ciudad WITH ROLLUP;");

        // Unir
        yield return C("INTERSECT", "Unir tablas", "consulta1 INTERSECT consulta2", "Solo las filas que salen en las dos consultas.", "SELECT cliente_id FROM cuentas INTERSECT SELECT cliente_id FROM prestamos;");
        yield return C("EXCEPT", "Unir tablas", "consulta1 EXCEPT consulta2", "Filas de la primera que no salen en la segunda.", "SELECT id FROM clientes EXCEPT SELECT cliente_id FROM cuentas;");
        yield return C("USING", "Unir tablas", "JOIN tabla USING (columna)", "Atajo de ON cuando la columna se llama igual en las dos tablas.", "SELECT * FROM cuentas JOIN movimientos USING (cuenta_id);");
        yield return C("SELF JOIN", "Unir tablas", "FROM tabla a JOIN tabla b ON a.jefe_id = b.id", "Unir una tabla consigo misma (con dos alias): jefes y empleados, pares…", "SELECT e.nombre, j.nombre AS jefe FROM empleados e LEFT JOIN empleados j ON e.jefe_id = j.id;");
        if (pg) yield return C("LATERAL", "Unir tablas", "FROM a CROSS JOIN LATERAL (SELECT … WHERE … = a.id …) x", "Subconsulta que puede usar columnas de la tabla anterior (p. ej. los 3 últimos movimientos de cada cuenta).", "SELECT c.id, m.* FROM cuentas c CROSS JOIN LATERAL (SELECT * FROM movimientos WHERE cuenta_id = c.id ORDER BY fecha DESC LIMIT 3) m;");

        // Funciones
        yield return C("SUBSTRING", "Funciones", pg ? "SUBSTRING(texto FROM inicio FOR largo)" : "SUBSTRING(texto, inicio, largo)", "Trozo de un texto (el primer carácter es el 1).", pg ? "SELECT SUBSTRING(iban FROM 1 FOR 4) FROM cuentas;" : "SELECT SUBSTRING(iban, 1, 4) FROM cuentas;");
        yield return C("TRIM", "Funciones", "TRIM(texto)", "Quita los espacios del principio y del final.", "UPDATE clientes SET email = TRIM(email);");
        yield return C("REPLACE", "Funciones", "REPLACE(texto, 'buscar', 'poner')", "Cambia un trozo de texto por otro.", "SELECT REPLACE(telefono, ' ', '') FROM clientes;");
        if (!lite) yield return C("LPAD", "Funciones", "LPAD(texto, largo, 'relleno')", "Rellena por la izquierda hasta el largo (RPAD por la derecha).", "SELECT LPAD(id::text, 6, '0') FROM clientes;".Replace("id::text", my ? "id" : "id::text"));
        yield return C(lite ? "INSTR" : "POSITION", "Funciones", lite ? "INSTR(texto, 'trozo')" : "POSITION('trozo' IN texto)", "Posición donde aparece un texto (0 si no está).", lite ? "SELECT INSTR(email, '@') FROM clientes;" : "SELECT POSITION('@' IN email) FROM clientes;");
        if (pg) yield return C("SPLIT_PART", "Funciones", "SPLIT_PART(texto, 'separador', n)", "El trozo n de un texto partido por el separador.", "SELECT SPLIT_PART(email, '@', 2) AS dominio FROM clientes;");
        if (my) yield return C("SUBSTRING_INDEX", "Funciones", "SUBSTRING_INDEX(texto, 'separador', n)", "Lo que hay antes del separador n (con n negativo, lo de después).", "SELECT SUBSTRING_INDEX(email, '@', -1) AS dominio FROM clientes;");
        yield return C("ABS", "Funciones", "ABS(n)", "Valor absoluto (sin signo).", "SELECT ABS(importe) FROM movimientos;");
        if (!lite) yield return C("FLOOR", "Funciones", "FLOOR(n) / CEIL(n)", "Redondea hacia abajo (CEIL hacia arriba).", "SELECT FLOOR(saldo / 100) * 100 AS tramo FROM cuentas;");
        yield return C(pg ? "TRUNC" : my ? "TRUNCATE()" : "CAST AS INTEGER", "Funciones", pg ? "TRUNC(n, decimales)" : my ? "TRUNCATE(n, decimales)" : "CAST(n AS INTEGER)", "Corta los decimales sin redondear.", pg ? "SELECT TRUNC(3.789, 1);  -- 3.7" : my ? "SELECT TRUNCATE(3.789, 1);  -- 3.7" : "SELECT CAST(3.789 AS INTEGER);  -- 3");
        yield return C("MOD", "Funciones", lite ? "a % b" : "MOD(a, b) / a % b", "Resto de la división.", "SELECT id FROM clientes WHERE id % 2 = 0;");
        yield return C("NULLIF", "Funciones", "NULLIF(a, b)", "Devuelve NULL si a = b (truco para no dividir entre cero).", "SELECT total / NULLIF(num_ventas, 0) FROM resumen;");
        if (!lite) yield return C("GREATEST", "Funciones", "GREATEST(a, b, …) / LEAST(a, b, …)", "El mayor (o el menor) de varios valores de la misma fila.", "SELECT GREATEST(saldo, 0) FROM cuentas;");
        if (lite) yield return C("max(a, b)", "Funciones", "max(a, b, …) / min(a, b, …)", "Con varios argumentos: el mayor (o menor) de la fila.", "SELECT max(saldo, 0) FROM cuentas;");
        if (my || lite) yield return C("IFNULL", "Funciones", "IFNULL(valor, por_defecto)", "Como COALESCE con dos valores.", "SELECT IFNULL(telefono, '-') FROM clientes;");
        if (my) yield return C("IF()", "Funciones", "IF(condición, si, no)", "Un «si… entonces… si no…» corto de MySQL.", "SELECT nombre, IF(saldo < 0, 'descubierto', 'ok') FROM cuentas;");
        if (my) yield return C("CONVERT", "Funciones", "CONVERT(valor, tipo) / CONVERT(texto USING utf8mb4)", "Convierte de tipo o de juego de caracteres.", "SELECT CONVERT('42', UNSIGNED);");

        // Modificar
        yield return C("INSERT … SELECT", "Modificar datos", "INSERT INTO destino (cols) SELECT cols FROM origen WHERE …;", "Inserta el resultado de una consulta (copiar o archivar filas).", "INSERT INTO movimientos_2025 SELECT * FROM movimientos WHERE fecha < '2026-01-01';");
        yield return C("UPDATE … FROM", "Modificar datos", pg ? "UPDATE t SET … FROM otra WHERE t.id = otra.t_id;" : my ? "UPDATE t JOIN otra ON … SET …;" : "UPDATE t SET col = (SELECT … FROM otra WHERE …);",
            "Actualiza usando datos de otra tabla.", pg ? "UPDATE cuentas c SET saldo = c.saldo + a.importe FROM ajustes a WHERE a.cuenta_id = c.id;"
                : my ? "UPDATE cuentas c JOIN ajustes a ON a.cuenta_id = c.id SET c.saldo = c.saldo + a.importe;"
                     : "UPDATE cuentas SET saldo = saldo + (SELECT importe FROM ajustes WHERE ajustes.cuenta_id = cuentas.id);");
        if (my) yield return C("INSERT IGNORE", "Modificar datos", "INSERT IGNORE INTO …", "Inserta y se salta en silencio las filas que chocan con una clave única.", "INSERT IGNORE INTO etiquetas (nombre) VALUES ('vip');", "Oculta errores: revisa SHOW WARNINGS.");
        if (my) yield return C("REPLACE INTO", "Modificar datos", "REPLACE INTO tabla (…) VALUES (…);", "Si la fila existe la borra y la vuelve a insertar.", "REPLACE INTO tipos_cambio (moneda, valor) VALUES ('USD', 1.08);", "Al borrar y reinsertar se disparan los ON DELETE de las claves foráneas.");
        if (lite) yield return C("INSERT OR REPLACE", "Modificar datos", "INSERT OR REPLACE / INSERT OR IGNORE INTO …", "Upsert sencillo de SQLite.", "INSERT OR IGNORE INTO etiquetas (nombre) VALUES ('vip');");
        if (lite) yield return C("ON CONFLICT", "Modificar datos", "INSERT … ON CONFLICT (col) DO UPDATE SET col = excluded.col", "Upsert: si choca con una clave única, actualiza.", "INSERT INTO saldos (id, total) VALUES (1, 50) ON CONFLICT (id) DO UPDATE SET total = excluded.total;");

        // Estructura
        yield return C("IF NOT EXISTS", "Estructura (DDL)", "CREATE TABLE IF NOT EXISTS … / DROP TABLE IF EXISTS …", "No da error si ya existe (o si no existe al borrar): scripts que se pueden repetir.", "CREATE TABLE IF NOT EXISTS auditoria (id INT PRIMARY KEY, evento TEXT);");
        yield return C("REFERENCES", "Estructura (DDL)", "col tipo REFERENCES otra(id)", "Clave foránea escrita en la propia columna.", "cliente_id INT NOT NULL REFERENCES clientes(id)");
        yield return C("ON DELETE CASCADE", "Estructura (DDL)", "… REFERENCES otra(id) ON DELETE CASCADE | RESTRICT | SET NULL", "Qué pasa con las filas hijas al borrar la madre: CASCADE las borra, RESTRICT lo impide, SET NULL las deja huérfanas.", "cuenta_id INT REFERENCES cuentas(id) ON DELETE CASCADE", "CASCADE puede borrar muchas más filas de las que crees.");
        if (!lite) yield return C("ADD CONSTRAINT", "Estructura (DDL)", "ALTER TABLE t ADD CONSTRAINT nombre CHECK (…) | UNIQUE (…) | FOREIGN KEY (…) REFERENCES …;", "Añade una regla a una tabla que ya existe (y le pone nombre para poder quitarla).", "ALTER TABLE cuentas ADD CONSTRAINT saldo_positivo CHECK (saldo >= 0);");
        if (!lite) yield return C("DROP CONSTRAINT", "Estructura (DDL)", my ? "ALTER TABLE t DROP CHECK nombre / DROP FOREIGN KEY nombre;" : "ALTER TABLE t DROP CONSTRAINT nombre;", "Quita una regla con nombre.", my ? "ALTER TABLE cuentas DROP CHECK saldo_positivo;" : "ALTER TABLE cuentas DROP CONSTRAINT saldo_positivo;");
        yield return C("ADD COLUMN", "Estructura (DDL)", "ALTER TABLE t ADD COLUMN col tipo [DEFAULT …];", "Añade una columna (las filas que ya había la reciben con el DEFAULT o NULL).", "ALTER TABLE clientes ADD COLUMN telefono VARCHAR(20);");
        yield return C("RENAME", "Estructura (DDL)", "ALTER TABLE t RENAME TO nuevo; / ALTER TABLE t RENAME COLUMN a TO b;", "Cambia el nombre de una tabla o columna.", "ALTER TABLE clientes RENAME COLUMN tlf TO telefono;");
        if (pg) yield return C("ALTER COLUMN TYPE", "Estructura (DDL)", "ALTER TABLE t ALTER COLUMN col TYPE tipo [USING expresión];", "Cambia el tipo de una columna (USING dice cómo convertir los datos).", "ALTER TABLE pagos ALTER COLUMN importe TYPE NUMERIC(12,2) USING importe::numeric;");
        if (pg) yield return C("SET NOT NULL", "Estructura (DDL)", "ALTER TABLE t ALTER COLUMN col SET NOT NULL | DROP NOT NULL | SET DEFAULT v;", "Hace obligatoria una columna (o le pone valor por defecto).", "ALTER TABLE clientes ALTER COLUMN email SET NOT NULL;");
        if (my) yield return C("MODIFY COLUMN", "Estructura (DDL)", "ALTER TABLE t MODIFY COLUMN col tipo [NOT NULL] [DEFAULT …];", "Cambia el tipo o las opciones de una columna.", "ALTER TABLE pagos MODIFY COLUMN importe DECIMAL(12,2) NOT NULL;");
        if (my) yield return C("CHANGE COLUMN", "Estructura (DDL)", "ALTER TABLE t CHANGE COLUMN viejo nuevo tipo;", "Renombra y cambia el tipo a la vez.", "ALTER TABLE clientes CHANGE COLUMN tlf telefono VARCHAR(20);");
        yield return C("GENERATED AS", "Estructura (DDL)", "col tipo GENERATED ALWAYS AS (expresión) STORED", "Columna calculada: se rellena sola a partir de otras columnas.", "total NUMERIC(10,2) GENERATED ALWAYS AS (cantidad * precio) STORED");
        yield return C("CREATE TABLE AS", "Estructura (DDL)", "CREATE TABLE nueva AS SELECT …;", "Crea una tabla con el resultado de una consulta (sin claves ni índices).", "CREATE TABLE clientes_2025 AS SELECT * FROM clientes WHERE alta < '2026-01-01';");
        yield return C("TEMPORARY TABLE", "Estructura (DDL)", "CREATE TEMPORARY TABLE t (…);", "Tabla que desaparece al cerrar la sesión (cálculos intermedios).", "CREATE TEMPORARY TABLE tmp_ids AS SELECT id FROM clientes WHERE ciudad = 'Madrid';");
        yield return C("DROP INDEX", "Índices y vistas", pg ? "DROP INDEX [IF EXISTS] nombre;" : my ? "DROP INDEX nombre ON tabla;" : "DROP INDEX [IF EXISTS] nombre;", "Borra un índice.", pg ? "DROP INDEX IF EXISTS idx_mov_fecha;" : my ? "DROP INDEX idx_mov_fecha ON movimientos;" : "DROP INDEX IF EXISTS idx_mov_fecha;");
        yield return C("DROP VIEW", "Índices y vistas", "DROP VIEW [IF EXISTS] nombre;", "Borra una vista (los datos de las tablas no se tocan).", "DROP VIEW IF EXISTS clientes_vip;");
        if (!my) yield return C("Índice parcial", "Índices y vistas", "CREATE INDEX nombre ON tabla (col) WHERE condición;", "Índice solo de las filas que cumplen la condición: más pequeño y rápido.", "CREATE INDEX idx_pendientes ON pagos (fecha) WHERE estado = 'pendiente';");
        yield return C("Índice compuesto", "Índices y vistas", "CREATE INDEX nombre ON tabla (col1, col2);", "Índice de varias columnas: sirve para filtrar por col1, o por col1 y col2 (el orden importa).", "CREATE INDEX idx_mov_cuenta_fecha ON movimientos (cuenta_id, fecha);");
        yield return C(my ? "ANALYZE TABLE" : "ANALYZE", "Índices y vistas", my ? "ANALYZE TABLE tabla;" : "ANALYZE [tabla];", "Actualiza las estadísticas que usa el motor para elegir el plan de ejecución.", my ? "ANALYZE TABLE movimientos;" : "ANALYZE movimientos;");
        if (!my) yield return C("VACUUM", "Índices y vistas", pg ? "VACUUM [FULL] [ANALYZE] [tabla];" : "VACUUM;", pg ? "Recupera el espacio de las filas borradas o actualizadas (FULL reescribe la tabla y la bloquea)." : "Compacta el archivo de la base.", pg ? "VACUUM ANALYZE movimientos;" : "VACUUM;", pg ? "VACUUM no puede ir dentro de una transacción (BEGIN)." : "");
        if (my) yield return C("OPTIMIZE TABLE", "Índices y vistas", "OPTIMIZE TABLE tabla;", "Reorganiza la tabla y recupera espacio tras muchos borrados.", "OPTIMIZE TABLE movimientos;");

        // Transacciones
        yield return C("RELEASE SAVEPOINT", "Transacciones", "RELEASE SAVEPOINT nombre;", "Olvida un savepoint (los cambios siguen en la transacción).", "RELEASE SAVEPOINT antes_del_cargo;");
        if (!lite) yield return C("SKIP LOCKED", "Transacciones", "SELECT … FOR UPDATE SKIP LOCKED", "Se salta las filas que otro tiene bloqueadas (colas de trabajo con varios procesos).", "SELECT id FROM tareas WHERE estado = 'pendiente' ORDER BY id LIMIT 1 FOR UPDATE SKIP LOCKED;");
        if (!lite) yield return C("NOWAIT", "Transacciones", "SELECT … FOR UPDATE NOWAIT", "Si la fila está bloqueada, falla al momento en vez de esperar.", "SELECT * FROM cuentas WHERE id = 7 FOR UPDATE NOWAIT;");
        if (!lite) yield return C("FOR SHARE", "Transacciones", "SELECT … FOR SHARE", "Bloqueo de lectura: otros pueden leer pero no cambiar la fila hasta tu COMMIT.", "SELECT * FROM cuentas WHERE id = 7 FOR SHARE;");
        if (pg) yield return C("LOCK TABLE", "Transacciones", "LOCK TABLE tabla IN modo MODE;", "Bloquea una tabla entera hasta el final de la transacción.", "LOCK TABLE cuentas IN SHARE ROW EXCLUSIVE MODE;", "Bloquea a todos los demás: úsalo poco y en transacciones cortas.");
        if (my) yield return C("LOCK TABLES", "Transacciones", "LOCK TABLES t READ | WRITE; … UNLOCK TABLES;", "Bloquea tablas enteras para tu sesión.", "LOCK TABLES cuentas WRITE;\nUPDATE cuentas SET saldo = saldo * 1.01;\nUNLOCK TABLES;");
        if (lite) yield return C("BEGIN IMMEDIATE", "Transacciones", "BEGIN IMMEDIATE;", "Empieza la transacción reservando ya la escritura (evita «database is locked» a mitad).", "BEGIN IMMEDIATE;");

        // Avanzado (funciones de ventana)
        yield return C("RANK", "Avanzado", "RANK() OVER (ORDER BY …) / DENSE_RANK() OVER (…)", "Puesto en un ranking. Con empates, RANK salta números (1,1,3) y DENSE_RANK no (1,1,2).", "SELECT nombre, DENSE_RANK() OVER (ORDER BY saldo DESC) AS puesto FROM cuentas;");
        yield return C("DENSE_RANK", "Avanzado", "DENSE_RANK() OVER (PARTITION BY … ORDER BY …)", "Ranking sin huecos tras los empates.", "SELECT * FROM (SELECT *, DENSE_RANK() OVER (PARTITION BY sucursal ORDER BY saldo DESC) AS p FROM cuentas) x WHERE p <= 3;");
        yield return C("NTILE", "Avanzado", "NTILE(n) OVER (ORDER BY …)", "Reparte las filas en n grupos iguales (cuartiles, deciles…).", "SELECT nombre, NTILE(4) OVER (ORDER BY saldo) AS cuartil FROM cuentas;");
        yield return C("LAG", "Avanzado", "LAG(col [, n, por_defecto]) OVER (ORDER BY …) / LEAD(…)", "Valor de la fila anterior (LEAD: de la siguiente). Ideal para comparar con el mes pasado.", "SELECT mes, total, total - LAG(total) OVER (ORDER BY mes) AS diferencia FROM ventas_mes;");
        yield return C("LEAD", "Avanzado", "LEAD(col [, n]) OVER (ORDER BY …)", "Valor de la fila siguiente.", "SELECT fecha, LEAD(fecha) OVER (PARTITION BY cliente_id ORDER BY fecha) AS siguiente FROM pedidos;");
        yield return C("FIRST_VALUE", "Avanzado", "FIRST_VALUE(col) OVER (PARTITION BY … ORDER BY …)", "El primer valor de cada grupo (LAST_VALUE el último, cuidando el marco).", "SELECT *, FIRST_VALUE(fecha) OVER (PARTITION BY cliente_id ORDER BY fecha) AS primera_compra FROM pedidos;");
        yield return C("ROWS BETWEEN", "Avanzado", "OVER (ORDER BY … ROWS BETWEEN n PRECEDING AND CURRENT ROW)", "Marco de la ventana: qué filas entran en el cálculo (medias móviles, acumulados).", "SELECT fecha, AVG(importe) OVER (ORDER BY fecha ROWS BETWEEN 6 PRECEDING AND CURRENT ROW) AS media_7 FROM ventas;");
        if (!lite) yield return C("SET SESSION", "Avanzado", pg ? "SET [SESSION | LOCAL] parámetro = valor;" : "SET SESSION variable = valor;", "Cambia un ajuste solo para tu conexión (LOCAL: solo hasta el COMMIT).", pg ? "SET LOCAL statement_timeout = '5s';" : "SET SESSION sql_mode = 'STRICT_ALL_TABLES';");
        if (!lite) yield return C("PREPARE", "Avanzado", pg ? "PREPARE nombre (tipos) AS consulta; EXECUTE nombre(valores); DEALLOCATE nombre;" : "PREPARE nombre FROM 'consulta con ?'; EXECUTE nombre USING @v; DEALLOCATE PREPARE nombre;",
            "Sentencia preparada: se escribe una vez con huecos y se ejecuta con valores. Es lo que hacen las apps para evitar la inyección SQL.",
            pg ? "PREPARE por_ciudad (text) AS SELECT * FROM clientes WHERE ciudad = $1;\nEXECUTE por_ciudad('Madrid');" : "SET @c = 'Madrid';\nPREPARE por_ciudad FROM 'SELECT * FROM clientes WHERE ciudad = ?';\nEXECUTE por_ciudad USING @c;");
    }

    // ---------------- PostgreSQL ----------------
    private static IEnumerable<ComandoRedis> MasPostgres()
    {
        yield return C("\\ds", "Explorar la base", "\\ds", "Lista las secuencias (contadores de los SERIAL / IDENTITY).", "\\ds");
        yield return C("\\dT", "Explorar la base", "\\dT", "Lista los tipos propios (ENUM, DOMAIN…) con sus valores.", "\\dT");
        yield return C("\\dx", "Explorar la base", "\\dx", "Lista las extensiones instaladas (dblink, pgcrypto…).", "\\dx");
        yield return C("\\conninfo", "Explorar la base", "\\conninfo", "A qué base y con qué usuario estás conectado.", "\\conninfo");
        yield return C("\\?", "Explorar la base", "\\?", "Ayuda de los metacomandos de psql.", "\\?");
        yield return C("information_schema", "Explorar la base", "SELECT … FROM information_schema.columns | tables | table_constraints …", "Catálogo estándar con la descripción de tablas, columnas, claves y permisos.", "SELECT column_name, data_type FROM information_schema.columns WHERE table_name = 'clientes';");
        yield return C("current_user", "Usuarios y permisos", "SELECT current_user, session_user;", "Con qué rol estás trabajando ahora.", "SELECT current_user;");
        yield return C("SET ROLE", "Usuarios y permisos", "SET ROLE nombre; … RESET ROLE;", "Actúa con los permisos de otro rol (para probarlos).", "SET ROLE analista;\nSELECT * FROM cuentas;\nRESET ROLE;");
        yield return C("CREATE POLICY", "Usuarios y permisos", "CREATE POLICY nombre ON tabla [FOR SELECT|ALL] TO rol USING (condición) [WITH CHECK (condición)];", "Regla de seguridad por filas: USING filtra lo que se ve, WITH CHECK lo que se puede escribir.", "CREATE POLICY solo_su_sucursal ON cuentas USING (sucursal = current_setting('app.sucursal'));");
        yield return C("ALTER DEFAULT PRIVILEGES", "Usuarios y permisos", "ALTER DEFAULT PRIVILEGES IN SCHEMA e GRANT SELECT ON TABLES TO rol;", "Permisos que recibirán automáticamente las tablas que se creen después.", "ALTER DEFAULT PRIVILEGES IN SCHEMA informes GRANT SELECT ON TABLES TO analista;");
        yield return C("GRANT USAGE", "Usuarios y permisos", "GRANT USAGE ON SCHEMA esquema TO rol;", "Deja entrar en el esquema (sin esto, el GRANT SELECT de sus tablas no sirve).", "GRANT USAGE ON SCHEMA informes TO analista;");
        yield return C("DROP ROLE", "Usuarios y permisos", "DROP ROLE [IF EXISTS] nombre;", "Borra un rol (antes hay que quitarle sus objetos y permisos).", "DROP ROLE IF EXISTS becario;");

        // Tipos
        yield return C("INTEGER", "Tipos de datos", "SMALLINT · INTEGER (INT) · BIGINT", "Números enteros de 2, 4 y 8 bytes (BIGINT para ids y contadores muy grandes).", "id BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY");
        yield return C("NUMERIC", "Tipos de datos", "NUMERIC(precisión, escala)", "Número decimal exacto: el que se usa para dinero.", "saldo NUMERIC(12,2) NOT NULL DEFAULT 0", "Para importes nunca uses REAL/DOUBLE: redondean (0.1 + 0.2 ≠ 0.3).");
        yield return C("REAL", "Tipos de datos", "REAL · DOUBLE PRECISION", "Números con decimales aproximados (medidas, ciencia).", "temperatura REAL");
        yield return C("TEXT", "Tipos de datos", "TEXT · VARCHAR(n) · CHAR(n)", "Texto. En PostgreSQL TEXT y VARCHAR rinden igual; VARCHAR(n) añade un máximo.", "nombre TEXT NOT NULL, codigo CHAR(4)");
        yield return C("BOOLEAN", "Tipos de datos", "BOOLEAN", "Verdadero / falso (TRUE, FALSE o NULL).", "activo BOOLEAN NOT NULL DEFAULT TRUE");
        yield return C("DATE", "Tipos de datos", "DATE · TIME · TIMESTAMP", "Fecha, hora, o las dos.", "nacimiento DATE");
        yield return C("TIMESTAMPTZ", "Tipos de datos", "TIMESTAMPTZ (timestamp with time zone)", "Instante exacto con zona horaria: el recomendado para registrar cuándo pasó algo.", "creado TIMESTAMPTZ NOT NULL DEFAULT now()");
        yield return C("UUID", "Tipos de datos", "UUID · gen_random_uuid()", "Identificador único de 128 bits, difícil de adivinar.", "id UUID PRIMARY KEY DEFAULT gen_random_uuid()");
        yield return C("BYTEA", "Tipos de datos", "BYTEA", "Datos binarios (archivos pequeños, hashes).", "huella BYTEA");
        yield return C("ARRAY", "Tipos de datos", "tipo[] · ARRAY[…] · ANY(col)", "Columna con una lista de valores.", "SELECT * FROM clientes WHERE 'vip' = ANY(etiquetas);");
        yield return C("ENUM", "Tipos de datos", "CREATE TYPE nombre AS ENUM ('a', 'b', …);", "Tipo con una lista cerrada de valores permitidos.", "CREATE TYPE estado_pago AS ENUM ('pendiente', 'pagado', 'devuelto');\nALTER TABLE pagos ADD COLUMN estado estado_pago NOT NULL DEFAULT 'pendiente';");
        yield return C("DOMAIN", "Tipos de datos", "CREATE DOMAIN nombre AS tipo CHECK (…);", "Un tipo con su regla incluida, reutilizable en muchas tablas.", "CREATE DOMAIN importe AS NUMERIC(12,2) CHECK (VALUE >= 0);");
        yield return C("IDENTITY", "Tipos de datos", "id INT GENERATED ALWAYS AS IDENTITY", "Columna autonumérica estándar (la forma moderna de SERIAL).", "id BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY");

        // Secuencias y fechas
        yield return C("CREATE SEQUENCE", "Estructura (DDL)", "CREATE SEQUENCE nombre [START n] [INCREMENT n];", "Contador independiente para generar números (facturas, tickets…).", "CREATE SEQUENCE num_factura START 1000;");
        yield return C("nextval", "Estructura (DDL)", "nextval('secuencia') · currval(…) · setval('secuencia', n)", "Pide el siguiente número de una secuencia (setval la reajusta, p. ej. tras importar datos).", "SELECT setval('clientes_id_seq', (SELECT MAX(id) FROM clientes));");
        yield return C("CREATE EXTENSION", "Estructura (DDL)", "CREATE EXTENSION IF NOT EXISTS nombre;", "Activa una extensión (dblink, pgcrypto, pg_trgm…).", "CREATE EXTENSION IF NOT EXISTS dblink;");
        yield return C("COMMENT ON", "Estructura (DDL)", "COMMENT ON TABLE | COLUMN … IS 'texto';", "Documenta tablas y columnas dentro de la propia base.", "COMMENT ON COLUMN cuentas.saldo IS 'Saldo en euros, con 2 decimales';");
        yield return C("CREATE OR REPLACE", "Estructura (DDL)", "CREATE OR REPLACE VIEW | FUNCTION …", "Crea o sustituye si ya existe (sin tener que borrar antes).", "CREATE OR REPLACE VIEW clientes_vip AS SELECT * FROM clientes WHERE vip;");
        yield return C("PARTITION BY RANGE", "Estructura (DDL)", "CREATE TABLE t (…) PARTITION BY RANGE (col); CREATE TABLE t_2026 PARTITION OF t FOR VALUES FROM (…) TO (…);", "Parte una tabla enorme en trozos (por ejemplo, por año): las consultas solo leen los trozos necesarios.", "CREATE TABLE movimientos_2026 PARTITION OF movimientos FOR VALUES FROM ('2026-01-01') TO ('2027-01-01');");

        yield return C("CURRENT_DATE", "Fechas y horas", "CURRENT_DATE · CURRENT_TIMESTAMP · now()", "La fecha de hoy y el instante actual.", "SELECT * FROM pagos WHERE vencimiento < CURRENT_DATE;");
        yield return C("INTERVAL", "Fechas y horas", "fecha + INTERVAL '3 days' / '1 month' / '2 hours'", "Suma o resta tiempo a una fecha.", "SELECT * FROM sesiones WHERE inicio < now() - INTERVAL '30 minutes';");
        yield return C("EXTRACT", "Fechas y horas", "EXTRACT(YEAR | MONTH | DAY | DOW | HOUR FROM fecha)", "Saca una parte de la fecha.", "SELECT EXTRACT(YEAR FROM fecha) AS anio, SUM(importe) FROM ventas GROUP BY 1;");
        yield return C("DATE_TRUNC", "Fechas y horas", "DATE_TRUNC('month' | 'week' | 'day', fecha)", "Recorta la fecha al principio del mes, semana… (agrupar por meses).", "SELECT DATE_TRUNC('month', fecha) AS mes, SUM(importe) FROM ventas GROUP BY 1 ORDER BY 1;");
        yield return C("AGE", "Fechas y horas", "AGE(fecha_fin, fecha_inicio) / AGE(fecha)", "Tiempo transcurrido como intervalo (años, meses, días).", "SELECT nombre, AGE(nacimiento) FROM clientes;");
        yield return C("TO_CHAR", "Fechas y horas", "TO_CHAR(fecha, 'DD/MM/YYYY HH24:MI')", "Da formato de texto a una fecha (o a un número).", "SELECT TO_CHAR(fecha, 'YYYY-MM') FROM ventas;");
        yield return C("TO_DATE", "Fechas y horas", "TO_DATE('31/12/2026', 'DD/MM/YYYY')", "Convierte un texto en fecha según un formato.", "SELECT TO_DATE('07/12/2026', 'DD/MM/YYYY');");
        yield return C("generate_series", "Fechas y horas", "generate_series(inicio, fin, paso)", "Genera una serie de números o fechas (rellenar los días sin ventas).", "SELECT d::date FROM generate_series('2026-12-01'::date, '2026-12-31', INTERVAL '1 day') d;");

        // Funciones / programar
        yield return C("::", "Funciones", "valor::tipo", "Conversión de tipo corta de PostgreSQL (igual que CAST).", "SELECT '2026-12-07'::date, '42'::int;");
        yield return C("RETURNS TABLE", "Programar en la base", "CREATE FUNCTION f(…) RETURNS TABLE (col tipo, …) …", "Función que devuelve filas: se usa en el FROM como una tabla.", "SELECT * FROM movimientos_de(42);");
        yield return C("DECLARE", "Programar en la base", "DECLARE variable tipo [:= valor]; BEGIN … END", "Variables de un bloque PL/pgSQL.", "DECLARE total NUMERIC := 0;");
        yield return C("IF THEN", "Programar en la base", "IF cond THEN … ELSIF cond THEN … ELSE … END IF;", "Condición dentro de una función o bloque DO.", "IF NEW.importe > 10000 THEN\n  RAISE EXCEPTION 'Importe demasiado alto';\nEND IF;");
        yield return C("RAISE", "Programar en la base", "RAISE NOTICE 'texto %', valor; / RAISE EXCEPTION '…';", "NOTICE muestra un mensaje; EXCEPTION aborta la operación (y la transacción) con un error.", "RAISE EXCEPTION 'Saldo insuficiente en la cuenta %', NEW.cuenta_id;");
        yield return C("EXCEPTION WHEN", "Programar en la base", "BEGIN … EXCEPTION WHEN unique_violation THEN … END;", "Captura un error dentro del bloque y decide qué hacer.", "EXCEPTION WHEN unique_violation THEN\n  RAISE NOTICE 'Ya existía';");
        yield return C("NEW y OLD", "Programar en la base", "NEW.col / OLD.col  (en triggers)", "La fila tal como queda (NEW) y como estaba (OLD). Un trigger BEFORE devuelve NEW (o NULL para cancelar).", "IF NEW.saldo < 0 THEN RAISE EXCEPTION 'Sin saldo'; END IF;\nRETURN NEW;");
        yield return C("PERFORM", "Programar en la base", "PERFORM consulta;", "Ejecuta una consulta y descarta el resultado (en PL/pgSQL no se puede hacer SELECT sin INTO).", "PERFORM pg_notify('pagos', NEW.id::text);");
        yield return C("FOR LOOP", "Programar en la base", "FOR fila IN SELECT … LOOP … END LOOP;", "Recorre filas una a una dentro de una función.", "FOR c IN SELECT * FROM cuentas LOOP\n  RAISE NOTICE '%', c.id;\nEND LOOP;");
        yield return C("LISTEN", "Avanzado", "LISTEN canal; / NOTIFY canal, 'mensaje'; / pg_notify(canal, texto)", "Avisos entre conexiones: quien hace LISTEN recibe los NOTIFY (colas y tiempo real).", "NOTIFY pagos, 'nuevo pago 42';");
        yield return C("MERGE", "Avanzado", "MERGE INTO destino USING origen ON … WHEN MATCHED THEN UPDATE … WHEN NOT MATCHED THEN INSERT …;", "Sincroniza una tabla con otra en una sola sentencia (actualiza las que existen e inserta las nuevas).", "MERGE INTO saldos s USING ajustes a ON s.id = a.id\nWHEN MATCHED THEN UPDATE SET total = s.total + a.importe\nWHEN NOT MATCHED THEN INSERT (id, total) VALUES (a.id, a.importe);");
        yield return C("COPY", "Avanzado", "COPY tabla TO STDOUT WITH (FORMAT csv, HEADER); / COPY tabla FROM STDIN …", "Exporta o importa muchas filas de golpe en CSV (lo más rápido para cargas masivas).", "COPY (SELECT * FROM clientes) TO STDOUT WITH (FORMAT csv, HEADER);");
        yield return C("dblink", "Avanzado", "SELECT * FROM dblink('conexión', 'consulta') AS t(col tipo, …);", "Consulta otra base de datos desde esta (extensión dblink).", "SELECT * FROM dblink('dbname=otra user=sqlquest password=…', 'SELECT id, nombre FROM clientes') AS t(id int, nombre text);");
        yield return C("UNNEST", "JSON", "UNNEST(array)", "Convierte una lista (array) en filas.", "SELECT id, UNNEST(etiquetas) AS etiqueta FROM clientes;");
        yield return C("jsonb_build_object", "JSON", "jsonb_build_object('clave', valor, …)", "Construye un objeto JSON.", "SELECT jsonb_build_object('id', id, 'nombre', nombre) FROM clientes;");
        yield return C("jsonb_agg", "JSON", "jsonb_agg(expresión) / json_agg(…)", "Junta las filas de un grupo en un array JSON.", "SELECT cliente_id, jsonb_agg(jsonb_build_object('id', id, 'saldo', saldo)) FROM cuentas GROUP BY cliente_id;");
        yield return C("jsonb_set", "JSON", "jsonb_set(json, '{ruta}', 'valor'::jsonb)", "Cambia un valor dentro del JSON.", "UPDATE clientes SET extra = jsonb_set(extra, '{vip}', 'true');");
        yield return C("?", "JSON", "json ? 'clave'", "¿El JSON tiene esa clave?", "SELECT * FROM clientes WHERE extra ? 'telefono';");
        yield return C("GIN", "Índices y vistas", "CREATE INDEX … ON tabla USING GIN (col_jsonb | col_array | to_tsvector(…));", "Índice para buscar dentro de JSONB, arrays o texto completo.", "CREATE INDEX idx_extra ON clientes USING GIN (extra);");
        yield return C("INCLUDE", "Índices y vistas", "CREATE INDEX … ON tabla (col) INCLUDE (otras_cols);", "Índice «cubriente»: guarda columnas extra para responder sin leer la tabla (Index Only Scan).", "CREATE INDEX idx_mov_cuenta ON movimientos (cuenta_id) INCLUDE (importe, fecha);");
        yield return C("CONCURRENTLY", "Índices y vistas", "CREATE INDEX CONCURRENTLY … / REFRESH MATERIALIZED VIEW CONCURRENTLY …", "Lo hace sin bloquear las escrituras de los demás (más lento).", "CREATE INDEX CONCURRENTLY idx_mov_fecha ON movimientos (fecha);", "No puede ir dentro de BEGIN … COMMIT.");
        yield return C("REFRESH MATERIALIZED VIEW", "Índices y vistas", "REFRESH MATERIALIZED VIEW [CONCURRENTLY] nombre;", "Recalcula los datos guardados de una vista materializada.", "REFRESH MATERIALIZED VIEW resumen_diario;", "CONCURRENTLY necesita un índice UNIQUE en la vista.");
        yield return C("EXPLAIN ANALYZE", "Índices y vistas", "EXPLAIN (ANALYZE, BUFFERS) consulta;", "Ejecuta la consulta y muestra el plan con los tiempos reales: Seq Scan = lee toda la tabla, Index Scan = usa un índice.", "EXPLAIN ANALYZE SELECT * FROM movimientos WHERE cuenta_id = 7;", "ANALYZE ejecuta de verdad: con UPDATE/DELETE, hazlo dentro de BEGIN … ROLLBACK.");

        // avanzado de PostgreSQL que usan las últimas misiones
        yield return C("ATTACH PARTITION", "Estructura (DDL)", "ALTER TABLE t ATTACH PARTITION t_2027 FOR VALUES FROM (…) TO (…); / DETACH PARTITION …", "Engancha una tabla como partición nueva (o la suelta para archivarla) sin copiar datos.", "ALTER TABLE movimientos DETACH PARTITION movimientos_2024;");
        yield return C("DEFERRABLE", "Estructura (DDL)", "… REFERENCES … DEFERRABLE INITIALLY DEFERRED", "La clave foránea se comprueba en el COMMIT y no en cada sentencia (para insertar filas que se apuntan entre sí).", "ALTER TABLE empleados ADD CONSTRAINT fk_jefe FOREIGN KEY (jefe_id) REFERENCES empleados(id) DEFERRABLE INITIALLY DEFERRED;");
        yield return C("NOT VALID", "Estructura (DDL)", "ALTER TABLE t ADD CONSTRAINT … NOT VALID; ALTER TABLE t VALIDATE CONSTRAINT …;", "Añade la regla sin revisar las filas viejas (rápido, sin bloquear) y las valida después.", "ALTER TABLE pagos ADD CONSTRAINT importe_pos CHECK (importe > 0) NOT VALID;\nALTER TABLE pagos VALIDATE CONSTRAINT importe_pos;");
        yield return C("FORCE ROW LEVEL SECURITY", "Usuarios y permisos", "ALTER TABLE t FORCE ROW LEVEL SECURITY;", "Aplica las políticas de filas también al dueño de la tabla.", "ALTER TABLE cuentas FORCE ROW LEVEL SECURITY;");
        yield return C("NOLOGIN", "Usuarios y permisos", "CREATE ROLE grupo NOLOGIN; GRANT grupo TO usuario;", "Rol que no puede entrar: sirve de grupo de permisos.", "CREATE ROLE lectura NOLOGIN;\nGRANT lectura TO analista;");
        yield return C("REASSIGN OWNED", "Usuarios y permisos", "REASSIGN OWNED BY viejo TO nuevo; DROP OWNED BY viejo;", "Pasa los objetos de un rol a otro (paso previo a borrarlo).", "REASSIGN OWNED BY becario TO sqlquest;\nDROP OWNED BY becario;\nDROP ROLE becario;");
        yield return C("SECURITY DEFINER", "Programar en la base", "CREATE FUNCTION … SECURITY DEFINER SET search_path = …", "La función se ejecuta con los permisos de su dueño, no de quien la llama (fija siempre el search_path).", "CREATE FUNCTION transferir(…) RETURNS void LANGUAGE plpgsql SECURITY DEFINER SET search_path = banco AS $$ … $$;", "Una función SECURITY DEFINER mal hecha regala permisos: revisa bien lo que deja hacer.");
        yield return C("IMMUTABLE", "Programar en la base", "CREATE FUNCTION … IMMUTABLE | STABLE | VOLATILE", "Promesa al planificador: IMMUTABLE siempre da lo mismo con los mismos datos (se puede usar en índices), STABLE no cambia dentro de una consulta.", "CREATE FUNCTION iva(x NUMERIC) RETURNS NUMERIC LANGUAGE sql IMMUTABLE AS $$ SELECT x * 1.21 $$;");
        yield return C("GET DIAGNOSTICS", "Programar en la base", "GET DIAGNOSTICS n = ROW_COUNT;", "Cuántas filas tocó la última sentencia dentro de PL/pgSQL.", "UPDATE cuentas SET bloqueada = true WHERE saldo < 0;\nGET DIAGNOSTICS n = ROW_COUNT;\nRAISE NOTICE '% cuentas bloqueadas', n;");
        yield return C("FOUND", "Programar en la base", "IF NOT FOUND THEN … END IF;", "Verdadero si la última consulta de PL/pgSQL encontró o cambió alguna fila.", "SELECT * INTO c FROM cuentas WHERE id = p_id;\nIF NOT FOUND THEN RAISE EXCEPTION 'No existe la cuenta %', p_id; END IF;");
        yield return C("%ROWTYPE", "Programar en la base", "variable tabla%ROWTYPE; / variable tabla.col%TYPE;", "Variable con la forma de una fila de la tabla (o del tipo de una columna).", "DECLARE c cuentas%ROWTYPE;");
        yield return C("TG_OP", "Programar en la base", "TG_OP · TG_TABLE_NAME · TG_WHEN", "Dentro de un trigger: qué operación lo disparó ('INSERT', 'UPDATE', 'DELETE') y sobre qué tabla.", "INSERT INTO auditoria (tabla, operacion, datos) VALUES (TG_TABLE_NAME, TG_OP, to_jsonb(NEW));");
        yield return C("EXIT WHEN", "Programar en la base", "LOOP … EXIT WHEN condición; END LOOP;", "Sale de un bucle cuando se cumple la condición.", "LOOP\n  i := i + 1;\n  EXIT WHEN i > 10;\nEND LOOP;");
        yield return C("to_tsvector", "Avanzado", "to_tsvector('spanish', texto) @@ plainto_tsquery('spanish', 'palabras')", "Búsqueda de texto completo: encuentra palabras aunque cambien de forma (plural, género…). Con índice GIN vuela.", "SELECT * FROM incidencias WHERE to_tsvector('spanish', descripcion) @@ plainto_tsquery('spanish', 'tarjeta bloqueada');");
        yield return C("WINDOW", "Avanzado", "… OVER w … WINDOW w AS (PARTITION BY … ORDER BY …)", "Pone nombre a una ventana para reutilizarla en varias funciones.", "SELECT SUM(x) OVER w, AVG(x) OVER w FROM t WINDOW w AS (PARTITION BY grupo ORDER BY fecha);");
        yield return C("EPOCH", "Fechas y horas", "EXTRACT(EPOCH FROM intervalo_o_fecha)", "Segundos (desde 1970, o que dura un intervalo).", "SELECT EXTRACT(EPOCH FROM fin - inicio) / 60 AS minutos FROM sesiones;");

        foreach (var c in Terminal(Dialectos.Postgres)) yield return c;
    }

    // ---------------- MySQL ----------------
    private static IEnumerable<ComandoRedis> MasMySql()
    {
        yield return C("SHOW COLUMNS", "Explorar la base", "SHOW [FULL] COLUMNS FROM tabla;", "Columnas de una tabla (FULL añade comentarios y collation).", "SHOW FULL COLUMNS FROM clientes;");
        yield return C("SHOW TABLE STATUS", "Explorar la base", "SHOW TABLE STATUS [LIKE 'tabla'];", "Motor, número aproximado de filas y tamaño de cada tabla.", "SHOW TABLE STATUS LIKE 'movimientos';");
        yield return C("SHOW TRIGGERS", "Explorar la base", "SHOW TRIGGERS;", "Disparadores de la base.", "SHOW TRIGGERS;");
        yield return C("SHOW PROCEDURE STATUS", "Explorar la base", "SHOW PROCEDURE STATUS WHERE Db = DATABASE();", "Procedimientos almacenados (FUNCTION STATUS para funciones).", "SHOW PROCEDURE STATUS WHERE Db = DATABASE();");
        yield return C("SHOW WARNINGS", "Explorar la base", "SHOW WARNINGS;", "Avisos de la última sentencia (datos recortados, conversiones…).", "SHOW WARNINGS;");
        yield return C("SHOW STATUS", "Explorar la base", "SHOW [GLOBAL] STATUS LIKE 'patrón';", "Contadores del servidor (conexiones, consultas lentas, bloqueos…).", "SHOW STATUS LIKE 'Threads_connected';");
        yield return C("SHOW ENGINE INNODB STATUS", "Explorar la base", "SHOW ENGINE INNODB STATUS;", "Informe interno de InnoDB: el último interbloqueo (deadlock) sale aquí.", "SHOW ENGINE INNODB STATUS;");
        yield return C("\\G", "Explorar la base", "consulta \\G", "Termina la consulta (en vez de ;) y muestra cada fila en vertical, una columna por línea.", "SELECT * FROM clientes WHERE id = 1 \\G");
        yield return C("information_schema", "Explorar la base", "SELECT … FROM information_schema.COLUMNS | TABLES | KEY_COLUMN_USAGE …", "Catálogo con la descripción de tablas, columnas y claves.", "SELECT COLUMN_NAME, DATA_TYPE FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'clientes';");
        yield return C("ALTER USER", "Usuarios y permisos", "ALTER USER 'u'@'host' IDENTIFIED BY 'nueva';", "Cambia la contraseña u opciones de un usuario.", "ALTER USER 'analista'@'localhost' IDENTIFIED BY 'Otra-Clave-1';");
        yield return C("DROP USER", "Usuarios y permisos", "DROP USER [IF EXISTS] 'u'@'host';", "Borra un usuario.", "DROP USER IF EXISTS 'becario'@'localhost';");
        yield return C("CURRENT_USER()", "Usuarios y permisos", "SELECT CURRENT_USER(), USER();", "Con qué usuario estás conectado.", "SELECT CURRENT_USER();");
        yield return C("FLUSH PRIVILEGES", "Usuarios y permisos", "FLUSH PRIVILEGES;", "Recarga la tabla de permisos (solo hace falta si se tocan a mano las tablas de mysql.*; con GRANT no).", "FLUSH PRIVILEGES;");

        // Tipos
        yield return C("INT", "Tipos de datos", "TINYINT · SMALLINT · INT · BIGINT [UNSIGNED]", "Enteros (UNSIGNED: sin negativos, el doble de rango positivo).", "id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY");
        yield return C("DECIMAL", "Tipos de datos", "DECIMAL(precisión, escala)", "Número decimal exacto: el que se usa para dinero.", "saldo DECIMAL(12,2) NOT NULL DEFAULT 0", "Para importes nunca uses FLOAT/DOUBLE: redondean.");
        yield return C("FLOAT", "Tipos de datos", "FLOAT · DOUBLE", "Decimales aproximados (medidas).", "temperatura DOUBLE");
        yield return C("VARCHAR", "Tipos de datos", "VARCHAR(n) · CHAR(n) · TEXT", "Texto: VARCHAR con un máximo de n caracteres, CHAR de largo fijo, TEXT para textos largos.", "nombre VARCHAR(100) NOT NULL");
        yield return C("BOOLEAN", "Tipos de datos", "BOOLEAN (= TINYINT(1))", "Verdadero/falso; MySQL lo guarda como 1/0.", "activo BOOLEAN NOT NULL DEFAULT TRUE");
        yield return C("DATETIME", "Tipos de datos", "DATE · TIME · DATETIME · TIMESTAMP", "Fecha y hora. TIMESTAMP se guarda en UTC y se convierte a la zona de la sesión; DATETIME se guarda tal cual.", "creado DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP");
        yield return C("ENUM", "Tipos de datos", "ENUM('a', 'b', …)", "Columna con una lista cerrada de valores.", "estado ENUM('pendiente', 'pagado', 'devuelto') NOT NULL DEFAULT 'pendiente'");
        yield return C("JSON", "Tipos de datos", "JSON", "Columna JSON validada.", "ALTER TABLE clientes ADD COLUMN extra JSON;");
        yield return C("BLOB", "Tipos de datos", "BLOB · VARBINARY(n)", "Datos binarios.", "huella VARBINARY(32)");
        yield return C("ENGINE", "Estructura (DDL)", "CREATE TABLE … ENGINE=InnoDB;", "Motor de almacenamiento. InnoDB es el que tiene transacciones y claves foráneas.", "CREATE TABLE t (id INT PRIMARY KEY) ENGINE=InnoDB;");
        yield return C("CHARSET", "Estructura (DDL)", "… DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci", "Juego de caracteres (utf8mb4 = Unicode completo, emojis incluidos) y regla de comparación (ai_ci: sin acentos ni mayúsculas).", "CREATE TABLE notas (texto TEXT) DEFAULT CHARSET=utf8mb4;");
        yield return C("COLLATE", "Estructura (DDL)", "col … COLLATE utf8mb4_bin / … WHERE a = b COLLATE …", "Cómo se comparan y ordenan los textos (con o sin acentos, mayúsculas…).", "SELECT * FROM clientes WHERE nombre = 'jose' COLLATE utf8mb4_0900_ai_ci;");
        yield return C("COMMENT", "Estructura (DDL)", "col tipo COMMENT 'texto' / … ) COMMENT = 'texto';", "Documenta columnas y tablas.", "saldo DECIMAL(12,2) COMMENT 'Euros, 2 decimales'");

        yield return C("CURRENT_DATE", "Fechas y horas", "CURDATE() · NOW() · CURRENT_TIMESTAMP", "Fecha de hoy y momento actual.", "SELECT * FROM pagos WHERE vencimiento < CURDATE();");
        yield return C("INTERVAL", "Fechas y horas", "fecha + INTERVAL 3 DAY / - INTERVAL 1 MONTH", "Suma o resta tiempo.", "SELECT * FROM sesiones WHERE inicio < NOW() - INTERVAL 30 MINUTE;");
        yield return C("DATE_ADD", "Fechas y horas", "DATE_ADD(fecha, INTERVAL n unidad) / DATE_SUB(…)", "Suma (o resta) tiempo a una fecha.", "SELECT DATE_ADD(alta, INTERVAL 1 YEAR) AS renovacion FROM contratos;");
        yield return C("DATEDIFF", "Fechas y horas", "DATEDIFF(fecha_fin, fecha_inicio)", "Días entre dos fechas.", "SELECT DATEDIFF(CURDATE(), vencimiento) AS dias_retraso FROM pagos;");
        yield return C("TIMESTAMPDIFF", "Fechas y horas", "TIMESTAMPDIFF(unidad, inicio, fin)", "Diferencia en la unidad que digas (MINUTE, HOUR, MONTH, YEAR…).", "SELECT TIMESTAMPDIFF(YEAR, nacimiento, CURDATE()) AS edad FROM clientes;");
        yield return C("DATE_FORMAT", "Fechas y horas", "DATE_FORMAT(fecha, '%d/%m/%Y %H:%i')", "Da formato de texto a una fecha.", "SELECT DATE_FORMAT(fecha, '%Y-%m') AS mes, SUM(importe) FROM ventas GROUP BY mes;");
        yield return C("STR_TO_DATE", "Fechas y horas", "STR_TO_DATE('31/12/2026', '%d/%m/%Y')", "Convierte un texto en fecha.", "SELECT STR_TO_DATE('07/12/2026', '%d/%m/%Y');");
        yield return C("YEAR", "Fechas y horas", "YEAR(f) · MONTH(f) · DAY(f) · EXTRACT(unidad FROM f)", "Partes de una fecha.", "SELECT YEAR(fecha) AS anio, SUM(importe) FROM ventas GROUP BY anio;");

        yield return C("DECLARE", "Programar en la base", "DECLARE variable tipo [DEFAULT v];", "Variable local dentro de BEGIN … END (al principio del bloque).", "DECLARE total DECIMAL(12,2) DEFAULT 0;");
        yield return C("IF THEN", "Programar en la base", "IF cond THEN … ELSEIF … ELSE … END IF;", "Condición dentro de un procedimiento o trigger.", "IF NEW.importe > 10000 THEN\n  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Importe demasiado alto';\nEND IF;");
        yield return C("SIGNAL", "Programar en la base", "SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = '…';", "Lanza un error propio (en un trigger, cancela la operación).", "SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Saldo insuficiente';");
        yield return C("NEW y OLD", "Programar en la base", "NEW.col / OLD.col", "En un trigger: la fila nueva (INSERT/UPDATE) y la antigua (UPDATE/DELETE). En BEFORE puedes cambiar NEW.", "SET NEW.email = LOWER(NEW.email);");
        yield return C("CALL", "Programar en la base", "CALL procedimiento(args);", "Ejecuta un procedimiento almacenado.", "CALL cerrar_dia('2026-12-07');");
        yield return C("DROP PROCEDURE", "Programar en la base", "DROP PROCEDURE IF EXISTS nombre;", "Borra un procedimiento (para volver a crearlo).", "DROP PROCEDURE IF EXISTS cerrar_dia;");
        yield return C("@variable", "Programar en la base", "SET @v = valor; SELECT … INTO @v;", "Variable de sesión: dura mientras esté abierta la conexión.", "SELECT SUM(saldo) INTO @total FROM cuentas;\nSELECT @total;");

        yield return C("->>", "JSON", "col->>'$.clave'  (= JSON_UNQUOTE(JSON_EXTRACT(…)))", "Saca un valor de una columna JSON como texto.", "SELECT extra->>'$.pais' FROM clientes;");
        yield return C("JSON_SET", "JSON", "JSON_SET(col, '$.clave', valor)", "Cambia (o añade) un valor dentro del JSON.", "UPDATE clientes SET extra = JSON_SET(extra, '$.vip', true);");
        yield return C("JSON_CONTAINS", "JSON", "JSON_CONTAINS(col, 'valor_json', '$.ruta')", "¿El JSON contiene ese valor?", "SELECT * FROM clientes WHERE JSON_CONTAINS(extra, 'true', '$.vip');");
        yield return C("JSON_ARRAYAGG", "JSON", "JSON_ARRAYAGG(expresión)", "Junta las filas de un grupo en un array JSON.", "SELECT cliente_id, JSON_ARRAYAGG(id) FROM cuentas GROUP BY cliente_id;");
        yield return C("JSON_TABLE", "JSON", "JSON_TABLE(col, '$[*]' COLUMNS (c tipo PATH '$.c')) AS t", "Convierte un array JSON en filas y columnas.", "SELECT t.* FROM pedidos p, JSON_TABLE(p.lineas, '$[*]' COLUMNS (sku VARCHAR(20) PATH '$.sku', uds INT PATH '$.uds')) AS t;");

        // avanzado de MySQL que usan las últimas misiones
        yield return C("FULLTEXT", "Índices y vistas", "FULLTEXT INDEX (col) … WHERE MATCH(col) AGAINST ('palabras')", "Índice y búsqueda de texto completo (por palabras, con relevancia).", "ALTER TABLE incidencias ADD FULLTEXT INDEX ft_desc (descripcion);\nSELECT * FROM incidencias WHERE MATCH(descripcion) AGAINST ('tarjeta bloqueada');");
        yield return C("INVISIBLE", "Índices y vistas", "ALTER TABLE t ALTER INDEX nombre INVISIBLE | VISIBLE;", "Oculta un índice al optimizador sin borrarlo: pruebas si hace falta antes de quitarlo.", "ALTER TABLE movimientos ALTER INDEX idx_mov_fecha INVISIBLE;");
        yield return C("VIRTUAL", "Estructura (DDL)", "col tipo GENERATED ALWAYS AS (expresión) VIRTUAL | STORED", "Columna calculada: VIRTUAL se calcula al leer (no ocupa), STORED se guarda.", "total DECIMAL(10,2) GENERATED ALWAYS AS (cantidad * precio) VIRTUAL");
        yield return C("PARTITION BY RANGE", "Estructura (DDL)", "… PARTITION BY RANGE (expr) (PARTITION p2026 VALUES LESS THAN (2027), PARTITION pmax VALUES LESS THAN MAXVALUE)", "Parte una tabla grande en trozos (por año, por ejemplo). También PARTITION BY LIST.", "ALTER TABLE movimientos PARTITION BY RANGE (YEAR(fecha)) (\n  PARTITION p2025 VALUES LESS THAN (2026),\n  PARTITION p2026 VALUES LESS THAN (2027),\n  PARTITION pmax VALUES LESS THAN MAXVALUE);");
        yield return C("REORGANIZE PARTITION", "Estructura (DDL)", "ALTER TABLE t REORGANIZE PARTITION pmax INTO (PARTITION p2027 VALUES LESS THAN (2028), PARTITION pmax VALUES LESS THAN MAXVALUE);", "Parte o junta particiones (añadir el año nuevo).", "ALTER TABLE movimientos REORGANIZE PARTITION pmax INTO (PARTITION p2027 VALUES LESS THAN (2028), PARTITION pmax VALUES LESS THAN MAXVALUE);");
        yield return C("LAST_INSERT_ID", "Funciones", "LAST_INSERT_ID()", "El id AUTO_INCREMENT que generó tu último INSERT (solo de tu conexión).", "INSERT INTO clientes (nombre) VALUES ('Ana');\nINSERT INTO cuentas (cliente_id) VALUES (LAST_INSERT_ID());");
        yield return C("TO_DAYS", "Fechas y horas", "TO_DAYS(fecha)", "Número de días desde el año 0 (se usa en particiones por fecha).", "PARTITION p2026 VALUES LESS THAN (TO_DAYS('2027-01-01'))");
        yield return C("DECLARE HANDLER", "Programar en la base", "DECLARE EXIT | CONTINUE HANDLER FOR SQLEXCEPTION BEGIN … END;", "Qué hacer si salta un error dentro del procedimiento (típico: ROLLBACK y volver a lanzarlo).", "DECLARE EXIT HANDLER FOR SQLEXCEPTION\nBEGIN\n  ROLLBACK;\n  RESIGNAL;\nEND;");
        yield return C("RESIGNAL", "Programar en la base", "RESIGNAL;", "Vuelve a lanzar el error capturado por un HANDLER (para que quien llama se entere).", "RESIGNAL;");
        yield return C("REPEAT", "Programar en la base", "REPEAT … UNTIL condición END REPEAT; / WHILE cond DO … END WHILE;", "Bucles dentro de un procedimiento.", "REPEAT\n  SET i = i + 1;\nUNTIL i >= 10 END REPEAT;");
        yield return C("SQL SECURITY DEFINER", "Programar en la base", "CREATE DEFINER = 'u'@'h' PROCEDURE … SQL SECURITY DEFINER", "El procedimiento se ejecuta con los permisos de su dueño (DEFINER) y no de quien lo llama (INVOKER).", "CREATE DEFINER = 'root'@'localhost' PROCEDURE transferir(…) SQL SECURITY DEFINER BEGIN … END;");
        yield return C("ON SCHEDULE AT", "Programar en la base", "CREATE EVENT e ON SCHEDULE AT momento | EVERY n unidad STARTS momento DO …;", "Evento que se ejecuta una vez (AT) o cada cierto tiempo desde una fecha (EVERY … STARTS).", "CREATE EVENT cierre ON SCHEDULE EVERY 1 DAY STARTS '2026-12-08 00:05:00' DO CALL cerrar_dia(CURDATE() - INTERVAL 1 DAY);");
        yield return C("WITH GRANT OPTION", "Usuarios y permisos", "GRANT … TO 'u'@'h' WITH GRANT OPTION;", "Además del permiso, puede dárselo a otros.", "GRANT SELECT ON bancomax.* TO 'jefe'@'%' WITH GRANT OPTION;", "Úsalo poco: el permiso se puede propagar sin control.");
        yield return C("FAILED_LOGIN_ATTEMPTS", "Usuarios y permisos", "CREATE | ALTER USER … FAILED_LOGIN_ATTEMPTS n PASSWORD_LOCK_TIME días;", "Bloquea la cuenta tras n contraseñas fallidas (contra ataques de fuerza bruta).", "ALTER USER 'cajero'@'%' FAILED_LOGIN_ATTEMPTS 3 PASSWORD_LOCK_TIME 1;");
        yield return C("ACCOUNT LOCK", "Usuarios y permisos", "ALTER USER … ACCOUNT LOCK | ACCOUNT UNLOCK | PASSWORD EXPIRE;", "Bloquea o desbloquea una cuenta, u obliga a cambiar la contraseña en el próximo acceso.", "ALTER USER 'exempleado'@'%' ACCOUNT LOCK;");
        yield return C("JSON_ARRAY_APPEND", "JSON", "JSON_ARRAY_APPEND(col, '$.ruta', valor)", "Añade un elemento al final de un array JSON.", "UPDATE clientes SET extra = JSON_ARRAY_APPEND(extra, '$.etiquetas', 'vip');");
        yield return C("BINARY", "Funciones", "BINARY texto / col COLLATE utf8mb4_bin", "Compara distinguiendo mayúsculas y acentos.", "SELECT * FROM usuarios WHERE BINARY login = 'Ana';");
        yield return C("performance_schema", "Explorar la base", "SELECT … FROM performance_schema.global_status | data_locks …", "Tablas internas con estadísticas y bloqueos en marcha.", "SELECT VARIABLE_NAME, VARIABLE_VALUE FROM performance_schema.global_status WHERE VARIABLE_NAME LIKE 'Innodb_row_lock%';");

        foreach (var c in Terminal(Dialectos.MySql)) yield return c;
    }

    // ---------------- SQLite ----------------
    private static IEnumerable<ComandoRedis> MasSqlite()
    {
        yield return C("PRAGMA foreign_keys", "Explorar la base", "PRAGMA foreign_keys = ON;", "Activa la comprobación de claves foráneas (en SQLite viene apagada por defecto).", "PRAGMA foreign_keys = ON;");
        yield return C("PRAGMA index_list", "Explorar la base", "PRAGMA index_list(tabla);", "Índices de una tabla.", "PRAGMA index_list(movimientos);");
        yield return C("PRAGMA foreign_key_list", "Explorar la base", "PRAGMA foreign_key_list(tabla);", "Claves foráneas de una tabla.", "PRAGMA foreign_key_list(cuentas);");
        yield return C("INTEGER", "Tipos de datos", "INTEGER · REAL · TEXT · BLOB · NUMERIC", "Los tipos de SQLite. Es flexible: una columna INTEGER admite texto salvo que la tabla sea STRICT.", "CREATE TABLE t (id INTEGER PRIMARY KEY, precio REAL, nombre TEXT) STRICT;");
        yield return C("STRICT", "Tipos de datos", "CREATE TABLE … ( … ) STRICT;", "Tabla estricta: rechaza valores que no son del tipo de la columna.", "CREATE TABLE pagos (id INTEGER PRIMARY KEY, importe REAL NOT NULL) STRICT;");
        yield return C("date()", "Fechas y horas", "date('now', '+7 days') · datetime('now', '-1 hour')", "Fechas con modificadores (+N days/months/years, start of month…).", "SELECT * FROM pagos WHERE vencimiento < date('now');");
        yield return C("strftime", "Fechas y horas", "strftime('%Y-%m', fecha)", "Da formato a una fecha (agrupar por mes, por año…).", "SELECT strftime('%Y-%m', fecha) AS mes, SUM(importe) FROM ventas GROUP BY mes;");
        yield return C("julianday", "Fechas y horas", "julianday(fin) - julianday(inicio)", "Días entre dos fechas.", "SELECT julianday('now') - julianday(vencimiento) AS dias_retraso FROM pagos;");
        yield return C("json_object", "JSON", "json_object('clave', valor, …) · json_group_array(…)", "Construye JSON (json_group_array junta un grupo en un array).", "SELECT json_object('id', id, 'nombre', nombre) FROM clientes;");
    }

    // ---------------- Terminal (fuera de psql / mysql) ----------------
    private static IEnumerable<ComandoRedis> Terminal(string d)
    {
        if (d == Dialectos.Postgres)
        {
            yield return C("psql", "Terminal y copias", "psql -h 127.0.0.1 -p PUERTO -U USUARIO -d BASE", "Abre una sesión con PostgreSQL (pide la contraseña). Dentro, \\q para salir.", "psql -h 127.0.0.1 -p 55432 -U sqlquest -d sqlquest_lab");
            yield return C("pg_dump", "Terminal y copias", "pg_dump -U USUARIO -d BASE [-n ESQUEMA] [-t TABLA] [-Fc] -f backups/archivo", "Copia de seguridad: SQL plano (.sql) o formato custom comprimido (-Fc, .dump). -n un esquema, -t una tabla.", "pg_dump -U sqlquest -d sqlquest_lab -n banco -f backups/banco.sql", "Una copia que no has probado a restaurar no es una copia.");
            yield return C("pg_restore", "Terminal y copias", "pg_restore -U USUARIO -d BASE [--clean] backups/archivo.dump", "Restaura una copia en formato custom (-Fc). --clean borra antes lo que exista.", "pg_restore -U sqlquest -d sqlquest_lab --clean backups/banco.dump");
            yield return C("psql -f", "Terminal y copias", "psql -U USUARIO -d BASE -f backups/archivo.sql", "Restaura (ejecuta) un volcado SQL plano.", "psql -U sqlquest -d sqlquest_lab -f backups/banco.sql");
            yield return C("pg_isready", "Terminal y copias", "pg_isready", "¿El servidor acepta conexiones?", "pg_isready");
        }
        else
        {
            yield return C("mysql", "Terminal y copias", "mysql -h 127.0.0.1 -P PUERTO -u USUARIO -p BASE", "Abre una sesión con MySQL (-p hace que pida la contraseña). Dentro, exit para salir.", "mysql -h 127.0.0.1 -P 53306 -u root -p sqlquest_lab");
            yield return C("mysqldump", "Terminal y copias", "mysqldump -u root -p BASE [TABLAS] > backups/archivo.sql", "Copia de seguridad en SQL de una base (o de algunas tablas).", "mysqldump -u root -p sqlquest_lab clientes cuentas > backups/banco.sql", "Una copia que no has probado a restaurar no es una copia.");
            yield return C("mysql <", "Terminal y copias", "mysql -u root -p BASE < backups/archivo.sql", "Restaura un volcado SQL.", "mysql -u root -p sqlquest_lab < backups/banco.sql");
        }
        yield return C("ls", "Terminal y copias", "ls backups", "Lista tus copias de seguridad.", "ls backups");
        yield return C("cat", "Terminal y copias", "cat backups/ARCHIVO / head backups/ARCHIVO", "Muestra el contenido de una copia (para comprobar qué guardó).", "cat backups/banco.sql");
        yield return C("docker", "Terminal y copias", "docker ps | start | stop | restart | logs CONTENEDOR", "Gestiona los contenedores del juego (sqlquest-pg, sqlquest-mysql, sqlquest-redis).", d == Dialectos.Postgres ? "docker logs sqlquest-pg" : "docker logs sqlquest-mysql");
        yield return C("ayuda", "Terminal y copias", "ayuda · clear", "Lista los comandos de la terminal (clear limpia la pantalla).", "ayuda");
    }
}
