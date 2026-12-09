# Módulo 06 — Seguridad: inyección SQL y cómo prevenirla

## Recordatorio rápido de lo que ya sabes

En el módulo 04 viste que el ORM parametriza todas las consultas y el módulo 05 que PDO se basa en prepared statements. También sabes concatenar cadenas en Python y PHP. Este módulo cierra el círculo: **por qué nunca debes construir SQL concatenando datos del usuario**, qué consigue un atacante cuando alguien lo hace, y la metodología completa de defensa. Todo el material es didáctico: los "payloads" que verás solo funcionan sobre bases de datos SQLite locales que tú mismo creas en tu laboratorio. Ejecutar pruebas de este tipo contra sistemas que no son tuyos es ilegal en la mayoría de los países y está prohibido por la ética del oficio.

## Un caso real narrado paso a paso

Imagina una pequeña tienda en línea con un formulario de inicio de sesión. El programador, con prisa, escribe en PHP:

```php
$usuario = $_POST['usuario'];
$clave   = $_POST['clave'];
$sql = "SELECT * FROM usuarios WHERE usuario = '$usuario' AND clave = '$clave'";
```

Si escribimos `ana` y `123456`, el SQL que llega a la base de datos es:

```sql
SELECT * FROM usuarios WHERE usuario = 'ana' AND clave = '123456'
```

Funciona. Hasta que un día alguien escribe en el campo de usuario: `' OR '1'='1` y cualquier cosa en la clave. La cadena `$sql` se convierte en:

```sql
SELECT * FROM usuarios WHERE usuario = '' OR '1'='1' AND clave = 'loquesea'
```

La condición se lee como: `usuario = ''` (falso, en general) **O** `'1'='1' AND clave = 'loquesea'`. Siendo generosos con las reglas de precedencia, bastará con que alguna fila cumpla algo verdadero para que el SELECT devuelva filas. En la versión clásica del ataque el atacante escribe `' OR '1'='1' --` para además comentar el resto de la consulta; el resultado: **la base de datos devuelve el primer usuario y el sistema lo da por autenticado**. Sin conocer ninguna contraseña.

Ese es solo el primer paso. Con la misma técnica sobre un campo de búsqueda:

1. **Reconocimiento**: el atacante provoca un error con una comilla (`'`) y la página muestra el mensaje crudo de la base de datos, que a veces revela el motor y hasta el fragmento de la consulta.
2. **Enumeración**: con `UNION SELECT` encadena su propia consulta a la legítima para leer otras tablas: `' UNION SELECT usuario, clave FROM usuarios --`.
3. **Extracción**: repite el proceso hasta volcar la tabla de usuarios, las facturas o lo que haya.
4. **Escalada**: si la base guarda archivos o el usuario de la base tiene permisos de más, puede escribir datos o, en motores con funciones de shell, llegar al sistema operativo.

La vulnerabilidad no está en la base de datos: está en el código que confunde **datos** con **código SQL**. La comilla del atacante es un dato; pero al concatenarla, el motor la interpreta como código.

## Los tres tipos de inyección SQL

Material didáctico, para practicar en tu laboratorio local (los scripts `ejemplos/laboratorio_inyeccion.py` lo reproducen sobre SQLite):

**1. Inyección clásica (basada en errores o UNION).** La respuesta cambia visiblemente: o da error, o devuelve datos ajenos. Payloads típicos: `' OR '1'='1`, `' UNION SELECT 1,2,3 --`, `'; DROP TABLE x --` (la caída de la tabla es el ejemplo de libro, y exige que el driver ejecute varias sentencias seguidas, algo que sqlite3 y PDO con preparados no hacen por defecto).

**2. Blind injection (a ciegas).** La página no muestra errores ni datos, pero sí **se comporta distinto** según la respuesta: "Bienvenido" frente a "Usuario o clave incorrectos". El atacante pregunta a la base de datos sí/no pregunta a pregunta: `' AND (SELECT COUNT(*) FROM usuarios) > 10 --`, y con suficientes preguntas reconstruye la tabla entera aunque nunca vea una fila. Es lento pero automático, y tanto o más peligroso.

**3. Time-based (basada en tiempo).** No hay ni cambio de contenido: la única señal es **cuánto tarda** la respuesta. Payloads del tipo `'; WAITFOR DELAY '0:0:5' --` (SQL Server) o `' AND (SELECT CASE WHEN (condicion) THEN 1 ELSE sqlite3_sleep(5) END) --` en motores que lo permiten. El atacante mide el reloj: 5 segundos extra significa "la condición era verdadera". También se automatiza.

La lección de los tres: **si un dato del usuario puede cambiar la estructura de la consulta, hay una vulnerabilidad**, aparezca o no en pantalla.

## Defensa 1: consultas preparadas y parametrizadas

La cura principal. La idea: envías la consulta con huecos (`?` o `:nombre`) y los valores aparte; el motor compila la consulta y luego inserta los valores **como datos**, sin interpretarlos jamás como SQL.

**Python con sqlite3** (la tabla `usuarios` de este módulo):

```python
# VULNERABLE: el dato viaja dentro del SQL
cur.execute(f"SELECT * FROM usuarios WHERE usuario = '{usuario}' AND clave = '{clave}'")

# SEGURO: marcador ? y valores como tupla
cur.execute("SELECT * FROM usuarios WHERE usuario = ? AND clave = ?", (usuario, clave))
```

**Python con SQLAlchemy** (módulo 04): `select(Usuario).where(Usuario.usuario == usuario)` o `session.execute(text("... WHERE usuario = :u"), {"u": usuario})`. Ambos parametrizan.

**PHP con PDO** (módulo 05):

```php
// VULNERABLE
$sql = "SELECT * FROM usuarios WHERE usuario = '$usuario' AND clave = '$clave'";
$pdo->query($sql);

// SEGURO
$sent = $pdo->prepare('SELECT * FROM usuarios WHERE usuario = :u AND clave = :c');
$sent->execute([':u' => $usuario, ':c' => $clave]);
```

En `ejemplos/` tienes `vulnerable.py` / `seguro.py` y `vulnerable.php` / `seguro.php` lado a lado, con un comentario por cada agujero.

## Defensa 2: validación y saneamiento de entrada

Los prepared statements protegen los **valores**; no pueden proteger las **partes estructurales** del SQL: nombres de tablas, nombres de columnas, el `ORDER BY`... donde no hay hueco para parámetros. Ahí toca validar con **listas blancas** (aceptar solo lo que tú defines) y **conversión de tipo**:

```python
COLUMNAS_VALIDAS = {"nombre", "precio", "stock"}  # lista blanca, no lista negra

def columna_segura(peticion: str) -> str:
    if peticion not in COLUMNAS_VALIDAS:
        raise ValueError(f"Columna no permitida: {peticion}")
    return peticion  # sale de NUESTRO diccionario, nunca del usuario
```

Para los valores que deben ser números, convierte y comprueba: `id = int(entrada)` y captura el `ValueError`. Para correos, usa una expresión regular sencilla. Un principio de oro: **rechaza por defecto**; solo pasa lo que reconozcas como válido ("lista blanca"), en vez de intentar filtrar lo malo ("lista negra", siempre incompleta). El script `ejemplos/validar_entrada.py` trae las funciones hechas y probadas.

## Defensa 3: el ORM como capa de protección, y sus límites

El ORM ayuda en lo cotidiano: `Cliente.nombre == patron` nunca genera SQL con el patrón interpolado. Pero tiene límites que conviene conocer:

- **Orden dinámico**: `stmt.order_by(Cliente.__table__.columns[nombre_recibido])` interpola el nombre de columna; si el dato no está validado antes con una lista blanca, reaparece el hueco.
- **SQL crudo**: `text(f"... {dato} ...")` anula toda la protección. Con `text()` usa siempre marcadores `:param` y el diccionario de valores.
- **Tablas dinámicas**: `select(...).from_(tabla_del_usuario)` mismo problema. El ORM ejecuta lo que le pidas; no adivina la intención.

Regla: ORM sí, y donde el ORM no llega (ORDER BY, columnas, identificadores), listas blancas sí.

## Defensa 4: mínimo privilegio en los usuarios de la base de datos

Aun con un bug, un usuario de base de datos limitado hace menos daño. Cada aplicación debe conectar con un usuario propio que solo pueda lo que necesita:

**MySQL:**
```sql
CREATE USER 'tienda_app'@'localhost' IDENTIFIED BY 'clave-larga-aleatoria';
GRANT SELECT, INSERT, UPDATE, DELETE ON tienda.* TO 'tienda_app'@'localhost';
-- sin GRANT DROP, ALTER ni FILE: la aplicación nunca los necesita
```

**PostgreSQL:**
```sql
CREATE ROLE tienda_app LOGIN PASSWORD 'clave-larga-aleatoria';
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO tienda_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO tienda_app;
```

Complementos: contraseñas largas y únicas por aplicación, conexiones solo desde localhost o la red interna, y rotación periódica. En SQLite (un archivo local) no hay GRANT, pero el equivalente son los permisos del archivo y no exponerlo por la red.

## Defensa 5: hash de contraseñas, nunca en claro ni con MD5/SHA1

Si el atacante extrae la tabla de usuarios, que no se lleve las contraseñas. Nunca guardes texto claro; nunca uses MD5 ni SHA1 (son rápidos y hace décadas se "rompen" con diccionarios y GPU). Usa funciones lentas y con sal incorporada:

**PHP 8:**
```php
$hash = password_hash($clave, PASSWORD_DEFAULT);            // bcrypt por defecto
if (password_verify($clave, $hashDesdeLaBase)) { /* login OK */ }
```

**Python:**
```python
from hashlib import scrypt
import os
sal = os.urandom(16)
hash = scrypt(clave.encode(), salt=sal, n=2**14, r=8, p=1).hex()
# guarda sal + hash; para bcrypt/argon2: pip install bcrypt
```

El módulo 08 usa esta idea en el proyecto final.

## Defensa 6: ocultar errores

El mensaje crudo del motor ("sqlite3.OperationalError: no such column: ...") es un mapa para el atacante: le confirma la inyección y a veces muestra la consulta. En producción: registra el detalle completo en el log del servidor y muestra al usuario un mensaje genérico ("No se pudo procesar la solicitud"). La API del módulo 05 ya lo hacía con el 500 genérico.

## Defensa 7: WAF y prepared statements no bastan solos

Un WAF (*Web Application Firewall*) filtra patrones de ataque conocidos en las peticiones HTTP; ayuda, pero se esquiva con codificaciones alternativas y mutaciones nuevas. Los prepared statements eliminan la inyección en los valores, pero no corrigen datos estructurales sin validar, ni usuarios con permisos de más, ni contraseñas en claro. La seguridad real es **defensa en profundidad**: cada capa (preparados, validación, mínimo privilegio, hash, errores ocultos, WAF) cubre lo que la anterior deja pasar.

## Checklist final de 10 puntos

1. ¿Toda consulta con datos variables usa prepared statements (sqlite3 `?`, PDO `:param`, ORM)? Sin excepciones.
2. ¿Los nombres de columnas/tablas/ORDER BY se eligen con listas blancas, nunca llegan crudos del usuario?
3. ¿Los identificadores numéricos se convierten a entero antes de usarlos?
4. ¿Las contraseñas se guardan con `password_hash` / bcrypt / argon2 / scrypt (nunca MD5, SHA1 ni texto claro)?
5. ¿El usuario de la base de datos de la aplicación tiene solo SELECT/INSERT/UPDATE/DELETE sobre las tablas que usa?
6. ¿Los errores de base de datos se registran en el log y se muestran mensajes genéricos al usuario?
7. ¿El SQL crudo (`text()`, `rawQuery`, `selectRaw`) está revisado y usa marcadores?
8. ¿Existe alguna validación de entrada (tipo, longitud, formato) en el borde del sistema?
9. ¿Las pruebas del laboratorio (módulo 06) pasan: el login no acepta `' OR '1'='1`?
10. ¿Revisas periódicamente el código en busca de f-strings o concatenaciones dentro de SQL?

## Los ejemplos de este módulo

En `ejemplos/` (todos inocuos: trabajan sobre SQLite local con la tabla de usuarios que ellos mismos crean):

- **`vulnerable.py` / `vulnerable.php`**: la versión insegura didáctica, con un comentario explicando cada agujero.
- **`seguro.py` / `seguro.php`**: la misma funcionalidad corregida (prepared statements + validación + hash).
- **`laboratorio_inyeccion.py`**: demostración interactiva: el login vulnerable deja pasar `' OR '1'='1`; el seguro lo rechaza. Ejecuta: `python3 -I laboratorio_inyeccion.py`.
- **`validar_entrada.py`**: funciones de validación (email, entero, lista blanca de columnas para ORDER BY) con tests dentro del propio script.

Las 6 tareas están en `tareas.md` y sus soluciones en `practica/soluciones/modulo06/`.
