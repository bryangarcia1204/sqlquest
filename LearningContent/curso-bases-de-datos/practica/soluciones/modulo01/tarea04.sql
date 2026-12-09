-- =====================================================================
-- Tarea 4 — Solución: INSERT de un producto nuevo
-- No indicamos id_producto: al ser INTEGER PRIMARY KEY en SQLite,
-- el motor genera el siguiente número libre (16).
-- =====================================================================

INSERT INTO productos (nombre, categoria, precio, stock)
VALUES ('Cable USB-C', 'Electronica', 12.50, 100);

-- Verificación: debe devolver 16 filas en total y el id 16 al final.
SELECT id_producto, nombre, categoria, precio, stock
FROM productos
ORDER BY id_producto;
