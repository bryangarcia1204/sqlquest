# Enunciado — Proyecto final Bancomax: 12 retos

Trabaja sobre `banco.db` (genera con `python3 -I ../practica/poblar_banco.py --sqlite banco.db` desde esta carpeta, o deja que `ejemplos/proyecto_interactivo.py` lo haga). Cada reto tiene criterios de aceptación; las pistas están agrupadas al final del archivo para que no te las tropieces sin querer.

---

## Reto 1 — Saldos totales por sucursal (SQL)
Devuelve, para cada sucursal, el número de cuentas y la suma de saldos de sus cuentas activas, ordenado por saldo descendente.

**Criterios de aceptación:** una consulta con JOIN entre `sucursales` y `cuentas`; solo cuentas con estado `'activa'`; la suma debe ser superior a 0 y el orden correcto.

## Reto 2 — Clientes morosos (SQL)
Lista los clientes con algún préstamo en estado `'moroso'`: nombre, dni, monto del préstamo, tasa de interés y cuánto falta por pagar (`monto - pagado`), ordenado por lo que falta descendente.

**Criterios:** JOIN entre `prestamos` y `clientes_banco`; filtro por estado; la columna "pendiente" sale de la resta en SQL, no en Python.

## Reto 3 — Transacciones por mes (SQL)
Devuelve el número de transacciones y el monto total agrupados por mes (`strftime('%Y-%m', fecha)`), ordenado cronológicamente.

**Criterios:** JOIN no es necesario (la fecha está en `transacciones`); GROUP BY por mes; la suma total de todos los meses debe equivaler a la suma de `monto` de las 300 transacciones.

## Reto 4 — Top clientes por saldo total (SQL)
Los 5 clientes con mayor saldo total sumando todas sus cuentas (incluye el estado en el resultado). Muestra nombre, número de cuentas y saldo total.

**Criterios:** JOIN `clientes_banco`-`cuentas`, GROUP BY cliente, ORDER BY + LIMIT 5; el saldo total coincide con la suma manual de sus cuentas.

## Reto 5 — Depósitos y retiros por sucursal (SQL)
Por cada sucursal: cuántos depósitos y cuántos retiros registran sus cuentas, y el monto total de cada tipo. (Sugerencia: dos JOINs y GROUP BY por sucursal y tipo, o GROUP BY con `CASE WHEN`.)

**Criterios:** la suma global de los montos debe cuadrar con los depósitos/retiros del total de la tabla `transacciones`; tipos distintos de depósito/retiro se excluyen.

## Reto 6 — Cuentas bloqueadas con saldo (SQL)
Cuentas en estado `'bloqueada'` que aún tienen saldo: id de cuenta, nombre del cliente, saldo y sucursal, ordenado por saldo descendente.

**Criterios:** filtro por estado y saldo > 0; JOIN con cliente y sucursal.

## Reto 7 — Transferencia segura con transacción (Python sqlite3)
Implementa `transferir(conn, id_origen, id_destino, monto)` que mueva dinero en UNA transacción: comprobar que ambas cuentas existen y están `'activa'`, que el monto es positivo y que el saldo origen alcanza; descontar, acreditar e insertar DOS filas en `transacciones` (un `retiro` en el origen y un `deposito` en el destino con `cuenta_destino` cruzada). Si algo falla: `rollback` y mensaje claro. Nada parcial nunca queda guardado.

**Criterios:** `BEGIN`/`commit`/`rollback` correctos; los 4 casos de error cubiertos con mensajes en español; tras una transferencia rechazada el saldo es EXACTAMENTE el anterior; tras una aceptada, origen + destino se conserva.

## Reto 8 — Índice y medición con EXPLAIN QUERY PLAN (SQL)
Elige una consulta frecuente (por ejemplo `SELECT * FROM transacciones WHERE tipo = 'transferencia'`). Ejecuta `EXPLAIN QUERY PLAN` antes de crear un índice, crea el índice apropiado y vuelve a medir. Guarda ambas salidas y explica la diferencia.

**Criterios:** antes debe verse `SCAN` y después `SEARCH ... USING INDEX`; el índice está justificado (columna realmente usada en filtros); se conserva el texto de ambas salidas.

## Reto 9 — Modelo ORM de 3 tablas (Python SQLAlchemy)
Mapea `clientes_banco`, `cuentas` y `transacciones` con `DeclarativeBase`/`Mapped`/`mapped_column`, con `relationship`/`ForeignKey` navegables en ambas direcciones (cliente.cuentas, cuenta.cliente, cuenta.transacciones). Con el modelo, responde: saldo total por cliente (agregación desde el ORM) y las últimas 5 transacciones de una cuenta concreta.

**Criterios:** 3 clases con sus relaciones; no se escribe JOIN a mano para navegar; la agregación usa `func.sum`; los resultados coinciden con la consulta SQL equivalente del reto 4.

## Reto 10 — Transferencia con el ORM (Python SQLAlchemy)
Reimplementa el reto 7 con la `Session` de SQLAlchemy: leer las cuentas, validar, modificar saldos, insertar las transacciones y `commit`/`rollback`. La versión resuelta está en `ejemplos/transferencia_orm.py`.

**Criterios:** un solo `commit` al final; `rollback` ante cualquier fallo de negocio; el saldo resultante coincide con el reto 7 para la misma operación.

## Reto 11 — Informe ejecutivo de morosidad (SQL o Python)
Un informe para la dirección: para cada cliente con préstamo `'moroso'`, su score crediticio, el total pendiente, y una columna "riesgo" que sea `ALTO` si el score es menor que 500 y `MEDIO` en caso contrario. Ordena por riesgo y pendiente.

**Criterios:** usa `CASE WHEN` para el riesgo; combina los datos del reto 2 con `score_crediticio`; la consulta es reproducible (misma entrada, misma salida).

## Reto 12 — Mini-API de cuentas segura (PHP PDO)
Endpoint `api_banco.php` que recibe `?id_cliente=N` y devuelve JSON con las cuentas de ese cliente (id, tipo, saldo, estado) y el saldo total. Seguridad: el id se convierte a entero antes de tocar SQL, la consulta es preparada, los errores devuelven un JSON genérico sin el mensaje del motor, y respuestas con códigos HTTP correctos (200/400/404/500).

**Criterios:** `prepare` + `execute` con parámetro; nada concatenado al SQL; un id no numérico produce 400; un cliente inexistente produce 404; el JSON es válido (se puede decodificar).

---

# Pistas (léelas solo si te atascas)

- **Reto 1:** `JOIN sucursales s ON c.id_sucursal = s.id_sucursal ... GROUP BY s.id_sucursal` con `WHERE c.estado = 'activa'`.
- **Reto 2:** el "pendiente" es `p.monto - p.pagado`; filtra `p.estado = 'moroso'`.
- **Reto 3:** `strftime('%Y-%m', fecha)` en SQLite es el equivalente de `DATE_FORMAT`/`to_char` en otros motores.
- **Reto 4:** `SUM(c.saldo)` con `GROUP BY cli.id_cliente ORDER BY SUM(c.saldo) DESC LIMIT 5`.
- **Reto 5:** si te lía el GROUP BY doble, usa `SUM(CASE WHEN t.tipo='deposito' THEN t.monto ELSE 0 END)` por sucursal.
- **Reto 6:** dos condiciones en el WHERE y dos JOINs.
- **Reto 7:** todo el trabajo dentro de `BEGIN ... commit`; si cualquier validación falla, `rollback` antes de salir. Usa `?` siempre.
- **Reto 8:** `EXPLAIN QUERY PLAN SELECT ... ;` y luego `CREATE INDEX idx_trans_tipo ON transacciones(tipo);` y repite el EXPLAIN.
- **Reto 9:** elige bien los tipos: `saldo: Mapped[float]`, `estado: Mapped[str]`; `mapped_column(ForeignKey("clientes_banco.id_cliente"))` en la tabla hija.
- **Reto 10:** modifica los objetos y deja que la sesión genere los UPDATE; las filas nuevas con `session.add()`.
- **Reto 11:** `CASE WHEN score < 500 THEN 'ALTO' ELSE 'MEDIO' END AS riesgo`.
- **Reto 12:** empieza del `pdo_ventas_api.php` del módulo 05; aquí solo hay un GET, pero la validación de `$_GET['id_cliente']` con `ctype_digit` + `(int)` es obligatoria.
