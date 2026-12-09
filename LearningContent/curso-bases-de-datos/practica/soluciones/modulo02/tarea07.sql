-- =====================================================================
-- Tarea 7 — Solución: vista resumen_clientes
-- La vista guarda la consulta con nombre y luego se consulta como
-- una tabla. LEFT JOIN + COALESCE hacen que quien no compró aparezca
-- con 0 compras y 0 gasto (no con NULL).
-- =====================================================================

-- Si la vista existiera de una ejecución anterior, se elimina primero:
DROP VIEW IF EXISTS resumen_clientes;

CREATE VIEW resumen_clientes AS
SELECT c.id_cliente,
       c.nombre,
       c.ciudad,
       COUNT(v.id_venta)         AS n_compras,
       COALESCE(SUM(v.total), 0) AS gasto
FROM clientes c
LEFT JOIN ventas v ON v.id_cliente = c.id_cliente
GROUP BY c.id_cliente, c.nombre, c.ciudad;

-- La vista tiene 20 filas (un resumen por cliente):
SELECT COUNT(*) AS filas_de_la_vista FROM resumen_clientes;

-- Clientes con cero compras, consultando SOLO la vista:
SELECT nombre, ciudad, n_compras, gasto
FROM resumen_clientes
WHERE n_compras = 0
ORDER BY nombre;
