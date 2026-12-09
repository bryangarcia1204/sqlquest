# Tareas del Módulo 05 — PDO y Eloquent en PHP

Necesitas PHP 8 con `pdo_sqlite` (incluido de fábrica) y, para las tareas de Eloquent, Composer. Los ejemplos de `ejemplos/` y las soluciones usan los datos reales del curso (`practica/datos/`: 20 clientes, 15 productos, 60 ventas). El código PHP está revisado a mano; en este entorno no hay intérprete de PHP, así que compáralo con la documentación si algo difiere en tu versión.

## Tarea 1 — CRUD de clientes con PDO (fácil)
Escribe `pdo_clientes.php`: un menú de consola (crear, listar, buscar por ciudad, actualizar, borrar) sobre una tabla `clientes` en SQLite, cargando los datos de `clientes.csv` la primera vez. Usa siempre consultas preparadas con marcadores `:nombre`.

**Criterios:** `ERRMODE_EXCEPTION` y `FETCH_ASSOC` en la conexión; ninguna concatenación de valores dentro del SQL; confirma el borrado antes de ejecutarlo; cierra la conexión al salir.

## Tarea 2 — Validación de datos en la API (fácil)
Parte de `pdo_ventas_api.php` y añade al POST la validación de estos casos: nombre con más de 150 caracteres (422), precio negativo o no numérico (422), stock decimal (422) y JSON mal formado (400). Compruébalo con curl.

**Criterios:** cada caso devuelve el código HTTP correcto y un mensaje de error claro en JSON; ningún error llega como excepción sin capturar; los errores internos de la BD devuelven 500 genérico sin el mensaje crudo.

## Tarea 3 — Ventas por cliente con PDO (media)
Consulta con JOIN: dado un id de cliente, muestra sus ventas (producto, cantidad, total) y el total acumulado. El id llega por línea de comandos (`$argv[1]`); si no llega o no es entero, muestra el uso correcto y termina con código distinto de 0.

**Criterios:** un único JOIN en SQL; el id se pasa como parámetro `:id`; maneja el caso "cliente inexistente" con un mensaje amable.

## Tarea 4 — Reporte por ciudad con Eloquent (media)
Script standalone con `illuminate/database` que muestre por ciudad: número de clientes, número de ventas y gasto total, ordenado por gasto descendente, usando el query builder de Eloquent (`join`, `selectRaw`, `groupBy`, `orderByRaw`).

**Criterios:** las agregaciones las calcula la base de datos; el script funciona sobre la base que crea `eloquent_crud.php` (o crea la suya con la misma migración); imprime una tabla alineada.

## Tarea 5 — Relación hasMany/belongsTo (media)
Amplía `eloquent_crud.php` con el modelo `Producto` (tabla `productos`, cargada desde `productos.csv`) y la relación `Venta belongsTo Producto`. Muestra para un cliente cada venta con el nombre del producto usando solo navegación de relaciones (sin JOIN manual), y calcula su gasto total con `sum()`.

**Criterios:** relaciones declaradas en ambos modelos; ninguna consulta JOIN escrita a mano para el listado; el total coincide con la suma de los `total` de sus ventas.

## Tarea 6 — Transacción de transferencia de stock (difícil)
Con PDO y `beginTransaction()`: mueve N unidades de stock del producto A al producto B en una sola transacción. Si A no tiene stock suficiente, haz `rollBack()` y avisa. Prueba primero un caso que funciona y luego uno que falla, mostrando que el stock queda intacto tras el fallo.

**Criterios:** `beginTransaction` + `commit` + `rollBack` usados correctamente; ninguna escritura parcial queda en la base tras el fallo; usa `rowCount()` o relectura para verificar.

## Tarea 7 — Doctrine DBAL: consulta preparada (difícil)
Instala `doctrine/dbal` con Composer y escribe un script que, con el query builder de DBAL, liste los productos de una categoría dada y los ordene por precio descendente. Hazlo también con PDO en el mismo script y compara el número de filas de ambas versiones.

**Criterios:** `setParameter` en vez de interpolar valores; el script imprime ambas salidas y si son idénticas; funcionar con SQLite sin configuración adicional.
