#!/usr/bin/env python3
"""Solución Tarea 2 — Ranking de habilidades con agregación (Módulo 07).
Uso: python3 -I solucion_02.py"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "07_mongodb_redis", "ejemplos"))
from mongodb_pymongo import ColeccionSimulada, cargar_empleados  # noqa: E402

# Pipeline: $match hace el papel de WHERE, $unwind expande el array de
# habilidades (una fila por habilidad), $group es el GROUP BY, $sort ordena
# y $limit recorta el top 3.
PIPELINE = [
    {"$match": {"activo": True}},
    {"$unwind": "$habilidades"},
    {"$group": {"_id": "$habilidades", "n": {"$sum": 1}}},
    {"$sort": {"n": -1}},
    {"$limit": 3},
]


def main() -> None:
    col = ColeccionSimulada(cargar_empleados())
    print("=== Top 3 habilidades entre empleados activos (modo simulado) ===")
    resultados = list(col.aggregate(PIPELINE))
    for fila in resultados:
        print(f"   {fila['_id']:16s} {fila['n']} empleados")
    print("\nPipeline equivalente en mongosh:")
    print("  db.empleados.aggregate([" + ", ".join(str(e) for e in PIPELINE) + "])")
    print("\nComprobación manual (Python) del mismo cálculo:")
    conteo: dict = {}
    for doc in cargar_empleados():
        if doc["activo"]:
            for hab in doc["habilidades"]:
                conteo[hab] = conteo.get(hab, 0) + 1
    manual = sorted(conteo.items(), key=lambda par: par[1], reverse=True)[:3]
    manual_ids = {h for h, _ in manual}
    pipeline_ids = {f["_id"] for f in resultados}
    print("   Python:", manual)
    print("   ¿Coinciden los top 3?", manual_ids == pipeline_ids)


if __name__ == "__main__":
    main()
