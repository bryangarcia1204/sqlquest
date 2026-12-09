#!/usr/bin/env python3
"""mongodb_pymongo.py — CRUD, filtros y agregaciones de MongoDB (Módulo 07).

Si pymongo está instalado Y hay un servidor MongoDB en localhost:27017,
usa el cliente real. Si no, ejecuta un MODO SIMULADO educativo en Python
puro que emula find (filtros y proyecciones), insert/update/delete y las
etapas de agregación $match/$group/$sort/$limit/$unwind sobre los 30
documentos de practica/datos/empleados.json, para que el alumno vea el
comportamiento sin instalar servidor.

Datos: empleados.json (30 documentos con id_empleado, nombre, departamento,
salario, habilidades, proyectos, activo).

Uso: python3 -I mongodb_pymongo.py
"""
import json
import os
import sys

DATOS = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                     "..", "..", "practica", "datos", "empleados.json")


def cargar_empleados() -> list:
    with open(DATOS, encoding="utf-8") as f:
        return json.load(f)


# ===========================================================================
# MODO REAL (pymongo)
# ===========================================================================
def modo_real() -> None:
    from pymongo import MongoClient
    documentos = cargar_empleados()
    client = MongoClient("mongodb://localhost:27017",
                         serverSelectionTimeoutMS=3000)
    col = client["curso"]["empleados"]

    # Partimos de una colección limpia para que la demo sea repetible
    col.drop()
    col.insert_many(documentos)
    print(f"[REAL] Colección creada con {col.count_documents({})} documentos")

    print("\n=== 1) CRUD ===")
    col.insert_one({"id_empleado": 999, "nombre": "Contratado Demo",
                    "departamento": "IT", "salario": 2500,
                    "habilidades": ["Python"], "proyectos": [], "activo": True})
    print("insert_one ->", col.find_one({"id_empleado": 999})["nombre"])
    col.update_one({"id_empleado": 999}, {"$set": {"salario": 2600}})
    print("update_one -> salario:",
          col.find_one({"id_empleado": 999})["salario"])
    col.delete_one({"id_empleado": 999})
    print("delete_one -> quedan", col.count_documents({}), "documentos")

    print("\n=== 2) find con filtro y proyección ===")
    for doc in col.find({"salario": {"$gt": 3500}},
                        {"_id": 0, "nombre": 1, "salario": 1}).limit(5):
        print("  ", doc)

    print("\n=== 3) Agregaciones ===")
    pipeline = [
        {"$match": {"activo": True}},
        {"$group": {"_id": "$departamento",
                    "media": {"$avg": "$salario"},
                    "n": {"$sum": 1}}},
        {"$sort": {"media": -1}},
    ]
    for fila in col.aggregate(pipeline):
        print(f"   {fila['_id']:14s} media={fila['media']:8.1f} n={fila['n']}")

    print("\n=== 4) $unwind: agrupar por cada habilidad ===")
    pipeline2 = [
        {"$unwind": "$habilidades"},
        {"$group": {"_id": "$habilidades", "n": {"$sum": 1}}},
        {"$sort": {"n": -1}},
        {"$limit": 5},
    ]
    for fila in col.aggregate(pipeline2):
        print(f"   {fila['_id']:16s} {fila['n']} empleados")

    print("\n=== 5) Índices ===")
    col.create_index("departamento")
    col.create_index([("salario", -1)])
    print("Creados índices: departamento (asc) y salario (desc)")
    print("Verifica con mongosh: db.empleados.find({departamento:'IT'})"
          ".explain('executionStatus')")
    client.close()


# ===========================================================================
# MODO SIMULADO (Python puro): emula el comportamiento de pymongo
# ===========================================================================
class ColeccionSimulada:
    """Mini-MongoDB educativa sobre una lista de diccionarios.

    Emula: insert_many, insert_one, find (con $gt/$gte/$lt/$in/$ne y
    proyección), update_one ($set), delete_one, count_documents y
    aggregate con $match, $group ($avg/$sum/$min/$max), $sort, $limit
    y $unwind. Solo para aprender: no es una implementación completa.
    """

    def __init__(self, documentos=None):
        self.docs = list(documentos or [])
        self._siguiente_oid = 1

    # ------------------------- utilidades internas -------------------------
    @staticmethod
    def _cumple(doc: dict, filtro: dict) -> bool:
        for clave, cond in filtro.items():
            if isinstance(cond, dict):
                for op, valor in cond.items():
                    actual = doc.get(clave, 0)
                    if op == "$gt":
                        cumple = actual > valor
                    elif op == "$gte":
                        cumple = actual >= valor
                    elif op == "$lt":
                        cumple = actual < valor
                    elif op == "$in":
                        cumple = actual in valor
                    elif op == "$ne":
                        cumple = actual != valor
                    else:
                        raise ValueError(f"Operador no emulado: {op}")
                    if not cumple:
                        return False
            elif doc.get(clave) != cond:
                return False
        return True

    @staticmethod
    def _proyecta(doc: dict, proyeccion: dict | None) -> dict:
        if not proyeccion:
            return dict(doc)
        incluir = {c: v for c, v in proyeccion.items() if v}
        if "_id" not in incluir:
            incluir["_id"] = 0
        salida = {}
        if incluir.get("_id", 1):
            salida["_id"] = doc.get("_id")
        for clave, v in incluir.items():
            if clave != "_id" and v and clave in doc:
                salida[clave] = doc[clave]
        return salida

    # ------------------------------ CRUD -----------------------------------
    def insert_many(self, docs):
        for d in docs:
            self.insert_one(dict(d))
        return len(docs)

    def insert_one(self, doc):
        nuevo = dict(doc)
        nuevo.setdefault("_id", self._siguiente_oid)
        self._siguiente_oid += 1
        self.docs.append(nuevo)
        return nuevo

    def find_one(self, filtro):
        for d in self.docs:
            if self._cumple(d, filtro):
                return d
        return None

    def find(self, filtro=None, proyeccion=None, limite=None):
        resultados = [self._proyecta(d, proyeccion)
                      for d in self.docs if self._cumple(d, filtro or {})]
        return resultados[:limite] if limite else resultados

    def count_documents(self, filtro=None):
        return sum(1 for d in self.docs if self._cumple(d, filtro or {}))

    def update_one(self, filtro, cambios):
        if "$set" not in cambios:
            raise ValueError("Solo se emula update_one con $set")
        for d in self.docs:
            if self._cumple(d, filtro):
                d.update(cambios["$set"])
                return 1
        return 0

    def delete_one(self, filtro):
        for i, d in enumerate(self.docs):
            if self._cumple(d, filtro):
                del self.docs[i]
                return 1
        return 0

    # --------------------------- agregaciones ------------------------------
    @staticmethod
    def _resuelve(doc: dict, ruta: str):
        """Resuelve '$campo' y '$campo.subcampo' (rutas anidadas con puntos)."""
        if not isinstance(ruta, str) or not ruta.startswith("$"):
            return ruta
        partes = ruta[1:].split(".")
        valor = doc
        for parte in partes:
            if not isinstance(valor, dict):
                return None
            valor = valor.get(parte)
        return valor

    def aggregate(self, pipeline):
        filas = list(self.docs)
        for etapa in pipeline:
            nombre = next(iter(etapa))
            spec = etapa[nombre]
            if nombre == "$match":
                filas = [f for f in filas if self._cumple(f, spec)]
            elif nombre == "$unwind":
                expandidas = []
                for f in filas:
                    valor = f.get(spec.lstrip("$"))
                    for elemento in (valor or []):
                        nuevo = dict(f)
                        nuevo[spec.lstrip("$")] = elemento
                        expandidas.append(nuevo)
                filas = expandidas
            elif nombre == "$group":
                grupos: dict = {}
                for f in filas:
                    clave = self._resuelve(f, spec["_id"])
                    grupos.setdefault(clave, []).append(f)
                filas = []
                for clave, miembros in grupos.items():
                    fila = {"_id": clave}
                    for campo, agregado in spec.items():
                        if campo == "_id":
                            continue
                        op, referencia = next(iter(agregado.items()))
                        valores = [self._resuelve(m, referencia)
                                   for m in miembros]
                        if op == "$avg":
                            fila[campo] = sum(valores) / len(valores)
                        elif op == "$sum":
                            # {"$sum": 1} cuenta documentos; con campo, suma
                            fila[campo] = len(miembros) if referencia == 1 \
                                else sum(valores)
                        elif op == "$min":
                            fila[campo] = min(valores)
                        elif op == "$max":
                            fila[campo] = max(valores)
                        else:
                            raise ValueError(f"Agregado no emulado: {op}")
                    filas.append(fila)
            elif nombre == "$sort":
                for clave, sentido in reversed(list(spec.items())):
                    filas.sort(key=lambda f, c=clave: f.get(c, 0),
                               reverse=(sentido == -1))
            elif nombre == "$limit":
                filas = filas[:spec]
            else:
                raise ValueError(f"Etapa no emulada: {nombre}")
        return filas


def modo_simulado() -> None:
    documentos = cargar_empleados()
    col = ColeccionSimulada()
    n_insertados = col.insert_many(documentos)
    print(f"[SIMULADO] Colección creada con {n_insertados} documentos "
          f"(sin servidor MongoDB: mini-emulación educativa en Python puro)")

    print("\n=== 1) CRUD ===")
    col.insert_one({"id_empleado": 999, "nombre": "Contratado Demo",
                    "departamento": "IT", "salario": 2500,
                    "habilidades": ["Python"], "proyectos": [], "activo": True})
    print("insert_one ->", col.find_one({"id_empleado": 999})["nombre"])
    col.update_one({"id_empleado": 999}, {"$set": {"salario": 2600}})
    print("update_one -> salario:",
          col.find_one({"id_empleado": 999})["salario"])
    col.delete_one({"id_empleado": 999})
    print("delete_one -> quedan", col.count_documents({}), "documentos")

    print("\n=== 2) find con filtro y proyección "
          "(find({salario: {$gt: 3500}}, {nombre:1, salario:1})) ===")
    for doc in col.find({"salario": {"$gt": 3500}},
                        {"_id": 0, "nombre": 1, "salario": 1})[:5]:
        print("  ", doc)

    print("\n=== 3) Agregación $match + $group($avg,$sum) + $sort ===")
    pipeline = [
        {"$match": {"activo": True}},
        {"$group": {"_id": "$departamento",
                    "media": {"$avg": "$salario"},
                    "n": {"$sum": 1}}},
        {"$sort": {"media": -1}},
    ]
    for fila in col.aggregate(pipeline):
        print(f"   {fila['_id']:14s} media={fila['media']:8.1f} n={fila['n']}")

    print("\n=== 4) $unwind sobre habilidades + group + limit 5 ===")
    pipeline2 = [
        {"$unwind": "$habilidades"},
        {"$group": {"_id": "$habilidades", "n": {"$sum": 1}}},
        {"$sort": {"n": -1}},
        {"$limit": 5},
    ]
    for fila in col.aggregate(pipeline2):
        print(f"   {fila['_id']:16s} {fila['n']} empleados")

    print("\n=== 5) Índices (explicado) ===")
    print("En MongoDB real: db.empleados.createIndex({departamento: 1}) "
          "acelera find por departamento; el modo simulado no implementa "
          "índices, pero la idea es la misma que en SQL (módulo 02).")


def main() -> None:
    try:
        import pymongo  # noqa: F401
        tiene_pymongo = True
    except ImportError:
        tiene_pymongo = False

    if tiene_pymongo:
        # Comprobar si hay servidor disponible antes de comprometernos
        try:
            from pymongo import MongoClient
            client = MongoClient("mongodb://localhost:27017",
                                 serverSelectionTimeoutMS=2000)
            client.server_info()  # lanza si no hay servidor
            client.close()
            print("pymongo detectado y servidor MongoDB accesible.")
            modo_real()
            return
        except Exception:
            print("pymongo está instalado, pero no hay servidor MongoDB en "
                  "localhost:27017. Se usa el modo simulado.")
    else:
        print("pymongo no está instalado "
              "(se instalaría con: pip install pymongo). Se usa el "
              "modo simulado: misma semántica, Python puro.")
    modo_simulado()


if __name__ == "__main__":
    main()
