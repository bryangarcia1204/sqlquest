# 04 · SQLite: la sucursal

SQLite guarda toda la base en **un solo archivo**. No hay servidor ni usuarios: perfecto para aprender SQL sin
distracciones. Es la etapa del **director de la sucursal** y del back-office con archivadores.

## Consejos para empezar

- **Lee la tabla antes de tocarla**: `SELECT * FROM clientes LIMIT 5;` y mira el Diagrama.
- **Una sentencia, un punto y coma.** El linter te avisa si se te olvida el `;` entre dos sentencias.
- **Textos con comillas simples**: `'Madrid'`. Las comillas dobles son para nombres de tablas o columnas.
- **Nunca `= NULL`**: usa `IS NULL` / `IS NOT NULL`.
- **Antes de un `UPDATE` o `DELETE`, ejecuta el mismo `WHERE` con un `SELECT`** y mira en el visor qué filas caen.
  Sin `WHERE`, cambias o borras **todas** las filas (el linter lo marca en amarillo).
- Si algo sale mal, **♻ Restaurar** devuelve la base al estado inicial de la misión.

## Los comandos que más vas a usar

```sql
SELECT nombre, saldo FROM cuentas WHERE saldo > 1000 ORDER BY saldo DESC LIMIT 10;
SELECT ciudad, COUNT(*) FROM clientes GROUP BY ciudad HAVING COUNT(*) > 1;
SELECT c.nombre, cu.saldo FROM clientes c INNER JOIN cuentas cu ON cu.cliente_id = c.id;
INSERT INTO clientes (nombre, ciudad) VALUES ('Ana', 'Madrid');
UPDATE cuentas SET saldo = saldo - 100 WHERE id = 1;
DELETE FROM sesiones WHERE caducada = 1;
CREATE TABLE tarjetas (id INTEGER PRIMARY KEY AUTOINCREMENT, cuenta_id INTEGER REFERENCES cuentas(id));
BEGIN; … COMMIT;   -- o ROLLBACK
```

Explorar la base en la terminal (`sqlite3`): `.tables`, `.schema clientes`, `PRAGMA table_info(clientes);`.

## Errores típicos

| Error | Qué pasa | Arreglo |
|---|---|---|
| `FORM clientes` | Errata de palabra clave | El linter lo subraya en rojo y propone `FROM` |
| `no such column` | Columna mal escrita | Arrastra la columna desde «Tablas y datos» |
| `WHERE email = NULL` | Nunca es verdadero | `WHERE email IS NULL` |
| Columna en el `SELECT` que no está en el `GROUP BY` | Resultado ambiguo | Agrúpala o resúmela con `COUNT/SUM/MAX…` |
| `LEFT JOIN` que se convierte en `INNER` | Filtrar la tabla derecha en el `WHERE` | Pon esa condición en el `ON` |

## Cómo lo ves en la oficina

Cada **archivador** es una tabla y cada **ficha** una fila real. `SELECT` saca fichas y descarta en la trituradora
las que no cumplen el `WHERE`; `INSERT` entra por mensajería; `UPDATE` se sella en la mesa de operaciones;
`DELETE` tritura; `CREATE TABLE` trae un archivador nuevo. Abre **📋 Tabla** para ver fila a fila qué pasó.

## Las pestañas de la etapa SQLite

SQLite usa las mismas cuatro pestañas que el resto de etapas:

| Pestaña | Misiones | XP que da |
|---|---|---|
| ▶ Campaña | Las 22 misiones del **Banco plug-and-play** | XP de campaña (abre la siguiente etapa) |
| 🧩 Estudiante | Las misiones clásicas en modo guiado, paso a paso | XP de entrenamiento de SQLite |
| 🏢 Empresarial | Las mismas misiones clásicas, en SQL libre | XP de entrenamiento de SQLite |
| ⚔ Retos | Los 12 contratos del banco | XP de campaña; se abren con XP de entrenamiento |

En la campaña montas el programa con **fichas de palabras clave** (SELECT, FROM, WHERE, JOIN…) y escribes tú las
tablas, columnas y valores. Toca una ficha para leer su guía (qué hace, cómo se escribe, ejemplo, cuidado). `F10`
ejecuta una sentencia cada vez. Las últimas misiones de la campaña y los contratos ya usan PostgreSQL.
