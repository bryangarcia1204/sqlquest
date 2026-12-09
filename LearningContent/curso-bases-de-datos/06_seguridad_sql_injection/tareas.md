# Tareas del Módulo 06 — Inyección SQL y defensas

Todas las tareas usan material de laboratorio local (bases SQLite que los propios scripts crean). Los payloads que practiques solo son válidos ahí; usarlos contra sistemas que no controlas es ilegal. Las soluciones están en `practica/soluciones/modulo06/`.

## Tarea 1 — Auditoría del código vulnerable (fácil)
Abre `ejemplos/vulnerable.py` y `ejemplos/vulnerable.php` y escribe una lista numerada de TODOS los agujeros de seguridad que encuentres, con: (a) la línea o función implicada, (b) qué permitiría hacer al atacante, (c) qué defensa lo corrige. Compárala con los comentarios "AGUJERO" del código: deberías encontrarlos todos y al menos uno más (pista: mira qué pasa con los mensajes de error y con las claves débiles).

**Criterios:** la lista cubre concatenación en SQL, claves en claro, mensajes de error crudos y claves débiles; para cada agujero se nombra la defensa concreta del README.

## Tarea 2 — Convertir vulnerable.py en seguro con tests (fácil)
Escribe `mi_seguro.py` con una función `login(conn, usuario, clave)` que: (1) valide la entrada (longitud y caracteres prohibidos con `validar_patron_busqueda` de `validar_entrada.py`), (2) use prepared statements, (3) compare contra hash scrypt. Añade al menos 6 casos de prueba automatizados: login correcto, clave errónea, usuario inexistente, payload `' OR '1'='1`, payload con UNION, y entrada vacía.

**Criterios:** ningún dato viaja dentro del SQL; los tests se ejecutan solos al lanzar el script; los payloads no autentican ni revelan si el usuario existe (mismo mensaje en todos los fallos).

## Tarea 3 — Ampliar el laboratorio blind (media)
Parte de `laboratorio_inyeccion.py` y añade un modo 5) "ataque blind automatizado": un bucle que, usando SOLO la función `login_vulnerable` y su respuesta sí/no, adivine: (a) cuántos usuarios hay, y (b) el nombre del primer usuario, carácter a carácter con `substr()`. El objetivo didáctico es entender por qué "no se ve nada" no es protección. Documenta en un comentario cuántas consultas necesitó cada adivinanza.

**Criterios:** el bucle usa solo respuestas booleanas; con 3 usuarios adivina el 3 y el nombre; el comentario explica el coste en consultas.

## Tarea 4 — Validador de ORDER BY seguro (media)
Escribe un script que muestre productos de `productos.csv` (migrados a SQLite) ordenados por una columna y dirección que llegan como texto del usuario. Usa `columna_segura()` y `direccion_segura()` de `validar_entrada.py` para convertirlos en SQL seguro. Demuestra: orden correcto, payload `"precio; DROP TABLE productos"` rechazado con mensaje claro, y la tabla intacta después.

**Criterios:** nombres de columna y ASC/DESC solo desde listas blancas; el payload no destruye la tabla (y también habría sobrevivido con prepared statements, explícalo en un comentario); errores con mensaje útil, no traceback.

## Tarea 5 — Usuario de mínimo privilegio (media)
Escribe un documento `usuario_minimo.md` (o tu propia versión de la solución) con las sentencias SQL exactas para: crear el usuario `banco_app` en MySQL y en PostgreSQL con solo SELECT/INSERT/UPDATE/DELETE sobre el esquema del banco (sucursales, clientes_banco, cuentas, transacciones, prestamos), revocar todo lo demás, y verificar sus permisos (`SHOW GRANTS` / `\dp`). Responde además: ¿por qué la aplicación NUNCA debe usar el usuario root/postgres, aunque sea más cómodo?

**Criterios:** sentencias ejecutables y correctas para ambos motores; incluye CREATE ROLE/USER, GRANT, y la comprobación; la respuesta justifica el riesgo (inyección con permisos de escritura = borra o crea tablas; con FILE/ADMIN puede llegar al sistema).

## Tarea 6 — Migrar la tienda a hashing (difícil)
Partiendo de `clientes.csv` (o de la tabla de usuarios del laboratorio), escribe un script de "migración de seguridad" que: (1) cree una tabla `usuarios` con columnas sal y hash, (2) inserte 5 usuarios con claves hasheadas con scrypt y sal única por usuario, (3) incluya una función `cambiar_clave(usuario, clave_nueva)` que re-hashee con sal nueva, y (4) un test que verifique que la clave antigua ya no funciona y la nueva sí. Explica en un comentario por qué la sal debe ser distinta para cada usuario (pista: tablas rainbow).

**Criterios:** nunca guarda texto claro; sal aleatoria y distinta por usuario; el test automatizado demuestra el cambio de clave; usa una función de hash lenta (scrypt/bcrypt/argon2), no MD5/SHA1.
