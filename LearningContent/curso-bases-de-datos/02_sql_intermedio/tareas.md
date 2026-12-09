# Módulo 02 — Tareas de SQL intermedio

Ejercicios sobre los datos reales de la tienda (`tienda.db`, creada por `ejemplos/01_crear_tienda.py` del módulo 01: 20 clientes, 15 productos, 60 ventas). Cada tarea indica su **criterio de aceptación** con cifras reales para que compares tu resultado. Las soluciones comentadas están en `practica/soluciones/modulo02/` y puedes ejecutarlas todas con `python3 practica/soluciones/modulo02/verificar_modulo02.py` (cada solución corre sobre una copia temporal de la base, así que tus datos no se alteran).

## Tarea 1 — Reporte con INNER JOIN de tres tablas

Escribe un listado que muestre, para cada venta: el **nombre del cliente**, el **nombre del producto**, la **cantidad** y el **total**, ordenado por fecha (y desempata por `id_venta`). Usa alias (`ventas v`, `clientes c`, `productos p`) y una sola consulta.

**Criterio de aceptación:** devuelve exactamente **60 filas**; la primera es la venta del 2025-01-01 (cliente `Bruno Castro`, producto `Termo acero`) y los nombres de las columnas son exactamente `cliente`, `producto`, `cantidad`, `total`, `fecha`.

## Tarea 2 — LEFT JOIN: quién no compra

Muestra los clientes que **no tienen ninguna venta**, con su id, nombre y ciudad. Pista: `LEFT JOIN` + condición `IS NULL`.

**Criterio de aceptación:** devuelve exactamente 2 filas: `Andres Silva` y `Camila Reyes`.

## Tarea 3 — GROUP BY: informe por categoría

Calcula, para cada categoría de producto, el **número de ventas** y el **ingreso total** (suma de `total`), ordenado por ingresos descendente. Redondea los ingresos a 2 decimales.

**Criterio de aceptación:** devuelve 4 filas, en este orden: `Juguetes | 27 | 39877.16`, `Libros | 16 | 18558.49`, `Electronica | 6 | 11491.31`, `Hogar | 11 | 10240.87`.

## Tarea 4 — HAVING: filtrar grupos

A partir del informe por ciudad del cliente (ventas e ingresos agrupados por `ciudad`), devuelve solo las ciudades con **7 ventas o más**, ordenadas por número de ventas descendente.

**Criterio de aceptación:** devuelve 5 filas: `Santiago | 14`, `Lima | 12`, `Quito | 10`, `Buenos Aires | 8`, `Guadalajara | 7`.

## Tarea 5 — Top-N: los 5 productos que más ingresos generaron

Agrupa las ventas por producto y muestra el nombre del producto, el número de ventas y el ingreso total, quedándote solo con los **5 primeros por ingresos**.

**Criterio de aceptación:** devuelve 5 filas y la primera es `Manual de Python` con 10 ventas e ingresos de 19429.37; los otros cuatro (en cualquier orden dentro del top) son `Novela historica`, `Auriculares BT`, `Balon profesional` y `Lampara LED`.

## Tarea 6 — Subconsulta: grandes clientes

Muestra el nombre y el **gasto total** de los clientes cuyo gasto acumulado supera el **ticket promedio de todas las ventas** (calculado con una subconsulta: `(SELECT AVG(total) FROM ventas)`, que vale 1336.13). No escribas el número a mano: debe salir de la subconsulta.

**Criterio de aceptación:** devuelve **14 filas**; los tres mayores son `Bruno Castro` (10051.30), `Luis Gomez` (9970.10) y `Jorge Ramos` (7353.29).

## Tarea 7 — Vista: resumen reutilizable

Crea una vista llamada `resumen_clientes` que, por cada cliente (incluidos los que nunca compraron), muestre su id, nombre, ciudad, número de compras (`COUNT`) y gasto total, donde el gasto de quien no compró sea **0 y no NULL** (usa `COALESCE(SUM(v.total), 0)`; el JOIN debe ser LEFT). Después consulta la vista para listar los clientes con **cero compras**.

**Criterio de aceptación:** la vista tiene 20 filas; la consulta sobre ella devuelve 2 clientes con `n_compras = 0` y `gasto = 0` (`Andres Silva` y `Camila Reyes`); si ejecutas `CREATE VIEW` dos veces sin antes hacer `DROP VIEW`, el motor debe avisar de que ya existe.

## Tarea 8 — Transacción: registrar una venta de forma atómica

Registra una venta nueva **dentro de una transacción**: `BEGIN`, insertar la venta (cliente 14 `Bruno Castro`, producto 1 `Teclado mecanico`, cantidad 2, fecha de hoy, total calculado como `cantidad * precio` del producto), descontar 2 unidades del stock de ese producto y `COMMIT`. Después, en la misma sesión, intenta lo mismo con **cantidad 0** y comprueba que el `CHECK (cantidad > 0)` de la tabla rechaza el INSERT; como el error ocurre dentro de la transacción, ejecuta `ROLLBACK` y verifica que no quedó ninguna fila extra ni cambio de stock.

**Criterio de aceptación:** tras el primer bloque, `ventas` tiene **61 filas** y el stock de `Teclado mecanico` vale **15** (17 - 2); tras el intento con cantidad 0 y el ROLLBACK, la tabla `ventas` sigue en 61 filas y el stock en 15.
