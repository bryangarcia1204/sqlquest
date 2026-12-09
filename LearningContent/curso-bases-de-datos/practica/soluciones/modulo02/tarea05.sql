-- =====================================================================
-- Tarea 5 — Solución: Top-N con GROUP BY + ORDER BY + LIMIT
-- Los 5 productos con más ingresos. El LIMIT 5 sobre el ORDER BY
-- DESC es la forma clásica de hacer un ranking "top 5".
-- Resultado: primero "Manual de Python" (10 ventas, 19429.37); luego
-- Novela historica, Auriculares BT, Balon profesional y Lampara LED.
-- =====================================================================

SELECT p.nombre,
       COUNT(*)               AS n_ventas,
       ROUND(SUM(v.total), 2) AS ingresos
FROM ventas v
JOIN productos p ON p.id_producto = v.id_producto
GROUP BY p.id_producto, p.nombre
ORDER BY ingresos DESC
LIMIT 5;
