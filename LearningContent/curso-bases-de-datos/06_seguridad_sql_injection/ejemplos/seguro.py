#!/usr/bin/env python3
"""seguro.py — Versión corregida y segura (Módulo 06).

Corrige cada agujero de vulnerable.py:
  1. contraseñas con hash (scrypt, sal aleatoria) en vez de texto claro
  2. validación de entrada (lista de usuarios válidos no hace falta; se
     valida formato y longitud)
  3. consultas SIEMPRE parametrizadas (marcadores ?)
  4. mensajes genéricos; el detalle del error va al "log" (stdout del
     servidor), nunca al usuario
  5. comparación de la clave con hash, no con la cadena almacenada

Uso: python3 -I seguro.py
"""
import hashlib
import os
import secrets
import sqlite3

DB = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                  "usuarios_seguro.db")


def hash_clave(clave: str, sal: bytes) -> str:
    """Hash lento con sal (scrypt). Nunca MD5 ni SHA1."""
    return hashlib.scrypt(clave.encode("utf-8"), salt=sal,
                          n=2**14, r=8, p=1).hex()


def crear_base() -> sqlite3.Connection:
    if os.path.exists(DB):
        os.remove(DB)
    conn = sqlite3.connect(DB)
    # La tabla guarda sal y hash; nunca la clave en claro
    conn.execute("CREATE TABLE usuarios (id INTEGER PRIMARY KEY, "
                 "usuario TEXT UNIQUE, sal TEXT, hash TEXT, "
                 "es_admin INTEGER DEFAULT 0)")
    for i, (u, c) in enumerate([("ana", "password123"), ("luis", "qwerty"),
                                ("admin", "admin")], 1):
        sal = secrets.token_hex(16)
        conn.execute("INSERT INTO usuarios (id, usuario, sal, hash, es_admin) "
                     "VALUES (?, ?, ?, ?, ?)",
                     (i, u, sal, hash_clave(c, bytes.fromhex(sal)),
                      1 if u == "admin" else 0))
    conn.commit()
    return conn


def validar_entrada(usuario: str, clave: str) -> str | None:
    """Defensa 2: rechaza por defecto lo que no cumpla el formato."""
    if not (1 <= len(usuario) <= 50):
        return "Usuario fuera del rango permitido"
    if len(clave) < 1 or len(clave) > 128:
        return "Clave fuera del rango permitido"
    if any(car in usuario for car in ("'", '"', ";", "--", "/*")):
        # Con prepared statements esto sería inofensivo, pero si el dato
        # también va a logs, emails u otros destinos, mejor rechazarlo aquí.
        return "Caracteres no permitidos en el usuario"
    return None


def login_seguro(conn: sqlite3.Connection, usuario: str, clave: str):
    """Autenticación SEGURA: validación + prepared statements + hash."""
    mensaje = validar_entrada(usuario, clave)
    if mensaje:
        return None, mensaje

    # Defensa 1: el dato SIEMPRE va como parámetro (?), nunca dentro del SQL
    fila = conn.execute(
        "SELECT id, usuario, sal, hash, es_admin FROM usuarios "
        "WHERE usuario = ?", (usuario,)
    ).fetchone()

    if fila is None:
        # Defensa 4: mensaje genérico idéntico al de clave errónea
        # (no revela si el usuario existe)
        return None, "Usuario o clave incorrectos"

    _, _, sal, hash_guardado, _ = fila
    # Defensa 5: comparar con hash calculado; la entrada nunca toca el SQL
    if hash_clave(clave, bytes.fromhex(sal)) != hash_guardado:
        return None, "Usuario o clave incorrectos"
    return fila, None


def buscar_usuario_seguro(conn: sqlite3.Connection, patron: str):
    """Búsqueda segura: parámetro + validación del patrón."""
    patron = patron.strip()
    if not (1 <= len(patron) <= 50):
        raise ValueError("Patrón fuera del rango permitido")
    # El comodín se aplica sobre el PARÁMETRO, no concatenando al SQL
    return conn.execute(
        "SELECT usuario FROM usuarios WHERE usuario LIKE ? LIMIT 20",
        (f"%{patron}%",)
    ).fetchall()


if __name__ == "__main__":
    conn = crear_base()
    print("=== Laboratorio: login SEGURO (misma base local) ===")

    print("Prueba 1: login normal 'ana' / 'password123'")
    fila, error = login_seguro(conn, "ana", "password123")
    print("  ->", "ACEPTADO" if fila else f"RECHAZADO: {error}")

    print("Prueba 2: mismo ataque \"' OR '1'='1' --\"")
    fila, error = login_seguro(conn, "' OR '1'='1' --", "loquesea")
    print("  ->", "ACEPTADO" if fila else f"RECHAZADO: {error}")

    print("Prueba 3: búsqueda con patrón \"' OR 1=1 --\"")
    try:
        resultados = buscar_usuario_seguro(conn, "' OR 1=1 --")
        print("  -> resultados:", resultados)
    except ValueError as exc:
        print("  -> RECHAZADO por validación:", exc)
    conn.close()
