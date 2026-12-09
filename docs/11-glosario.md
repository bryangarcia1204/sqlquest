# 11 · Glosario

| Término | Qué es |
|---|---|
| **Base de datos** | Conjunto organizado de datos que gestiona un motor (SQLite, PostgreSQL, MySQL…). |
| **Tabla** | Datos en filas y columnas. En la oficina, un archivador. |
| **Fila / registro** | Un elemento de la tabla (un cliente, una cuenta). En la oficina, una ficha. |
| **Columna / campo** | Un dato de cada fila (nombre, saldo). |
| **Clave primaria (PK)** | Columna que identifica cada fila sin repetirse (`id`). |
| **Clave foránea (FK)** | Columna que apunta a la PK de otra tabla (`cuentas.cliente_id → clientes.id`). |
| **Restricción** | Regla que la base hace cumplir: `NOT NULL`, `UNIQUE`, `CHECK`, `FOREIGN KEY`. |
| **Índice** | Estructura que acelera las búsquedas por una columna (a cambio de escrituras algo más lentas). |
| **JOIN** | Unir filas de varias tablas que encajan por una condición. |
| **Agregación** | Resumir filas: `COUNT`, `SUM`, `AVG`, con `GROUP BY`. |
| **Subconsulta / CTE** | Una consulta dentro de otra; la CTE (`WITH`) le pone nombre. |
| **Vista** | Consulta guardada que se usa como una tabla. |
| **Transacción** | Grupo de cambios que se hacen todos o ninguno (`BEGIN … COMMIT/ROLLBACK`). |
| **ACID** | Atomicidad, consistencia, aislamiento y durabilidad: lo que garantiza una transacción. |
| **Esquema** | En PostgreSQL, una «carpeta» de tablas dentro de una base. |
| **Rol / usuario** | Identidad con permisos (`GRANT`, `REVOKE`). Mínimo privilegio: solo lo necesario. |
| **RLS** | *Row-Level Security*: cada usuario solo ve las filas que le permite una política. |
| **Trigger** | Código que se ejecuta solo cuando ocurre un `INSERT/UPDATE/DELETE`. |
| **Procedimiento / función almacenada** | Lógica guardada dentro de la base. |
| **Volcado (dump)** | Copia de seguridad de la base en un archivo (`pg_dump`, `mysqldump`). |
| **Réplica** | Copia del servidor que recibe los cambios del principal; sirve para lecturas y para *failover*. |
| **Failover** | Pasar a la réplica cuando el servidor principal cae. |
| **Clave (Redis)** | Nombre bajo el que Redis guarda un valor. En la cámara, una caja de seguridad. |
| **TTL** | Tiempo de vida que le queda a una clave antes de caducar. |
| **Caché** | Copia rápida de un dato para no pedírselo cada vez a la base. |
| **Idempotencia** | Repetir una operación no cambia el resultado (ningún cobro dos veces). |
| **Rate limiting** | Limitar cuántas peticiones acepta el sistema por usuario o IP. |
| **ORM** | Capa que convierte tablas en clases y filas en objetos, y escribe el SQL por ti. |
| **N+1** | Antipatrón: una consulta para la lista y otra por cada elemento. |
| **Migración** | Cambio versionado del esquema que viaja con el código. |
| **Semilla (seeder)** | Script que carga datos iniciales. |
| **Middleware** | Código que se ejecuta antes del controlador (autenticación, límites, caché, auditoría). |
| **Endpoint** | Una ruta de la API (`GET /cuentas/{id}`). |
| **`.env`** | Archivo con la configuración y los secretos de un proyecto; nunca se sube al repositorio. |
| **Inyección SQL** | Ataque que mete SQL dentro de un dato para cambiar la consulta. Se evita con parámetros. |
| **XSS** | Ataque que mete código en una página para que se ejecute en el navegador de otro. Se evita escapando el HTML. |
| **IDOR** | Acceder a un recurso de otro cambiando su id en la petición. Se evita comprobando el dueño. |
| **Hash de contraseña** | Transformación de una sola dirección (con sal) para guardar contraseñas sin poder leerlas. |
| **Linter** | El revisor automático del editor que subraya los problemas mientras escribes. |
