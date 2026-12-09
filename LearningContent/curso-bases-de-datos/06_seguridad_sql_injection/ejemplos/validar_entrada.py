#!/usr/bin/env python3
"""validar_entrada.py — Funciones de validación con tests (Módulo 06).

Funciones de validación para usar en el borde del sistema:
  - validar_email(texto): formato sencillo de correo
  - validar_entero(texto, minimo, maximo): cast seguro a int
  - validar_patron_busqueda(texto): longitud y caracteres permitidos
  - columna_segura(nombre, lista_valida): LISTA BLANCA de columnas para
    ORDER BY o para elegir identificadores dinámicos

Al final hay una batería de tests sencilla que se ejecuta con el propio
script: python3 -I validar_entrada.py  (imprime OK por cada test o el
detalle del fallo y devuelve código 1).
"""
import re

# ---------------------------------------------------------------------------
# Validaciones
# ---------------------------------------------------------------------------
RE_EMAIL = re.compile(r"^[^@\s]+@[^@\s]+\.[A-Za-z]{2,}$")

def validar_email(texto: str) -> str | None:
    """Devuelve el email si es válido; None en caso contrario."""
    texto = texto.strip()
    if not 3 <= len(texto) <= 150:
        return None
    if RE_EMAIL.match(texto) is None:
        return None
    return texto


def validar_entero(texto: str, minimo: int | None = None,
                   maximo: int | None = None) -> int | None:
    """Convierte a entero con límites; None si no es un entero válido."""
    try:
        valor = int(str(texto).strip())
    except (TypeError, ValueError):
        return None
    if minimo is not None and valor < minimo:
        return None
    if maximo is not None and valor > maximo:
        return None
    return valor


def validar_patron_busqueda(texto: str) -> str | None:
    """Patrón para LIKE: longitud razonable y sin caracteres peligrosos.
    Los comodines % y _ se PERMITEN de forma controlada: con prepared
    statements son inofensivos para el SQL."""
    texto = texto.strip()
    if not 1 <= len(texto) <= 50:
        return None
    prohibidos = ("'", '"', ";", "--", "/*", "\\", chr(0))
    for car in prohibidos:
        if car in texto:
            return None
    return texto


def columna_segura(nombre: str, lista_valida: set[str] | list[str]) -> str:
    """LISTA BLANCA para identificadores (ORDER BY, nombre de columna).

    El nombre debe existir en NUESTRA lista, no en la entrada del usuario.
    Lanza ValueError si no es válida: el llamador decide el mensaje.
    """
    if nombre not in lista_valida:
        raise ValueError(f"Columna no permitida: {nombre!r}")
    return nombre


def direccion_segura(texto: str) -> str:
    """Solo 'ASC' o 'DESC': otra lista blanca típica para ORDER BY."""
    elegido = texto.strip().upper()
    if elegido not in ("ASC", "DESC"):
        raise ValueError(f"Dirección no permitida: {texto!r}")
    return elegido


# ---------------------------------------------------------------------------
# Tests (se ejecutan al lanzar el script)
# ---------------------------------------------------------------------------
def correr_tests() -> int:
    casos = [
        # (nombre del test, función, argumentos, resultado esperado)
        ("email valido",       validar_email, ("ana.torres1@inbox.org",), "ana.torres1@inbox.org"),
        ("email sin arroba",   validar_email, ("ana.torres1inbox.org",), None),
        ("email con espacios", validar_email, ("a n a @x.org",), None),
        ("email vacio",        validar_email, ("",), None),
        ("email largo",        validar_email, ("a" * 200 + "@x.org",), None),
        ("entero valido",      validar_entero, ("42", 1, 100), 42),
        ("entero no numerico", validar_entero, ("hola",), None),
        ("entero decimal",     validar_entero, ("3.5",), None),
        ("entero bajo el min", validar_entero, ("-1", 0, 10), None),
        ("entero sobre el max", validar_entero, ("11", 0, 10), None),
        ("patron ok",          validar_patron_busqueda, ("Lima",), "Lima"),
        ("patron con comillas", validar_patron_busqueda, ("' OR 1=1 --",), None),
        ("patron vacio",       validar_patron_busqueda, ("  ",), None),
        ("patron con ;",       validar_patron_busqueda, ("abc;drop",), None),
    ]
    fallos = 0
    for nombre, funcion, argumentos, esperado in casos:
        resultado = funcion(*argumentos)
        if resultado == esperado:
            print(f"OK   {nombre}")
        else:
            print(f"FALLO {nombre}: esperado {esperado!r}, obtenido {resultado!r}")
            fallos += 1

    # Lista blanca de columnas: el caso estrella del ORDER BY dinámico
    columnas_validas = {"nombre", "precio", "stock"}
    try:
        columna_segura("precio", columnas_validas)
        print("OK   columna blanca: 'precio' aceptada")
    except ValueError:
        print("FALLO columna blanca: 'precio' debería aceptarse")
        fallos += 1
    try:
        columna_segura("nombre; DROP TABLE x", columnas_validas)
        print("FALLO columna blanca: payload aceptado")
        fallos += 1
    except ValueError as exc:
        print(f"OK   columna blanca rechaza payload ({exc})")

    for valor, esperado in [("asc", "ASC"), ("DESC", "DESC"), ("descr", None)]:
        try:
            resultado = direccion_segura(valor)
        except ValueError:
            resultado = None
        if resultado == esperado:
            print(f"OK   direccion {valor!r} -> {resultado!r}")
        else:
            print(f"FALLO direccion {valor!r}: esperado {esperado!r}, "
                  f"obtenido {resultado!r}")
            fallos += 1

    print(f"\nResumen: {len(casos) + 7 - fallos} pruebas OK, {fallos} fallos")
    return 1 if fallos else 0


if __name__ == "__main__":
    raise SystemExit(correr_tests())
