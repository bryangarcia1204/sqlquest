-- =====================================================================
-- Tarea 6 — Solución: lista de deseos (relación N:M sobre tienda.db)
-- =====================================================================

PRAGMA foreign_keys = ON;

DROP TABLE IF EXISTS lista_deseos;

CREATE TABLE lista_deseos (
    id_cliente  INTEGER NOT NULL REFERENCES clientes(id_cliente),
    id_producto INTEGER NOT NULL REFERENCES productos(id_producto),
    agregado_en DATE DEFAULT CURRENT_DATE,
    PRIMARY KEY (id_cliente, id_producto)   -- el par no puede repetirse
);

-- El cliente 1 (Ana Torres) guarda los productos 3 y 5; el cliente 2
-- (Luis Gomez) guarda el producto 3.
INSERT INTO lista_deseos (id_cliente, id_producto) VALUES (1, 3);
INSERT INTO lista_deseos (id_cliente, id_producto) VALUES (1, 5);
INSERT INTO lista_deseos (id_cliente, id_producto) VALUES (2, 3);

-- Consulta del N:M: la lista de deseos del cliente 1 con nombre y precio.
SELECT c.nombre AS cliente, p.nombre AS producto, p.precio
FROM lista_deseos ld
JOIN clientes  c ON c.id_cliente  = ld.id_cliente
JOIN productos p ON p.id_producto = ld.id_producto
WHERE ld.id_cliente = 1
ORDER BY p.precio DESC;

-- Comprobación de la PK compuesta: este INSERT debe ser RECHAZADO
-- (el par (1, 3) ya existe). Ejecutalo aparte para ver el error:
--   INSERT INTO lista_deseos (id_cliente, id_producto) VALUES (1, 3);
