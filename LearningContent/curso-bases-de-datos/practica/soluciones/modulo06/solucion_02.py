#!/usr/bin/env python3
"""Solución Tarea 2 — Login seguro propio con tests automatizados (Módulo 06).
Uso: python3 -I solucion_02.py"""
import hashlib
import os
import secrets
import sqlite3
import sys

# Reutiliza el validador del módulo
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "..", "..", "06_seguridad_sql_injection",
                                "ejemplos"))
from validar_entrada import validar_patron_busqueda, validar_email  # noqa: E402,F401

DB = os.path.join(os.path.dirname(os.path.abspath(__file__)), "sol02_usuarios.db")


def hash_clave(clave: str, sal: bytes) -> str:
    return hashlib.scrypt(clave.encode(), salt=sal, n=2**14, r=8, p=1).hex()


def crear_base() -> sqlite3.Connection:
    if os.path.exists(DB):
        os.remove(DB)
    conn = sqlite3.connect(DB)
    conn.execute("CREATE TABLE usuarios (id INTEGER PRIMARY KEY, usuario TEXT "
                 "UNIQUE, sal TEXT, hash TEXT)")
    for i, (u, c) in enumerate([("ana", "Clave-Fuerte-2025"), ("luis", "S3gura!")], 1):
        sal = secrets.token_hex(16)
        conn.execute("INSERT INTO usuarios VALUES (?, ?, ?, ?)",
                     (i, u, sal, hash_clave(c, bytes.fromhex(sal))))
    conn.commit()
    return conn


def login(conn: sqlite3.Connection, usuario: str, clave: str) -> str:
    """Devuelve 'ok' o un mensaje genérico de error. Nunca: SQL concatenado,
    texto claro en la base, ni mensajes que revelen si el usuario existe."""
    if validar_patron_busqueda(usuario) is None or not 1 <= len(clave) <= 128:
        return "Usuario o clave incorrectos"  # mismo mensaje: no filtramos info
    fila = conn.execute("SELECT sal, hash FROM usuarios WHERE usuario = ?",
                        (usuario,)).fetchone()
    if fila is None:
        return "Usuario o clave incorrectos"
    sal, hash_guardado = fila
    if hash_clave(clave, bytes.fromhex(sal)) != hash_guardado:
        return "Usuario o clave incorrectos"
    return "ok"


def correr_tests() -> int:
    conn = crear_base()
    casos = [
        ("login correcto",              "ana", "Clave-Fuerte-2025", "ok"),
        ("clave erronea",               "ana", "otra-clave", "Usuario o clave incorrectos"),
        ("usuario inexistente",         "pedro", "loquesea", "Usuario o clave incorrectos"),
        ("payload clasico",             "' OR '1'='1' --", "x", "Usuario o clave incorrectos"),
        ("payload UNION",               "' UNION SELECT 1,2 --", "x", "Usuario o clave incorrectos"),
        ("entrada vacia",               "", "", "Usuario o clave incorrectos"),
        ("payload con ;",               "'; DROP TABLE usuarios --", "x",
         "Usuario o clave incorrectos"),
    ]
    fallos = 0
    for nombre, usuario, clave, esperado in casos:
        resultado = login(conn, usuario, clave)
        estado = "OK  " if resultado == esperado else "FALLO"
        if resultado != esperado:
            fallos += 1
        print(f"{estado} {nombre}: {resultado!r}")
    # Comprobación extra: el payload tampoco destruyó la tabla
    n = conn.execute("SELECT COUNT(*) FROM usuarios").fetchone()[0]
    if n != 2:
        print(f"FALLO la tabla usuarios fue alterada ({n} filas)")
        fallos += 1
    else:
        print("OK   la tabla usuarios sigue intacta")
    conn.close()
    print(f"\nResumen: {'TODOS OK' if fallos == 0 else f'{fallos} fallos'}")
    return 1 if fallos else 0


if __name__ == "__main__":
    raise SystemExit(correr_tests())
