-- =====================================================================
-- Tarea 6 — Solución: subconsulta como condición del HAVING
-- Clientes cuyo gasto total supera el ticket promedio de todas las
-- ventas (la subconsulta calcula AVG(total) = 1336.13; no se escribe
-- el número a mano).
-- Resultado: 14 clientes; mayores: Bruno Castro 10051.30,
--            Luis Gomez 9970.10, Jorge Ramos 7353.29.
-- =====================================================================

SELECT c.nombre,
       ROUND(SUM(v.total), 2) AS gasto
FROM clientes c
JOIN ventas v ON v.id_cliente = c.id_cliente
GROUP BY c.id_cliente, c.nombre
HAVING SUM(v.total) > (SELECT AVG(total) FROM ventas)
ORDER BY gasto DESC;
