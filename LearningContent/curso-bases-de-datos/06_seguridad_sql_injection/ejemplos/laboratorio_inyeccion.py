#!/usr/bin/env python3
"""laboratorio_inyeccion.py — Demo interactiva de inyección SQL (Módulo 06).

MATERIAL DIDÁCTICO PARA LABORATORIO PROPIO: todo ocurre en una base SQLite
local (laboratorio_usuarios.db) que este script crea con usuarios ficticios.
Nada sale de tu máquina y no hay red involucrada.

Qué demuestra:
  1. Un login VULNERABLE (SQL concatenado) acepta el clásico payload
     ' OR '1'='1' -- sin conocer ninguna clave.
  2. Un login SEGURO (prepared statements + hash) rechaza el mismo payload.
  3. Un modo "a ciegas" (blind): el mismo sistema sin mostrar errores, donde
     la única señal es la diferencia de respuesta, y cómo el atacante la
     explota pregunta a pregunta.

Uso: python3 -I laboratorio_inyeccion.py
"""
import hashlib
import os
import secrets
import sqlite3
import sys

DB = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                  "laboratorio_usuarios.db")

USUARIOS = [("ana", "password123"), ("luis", "qwerty"), ("admin", "admin")]


def hash_clave(clave: str, sal: bytes) -> str:
    return hashlib.scrypt(clave.encode(), salt=sal, n=2**14, r=8, p=1).hex()


def preparar() -> sqlite3.Connection:
    if os.path.exists(DB):
        os.remove(DB)
    conn = sqlite3.connect(DB)
    conn.execute("CREATE TABLE usuarios (id INTEGER PRIMARY KEY, usuario TEXT "
                 "UNIQUE, sal TEXT, hash TEXT)")
    for i, (u, c) in enumerate(USUARIOS, 1):
        sal = secrets.token_hex(16)
        conn.execute("INSERT INTO usuarios VALUES (?, ?, ?, ?)",
                     (i, u, sal, hash_clave(c, bytes.fromhex(sal))))
    conn.commit()
    return conn


def login_vulnerable(conn: sqlite3.Connection, usuario: str, clave: str):
    # Concatenación: el dato viaja dentro del SQL (vulnerabilidad)
    sql = (f"SELECT id, usuario FROM usuarios "
           f"WHERE usuario = '{usuario}' AND clave = '{clave}'")
    try:
        return conn.execute(sql).fetchone()
    except sqlite3.OperationalError as exc:
        print(f"  [error crudo expuesto al atacante: {exc}]")
        return None


def login_seguro(conn: sqlite3.Connection, usuario: str, clave: str):
    # Prepared statement + verificación de hash: el dato es solo un dato
    fila = conn.execute("SELECT id, usuario, sal, hash FROM usuarios "
                        "WHERE usuario = ?", (usuario,)).fetchone()
    if fila is None:
        return None
    _, _, sal, hash_guardado = fila
    if hash_clave(clave, bytes.fromhex(sal)) != hash_guardado:
        return None
    return fila


def demo_vulnerable(conn: sqlite3.Connection) -> None:
    print("\n--- DEMO 1: login vulnerable (SQL concatenado) ---")
    usuario = input("Usuario: ")
    clave = input("Clave: ")
    fila = login_vulnerable(conn, usuario, clave)
    if fila:
        print(f"  BIENVENIDO, {fila[1]}. (¡posible inyección: revisa si "
              "la clave era correcta!)")
    else:
        print("  Usuario o clave incorrectos.")


def demo_seguro(conn: sqlite3.Connection) -> None:
    print("\n--- DEMO 2: login seguro (prepared statements + hash) ---")
    usuario = input("Usuario: ")
    clave = input("Clave: ")
    fila = login_seguro(conn, usuario, clave)
    print("  BIENVENIDO." if fila else "  Usuario o clave incorrectos.")


def demo_blind(conn: sqlite3.Connection) -> None:
    """Blind injection simulada: solo yes/no a partir de la respuesta."""
    print("\n--- DEMO 3: inyección a ciegas (blind) ---")
    print("El atacante no ve datos; solo si el mensaje cambia. Con preguntas")
    print("sí/no reconstruye información. Aquí se simula sobre la tabla local.")
    print("Pregunta 1: ¿la tabla usuarios tiene más de 2 filas?")
    intento = "' OR (SELECT COUNT(*) FROM usuarios) > 2 --"
    fila = login_vulnerable(conn, intento, "x")
    print(f"  Respuesta del sistema: {'Bienvenido (VERDADERO)' if fila else 'incorrectos (FALSO)'}")
    print("Pregunta 2: ¿el usuario 'admin' existe?")
    intento = "' OR (SELECT COUNT(*) FROM usuarios WHERE usuario = 'admin') = 1 --"
    fila = login_vulnerable(conn, intento, "x")
    print(f"  Respuesta del sistema: {'Bienvenido (VERDADERO)' if fila else 'incorrectos (FALSO)'}")
    print("Con un bucle automatizado, así se volcaría tabla completa,")
    print("carácter a carácter, sin ver ni un dato en pantalla.")


def comparar(conn: sqlite3.Connection) -> None:
    print("\n--- DEMO 4: el mismo payload en ambos códigos, lado a lado ---")
    payload = "' OR '1'='1' --"
    v = login_vulnerable(conn, payload, "clave-cualquiera")
    s = login_seguro(conn, payload, "clave-cualquiera")
    print(f"  Vulnerable: {'PASA (vulnerabilidad demostrada)' if v else 'rechaza'}")
    print(f"  Seguro:     {'PASA' if s else 'rechaza (correcto)'}")


def main() -> None:
    conn = preparar()
    print("=" * 62)
    print(" LABORATORIO DE INYECCIÓN SQL — solo SQLite local (didáctico)")
    print(" Sugerencia: en el login vulnerable prueba el usuario:")
    print("     ' OR '1'='1' --")
    print("=" * 62)
    while True:
        print("\n1) Demo login vulnerable   2) Demo login seguro")
        print("3) Demo blind injection    4) Comparar payload en ambos")
        print("0) Salir")
        opcion = input("Opción: ").strip()
        if opcion == "0":
            print("Hasta luego. Base de laboratorio eliminada.")
            conn.close()
            os.remove(DB)
            return
        try:
            if opcion == "1":
                demo_vulnerable(conn)
            elif opcion == "2":
                demo_seguro(conn)
            elif opcion == "3":
                demo_blind(conn)
            elif opcion == "4":
                comparar(conn)
            else:
                print("Opción no válida; elige 0-4.")
        except KeyboardInterrupt:
            print("\nInterrumpido; volviendo al menú.")


if __name__ == "__main__":
    main()
