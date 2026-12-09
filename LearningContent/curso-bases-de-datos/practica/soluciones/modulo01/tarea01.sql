-- =====================================================================
-- Tarea 1 — Solución: primera proyección con SELECT
-- Nombre y ciudad de todos los clientes, ordenados por nombre.
-- Resultado esperado: 20 filas; la primera es "Ana Torres | Bogota".
-- =====================================================================

SELECT nombre, ciudad
FROM clientes
ORDER BY nombre ASC;
