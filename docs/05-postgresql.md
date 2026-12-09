# 05 · PostgreSQL: el núcleo del banco

PostgreSQL es un **servidor**: te conectas con usuario y contraseña, hay **esquemas** (carpetas de tablas),
**roles** con permisos y un motor muy potente (JSONB, funciones de ventana, PL/pgSQL, particiones…). Lo juegas en
el contenedor `sqlquest-pg`. Tu tutora es Marta, DBA sénior.

## Consejos para empezar

- **Conéctate a mano** las primeras misiones:
  `psql -h 127.0.0.1 -p 55432 -U sqlquest -d sqlquest_lab` (con la contraseña que elegiste al instalar). Hasta entonces «Tablas y
  datos» y el Diagrama están vacíos.
- **¿Dónde estoy?** `SELECT current_user, current_database();` y `\conninfo`.
- **Explora con metacomandos** antes de escribir SQL: `\dn` (esquemas), `\dt` (tablas), `\d clientes`
  (columnas, índices, claves), `\du` (roles), `\dp tabla` (permisos), `\x` (vista expandida).
- Cada misión trabaja en **su propio esquema**; `SET search_path TO …` decide dónde se buscan las tablas.
- **Las transacciones salvan vidas**: en PostgreSQL hasta un `DROP TABLE` se puede deshacer con `ROLLBACK` si
  estabas dentro de un `BEGIN`.
- Tras un error dentro de una transacción, PostgreSQL ignora todo hasta que hagas `ROLLBACK`.

## Comandos que importan

```sql
CREATE TABLE cuentas (id SERIAL PRIMARY KEY, saldo NUMERIC(12,2) NOT NULL CHECK (saldo >= 0));
INSERT INTO clientes (nombre) VALUES ('Ana') RETURNING id;
INSERT … ON CONFLICT (iban) DO UPDATE SET saldo = EXCLUDED.saldo;           -- upsert
SELECT extra ->> 'pais' FROM clientes WHERE extra @> '{"vip": true}';       -- JSONB
SELECT nombre, RANK() OVER (ORDER BY saldo DESC) FROM cuentas;              -- ventanas
WITH RECURSIVE jerarquia AS (…) SELECT …;                                   -- CTE recursiva
SELECT saldo FROM cuentas WHERE id = 1 FOR UPDATE;                          -- bloquear la fila
EXPLAIN ANALYZE SELECT …;  CREATE INDEX idx_mov_cuenta ON movimientos (cuenta_id);
GRANT SELECT ON clientes TO analista;  ALTER TABLE cuentas ENABLE ROW LEVEL SECURITY;
```

En la terminal también tienes `pg_dump`, `pg_restore` y `docker start|stop|restart|logs` (solo de los
contenedores del juego).

## Lo que recorre la etapa

Metacomandos, esquemas y `search_path`, tipos (el céntimo perdido con `REAL` frente a `NUMERIC`), ENUM y arrays,
restricciones, secuencias, upserts, CTE recursivas, funciones de ventana, `LAG/LEAD`, JSONB, búsqueda de texto
completo, índices con evidencia, vistas materializadas, funciones y procedimientos PL/pgSQL, triggers de
auditoría, roles y mínimo privilegio, seguridad por filas (RLS), aislamiento y `FOR UPDATE`, colas con
`SKIP LOCKED`, `LISTEN/NOTIFY`, particionado, `VACUUM/ANALYZE`, copias con `pg_dump` y restauraciones.

## Errores típicos

| Error | Causa | Arreglo |
|---|---|---|
| `relation "x" does not exist` | La tabla está en otro esquema | `\dn`, `\dt esquema.*` o `SET search_path` |
| `current transaction is aborted` | Hubo un error dentro del `BEGIN` | `ROLLBACK;` y vuelve a empezar |
| `permission denied` | Tu rol no tiene permiso | `\dp tabla`; pide el `GRANT` justo, no `SUPERUSER` |
| `"Madrid"` como texto | Comillas dobles = identificador | `'Madrid'` |
| Céntimos que bailan | `REAL`/`FLOAT` para dinero | `NUMERIC(12,2)` |

## En la oficina

Es el mismo back-office de la sucursal, ahora con el núcleo del banco: verás cómo cada consulta mueve fichas
reales del servidor PostgreSQL. Al conectarte a mano, la oficina, el diagrama y las fichas se recargan solos.
