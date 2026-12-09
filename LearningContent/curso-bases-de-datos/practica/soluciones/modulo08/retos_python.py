#!/usr/bin/env python3
"""Soluciones Python del proyecto final BANCOMAX (Módulo 08): retos 7, 9 y 10.

Uso: python3 -I retos_python.py
Crea banco.db en esta carpeta (si no existe) a partir de practica/poblar_banco.py.
Requiere SQLAlchemy 2.x para los retos 9 y 10: pip install sqlalchemy
"""
import os
import sys

AQUI = os.path.dirname(os.path.abspath(__file__))          # soluciones/modulo08
CURSO = os.path.dirname(os.path.dirname(os.path.dirname(AQUI)))  # curso-bases-de-datos
BANCO_DB = os.path.join(AQUI, "banco.db")


def reparar_ids_transacciones(conn) -> None:
    """SQLite solo autoincrementa con el tipo EXACTO 'INTEGER PRIMARY KEY'.

    El esquema original usa BIGSERIAL y el poblador deja 'BIGINTEGER',
    así que id_transaccion queda NULL en todas las filas. Como buen DBA,
    reconstruimos la tabla con la clave correcta conservando los datos
    (y sus índices). Operación idempotente: si no hay NULLs, no hace nada.
    """
    nulls = conn.execute("SELECT COUNT(*) FROM transacciones "
                         "WHERE id_transaccion IS NULL").fetchone()[0]
    if nulls == 0:
        return
    print(f"[DBA] Reparando id_transaccion (BIGSERIAL -> INTEGER): "
          f"{nulls} filas con id NULL.")
    conn.executescript("""
        BEGIN;
        CREATE TABLE transacciones_reparada (
            id_transaccion INTEGER PRIMARY KEY,
            id_cuenta      INTEGER NOT NULL REFERENCES cuentas(id_cuenta),
            tipo           VARCHAR(10) NOT NULL
                           CHECK (tipo IN ('deposito','retiro','transferencia','comision')),
            monto          DECIMAL(14,2) NOT NULL CHECK (monto > 0),
            cuenta_destino INTEGER REFERENCES cuentas(id_cuenta),
            descripcion    VARCHAR(200),
            fecha          TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
        );
        INSERT INTO transacciones_reparada
            (id_cuenta, tipo, monto, cuenta_destino, descripcion, fecha)
        SELECT id_cuenta, tipo, monto, cuenta_destino, descripcion, fecha
        FROM transacciones ORDER BY rowid;
        DROP TABLE transacciones;
        ALTER TABLE transacciones_reparada RENAME TO transacciones;
        CREATE INDEX IF NOT EXISTS idx_trans_cuenta_fecha ON transacciones(id_cuenta, fecha);
        COMMIT;
    """)


def preparar_banco() -> str:
    """Genera banco.db con el poblador del curso (si falta) y repara ids."""
    if not os.path.exists(BANCO_DB):
        sys.path.insert(0, os.path.join(CURSO, "practica"))
        import poblar_banco
        poblar_banco.main(sqlite_path=BANCO_DB)
    import sqlite3
    conn = sqlite3.connect(BANCO_DB)
    reparar_ids_transacciones(conn)
    conn.close()
    return BANCO_DB


# ===========================================================================
# RETO 7 — Transferencia segura con sqlite3 y transacción explícita
# ===========================================================================
def transferir(conn, id_origen: int, id_destino: int, monto: float) -> str:
    """Mueve monto de una cuenta a otra de forma atómica.

    Devuelve 'OK' o un mensaje de error claro. Garantías:
    - Ningún cambio parcial queda guardado (rollback ante cualquier fallo).
    - Los datos viajan SIEMPRE como parámetros (módulo 06: sin inyección).
    """
    if monto <= 0:
        return "El monto debe ser positivo."
    try:
        conn.execute("BEGIN")

        fila = conn.execute(
            "SELECT id_cuenta, saldo, estado FROM cuentas WHERE id_cuenta = ?",
            (id_origen,)).fetchone()
        if fila is None:
            conn.rollback()
            return f"No existe la cuenta de origen {id_origen}."
        _, saldo_origen, estado_origen = fila
        if estado_origen != "activa":
            conn.rollback()
            return f"La cuenta de origen {id_origen} está {estado_origen}, no 'activa'."

        fila = conn.execute(
            "SELECT estado FROM cuentas WHERE id_cuenta = ?", (id_destino,)).fetchone()
        if fila is None:
            conn.rollback()
            return f"No existe la cuenta de destino {id_destino}."
        if fila[0] != "activa":
            conn.rollback()
            return f"La cuenta de destino {id_destino} está {fila[0]}, no 'activa'."

        if saldo_origen < monto:
            conn.rollback()
            return (f"Saldo insuficiente en la cuenta {id_origen}: "
                    f"hay {saldo_origen:.2f} y pides {monto:.2f}.")

        conn.execute("UPDATE cuentas SET saldo = saldo - ? WHERE id_cuenta = ?",
                     (monto, id_origen))
        conn.execute("UPDATE cuentas SET saldo = saldo + ? WHERE id_cuenta = ?",
                     (monto, id_destino))
        conn.execute(
            "INSERT INTO transacciones (id_cuenta, tipo, monto, cuenta_destino, "
            "descripcion) VALUES (?, 'retiro', ?, ?, 'transferencia entre cuentas')",
            (id_origen, monto, id_destino))
        conn.execute(
            "INSERT INTO transacciones (id_cuenta, tipo, monto, cuenta_destino, "
            "descripcion) VALUES (?, 'deposito', ?, ?, 'transferencia recibida')",
            (id_destino, monto, id_origen))
        conn.commit()
        return "OK"
    except Exception as exc:  # cualquier fallo inesperado: deshacer TODO
        conn.rollback()
        return f"Transferencia deshecha por error inesperado: {exc}"


def reto_7() -> None:
    print("=" * 60)
    print("RETO 7: transferencia segura con sqlite3 (transacción)")
    conn = sqlite3.connect(BANCO_DB)
    conn.execute("PRAGMA foreign_keys = ON")

    def saldos(*ids):
        filas = conn.execute(
            "SELECT id_cuenta, ROUND(saldo, 2) FROM cuentas WHERE id_cuenta IN "
            "(?, ?) ORDER BY id_cuenta", ids).fetchall()
        return dict(filas)

    # Par de cuentas activas para la demo
    id_a, id_b = conn.execute(
        "SELECT id_cuenta FROM cuentas WHERE estado = 'activa' "
        "ORDER BY id_cuenta LIMIT 2").fetchall()[0], None
    id_a = id_a[0]
    id_b = conn.execute(
        "SELECT id_cuenta FROM cuentas WHERE estado = 'activa' AND id_cuenta != ? "
        "ORDER BY id_cuenta LIMIT 1", (id_a,)).fetchone()[0]
    antes = saldos(id_a, id_b)
    print(f"Saldo inicial: cuenta {id_a} y cuenta {id_b}: {antes}")

    casos = [
        (id_a, id_b, 100.0, "válida"),
        (id_a, id_b, -50.0, "monto negativo"),
        (9999, id_b, 10.0, "cuenta origen inexistente"),
        (id_a, id_b, 10_000_000.0, "saldo insuficiente"),
    ]
    for origen, destino, monto, etiqueta in casos:
        resultado = transferir(conn, origen, destino, monto)
        despues = saldos(id_a, id_b)
        print(f"  [{etiqueta}] -> {resultado}")
        if resultado != "OK":
            assert despues == antes, "un rechazo dejó saldos alterados"
        else:
            antes = despues  # tras una transferencia exitosa, nuevo punto de partida
    conn.close()


# ===========================================================================
# RETO 9 — Modelo ORM de 3 tablas y consulta analítica
# ===========================================================================
print("\nCargando SQLAlchemy para los retos 9 y 10...")
try:
    import sqlalchemy
    from sqlalchemy import (create_engine, ForeignKey, String, Numeric,
                            select, func)
    from sqlalchemy.orm import (DeclarativeBase, Mapped, mapped_column,
                                relationship, Session)
    TIENE_ORM = True
except ImportError:
    TIENE_ORM = False
    print("  SQLAlchemy no está instalado; los retos 9 y 10 se saltan "
          "(instálalo con: pip install sqlalchemy)")


if TIENE_ORM:

    class Base(DeclarativeBase):
        pass

    class ClienteBanco(Base):
        __tablename__ = "clientes_banco"
        id_cliente: Mapped[int] = mapped_column(primary_key=True)
        nombre: Mapped[str] = mapped_column(String(100))
        dni: Mapped[str] = mapped_column(String(20), unique=True)
        email: Mapped[str] = mapped_column(String(150), unique=True)
        score_crediticio: Mapped[int] = mapped_column(default=0)

        cuentas: Mapped[list["Cuenta"]] = relationship(back_populates="cliente")
        prestamos: Mapped[list["Prestamo"]] = relationship(
            back_populates="cliente", viewonly=True)

        def __repr__(self):
            return f"ClienteBanco({self.id_cliente}, {self.nombre})"

    class Cuenta(Base):
        __tablename__ = "cuentas"
        id_cuenta: Mapped[int] = mapped_column(primary_key=True)
        id_cliente: Mapped[int] = mapped_column(
            ForeignKey("clientes_banco.id_cliente"))
        id_sucursal: Mapped[int] = mapped_column(
            ForeignKey("sucursales.id_sucursal"))
        tipo: Mapped[str] = mapped_column(String(10))
        saldo: Mapped[float] = mapped_column(Numeric(14, 2), default=0)
        estado: Mapped[str] = mapped_column(String(10), default="activa")

        cliente: Mapped[ClienteBanco] = relationship(back_populates="cuentas")
        transacciones: Mapped[list["Transaccion"]] = relationship(
            back_populates="cuenta")

        def __repr__(self):
            return f"Cuenta({self.id_cuenta}, {self.tipo}, saldo={self.saldo})"

    class Transaccion(Base):
        __tablename__ = "transacciones"
        id_transaccion: Mapped[int] = mapped_column(primary_key=True)
        id_cuenta: Mapped[int] = mapped_column(
            ForeignKey("cuentas.id_cuenta"))
        tipo: Mapped[str] = mapped_column(String(10))
        monto: Mapped[float] = mapped_column(Numeric(14, 2))
        cuenta_destino: Mapped[int | None] = mapped_column(default=None)
        descripcion: Mapped[str | None] = mapped_column(String(200), default=None)

        cuenta: Mapped[Cuenta] = relationship(back_populates="transacciones")

    class Sucursal(Base):
        __tablename__ = "sucursales"
        id_sucursal: Mapped[int] = mapped_column(primary_key=True)
        nombre: Mapped[str] = mapped_column(String(80))
        ciudad: Mapped[str] = mapped_column(String(80))

    class Prestamo(Base):
        __tablename__ = "prestamos"
        id_prestamo: Mapped[int] = mapped_column(primary_key=True)
        id_cliente: Mapped[int] = mapped_column(
            ForeignKey("clientes_banco.id_cliente"))
        monto: Mapped[float] = mapped_column(Numeric(14, 2))
        pagado: Mapped[float] = mapped_column(Numeric(14, 2), default=0)
        estado: Mapped[str] = mapped_column(String(12), default="vigente")

        cliente: Mapped[ClienteBanco] = relationship(back_populates="prestamos")

    def reto_9() -> None:
        print("=" * 60)
        print("RETO 9: modelo ORM de 3 tablas (y relación con las demás)")
        engine = create_engine(f"sqlite:///{BANCO_DB}")
        with Session(engine) as session:
            # Navegación sin JOIN manual: cliente -> cuentas -> transacciones
            cliente = session.get(ClienteBanco, 1)
            total = sum(float(c.saldo) for c in cliente.cuentas)
            print(f"  {cliente.nombre} tiene {len(cliente.cuentas)} cuentas "
                  f"con saldo total {total:.2f}")
            cuenta = cliente.cuentas[0]
            print(f"  Últimas 5 transacciones de la cuenta {cuenta.id_cuenta}:")
            for t in session.execute(
                    select(Transaccion).where(
                        Transaccion.id_cuenta == cuenta.id_cuenta)
                    .order_by(Transaccion.id_transaccion.desc()).limit(5)).scalars():
                print(f"   #{t.id_transaccion} {t.tipo:14s} {float(t.monto):9.2f}")

            # Agregación desde el ORM: equivalente al reto 4
            stmt = (select(ClienteBanco.nombre,
                           func.count(Cuenta.id_cuenta),
                           func.sum(Cuenta.saldo).label("saldo_total"))
                    .join(Cuenta, Cuenta.id_cliente == ClienteBanco.id_cliente)
                    .group_by(ClienteBanco.id_cliente)
                    .order_by(func.sum(Cuenta.saldo).desc())
                    .limit(5))
            print("  Top 5 clientes por saldo (desde el ORM):")
            for nombre, n_cuentas, saldo_total in session.execute(stmt):
                print(f"   {nombre:16s} {n_cuentas} cuentas  {float(saldo_total):10.2f}")
        engine.dispose()

    # ===========================================================================
    # RETO 10 — Transferencia con el ORM (Session + commit/rollback)
    # ===========================================================================
    def transferir_orm(session, id_origen: int, id_destino: int,
                       monto: float) -> str:
        if monto <= 0:
            return "El monto debe ser positivo."
        origen = session.get(Cuenta, id_origen)
        destino = session.get(Cuenta, id_destino)
        if origen is None:
            return f"No existe la cuenta de origen {id_origen}."
        if destino is None:
            return f"No existe la cuenta de destino {id_destino}."
        if origen.estado != "activa":
            return f"La cuenta de origen {id_origen} está {origen.estado}."
        if destino.estado != "activa":
            return f"La cuenta de destino {id_destino} está {destino.estado}."
        if float(origen.saldo) < monto:
            return (f"Saldo insuficiente en {id_origen}: "
                    f"hay {float(origen.saldo):.2f} y pides {monto:.2f}.")
        origen.saldo = float(origen.saldo) - monto
        destino.saldo = float(destino.saldo) + monto
        session.add(Transaccion(id_cuenta=id_origen, tipo="retiro", monto=monto,
                                cuenta_destino=id_destino,
                                descripcion="transferencia entre cuentas"))
        session.add(Transaccion(id_cuenta=id_destino, tipo="deposito", monto=monto,
                                cuenta_destino=id_origen,
                                descripcion="transferencia recibida"))
        session.commit()   # todo o nada
        return "OK"

    def reto_10() -> None:
        print("=" * 60)
        print("RETO 10: transferencia con el ORM (Session)")
        engine = create_engine(f"sqlite:///{BANCO_DB}")
        with Session(engine) as session:
            id_a, id_b = session.execute(
                select(Cuenta.id_cuenta).where(Cuenta.estado == "activa")
                .order_by(Cuenta.id_cuenta).limit(2)).scalars().all()
            antes = dict(session.execute(
                select(Cuenta.id_cuenta, Cuenta.saldo)
                .where(Cuenta.id_cuenta.in_([id_a, id_b]))).all())
            print(f"  Saldo inicial {id_a}/{id_b}: "
                  f"{ {k: round(float(v), 2) for k, v in antes.items()} }")
            print("  Válida 100 ->", transferir_orm(session, id_a, id_b, 100.0))
            print("  Negativa   ->", transferir_orm(session, id_a, id_b, -50.0))
            print("  Inexistente->", transferir_orm(session, 9999, id_b, 10.0))
            print("  Sin saldo  ->", transferir_orm(session, id_a, id_b, 10_000_000.0))
            despues = dict(session.execute(
                select(Cuenta.id_cuenta, Cuenta.saldo)
                .where(Cuenta.id_cuenta.in_([id_a, id_b]))).all())
            # La válida movió 100: la suma global debe conservarse
            suma_antes = sum(float(v) for v in antes.values())
            suma_despues = sum(float(v) for v in despues.values())
            print(f"  Suma de saldos conservada: "
                  f"{abs(suma_antes - suma_despues) < 0.01}")
        engine.dispose()


if __name__ == "__main__":
    preparar_banco()
    import sqlite3
    reto_7()
    if TIENE_ORM:
        reto_9()
        reto_10()
    print("\nSoluciones Python terminadas.")
