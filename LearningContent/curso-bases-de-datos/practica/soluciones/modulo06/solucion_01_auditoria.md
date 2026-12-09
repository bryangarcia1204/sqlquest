# Solución Tarea 1 — Auditoría de vulnerable.py y vulnerable.php

Inventario completo de agujeros, con su ubicación, impacto y defensa correctiva.

## 1. SQL concatenado (el agujero principal)
- **Dónde:** `login_vulnerable()` en `vulnerable.py` (f-string) y `login_vulnerable()` en `vulnerable.php` (interpolación de `$usuario` y `$clave` en `$sql`); también `buscar_vulnerable()` en ambos.
- **Impacto:** el atacante cambia la estructura de la consulta. Con `' OR '1'='1' --` entra sin clave; con `UNION SELECT` leería otras tablas; con `;` podría intentar multi-sentencia si el driver lo permitiera.
- **Defensa:** consultas preparadas con marcadores (`?` en sqlite3, `:nombre` en PDO) y valores aparte. Ver `seguro.py` / `seguro.php`, funciones `login_seguro`.

## 2. Contraseñas en texto claro en la base
- **Dónde:** tabla `usuarios`, columna `clave`, en los datos iniciales de ambos scripts.
- **Impacto:** cualquier fuga de la base (dump, backup mal guardado, otra inyección) expone todas las claves, incluidas las que el usuario reutiliza en otros sitios.
- **Defensa:** hash lento con sal (scrypt/bcrypt/argon2) vía `password_hash()` en PHP o `hashlib.scrypt` en Python; comparación con `password_verify()` / recálculo del hash.

## 3. Claves débiles sin política
- **Dónde:** datos de ejemplo (`qwerty`, `admin`).
- **Impacto:** el hash no salva una clave de diccionario: con GPU, `qwerty` cae en segundos incluso hasheado.
- **Defensa:** política de longitud mínima (12+) y verificación contra listas de claves filtradas al crear la cuenta; en el laboratorio las claves débiles solo son aceptables porque la base se borra en cada ejecución.

## 4. Mensajes de error crudos expuestos
- **Dónde:** `login_vulnerable()` en Python imprime el `sqlite3.OperationalError`; en PHP el `catch (PDOException)` hace `echo $e->getMessage()`.
- **Impacto:** el error confirma la inyección y suele revelar motor, tabla y fragmento de consulta: es el primer paso del reconocimiento.
- **Defensa:** el detalle va al log del servidor; al usuario, un mensaje genérico ("Usuario o clave incorrectos").

## 5. Autenticación aceptada con cualquier fila
- **Dónde:** ambos `login_vulnerable` devuelven "aceptado" si la consulta devuelve filas, sin comprobar que la clave coincide de verdad.
- **Impacto:** combina con el payload `' OR '1'='1' --` para impersonar al primer usuario (que aquí es admin).
- **Defensa:** comparar el hash de la clave recibida; no "confiar" en que el WHERE ya lo hizo.

## 6. Comodines y caracteres de control sin filtrar en búsquedas
- **Dónde:** `buscar_vulnerable()` concatena el patrón en el `LIKE`.
- **Impacto:** además de la inyección, el usuario controla los comodines `%` y `_` y puede lanzar búsquedas exhaustivas (enumeración de usuarios).
- **Defensa:** validar el patrón (longitud, caracteres prohibidos) como hace `validar_entrada.py::validar_patron_busqueda`, y pasar el patrón siempre como parámetro.

## 7. Cuenta privilegiada sin diferenciar (agujero extra)
- **Dónde:** la fila `admin` existe y el código no distingue su tratamiento ni limita intentos.
- **Impacto:** sin límite de intentos ni bloqueo, el atacante puede hacer fuerza bruta sobre la cuenta de administración indefinidamente.
- **Defensa:** limitar intentos fallidos por cuenta y por IP, registrar los accesos (como el `logs_accesos.csv` del curso), y preferir cuentas con nombre (no "admin") para administración.

## 8. Sin validación de entrada en el borde (agujero transversal)
- **Dónde:** ningún dato se valida antes de tocar la base en las versiones vulnerables.
- **Impacto:** datos malformados llegan al SQL, a los logs y a cualquier otro destino con el mismo riesgo.
- **Defensa:** validar en el borde (tipo, longitud, caracteres) y rechazar por defecto, como hace `validar_entrada.py`.
