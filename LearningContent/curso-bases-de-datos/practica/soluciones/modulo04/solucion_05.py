#!/usr/bin/env python3
"""Solución Tarea 5 — Clientes sin compras con LEFT JOIN (Módulo 04).
Uso: python3 -I solucion_05.py"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "04_orm_python", "ejemplos"))
try:
    from sqlalchemy import select
    from sqlalchemy.orm import Session
except ImportError:
    print("Requiere SQLAlchemy 2.x: pip install sqlalchemy"); sys.exit(1)

from orm_modelos import Cliente, Producto, Venta, preparar_base, ENGINE

def clientes_sin_compras(session: Session):
    stmt = (
        select(Cliente)
        .outerjoin(Venta, Venta.id_cliente == Cliente.id_cliente)
        .where(Venta.id_venta.is_(None))
        .order_by(Cliente.id_cliente)
    )
    return session.scalars(stmt).all()

def main():
    preparar_base()
    with Session(ENGINE) as session:
        huerfanos = clientes_sin_compras(session)
        print(f"Clientes sin compras ({len(huerfanos)}):")
        for c in huerfanos:
            print(f"  [{c.id_cliente:3d}] {c.nombre} ({c.ciudad})")

        if not huerfanos:
            print("Todos los clientes tienen compras; nada mas que demostrar.")
            return
        elegido = huerfanos[0]
        producto = session.scalar(select(Producto).limit(1))
        print(f"\nInsertando una venta de '{producto.nombre}' para {elegido.nombre}...")
        session.add(Venta(id_cliente=elegido.id_cliente,
                          id_producto=producto.id_producto,
                          cantidad=1, fecha="2026-01-01", total=producto.precio))
        session.commit()
        restantes = clientes_sin_compras(session)
        print(f"Ahora quedan {len(restantes)} clientes sin compras "
              f"({elegido.nombre} ya no aparece).")

if __name__ == "__main__":
    main()
