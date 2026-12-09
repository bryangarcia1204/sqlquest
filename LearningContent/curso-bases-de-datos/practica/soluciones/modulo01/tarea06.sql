-- =====================================================================
-- Tarea 6 — Solución: DELETE con subconsulta (mirar antes de borrar)
-- Paso 1: SELECT con el mismo WHERE del futuro DELETE, para comprobar
--         exactamente qué filas se van a borrar.
-- Paso 2: el DELETE propiamente dicho.
-- =====================================================================

-- Paso 1: control previo (debe listar Andres Silva y Camila Reyes).
SELECT id_cliente, nombre, ciudad
FROM clientes
WHERE id_cliente NOT IN (SELECT id_cliente FROM ventas);

-- Paso 2: borrado seguro.
DELETE FROM clientes
WHERE id_cliente NOT IN (SELECT id_cliente FROM ventas);

-- Verificación: 18 clientes y 60 ventas intactas.
SELECT 'clientes' AS tabla, COUNT(*) AS filas FROM clientes
UNION ALL
SELECT 'ventas', COUNT(*) FROM ventas;
