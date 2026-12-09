-- =====================================================================
-- Tarea 3 — Solución: GROUP BY con COUNT y SUM
-- Ventas e ingresos por categoría de producto.
-- Resultado: Juguetes 27 / 39877.16, Libros 16 / 18558.49,
--            Electronica 6 / 11491.31, Hogar 11 / 10240.87.
-- =====================================================================

SELECT p.categoria,
       COUNT(*)            AS n_ventas,
       ROUND(SUM(v.total), 2) AS ingresos
FROM ventas v
JOIN productos p ON p.id_producto = v.id_producto
GROUP BY p.categoria
ORDER BY ingresos DESC;
