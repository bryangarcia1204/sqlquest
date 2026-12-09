#!/usr/bin/env python3
"""Solución Tarea 4 — ORDER BY dinámico seguro con listas blancas (Módulo 06).
Uso: python3 -I solucion_04.py"""
import csv
import os
import sqlite3
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "06_seguridad_sql_injection",
                                "ejemplos"))
from validar_entrada import columna_segura, direccion_segura  # noqa: E402

DB = os.path.join(os.path.dirname(os.path.abspath(__file__)), "sol04_productos.db")
# Lista blanca: el usuario solo puede pedir columnas que NOSOTROS aceptamos
COLUMNAS = {"id": "id_producto", "nombre": "nombre", "categoria": "categoria",
            "precio": "precio", "stock": "stock"}


def preparar() -> sqlite3.Connection:
    if os.path.exists(DB):
        os.remove(DB)
    conn = sqlite3.connect(DB)
    conn.execute("CREATE TABLE productos (id_producto INTEGER PRIMARY KEY, "
                 "nombre TEXT, categoria TEXT, precio REAL, stock INTEGER)")
    ruta = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                        "..", "..", "datos", "productos.csv")
    with open(ruta, encoding="utf-8", newline="") as f:
        for fila in csv.DictReader(f):
            conn.execute("INSERT INTO productos VALUES (?,?,?,?,?)",
                         (int(fila["id_producto"]), fila["nombre"],
                          fila["categoria"], float(fila["precio"]),
                          int(fila["stock"])))
    conn.commit()
    return conn


def listar(conn: sqlite3.Connection, columna_pedida: str, direccion_pedida: str):
    """Lista productos ordenados. La estructura del SQL (columna y dirección)
    sale de la LISTA BLANCA; nunca del texto del usuario."""
    try:
        columna = columna_segura(columna_pedida, COLUMNAS)
        columna_sql = COLUMNAS[columna]  # el alias seguro, no el texto original
        direccion = direccion_segura(direccion_pedida)
    except ValueError as exc:
        print(f"RECHAZADO por validación: {exc}")
        return
    # Los nombres de columna vienen de nuestro diccionario; no hay datos del
    # usuario interpolados (no habría nada que parametrizar aquí: los valores
    # con marcador ? no sirven para ORDER BY, y por eso se valida).
    sql = f"SELECT id_producto, nombre, categoria, precio, stock " \
          f"FROM productos ORDER BY {columna_sql} {direccion} LIMIT 8"
    for fila in conn.execute(sql):
        print("  ", fila)


def main() -> int:
    conn = preparar()
    print("=== ORDER BY seguro con listas blancas ===")
    casos = [
        ("precio", "DESC", "orden válido: precio descendente"),
        ("nombre", "asc", "orden válido: nombre ascendente"),
        ("precio; DROP TABLE productos", "DESC",
         "payload de destrucción: la columna no está en la lista blanca"),
        ("precio", "borrar; --", "payload en la dirección: no es ASC ni DESC"),
    ]
    for columna, direccion, titulo in casos:
        print(f"\nCaso: {titulo} (columna={columna!r}, direccion={direccion!r})")
        listar(conn, columna, direccion)
    n = conn.execute("SELECT COUNT(*) FROM productos").fetchone()[0]
    print(f"\nLa tabla sigue intacta tras todos los payloads: {n} productos.")
    print("Nota: con prepared statements el payload tampoco habría "
          "sobrevivido, pero ORDER BY no admite marcadores '?': la única "
          "protección posible para identificadores ES la lista blanca.")
    conn.close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
