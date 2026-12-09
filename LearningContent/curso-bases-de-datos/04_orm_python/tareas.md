# Tareas del Módulo 04 — ORM en Python con SQLAlchemy

Ejecuta primero `python3 -I ejemplos/orm_modelos.py` para crear `tienda_orm.db` con los datos migrados de los CSV (20 clientes, 15 productos, 60 ventas). Todas las tareas se resuelven con SQLAlchemy 2.x salvo la tarea 7. Guarda cada tarea como un script independiente; en `practica/soluciones/modulo04/` tienes una solución propuesta por ejercicio (súmate a comparar después de intentarlo por tu cuenta).

## Tarea 1 — Alta y validación de productos (fácil)
Crea un script que inserte 3 productos nuevos en `tienda_orm.db` con los campos `nombre`, `categoria`, `precio` y `stock`. Antes de insertar, valida con Python: el precio no puede ser negativo y el stock debe ser un entero >= 0. Si un producto no pasa la validación, no se inserta y se avisa por pantalla. Al final muestra los 3 productos insertados usando `session.get`.

**Criterios:** usa `Session` con bloque `with`; valida antes de `session.add`; no inserta nada si la validación falla; cierra la sesión correctamente.

## Tarea 2 — Búsqueda flexible de clientes (fácil)
Pide un texto al usuario y lista los clientes cuyo nombre O ciudad O email contenga ese texto (sin distinguir mayúsculas: usa `ilike`). Muestra id, nombre, ciudad y email. Si no hay coincidencias, escribe "Sin coincidencias".

**Criterios:** consulta construida con `select(Cliente).where(...)` y operadores `ilike` combinados con `|` (o) en vez de varias consultas; maneja la entrada vacía volviendo a preguntar.

## Tarea 3 — Actualizar stock tras una venta (media)
Implementa una función `registrar_venta(session, id_cliente, id_producto, cantidad)` que: (1) compruebe que el cliente y el producto existen, (2) compruebe que hay stock suficiente, (3) descuentre el stock del producto, (4) cree la venta con `total = precio * cantidad`. Si falla cualquiera de las comprobaciones, haz `session.rollback()` y devuelve un mensaje de error claro (no dejes el stock descontado).

**Criterios:** la operación es atómica (todo o nada); los errores de negocio son mensajes en español, no tracebacks; el total se calcula con el precio real del producto.

## Tarea 4 — Reporte por categoría con agregaciones (media)
Muestra por pantalla, ordenado de mayor a menor facturación: categoría, número de ventas, unidades vendidas y total facturado (JOIN entre `Venta` y `Producto` + `GROUP BY` + `SUM`). Debajo, la categoría con menos ventas usando una consulta aparte con `ORDER BY ... LIMIT 1` en versión ORM (`stmt.limit(1)`).

**Criterios:** usa `func.count` y `func.sum`; no procesa los totales en Python salvo para imprimir; el resultado debe coincidir con la misma consulta escrita en SQL puro.

## Tarea 5 — Clientes sin compras (media)
Usa un LEFT JOIN (`.outerjoin`) para listar los clientes que no tienen ninguna venta, con una consulta sola. Después, para uno de esos clientes, demuestra la otra dirección: inserta una venta suya y comprueba que deja de aparecer en la lista.

**Criterios:** una única consulta con `outerjoin` + `where(Venta.id_venta.is_(None))` (o equivalente); tras insertar la venta, el cliente ya no sale en la lista.

## Tarea 6 — Relación N:M propia: estudiantes y cursos (difícil)
Crea una base nueva `escuela.db` con los modelos `Estudiante`, `Curso` y la tabla intermedia `Inscripcion` que además guarde `nota` (float) y `fecha`. Inserta 4 estudiantes, 3 cursos e inscripción de al menos 5 parejas con notas. Consulta: (a) los cursos de un estudiante con su nota, (b) la nota media por curso con JOIN + GROUP BY.

**Criterios:** la tabla intermedia es un modelo con clave primaria compuesta; la nota media sale de la base de datos (`func.avg`), no calculada a mano en Python; navegación bidireccional demostrada.

## Tarea 7 — SQL puro vs ORM en paralelo (difícil)
Elige una consulta analítica (por ejemplo: gasto medio por ciudad, ordenado). Escríbela dos veces dentro del mismo script: con `sqlite3` y SQL en crudo, y con SQLAlchemy (`session.execute(select(...))`). Ejecuta ambas sobre `tienda_orm.db`, comprueba que devuelven exactamente las mismas filas (compara las listas con `==`) e imprime una conclusión. Envuelve el SQL en crudo con `text()`.

**Criterios:** ambas versiones parametrizadas si hay valores variables; la comparación se hace en código (no "a ojo"); el script imprime el número de filas de cada versión y si son idénticas.
