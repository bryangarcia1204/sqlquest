-- =====================================================================
-- Tarea 4 — Solución: GROUP BY + HAVING
-- Ciudades con 7 ventas o más. HAVING filtra los GRUPOS después de
-- calcularlos (WHERE habría filtrado filas antes de agrupar).
-- Resultado: Santiago 14, Lima 12, Quito 10, Buenos Aires 8,
--            Guadalajara 7.
-- =====================================================================

SELECT c.ciudad,
       COUNT(*) AS n_ventas
FROM ventas v
JOIN clientes c ON c.id_cliente = v.id_cliente
GROUP BY c.ciudad
HAVING COUNT(*) >= 7
ORDER BY n_ventas DESC;
