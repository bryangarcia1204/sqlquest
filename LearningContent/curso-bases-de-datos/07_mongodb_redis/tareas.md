# Tareas del Módulo 07 — MongoDB y Redis

Puedes resolver todas las tareas en modo simulado (los ejemplos funcionan sin servidor) y, si dispones de MongoDB y Redis instalados, repítelas sobre los servidores reales con pymongo y redis-py. Las soluciones están en `practica/soluciones/modulo07/`.

## Tarea 1 — CRUD de empleados en MongoDB (fácil)
Usando `mongodb_pymongo.py` como base (real o simulado), escribe un script que: inserte un empleado nuevo con 2 habilidades y 1 proyecto, lo actualice (sube el salario en 200 con el valor leído), lo consulte con proyección (solo nombre y salario) y por último lo borre. Imprime el resultado de cada paso.

**Criterios:** usa `insert_one`, `update_one` con `$set`, `find_one` con proyección y `delete_one`; el documento insertado sigue la estructura de `empleados.json` (mismas claves, `activo` booleano).

## Tarea 2 — Agregación "ranking de habilidades" (media)
Construye un pipeline que calcule cuántos empleados activos tienen cada habilidad y devuelva el top 3 ordenado por frecuencia descendente. Compara el resultado con la misma consulta escrita en mongosh (`mongo_queries.js`).

**Criterios:** usa `$unwind` + `$match` + `$group` + `$sort` + `$limit` en ese orden lógico; el resultado coincide entre modo real y simulado; explica en un comentario qué etapa hace el papel de WHERE y cuál de GROUP BY.

## Tarea 3 — Consulta analítica de proyectos (media)
Con el array anidado `proyectos` (cada uno con `nombre` y `horas`), calcula con un pipeline el total de horas por empleado y muestra los 5 empleados con más horas. Luego calcula el total de horas por nombre de proyecto (agrupando entre todos los empleados).

**Criterios:** dos pipelines distintos usando `$unwind` sobre `proyectos`; la suma sale de `$sum` en la base, no calculada en Python; resultados ordenados correctamente.

## Tarea 4 — Índices y su efecto (media)
En MongoDB real (o analíticamente en el simulado): crea el índice `{departamento: 1}` y compara el plan de ejecución (`explain("executionStatus")`) de un `find` por departamento antes y después de crearlo. Anota la diferencia (COLLSCAN frente a IXSCAN). En el modo simulado, explica qué estructura de datos usarías para emular el índice y qué tipo de consultas aceleraría.

**Criterios:** el índice está creado y el explain se guarda/pega en la respuesta; se identifica COLLSCAN vs IXSCAN; la explicación menciona el coste de mantener índices en escrituras.

## Tarea 5 — Caché con TTL para una consulta SQL (media-difícil)
Combina los mundos: escribe un script que consulte los productos de `productos.csv` (migrados a SQLite con SQL puro) y los guarde en Redis como JSON con TTL de 30 segundos (en modo simulado, usa `redis_cache.py` como cliente). La función `obtener_productos()` debe: comprobar el caché, devolverlo si existe (hit) y solo si no, consultar SQLite, guardarlo y devolverlo (miss). Imprime cuántas veces tocó SQLite y cuántas el caché en una secuencia de 5 llamadas.

**Criterios:** patrón check-then-set correcto; la primera llamada es miss y las 4 siguientes hit; el JSON se serializa/deserializa con el módulo `json`; TTL visible con `ttl()`.

## Tarea 6 — Leaderboard de ventas con sorted set (difícil)
Crea un leaderboard de vendedores a partir de `ventas.csv`: por cada cliente suma el total de sus compras y regsítalo en un sorted set (cliente -> total). Muestra el top 5 con `ZREVRANGE ... WITHSCORES`, la posición exacta de un cliente con `ZRANK`, y simula una venta nueva que sube la puntuación de un cliente con `ZINCRBY`, comprobando que el ranking cambia.

**Criterios:** las puntuaciones salen de los datos reales de ventas.csv (suma por cliente); se demuestran ZADD/ZREVRANGE/ZRANK/ZINCRBY; tras el ZINCRBY el ranking refleja el cambio; funciona tanto en modo real como simulado.
