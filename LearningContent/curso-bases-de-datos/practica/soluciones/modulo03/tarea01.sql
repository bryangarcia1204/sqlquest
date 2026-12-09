-- =====================================================================
-- Tarea 1 — Solución: normalizar la tabla de pagos (3FN)
--
-- Original desnormalizado:
--   pagos(id_pago, nombre_cliente, email_cliente, concepto, monto,
--         fecha, banco, comision_banco)
--
-- Analisis de dependencias:
--   * nombre_cliente, email_cliente  -> dependen del CLIENTE, no del pago.
--   * comision_banco                 -> depende del BANCO, no del pago.
--   * concepto, monto, fecha, banco  -> son propios del pago (la FK al
--     banco si, porque el pago "apunta" a su banco).
--
-- Resultado: 3 tablas en 3FN.
-- =====================================================================

CREATE TABLE clientes (
    id_cliente INTEGER PRIMARY KEY,
    nombre     VARCHAR(100) NOT NULL,
    email      VARCHAR(150) NOT NULL UNIQUE
);

CREATE TABLE bancos (
    id_banco        INTEGER PRIMARY KEY,
    nombre          VARCHAR(80)   NOT NULL UNIQUE,
    comision        DECIMAL(5,4)  NOT NULL CHECK (comision >= 0)  -- vive AQUI, no en pagos
);

CREATE TABLE pagos (
    id_pago    INTEGER PRIMARY KEY,
    id_cliente INTEGER NOT NULL REFERENCES clientes(id_cliente),
    id_banco   INTEGER NOT NULL REFERENCES bancos(id_banco),
    concepto   VARCHAR(150) NOT NULL,
    monto      DECIMAL(12,2) NOT NULL CHECK (monto > 0),
    fecha      DATE NOT NULL
);

-- Si un banco cambia su comision, se actualiza UNA fila de `bancos`
-- y el historial de pagos no se altera (la comision historica que se
-- deba conservar por pago se guardaria como columna congelada de pagos,
-- igual que el total en ventas: dato historico, no dato recalculable).
