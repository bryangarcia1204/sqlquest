# 06 · Redis: la cámara acorazada

Redis guarda **claves** con un valor en memoria, rapidísimo. No hay tablas ni SQL: cada comando trabaja sobre
un **tipo de dato** (string, hash, list, set, zset, stream). Se usa para caché, sesiones, colas, rankings,
contadores y bloqueos. Lo juegas en el contenedor `sqlquest-redis`, en la base lógica **1**.

## Consejos para empezar

- Conéctate: `redis-cli -h 127.0.0.1 -p 56379 -n 1` y comprueba con `PING` (→ `PONG`).
- **Pregunta el tipo antes de usar una clave**: `TYPE cliente:1001:perfil`. Usar un comando de otro tipo da
  `WRONGTYPE` (el linter te avisa antes de ejecutar).
- **Nombres con dos puntos**: `entidad:id:atributo` (`cliente:1001:email`). Es el contrato del equipo.
- **Todo lo temporal lleva caducidad**: `SET sesion:abc 1001 EX 1800` o `EXPIRE clave segundos`; `TTL clave`
  te dice cuánto le queda (−1 sin caducidad, −2 no existe).
- **No uses `KEYS *` en producción**: bloquea el servidor. Recorre con `SCAN 0 MATCH patron COUNT 100`.
- Redis devuelve **texto**: un contador `"6"` hay que convertirlo para operar en tu programa.

## Comandos por tipo

| Tipo | Comandos clave | Para qué |
|---|---|---|
| string | `SET`, `GET`, `INCR`, `INCRBY`, `SETEX`, `MSET` | Valores, contadores atómicos, caché |
| hash | `HSET`, `HGET`, `HGETALL`, `HINCRBY`, `HDEL` | Objetos (perfil de cliente) |
| list | `LPUSH`, `RPUSH`, `LPOP`, `RPOP`, `LRANGE`, `LMOVE` | Colas de trabajo (FIFO con LPUSH+RPOP) |
| set | `SADD`, `SMEMBERS`, `SISMEMBER`, `SINTER`, `SCARD` | Etiquetas, visitantes únicos |
| zset | `ZADD`, `ZRANGE … REV WITHSCORES`, `ZINCRBY`, `ZRANGEBYSCORE` | Rankings, eventos por fecha |
| stream | `XADD`, `XRANGE`, `XREAD`, `XLEN` | Registro de eventos |
| claves | `TYPE`, `EXISTS`, `DEL`, `RENAME`, `EXPIRE`, `TTL`, `SCAN` | Gestión |
| lotes | `MULTI` … `EXEC`, `WATCH` | Varios comandos sin que nadie se cuele |

Todos están en el panel **⌨ COMANDOS REDIS** (archivadores por tipo): arrástralos o tócalos para ver su guía.

## Patrones que aprenderás

Cache-aside (leer de Redis y, si no está, de la base), sesiones con TTL deslizante, **rate limiting** con
`INCR` + `EXPIRE`, **claves de idempotencia** (ningún cobro dos veces), **locks** con `SET clave valor NX PX ms`,
colas fiables con `LMOVE`, streams, pub/sub, persistencia RDB/AOF, *eviction* cuando se acaba la memoria y la
gran pregunta: ¿quién es la fuente de verdad, Redis o la base?

## Errores típicos

| Error | Causa | Arreglo |
|---|---|---|
| `WRONGTYPE` | Comando de otro tipo | `TYPE clave` y usa el comando de su tipo |
| `(nil)` | La clave no existe o caducó | `EXISTS`, `TTL`; revisa el nombre |
| `SET` borra la caducidad | `SET` sobre una clave con TTL | `SET … KEEPTTL` o vuelve a poner `EXPIRE` |
| Dentro de `MULTI` todo responde `QUEUED` | Los comandos esperan al `EXEC` | Lee los resultados del `EXEC` |

## En la cámara acorazada

Cada clave es una **caja de seguridad** con una etiqueta de color según su tipo (el mismo color que usa el editor).
Los **guardias** abren las cajas que ordenas y llevan la respuesta a la **ventanilla de entrega**; las claves que
caducan van al **horno de expiración**. La **jefa de la cámara** te explica cada misión.
