-- =====================================================================
-- Tarea 3 — Solución: ORDER BY + LIMIT
-- Los 5 clientes más jóvenes.
-- Resultado esperado: 5 filas con edades 20, 20, 23, 24 y 27.
-- (Diego Soto y Felipe Herrera comparten los 20 anios; entre ellos
-- el orden es indiferente, por eso también ordenamos por nombre
-- para que el resultado sea reproducible.)
-- =====================================================================

SELECT nombre, edad, ciudad
FROM clientes
ORDER BY edad ASC, nombre ASC
LIMIT 5;
