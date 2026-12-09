#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""01_crear_tienda.py — Módulo 01: crear la base de datos de la tienda.

Crea la base de datos SQLite 'tienda.db' a partir del archivo universal
'practica/datos/tienda.sql' y carga en ella los datos de los CSV:
clientes.csv, productos.csv y ventas.csv. Después ofrece un menú numérico
para ejecutar consultas de ejemplo.

Cómo ejecutarlo:
    python3 01_crear_tienda.py          (desde la carpeta ejemplos/)
    python3 ejemplos/01_crear_tienda.py (desde 01_fundamentos_sql/)

Requisitos: Python 3 (el módulo sqlite3 viene incluido). No hay que
instalar nada: SQLite no necesita servidor.
"""

import csv
import os
import sqlite3
import sys

# ---------------------------------------------------------------- rutas
BASE_DIR = os.path.dirname(os.path.abspath(__file__))            # .../ejemplos
ROOT = os.path.dirname(os.path.dirname(BASE_DIR))                # .../curso-bases-de-datos
DATOS_DIR = os.path.join(ROOT, "practica", "datos")
DB_PATH = os.path.join(ROOT, "practica", "tienda.db")
SQL_PATH = os.path.join(DATOS_DIR, "tienda.sql")


def cargar_csv(cur, ruta_csv, tabla, columnas):
    """Lee un CSV delimitado por comas e inserta todas sus filas en `tabla`."""
    with open(ruta_csv, newline="", encoding="utf-8") as fh:
        lector = csv.DictReader(fh)
        filas = []
        for registro in lector:
            valores = []
            for col in columnas:
                dato = registro[col].strip()
                if dato == "":
                    valores.append(None)
                elif col in ("precio", "total"):
                    valores.append(float(dato))
                elif col in ("edad", "stock", "cantidad", "id_cliente",
                             "id_producto", "id_venta"):
                    valores.append(int(dato))
                else:
                    valores.append(dato)
            filas.append(tuple(valores))
        cur.executemany(
            "INSERT INTO {} ({}) VALUES ({})".format(
                tabla, ", ".join(columnas), ", ".join(["?"] * len(columnas))),
            filas,
        )
    return len(filas)


def crear_bd(db_path=DB_PATH):
    """Crea (o recrea) tienda.db y devuelve una conexión abierta a ella.

    Esta función es la que reutiliza el módulo 02 (03_joins_agregaciones.py)
    para reconstruir la base de datos si no existe.
    """
    if os.path.exists(db_path):
        os.remove(db_path)  # partimos siempre de cero para evitar duplicados
    conn = sqlite3.connect(db_path)
    cur = conn.cursor()
    with open(SQL_PATH, encoding="utf-8") as fh:
        cur.executescript(fh.read())

    n_clientes = cargar_csv(cur, os.path.join(DATOS_DIR, "clientes.csv"),
                            "clientes",
                            ["id_cliente", "nombre", "email", "ciudad",
                             "fecha_registro", "edad"])
    n_productos = cargar_csv(cur, os.path.join(DATOS_DIR, "productos.csv"),
                             "productos",
                             ["id_producto", "nombre", "categoria",
                              "precio", "stock"])
    n_ventas = cargar_csv(cur, os.path.join(DATOS_DIR, "ventas.csv"),
                          "ventas",
                          ["id_venta", "id_cliente", "id_producto",
                           "cantidad", "fecha", "total"])
    conn.commit()
    print("Base de datos creada en: {}".format(db_path))
    print("  clientes: {} filas | productos: {} filas | ventas: {} filas"
          .format(n_clientes, n_productos, n_ventas))
    return conn


def mostrar_tabla(cursor, sql, titulo):
    """Ejecuta una consulta y muestra el resultado en columnas alineadas."""
    cursor.execute(sql)
    filas = cursor.fetchall()
    cabeceras = [d[0] for d in cursor.description]
    anchos = [max(len(str(h)),
                  *(len(str(f[i])) for f in filas)) if filas else len(h)
              for i, h in enumerate(cabeceras)]
    print("\n--- {} ---".format(titulo))
    print(" | ".join(h.ljust(anchos[i]) for i, h in enumerate(cabeceras)))
    print("-+-".join("-" * a for a in anchos))
    for f in filas:
        print(" | ".join(str(v).ljust(anchos[i]) for i, v in enumerate(f)))
    print("({} filas)".format(len(filas)))


def pedir_entero(mensaje):
    """Pide un número entero al usuario y lo valida (no acepta letras)."""
    while True:
        try:
            texto = input(mensaje).strip()
            return int(texto)
        except ValueError:
            print("Opción no válida: escribe un número entero.")
        except EOFError:
            print()
            return None


CONSULTAS_EJEMPLO = [
    ("Clientes de Bogota (SELECT ... WHERE)",
     "SELECT id_cliente, nombre, email, edad FROM clientes "
     "WHERE ciudad = 'Bogota' ORDER BY nombre"),
    ("Los 5 productos mas caros (ORDER BY + LIMIT)",
     "SELECT nombre, categoria, precio FROM productos "
     "ORDER BY precio DESC LIMIT 5"),
    ("Productos de Electronica con stock mayor que 20 (AND)",
     "SELECT nombre, precio, stock FROM productos "
     "WHERE categoria = 'Electronica' AND stock > 20"),
    ("Clientes nacidos... edades entre 25 y 35 (BETWEEN)",
     "SELECT nombre, edad, ciudad FROM clientes "
     "WHERE edad BETWEEN 25 AND 35 ORDER BY edad"),
    ("Primera pagina del catalogo: 4 productos (LIMIT + OFFSET)",
     "SELECT id_producto, nombre, precio FROM productos "
     "ORDER BY id_producto LIMIT 4 OFFSET 0"),
    ("Ciudades distintas registradas (DISTINCT)",
     "SELECT DISTINCT ciudad FROM clientes ORDER BY ciudad"),
    ("Conteo de filas de cada tabla (COUNT)",
     "SELECT 'clientes' AS tabla, COUNT(*) AS filas FROM clientes "
     "UNION ALL SELECT 'productos', COUNT(*) FROM productos "
     "UNION ALL SELECT 'ventas', COUNT(*) FROM ventas"),
]


def menu_consultas(conn):
    """Menú numérico principal: consultas de ejemplo y búsquedas con datos del usuario."""
    cur = conn.cursor()
    while True:
        print("\n===== CONSULTAS DE EJEMPLO =====")
        for i, (titulo, _) in enumerate(CONSULTAS_EJEMPLO, start=1):
            print(" {}. {}".format(i, titulo))
        print(" {}. Buscar ventas de un cliente (te pide su id)".format(len(CONSULTAS_EJEMPLO) + 1))
        print(" {}. Buscar productos por categoria (te pide el nombre)".format(len(CONSULTAS_EJEMPLO) + 2))
        print(" 0. Salir")
        opcion = pedir_entero("Elige una opcion: ")
        if opcion is None or opcion == 0:
            print("Hasta pronto. La base de datos queda en: {}".format(DB_PATH))
            return
        n = len(CONSULTAS_EJEMPLO)
        if 1 <= opcion <= n:
            titulo, sql = CONSULTAS_EJEMPLO[opcion - 1]
            mostrar_tabla(cur, sql, titulo)
        elif opcion == n + 1:
            id_cli = pedir_entero("Id del cliente a buscar (1-20): ")
            if id_cli is None:
                return
            mostrar_tabla(cur,
                          "SELECT v.id_venta, p.nombre AS producto, v.cantidad, v.fecha, v.total "
                          "FROM ventas v JOIN productos p ON p.id_producto = v.id_producto "
                          "WHERE v.id_cliente = {} ORDER BY v.fecha".format(int(id_cli)),
                          "Ventas del cliente {}".format(id_cli))
        elif opcion == n + 2:
            categoria = input("Nombre de la categoria (Libros, Juguetes, Electronica, Hogar): ").strip()
            mostrar_tabla(cur,
                          "SELECT nombre, categoria, precio, stock FROM productos "
                          "WHERE categoria = '{}' ORDER BY precio".format(categoria.replace("'", "''")),
                          "Productos en categoria '{}'".format(categoria))
        else:
            print("Opcion fuera de rango: elige un numero del menu.")


def main():
    print("===== MÓDULO 01: CREAR LA BASE DE DATOS DE LA TIENDA =====")
    try:
        conn = crear_bd()
    except sqlite3.Error as exc:
        print("ERROR de SQLite al crear la base de datos: {}".format(exc))
        sys.exit(1)
    try:
        menu_consultas(conn)
    finally:
        conn.close()


if __name__ == "__main__":
    main()
