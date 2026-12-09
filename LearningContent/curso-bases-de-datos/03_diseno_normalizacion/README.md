# Módulo 03 — Diseño de bases de datos y normalización

Hasta ahora usaste tablas bien diseñadas; en este módulo aprenderás a **diseñarlas tú**. El diseño es la decisión técnica más duradera de un proyecto: una consulta mala se arregla en cinco minutos, una tabla mal diseñada cuesta migraciones, datos inconsistentes y noches de bugs. Aquí verás el ciclo de vida de un diseño, los tipos de claves, los tres tipos de relación, la **normalización** (las tres primeras formas normales, explicadas paso a paso con un ejemplo concreto) y los **índices** (qué son, cómo crearlos y cuándo NO usarlos). Al final, dos diagramas entidad-relación en ASCII: el de la tienda que llevas usando desde el módulo 01 y el del banco del proyecto final.

## 1. El ciclo de vida del diseño

Diseñar una base de datos no empieza por escribir `CREATE TABLE`. El proceso tiene etapas y saltarse alguna es la causa número uno de esquemas que "no funcionan":

1. **Requisitos**: entrevistar y anotar QUÉ información se guarda y QUÉ reglas la gobiernan. Para la tienda: "cada venta la hace un cliente y compró un producto, con una cantidad; el precio del producto cambia, pero la venta registra lo que pagó". Ya ahí salieron las tres entidades (clientes, productos, ventas) y la regla del total congelado.
2. **Modelo conceptual (diagrama ER)**: dibujar entidades y relaciones sin detalles técnicos. A nivel de papel: `CLIENTE --realiza(1:N)-- VENTA --incluye(N:1)-- PRODUCTO`.
3. **Modelo lógico**: convertir entidades en tablas con columnas, tipos y claves, y aplicar la normalización (sección 5) para eliminar redundancia.
4. **Modelo físico**: escribir el `CREATE TABLE` definitivo para el motor concreto, añadir índices, usuarios y valores por defecto.
5. **Implementación y pruebas**: cargar datos reales, probar que las restricciones rechazan lo que deben rechazar.
6. **Mantenimiento**: evolución del esquema (`ALTER TABLE`), migraciones versionadas. Un esquema vivo cambia cada pocas semanas; quien no documenta, sufre.

## 2. Claves primarias: naturales, sustitutas y foráneas

Ya conoces la **clave primaria (PK)**: la columna que identifica cada fila sin ambigüedad. Hay dos maneras de elegirla:

- **Clave natural**: un atributo real que ya es único. El `email` del cliente, el `dni` de una persona, el ISBN de un libro. Ventaja: tiene significado. Desventajas: suele cambiar (¿y si el cliente cambia de email?), puede tener errores de captura y suele ser larga; por eso, si se usa, conviene ponerle igualmente `UNIQUE` y usar una sustituta como PK.
- **Clave sustituta (surrogate)**: un número sin significado de negocio, generado por el motor (`INTEGER PRIMARY KEY` en SQLite, `SERIAL` en PostgreSQL, `AUTO_INCREMENT` en MySQL). Es la recomendación por defecto: compacta, estable, nunca cambia. En este curso casi todas las tablas usan sustitutas: `id_cliente`, `id_producto`, `id_venta`.

La **clave foránea (FK)** es la columna de una tabla que apunta a la PK de otra, declarada con `REFERENCES`. No es solo documentación: el motor puede exigir que el valor exista (integridad referencial). Un detalle de SQLite que debes conocer: las FKs están definidas en el esquema, pero **la comprobación está desactivada por defecto** en cada conexión; se activa ejecutando `PRAGMA foreign_keys = ON;` al abrir la conexión. MySQL y PostgreSQL la comprueban siempre. Activarlas evita "ventas fantasma" de clientes que no existen.

## 3. Relaciones 1:1, 1:N y N:M

Toda relación entre entidades es de uno de estos tres tipos, y cada tipo se implementa de una forma distinta:

- **1:N (uno a muchos)** — la más común. Un cliente hace muchas ventas; cada venta pertenece a un cliente. Implementación: la FK va en el lado del "muchos" (`ventas.id_cliente`). Es el patrón de la tienda.
- **1:1 (uno a uno)** — cada fila se empareja con exactamente una de la otra tabla. Ejemplo: un cliente y sus datos bancarios privados (o un usuario y su perfil). Implementación: la FK es además `UNIQUE` (y normalmente NOT NULL), o ambas tablas comparten la misma PK:

```sql
CREATE TABLE datos_fiscales (
    id_cliente INTEGER PRIMARY KEY REFERENCES clientes(id_cliente),  -- 1:1 por PK compartida
    rfc VARCHAR(20) NOT NULL UNIQUE
);
```

- **N:M (muchos a muchos)** — un libro tiene varios autores y un autor escribe varios libros. No se puede guardar en ninguna de las dos tablas: se crea una **tabla de unión** (o "puente") que lleva una FK a cada lado y cuya PK suele ser la combinación de ambas:

```sql
CREATE TABLE autores (id_autor INTEGER PRIMARY KEY, nombre TEXT NOT NULL);
CREATE TABLE libros   (id_libro INTEGER PRIMARY KEY, titulo TEXT NOT NULL);
CREATE TABLE libros_autores (            -- la tabla de union resuelve el N:M
    id_libro INTEGER NOT NULL REFERENCES libros(id_libro),
    id_autor INTEGER NOT NULL REFERENCES autores(id_autor),
    PRIMARY KEY (id_libro, id_autor)     -- el mismo autor no se repite en el libro
);
```

El ejemplo `ejemplos/06_diseno_esquema.php` implementa exactamente ese esquema autores-libros-editoriales y consulta el N:M con un JOIN de tres tablas.

## 4. El problema: una tabla desnormalizada

Veamos qué pasa cuando todo se mete en una sola tabla. Supón que la tienda registra sus ventas en una hoja única: `ventas_desnormalizada(id_venta, nombre_cliente, email_cliente, ciudad_cliente, producto, categoria, precio_unitario, cantidad, total, fecha)`. Con datos ficticios:

```texto
id | cliente     | email          | ciudad | producto       | categoria | precio | cant
---+-------------+----------------+--------+----------------+-----------+--------+-----
 1 | Ana Torres  | ana@inbox.org  | Bogota | Teclado mecanico| Libros    | 201.29 |  2
 2 | Ana Torres  | ana@inbox.org  | Bogota | Lampara LED     | Electronica| 775.69|  1
 3 | Luis Gomez  | luis@mail.com  | Lima   | Teclado mecanico| Libros    | 201.29 |  1
```

La redundancia es evidente: los datos de Ana se repiten en cada compra suya, y los datos del producto también. Esa repetición produce **tres anomalías** clásicas:

- **Anomalía de actualización**: Ana cambia de email. Hay que actualizar TODAS sus filas; si una se olvida, ahora la base dice que Ana tiene dos emails. ¿Cuál es verdadera?
- **Anomalía de inserción**: llega un cliente nuevo que todavía no compró. No se puede insertar: todas las columnas de venta quedarían vacías y `id_venta` no permite nulos. El producto nuevo sin ventas sufre lo mismo.
- **Anomalía de borrado**: Luis vende su teclado y anulamos la venta 3: al borrar esa fila desaparece también el único registro de que Luis existe y vive en Lima.

La normalización es el conjunto de reglas que elimina esa redundancia en pasos.

## 5. Las tres formas normales, paso a paso

### 5.1 Primera forma normal (1FN): valores atómicos

Regla: cada celda guarda **un solo valor indivisible** y no hay grupos repetidos. Si la tabla guardaba `producto = "Teclado mecanico; Lampara LED"` o columnas `producto1`, `producto2`, viola la 1FN. Solución: una fila por venta-producto. Nuestra tabla de ejemplo ya cumple 1FN (cada venta tiene un único producto; si Ana comprara dos productos a la vez, serían dos filas). Los valores "Ana Torres" o "Bogota" son atómicos; no necesitamos trocearlos más para este caso.

### 5.2 Segunda forma normal (2FN): sin dependencias parciales

Regla: estar en 1FN y que **ninguna columna dependa de solo una parte de la clave compuesta**. Solo aplica cuando la PK es compuesta. Si la clave fuera `(id_venta, id_producto)`, observa de qué depende cada columna: `cantidad` y `total` dependen del par completo (cantidad del producto en esa venta), pero `nombre_cliente`, `email` y `ciudad` dependen **solo de la venta** (o solo del cliente), y `categoria`, `precio` dependen **solo del producto**. Esas dependencias parciales son redundancia. Solución: separar en tablas según "de qué depende cada cosa":

```texto
ventas(id_venta, id_cliente, id_producto, cantidad, fecha)   -- lo propio de la venta
clientes(id_cliente, nombre, email, ciudad)                  -- lo propio del cliente
productos(id_producto, nombre, categoria, precio)            -- lo propio del producto
```

### 5.3 Tercera forma normal (3FN): sin dependencias transitivas

Regla: estar en 2FN y que **ninguna columna no clave dependa de otra columna no clave**. Ejemplo concreto: si en `clientes` guardamos también `pais` y la regla del negocio es "el país se deduce de la ciudad" (Bogota -> Colombia), entonces `pais` depende de `ciudad`, y `ciudad` depende de la PK: dependencia transitiva (PK -> ciudad -> pais). Si la ciudad cambia de país sin razón aparente... dos filas del mismo cliente contradirían el dato. La regla práctica se resume en la frase de Edgar Codd: **"cada dato no clave debe depender de la clave, de la clave completa y de nada más que la clave"**. Solución para nuestro caso: sacar `pais` a su propia tabla `paises(ciudad)` o aceptar, por decisión documentada, que se guarda directo (más abajo, sobre las desnormalizaciones razonables). Ojo con otro caso típico: `precio_unitario` en la venta depende solo del producto, así que en teoría sobra; **pero la regla del negocio es "la venta congeló el precio que pagó el cliente"**, y un dato que el negocio necesita conservar tal cual en el momento de la venta sí tiene dependencia propia de la venta. La 3FN se aplica a datos que el motor puede recalcular, no a hechos históricos.

Resultado final normalizado (el mismo de `tienda.sql`, al que solo falta el `total` congelado de cada venta):

```sql
CREATE TABLE clientes (
    id_cliente INTEGER PRIMARY KEY,
    nombre     VARCHAR(100) NOT NULL,
    email      VARCHAR(150) NOT NULL UNIQUE,
    ciudad     VARCHAR(80)
);
CREATE TABLE productos (
    id_producto INTEGER PRIMARY KEY,
    nombre      VARCHAR(150) NOT NULL,
    categoria   VARCHAR(60),
    precio      DECIMAL(10,2) NOT NULL CHECK (precio >= 0),
    stock       INTEGER DEFAULT 0
);
CREATE TABLE ventas (
    id_venta    INTEGER PRIMARY KEY,
    id_cliente  INTEGER NOT NULL REFERENCES clientes(id_cliente),
    id_producto INTEGER NOT NULL REFERENCES productos(id_producto),
    cantidad    INTEGER NOT NULL CHECK (cantidad > 0),
    fecha       DATE,
    total       DECIMAL(10,2)          -- precio congelado en el momento de la venta
);
```

Una nota honesta: la normalización completa no siempre es el final. En informes de lectura intensiva (data warehouses) a veces se **desnormaliza a propósito** —por ejemplo guardando `categoria` también en la venta— para evitar joins costosos; lo importante es que la desnormalización sea una **decisión documentada**, no el resultado de no saber diseñar. El script `ejemplos/05_normalizacion_practica.py` te deja ver las anomalías con tus propias manos sobre SQLite.

## 6. Índices: qué son, cómo crearlos y cuándo NO usarlos

Un **índice** es una estructura auxiliar (típicamente un árbol B) que permite encontrar filas por una columna sin recorrer la tabla entera. Sin índice, `WHERE email = 'ana@inbox.org'` examina las 20 filas de clientes; con índice, el motor salta directo a esa fila. Con un millón de filas la diferencia es de segundos frente a milisegundos. Los índices de las PK y de las columnas `UNIQUE` se crean solos; los demás se declaran:

```sql
CREATE INDEX idx_ventas_cliente ON ventas(id_cliente);           -- el JOIN filtra rápido
CREATE INDEX idx_ventas_fecha ON ventas(fecha);
-- Índice compuesto: sirve para búsquedas por (id_cuenta, fecha) y por id_cuenta solo:
CREATE INDEX idx_trans_cuenta_fecha ON transacciones(id_cuenta, fecha);
```

Criterio práctico para decidir qué indexar: indexa las columnas que aparecen en `WHERE`, en los `JOIN ... ON` y en `ORDER BY` frecuentes. El esquema del banco del proyecto final ya lo hace: `CREATE INDEX idx_cuentas_cliente ON cuentas(id_cliente);` para el join cuentas-clientes, y `idx_trans_cuenta_fecha` para el histórico por cuenta.

El otro lado de la moneda: **cada índice ocupa espacio y hace más lentos los INSERT/UPDATE/DELETE** (el motor debe actualizar el índice en cada escritura). Por eso NO conviene indexar columnas que casi nunca se filtran, tablas diminutas (el índice de una tabla de 15 filas no aporta nada), o crear índices "por si acaso": un índice de más penaliza todas las escrituras de la tabla. Si dudas, mide: en SQLite, `EXPLAIN QUERY PLAN <consulta>` te dice si usa índice ("SEARCH ... USING INDEX") o hace un recorrido completo ("SCAN").

## 7. Diagramas ER en ASCII

La tienda (las tres tablas que llevas usando todo el curso):

```texto
+------------------+         +------------------+         +------------------+
|     clientes     |         |      ventas      |         |    productos     |
+------------------+         +------------------+         +------------------+
| id_cliente (PK)  |<---+    | id_venta (PK)    |    +--->| id_producto (PK) |
| nombre           |    +----| id_cliente (FK)  |    |    | nombre           |
| email (UNIQUE)   |         | id_producto (FK) |----+    | categoria        |
| ciudad           |         | cantidad         |         | precio           |
| fecha_registro   |         | fecha            |         | stock            |
| edad             |         | total            |         +------------------+
+------------------+         +------------------+
   1 cliente ----< N ventas >---- 1 producto        (dos relaciones 1:N)
```

El banco del proyecto final (`practica/datos/esquema_banco.sql`); las dos relaciones N:M del gráfico pasan por sus tablas puente (`cuentas` y `transacciones` actúan como tal):

```texto
+------------------+ 1      N +------------------+ 1     N +---------------------+
| clientes_banco   |----------|     cuentas      |---------|   transacciones     |
+------------------+          +------------------+         +---------------------+
| id_cliente (PK)  |          | id_cuenta (PK)   |         | id_transaccion (PK) |
| nombre           |          | id_cliente (FK)  |         | id_cuenta (FK)      |
| dni (UNIQUE)     |          | id_sucursal (FK) |         | cuenta_destino (FK) |
| email (UNIQUE)   |          | tipo             |         | tipo                |
| score_crediticio |          | saldo            |         | monto               |
| fecha_alta       |          | estado           |         | fecha               |
+------------------+          +------------------+         +---------------------+
        | 1                        | N                              | N
        |                          |                                | (cuenta_destino)
        v N                        v 1                              v 1
+------------------+          +------------------+
|    prestamos     |          |    sucursales    |
+------------------+          +------------------+
| id_prestamo (PK) |          | id_sucursal(PK)  |
| id_cliente (FK)  |          | nombre           |
| monto            |          | ciudad           |
| tasa_interes     |          | gerente          |
| estado           |          | fecha_apertura   |
+------------------+          +------------------+
```

## 8. Práctica guiada y tareas

En `ejemplos/` tienes dos programas: **05_normalizacion_practica.py**, que crea la tabla desnormalizada en SQLite, provoca las tres anomalías delante de ti (con datos) y luego construye el esquema normalizado con FKs activadas y migra los datos comprobando que no se perdió nada; y **06_diseno_esquema.php**, que crea el esquema normalizado autores-libros-editoriales (con la tabla de unión del N:M) en SQLite con PDO y lo consulta con JOIN. En `tareas.md` tienes 6 ejercicios de diseño con criterios de aceptación, y sus soluciones comentadas en `practica/soluciones/modulo03/`.

## 9. Resumen

Ya sabes cómo nace un esquema (requisitos, ER, lógico, físico), por qué la PK suele ser sustituta, cómo se materializan las relaciones 1:1, 1:N y N:M, cómo las tres formas normales eliminan las anomalías de actualización, inserción y borrado con la regla "cada dato depende de la clave y de nada más", y cómo los índices aceleran las lecturas a cambio de penalizar las escrituras. Con esto puedes abrir cualquier esquema y leerlo críticamente, que es justo lo que harás en el proyecto final con el banco.
