-- =====================================================================
-- Tarea 2 — Solución: filtro con WHERE
-- Productos con precio mayor que 500, del más caro al más barato.
-- Resultado esperado: 8 filas; primera "Manual de Python | 896.53",
-- última "Raqueta tenis | 613.85".
-- =====================================================================

SELECT nombre, precio
FROM productos
WHERE precio > 500
ORDER BY precio DESC;
