# Módulo 01 — Fundamentos de SQL: tablas, consultas y cambios de datos

Este módulo es el corazón del curso. Vas a entender qué es una tabla (y por qué se llama así), cómo se consultan sus datos con `SELECT`, cómo se modifican con `INSERT`, `UPDATE` y `DELETE`, y cómo se crean tablas nuevas con `CREATE TABLE` y sus reglas de calidad (las llamadas *restricciones*). Todos los ejemplos trabajan sobre la tienda que acompaña al curso: la tabla `clientes` tiene 20 clientes reales, `productos` tiene 15 productos y `ventas` registra 60 ventas que conectan a los clientes con los productos. Al final del módulo tendrás creada la base de datos `tienda.db`, habrás hecho consultas con Python y con PHP, y habrás resuelto 8 tareas guiadas.

## 1. Tablas, filas y columnas

Una **tabla** es la estructura donde el modelo relacional guarda los datos, y se visualiza como una rejilla: en horizontal las **filas** (cada una es un registro, por ejemplo un cliente concreto) y en vertical las **columnas** (cada una es un atributo o campo, por ejemplo el nombre o la ciudad). Así son las primeras filas de `clientes`:

```texto
id_cliente | nombre      | email                 | ciudad  | fecha_registro | edad
-----------+-------------+-----------------------+---------+----------------+-----
1          | Ana Torres  | ana.torres1@inbox.org | Bogota  | 2021-12-09     | 33
2          | Luis Gomez  | luis.gomez2@mail.com  | Lima    | 2021-11-24     | 52
3          | Maria Rojas | maria.rojas3@mail.com | Quito   | 2021-01-03     | 31
```

Tres reglas que definen el modelo relacional: cada columna tiene **un único tipo de dato** (si `precio` es un número, ninguna fila puede tener ahí el texto "caro"); cada fila es **una sola entidad** (un cliente, no dos mezclados); y el orden de las filas **no está garantizado**: si quieres un orden concreto, lo pides con `ORDER BY`.

## 2. La clave primaria (PK)

Fíjate en la primera columna, `id_cliente`. Es la **clave primaria** (*Primary Key* o PK): la columna que identifica de forma inequívoca cada fila. Dos clientes pueden llamarse igual o vivir en la misma ciudad, pero nunca compartirán `id_cliente`. El SGBD lo garantiza y rechaza con error cualquier intento de duplicarla. La clave primaria también es el "puente" que otras tablas usan para referirse a una fila: la tabla `ventas` no repite el nombre y el email del cliente, solo guarda su `id_cliente`; cuando necesites el nombre, lo recuperas con un JOIN (Módulo 02). Esto evita escribir los datos dos veces, y si un cliente corrige su email solo hay que cambiarlo en un sitio.

Es buena costumbre que la PK sea un número simple sin significado en el mundo real (1, 2, 3...), llamado **clave sustituta**, porque los identificadores "con sentido" (el DNI, el email) cambian o llegan con errores. En SQLite, si declaras `INTEGER PRIMARY KEY`, ese número se genera solo al insertar.

## 3. Tipos de datos

Cada columna declara su tipo. Los que usaremos en el curso, con ejemplos reales de la tienda:

| Tipo             | Guarda                          | Ejemplo en la tienda         |
|------------------|---------------------------------|------------------------------|
| `INTEGER`        | Números enteros                 | `edad`, `stock`, `cantidad`  |
| `DECIMAL(10,2)`  | Números con decimales exactos   | `precio`, `total`            |
| `VARCHAR(n)`     | Texto de longitud variable      | `nombre`, `ciudad`, `email`  |
| `DATE`           | Fechas (año-mes-día)            | `fecha_registro`, `fecha`    |

Un consejo importante sobre dinero: usa `DECIMAL` y no `REAL` o `FLOAT`, que son aproximados. `FLOAT` puede devolver 1643.6999999999998 donde esperabas 1643.70, y en dinero ese error se acumula. `DECIMAL` guarda decimales exactos. SQLite es peculiar: por debajo guarda casi todo como texto o números genéricos, pero acepta y respeta esta declaración de tipos (llamada *afinidad de tipos*), y por eso el mismo `CREATE TABLE` funciona en SQLite, MySQL y PostgreSQL.

## 4. SELECT: consultar datos

`SELECT` es el comando con el que leerás datos el 80 % del tiempo. Su esqueleto es: qué columnas quieres, de qué tabla, con qué filtro, en qué orden y cuántas filas.

```sql
-- Todas las columnas (*) y todas las filas de clientes
SELECT * FROM clientes;

-- Solo dos columnas; el resultado se llama "proyeccion"
SELECT nombre, ciudad FROM clientes;
```

### 4.1 WHERE: filtrar filas

`WHERE` decide qué filas pasan el filtro. Se comparan valores con `=`, `<>` (distinto), `>`, `<`, `>=`, `<=`, y se combinan condiciones con `AND` y `OR`. Para texto se usa `LIKE` con comodines: `%` significa "cualquier cosa".

```sql
-- Productos que cuestan mas de 500
SELECT nombre, precio FROM productos WHERE precio > 500;

-- Clientes de Quito con 30 anios o mas
SELECT nombre, edad FROM clientes WHERE ciudad = 'Quito' AND edad >= 30;

-- Clientes de ciudades que empiezan por "San" (Santiago)
SELECT nombre, ciudad FROM clientes WHERE ciudad LIKE 'San%';

-- Clientes entre 20 y 30 anios
SELECT nombre, edad FROM clientes WHERE edad BETWEEN 20 AND 30;
```

Ojo con las comillas: los valores de texto van con comillas simples (`'Quito'`), los números sin comillas (`500`). Ese detalle evita la mitad de los errores de un principiante.

### 4.2 ORDER BY y LIMIT: ordenar y recortar

Sin `ORDER BY`, el orden del resultado es impredecible. `ORDER BY` ordena por una o varias columnas, ascendente (`ASC`, el valor por defecto) o descendente (`DESC`). `LIMIT` recorta el resultado a N filas, y con `LIMIT n OFFSET m` saltas las primeras m (así se hacen paginaciones).

```sql
-- Clientes del mas joven al mayor
SELECT nombre, edad FROM clientes ORDER BY edad ASC;

-- Los 5 productos mas caros
SELECT nombre, precio FROM productos ORDER BY precio DESC LIMIT 5;

-- Pagina 3 del catalogo, 4 productos por pagina
SELECT nombre, precio FROM productos ORDER BY id_producto LIMIT 4 OFFSET 8;
```

## 5. INSERT, UPDATE y DELETE: cambiar datos

Estos tres comandos son el "escritorio" del lenguaje. **INSERT** añade filas, **UPDATE** modifica las que cumplan una condición y **DELETE** las borra. Los tres, sobre todo los dos últimos, se ejecutan SIEMPRE con WHERE bien revisado: un `UPDATE` sin `WHERE` cambia todas las filas de la tabla, y ese descuido ha borrado catálogos enteros en empresas reales.

```sql
-- INSERT: anade una fila; las columnas se listan y luego sus valores
INSERT INTO productos (nombre, categoria, precio, stock)
VALUES ('Cable USB-C', 'Electronica', 12.50, 100);

-- UPDATE: cambia columnas SOLO de las filas que cumplen el WHERE
UPDATE productos
SET stock = stock + 10
WHERE categoria = 'Libros';   -- sin esta linea, cambiaria TODOS los productos

-- DELETE: borra las filas que cumplen el WHERE
DELETE FROM productos WHERE nombre = 'Cable USB-C';
```

Antes de un `UPDATE` o `DELETE` arriesgado, ensaya con un `SELECT` usando el mismo `WHERE`: lo que te muestra el SELECT es exactamente lo que el UPDATE tocaría o el DELETE borraría. Es el equivalente a mirar antes de saltar.

## 6. CREATE TABLE y restricciones

`CREATE TABLE` define la estructura nueva. Su fuerza está en las **restricciones**: reglas que el motor vigila automáticamente y que hacen imposible guardar datos inválidos. Son tu primera línea de defensa contra los datos sucios, mucho antes de que el código de la aplicación pueda equivocarse.

- **PRIMARY KEY**: identifica cada fila y no admite duplicados ni nulos.
- **NOT NULL**: la columna es obligatoria; sin ella el INSERT falla.
- **UNIQUE**: ningún valor repetido en toda la columna (el email de un cliente).
- **DEFAULT**: valor que se usa si el INSERT no indica otro.
- **CHECK**: una condición que debe cumplirse (un precio nunca negativo, una edad de adulto).

```sql
CREATE TABLE resenas (
    id_resena   INTEGER PRIMARY KEY,
    id_producto INTEGER NOT NULL,
    autor       VARCHAR(100) NOT NULL,
    puntuacion  INTEGER NOT NULL CHECK (puntuacion BETWEEN 1 AND 5),
    comentario  VARCHAR(500),
    creada_en   DATE NOT NULL DEFAULT CURRENT_DATE,
    UNIQUE (id_producto, autor)      -- el mismo autor no resenia dos veces el mismo producto
);
```

Con esa tabla definida, `INSERT INTO resenas (id_producto, autor, puntuacion) VALUES (1, 'Ana', 9)` devolverá un error CHECK porque 9 no está entre 1 y 5, e insertar dos reseñas de Ana sobre el producto 1 fallará por UNIQUE. Las restricciones convierten errores humanos en rechazos claros en el momento exacto.

## 7. Práctica guiada de este módulo

En la carpeta `ejemplos/` tienes dos programas listos para ejecutar:

- **01_crear_tienda.py** (Python, interactivo): crea `tienda.db` a partir de `practica/datos/tienda.sql`, carga los tres CSV (clientes, productos, ventas) y ofrece un menú para lanzar consultas de ejemplo. Ejecútalo con `python3 ejemplos/01_crear_tienda.py`.
- **02_consultas_basicas.php** (PHP 8 con PDO): hace las mismas consultas básicas sobre la misma base de datos. Puedes ejecutarlo con `php ejemplos/02_consultas_basicas.php` (modo consola) o montarlo en un servidor con `php -S localhost:8000` y abrir `http://localhost:8000/ejemplos/02_consultas_basicas.php` en el navegador. Las instrucciones concretas están en los comentarios del archivo.

Los dos programas localizan los CSV por rutas relativas a su propia ubicación, así que funcionan desde cualquier carpeta en la que te encuentres.

## 8. Tareas

En `tareas.md` tienes 8 ejercicios numerados, de dificultad creciente, todos sobre los datos reales de la tienda, cada uno con su criterio de aceptación (por ejemplo: "la consulta debe devolver exactamente 8 filas"). Intenta cada tarea antes de mirar la solución; las resoluciones comentadas están en `practica/soluciones/modulo01/`, y el script `verificar_modulo01.py` de esa carpeta ejecuta las soluciones SQL sobre una copia de la base de datos y muestra los resultados para que compares con los tuyos.

## 9. Resumen de lo aprendido

Ya sabes qué es una tabla, una fila, una columna y una clave primaria; cómo leer datos con `SELECT` filtrando (`WHERE`), ordenando (`ORDER BY`) y recortando (`LIMIT`); cómo escribir datos con `INSERT`, `UPDATE` y `DELETE`; y cómo crear tablas con tipos correctos y restricciones que protegen la calidad de los datos. En el Módulo 02 conectarás tablas entre sí con JOINs y resumirás miles de filas en informes con `GROUP BY`, que es donde el modelo relacional empieza a mostrar toda su potencia.
