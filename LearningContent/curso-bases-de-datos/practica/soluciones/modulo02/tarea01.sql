-- =====================================================================
-- Tarea 1 — Solución: INNER JOIN de tres tablas
-- Cada venta con el nombre del cliente y del producto, por fecha.
-- Resultado: 60 filas; primera la venta 39 (2025-01-01, Bruno Castro,
-- Termo acero).
-- =====================================================================

SELECT c.nombre  AS cliente,
       p.nombre  AS producto,
       v.cantidad,
       v.total,
       v.fecha
FROM ventas v
INNER JOIN clientes c  ON c.id_cliente  = v.id_cliente
INNER JOIN productos p ON p.id_producto = v.id_producto
ORDER BY v.fecha, v.id_venta;
