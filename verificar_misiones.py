#!/usr/bin/env python3
# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
# © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
"""
Verificador de SQLQuest (no necesita .NET).

Reproduce en Python la misma logica que usa el juego en C#:
  - carga Missions.json (claves snake_case, igual que el deserializador de C#)
  - prepara la base (setup_sql) con SQLite real
  - ejecuta la solucion oficial (modo Empresa) y las plantillas del
    modo Guiado, y evalua los objetivos con las mismas reglas que
    MotorSql.Coincide (numeros por valor, texto sin mayusculas).

Comprueba tambien que SIN hacer nada no se cumple ningun objetivo.
Las misiones PostgreSQL reciben comprobaciones estructurales; requieren un
servidor PostgreSQL real para ejecutar sus scripts y objetivos.

Uso:  python3 verificar_misiones.py
"""
import json
import os
import re
import sqlite3
import sys

RUTA = os.path.join(os.path.dirname(__file__), "SQLQuest", "Data", "Missions.json")

CLAVES_OBLIGATORIAS = {
    "id", "titulo", "setup_sql", "xp_recompensa", "monedas_recompensa",
    "pistas", "solucion", "objetivos", "guiado",
}


# ---------------------------------------------------------------- utilidades
def dividir(sql):
    """Divisor de sentencias (respeta cadenas y comentarios), como en C#."""
    out, buf = [], []
    en_cadena = en_linea = en_bloque = False
    i = 0
    while i < len(sql):
        c = sql[i]
        sig = sql[i + 1] if i + 1 < len(sql) else "\0"
        if en_linea:
            buf.append(c)
            en_linea = c != "\n"
        elif en_bloque:
            buf.append(c)
            if c == "*" and sig == "/":
                buf.append("/")
                i += 1
                en_bloque = False
        elif en_cadena:
            buf.append(c)
            if c == "'":
                if sig == "'":
                    buf.append("'")
                    i += 1
                else:
                    en_cadena = False
        elif c == "-" and sig == "-":
            en_linea = True
            buf.append(c)
        elif c == "/" and sig == "*":
            en_bloque = True
            buf.append(c)
        elif c == "'":
            en_cadena = True
            buf.append(c)
        elif c == ";":
            out.append("".join(buf))
            buf = []
        else:
            buf.append(c)
        i += 1
    out.append("".join(buf))
    return [s for s in out if re.sub(r"--[^\n]*|/\*.*?\*/", " ", s, flags=re.S).strip()]



def dividir_postgres(sql):
    """Divisor sencillo con soporte de bloques dollar-quoted de PL/pgSQL."""
    out, buf = [], []
    single = double = line = block = False
    dollar = None
    i = 0
    while i < len(sql):
        c = sql[i]
        nxt = sql[i + 1] if i + 1 < len(sql) else "\0"
        if line:
            buf.append(c)
            if c == "\n": line = False
        elif block:
            buf.append(c)
            if c == "*" and nxt == "/":
                buf.append("/"); i += 1; block = False
        elif dollar is not None:
            if sql.startswith(dollar, i):
                buf.extend(dollar); i += len(dollar) - 1; dollar = None
            else: buf.append(c)
        elif single:
            buf.append(c)
            if c == "'":
                if nxt == "'": buf.append("'"); i += 1
                else: single = False
        elif double:
            buf.append(c)
            if c == '"':
                if nxt == '"': buf.append('"'); i += 1
                else: double = False
        elif c == "-" and nxt == "-":
            buf.extend([c, nxt]); i += 1; line = True
        elif c == "/" and nxt == "*":
            buf.extend([c, nxt]); i += 1; block = True
        elif c == "'": buf.append(c); single = True
        elif c == '"': buf.append(c); double = True
        elif c == "$":
            end = sql.find("$", i + 1)
            if end >= 0:
                tag = sql[i:end + 1]
                body = tag[1:-1]
                if not body or (body[0].isalpha() or body[0] == "_") and all(x.isalnum() or x == "_" for x in body):
                    buf.extend(tag); i = end; dollar = tag
                else: buf.append(c)
            else: buf.append(c)
        elif c == ";":
            text = "".join(buf).strip()
            if text: out.append(text)
            buf = []
        else: buf.append(c)
        i += 1
    tail = "".join(buf).strip()
    if tail: out.append(tail)
    return out


def cabecera(s):
    s = s.lstrip()
    while True:
        previo = s
        if s.startswith("--"):
            idx = s.find("\n")
            s = s[idx + 1:].lstrip() if idx >= 0 else ""
        elif s.startswith("/*"):
            fin = s.find("*/")
            s = s[fin + 2:].lstrip() if fin >= 0 else ""
        if s == previo or not s:
            break
    return s


def es_consulta(cab):
    return cab.upper().startswith(("SELECT", "PRAGMA", "WITH", "VALUES"))


def texto(v):
    if v is None:
        return "NULL"
    if isinstance(v, float):
        return ("%.6f" % v).rstrip("0").rstrip(".")
    return str(v)


def normalizar(celda):
    celda = celda.strip()
    try:
        n = float(celda)
        return ("%.6f" % n).rstrip("0").rstrip(".")
    except ValueError:
        return celda.lower()


def coincide(obtenida, esperadas, orden_exacto):
    if obtenida is None or len(obtenida) != len(esperadas):
        return False
    if esperadas and len(obtenida[0]) != len(esperadas[0]):
        return False
    obs = [[normalizar(c) for c in f] for f in obtenida]
    exp = [[normalizar(c) for c in f] for f in esperadas]
    if not orden_exacto:
        obs.sort(key=lambda f: "\x01".join(f))
        exp.sort(key=lambda f: "\x01".join(f))
    return obs == exp


class Motor:
    def __init__(self):
        self.con = sqlite3.connect(":memory:", isolation_level=None)
        self.con.execute("PRAGMA foreign_keys = ON")
        self.tx = False

    def uno(self, sentencia):
        cur = self.con.cursor()
        cur.execute(sentencia)
        cab = cabecera(sentencia).strip().upper()
        if cab.startswith("BEGIN"):
            self.tx = True
        elif cab.startswith(("COMMIT", "END")):
            self.tx = False
        elif cab.startswith("ROLLBACK") and " TO " not in cab:
            self.tx = False
        if es_consulta(cabecera(sentencia)):
            return [[texto(v) for v in fila] for fila in cur.fetchall()]
        return None

    def script(self, sql):
        consultas = []
        for s in dividir(sql):
            r = self.uno(s)
            if r is not None:
                consultas.append(r)
        return consultas

    def consultar(self, sql):
        try:
            return self.uno(sql)
        except sqlite3.Error:
            return None


def evaluar(motor, mision, hechos, consultas):
    for i, o in enumerate(mision["objetivos"]):
        if hechos[i]:
            continue
        esp = o["filas_esperadas"]
        orden = o.get("orden_exacto", False)
        if o["tipo"] == "consulta":
            ok = any(coincide(c, esp, orden) for c in consultas)
        else:
            ok = coincide(motor.consultar(o["check_sql"]), esp, orden)
        if ok:
            hechos[i] = True


# ---------------------------------------------------- plantillas del modo guiado
PATRON_HUECO = re.compile(r"\[\[(.+?)\]\]")


def norm_hueco(s):
    s = s.strip().rstrip(";").strip().lower()
    s = re.sub(r"\s+", " ", s)
    s = re.sub(r"\s*([(),=<>+\-*/])\s*", r"\1", s)
    return s


def partes(plantilla):
    """Devuelve lista de (es_hueco, texto_o_alternativas) como el parser de C#."""
    res, pos = [], 0
    for m in PATRON_HUECO.finditer(plantilla):
        if m.start() > pos:
            res.append((False, plantilla[pos:m.start()]))
        res.append((True, m.group(1).split("|")))
        pos = m.end()
    if pos < len(plantilla):
        res.append((False, plantilla[pos:]))
    return res


def sql_canonico(plantilla):
    return "".join(t if not h else t[0] for h, t in partes(plantilla))


def acepta_hueco(alternativas, escrito):
    return any(norm_hueco(a) == norm_hueco(escrito) for a in alternativas)


# ------------------------------------------------------------------ pruebas
def main():
    with open(RUTA, encoding="utf-8") as f:
        misiones = json.load(f)

    fallos = 0

    def check(cond, msg):
        nonlocal fallos
        if not cond:
            fallos += 1
            print("   FALLO:", msg)

    check(len(misiones) == 48, f"se esperaban 48 misiones y hay {len(misiones)}")
    check(sum(1 for m in misiones if m.get("campana") == "banco" and not m.get("aleatoria")) == 22, "la campaña Banco debe tener 22 misiones principales")
    check(sum(1 for m in misiones if m.get("campana") == "banco" and m.get("aleatoria")) == 12, "la campaña Banco debe tener 12 contratos aleatorios")

    postgres_ids = []
    sqlite_ids = []
    for m in misiones:
        print(f"Mision {m['id']}: {m['titulo']}")
        check(CLAVES_OBLIGATORIAS <= set(m), "faltan claves en el JSON")
        if m.get("motor", "sqlite").lower() in ("postgres", "postgresql"):
            postgres_ids.append(m["id"])
            check(m.get("campana") == "banco", "PostgreSQL sólo debe aparecer en la campaña Banco")
            check("DROP SCHEMA IF EXISTS bank_m" + str(m["id"]) in m["setup_sql"], "esquema PostgreSQL aislado ausente")
            check("SET search_path TO bank_m" + str(m["id"]) in m["setup_sql"], "search_path de PostgreSQL no configurado")
            check(bool(m.get("solucion", "").strip()), "misión PostgreSQL sin solución")
            pg_statements = dividir_postgres(m["solucion"])
            check(len(pg_statements) >= 3, f"misión PostgreSQL con muy pocos bloques SQL: {len(pg_statements)}")
            for o in m["objetivos"]:
                check(bool(o.get("check_sql")), "objetivo PostgreSQL sin consulta de comprobación")
                check(o.get("filas_esperadas") != [], "objetivo PostgreSQL sin resultado esperado")
            # Comprobaciones específicas por nivel tras ajustar el orden DBA:
            # 116 es diagnóstico de índices; 117 contiene PL/pgSQL y trigger.
            if m["id"] == 116:
                check(any("CREATE INDEX" in q.upper() for q in pg_statements), "misión 116 sin creación de índice")
                check(any("EXPLAIN (ANALYZE" in q.upper() for q in pg_statements), "misión 116 sin medición EXPLAIN ANALYZE")
            if m["id"] == 117:
                check(any("CREATE OR REPLACE FUNCTION" in q.upper() for q in pg_statements), "misión 117 sin función PL/pgSQL")
                check(any("CREATE TRIGGER" in q.upper() for q in pg_statements), "misión 117 sin trigger")
            continue
        sqlite_ids.append(m["id"])
        check(m["xp_recompensa"] > 0, "xp_recompensa vacio (JSON mal mapeado)")
        for o in m["objetivos"]:
            check(o["filas_esperadas"] != [] or o["tipo"] == "consulta", "objetivo sin filas esperadas")
            if o["tipo"] == "verificacion":
                check(bool(o.get("check_sql")), "verificacion sin check_sql")

        # 1) sin hacer nada no se cumple ningun objetivo
        mo = Motor()
        mo.script(m["setup_sql"])
        hechos = [False] * len(m["objetivos"])
        evaluar(mo, m, hechos, [])
        check(not any(hechos), f"objetivos ya cumplidos sin hacer nada: {hechos}")

        # 2) modo Empresa: la solucion oficial cumple todo y no deja transaccion abierta
        mo = Motor()
        mo.script(m["setup_sql"])
        hechos = [False] * len(m["objetivos"])
        evaluar(mo, m, hechos, mo.script(m["solucion"]))
        check(all(hechos), f"EMPRESA: objetivos sin cumplir {hechos}")
        check(not mo.tx, "EMPRESA: transaccion abierta al final")

        # 3) La campaña Banco usa un IDE de bloques SQL, no las plantillas
        # del modo Guiado clásico. Su camino jugable se verifica con la secuencia
        # SQL oficial (el mismo SQL que el tablero debe poder construir).
        if m.get("campana") == "banco":
            print("   objetivos:", sum(hechos), "/", len(hechos),
                  "| modo Banco: secuencia SQL verificada; paleta limitada por misión")
            continue

        # 3) modo Guiado clásico: paso a paso con las respuestas canónicas
        mo = Motor()
        mo.script(m["setup_sql"])
        hechos = [False] * len(m["objetivos"])
        for n, paso in enumerate(m["guiado"], 1):
            pl = paso["plantilla"]
            # cada hueco debe aceptar todas sus alternativas y rechazar basura
            for h, t in partes(pl):
                if h:
                    check(all(acepta_hueco(t, a) for a in t), f"paso {n}: alternativa no aceptada")
                    check(not acepta_hueco(t, "zzz_basura"), f"paso {n}: acepta basura")
            try:
                consultas = mo.script(sql_canonico(pl))
            except sqlite3.Error as e:
                check(False, f"GUIADO paso {n} falla: {e}")
                continue
            evaluar(mo, m, hechos, consultas)
        check(all(hechos), f"GUIADO: objetivos sin cumplir {hechos}")
        check(not mo.tx, "GUIADO: transaccion abierta al final")

        if mo.tx or not all(hechos):
            pass
        print("   objetivos:", sum(hechos), "/", len(hechos),
              "| pasos guiados:", len(m["guiado"]))

    # normalizacion de huecos (casos tipicos del jugador)
    check(norm_hueco("  salario*1.1 ") == norm_hueco("salario * 1.1"), "normalizacion operadores")
    check(norm_hueco("order   by") == norm_hueco("ORDER BY"), "normalizacion espacios/mayusculas")
    check(norm_hueco("limit3") != norm_hueco("LIMIT 3"), "no debe unir palabras")

    print()
    if fallos:
        print(f"RESULTADO: {fallos} fallo(s)")
        sys.exit(1)
    print(f"RESULTADO: {len(sqlite_ids)} misiones SQLite ejecutadas y verificadas; {len(postgres_ids)} misiones PostgreSQL revisadas estructuralmente.")
    print("NOTA: las misiones PostgreSQL deben probarse contra un servidor PostgreSQL real configurado con SQLQUEST_POSTGRES.")


if __name__ == "__main__":
    main()
