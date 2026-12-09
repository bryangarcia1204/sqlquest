-- ============================================================
-- Soluciones SQL del proyecto final BANCOMAX (Módulo 08)
-- Probado sobre banco.db generado con practica/poblar_banco.py
-- Uso: sqlite3 banco.db < retos_sql.sql
-- ============================================================

-- ============================ RETO 1 ============================
-- Saldos totales por sucursal (solo cuentas activas)
SELECT s.nombre AS sucursal, s.ciudad,
       COUNT(c.id_cuenta) AS n_cuentas,
       ROUND(SUM(c.saldo), 2) AS saldo_total
FROM sucursales s
JOIN cuentas c ON c.id_sucursal = s.id_sucursal
WHERE c.estado = 'activa'
GROUP BY s.id_sucursal
ORDER BY saldo_total DESC;

-- ============================ RETO 2 ============================
-- Clientes con préstamos morosos y lo que falta por pagar
SELECT cli.nombre, cli.dni, p.monto, p.tasa_interes,
       ROUND(p.monto - p.pagado, 2) AS pendiente
FROM prestamos p
JOIN clientes_banco cli ON cli.id_cliente = p.id_cliente
WHERE p.estado = 'moroso'
ORDER BY pendiente DESC;

-- ============================ RETO 3 ============================
-- Transacciones por mes (número y monto total)
SELECT strftime('%Y-%m', fecha) AS mes,
       COUNT(*) AS n_transacciones,
       ROUND(SUM(monto), 2) AS monto_total
FROM transacciones
GROUP BY strftime('%Y-%m', fecha)
ORDER BY mes;

-- Comprobación del reto 3: la suma global debe coincidir con los meses
SELECT ROUND(SUM(monto), 2) AS monto_global, COUNT(*) AS n_global
FROM transacciones;

-- ============================ RETO 4 ============================
-- Top 5 clientes por saldo total de todas sus cuentas
SELECT cli.nombre,
       COUNT(c.id_cuenta) AS n_cuentas,
       ROUND(SUM(c.saldo), 2) AS saldo_total
FROM clientes_banco cli
JOIN cuentas c ON c.id_cliente = cli.id_cliente
GROUP BY cli.id_cliente
ORDER BY saldo_total DESC
LIMIT 5;

-- ============================ RETO 5 ============================
-- Depósitos y retiros por sucursal (montos con CASE WHEN)
SELECT s.nombre AS sucursal,
       SUM(CASE WHEN t.tipo = 'deposito' THEN 1 ELSE 0 END) AS n_depositos,
       ROUND(SUM(CASE WHEN t.tipo = 'deposito' THEN t.monto ELSE 0 END), 2) AS total_depositos,
       SUM(CASE WHEN t.tipo = 'retiro' THEN 1 ELSE 0 END) AS n_retiros,
       ROUND(SUM(CASE WHEN t.tipo = 'retiro' THEN t.monto ELSE 0 END), 2) AS total_retiros
FROM sucursales s
JOIN cuentas c     ON c.id_sucursal = s.id_sucursal
JOIN transacciones t ON t.id_cuenta = c.id_cuenta
WHERE t.tipo IN ('deposito', 'retiro')
GROUP BY s.id_sucursal
ORDER BY total_depositos DESC;

-- Comprobación del reto 5: totales globales por tipo
SELECT tipo, COUNT(*), ROUND(SUM(monto), 2) FROM transacciones
WHERE tipo IN ('deposito', 'retiro') GROUP BY tipo;

-- ============================ RETO 6 ============================
-- Cuentas bloqueadas que aún conservan saldo
SELECT c.id_cuenta, cli.nombre, c.saldo, s.nombre AS sucursal
FROM cuentas c
JOIN clientes_banco cli ON cli.id_cliente = c.id_cliente
JOIN sucursales s       ON s.id_sucursal = c.id_sucursal
WHERE c.estado = 'bloqueada' AND c.saldo > 0
ORDER BY c.saldo DESC;

-- ============================ RETO 8 ============================
-- Índice y medición con EXPLAIN QUERY PLAN
-- ANTES del índice (esperamos SCAN de la tabla)
EXPLAIN QUERY PLAN SELECT * FROM transacciones WHERE tipo = 'transferencia';

CREATE INDEX IF NOT EXISTS idx_trans_tipo ON transacciones(tipo);

-- DESPUÉS del índice (esperamos SEARCH ... USING INDEX)
EXPLAIN QUERY PLAN SELECT * FROM transacciones WHERE tipo = 'transferencia';

-- Medición del volumen: cuántas filas filtra realmente
SELECT COUNT(*) FROM transacciones WHERE tipo = 'transferencia';

-- ============================ RETO 11 ============================
-- Informe ejecutivo de morosidad con CASE WHEN
SELECT cli.nombre,
       cli.score_crediticio,
       ROUND(p.monto - p.pagado, 2) AS pendiente,
       CASE WHEN cli.score_crediticio < 500 THEN 'ALTO' ELSE 'MEDIO' END AS riesgo
FROM prestamos p
JOIN clientes_banco cli ON cli.id_cliente = p.id_cliente
WHERE p.estado = 'moroso'
ORDER BY riesgo DESC, pendiente DESC;
