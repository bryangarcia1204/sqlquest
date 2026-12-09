#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""verificar_modulo03.py — ejecuta las soluciones del módulo 03.

Tareas 1 a 4: diseño y análisis; se ejecuta el script (sus CREATE TABLE y
comentarios) sobre una base vacía para comprobar que el SQL es válido.
Tareas 5 y 6: se ejecutan sobre una copia temporal de practica/tienda.db y
se comprueban los índices, los planes de consulta y la tabla lista_deseos.

Cómo ejecutarlo (desde cualquier carpeta):
    python3 practica/soluciones/modulo03/verificar_modulo03.py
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
    if not os.path.exists(DB_ORIGINAL):
        spec = importlib.util.spec_from_file_location("crear_tienda",
                                                      CREAR_TIENDA)
        modulo = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(modulo)
        conn = modulo.crear_bd()
        conn.close()
    return DB_ORIGINAL


def leer(nombre_sql):
    with open(os.path.join(SOL_DIR, nombre_sql), encoding="utf-8") as fh:
        return fh.read()


def main():
    db = asegurar_base_datos()
    print("Base de datos usada para las tareas 5 y 6: {}\n".format(db))
    temporal = tempfile.mkdtemp(prefix="verif03_")
    todo_ok = True

    # ---------- Tareas 1-4: el SQL debe ejecutarse sin errores ----------
    for titulo, nombre in [
        ("Tarea 1: tablas normalizadas de pagos", "tarea01.sql"),
        ("Tarea 2: analisis de anomalias (solo comentarios)", "tarea02.sql"),
        ("Tarea 3: diagrama ER en ASCII (solo comentarios)", "tarea03.sql"),
        ("Tarea 4: justificacion de la PK sustituta (comentarios)", "tarea04.sql"),
    ]:
        print("== {} ({})".format(titulo, nombre))
        try:
            conn = sqlite3.connect(":memory:")
            conn.executescript(leer(nombre))
            conn.close()
            print("  script ejecutado sin errores")
        except sqlite3.Error as exc:
            todo_ok = False
            print("  ERROR: {}".format(exc))

    # ---------- Tarea 5: índices y planes de consulta ----------
    print("== Tarea 5: indices con justificacion (tarea05.sql)")
    try:
        db5 = os.path.join(temporal, "tarea05.db")
        shutil.copy(db, db5)
        conn = sqlite3.connect(db5)
        conn.executescript(leer("tarea05.sql"))
        indices = [f[1] for f in conn.execute(
            "SELECT * FROM sqlite_master WHERE type='index'").fetchall()]
        esperados = ["idx_ventas_cliente", "idx_productos_categoria_precio",
                     "idx_clientes_email"]
        for idx in esperados:
            print("  [indice {}] {}".format(
                idx, "creado" if idx in indices else "FALTA (error)"))
            if idx not in indices:
                todo_ok = False
        print("  [EXPLAIN venta por cliente]", conn.execute(
            "EXPLAIN QUERY PLAN SELECT v.id_venta, v.total FROM ventas v "
            "WHERE v.id_cliente = 14").fetchall())
        print("  [EXPLAIN catalogo por categoria]", conn.execute(
            "EXPLAIN QUERY PLAN SELECT nombre, precio FROM productos "
            "WHERE categoria = 'Libros' ORDER BY precio DESC").fetchall())
        conn.close()
    except sqlite3.Error as exc:
        todo_ok = False
        print("  ERROR: {}".format(exc))

    # ---------- Tarea 6: lista de deseos N:M ----------
    print("== Tarea 6: lista de deseos (tarea06.sql)")
    try:
        db6 = os.path.join(temporal, "tarea06.db")
        shutil.copy(db, db6)
        conn = sqlite3.connect(db6)
        conn.executescript(leer("tarea06.sql"))
        n = conn.execute("SELECT COUNT(*) FROM lista_deseos").fetchone()[0]
        print("  [filas en lista_deseos] {}".format(n))
        lista = conn.execute(
            "SELECT p.nombre, p.precio FROM lista_deseos ld "
            "JOIN productos p ON p.id_producto = ld.id_producto "
            "WHERE ld.id_cliente = 1 ORDER BY p.precio DESC").fetchall()
        print("  [lista del cliente 1] {}".format(lista))
        esperado = [("Lampara LED", 775.69), ("Novela historica", 61.86)]
        if lista != esperado:
            todo_ok = False
            print("  ERROR: se esperaba {}".format(esperado))
        try:
            conn.execute("INSERT INTO lista_deseos (id_cliente, id_producto) "
                         "VALUES (1, 3)")
            todo_ok = False
            print("  ERROR: el INSERT duplicado (1,3) NO fue rechazado")
        except sqlite3.IntegrityError as exc:
            print("  [duplicado (1,3)] rechazado correctamente: {}".format(exc))
        conn.close()
    except sqlite3.Error as exc:
        todo_ok = False
        print("  ERROR: {}".format(exc))

    print("\nVerificacion terminada{}.".format(
        "" if todo_ok else " CON ERRORES (revisa las tareas marcadas)"))
    sys.exit(0 if todo_ok else 1)


if __name__ == "__main__":
    main()
