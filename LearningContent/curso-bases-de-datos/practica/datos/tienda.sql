-- =====================================================
-- SEED UNIVERSAL: tienda.sql
-- Sirve para SQLite, MySQL y PostgreSQL (tipos ANSI comunes)
-- Uso:
--   SQLite:      sqlite3 tienda.db < tienda.sql
--   MySQL:       mysql -u root -p < tienda.sql
--   PostgreSQL:  psql -U postgres -f tienda.sql
-- =====================================================

DROP TABLE IF EXISTS ventas;
DROP TABLE IF EXISTS productos;
DROP TABLE IF EXISTS clientes;

CREATE TABLE clientes (
    id_cliente     INTEGER PRIMARY KEY,
    nombre         VARCHAR(100)  NOT NULL,
    email          VARCHAR(150)  NOT NULL UNIQUE,
    ciudad         VARCHAR(80),
    fecha_registro DATE,
    edad           INTEGER CHECK (edad >= 18)
);

CREATE TABLE productos (
    id_producto INTEGER PRIMARY KEY,
    nombre      VARCHAR(150) NOT NULL,
    categoria   VARCHAR(60),
    precio      DECIMAL(10,2) NOT NULL CHECK (precio >= 0),
    stock       INTEGER DEFAULT 0
);

CREATE TABLE ventas (
    id_venta     INTEGER PRIMARY KEY,
    id_cliente   INTEGER NOT NULL REFERENCES clientes(id_cliente),
    id_producto  INTEGER NOT NULL REFERENCES productos(id_producto),
    cantidad     INTEGER NOT NULL CHECK (cantidad > 0),
    fecha        DATE,
    total        DECIMAL(10,2)
);

-- Copia aqui las filas de clientes.csv, productos.csv y ventas.csv
-- (los modulos 01 y 02 incluyen el generador que las inserta automaticamente)
