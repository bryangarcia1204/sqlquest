#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""verificar_modulo01.py — ejecuta las soluciones SQL del módulo 01.

Para cada tarea copia practica/tienda.db a un archivo temporal (para no
alterar la base de datos original), ejecuta el script tareaNN.sql y muestra
las comprobaciones del criterio de aceptación. La tarea 7 además demuestra,
con try/except, los tres INSERT que el motor debe rechazar.

Cómo ejecutarlo (desde cualquier carpeta):
    python3 practica/soluciones/modulo01/verificar_modulo01.py
Si tienda.db no existe, se crea automáticamente con la lógica del módulo 01.
"""

import importlib.util
import os
import shutil
import sqlite3
import sys
import tempfile

SOL_DIR = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(SOL_DIR)))
DB_ORIGINAL = os.path.join(ROOT, "practica", "tienda.db")
CREAR_TIENDA = os.path.join(ROOT, "01_fundamentos_sql", "ejemplos",
                            "01_crear_tienda.py")


def asegurar_base_datos():
    """Devuelve la ruta de tienda.db, creándola si no existe."""
    if not os.path.exists(DB_ORIGINAL):
        spec = importlib.util.spec_from_file_location("crear_tienda",
                                                      CREAR_TIENDA)
        modulo = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(modulo)  # no ejecuta el menú (main está protegido)
        conn = modulo.crear_bd()
        conn.close()
    return DB_ORIGINAL


def ejecutar_tarea(nombre, ruta_sql, verificaciones, db_temporal):
    """Ejecuta un script SQL sobre una copia temporal y muestra comprobaciones."""
    with open(ruta_sql, encoding="utf-8") as fh:
        sql = fh.read()
    conn = sqlite3.connect(db_temporal)
    try:
        conn.executescript(sql)
        conn.commit()
        print("  script ejecutado sin errores")
        for titulo, consulta in verificaciones:
            cur = conn.execute(consulta)
            filas = cur.fetchall()
            cabecera = ", ".join(d[0] for d in cur.description)
            print("  [{}] ({}) {}".format(titulo, len(filas), cabecera))
            for fila in filas[:12]:
                print("      ", fila)
            if len(filas) > 12:
                print("       ... ({} filas mas)".format(len(filas) - 12))
    finally:
        conn.close()


def demostrar_restricciones(db_temporal):
    """Tarea 7: demuestra que el motor rechaza los tres INSERT inválidos."""
    conn = sqlite3.connect(db_temporal)
    intentos = [
        ("CHECK (puntuacion 1-5)",
         "INSERT INTO resenas (id_producto, autor, puntuacion) VALUES (1, 'Luis Gomez', 9)"),
        ("UNIQUE (id_producto, autor)",
         "INSERT INTO resenas (id_producto, autor, puntuacion) VALUES (1, 'Ana Torres', 2)"),
        ("NOT NULL (autor)",
         "INSERT INTO resenas (id_producto, autor, puntuacion) VALUES (1, NULL, 3)"),
    ]
    try:
        for titulo, sql in intentos:
            try:
                conn.execute(sql)
                print("  [{}] ERROR: el INSERT NO fue rechazado (no debia pasar)".format(titulo))
            except sqlite3.IntegrityError as exc:
                print("  [{}] rechazado correctamente: {}".format(titulo, exc))
        conn.commit()
    finally:
        conn.close()


def main():
    db = asegurar_base_datos()
    print("Base de datos usada: {}\n".format(db))

    tareas = [
        ("Tarea 1: proyeccion basica", "tarea01.sql", [
            ("20 filas ordenadas por nombre",
             "SELECT COUNT(*) FROM (SELECT nombre FROM clientes ORDER BY nombre)"),
        ]),
        ("Tarea 2: WHERE precio > 500", "tarea02.sql", [
            ("cuantos productos valen mas de 500",
             "SELECT COUNT(*) FROM productos WHERE precio > 500"),
            ("primero y ultimo del orden pedido",
             "SELECT nombre, precio FROM productos WHERE precio > 500 "
             "ORDER BY precio DESC LIMIT 1"),
        ]),
        ("Tarea 3: 5 clientes mas jovenes", "tarea03.sql", [
            ("los 5 mas jovenes",
             "SELECT nombre, edad FROM clientes ORDER BY edad, nombre LIMIT 5"),
        ]),
        ("Tarea 4: INSERT de producto", "tarea04.sql", [
            ("total de productos tras el INSERT (esperado 16)",
             "SELECT COUNT(*) FROM productos"),
            ("producto nuevo (esperado id 16)",
             "SELECT id_producto, nombre, precio, stock FROM productos "
             "WHERE nombre = 'Cable USB-C'"),
        ]),
        ("Tarea 5: UPDATE de stock en Libros", "tarea05.sql", [
            ("stock de los libros tras el UPDATE",
             "SELECT nombre, stock FROM productos WHERE categoria = 'Libros' ORDER BY nombre"),
        ]),
        ("Tarea 6: DELETE de clientes sin ventas", "tarea06.sql", [
            ("conteo tras el borrado (18 clientes, 60 ventas)",
             "SELECT 'clientes' AS tabla, COUNT(*) AS filas FROM clientes "
             "UNION ALL SELECT 'ventas', COUNT(*) FROM ventas"),
        ]),
        ("Tarea 7: CREATE TABLE resenas + restricciones", "tarea07.sql", []),
        ("Tarea 8: UPDATE recalculando totales", "tarea08.sql", [
            ("descuadres tras el UPDATE (esperado 0)",
             "SELECT COUNT(*) FROM ventas v JOIN productos p "
             "ON p.id_producto = v.id_producto "
             "WHERE v.total <> ROUND(v.cantidad * p.precio, 2)"),
            ("muestra recalculada",
             "SELECT v.id_venta, v.cantidad, p.nombre AS producto, v.total "
             "FROM ventas v JOIN productos p ON p.id_producto = v.id_producto "
             "ORDER BY v.id_venta LIMIT 5"),
        ]),
    ]

    temporal = tempfile.mkdtemp(prefix="verif01_")
    todo_ok = True
    for titulo, nombre_sql, verificaciones in tareas:
        print("== {} ({})".format(titulo, nombre_sql))
        db_temporal = os.path.join(temporal, nombre_sql.replace(".sql", ".db"))
        shutil.copy(db, db_temporal)
        try:
            ejecutar_tarea(titulo, os.path.join(SOL_DIR, nombre_sql),
                           verificaciones, db_temporal)
            if titulo.startswith("Tarea 7"):
                demostrar_restricciones(db_temporal)
        except sqlite3.Error as exc:
            todo_ok = False
            print("  ERROR: {}".format(exc))
    print("\nVerificacion terminada{}.".format(
        "" if todo_ok else " CON ERRORES (revisa las tareas marcadas)"))
    sys.exit(0 if todo_ok else 1)


if __name__ == "__main__":
    main()
