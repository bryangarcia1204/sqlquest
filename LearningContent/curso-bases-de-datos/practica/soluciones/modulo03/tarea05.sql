-- =====================================================================
-- Tarea 5 — Solución: índices para tienda.db, con justificación
-- =====================================================================

-- (a) Buscar las ventas de un cliente concreto: la columna de filtro y de
--     JOIN de la consulta mas frecuente de la tienda.
CREATE INDEX IF NOT EXISTS idx_ventas_cliente ON ventas(id_cliente);

-- (b) Listar productos de una categoria ordenados por precio: un indice
--     COMPUESTO sirve para el filtro (categoria) Y para el ORDER BY
--     (precio) sin ordenar de nuevo.
CREATE INDEX IF NOT EXISTS idx_productos_categoria_precio
    ON productos(categoria, precio);

-- (c) Buscar un cliente por email: login por email es una lectura critica
--     que hoy obligaria a recorrer la tabla completa (el UNIQUE de
--     clientes.email ya crea un indice, pero se declara explicito para
--     dejarlo documentado; con UNIQUE + CREATE INDEX no duplica trabajo
--     en SQLite porque el indice del UNIQUE ya existe).
CREATE INDEX IF NOT EXISTS idx_clientes_email ON clientes(email);

-- NO indexaria clientes.nombre: los reportes agrupan y ordenan por
-- ciudad o por gasto, no se busca "el cliente cuyo nombre es exactamente
-- X" en el flujo de la aplicacion, y cada indice extra penaliza todos los
-- INSERT/UPDATE/DELETE de la tabla. (fecha_registro tampoco aporta: se
-- usa poco y la tabla tiene solo 20 filas.)

-- Verificación con EXPLAIN QUERY PLAN (debe decir USING INDEX):
EXPLAIN QUERY PLAN
SELECT v.id_venta, v.total FROM ventas v WHERE v.id_cliente = 14;

EXPLAIN QUERY PLAN
SELECT nombre, precio FROM productos
WHERE categoria = 'Libros' ORDER BY precio DESC;
