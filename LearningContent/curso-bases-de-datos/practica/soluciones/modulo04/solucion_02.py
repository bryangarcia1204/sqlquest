#!/usr/bin/env python3
"""Solución Tarea 2 — Búsqueda flexible de clientes (Módulo 04).
Uso: echo "lima" | python3 -I solucion_02.py"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "04_orm_python", "ejemplos"))
try:
    from sqlalchemy import select, or_
    from sqlalchemy.orm import Session
except ImportError:
    print("Requiere SQLAlchemy 2.x: pip install sqlalchemy"); sys.exit(1)

from orm_modelos import Cliente, preparar_base, ENGINE

def buscar(patron: str):
    with Session(ENGINE) as session:
        stmt = select(Cliente).where(or_(
            Cliente.nombre.ilike(f"%{patron}%"),
            Cliente.ciudad.ilike(f"%{patron}%"),
            Cliente.email.ilike(f"%{patron}%"),
        )).order_by(Cliente.id_cliente)
        return session.scalars(stmt).all()

def main():
    preparar_base()
    patron = ""
    while not patron.strip():
        patron = input("Texto a buscar (nombre, ciudad o email): ")
    resultados = buscar(patron.strip())
    if not resultados:
        print("Sin coincidencias.")
        return
    for c in resultados:
        print(f"[{c.id_cliente:3d}] {c.nombre:18s} {c.ciudad:18s} {c.email}")

if __name__ == "__main__":
    main()
