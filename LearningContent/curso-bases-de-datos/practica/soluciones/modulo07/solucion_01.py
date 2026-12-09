#!/usr/bin/env python3
"""Solución Tarea 1 — CRUD de un empleado en MongoDB (Módulo 07).
Funciona en modo real (pymongo + servidor) o simulado.
Uso: python3 -I solucion_01.py"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "07_mongodb_redis", "ejemplos"))
from mongodb_pymongo import ColeccionSimulada, cargar_empleados  # noqa: E402


def abrir_coleccion():
    """Devuelve la colección real si hay servidor; si no, la simulada."""
    try:
        from pymongo import MongoClient
        client = MongoClient("mongodb://localhost:27017",
                             serverSelectionTimeoutMS=2000)
        client.server_info()
        col = client["curso"]["empleados"]
        if col.count_documents({}) == 0:
            col.insert_many(cargar_empleados())
        return col, client
    except Exception:
        return ColeccionSimulada(cargar_empleados()), None


def main() -> None:
    col, client = abrir_coleccion()
    print("[INFO] Modo:", "REAL (pymongo)" if client else "SIMULADO (Python puro)")

    # 1. INSERT: empleado nuevo con 2 habilidades y 1 proyecto
    nuevo = {"id_empleado": 998, "nombre": "Sara Dominguez",
             "departamento": "IT", "salario": 3000,
             "habilidades": ["Python", "MongoDB"],
             "proyectos": [{"nombre": "Proyecto-1", "horas": 80}],
             "activo": True}
    col.insert_one(nuevo)
    print("insert_one ->", col.find_one({"id_empleado": 998})["nombre"])

    # 2. UPDATE: subir el salario en 200 (leyendo el valor actual)
    actual = col.find_one({"id_empleado": 998})
    col.update_one({"id_empleado": 998}, {"$set": {"salario": actual["salario"] + 200}})
    print("update_one -> salario:", col.find_one({"id_empleado": 998})["salario"])

    # 3. SELECT con proyección (solo nombre y salario)
    print("find con proyección ->",
          col.find({"id_empleado": 998}, {"_id": 0, "nombre": 1, "salario": 1}))

    # 4. DELETE
    col.delete_one({"id_empleado": 998})
    print("delete_one -> ¿aún existe?",
          col.find_one({"id_empleado": 998}) is not None)

    if client:
        client.close()


if __name__ == "__main__":
    main()
