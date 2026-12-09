-- =====================================================================
-- Tarea 8 — Solución: UPDATE que recalcula el total de cada venta
-- total debe ser cantidad * precio del producto vendido.
-- En SQLite moderno se puede usar la forma UPDATE ... FROM (3.33+);
-- abajo se incluye también la forma clásica con subconsulta correlacionada,
-- válida en cualquier motor.
-- =====================================================================

-- Control previo: cuántas ventas tienen un total descuadrado (60 al inicio).
SELECT COUNT(*) AS ventas_descuadradas
FROM ventas v
JOIN productos p ON p.id_producto = v.id_producto
WHERE v.total <> ROUND(v.cantidad * p.precio, 2);

-- Forma moderna (SQLite 3.33+, PostgreSQL, MySQL 8):
UPDATE ventas
SET total = ROUND(ventas.cantidad * p.precio, 2)
FROM productos AS p
WHERE ventas.id_producto = p.id_producto;

-- Forma clásica alternativa (comentada: elige UNA de las dos formas):
-- UPDATE ventas
-- SET total = ROUND(
--     cantidad * (SELECT precio FROM productos WHERE id_producto = ventas.id_producto),
--     2
-- );

-- Control final: debe devolver 0 (ningún descuadre).
SELECT COUNT(*) AS ventas_descuadradas
FROM ventas v
JOIN productos p ON p.id_producto = v.id_producto
WHERE v.total <> ROUND(v.cantidad * p.precio, 2);

-- Muestra de 5 ventas recalculadas.
SELECT v.id_venta, v.cantidad, p.nombre AS producto, p.precio, v.total
FROM ventas v
JOIN productos p ON p.id_producto = v.id_producto
ORDER BY v.id_venta
LIMIT 5;
