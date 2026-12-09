# Módulo 08 — Proyecto final: Bancomax

## Recordatorio rápido de lo que ya sabes

Llegas al proyecto final con todas las piezas: SQL básico e intermedio (módulos 01 y 02), diseño y normalización (03), ORM en Python con SQLAlchemy (04), PDO y Eloquent en PHP (05) y seguridad contra inyección SQL (06). Además viste los modelos NoSQL (07) para saber cuándo NO usar SQL. Este proyecto une todo en un escenario realista.

## Descripción del proyecto

Eres el **DBA y desarrollador junior de Bancomax**, un banco ficticio con 3 sucursales. Te han entregado la base de datos empresarial con su esquema en `practica/datos/esquema_banco.sql` y un poblador con datos de prueba en `practica/poblar_banco.py`. Tu trabajo, tal como ocurre en un equipo real, tiene tres frentes:

1. **Analítica**: los directivos quieren informes sobre saldos, morosidad y movimientos. Responde con consultas SQL sobre el esquema.
2. **Desarrollo**: implementar transferencias entre cuentas de forma segura (transacciones con rollback) y una capa de acceso con ORM.
3. **Operaciones y seguridad**: añadir índices donde hagan falta, medirlos con `EXPLAIN QUERY PLAN`, y preparar una API de consulta que no pueda ser atacada con inyección SQL.

Es un proyecto guiado: los 12 retos están numerados y escalonados en `enunciado.md`, cada uno con criterios de aceptación. Las soluciones completas están en `practica/soluciones/modulo08/`, pero se recomienda intentarlo primero.

## El esquema BANCOMAX

Cinco tablas relacionadas (recuerda el diagrama de claves foráneas del módulo 03):

- **sucursales** (id_sucursal, nombre, ciudad, gerente, fecha_apertura): 3 filas.
- **clientes_banco** (id_cliente, nombre, dni, email, telefono, score_crediticio, fecha_alta): 12 clientes con score de 300 a 850.
- **cuentas** (id_cuenta, id_cliente, id_sucursal, tipo, moneda, saldo, estado, creada_en): entre 1 y 3 cuentas por cliente; tipos `ahorro`, `corriente`, `plazo`; estado `activa` o `bloqueada`.
- **transacciones** (id_transaccion, id_cuenta, tipo, monto, cuenta_destino, descripcion, fecha): 300 movimientos de tipos `deposito`, `retiro`, `transferencia` y `comision`.
- **prestamos** (id_prestamo, id_cliente, monto, tasa_interes, plazos, pagado, estado): 8 préstamos con estado `vigente`, `pagado` o `moroso`.

Un detalle importante de SQLite (y de cualquier motor): el CHECK de `saldo >= 0` existe en el esquema, pero la lógica de negocio "una transferencia debe descontar y cargar en la misma operación" la implementa TU código con transacciones. Ese es el corazón del reto 7.

## Pasos guiados

### Paso 1 — Generar la base de datos

```bash
cd practica
python3 -I poblar_banco.py --sqlite banco.db
```

Esto crea `banco.db` en SQLite con todos los datos (el script adapta el SQL de PostgreSQL del esquema: `SERIAL` pasa a `INTEGER`, etc.). Si borras el archivo, puedes regenerarlo; los datos salen de una semilla fija (`random.seed(7)`), así que siempre salen iguales. El script `ejemplos/proyecto_interactivo.py` lo invoca automáticamente si la base no existe.

### Paso 2 — Explorar el esquema

Antes de escribir una sola consulta, mira qué hay:

```bash
sqlite3 banco.db ".tables"
sqlite3 banco.db ".schema cuentas"
sqlite3 banco.db "SELECT COUNT(*) FROM transacciones;"
```

O desde Python: `sqlite3.connect("banco.db")` y `SELECT name FROM sqlite_master WHERE type='table'`. Anota los nombres reales de columnas: la mayoría de los errores de este proyecto son de nombres, no de lógica.

### Paso 3 — Consultas analíticas (retos 1 a 6)

Son consultas SQL que usan JOIN, GROUP BY, funciones de agregación y funciones de fecha (`strftime('%Y-%m', fecha)` para agrupar por mes en SQLite). Escribe cada consulta en un archivo `retos.sql` propio y comprueba que los totales cuadrán con conteos simples (`SELECT COUNT(*) FROM transacciones` debe dar 300).

### Paso 4 — Transacción segura de transferencia (retos 7 y 10)

La transferencia entre dos cuentas debe ser **atómica**: o se descuenta el origen y se acredita el destino, o no pasa nada. Con sqlite3:

```python
try:
    cur.execute("BEGIN")
    # comprobar saldo y estado de las dos cuentas (SELECT con ?)
    # UPDATE saldo origen, UPDATE saldo destino, INSERT en transacciones
    conn.commit()
except Exception:
    conn.rollback()
```

Con SQLAlchemy (módulo 04) la misma lógica con `session.commit()` y `session.rollback()`. El script `ejemplos/transferencia_orm.py` tiene la versión resuelta y probada. Piensa también en los casos de error: cuenta inexistente, cuenta bloqueada, saldo insuficiente, monto negativo.

### Paso 5 — Índices y medición (reto 8)

SQLite permite ver el plan de ejecución:

```sql
EXPLAIN QUERY PLAN SELECT * FROM transacciones WHERE id_cuenta = 5;
```

Crea un índice nuevo (por ejemplo sobre `transacciones(tipo)` o `cuentas(saldo)`), vuelve a ejecutar el EXPLAIN y compara: pasa de `SCAN` a `SEARCH ... USING INDEX`. La mejora real se mide en consultas grandes; aquí la demonstración con el plan ya es el criterio de aceptación.

### Paso 6 — Migración a ORM (retos 9 y 10)

Mapea al menos 3 tablas (`clientes_banco`, `cuentas`, `transacciones`) con `DeclarativeBase`, `Mapped` y `mapped_column`, con las relaciones `relationship` y `ForeignKey` del módulo 04. Con el modelo montado, responde una consulta analítica desde el ORM (JOIN + GROUP BY con `func`) y rehaz la transferencia de la sesión del ORM.

### Paso 7 — Mini-API PHP segura (reto 12)

Con PDO sobre la misma `banco.db` (módulo 05), implementa un endpoint que devuelva en JSON las cuentas de un cliente (`/cuentas.php?id_cliente=5`) con prepared statements y validación del parámetro, siguiendo el módulo 06: id convertido a entero, mensaje genérico de error y ningún dato del usuario dentro del SQL. Se prueba con `php -S localhost:8000 api_banco.php` y `curl`.

## Entregables

1. **`retos.sql`** con las consultas de los retos 1-6 y 8 (incluido el EXPLAIN antes y después del índice).
2. **`transferencia.py`**: función `transferir(origen, destino, monto)` con transacción, que devuelva éxito o un mensaje de error claro por cada caso.
3. **`modelos_orm.py`**: modelos SQLAlchemy de 3 tablas + 2 consultas analíticas desde el ORM.
4. **`api_cuentas.php`**: el endpoint seguro con PDO.
5. Un breve documento de decisiones: qué índices añadiste y por qué, qué errores contempla tu transferencia.

## Rúbrica de evaluación

| Criterio | Puntos | Qué se mira |
| --- | --- | --- |
| Consultas SQL correctas | 30 | resultados correctos, JOINs bien construidos, agrupaciones que cuadran con los totales (300 transacciones) |
| Transferencia segura | 25 | transacción atómica, rollback en todos los casos de error, saldo final coherente, sin inyección |
| ORM | 15 | 3 tablas mapeadas, relaciones navegables, al menos una agregación desde el ORM |
| Índices y plan | 10 | índice justificado, EXPLAIN antes/después capturado, mejora explicada |
| API PHP segura | 15 | prepared statements, validación de entrada, errores genéricos, JSON correcto |
| Calidad general | 5 | código en español claro, sin emojis, comentarios donde aportan |

Aprobado con 55 puntos; destacar con 80+. No es una carrera de líneas de código: una consulta correcta de 5 líneas vale más que una de 30 con resultados mal.

## Cronograma sugerido

Piensa el proyecto como una semana de trabajo real:

- **Día 1**: genera `banco.db`, explora el esquema y deja resueltos los retos 1, 2 y 3 (los más directos). Verifica cada resultado con un conteo simple antes de seguir.
- **Día 2**: retos 4, 5, 6 y 11 (los analíticos con más JOIN). En este punto ya tienes el informe completo para "la dirección".
- **Día 3**: reto 7 (transferencia con sqlite3) y reto 8 (índice con EXPLAIN). Prueba cada caso de error de la transferencia uno por uno.
- **Día 4**: retos 9 y 10 (ORM). Migra lo que ya funciona a SQLAlchemy y comprueba que los números coinciden con tu versión SQL.
- **Día 5**: reto 12 (API PHP) y el documento de decisiones. Revisa el checklist de seguridad del módulo 06 contra tu propio código antes de entregar.

## Cómo comparar tus resultados

El script `ejemplos/proyecto_interactivo.py` ejecuta los 12 retos resueltos en orden, sobre la misma base que tú usarás. No lo uses para copiar: úsalo al final, como el corrector automático de un examen. Si tu reto 4 da otros cinco clientes que el interactivo, una de las dos consultas está mal, y encontrar cuál es exactamente el ejercicio que forma DBAs.

## Recursos del módulo

- `enunciado.md`: los 12 retos con criterios de aceptación y pistas al final del archivo.
- `ejemplos/proyecto_interactivo.py`: menú que ejecuta el flujo completo de retos resueltos sobre `banco.db` (la genera si falta). Ideal para comparar tus resultados.
- `ejemplos/transferencia_orm.py` y `ejemplos/api_banco.php`: las piezas de transferencia y API resueltas.
- `practica/soluciones/modulo08/`: `retos_sql.sql` (retos 1-6 y 8) y `retos_python.py` (transferencia, ORM y verificaciones), ambos probados.
