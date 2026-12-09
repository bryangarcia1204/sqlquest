#!/usr/bin/env python3
"""Solución Tarea 4 — Reporte de facturación por categoría (Módulo 04).
Uso: python3 -I solucion_04.py"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "04_orm_python", "ejemplos"))
try:
    from sqlalchemy import select, func
    from sqlalchemy.orm import Session
except ImportError:
    print("Requiere SQLAlchemy 2.x: pip install sqlalchemy"); sys.exit(1)

from orm_modelos import Producto, Venta, preparar_base, ENGINE

def main():
    preparar_base()
    with Session(ENGINE) as session:
        stmt = (
            select(Producto.categoria,
                   func.count(Venta.id_venta).label("n_ventas"),
                   func.sum(Venta.cantidad).label("unidades"),
                   func.sum(Venta.total).label("facturado"))
            .join(Producto, Producto.id_producto == Venta.id_producto)
            .group_by(Producto.categoria)
            .order_by(func.sum(Venta.total).desc())
        )
        print("Categoria         ventas  unidades   facturado EUR")
        print("-" * 55)
        for categoria, n_ventas, unidades, facturado in session.execute(stmt):
            print(f"{categoria:15s} {n_ventas:7d} {unidades:9d} {facturado:12.2f}")

        # Categoria con menos ventas: GROUP BY + ORDER BY + LIMIT 1 en ORM
        stmt2 = (
            select(Producto.categoria, func.count(Venta.id_venta).label("n"))
            .join(Producto, Producto.id_producto == Venta.id_producto)
            .group_by(Producto.categoria)
            .order_by(func.count(Venta.id_venta).asc())
            .limit(1)
        )
        categoria, n = session.execute(stmt2).one()
        print(f"\nCategoria con menos ventas: {categoria} ({n} ventas)")

if __name__ == "__main__":
    main()
