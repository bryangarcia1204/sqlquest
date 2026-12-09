-- =====================================================================
-- Tarea 7 — Solución: CREATE TABLE con restricciones
-- Las restricciones (CHECK, UNIQUE, NOT NULL) hacen imposible guardar
-- datos inválidos: el motor rechaza el INSERT con un error claro.
--
-- Esta parte crea la tabla e inserta la reseña VÁLIDA.
-- Los tres INSERT inválidos se demuestran en el verificador Python
-- (verificar_modulo01.py), porque un script SQL se corta al primer error.
-- =====================================================================

CREATE TABLE resenas (
    id_resena   INTEGER PRIMARY KEY,
    id_producto INTEGER      NOT NULL,
    autor       VARCHAR(100) NOT NULL,
    puntuacion  INTEGER      NOT NULL CHECK (puntuacion BETWEEN 1 AND 5),
    comentario  VARCHAR(500),
    UNIQUE (id_producto, autor)   -- el mismo autor no resenia dos veces el mismo producto
);

-- INSERT válido: la reseña queda guardada.
INSERT INTO resenas (id_producto, autor, puntuacion, comentario)
VALUES (1, 'Ana Torres', 4, 'Muy resistente');

-- Verificación: la tabla tiene 1 fila.
SELECT * FROM resenas;

-- Los tres intentos que el motor debe RECHAZAR (pruébalos uno a uno,
-- cada uno lanza un error y anula esa inserción):
--   a) puntuación fuera de rango  -> viola CHECK:
--      INSERT INTO resenas (id_producto, autor, puntuacion) VALUES (1, 'Luis Gomez', 9);
--   b) reseña repetida            -> viola UNIQUE:
--      INSERT INTO resenas (id_producto, autor, puntuacion) VALUES (1, 'Ana Torres', 2);
--   c) reseña sin autor           -> viola NOT NULL:
--      INSERT INTO resenas (id_producto, autor, puntuacion) VALUES (1, NULL, 3);
