#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""verificar_modulo02.py — ejecuta las soluciones SQL del módulo 02.

Para cada tarea copia practica/tienda.db a un archivo temporal, ejecuta el
script tareaNN.sql y muestra las comprobaciones del criterio de aceptación.
Cómo ejecutarlo (desde cualquier carpeta):
    python3 practica/soluciones/modulo02/verificar_modulo02.py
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


def ejecutar_tarea(ruta_sql, verificaciones, db_temporal):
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


def main():
    db = asegurar_base_datos()
    print("Base de datos usada: {}\n".format(db))

    tareas = [
        ("Tarea 1: INNER JOIN de 3 tablas", "tarea01.sql", [
            ("ventas del 2025-01-01 (Bruno Castro / Termo acero)",
             "SELECT cliente, producto, cantidad, total, fecha FROM ("
             "SELECT c.nombre AS cliente, p.nombre AS producto, v.cantidad, "
             "v.total, v.fecha FROM ventas v JOIN clientes c ON c.id_cliente = v.id_cliente "
             "JOIN productos p ON p.id_producto = v.id_producto "
             "ORDER BY v.fecha, v.id_venta LIMIT 1)"),
            ("total de filas del reporte",
             "SELECT COUNT(*) FROM ventas v JOIN clientes c ON c.id_cliente = v.id_cliente "
             "JOIN productos p ON p.id_producto = v.id_producto"),
        ]),
        ("Tarea 2: LEFT JOIN clientes sin compras", "tarea02.sql", [
            ("clientes sin compras (esperado 2)",
             "SELECT c.nombre FROM clientes c LEFT JOIN ventas v "
             "ON v.id_cliente = c.id_cliente WHERE v.id_venta IS NULL ORDER BY c.nombre"),
        ]),
        ("Tarea 3: GROUP BY ingresos por categoria", "tarea03.sql", [
            ("informe por categoria (esperado 4 filas, Juguetes arriba)",
             "SELECT p.categoria, COUNT(*) AS n, ROUND(SUM(v.total),2) AS ing "
             "FROM ventas v JOIN productos p ON p.id_producto = v.id_producto "
             "GROUP BY p.categoria ORDER BY ing DESC"),
        ]),
        ("Tarea 4: HAVING ciudades con >= 7 ventas", "tarea04.sql", [
            ("ciudades filtradas (esperado 5 filas)",
             "SELECT * FROM (SELECT c.ciudad, COUNT(*) AS n FROM ventas v "
             "JOIN clientes c ON c.id_cliente = v.id_cliente GROUP BY c.ciudad "
             "HAVING COUNT(*) >= 7 ORDER BY n DESC)"),
        ]),
        ("Tarea 5: Top 5 productos por ingresos", "tarea05.sql", [
            ("ranking top 5",
             "SELECT * FROM (SELECT p.nombre, COUNT(*) AS n, ROUND(SUM(v.total),2) AS ing "
             "FROM ventas v JOIN productos p ON p.id_producto = v.id_producto "
             "GROUP BY p.id_producto ORDER BY ing DESC LIMIT 5)"),
        ]),
        ("Tarea 6: subconsulta grandes clientes", "tarea06.sql", [
            ("cantidad de clientes sobre el promedio (esperado 14)",
             "SELECT COUNT(*) FROM (SELECT c.id_cliente FROM clientes c "
             "JOIN ventas v ON v.id_cliente = c.id_cliente GROUP BY c.id_cliente "
             "HAVING SUM(v.total) > (SELECT AVG(total) FROM ventas))"),
            ("los 3 mayores",
             "SELECT * FROM (SELECT c.nombre, ROUND(SUM(v.total),2) AS gasto "
             "FROM clientes c JOIN ventas v ON v.id_cliente = c.id_cliente "
             "GROUP BY c.id_cliente HAVING SUM(v.total) > (SELECT AVG(total) FROM ventas) "
             "ORDER BY gasto DESC LIMIT 3)"),
        ]),
        ("Tarea 7: vista resumen_clientes", "tarea07.sql", [
            ("filas de la vista (esperado 20)",
             "SELECT COUNT(*) FROM resumen_clientes"),
            ("clientes con 0 compras segun la vista",
             "SELECT nombre, n_compras, gasto FROM resumen_clientes "
             "WHERE n_compras = 0 ORDER BY nombre"),
        ]),
        ("Tarea 8: transaccion de venta", "tarea08.sql", [
            ("ventas y stock tras COMMIT (61 y 15)",
             "SELECT 'ventas' AS tabla, COUNT(*) AS filas FROM ventas "
             "UNION ALL SELECT 'stock teclado', stock FROM productos WHERE id_producto = 1"),
        ]),
    ]

    temporal = tempfile.mkdtemp(prefix="verif02_")
    todo_ok = True
    for titulo, nombre_sql, verificaciones in tareas:
        print("== {} ({})".format(titulo, nombre_sql))
        db_temporal = os.path.join(temporal, nombre_sql.replace(".sql", ".db"))
        shutil.copy(db, db_temporal)
        try:
            ejecutar_tarea(os.path.join(SOL_DIR, nombre_sql),
                           verificaciones, db_temporal)
        except sqlite3.Error as exc:
            todo_ok = False
            print("  ERROR: {}".format(exc))
    print("\nVerificacion terminada{}.".format(
        "" if todo_ok else " CON ERRORES (revisa las tareas marcadas)"))
    sys.exit(0 if todo_ok else 1)


if __name__ == "__main__":
    main()
