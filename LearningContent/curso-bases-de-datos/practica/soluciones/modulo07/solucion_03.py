#!/usr/bin/env python3
"""Solución Tarea 3 — Horas por empleado y por proyecto (Módulo 07).
Uso: python3 -I solucion_03.py"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "07_mongodb_redis", "ejemplos"))
from mongodb_pymongo import ColeccionSimulada, cargar_empleados  # noqa: E402

# Pipeline A: total de horas por empleado (los 5 con más horas)
PIPELINE_POR_EMPLEADO = [
    {"$unwind": "$proyectos"},
    {"$group": {"_id": "$nombre", "total_horas": {"$sum": "$proyectos.horas"}}},
    {"$sort": {"total_horas": -1}},
    {"$limit": 5},
]

# Pipeline B: total de horas acumuladas por nombre de proyecto (todos juntos)
PIPELINE_POR_PROYECTO = [
    {"$unwind": "$proyectos"},
    {"$group": {"_id": "$proyectos.nombre", "total_horas": {"$sum": "$proyectos.horas"}}},
    {"$sort": {"total_horas": -1}},
]


def main() -> None:
    col = ColeccionSimulada(cargar_empleados())
    print("=== Top 5 empleados por total de horas en proyectos ===")
    for fila in col.aggregate(PIPELINE_POR_EMPLEADO):
        print(f"   {fila['_id']:20s} {fila['total_horas']:6.0f} h")

    print("\n=== Total de horas por proyecto (entre todos los empleados) ===")
    for fila in col.aggregate(PIPELINE_POR_PROYECTO):
        print(f"   {fila['_id']:14s} {fila['total_horas']:7.0f} h")

    # Comprobación manual de una cifra: total de horas de "Proyecto-1"
    manual = sum(p["horas"] for d in cargar_empleados()
                 for p in d["proyectos"] if p["nombre"] == "Proyecto-1")
    via_pipeline = next(f["total_horas"] for f in col.aggregate(PIPELINE_POR_PROYECTO)
                        if f["_id"] == "Proyecto-1")
    print(f"\nComprobación 'Proyecto-1': pipeline={via_pipeline:.0f}, "
          f"manual={manual} -> ¿coinciden? {manual == via_pipeline}")


if __name__ == "__main__":
    main()
