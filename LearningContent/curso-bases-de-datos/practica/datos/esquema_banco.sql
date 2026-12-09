-- =====================================================
-- ESQUEMA EMPRESARIAL: BANCOMAX (proyecto final)
-- Motor objetivo: PostgreSQL (compatible en gran parte con MySQL 8)
-- =====================================================

DROP TABLE IF EXISTS transacciones CASCADE;
DROP TABLE IF EXISTS prestamos CASCADE;
DROP TABLE IF EXISTS cuentas CASCADE;
DROP TABLE IF EXISTS sucursales CASCADE;
DROP TABLE IF EXISTS clientes_banco CASCADE;

CREATE TABLE sucursales (
    id_sucursal   SERIAL PRIMARY KEY,
    nombre        VARCHAR(80)  NOT NULL,
    ciudad        VARCHAR(80)  NOT NULL,
    gerente       VARCHAR(100),
    fecha_apertura DATE NOT NULL
);

CREATE TABLE clientes_banco (
    id_cliente    SERIAL PRIMARY KEY,
    nombre        VARCHAR(100) NOT NULL,
    dni           VARCHAR(20)  NOT NULL UNIQUE,
    email         VARCHAR(150) NOT NULL UNIQUE,
    telefono      VARCHAR(20),
    score_crediticio INTEGER CHECK (score_crediticio BETWEEN 0 AND 850),
    fecha_alta    DATE NOT NULL DEFAULT CURRENT_DATE
);

CREATE TABLE cuentas (
    id_cuenta     SERIAL PRIMARY KEY,
    id_cliente    INTEGER NOT NULL REFERENCES clientes_banco(id_cliente),
    id_sucursal   INTEGER NOT NULL REFERENCES sucursales(id_sucursal),
    tipo          VARCHAR(10) NOT NULL CHECK (tipo IN ('ahorro','corriente','plazo')),
    moneda        CHAR(3)     NOT NULL DEFAULT 'EUR',
    saldo         DECIMAL(14,2) NOT NULL DEFAULT 0 CHECK (saldo >= 0),
    estado        VARCHAR(10) NOT NULL DEFAULT 'activa' CHECK (estado IN ('activa','bloqueada','cerrada')),
    creada_en     TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE transacciones (
    id_transaccion BIGSERIAL PRIMARY KEY,
    id_cuenta      INTEGER NOT NULL REFERENCES cuentas(id_cuenta),
    tipo           VARCHAR(10) NOT NULL CHECK (tipo IN ('deposito','retiro','transferencia','comision')),
    monto          DECIMAL(14,2) NOT NULL CHECK (monto > 0),
    cuenta_destino INTEGER REFERENCES cuentas(id_cuenta),
    descripcion    VARCHAR(200),
    fecha          TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE prestamos (
    id_prestamo  SERIAL PRIMARY KEY,
    id_cliente   INTEGER NOT NULL REFERENCES clientes_banco(id_cliente),
    monto        DECIMAL(14,2) NOT NULL CHECK (monto > 0),
    tasa_interes DECIMAL(5,2)  NOT NULL CHECK (tasa_interes BETWEEN 0 AND 100),
    plazos       INTEGER NOT NULL CHECK (plazos > 0),
    pagado       DECIMAL(14,2) NOT NULL DEFAULT 0,
    estado       VARCHAR(12) NOT NULL DEFAULT 'vigente' CHECK (estado IN ('vigente','pagado','moroso','cancelado'))
);

CREATE INDEX idx_cuentas_cliente ON cuentas(id_cliente);
CREATE INDEX idx_trans_cuenta_fecha ON transacciones(id_cuenta, fecha);
CREATE INDEX idx_prestamos_cliente ON prestamos(id_cliente);
