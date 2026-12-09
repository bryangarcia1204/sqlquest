# Módulo 02 — SQL intermedio: unir tablas, resumir datos y trabajar con transacciones

En el Módulo 01 trabajaste siempre sobre una tabla a la vez. Pero la verdadera fuerza del modelo relacional está en **relacionar** tablas: la tabla `ventas` guarda 60 ventas que solo conocen los *ids* de cliente y producto; el nombre del cliente y el precio del producto viven en otras tablas. En este módulo aprenderás a reunir esa información con **JOINs**, a resumir miles de filas en informes con **GROUP BY** y las funciones de agregación, a anidar consultas con **subconsultas**, a combinar resultados con **UNION**, a guardar consultas reutilizables como **vistas** y a ejecutar operaciones de varios pasos de forma atómica con **transacciones**. Todo sobre la tienda (`clientes`, `productos`, `ventas`) que ya tienes en `tienda.db`.

## 1. JOIN: combinar tablas por sus claves

Un JOIN une filas de dos tablas usando la columna que las conecta. En la tienda la conexión es clara: `ventas.id_cliente` apunta a `clientes.id_cliente`, y `ventas.id_producto` apunta a `productos.id_producto`. Esa correspondencia es la **clave foránea** que conociste en el módulo anterior.

### 1.1 INNER JOIN: solo las coincidencias

`INNER JOIN` devuelve únicamente las filas que tienen pareja en ambas tablas. Si un cliente nunca compró, no aparece en el resultado:

```texto
   clientes                        ventas
+-------------+               +---------------------+
| Ana Torres  |---------------| venta 2  (cliente 1)|
| Luis Gomez  |----+     +----| venta 10 (cliente 2)|
| Maria Rojas |    |     |    | venta 21 (cliente 2)|
| Andres Silva|  X |     |    | (no tiene ventas)   |
+-------------+----+     +----+---------------------+
   INNER JOIN = solo los pares: Ana + ventas de Ana, Luis + ventas de Luis
   (Andres Silva queda fuera: su fila no tiene pareja en ventas)
```

```sql
SELECT c.nombre, p.nombre AS producto, v.cantidad, v.total, v.fecha
FROM ventas v
INNER JOIN clientes c ON c.id_cliente = v.id_cliente
INNER JOIN productos p ON p.id_producto = v.id_producto
ORDER BY v.fecha;
```

Fíjate en los alias (`ventas v`, `clientes c`): abrevian los nombres de tabla y son imprescindibles cuando dos columnas se llaman igual (como `nombre`, que existe en clientes y en productos; por eso en el SELECT una lleva alias `AS producto`).

### 1.2 LEFT JOIN: conservar todas las de la izquierda

`LEFT JOIN` devuelve **todas** las filas de la tabla de la izquierda, tengan o no pareja. Las que no tienen rellenan sus columnas con `NULL`. Es la consulta clásica para "encontrar lo que falta":

```texto
   LEFT JOIN (clientes izquierda, ventas derecha)
   Ana Torres   -> venta 2          (con datos)
   Luis Gomez   -> venta 10, 21...  (con datos)
   Andres Silva -> NULL, NULL...    (sin ventas, pero aparece)
```

```sql
-- Clientes sin ninguna compra: LEFT JOIN y la condición de que falta la pareja
SELECT c.nombre, c.ciudad
FROM clientes c
LEFT JOIN ventas v ON v.id_cliente = c.id_cliente
WHERE v.id_venta IS NULL;
```

Sobre nuestros datos devuelve 2 clientes: **Andres Silva** y **Camila Reyes**, los únicos que no tienen ninguna venta.

### 1.3 RIGHT JOIN: la misma idea al revés

`RIGHT JOIN` conserva todas las filas de la tabla de la derecha. Es el espejo del LEFT JOIN, y en la práctica casi siempre se escribe como LEFT JOIN invirtiendo el orden de las tablas (lo que además hace el SQL portable: MySQL admite RIGHT JOIN, pero SQLite 3.39+ lo implementó tarde y algunos motores antiguos ni lo tienen):

```sql
-- Todos los productos, vendan o no (equivalente a RIGHT JOIN de ventas->productos)
SELECT p.nombre, v.id_venta
FROM ventas v
RIGHT JOIN productos p ON p.id_producto = v.id_producto;
-- Forma portable equivalente con LEFT JOIN:
-- SELECT p.nombre, v.id_venta FROM productos p LEFT JOIN ventas v ON v.id_producto = p.id_producto;
```

## 2. Agregaciones: de 60 filas a un informe

Las **funciones de agregación** colapsan muchas filas en un único valor: `COUNT` (cuántas), `SUM` (suma), `AVG` (promedio), `MIN` y `MAX` (mínimo y máximo). Sobre la tienda:

```sql
SELECT COUNT(*) AS n_ventas, SUM(total) AS ingresos,
       AVG(total) AS ticket_medio, MIN(total) AS menor, MAX(total) AS mayor
FROM ventas;
```

`GROUP BY` da el siguiente paso: agrupa las filas por los valores de una columna y calcula la agregación **por grupo**. Así se obtiene el informe de ingresos por categoría:

```sql
SELECT p.categoria, COUNT(*) AS ventas, SUM(v.total) AS ingresos
FROM ventas v
JOIN productos p ON p.id_producto = v.id_producto
GROUP BY p.categoria
ORDER BY ingresos DESC;
```

Que devuelve: Juguetes (27 ventas), Libros (16), Hogar (11) y Electronica (6). Un detalle importante: cualquier columna del SELECT que no esté dentro de una función de agregación debe aparecer en el `GROUP BY`; si no, el motor no sabe qué valor de qué fila mostrar.

`HAVING` es el `WHERE` de los grupos: filtra **después** de agrupar (WHERE filtra filas antes de agrupar; HAVING filtra grupos ya calculados). Por ejemplo, las categorías con ingresos superiores a 5000:

```sql
SELECT p.categoria, SUM(v.total) AS ingresos
FROM ventas v
JOIN productos p ON p.id_producto = v.id_producto
GROUP BY p.categoria
HAVING SUM(v.total) > 5000
ORDER BY ingresos DESC;
```

## 3. Subconsultas: consultas dentro de consultas

Una subconsulta es un SELECT anidado dentro de otro. Sirve para comparar contra un valor calculado o para filtrar con una lista generada al vuelo:

```sql
-- Clientes que han gastado mas que el cliente promedio
SELECT c.nombre, SUM(v.total) AS gasto
FROM clientes c
JOIN ventas v ON v.id_cliente = c.id_cliente
GROUP BY c.id_cliente
HAVING SUM(v.total) > (SELECT AVG(total) FROM ventas);
```

```sql
-- Productos que nunca se han vendido (subconsulta con NOT IN)
SELECT nombre FROM productos
WHERE id_producto NOT IN (SELECT id_producto FROM ventas);
```

Hay tres formas de uso: en el `WHERE` como condición (la más común), en el `FROM` actuando como una "tabla temporal" (se llama *tabla derivada* y hay que darle alias), y en el `SELECT` para traer un valor calculado por fila. Si una subconsulta aparece en el FROM de otra, la lees de dentro hacia fuera.

## 4. UNION: juntar resultados compatibles

`UNION` apila los resultados de dos consultas que devuelven las **mismas columnas** (mismos tipos y mismo número). `UNION` elimina duplicados; `UNION ALL` los conserva y es más rápido. Por ejemplo, un listado unificado de "personas contactadas" (clientes que compraron y clientes que dejaron reseña) o, como viste en el módulo 01, un conteo de filas de varias tablas:

```sql
SELECT nombre, 'cliente' AS origen FROM clientes WHERE ciudad = 'Quito'
UNION ALL
SELECT autor, 'autor de resena' FROM resenas;
```

## 5. Vistas: consultas guardadas con nombre

Una **vista** (`CREATE VIEW`) guarda una consulta con un nombre y desde entonces se consulta como si fuera una tabla. No almacena datos: cada vez que la usas, el motor ejecuta su consulta interna. Ideal para informes que repites a menudo:

```sql
CREATE VIEW resumen_clientes AS
SELECT c.id_cliente, c.nombre, c.ciudad,
       COUNT(v.id_venta)  AS n_compras,
       COALESCE(SUM(v.total), 0) AS gasto_total
FROM clientes c
LEFT JOIN ventas v ON v.id_cliente = c.id_cliente
GROUP BY c.id_cliente;

-- Y ahora la usamos como una tabla normal:
SELECT nombre, gasto_total FROM resumen_clientes ORDER BY gasto_total DESC LIMIT 5;
```

`COALESCE(x, 0)` sustituye el NULL por 0: los clientes sin compras suman 0 en lugar de aparecer con NULL. Para eliminarla se usa `DROP VIEW resumen_clientes;`.

## 6. Transacciones: todo o nada

Una **transacción** agrupa varios pasos en una unidad indivisible: o se ejecutan **todos** (COMMIT) o no queda ninguno (ROLLBACK). El ejemplo de libro es la transferencia bancaria: restar saldo de una cuenta y sumarlo en otra son dos UPDATE; si el programa falla entre ambos, el dinero habría desaparecido. Dentro de una transacción eso es imposible:

```sql
BEGIN;                                   -- abre la transaccion
UPDATE cuentas SET saldo = saldo - 100 WHERE id_cuenta = 1;
UPDATE cuentas SET saldo = saldo + 100 WHERE id_cuenta = 2;
COMMIT;                                  -- confirma ambos cambios

-- Si algo falla antes del COMMIT:
ROLLBACK;                                -- deshace TODO desde el BEGIN
```

En Python con sqlite3 el patrón equivalente es no llamar a `conn.commit()` hasta el final y llamar a `conn.rollback()` dentro del `except` si algo falla; en PHP con PDO se ejecutan los pasos entre `$pdo->beginTransaction()` y `$pdo->commit()`, con `$pdo->rollBack()` en el bloque de error. Un detalle de SQLite: por defecto cada sentencia suelta es su propia mini-transacción; el control explícito (BEGIN/COMMIT) es lo que agrupa varias en una. El ejemplo `ejemplos/04_transaccion_transferencia.php` implementa la transferencia completa con validación de saldo, y el módulo lo practica en las tareas.

## 7. Práctica guiada de este módulo

En `ejemplos/` tienes dos programas:

- **03_joins_agregaciones.py** (Python, interactivo): menú con 10 consultas de ejemplo de este módulo (JOINs, GROUP BY + HAVING, subconsultas, vista y una venta registrada dentro de una transacción). Si `tienda.db` no existe, la crea reutilizando la lógica del módulo 01. Ejecútalo con `python3 ejemplos/03_joins_agregaciones.py`.
- **04_transaccion_transferencia.php** (PHP 8 con PDO): crea la tabla `cuentas` con dos cuentas si no existe y realiza transferencias entre ellas dentro de una transacción, incluyendo el caso de saldo insuficiente que provoca ROLLBACK. Ejecútalo con `php ejemplos/04_transaccion_transferencia.php`; los comentarios del archivo explican también cómo probarlo con `php -S localhost:8000`.

## 8. Tareas

`tareas.md` propone 8 ejercicios con datos reales: reportes con JOIN, rankings top-N, subconsultas, una vista y una operación con transacción, cada uno con su criterio de aceptación numérico. Resuélvelos antes de mirar `practica/soluciones/modulo02/`, donde el script `verificar_modulo02.py` ejecuta las soluciones sobre copias temporales de la base y muestra los resultados esperados.

## 9. Resumen

Ya sabes combinar tablas con INNER/LEFT/RIGHT JOIN, resumir datos con GROUP BY, HAVING y las cinco funciones de agregación, anidar consultas, apilar resultados con UNION, guardar consultas como vistas y proteger operaciones de varios pasos con transacciones. Con esto puedes escribir el 95 % de los informes que pide una aplicación real. El Módulo 03 cambia el foco: pasar de consultar datos bien a **diseñar** bien las tablas desde el principio, con normalización.
