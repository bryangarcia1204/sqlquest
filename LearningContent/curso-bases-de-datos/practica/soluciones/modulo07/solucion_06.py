#!/usr/bin/env python3
"""Solución Tarea 6 — Leaderboard de ventas con sorted set (Módulo 07).
Uso: python3 -I solucion_06.py"""
import csv
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "07_mongodb_redis", "ejemplos"))
from redis_cache import RedisSimulado  # noqa: E402

DATOS = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                     "..", "..", "datos")


def abrir_redis():
    try:
        import redis
        r = redis.Redis(host="localhost", port=6379, decode_responses=True,
                        socket_timeout=2)
        r.ping()
        return r, "REAL"
    except Exception:
        return RedisSimulado(), "SIMULADO"


def cargar_totales_por_cliente() -> dict:
    """Suma el total de compras por cliente desde ventas.csv."""
    totales: dict = {}
    with open(os.path.join(DATOS, "ventas.csv"), encoding="utf-8",
              newline="") as f:
        for fila in csv.DictReader(f):
            id_cli = int(fila["id_cliente"])
            totales[id_cli] = totales.get(id_cli, 0.0) + float(fila["total"])
    return totales


def cargar_nombres() -> dict:
    with open(os.path.join(DATOS, "clientes.csv"), encoding="utf-8",
              newline="") as f:
        return {int(fila["id_cliente"]): fila["nombre"]
                for fila in csv.DictReader(f)}


def main() -> None:
    r, modo = abrir_redis()
    nombres = cargar_nombres()
    totales = cargar_totales_por_cliente()

    # ZADD de cada cliente con su total de compras como score
    r.zadd("leaderboard:ventas",
           {f"cliente:{id_cli}": round(total, 2)
            for id_cli, total in totales.items()})
    print(f"[INFO] Redis en modo {modo}; {len(totales)} clientes en el sorted set")

    # ZREVRANGE: top 5 compradores
    print("\n=== Top 5 clientes por total comprado ===")
    for i, (miembro, score) in enumerate(r.zrevrange("leaderboard:ventas", 0, 4, True), 1):
        id_cli = int(miembro.split(":")[1])
        print(f"   {i}. {nombres[id_cli]:16s} {score:9.2f} EUR")

    # ZRANK: posición de un cliente concreto
    objetivo = 2  # Luis Gomez
    clave = f"cliente:{objetivo}"
    print(f"\nZRANK de {nombres[objetivo]} ({clave}):",
          r.zrank("leaderboard:ventas", clave),
          "(0 = el que menos ha comprado)")

    # ZINCRBY: una venta nueva sube la puntuación y el ranking cambia
    print(f"\nNueva compra de 3000 EUR para {nombres[objetivo]} (ZINCRBY)...")
    r.zincrby("leaderboard:ventas", 3000, clave) if hasattr(
        r, "zincrby") else r.zadd("leaderboard:ventas", {clave: totales[objetivo] + 3000})
    posicion_antes = r.zrank("leaderboard:ventas", clave)
    top = [m for m, _ in r.zrevrange("leaderboard:ventas", 0, 4, True)]
    if clave in top:
        print(f"  {nombres[objetivo]} ahora está en el TOP 5")
    print("  Nuevo top 3:",
          [(nombres[int(m.split(':')[1])], f"{s:.0f} EUR")
           for m, s in r.zrevrange("leaderboard:ventas", 0, 2, True)])


if __name__ == "__main__":
    main()
