#!/usr/bin/env python3
"""vulnerable.py — Versión INSEGURA didáctica (Módulo 06).

ATENCION: este código es deliberadamente vulnerable. Es material didáctico
para el laboratorio del módulo 06 y solo trabaja sobre una base SQLite local
(usuarios_vulnerable.db) que este script crea con datos de ejemplo.
NUNCA uses este patrón en un proyecto real: la versión corregida es
seguro.py, y cada agujero está marcado con el comentario "AGUJERO".

Uso: python3 -I vulnerable.py
"""
import os
import sqlite3

DB = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                  "usuarios_vulnerable.db")

USUARIOS = [
    ("ana",      "password123"),   # AGUJERO 1: contraseñas en texto claro
    ("luis",     "qwerty"),        # y además débiles (diccionario)
    ("admin",    "admin"),         # AGUJERO 2: cuenta privilegiada con clave trivial
]


def crear_base() -> sqlite3.Connection:
    if os.path.exists(DB):
        os.remove(DB)  # base de laboratorio: se recrea en cada ejecución
    conn = sqlite3.connect(DB)
    conn.execute("CREATE TABLE usuarios (id INTEGER PRIMARY KEY, "
                 "usuario TEXT UNIQUE, clave TEXT, es_admin INTEGER DEFAULT 0)")
    for i, (u, c) in enumerate(USUARIOS, 1):
        es_admin = 1 if u == "admin" else 0
        conn.execute("INSERT INTO usuarios (id, usuario, clave, es_admin) "
                     "VALUES (?, ?, ?, ?)", (i, u, c, es_admin))
    conn.commit()
    return conn


def login_vulnerable(conn: sqlite3.Connection, usuario: str, clave: str):
    """Autenticación VULNERABLE por concatenación de cadenas."""
    # AGUJERO 3 (el principal): los datos viajan DENTRO del SQL. Una comilla
    # del usuario cierra el literal y lo que sigue se interpreta como código:
    #   usuario = "' OR '1'='1' --"  ->  WHERE usuario = '' OR '1'='1' --'
    # La base devolverá filas sin clave correcta -> login aceptado.
    sql = f"SELECT id, usuario, es_admin FROM usuarios " \
          f"WHERE usuario = '{usuario}' AND clave = '{clave}'"

    # AGUJERO 4: aquí el sql malformado podría escapar el literal y filtrar
    # el mensaje de error crudo del motor al usuario (reconocimiento para
    # el atacante). En este laboratorio lo mostramos a propósito.
    filas = conn.execute(sql).fetchall()

    # AGUJERO 5: si devuelve cualquier fila, se da por autenticado. Con el
    # payload ' OR '1'='1 la primera fila suele ser la del admin.
    if filas:
        return filas[0]
    return None


def buscar_usuario_vulnerable(conn: sqlite3.Connection, patron: str):
    """Búsqueda VULNERABLE: misma concatenación, misma inyección."""
    # AGUJERO 6: patrón sin escapar; el usuario controla también los
    # comodines %, y puede inyectar ' UNION SELECT ... -- para leer
    # otras tablas si el driver permitiera multi-sentencia.
    sql = f"SELECT usuario, clave FROM usuarios WHERE usuario LIKE '%{patron}%'"
    return conn.execute(sql).fetchall()


if __name__ == "__main__":
    conn = crear_base()
    print("=== Laboratorio: login VULNERABLE (solo base SQLite local) ===")
    print("Prueba 1: login normal 'ana' / 'password123'")
    fila = login_vulnerable(conn, "ana", "password123")
    print("  ->", "ACEPTADO" if fila else "RECHAZADO", fila)

    print("Prueba 2: ataque con usuario = \"' OR '1'='1' --\" y clave al azar")
    fila = login_vulnerable(conn, "' OR '1'='1' --", "no-sé-la-clave")
    print("  ->", "ACEPTADO (¡VULNERABILIDAD!)" if fila else "RECHAZADO", fila)

    print("Prueba 3: búsqueda con patrón \"%' OR '1'='1\" (inyección en LIKE)")
    for usuario, clave in buscar_usuario_vulnerable(conn, "%' OR '1'='1"):
        print(f"  fila filtrada: {usuario} / {clave}  <-- volcado de datos")
    conn.close()
