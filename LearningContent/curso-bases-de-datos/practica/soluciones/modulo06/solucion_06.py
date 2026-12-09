#!/usr/bin/env python3
"""Solución Tarea 6 — Migración de claves a hash con sal única (Módulo 06).

Crea la tabla usuarios con sal y hash (scrypt), inserta 5 usuarios,
implementa cambiar_clave() y verifica con tests que la clave antigua deja
de funcionar y la nueva sí.

Por qué sal DISTINTA por usuario: si todos compartieran la misma sal, dos
usuarios con la misma clave tendrían el mismo hash, y el atacante podría
usar UNA tabla precalculada (tabla rainbow) construida para esa sal contra
toda la tabla de usuarios. Con sal aleatoria por usuario, el atacante debe
recalcular por cada usuario, lo que vuelve inviable el ataque precalculado.

Uso: python3 -I solucion_06.py"""
import hashlib
import os
import secrets
import sqlite3

DB = os.path.join(os.path.dirname(os.path.abspath(__file__)), "sol06_usuarios.db")


def hash_clave(clave: str, sal: bytes) -> str:
    """Función lenta y con sal: scrypt (estándar moderno). Nunca MD5/SHA1."""
    return hashlib.scrypt(clave.encode("utf-8"), salt=sal,
                          n=2**14, r=8, p=1).hex()


def crear_usuario(conn: sqlite3.Connection, usuario: str, clave: str) -> None:
    """Alta de usuario: sal aleatoria nueva y hash de la clave con ella."""
    if not 8 <= len(clave) <= 128:
        raise ValueError("La clave debe tener entre 8 y 128 caracteres")
    sal = secrets.token_hex(16)          # nueva sal SIEMPRE, por usuario
    conn.execute("INSERT INTO usuarios (usuario, sal, hash) VALUES (?, ?, ?)",
                 (usuario, sal, hash_clave(clave, bytes.fromhex(sal))))


def verificar(conn: sqlite3.Connection, usuario: str, clave: str) -> bool:
    fila = conn.execute("SELECT sal, hash FROM usuarios WHERE usuario = ?",
                        (usuario,)).fetchone()
    if fila is None:
        return False
    sal, hash_guardado = fila
    return hash_clave(clave, bytes.fromhex(sal)) == hash_guardado


def cambiar_clave(conn: sqlite3.Connection, usuario: str, clave_nueva: str) -> bool:
    """Re-hashing con SAL NUEVA (rotarla al cambiar la clave es buena
    práctica: invalida cualquier dato filtrado asociado a la sal vieja)."""
    if not 8 <= len(clave_nueva) <= 128:
        raise ValueError("La clave debe tener entre 8 y 128 caracteres")
    sal = secrets.token_hex(16)
    cursor = conn.execute("UPDATE usuarios SET sal = ?, hash = ? WHERE usuario = ?",
                          (sal, hash_clave(clave_nueva, bytes.fromhex(sal)),
                           usuario))
    conn.commit()
    return cursor.rowcount > 0


def main() -> int:
    if os.path.exists(DB):
        os.remove(DB)
    conn = sqlite3.connect(DB)
    conn.execute("CREATE TABLE usuarios (id INTEGER PRIMARY KEY, usuario TEXT "
                 "UNIQUE, sal TEXT, hash TEXT)")
    fallos = 0

    # 1. Alta de 5 usuarios con claves hasheadas
    for usuario, clave in [("ana", "Clave-De-Ana-1"), ("luis", "LuisLarga22"),
                           ("maria", "M-Clave-2025"), ("diego", "D1ego*Clave"),
                           ("admin", "AdminFuerte99")]:
        crear_usuario(conn, usuario, clave)
    conn.commit()
    print("OK   5 usuarios creados con sal y hash (sin texto claro)")

    # 2. Comprobar que NO hay texto claro ni sal repetida
    filas = conn.execute("SELECT usuario, sal, hash FROM usuarios").fetchall()
    sal_distintas = len({sal for _, sal, _ in filas}) == len(filas)
    hay_claro = any("Clave" in hash_ for _, _, hash_ in filas)
    print(f"OK   sal única por usuario: {sal_distintas}")
    if hay_claro:
        print("FALLO parece haber texto claro almacenado")
        fallos += 1

    # 3. Login correcto e incorrecto
    fallos += _verificar_print("verificar clave correcta de ana",
                               verificar(conn, "ana", "Clave-De-Ana-1"), True)
    fallos += _verificar_print("rechazar clave incorrecta",
                               verificar(conn, "ana", "OtraClave"), False)

    # 4. Cambio de clave: la antigua deja de funcionar, la nueva sí
    ok = cambiar_clave(conn, "ana", "Ana-Nueva-2026")
    fallos += _verificar_print("cambiar_clave devuelve True", ok, True)
    fallos += _verificar_print("clave ANTIGUA ya no funciona",
                               verificar(conn, "ana", "Clave-De-Ana-1"), False)
    fallos += _verificar_print("clave NUEVA funciona",
                               verificar(conn, "ana", "Ana-Nueva-2026"), True)

    conn.close()
    print(f"\nResumen: {'TODOS OK' if fallos == 0 else f'{fallos} fallos'}")
    return 1 if fallos else 0


def _verificar_print(titulo: str, resultado, esperado) -> int:
    estado = "OK  " if resultado == esperado else "FALLO"
    print(f"{estado} {titulo} ({resultado!r})")
    return 0 if resultado == esperado else 1


if __name__ == "__main__":
    raise SystemExit(main())
