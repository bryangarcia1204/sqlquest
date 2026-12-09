#!/usr/bin/env python3
"""transferencia_orm.py — Transferencia segura entre cuentas con SQLAlchemy.

Si SQLAlchemy 2.x está instalado, usa la Session del ORM (retos 9 y 10 del
proyecto). Si NO está instalado, cae automáticamente a una versión con
sqlite3 puro y transacción explícita (mismo resultado, reto 7).

Trabaja sobre banco.db en esta carpeta (la crea si falta a partir de
practica/poblar_banco.py y repara los ids como retos_python.py).

Uso: python3 -I transferencia_orm.py
"""
import os
import sqlite3
import sys

AQUI = os.path.dirname(os.path.abspath(__file__))
CURSO = os.path.dirname(os.path.dirname(AQUI))
BANCO_DB = os.path.join(AQUI, "banco.db")

# La solución probada aporta la reparación de ids y los modelos ORM
sys.path.insert(0, os.path.join(CURSO, "practica", "soluciones", "modulo08"))
import retos_python as rp  # noqa: E402

rp.BANCO_DB = BANCO_DB
rp.preparar_banco()


def transferir_sqlite3(conn, id_origen: int, id_destino: int, monto: float) -> str:
    """Versión sin ORM (transacción explícita con BEGIN/commit/rollback)."""
    if monto <= 0:
        return "El monto debe ser positivo."
    try:
        conn.execute("BEGIN")
        fila = conn.execute("SELECT saldo, estado FROM cuentas WHERE id_cuenta = ?",
                            (id_origen,)).fetchone()
        if fila is None:
            conn.rollback()
            return f"No existe la cuenta de origen {id_origen}."
        saldo, estado = fila
        if estado != "activa":
            conn.rollback()
            return f"La cuenta de origen {id_origen} está {estado}."
        fila = conn.execute("SELECT estado FROM cuentas WHERE id_cuenta = ?",
                            (id_destino,)).fetchone()
        if fila is None:
            conn.rollback()
            return f"No existe la cuenta de destino {id_destino}."
        if fila[0] != "activa":
            conn.rollback()
            return f"La cuenta de destino {id_destino} está {fila[0]}."
        if saldo < monto:
            conn.rollback()
            return f"Saldo insuficiente en {id_origen}: hay {saldo:.2f}."
        conn.execute("UPDATE cuentas SET saldo = saldo - ? WHERE id_cuenta = ?",
                     (monto, id_origen))
        conn.execute("UPDATE cuentas SET saldo = saldo + ? WHERE id_cuenta = ?",
                     (monto, id_destino))
        conn.execute("INSERT INTO transacciones (id_cuenta, tipo, monto, "
                     "cuenta_destino, descripcion) VALUES (?, 'retiro', ?, ?, 'transferencia')",
                     (id_origen, monto, id_destino))
        conn.execute("INSERT INTO transacciones (id_cuenta, tipo, monto, "
                     "cuenta_destino, descripcion) VALUES (?, 'deposito', ?, ?, 'transferencia')",
                     (id_destino, monto, id_origen))
        conn.commit()
        return "OK"
    except Exception as exc:
        conn.rollback()
        return f"Transferencia deshecha por error inesperado: {exc}"


def demo_orm() -> None:
    print("=== Transferencia con SQLAlchemy (Session: commit/rollback) ===")
    from sqlalchemy import create_engine, select
    from sqlalchemy.orm import Session
    engine = create_engine(f"sqlite:///{BANCO_DB}")
    with Session(engine) as session:
        id_a, id_b = session.execute(
            select(rp.Cuenta.id_cuenta).where(rp.Cuenta.estado == "activa")
            .order_by(rp.Cuenta.id_cuenta).limit(2)).scalars().all()

        def saldos(session_actual):
            filas = session_actual.execute(
                select(rp.Cuenta.id_cuenta, rp.Cuenta.saldo)
                .where(rp.Cuenta.id_cuenta.in_([id_a, id_b]))).all()
            return {k: round(float(v), 2) for k, v in filas}

        print("Saldos iniciales:", saldos(session))
        casos = [
            (id_a, id_b, 100.0, "transferencia válida"),
            (id_a, id_b, -5.0, "monto negativo"),
            (9999, id_b, 10.0, "cuenta origen inexistente"),
            (id_a, id_b, 10_000_000.0, "saldo insuficiente"),
        ]
        for origen, destino, monto, etiqueta in casos:
            resultado = rp.transferir_orm(session, origen, destino, monto)
            print(f"  [{etiqueta}] {monto} -> {resultado}")
        print("Saldos finales:", saldos(session))
    engine.dispose()
    print("Nota: cada transferencia rechazada no dejó ningún cambio en la base "
          "(la Session hizo rollback).")


def demo_sqlite3() -> None:
    print("=== Transferencia con sqlite3 puro (sin SQLAlchemy) ===")
    conn = sqlite3.connect(BANCO_DB)
    conn.execute("PRAGMA foreign_keys = ON")
    id_a, id_b = conn.execute(
        "SELECT id_cuenta FROM cuentas WHERE estado = 'activa' "
        "ORDER BY id_cuenta LIMIT 2").fetchall()
    id_a, id_b = id_a[0], id_b[0]
    print("Saldos iniciales:", dict(conn.execute(
        "SELECT id_cuenta, ROUND(saldo, 2) FROM cuentas WHERE id_cuenta IN (?, ?)",
        (id_a, id_b)).fetchall()))
    for monto, etiqueta in [(100.0, "transferencia válida"), (-5.0, "monto negativo"),
                            (9999, "cuenta inexistente"), (10_000_000.0, "saldo insuficiente")]:
        resultado = transferir_sqlite3(conn, id_a, id_b, monto)
        print(f"  [{etiqueta}] {monto} -> {resultado}")
    print("Saldos finales:", dict(conn.execute(
        "SELECT id_cuenta, ROUND(saldo, 2) FROM cuentas WHERE id_cuenta IN (?, ?)",
        (id_a, id_b)).fetchall()))
    conn.close()


if __name__ == "__main__":
    if rp.TIENE_ORM:
        demo_orm()
    else:
        print("SQLAlchemy no está instalado (pip install sqlalchemy); "
              "se usa la versión con sqlite3 puro.\n")
        demo_sqlite3()
