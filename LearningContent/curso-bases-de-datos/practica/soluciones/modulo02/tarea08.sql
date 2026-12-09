-- =====================================================================
-- Tarea 8 — Solución: transacción BEGIN/COMMIT/ROLLBACK
-- Paso A: registrar una venta y descontar stock ATOMICAMENTE.
-- Paso B: intento inválido (cantidad 0) que provoca el rechazo del
--         CHECK y, dentro de la transacción, un ROLLBACK.
-- =====================================================================

-- ---------- Paso A: transacción válida ----------
BEGIN;

INSERT INTO ventas (id_cliente, id_producto, cantidad, fecha, total)
VALUES (14, 1, 2, DATE('now'),
        ROUND(2 * (SELECT precio FROM productos WHERE id_producto = 1), 2));

UPDATE productos
SET stock = stock - 2
WHERE id_producto = 1;

COMMIT;

-- Control: 61 ventas y stock de Teclado mecanico = 15.
SELECT 'ventas' AS tabla, COUNT(*) AS filas FROM ventas
UNION ALL
SELECT 'stock Teclado mecanico', stock FROM productos WHERE id_producto = 1;

-- ---------- Paso B: intento inválido + ROLLBACK ----------
-- Ejecuta estas 4 sentencias juntas (una sesión de consola o un script):
--   BEGIN;
--   INSERT INTO ventas (id_cliente, id_producto, cantidad, fecha, total)
--   VALUES (14, 1, 0, DATE('now'), 0);      -- rechazado: CHECK (cantidad > 0)
--   ROLLBACK;                                -- deshace lo que quedara a medias
--   SELECT COUNT(*) FROM ventas;             -- sigue habiendo 61 filas
--
-- En Python se ve así (el rollback va en el bloque except):
--   cur.execute("BEGIN")
--   try:
--       cur.execute("INSERT INTO ventas (...) VALUES (...)")
--       cur.execute("UPDATE productos SET stock = stock - ? WHERE id_producto = ?", ...)
--       conn.commit()      # COMMIT
--   except sqlite3.Error:
--       conn.rollback()    # ROLLBACK: la base queda exactamente como antes
