# Módulo 03 — Tareas de diseño y normalización

Ejercicios de diseño. Algunos se resuelven con SQL ejecutable sobre `tienda.db` (o sobre una base nueva) y otros son de análisis y dibujo: en esos casos la solución se entrega como texto (comentarios en el .sql). Las soluciones comentadas están en `practica/soluciones/modulo03/` y se ejecutan y comprueban con `python3 practica/soluciones/modulo03/verificar_modulo03.py`.

## Tarea 1 — Normalizar una tabla dada

El área de contabilidad registra sus pagos en una única tabla:

```texto
pagos(id_pago, nombre_cliente, email_cliente, concepto, monto, fecha, banco, comision_banco)
```

donde `banco` es el banco del pago y `comision_banco` es la comisión fija que cobra ese banco (por ejemplo, 0.5 %). Escribe el `CREATE TABLE` de las tablas normalizadas (en 3FN) que usarías en su lugar, indicando las PK y FK. Pista: pregúntate de qué depende cada columna; `comision_banco` depende del banco, no del pago.

**Criterio de aceptación:** el diseño tiene al menos 3 tablas (`pagos`, `clientes`, `bancos`), ninguna columna de cliente se repite en `pagos`, `comision_banco` vive en la tabla `bancos` y no en `pagos`, y cada tabla declara su PK con `REFERENCES` donde corresponde.

## Tarea 2 — Encontrar las anomalías en datos reales

Analiza la tabla `pagos` de la tarea 1 y describe con tus palabras UN ejemplo concreto de cada anomalía (actualización, inserción y borrado) usando nombres ficticios de clientes y bancos. Escribe la respuesta como comentarios en tu archivo .sql.

**Criterio de aceptación:** la respuesta menciona las tres anomalías, cada una con un ejemplo concreto (qué fila, qué dato se corrompe o se pierde) y no se limita a copiar la definición del README.

## Tarea 3 — Diagrama ER en ASCII

Dibuja en ASCII el diagrama entidad-relación de la **biblioteca** del ejemplo `06_diseno_esquema.php`: entidades `editoriales`, `libros`, `autores` y la tabla de unión `libros_autores`, con sus PK y FK, indicando sobre cada línea el tipo de relación (1:N o N:M).

**Criterio de aceptación:** el diagrama incluye las 4 tablas, marca las PK, usa la notación `--<` o similar para la cardinalidad, muestra `libros_autores` en el centro del N:M y las dos FK de esa tabla (`id_libro`, `id_autor`).

## Tarea 4 — Elegir la clave primaria

El gobierno te pide usar el `dni` como clave primaria de `clientes_banco` (el esquema del banco usa `dni VARCHAR(20) NOT NULL UNIQUE` con `id_cliente SERIAL` como PK). Escribe en comentarios los TRES argumentos principales a favor de mantener la clave sustituta `id_cliente` como PK y dejar el `dni` como `UNIQUE`, y da UN caso concreto en el que el `dni` como PK rompería la base.

**Criterio de aceptación:** la respuesta explica al menos: (a) el DNI puede cambiar o corregirse, (b) es un texto largo que encarece índices y joins, (c) hay clientes sin DNI al darlos de alta (extranjeros, menores); el caso concreto debe ser coherente (por ejemplo, corrección de un DNI mal digitado que obligaría a actualizar todas las filas relacionadas).

## Tarea 5 — Índices con justificación

Sobre `tienda.db`, escribe los `CREATE INDEX` que crees conveniente para acelerar estas tres consultas frecuentes, y justifica en comentarios cada índice en una línea: (a) buscar las ventas de un cliente concreto, (b) listar los productos de una categoría ordenados por precio, (c) buscar un cliente por su email. Además indica UNA columna de `clientes` que NO indexarías y por qué.

**Criterio de aceptación:** hay 3 `CREATE INDEX` sobre `ventas(id_cliente)`, `productos(categoria, precio)` (compuesto: sirve para el filtro y para el ORDER BY) y `clientes(email)`, cada uno con su justificación; la columna no indexada debe ser, por ejemplo, `nombre` o `fecha_registro`, con un argumento razonado. Verifica con `EXPLAIN QUERY PLAN` que al menos el índice de `ventas(id_cliente)` se usa ("SEARCH ... USING INDEX").

## Tarea 6 — Diseñar y consultar una relación N:M

La tienda quiere una **lista de deseos**: un cliente puede guardar varios productos y un producto puede estar en la lista de varios clientes. Escribe el `CREATE TABLE` de la tabla de unión `lista_deseos` (con su PK compuesta y sus dos FK), inserta dos deseo: el cliente 1 guarda los productos 3 y 5, y el cliente 2 guarda el producto 3. Después escribe la consulta con JOIN que muestre, para cada producto de la lista del cliente 1, su nombre y precio.

**Criterio de aceptación:** la tabla de unión existe con `PRIMARY KEY (id_cliente, id_producto)` y dos `REFERENCES`; la consulta devuelve 2 filas (`Lampara LED` y `Novela historica`); un INSERT repetido del par (1, 3) es rechazado por el motor.
