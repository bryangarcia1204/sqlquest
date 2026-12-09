#!/usr/bin/env python3
"""Solución Tarea 5 — Caché con TTL sobre consulta SQL de productos (Módulo 07).
Combina SQLite (fuente de datos) y Redis (capa de velocidad).
Uso: python3 -I solucion_05.py"""
import csv
import json
import os
import sqlite3
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "07_mongodb_redis", "ejemplos"))
from redis_cache import RedisSimulado  # noqa: E402

DB = os.path.join(os.path.dirname(os.path.abspath(__file__)), "sol05_productos.db")
CLAVE_CACHE = "cache:productos"


def abrir_redis():
    try:
        import redis
        r = redis.Redis(host="localhost", port=6379, decode_responses=True,
                        socket_timeout=2)
        r.ping()
        return r, "REAL"
    except Exception:
        return RedisSimulado(), "SIMULADO"


def preparar_sqlite() -> sqlite3.Connection:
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


def obtener_productos(conn: sqlite3.Connection, r) -> tuple[list, str]:
    """Patrón caché check-then-set: devuelve (productos, 'hit' o 'miss')."""
    crudo = r.get(CLAVE_CACHE)
    if crudo is not None:                       # HIT: viene del caché
        return json.loads(crudo), "hit"
    filas = conn.execute(                       # MISS: consulta a SQLite
        "SELECT id_producto, nombre, categoria, precio, stock "
        "FROM productos ORDER BY id_producto").fetchall()
    productos = [dict(zip(["id_producto", "nombre", "categoria",
                           "precio", "stock"], fila)) for fila in filas]
    r.set(CLAVE_CACHE, json.dumps(productos, ensure_ascii=False), ex=30)
    return productos, "miss"


def main() -> None:
    r, modo = abrir_redis()
    conn = preparar_sqlite()
    print(f"[INFO] Redis en modo {modo}; SQLite en {DB}")
    print("=== 5 llamadas a obtener_productos() (TTL del caché: 30 s) ===")
    hits = misses = 0
    for llamada in range(1, 6):
        productos, tipo = obtener_productos(conn, r)
        if tipo == "hit":
            hits += 1
        else:
            misses += 1
        print(f"  llamada {llamada}: {tipo.upper()} -> {len(productos)} productos")
    print(f"\nSQLite consultado {misses} vez/veces; caché servido {hits} veces.")
    print(f"TTL restante de la clave: {r.ttl(CLAVE_CACHE)} s")
    if hits == 4 and misses == 1:
        print("RESULTADO CORRECTO: 1 miss inicial + 4 hits.")
    else:
        print("RESULTADO INESPERADO: revisa el patrón check-then-set.")
    conn.close()


if __name__ == "__main__":
    main()
