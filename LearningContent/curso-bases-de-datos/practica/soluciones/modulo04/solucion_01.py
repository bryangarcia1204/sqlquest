#!/usr/bin/env python3
"""Solución Tarea 1 — Alta y validación de productos (Módulo 04).
Uso: python3 -I solucion_01.py"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "04_orm_python", "ejemplos"))
try:
    from sqlalchemy.orm import Session
except ImportError:
    print("Requiere SQLAlchemy 2.x: pip install sqlalchemy"); sys.exit(1)

from orm_modelos import Cliente, Producto, Venta, preparar_base, ENGINE  # noqa: F401

NUEVOS = [
    {"nombre": "Raton inalambrico", "categoria": "Electronica", "precio": 25.90, "stock": 40},
    {"nombre": "Silla ergonomica",  "categoria": "Hogar",       "precio": 189.00, "stock": 8},
    {"nombre": "Producto defectuoso", "categoria": "Test", "precio": -5.0, "stock": -2},
]

def validar(producto: dict) -> list:
    errores = []
    if producto["precio"] < 0:
        errores.append("el precio no puede ser negativo")
    if not isinstance(producto["stock"], int) or producto["stock"] < 0:
        errores.append("el stock debe ser un entero >= 0")
    return errores

def main():
    preparar_base()
    with Session(ENGINE) as session:
        insertados = []
        for p in NUEVOS:
            errores = validar(p)
            if errores:
                print(f"RECHAZADO '{p['nombre']}': " + "; ".join(errores))
                continue
            obj = Producto(**p)
            session.add(obj)
            session.flush()          # asigna el id sin cerrar la transaccion
            insertados.append(obj)
            print(f"Aceptado: {obj}")
        session.commit()
        print("\nVerificación con session.get:")
        for obj in insertados:
            print("  ", session.get(Producto, obj.id_producto))

if __name__ == "__main__":
    main()
