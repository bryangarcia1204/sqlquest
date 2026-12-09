#!/usr/bin/env python3
"""Solución Tarea 7 — La misma consulta analítica en SQL puro y en ORM (Módulo 04).
Consulta elegida: gasto medio por ciudad, ordenado de mayor a menor.
Uso: python3 -I solucion_07.py"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "04_orm_python", "ejemplos"))
try:
    from sqlalchemy import text, select, func
    from sqlalchemy.orm import Session
except ImportError:
    print("Requiere SQLAlchemy 2.x: pip install sqlalchemy"); sys.exit(1)

from orm_modelos import Cliente, Venta, preparar_base, ENGINE

def version_sql():
    """SQL puro con text() sobre la misma base."""
    with ENGINE.connect() as conn:
        filas = conn.execute(text(
            "SELECT c.ciudad, AVG(v.total) AS media "
            "FROM clientes c JOIN ventas v ON v.id_cliente = c.id_cliente "
            "GROUP BY c.ciudad ORDER BY media DESC"
        )).fetchall()
    return filas

def version_orm():
    with Session(ENGINE) as session:
        stmt = (
            select(Cliente.ciudad, func.avg(Venta.total).label("media"))
            .join(Venta, Venta.id_cliente == Cliente.id_cliente)
            .group_by(Cliente.ciudad)
            .order_by(func.avg(Venta.total).desc())
        )
        return session.execute(stmt).fetchall()

def main():
    preparar_base()
    filas_sql = version_sql()
    filas_orm = version_orm()
    print(f"{'ciudad':16s} {'media SQL':>10s} {'media ORM':>10s}")
    for (ciudad, media_sql), (_, media_orm) in zip(filas_sql, filas_orm):
        print(f"{ciudad:16s} {media_sql:10.2f} {media_orm:10.2f}")
    print(f"\nSQL devolvio {len(filas_sql)} filas y ORM {len(filas_orm)}.")
    print("¿Resultados identicos?", filas_sql == filas_orm)
    if filas_sql == filas_orm:
        print("Conclusion: el ORM genera exactamente la misma consulta; "
              "la diferencia es solo la notacion.")

if __name__ == "__main__":
    main()
