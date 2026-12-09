# Módulo 07 — Bases de datos NoSQL: MongoDB y Redis

## Recordatorio rápido de lo que ya sabes

Hasta ahora has trabajado con bases de datos relacionales: tablas con esquema fijo, filas y columnas, claves foráneas (módulo 03), SQL y ORM (módulos 04 y 05) y su seguridad (módulo 06). Todo eso es el modelo relacional, y sigue siendo el caballo de trabajo de la mayoría de sistemas. Pero no es el único modelo: desde finales de los 2000 existe un ecosistema de **bases de datos NoSQL** ("not only SQL") que resuelve necesidades concretas donde las tablas no son la forma más natural de guardar los datos. Este módulo cubre las dos que verás en casi cualquier empresa: **MongoDB** (documentos) y **Redis** (clave-valor).

## Conceptos NoSQL básicos

NoSQL no es una tecnología única, sino varias familias con modelos distintos:

- **Documentales** (MongoDB, CouchDB): guardan "documentos" tipo JSON con estructura flexible, agrupados en colecciones.
- **Clave-valor** (Redis, DynamoDB): un diccionario gigante y rapidísimo de parejas clave-valor.
- **Columnas anchas** (Cassandra, HBase): tablas enormes orientadas a escritura masiva y análisis.
- **Grafos** (Neo4j): nodos y relaciones, para redes sociales y recomendaciones.

Características comunes: esquema flexible (no hay que definir todas las columnas de antemano), escalado horizontal pensado para repartir datos entre varios servidores (sharding), y una filosofía distinta de la consistencia: muchos sistemas NoSQL priorizan disponibilidad y velocidad sobre la garantía relacional ACID de cada transacción (el compromiso entre propiedades que resume el teorema CAP). Eso no significa que sean "peores": significa que se eligen para el problema adecuado.

## MongoDB: documentos BSON y colecciones

En MongoDB, en lugar de tablas hay **colecciones**, y en lugar de filas hay **documentos BSON** (JSON binario: el mismo JSON de siempre pero guardado de forma compacta y con tipos extra como fechas enteras y decimales). Un documento puede anidar arrays y objetos, lo que cambia la forma de modelar: los datos que en SQL repartirías en varias tablas con claves foráneas pueden vivir juntos en un documento.

Un ejemplo con los empleados del curso (`practica/datos/empleados.json`, 30 documentos con `id_empleado`, `nombre`, `departamento`, `salario`, `habilidades`, `proyectos`, `activo`):

```json
{
  "id_empleado": 1,
  "nombre": "Lucia Pared R.",
  "departamento": "Finanzas",
  "salario": 3974,
  "habilidades": ["Redis", "Excel"],
  "proyectos": [{"nombre": "Proyecto-1", "horas": 113}],
  "activo": true
}
```

Fíjate: `habilidades` es un array de textos y `proyectos` un array de objetos anidados. En SQL esto serían dos tablas extra (empleados_habilidades y empleados_proyectos, como en la normalización del módulo 03); en MongoDB va dentro del documento. Regla práctica de modelado en MongoDB: lo que se lee **junto** se guarda **junto**.

### Instalación y mongosh

1. Instala MongoDB Community Server desde mongodb.com/try (o `docker run -d -p 27017:27017 mongo:7`).
2. Arranca el servicio (`mongod` o el servicio del sistema).
3. Conecta con la consola oficial: `mongosh "mongodb://localhost:27017"`.
4. Dentro de mongosh, crea la base y la colección: `use curso` y luego inserta un documento con `db.empleados.insertOne({...})`.

Comandos útiles de mongosh: `show dbs`, `show collections`, `db.empleados.find()`, `db.empleados.find().pretty()`, `db.empleados.countDocuments()`.

### CRUD en MongoDB

| SQL | MongoDB (mongosh) |
| --- | --- |
| INSERT INTO empleados ... | `db.empleados.insertOne({...})` / `insertMany([...])` |
| SELECT * FROM empleados WHERE salario > 3000 | `db.empleados.find({salario: {$gt: 3000}})` |
| SELECT nombre FROM empleados | `db.empleados.find({}, {nombre: 1, _id: 0})` (proyección) |
| UPDATE empleados SET activo=false WHERE ... | `db.empleados.updateOne({...}, {$set: {activo: false}})` |
| DELETE FROM empleados WHERE ... | `db.empleados.deleteOne({...})` |

Operadores de filtro que usarás a diario: `$gt` (mayor), `$gte`, `$lt`, `$in` (en lista), `$ne` (distinto), `$and`/`$or`, y para arrays `$all` (contiene todos) o `$size`. Las **proyecciones** (`{campo: 1}`) equivalen a seleccionar columnas.

### Agregaciones: el GROUP BY de MongoDB

El pipeline de agregación procesa documentos en etapas, como una cinta transportadora. El equivalente a "salario medio por departamento, solo departamentos con media mayor que 3000, ordenado":

```javascript
db.empleados.aggregate([
  { $match: { activo: true } },                          // WHERE
  { $group: { _id: "$departamento",                      // GROUP BY
              media: { $avg: "$salario" },
              n: { $sum: 1 } } },
  { $match: { media: { $gt: 3000 } } },                  // HAVING
  { $sort: { media: -1 } }                               // ORDER BY
])
```

Etapas que verás en los ejemplos: `$match` (filtra), `$group` (agrega), `$sort` (ordena), `$project` (modela la salida), `$limit` y `$unwind` (expande arrays para poder agrupar por cada elemento, por ejemplo por cada habilidad).

### Índices en MongoDB

Como en SQL, un índice acelera las búsquedas a cambio de espacio y de escritura algo más lenta:

```javascript
db.empleados.createIndex({departamento: 1})     // índice simple ascendente
db.empleados.createIndex({salario: -1})         // descendente
db.empleados.find({departamento: "IT"}).explain("executionStatus")  // comprueba si usa el índice
```

### pymongo: MongoDB desde Python

```bash
pip install pymongo
```

```python
from pymongo import MongoClient
client = MongoClient("mongodb://localhost:27017")
col = client["curso"]["empleados"]

col.insert_many(documentos)                       # INSERT
col.find({"salario": {"$gt": 3000}}, {"_id": 0, "nombre": 1})   # SELECT con WHERE y proyección
col.update_one({"id_empleado": 1}, {"$set": {"activo": False}}) # UPDATE
col.delete_one({"id_empleado": 30})                             # DELETE
col.aggregate([...])                              # pipeline de agregación
```

El script `ejemplos/mongodb_pymongo.py` usa pymongo si está instalado y hay servidor; si no, ejecuta un **modo simulado** en Python puro que emula `find`, filtros, proyecciones y agregaciones `$match/$group/$sort` sobre `empleados.json`, para que veas el comportamiento sin instalar nada.

## Redis: clave-valor en memoria

**Redis** es otra cosa: una base de datos **en memoria** de parejas clave-valor, con operaciones atómicas de microsegundos. No compite con MongoDB ni con SQL: resuelve problemas distintos. Instalación:

1. Instala Redis (redis.io/download) o `docker run -d -p 6379:6379 redis:7`.
2. Conecta con la consola: `redis-cli`.
3. Prueba: `SET saludo "hola"`, `GET saludo`, `DEL saludo`.

### Tipos de datos de Redis

| Tipo | Comandos | Ejemplo de uso |
| --- | --- | --- |
| String | `SET`, `GET`, `INCR`, `EXPIRE` | contador de visitas, caché de una página |
| Hash | `HSET`, `HGET`, `HGETALL` | sesión de usuario: campo-valor |
| List | `LPUSH`, `RPOP`, `LRANGE` | cola de tareas pendientes |
| Set | `SADD`, `SISMEMBER`, `SMEMBERS` | etiquetas, usuarios que dieron like |
| Sorted set | `ZADD`, `ZREVRANGE`, `ZRANK` | **leaderboard** puntuado: los top-10 en O(log n) |

El sorted set es el tipo estrella para clasificaciones. Un leaderboard de un juego:

```text
ZADD leaderboard 9500 "ana"        # puntuación -> miembro
ZADD leaderboard 12000 "luis"
ZADD leaderboard 8800 "maria"
ZREVRANGE leaderboard 0 9 WITHSCORES   # top 10, de mayor a menor
ZRANK leaderboard "ana"                # posición (0 = primero desde abajo)
```

### TTL y expiración

Toda clave puede tener tiempo de vida, lo que convierte a Redis en un caché que se limpia solo:

```text
SET sesion:123 "datos-de-sesion" EX 3600    # expira en 1 hora
TTL sesion:123                              # segundos restantes
```

### Casos de uso típicos

- **Caché**: guardas el resultado de una consulta SQL cara con TTL de 60 segundos; las siguientes peticiones leen de Redis en microsegundos (el script `redis_cache.py` implementa exactamente este patrón).
- **Sesiones**: sesión de usuario en un hash con expiración automática.
- **Colas**: listas con productor (`LPUSH`) y consumidor (`RPOP`) para trabajos en segundo plano.
- **Contadores y rankings**: `INCR` para visitas, sorted set para leaderboards.

### redis-py

```bash
pip install redis
```

```python
import redis
r = redis.Redis(host="localhost", port=6379, decode_responses=True)
r.set("saludo", "hola", ex=60)
print(r.get("saludo"))
r.zadd("leaderboard", {"ana": 9500, "luis": 12000})
print(r.zrevrange("leaderboard", 0, 9, withscores=True))
```

`ejemplos/redis_cache.py` implementa el patrón caché con redis-py y, si Redis no está instalado, un fallback simulado en memoria con la misma interfaz, para que el alumno vea el patrón sin servidor.

## ¿MongoDB, Redis o SQL? Tabla de decisión

| Necesidad | Mejor opción | Por qué |
| --- | --- | --- |
| Datos con relaciones fuertes: facturas, clientes, contabilidad | SQL (PostgreSQL, MySQL) | integridad referencial, transacciones ACID, JOIN |
| Informes y analítica con agregaciones complejas | SQL | GROUP BY, ventanas, CTE maduros |
| Documentos flexibles que cambian de forma: catálogos, perfiles, CMS | MongoDB | documentos anidados sin migraciones de esquema |
| Datos que se leen juntos y se guardan juntos | MongoDB | evita JOINs leyendo un documento |
| Caché de consultas, sesiones, colas, contadores, rankings | Redis | microsegundos, TTL, tipos específicos |
| Leaderboards y estadísticas en tiempo real | Redis | sorted sets con rankings atómicos |
| Varios modelos en un mismo sistema | combinación | la norma en la práctica: SQL como sistema de registro, MongoDB para documentos, Redis como capa de velocidad |

La lección final: NoSQL no sustituye a SQL, se suma. Un sistema real suele tener una base relacional como fuente de verdad, MongoDB para dominios de documentos, y Redis delante para acelerar.

## Los ejemplos de este módulo

En `ejemplos/`:

- **`mongodb_pymongo.py`**: carga los 30 empleados de `practica/datos/empleados.json`, y demuestra CRUD, filtros, proyecciones y agregaciones. Con pymongo + servidor MongoDB usa el cliente real; sin él, ejecuta el modo simulado con Python puro. Se autodetecta al arrancar.
- **`redis_cache.py`**: patrón caché (primera consulta lenta -> guardamos en caché con TTL -> siguientes consultas instantáneas) y un mini leaderboard, con redis-py si hay servidor, o en modo simulado en memoria.
- **`mongo_queries.js`**: consultas comentadas listas para pegar en mongosh.
- **`redis_commands.txt`**: comandos de redis-cli comentados para practicar.

Las 6 tareas están en `tareas.md`, con soluciones en `practica/soluciones/modulo07/`.
