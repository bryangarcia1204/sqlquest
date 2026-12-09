#!/usr/bin/env python3
"""orm_crud_interactivo.py — Menú interactivo de CRUD de clientes con SQLAlchemy.

Trabaja sobre la base tienda_orm.db creada por orm_modelos.py; si no existe,
la crea y migra los CSV de practica/datos/ la primera vez.

Menú:
  1) Crear cliente        2) Listar clientes     3) Buscar por nombre/ciudad
  4) Actualizar cliente   5) Borrar cliente      6) Ventas por cliente
  0) Salir

Requiere SQLAlchemy 2.x:  pip install sqlalchemy
Uso:  python3 -I orm_crud_interactivo.py
"""
import email.utils
import os
import sys

# Con python3 -I el directorio del script no esta en sys.path; lo anadimos
# para poder importar orm_modelos.py, que vive junto a este archivo.
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

try:
    from sqlalchemy import select, func
    from sqlalchemy.orm import Session
    from sqlalchemy.exc import IntegrityError
except ImportError:
    print("Este script necesita SQLAlchemy 2.x. Instálalo con:")
    print("    pip install sqlalchemy")
    sys.exit(1)

from orm_modelos import Cliente, Venta, preparar_base, ENGINE


def leer_texto(mensaje, obligatorio=True):
    valor = input(mensaje).strip()
    while obligatorio and not valor:
        valor = input("No puede quedar vacio. " + mensaje).strip()
    return valor


def leer_entero(mensaje, minimo=None, maximo=None):
    while True:
        try:
            valor = int(input(mensaje).strip())
        except ValueError:
            print("  Debes escribir un numero entero.")
            continue
        if minimo is not None and valor < minimo:
            print(f"  Debe ser >= {minimo}.")
            continue
        if maximo is not None and valor > maximo:
            print(f"  Debe ser <= {maximo}.")
            continue
        return valor


def accion_crear(session):
    nombre = leer_texto("Nombre completo: ")
    email_ = leer_texto("Email: ")
    if not email.utils.parseaddr(email_)[1] or "@" not in email_:
        print("  Email con formato invalido; no se crea el cliente.")
        return
    ciudad = leer_texto("Ciudad: ")
    edad = leer_entero("Edad (18-100): ", 18, 100)
    cliente = Cliente(nombre=nombre, email=email_, ciudad=ciudad, edad=edad)
    session.add(cliente)
    try:
        session.commit()
        print(f"  Cliente creado con id {cliente.id_cliente}.")
    except IntegrityError:
        session.rollback()
        print("  Ese email ya existe en la base de datos (columna UNIQUE).")


def accion_listar(session):
    total = session.scalar(select(func.count(Cliente.id_cliente)))
    print(f"  Hay {total} clientes:")
    stmt = select(Cliente).order_by(Cliente.id_cliente)
    for c in session.scalars(stmt):
        print(f"  [{c.id_cliente:3d}] {c.nombre:18s} {c.email:30s} {c.ciudad}")


def accion_buscar(session):
    patron = leer_texto("Texto a buscar en nombre o ciudad: ")
    stmt = select(Cliente).where(
        (Cliente.nombre.ilike(f"%{patron}%")) | (Cliente.ciudad.ilike(f"%{patron}%"))
    )
    resultados = session.scalars(stmt).all()
    if not resultados:
        print("  Sin coincidencias.")
    for c in resultados:
        print(f"  [{c.id_cliente:3d}] {c.nombre:18s} {c.email:30s} {c.ciudad}")


def pedir_cliente(session):
    id_cli = leer_entero("Id del cliente: ", 1)
    cliente = session.get(Cliente, id_cli)
    if cliente is None:
        print("  No existe un cliente con ese id.")
    return cliente


def accion_actualizar(session):
    cliente = pedir_cliente(session)
    if cliente is None:
        return
    print(f"  Editando: {cliente}. Deja vacio un campo para conservarlo.")
    nuevo_nombre = input("  Nuevo nombre: ").strip()
    nueva_ciudad = input("  Nueva ciudad: ").strip()
    nuevo_email = input("  Nuevo email: ").strip()
    if nuevo_nombre:
        cliente.nombre = nuevo_nombre
    if nueva_ciudad:
        cliente.ciudad = nueva_ciudad
    if nuevo_email:
        cliente.email = nuevo_email
    try:
        session.commit()
        print(f"  Actualizado: {cliente}")
    except IntegrityError:
        session.rollback()
        print("  Error: email duplicado; cambios deshechos.")


def accion_borrar(session):
    cliente = pedir_cliente(session)
    if cliente is None:
        return
    confirmacion = input(f"  Se borrara {cliente.nombre} y sus {len(cliente.ventas)} "
                         "ventas (se pierden los totales). Escriba SI para confirmar: ")
    if confirmacion.strip().upper() != "SI":
        print("  Cancelado.")
        return
    # SQLite sin ON DELETE CASCADE: borramos primero las ventas hijas
    for venta in cliente.ventas:
        session.delete(venta)
    session.delete(cliente)
    session.commit()
    print("  Cliente y ventas asociadas borrados.")


def accion_ventas_por_cliente(session):
    cliente = pedir_cliente(session)
    if cliente is None:
        return
    print(f"  Ventas de {cliente.nombre}:")
    if not cliente.ventas:
        print("  (sin ventas registradas)")
    total = 0.0
    for v in sorted(cliente.ventas, key=lambda x: x.id_venta):
        print(f"   venta {v.id_venta:3d} | {v.cantidad} x {v.producto.nombre:22s} "
              f"| {v.total:8.2f} EUR")
        total += v.total
    print(f"  TOTAL: {total:.2f} EUR")


MENU = {
    "1": ("Crear cliente", accion_crear),
    "2": ("Listar clientes", accion_listar),
    "3": ("Buscar cliente", accion_buscar),
    "4": ("Actualizar cliente", accion_actualizar),
    "5": ("Borrar cliente", accion_borrar),
    "6": ("Ventas por cliente", accion_ventas_por_cliente),
}


def main():
    preparar_base()
    print("=== CRUD interactivo con SQLAlchemy (tienda_orm.db) ===")
    while True:
        print("\n1) Crear  2) Listar  3) Buscar  4) Actualizar  5) Borrar  "
              "6) Ventas por cliente  0) Salir")
        opcion = input("Opcion: ").strip()
        if opcion == "0":
            print("Hasta luego.")
            return
        if opcion not in MENU:
            print("Opcion no valida; elige un numero del menu.")
            continue
        try:
            with Session(ENGINE) as session:
                MENU[opcion][1](session)
        except KeyboardInterrupt:
            print("\nOperacion interrumpida; la sesion se cerro sin cambios pendientes.")


if __name__ == "__main__":
    main()
