# Solución Tarea 5 — Usuario de mínimo privilegio para la aplicación del banco

Las sentencias están escritas para MySQL 8 y PostgreSQL, sobre el esquema BANCOMAX del curso (`esquema_banco.sql`: sucursales, clientes_banco, cuentas, transacciones, prestamos). Adáptalas a tu entorno antes de ejecutarlas y usa una contraseña larga generada aleatoriamente.

## MySQL 8

```sql
-- 1. Crear el usuario de la aplicación (solo puede conectar desde localhost)
CREATE USER 'banco_app'@'localhost' IDENTIFIED BY 'CAMBIAR-por-contrasena-larga-aleatoria';

-- 2. Dar SOLO lo que la aplicación necesita en su día a día
GRANT SELECT, INSERT, UPDATE, DELETE ON banco.sucursales      TO 'banco_app'@'localhost';
GRANT SELECT, INSERT, UPDATE, DELETE ON banco.clientes_banco  TO 'banco_app'@'localhost';
GRANT SELECT, INSERT, UPDATE, DELETE ON banco.cuentas         TO 'banco_app'@'localhost';
GRANT SELECT, INSERT, UPDATE, DELETE ON banco.transacciones   TO 'banco_app'@'localhost';
GRANT SELECT, INSERT, UPDATE, DELETE ON banco.prestamos       TO 'banco_app'@'localhost';

-- 3. Nada más: sin ALTER, DROP, CREATE, GRANT, FILE ni acceso a mysql.*
--    (no dar permisos sobre banco.* enteros si solo usa algunas tablas)

-- 4. Aplicar y verificar
FLUSH PRIVILEGES;
SHOW GRANTS FOR 'banco_app'@'localhost';

-- 5. Comprobación de que lo prohibido está prohibido:
--    conectando como banco_app:  DROP TABLE transacciones;  -> ERROR 1142
--    SELECT * FROM mysql.user;                            -> ERROR 1142
```

## PostgreSQL

```sql
-- 1. Rol de la aplicación con inicio de sesión
CREATE ROLE banco_app LOGIN PASSWORD 'CAMBIAR-por-contrasena-larga-aleatoria';

-- 2. Privilegios solo de uso de datos en el esquema del banco
GRANT USAGE ON SCHEMA public TO banco_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO banco_app;

-- 3. Que las tablas futuras hereden los mismos permisos
ALTER DEFAULT PRIVILEGES IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO banco_app;

-- 4. Verificar
SELECT table_name, privilege_type FROM information_schema.table_privileges
WHERE grantee = 'banco_app' ORDER BY table_name;

-- 5. Comprobación de lo prohibido:
--    conectando como banco_app:  DROP TABLE transacciones;  -> permission denied
--    CREATE TABLE x (i int);                                -> permission denied
```

## Complementos recomendados

- **Red:** la aplicación conecta desde `localhost` o desde una IP fija de la red interna; en MySQL se refleja en `'banco_app'@'localhost'`, en PostgreSQL en `pg_hba.conf`.
- **Rotación:** cambia la contraseña con periodicidad (en MySQL `ALTER USER ... IDENTIFIED BY ...`, en PostgreSQL `ALTER ROLE ... PASSWORD ...`).
- **Cifrado:** exige TLS para conexiones que no sean locales (`REQUIRE SSL` en MySQL, `hostssl` en `pg_hba.conf`).
- **SQLite:** no tiene usuarios; el equivalente son los permisos del sistema de archivos del archivo `.db` (propietario de la aplicación, sin acceso para otros) y nunca exponerlo por red.

## ¿Por qué la aplicación nunca debe usar root/postgres?

El usuario root (MySQL) o postgres (PostgreSQL) puede hacer todo: crear y borrar bases, leer archivos del servidor (`FILE` en MySQL), cambiar usuarios y otorgar permisos. Si una inyección SQL alcanza una conexión con esos permisos, el atacante no se limita a leer la tabla de clientes: puede borrar el esquema completo, crear usuarios de base de datos, escribir archivos en el servidor y, desde ahí, ejecutar comandos del sistema en varios escenarios. Con `banco_app`, el mismo bug de inyección queda limitado a leer y escribir filas de cinco tablas: sigue siendo grave, pero es un desastre contenido en lugar de una toma de control total. El principio de mínimo privilegio no evita la inyección; acota el radio de la explosión.
