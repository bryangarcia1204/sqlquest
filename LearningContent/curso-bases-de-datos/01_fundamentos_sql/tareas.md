# Módulo 01 — Tareas de fundamentos de SQL

Todas las tareas usan los datos reales de la tienda (20 clientes, 15 productos, 60 ventas) cargados en `tienda.db` por el script `ejemplos/01_crear_tienda.py`. Ejecuta primero ese script para crear la base de datos; luego resuelve cada tarea escribiendo tu SQL en la consola de SQLite (`sqlite3 practica/tienda.db`) o en un script de Python. Cada tarea indica su **criterio de aceptación**: si tu resultado coincide con él, la tarea está bien resuelta. Las soluciones comentadas están en `practica/soluciones/modulo01/` y puedes comprobarlas ejecutando `python3 practica/soluciones/modulo01/verificar_modulo01.py`.

## Tarea 1 — Tu primera proyección

Muestra el **nombre y la ciudad** de todos los clientes, ordenados alfabéticamente por nombre. No incluyas ninguna columna más.

**Criterio de aceptación:** la consulta devuelve exactamente 20 filas, y la primera fila es `Ana Torres | Bogota`.

## Tarea 2 — Filtrar con WHERE

Muestra el nombre y el precio de los productos que cuestan **más de 500**, ordenados del más caro al más barato.

**Criterio de aceptación:** devuelve exactamente 8 filas; la primera es `Manual de Python | 896.53` y la última `Raqueta tenis | 613.85`.

## Tarea 3 — Ordenar y recortar con ORDER BY y LIMIT

Muestra el nombre, la edad y la ciudad de los **5 clientes más jóvenes** de la tienda.

**Criterio de aceptación:** devuelve 5 filas con las edades 20, 20, 23, 24 y 27 (los dos de 20 años son `Diego Soto` y `Felipe Herrera`; entre ellos el orden es indiferente).

## Tarea 4 — Insertar un producto

Añade a la tabla `productos` un producto nuevo: nombre `Cable USB-C`, categoría `Electronica`, precio `12.50` y stock `100`. No indiques el `id_producto`: deja que la clave primaria se genere sola.

**Criterio de aceptación:** después del INSERT, `SELECT COUNT(*) FROM productos` devuelve **16**, y el producto nuevo aparece con `id_producto = 16`.

## Tarea 5 — Actualizar con UPDATE

El proveedor de la categoría **`Libros`** entregó mercancía nueva: aumenta en **10 unidades** el stock de todos los productos de esa categoría. Recuerda el WHERE, o cambiarás toda la tabla.

**Criterio de aceptación:** la consulta reporta 5 filas afectadas (Teclado mecanico, Balon profesional, Peluche gigante, Silla ergonomica y Termo acero), y el stock de `Teclado mecanico` pasa de 17 a **27** y el de `Balon profesional` de 110 a **120**.

## Tarea 6 — Borrar con DELETE (con cuidado)

La tienda perdió a dos clientes que nunca compraron nada. Escribe primero un `SELECT` que liste los clientes que **no tienen ninguna venta** en la tabla `ventas` (pista: `NOT IN` con una subconsulta sobre `ventas`), comprueba quiénes son y después conviértelo en un `DELETE`.

**Criterio de aceptación:** el SELECT previo muestra exactamente 2 filas (`Andres Silva` y `Camila Reyes`); tras el DELETE, `SELECT COUNT(*) FROM clientes` devuelve **18** y las ventas siguen siendo 60.

## Tarea 7 — Crear una tabla con restricciones

Crea una tabla `resenas` (reseñas de productos) con estas columnas y restricciones: `id_resena` clave primaria entera; `id_producto` entero obligatorio (NOT NULL); `autor` texto obligatorio; `puntuacion` entero obligatorio que solo acepte valores **entre 1 y 5** (CHECK); `comentario` texto opcional; y el par (`id_producto`, `autor`) no se puede repetir (UNIQUE sobre las dos columnas). Inserta después una reseña válida (por ejemplo: producto 1, autora `Ana Torres`, puntuación 4, comentario "Muy resistente") y comprueba que el motor rechaza tres intentos inválidos: una puntuación de 9, la misma autora para el mismo producto, y una reseña sin autor.

**Criterio de aceptación:** el INSERT válido queda guardado (la tabla tiene 1 fila) y cada uno de los tres INSERT inválidos provoca un error del motor (CHECK, UNIQUE y NOT NULL respectivamente), no una fila mala.

## Tarea 8 — Recalcular un importe con UPDATE

En la tabla `ventas`, la columna `total` debe ser siempre `cantidad * precio` del producto vendido. Escribe un único `UPDATE` que recalcule el total de **todas** las ventas usando el precio actual del producto correspondiente (pista: SQLite acepta `UPDATE ... SET total = ... FROM productos WHERE ...`; si prefieres la forma clásica, usa una subconsulta correlacionada en el SET). Antes y después, comprueba con un SELECT cuántas ventas tienen un total distinto de `cantidad * precio`.

**Criterio de aceptación:** antes del UPDATE el SELECT de control devuelve **60 filas** con descuadre (los totales cargados desde el CSV son aproximados y no coinciden con `cantidad * precio`), y después devuelve **0 filas**: ningún total difiere de `cantidad * precio`.
