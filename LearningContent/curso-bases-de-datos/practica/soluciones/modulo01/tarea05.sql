-- =====================================================================
-- Tarea 5 — Solución: UPDATE con WHERE
-- +10 unidades de stock a los 5 productos de la categoría 'Libros'.
-- Un UPDATE sin WHERE habría cambiado TODOS los productos.
-- =====================================================================

UPDATE productos
SET stock = stock + 10
WHERE categoria = 'Libros';

-- Verificación: Teclado mecanico 17->27, Balon profesional 110->120,
-- Peluche gigante 55->65, Silla ergonomica 97->107, Termo acero 64->74.
SELECT nombre, stock
FROM productos
WHERE categoria = 'Libros'
ORDER BY nombre;
