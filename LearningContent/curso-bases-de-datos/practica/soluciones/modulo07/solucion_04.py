#!/usr/bin/env python3
"""Solución Tarea 4 — Índices y su efecto (Módulo 07).

Si hay servidor MongoDB real: crea el índice y compara el explain antes y
después (COLLSCAN -> IXSCAN). En modo simulado: emula el índice con un
diccionario (hash) y mide la diferencia de comparaciones.
Uso: python3 -I solucion_04.py"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "07_mongodb_redis", "ejemplos"))
from mongodb_pymongo import ColeccionSimulada, cargar_empleados  # noqa: E402


def modo_real() -> None:
    from pymongo import MongoClient
    client = MongoClient("mongodb://localhost:27017", serverSelectionTimeoutMS=2000)
    col = client["curso"]["empleados"]
    if col.count_documents({}) == 0:
        col.insert_many(cargar_empleados())
    consulta = {"departamento": "IT"}
    antes = col.find(consulta).explain("executionStatus")
    col.create_index("departamento")
    despues = col.find(consulta).explain("executionStatus")
    etapa = lambda plan: plan["queryPlanner"]["winningPlan"]["stage"]
    print("Antes del índice: ", etapa(antes), "(COLLSCAN = escaneo completo)")
    print("Después del índice:", etapa(despues), "(IXSCAN = usa el índice)")
    print("Índices de la colección:", col.index_information())
    client.close()


def modo_simulado() -> None:
    col = ColeccionSimulada(cargar_empleados())
    print("=== MODO SIMULADO: el índice emulado como diccionario (hash) ===\n")

    # Sin índice: hay que revisar TODOS los documentos (como un COLLSCAN)
    comparaciones_sin = 0
    resultado = []
    for doc in col.docs:
        comparaciones_sin += 1
        if doc.get("departamento") == "IT":
            resultado.append(doc)
    print(f"Sin índice: {comparaciones_sin} comparaciones "
          f"(todos los documentos; en MongoDB real = COLLSCAN)")
    print(f"   resultado: {[d['nombre'] for d in resultado]}\n")

    # Con índice: dict departamento -> lista de documentos
    indice: dict = {}
    for doc in col.docs:                 # la construcción del índice cuesta 1 pasada
        indice.setdefault(doc["departamento"], []).append(doc)
    consultas_con = 0
    resultado = indice.get("IT", [])
    consultas_con += 1
    print(f"Con índice: 1 lookup de diccionario (O(1); en MongoDB real = IXSCAN)")
    print(f"   resultado: {[d['nombre'] for d in resultado]}")

    print("""
Conclusiones:
- El índice acelera MUCHO las búsquedas por igualdad (find por departamento,
  como el índice del módulo 02 en SQL).
- Coste: mantener el diccionario en cada insert/update/delete (escrituras
  algo más lentas) y memoria/espacio extra.
- Sirve para igualdad y rangos de la PRIMERA clave; no acelera consultas
  que no filtran por la columna indexada.
""")


def main() -> None:
    try:
        from pymongo import MongoClient
        MongoClient("mongodb://localhost:27017",
                    serverSelectionTimeoutMS=2000).server_info()
        print("Servidor MongoDB detectado: modo REAL.\n")
        modo_real()
    except Exception:
        modo_simulado()


if __name__ == "__main__":
    main()
