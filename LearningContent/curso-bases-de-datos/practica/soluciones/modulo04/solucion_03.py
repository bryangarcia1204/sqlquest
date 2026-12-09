#!/usr/bin/env python3
"""Solución Tarea 3 — Actualizar stock tras una venta, de forma atómica (Módulo 04).
Uso: python3 -I solucion_03.py"""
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

def registrar_venta(session: Session, id_cliente: int, id_producto: int,
                    cantidad: int):
    """Registra una venta descontando stock. Devuelve (venta, None) si va
    bien o (None, mensaje_de_error) si falla; en ese caso deshace todo."""
    cliente = session.get(Cliente, id_cliente)
    if cliente is None:
        return None, f"No existe el cliente {id_cliente}"
    producto = session.get(Producto, id_producto)
    if producto is None:
        return None, f"No existe el producto {id_producto}"
    if cantidad <= 0:
        return None, "La cantidad debe ser positiva"
    if producto.stock < cantidad:
        return None, (f"Stock insuficiente: quedan {producto.stock} unidades "
                      f"de '{producto.nombre}'")
    # Todo en la misma transaccion: si algo falla, rollback lo deshace
    producto.stock -= cantidad
    venta = Venta(id_cliente=id_cliente, id_producto=id_producto,
                  cantidad=cantidad, fecha="2026-01-01",
                  total=round(producto.precio * cantidad, 2))
    session.add(venta)
    session.commit()
    return venta, None

def main():
    preparar_base()
    with Session(ENGINE) as session:
        producto = session.get(Producto, 1)
        print(f"Producto 1 antes: {producto.nombre}, stock={producto.stock}")
        casos = [(1, 1, 2), (999, 1, 1), (1, 1, 100000)]
        for id_cli, id_prod, cant in casos:
            venta, error = registrar_venta(session, id_cli, id_prod, cant)
            if error:
                session.rollback()
                print(f"CASO {(id_cli, id_prod, cant)} -> RECHAZADO: {error}")
            else:
                print(f"VENTA creada: {venta} (stock restante de producto 1: "
                      f"{session.get(Producto, 1).stock})")
        producto_final = session.get(Producto, 1)
        print(f"Producto 1 despues: stock={producto_final.stock}")

if __name__ == "__main__":
    main()
