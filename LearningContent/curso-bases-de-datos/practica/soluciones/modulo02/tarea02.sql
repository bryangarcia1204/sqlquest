-- =====================================================================
-- Tarea 2 — Solución: LEFT JOIN para encontrar lo que falta
-- Clientes sin ninguna venta: el LEFT JOIN conserva a TODOS los
-- clientes y las que no tienen pareja quedan con NULL en ventas.
-- Resultado: 2 filas (Andres Silva, Camila Reyes).
-- =====================================================================

SELECT c.id_cliente, c.nombre, c.ciudad
FROM clientes c
LEFT JOIN ventas v ON v.id_cliente = c.id_cliente
WHERE v.id_venta IS NULL
ORDER BY c.nombre;
