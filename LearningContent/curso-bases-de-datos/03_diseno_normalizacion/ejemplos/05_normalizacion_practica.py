#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""05_normalizacion_practica.py — Módulo 03: anomalías y normalización.

Crea en SQLite una tabla DESNORMALIZADA de ventas (todo en una tabla),
provoca delante de ti las tres anomalías clásicas (actualización,
inserción y borrado) y luego crea el esquema NORMALIZADO (clientes,
productos, ventas con claves foráneas), migra los datos y comprueba
que las anomalías desaparecen.

Trabaja sobre su propia base: practica/normalizacion.db (no toca tienda.db).

Cómo ejecutarlo:
    python3 ejemplos/05_normalizacion_practica.py
"""

import os
import sqlite3
import sys

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(BASE_DIR))
DB_PATH = os.path.join(ROOT, "practica", "normalizacion.db")

# Datos de ejemplo de la tabla desnormalizada: todo repetido en cada fila.
FILAS = [
    (1, "Ana Torres", "ana@inbox.org", "Bogota",
     "Teclado mecanico", "Libros", 201.29, 2, 402.58, "2025-01-10"),
    (2, "Ana Torres", "ana@inbox.org", "Bogota",
     "Lampara LED", "Electronica", 775.69, 1, 775.69, "2025-02-14"),
    (3, "Luis Gomez", "luis@mail.com", "Lima",
     "Teclado mecanico", "Libros", 201.29, 1, 201.29, "2025-02-20"),
    (4, "Sofia Vega", "sofia@mail.com", "Quito",
     "Cafetera express", "Hogar", 713.91, 1, 713.91, "2025-03-01"),
    (5, "Ana Torres", "ana@inbox.org", "Bogota",
     "Manual de Python", "Juguetes", 896.53, 1, 896.53, "2025-03-05"),
    (6, "Luis Gomez", "luis@mail.com", "Lima",
     "Peluche gigante", "Libros", 104.84, 2, 209.68, "2025-03-09"),
]

SQL_DESNORMALIZADA = """
DROP TABLE IF EXISTS ventas_desnormalizada;
CREATE TABLE ventas_desnormalizada (
    id_venta         INTEGER PRIMARY KEY,
    nombre_cliente   TEXT    NOT NULL,   -- redundante: se repite por cliente
    email_cliente    TEXT    NOT NULL,   -- redundante
    ciudad_cliente   TEXT,               -- redundante
    producto         TEXT    NOT NULL,   -- redundante: se repite por producto
    categoria        TEXT,               -- redundante: depende solo del producto
    precio_unitario  REAL    NOT NULL,   -- redundante: depende solo del producto
    cantidad         INTEGER NOT NULL,
    total            REAL    NOT NULL,
    fecha            TEXT    NOT NULL
);
"""


def nueva_conexion():
    if os.path.exists(DB_PATH):
        os.remove(DB_PATH)
    conn = sqlite3.connect(DB_PATH)
    conn.isolation_level = None
    return conn


def crear_desnormalizada(cur):
    cur.executescript(SQL_DESNORMALIZADA)
    cur.executemany("INSERT INTO ventas_desnormalizada VALUES (?,?,?,?,?,?,?,?,?,?)",
                    FILAS)


def mostrar(cur, sql, titulo):
    cur.execute(sql)
    filas = cur.fetchall()
    cabeceras = [d[0] for d in cur.description]
    anchos = [max([len(str(h))] + [len(str(f[i])) for f in filas])
              for i, h in enumerate(cabeceras)]
    print("\n--- {} ---".format(titulo))
    print(" | ".join(h.ljust(anchos[i]) for i, h in enumerate(cabeceras)))
    print("-+-".join("-" * a for a in anchos))
    for f in filas:
        print(" | ".join(str(v).ljust(anchos[i]) for i, v in enumerate(f)))
    print("({} filas)".format(len(filas)))


# ---------------------------------------------------------------- anomalias

def anomalia_actualizacion(conn, cur):
    """Cambiamos el email de Ana en UNA sola fila: la tabla queda contradictoria."""
    crear_desnormalizada(cur)
    cur.execute("UPDATE ventas_desnormalizada SET email_cliente = 'ana.torres@nuevo.org' "
                "WHERE id_venta = 1")            # 'se olvido' actualizar las otras filas
    mostrar(cur, "SELECT id_venta, nombre_cliente, email_cliente "
                 "FROM ventas_desnormalizada ORDER BY id_venta",
            "El email de Ana difiere segun la fila: ¿cual es el bueno?")
    print("RESULTADO: inconsistencia. Para corregirla habria que tocar TODAS las "
          "filas de Ana en cada venta que haga, para siempre.")


def anomalia_insercion(conn, cur):
    """No se puede registrar un cliente nuevo sin venta, ni un producto sin ventas."""
    crear_desnormalizada(cur)
    try:
        cur.execute("INSERT INTO ventas_desnormalizada "
                    "(id_venta, nombre_cliente, email_cliente, ciudad_cliente, producto, "
                    "categoria, precio_unitario, cantidad, total, fecha) "
                    "VALUES (7, 'Diego Soto', 'diego@mail.com', 'Santiago', "
                    "NULL, NULL, NULL, NULL, NULL, NULL)")
        print("Se inserto... pero con la venta entera vacia: datos enganosos.")
    except sqlite3.IntegrityError as exc:
        print("ERROR al insertar el cliente nuevo SIN venta: {}".format(exc))
    print("RESULTADO: no se puede dar de alta a Diego hasta que compre algo. "
          "El producto nuevo sin ventas sufre el mismo problema.")


def anomalia_borrado(conn, cur):
    """Al borrar la venta perdemos al cliente y su ciudad."""
    crear_desnormalizada(cur)
    cur.execute("DELETE FROM ventas_desnormalizada WHERE id_venta = 3")
    cur.execute("DELETE FROM ventas_desnormalizada WHERE id_venta = 6")
    mostrar(cur, "SELECT DISTINCT nombre_cliente, ciudad_cliente "
                 "FROM ventas_desnormalizada ORDER BY 1",
            "Clientes que 'siguen existiendo' tras borrar las ventas de Luis")
    print("RESULTADO: Luis Gomez desaparecio por completo de la base de datos, "
          "aunque seguia siendo cliente. Perdimos datos de clientes al borrar ventas.")


# ---------------------------------------------------------------- normalizar

def normalizar(conn, cur):
    """Crea el esquema normalizado con FKs activadas y migra los datos.

    Recrea primero la tabla desnormalizada con los datos originales, para
    que la migracion parta siempre del catalogo completo aunque antes se
    hayan ejecutado las demostraciones de anomalias.
    """
    crear_desnormalizada(cur)
    cur.executescript("""
        DROP TABLE IF EXISTS ventas;
        DROP TABLE IF EXISTS productos;
        DROP TABLE IF EXISTS clientes;
        CREATE TABLE clientes (
            id_cliente INTEGER PRIMARY KEY,
            nombre     TEXT NOT NULL,
            email      TEXT NOT NULL UNIQUE,
            ciudad     TEXT
        );
        CREATE TABLE productos (
            id_producto INTEGER PRIMARY KEY,
            nombre      TEXT NOT NULL UNIQUE,
            categoria   TEXT,
            precio      REAL NOT NULL CHECK (precio >= 0)
        );
        CREATE TABLE ventas (
            id_venta    INTEGER PRIMARY KEY,
            id_cliente  INTEGER NOT NULL REFERENCES clientes(id_cliente),
            id_producto INTEGER NOT NULL REFERENCES productos(id_producto),
            cantidad    INTEGER NOT NULL CHECK (cantidad > 0),
            total       REAL    NOT NULL,
            fecha       TEXT    NOT NULL
        );
    """)
    # Migracion: cada cliente/producto se inserta UNA vez, sin duplicados.
    cur.execute("INSERT INTO clientes (nombre, email, ciudad) "
                "SELECT DISTINCT nombre_cliente, email_cliente, ciudad_cliente "
                "FROM ventas_desnormalizada ORDER BY nombre_cliente")
    cur.execute("INSERT INTO productos (nombre, categoria, precio) "
                "SELECT DISTINCT producto, categoria, precio_unitario "
                "FROM ventas_desnormalizada ORDER BY producto")
    cur.execute("""INSERT INTO ventas (id_cliente, id_producto, cantidad, total, fecha)
                   SELECT c.id_cliente, p.id_producto, d.cantidad, d.total, d.fecha
                   FROM ventas_desnormalizada d
                   JOIN clientes c  ON c.nombre  = d.nombre_cliente
                   JOIN productos p ON p.nombre  = d.producto
                   ORDER BY d.id_venta""")
    mostrar(cur, "SELECT id_cliente, nombre, email, ciudad FROM clientes", "clientes (una fila por cliente)")
    mostrar(cur, "SELECT id_producto, nombre, categoria, precio FROM productos", "productos (una fila por producto)")
    mostrar(cur, "SELECT id_venta, id_cliente, id_producto, cantidad, total, fecha "
                 "FROM ventas ORDER BY id_venta", "ventas (solo lo propio de la venta)")
    n_clientes = cur.execute("SELECT COUNT(*) FROM clientes").fetchone()[0]
    n_productos = cur.execute("SELECT COUNT(*) FROM productos").fetchone()[0]
    n_ventas = cur.execute("SELECT COUNT(*) FROM ventas").fetchone()[0]
    n_originales = len(FILAS)
    if (n_clientes, n_productos, n_ventas) == (3, 5, n_originales):
        print("Migracion completa y sin perdidas: {} ventas -> {} clientes + "
              "{} productos + {} ventas. Cero redundancia: cada dato vive en "
              "una sola tabla.".format(n_originales, n_clientes, n_productos, n_ventas))
    else:
        print("AVISO: los conteos no coinciden ({} clientes, {} productos, "
              "{} ventas frente a {} ventas originales).".format(
                  n_clientes, n_productos, n_ventas, n_originales))


def comprobar_curacion(conn, cur):
    """Repite las tres operaciones que antes fallaban, ahora sobre el esquema normalizado."""
    cur.execute("PRAGMA foreign_keys = ON")
    print("1) ACTUALIZACION: cambiar el email de Ana ahora toca UNA fila de UNA tabla:")
    cur.execute("UPDATE clientes SET email = 'ana.torres@nuevo.org' WHERE nombre = 'Ana Torres'")
    mostrar(cur, "SELECT id_cliente, nombre, email FROM clientes WHERE nombre LIKE 'Ana%'",
            "clientes despues del UPDATE")
    print("2) INSERCION: dar de alta a Diego SIN que haya comprado nada:")
    cur.execute("INSERT INTO clientes (nombre, email, ciudad) "
                "VALUES ('Diego Soto', 'diego@mail.com', 'Santiago')")
    mostrar(cur, "SELECT nombre, ciudad FROM clientes WHERE nombre = 'Diego Soto'",
            "cliente nuevo registrado sin ventas")
    print("3) BORRADO: borrar UNA venta de Luis no borra a Luis:")
    cur.execute("DELETE FROM ventas WHERE id_cliente = "
                "(SELECT id_cliente FROM clientes WHERE nombre = 'Luis Gomez') "
                "AND id_venta = 3")
    mostrar(cur, "SELECT nombre, ciudad FROM clientes WHERE nombre = 'Luis Gomez'",
            "Luis sigue existiendo")
    print("4) INTEGRIDAD REFERENCIAL (con PRAGMA foreign_keys = ON):")
    try:
        cur.execute("INSERT INTO ventas (id_cliente, id_producto, cantidad, total, fecha) "
                    "VALUES (999, 1, 1, 10.0, '2025-01-01')")
        print("   Se inserto una venta de un cliente inexistente (FKs desactivadas).")
    except sqlite3.IntegrityError as exc:
        print("   Rechazado por el motor: {}".format(exc))
    print("Las tres anomalias desaparecieron: la estructura protege los datos.")


# ---------------------------------------------------------------- menu

MENU = [
    ("Ver la tabla desnormalizada", lambda conn, cur: (
        crear_desnormalizada(cur),
        mostrar(cur, "SELECT * FROM ventas_desnormalizada ORDER BY id_venta",
                "ventas_desnormalizada: todo repetido"))),
    ("Anomalia de ACTUALIZACION (email de Ana)", anomalia_actualizacion),
    ("Anomalia de INSERCION (cliente sin venta)", anomalia_insercion),
    ("Anomalia de BORRADO (venta de Luis)", anomalia_borrado),
    ("NORMALIZAR: crear esquema con FKs y migrar los datos", normalizar),
    ("Comprobar que las anomalias desaparecen (requiere opcion 5)",
     lambda conn, cur: comprobar_curacion(conn, cur)),
]


def pedir_entero(mensaje):
    while True:
        try:
            return int(input(mensaje).strip())
        except ValueError:
            print("Escribe un numero entero.")
        except EOFError:
            print()
            return None


def main():
    print("===== MODULO 03: NORMALIZACION EN PRACTICA =====")
    print("Base de datos de practica: {}".format(DB_PATH))
    conn = nueva_conexion()
    cur = conn.cursor()
    try:
        while True:
            print("\n===== MENU =====")
            for i, (titulo, _) in enumerate(MENU, start=1):
                print(" {}. {}".format(i, titulo))
            print(" 0. Salir")
            opcion = pedir_entero("Elige una opcion: ")
            if opcion is None or opcion == 0:
                print("Hasta pronto. Queda en: {}".format(DB_PATH))
                return
            if 1 <= opcion <= len(MENU):
                try:
                    MENU[opcion - 1][1](conn, cur)
                except sqlite3.Error as exc:
                    print("ERROR de SQLite: {}".format(exc))
            else:
                print("Opcion fuera de rango.")
    finally:
        conn.close()


if __name__ == "__main__":
    main()
