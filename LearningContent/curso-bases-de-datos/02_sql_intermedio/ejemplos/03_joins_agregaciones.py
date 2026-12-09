#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""03_joins_agregaciones.py — Módulo 02: JOINs, agregaciones y transacciones.

Menú interactivo que ejecuta 10 consultas de ejemplo sobre la base de datos
tienda.db: INNER/LEFT JOIN, GROUP BY + HAVING, subconsultas, una vista y el
registro de una venta dentro de una transacción (BEGIN/COMMIT/ROLLBACK).

Si tienda.db no existe, se crea automáticamente reutilizando la lógica del
módulo 01 (el script 01_crear_tienda.py, que carga el SQL y los CSV).

Cómo ejecutarlo:
    python3 ejemplos/03_joins_agregaciones.py
"""

import importlib.util
import os
import sqlite3
import sys

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(BASE_DIR))
DB_PATH = os.path.join(ROOT, "practica", "tienda.db")
CREAR_TIENDA = os.path.join(ROOT, "01_fundamentos_sql", "ejemplos",
                            "01_crear_tienda.py")


def obtener_conexion(db_path=DB_PATH):
    """Abre tienda.db; si no existe, la construye con la lógica del módulo 01."""
    if not os.path.exists(db_path):
        print("tienda.db no existe; creandola con 01_crear_tienda.py ...")
        spec = importlib.util.spec_from_file_location("crear_tienda",
                                                      CREAR_TIENDA)
        modulo = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(modulo)
        conn = modulo.crear_bd(db_path)
        conn.close()
    conn = sqlite3.connect(db_path)
    conn.isolation_level = None  # control explicito de transacciones (BEGIN/COMMIT)
    return conn


def mostrar_tabla(cur, sql, titulo, parametros=()):
    """Ejecuta una consulta y muestra el resultado en columnas alineadas."""
    cur.execute(sql, parametros)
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


def pedir_entero(mensaje):
    """Pide un entero por teclado; devuelve None si el usuario corta la entrada."""
    while True:
        try:
            return int(input(mensaje).strip())
        except ValueError:
            print("Escribe un numero entero.")
        except EOFError:
            print()
            return None


# Consultas fijas del menú: (título, SQL, necesita pedir algo)
CONSULTAS = [
    ("INNER JOIN de 3 tablas: ventas con cliente y producto",
     """SELECT v.id_venta, c.nombre AS cliente, p.nombre AS producto,
               v.cantidad, v.total, v.fecha
        FROM ventas v
        INNER JOIN clientes c ON c.id_cliente = v.id_cliente
        INNER JOIN productos p ON p.id_producto = v.id_producto
        ORDER BY v.fecha, v.id_venta LIMIT 10""", False),
    ("LEFT JOIN: clientes SIN ninguna compra",
     """SELECT c.id_cliente, c.nombre, c.ciudad
        FROM clientes c
        LEFT JOIN ventas v ON v.id_cliente = c.id_cliente
        WHERE v.id_venta IS NULL
        ORDER BY c.nombre""", False),
    ("GROUP BY: ingresos y ventas por categoria",
     """SELECT p.categoria, COUNT(*) AS n_ventas, ROUND(SUM(v.total), 2) AS ingresos
        FROM ventas v
        JOIN productos p ON p.id_producto = v.id_producto
        GROUP BY p.categoria
        ORDER BY ingresos DESC""", False),
    ("GROUP BY + HAVING: categorias con ingresos mayores a 5000",
     """SELECT p.categoria, ROUND(SUM(v.total), 2) AS ingresos
        FROM ventas v
        JOIN productos p ON p.id_producto = v.id_producto
        GROUP BY p.categoria
        HAVING SUM(v.total) > 5000
        ORDER BY ingresos DESC""", False),
    ("Agregaciones globales: COUNT, SUM, AVG, MIN, MAX de ventas",
     """SELECT COUNT(*) AS n_ventas, ROUND(SUM(total), 2) AS ingresos,
               ROUND(AVG(total), 2) AS ticket_medio,
               ROUND(MIN(total), 2) AS menor, ROUND(MAX(total), 2) AS mayor
        FROM ventas""", False),
    ("GROUP BY en 2 tablas: gasto medio por ciudad del cliente",
     """SELECT c.ciudad, COUNT(*) AS n_ventas, ROUND(AVG(v.total), 2) AS gasto_medio
        FROM ventas v
        JOIN clientes c ON c.id_cliente = v.id_cliente
        GROUP BY c.ciudad
        ORDER BY n_ventas DESC""", False),
    ("Subconsulta: clientes que gastaron mas que el ticket promedio",
     """SELECT c.nombre, ROUND(SUM(v.total), 2) AS gasto
        FROM clientes c
        JOIN ventas v ON v.id_cliente = c.id_cliente
        GROUP BY c.id_cliente
        HAVING SUM(v.total) > (SELECT AVG(total) FROM ventas)
        ORDER BY gasto DESC""", False),
    ("Subconsulta: productos con menos de 3 ventas",
     """SELECT p.nombre, p.categoria,
               (SELECT COUNT(*) FROM ventas v WHERE v.id_producto = p.id_producto) AS ventas
        FROM productos p
        WHERE (SELECT COUNT(*) FROM ventas v WHERE v.id_producto = p.id_producto) < 3
        ORDER BY ventas, p.nombre""", False),
    ("Vista: crear resumen_clientes y consultar el top 5 de gasto",
     None, False),  # se ejecuta con una funcion especial (dos pasos)
    ("Transaccion: registrar una venta nueva (pide datos)",
     None, True),   # se ejecuta con una funcion especial (pide datos al usuario)
]


def ejecutar_vista(cur):
    """Crea (o recrea) la vista resumen_clientes y la consulta."""
    cur.execute("DROP VIEW IF EXISTS resumen_clientes")
    cur.execute("""CREATE VIEW resumen_clientes AS
                   SELECT c.id_cliente, c.nombre, c.ciudad,
                          COUNT(v.id_venta) AS n_compras,
                          COALESCE(SUM(v.total), 0) AS gasto_total
                   FROM clientes c
                   LEFT JOIN ventas v ON v.id_cliente = c.id_cliente
                   GROUP BY c.id_cliente""")
    mostrar_tabla(cur, """SELECT nombre, ciudad, n_compras, ROUND(gasto_total, 2) AS gasto
                          FROM resumen_clientes
                          ORDER BY gasto_total DESC LIMIT 5""",
                  "Top 5 clientes por gasto (via vista resumen_clientes)")


def ejecutar_transaccion(conn, cur):
    """Registra una venta y descuenta stock dentro de una transaccion.

    Si el cliente o el producto no existen, o el stock no alcanza,
    se hace ROLLBACK y la base de datos queda exactamente igual.
    """
    id_cliente = pedir_entero("Id del cliente (1-20): ")
    if id_cliente is None:
        return
    id_producto = pedir_entero("Id del producto (1-15): ")
    if id_producto is None:
        return
    cantidad = pedir_entero("Cantidad a comprar: ")
    if cantidad is None:
        return

    cliente = cur.execute("SELECT nombre FROM clientes WHERE id_cliente = ?",
                          (id_cliente,)).fetchone()
    producto = cur.execute("SELECT nombre, precio, stock FROM productos WHERE id_producto = ?",
                           (id_producto,)).fetchone()
    if cliente is None or producto is None:
        print("ERROR: el cliente o el producto no existen (ROLLBACK implicito: nada se escribio).")
        return
    if producto[2] < cantidad:
        print("ERROR: stock insuficiente ({0} disponibles). Nada se escribio.".format(producto[2]))
        return

    total = round(producto[1] * cantidad, 2)
    try:
        cur.execute("BEGIN")
        cur.execute("INSERT INTO ventas (id_cliente, id_producto, cantidad, fecha, total) "
                    "VALUES (?, ?, ?, DATE('now'), ?)",
                    (id_cliente, id_producto, cantidad, total))
        cur.execute("UPDATE productos SET stock = stock - ? WHERE id_producto = ?",
                    (cantidad, id_producto))
        cur.execute("COMMIT")
        print("Venta registrada con EXITO: {0} compra '{1}' x{2} por {3} "
              "(stock restante: {4})".format(cliente[0], producto[0], cantidad,
                                             total, producto[2] - cantidad))
    except sqlite3.Error as exc:
        cur.execute("ROLLBACK")
        print("ERROR durante la transaccion ({0}); se hizo ROLLBACK: "
              "no se inserto la venta ni se toco el stock.".format(exc))


def menu(conn):
    cur = conn.cursor()
    while True:
        print("\n===== MODULO 02: JOINS, AGREGACIONES Y TRANSACCIONES =====")
        for i, (titulo, _, _) in enumerate(CONSULTAS, start=1):
            print(" {}. {}".format(i, titulo))
        print(" 0. Salir")
        opcion = pedir_entero("Elige una opcion: ")
        if opcion is None or opcion == 0:
            print("Hasta pronto.")
            return
        if not 1 <= opcion <= len(CONSULTAS):
            print("Opcion fuera de rango.")
            continue
        titulo, sql, interactivo = CONSULTAS[opcion - 1]
        try:
            if titulo.startswith("Vista:"):
                ejecutar_vista(cur)
            elif titulo.startswith("Transaccion:"):
                ejecutar_transaccion(conn, cur)
            else:
                mostrar_tabla(cur, sql, titulo)
        except sqlite3.Error as exc:
            print("ERROR de SQLite: {}".format(exc))


def main():
    print("===== MODULO 02: CONSULTAS INTERMEDIAS SOBRE LA TIENDA =====")
    try:
        conn = obtener_conexion()
    except sqlite3.Error as exc:
        print("ERROR al abrir la base de datos: {}".format(exc))
        sys.exit(1)
    try:
        menu(conn)
    finally:
        conn.close()


if __name__ == "__main__":
    main()
