# Soluciones del Proyecto Final Bancomax (Módulo 08)

Mapa de los 12 retos y dónde está cada solución (todas probadas):

| Reto | Solución | Estado |
| --- | --- | --- |
| 1. Saldos por sucursal | `retos_sql.sql` (bloque RETO 1) | Probado: 3 sucursales con totales correctos |
| 2. Clientes morosos | `retos_sql.sql` (bloque RETO 2) | Probado: 4 morosos con pendiente calculado en SQL |
| 3. Transacciones por mes | `retos_sql.sql` (bloque RETO 3 + comprobación) | Probado: los meses cuadran con el total global |
| 4. Top clientes por saldo | `retos_sql.sql` (bloque RETO 4) | Probado; coincide con la versión ORM del reto 9 |
| 5. Depósitos y retiros por sucursal | `retos_sql.sql` (bloque RETO 5 + comprobación) | Probado contra totales globales por tipo |
| 6. Cuentas bloqueadas con saldo | `retos_sql.sql` (bloque RETO 6) | Probado: 4 cuentas |
| 7. Transferencia segura (sqlite3) | `retos_python.py`, función `transferir()` + `reto_7()` | Probado: 4 casos de error y 1 válido, saldos intactos tras cada rechazo |
| 8. Índice y EXPLAIN QUERY PLAN | `retos_sql.sql` (bloque RETO 8) | Probado: pasa de `SCAN transacciones` a `SEARCH ... USING INDEX idx_trans_tipo` |
| 9. Modelo ORM de 3 tablas | `retos_python.py`, clases `ClienteBanco`, `Cuenta`, `Transaccion` (+ `Sucursal` y `Prestamo`) y `reto_9()` | Probado: navegación de relaciones y agregación con `func.sum` |
| 10. Transferencia con el ORM | `retos_python.py`, `transferir_orm()` + `reto_10()` | Probado: commit/rollback y suma de saldos conservada |
| 11. Informe de morosidad | `retos_sql.sql` (bloque RETO 11) | Probado: CASE WHEN con riesgo ALTO/MEDIO |
| 12. Mini-API PHP segura | `../../08_proyecto_final_banco/ejemplos/api_banco.php` (código PHP revisado a mano; este entorno no tiene intérprete de PHP) | Sintaxis revisada; requiere PHP 8 + pdo_sqlite |

Cómo ejecutar:

```bash
# Retos SQL (y el EXPLAIN del reto 8):
python3 -I ../../scripts/probar_retos_sql.py   # o sqlite3 banco.db < retos_sql.sql

# Retos Python (7, 9 y 10; crea banco.db en esta carpeta si falta):
python3 -I retos_python.py
```

Nota de DBA: el poblador `practica/poblar_banco.py` convierte `BIGSERIAL` en
`BIGINTEGER`, y SQLite solo autoincrementa con el tipo exacto `INTEGER
PRIMARY KEY`, así que `id_transaccion` queda NULL. `retos_python.py` y el
script interactivo del módulo reparan la tabla automáticamente al arrancar
(`reparar_ids_transacciones`), conservando datos e índices.
