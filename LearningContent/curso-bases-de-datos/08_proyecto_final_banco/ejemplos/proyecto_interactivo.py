#!/usr/bin/env python3
"""proyecto_interactivo.py — Proyecto final BANCOMAX: los 12 retos resueltos.

Menú interactivo que ejecuta el flujo completo sobre banco.db (la crea si
falta, a partir de practica/poblar_banco.py, y repara el id de transacciones).
Los retos 7, 9 y 10 usan las funciones de la solución en
practica/soluciones/modulo08/retos_python.py, que este script importa.

Uso: python3 -I proyecto_interactivo.py
"""
import os
import sqlite3
import sys

AQUI = os.path.dirname(os.path.abspath(__file__))
CURSO = os.path.dirname(os.path.dirname(AQUI))   # curso-bases-de-datos

# Importamos la solución probada y apuntamos su base a esta carpeta
sys.path.insert(0, os.path.join(CURSO, "practica", "soluciones", "modulo08"))
try:
    import retos_python as rp
except ImportError:
    print("No se encontró retos_python.py en practica/soluciones/modulo08/.")
    sys.exit(1)
rp.BANCO_DB = os.path.join(AQUI, "banco.db")

# Consultas SQL de los retos analíticos (solución de retos_sql.sql)
SQL_RETOS = {
    "1": ("Saldos por sucursal (cuentas activas)", """
        SELECT s.nombre AS sucursal, s.ciudad, COUNT(c.id_cuenta) AS n_cuentas,
               ROUND(SUM(c.saldo), 2) AS saldo_total
        FROM sucursales s
        JOIN cuentas c ON c.id_sucursal = s.id_sucursal
        WHERE c.estado = 'activa'
        GROUP BY s.id_sucursal
        ORDER BY saldo_total DESC"""),
    "2": ("Clientes morosos y deuda pendiente", """
        SELECT cli.nombre, cli.dni, p.monto, p.tasa_interes,
               ROUND(p.monto - p.pagado, 2) AS pendiente
        FROM prestamos p
        JOIN clientes_banco cli ON cli.id_cliente = p.id_cliente
        WHERE p.estado = 'moroso'
        ORDER BY pendiente DESC"""),
    "3": ("Transacciones por mes", """
        SELECT strftime('%Y-%m', fecha) AS mes, COUNT(*) AS n_transacciones,
               ROUND(SUM(monto), 2) AS monto_total
        FROM transacciones
        GROUP BY strftime('%Y-%m', fecha)
        ORDER BY mes"""),
    "4": ("Top 5 clientes por saldo total", """
        SELECT cli.nombre, COUNT(c.id_cuenta) AS n_cuentas,
               ROUND(SUM(c.saldo), 2) AS saldo_total
        FROM clientes_banco cli
        JOIN cuentas c ON c.id_cliente = cli.id_cliente
        GROUP BY cli.id_cliente
        ORDER BY saldo_total DESC
        LIMIT 5"""),
    "5": ("Depósitos y retiros por sucursal", """
        SELECT s.nombre AS sucursal,
               SUM(CASE WHEN t.tipo='deposito' THEN 1 ELSE 0 END) AS n_dep,
               ROUND(SUM(CASE WHEN t.tipo='deposito' THEN t.monto ELSE 0 END), 2) AS tot_dep,
               SUM(CASE WHEN t.tipo='retiro' THEN 1 ELSE 0 END) AS n_ret,
               ROUND(SUM(CASE WHEN t.tipo='retiro' THEN t.monto ELSE 0 END), 2) AS tot_ret
        FROM sucursales s
        JOIN cuentas c ON c.id_sucursal = s.id_sucursal
        JOIN transacciones t ON t.id_cuenta = c.id_cuenta
        WHERE t.tipo IN ('deposito','retiro')
        GROUP BY s.id_sucursal
        ORDER BY tot_dep DESC"""),
    "6": ("Cuentas bloqueadas con saldo", """
        SELECT c.id_cuenta, cli.nombre, c.saldo, s.nombre AS sucursal
        FROM cuentas c
        JOIN clientes_banco cli ON cli.id_cliente = c.id_cliente
        JOIN sucursales s ON s.id_sucursal = c.id_sucursal
        WHERE c.estado = 'bloqueada' AND c.saldo > 0
        ORDER BY c.saldo DESC"""),
    "11": ("Informe de morosidad con CASE WHEN", """
        SELECT cli.nombre, cli.score_crediticio,
               ROUND(p.monto - p.pagado, 2) AS pendiente,
               CASE WHEN cli.score_crediticio < 500 THEN 'ALTO' ELSE 'MEDIO' END AS riesgo
        FROM prestamos p
        JOIN clientes_banco cli ON cli.id_cliente = p.id_cliente
        WHERE p.estado = 'moroso'
        ORDER BY riesgo DESC, pendiente DESC"""),
}


def mostrar_tabla(filas, cabecera=None):
    if cabecera:
        print("   ", " | ".join(str(c).ljust(16) for c in cabecera))
        print("    " + "-" * (18 * len(cabecera)))
    for fila in filas:
        print("   ", " | ".join(str(v).ljust(16) for v in fila))


def reto_sql(numero: str, conn: sqlite3.Connection) -> None:
    titulo, sql = SQL_RETOS[numero]
    print(f"\n=== RETO {numero}: {titulo} ===")
    mostrar_tabla(conn.execute(sql).fetchall())


def reto_7_interactivo(conn: sqlite3.Connection) -> None:
    print("\n=== RETO 7: transferencia segura con transacción ===")
    id_origen = pedir_entero("Id de la cuenta de origen: ")
    id_destino = pedir_entero("Id de la cuenta de destino: ")
    monto = pedir_monto("Monto a transferir: ")
    antes = conn.execute(
        "SELECT id_cuenta, ROUND(saldo, 2) FROM cuentas WHERE id_cuenta IN (?, ?)",
        (id_origen, id_destino)).fetchall()
    print("   Saldos antes:", dict(antes))
    resultado = rp.transferir(conn, id_origen, id_destino, monto)
    despues = conn.execute(
        "SELECT id_cuenta, ROUND(saldo, 2) FROM cuentas WHERE id_cuenta IN (?, ?)",
        (id_origen, id_destino)).fetchall()
    print(f"   Resultado: {resultado}")
    print("   Saldos después:", dict(despues))


def reto_8(conn: sqlite3.Connection) -> None:
    print("\n=== RETO 8: índice y EXPLAIN QUERY PLAN ===")
    sql = "SELECT * FROM transacciones WHERE tipo = 'transferencia'"
    print("   ANTES del índice:")
    for fila in conn.execute(f"EXPLAIN QUERY PLAN {sql}"):
        print("   ", fila[3])
    conn.execute("CREATE INDEX IF NOT EXISTS idx_trans_tipo ON transacciones(tipo)")
    print("   CREATE INDEX idx_trans_tipo ON transacciones(tipo)  [creado si faltaba]")
    print("   DESPUÉS del índice:")
    for fila in conn.execute(f"EXPLAIN QUERY PLAN {sql}"):
        print("   ", fila[3])
    n = conn.execute(sql.replace("*", "COUNT(*)")).fetchone()[0]
    print(f"   Filas que la consulta filtra: {n} de "
          f"{conn.execute('SELECT COUNT(*) FROM transacciones').fetchone()[0]}")


def reto_12_info() -> None:
    print("\n=== RETO 12: mini-API PHP segura ===")
    ruta = os.path.join(AQUI, "api_banco.php")
    print("   El endpoint seguro está en: " + ruta)
    print("   Este entorno no tiene PHP instalado; para ejecutarlo donde lo haya:")
    print("     php -S localhost:8000 api_banco.php")
    print("     curl 'http://localhost:8000/api_banco.php?id_cliente=5'")
    print("     curl 'http://localhost:8000/api_banco.php?id_cliente=abc'   -> 400")
    print("     curl 'http://localhost:8000/api_banco.php?id_cliente=999'   -> 404")


def pedir_entero(mensaje: str) -> int:
    while True:
        texto = input(mensaje).strip()
        try:
            valor = int(texto)
        except ValueError:
            print("   Escribe un número entero.")
            continue
        if valor < 1:
            print("   Debe ser positivo.")
            continue
        return valor


def pedir_monto(mensaje: str) -> float:
    while True:
        texto = input(mensaje).strip().replace(",", ".")
        try:
            valor = float(texto)
        except ValueError:
            print("   Escribe un número (por ejemplo 250 o 250.50).")
            continue
        return round(valor, 2)


def main() -> None:
    print("=== Proyecto final BANCOMAX: retos resueltos paso a paso ===")
    print("Base de datos:", rp.BANCO_DB)
    rp.preparar_banco()
    conn = sqlite3.connect(rp.BANCO_DB)
    conn.execute("PRAGMA foreign_keys = ON")

    while True:
        print("\nRETOS: 1) Saldos por sucursal   2) Morosos        3) Por mes")
        print("       4) Top saldos           5) Dep/Ret suc.   6) Bloqueadas")
        print("       7) Transferencia        8) Índice+EXPLAIN 9) ORM modelos")
        print("       10) ORM transferencia   11) Informe riesgo 12) API PHP")
        print("       0) Salir")
        opcion = input("Reto a ejecutar: ").strip()
        try:
            if opcion == "0":
                print("Hasta luego.")
                return
            elif opcion in SQL_RETOS:
                reto_sql(opcion, conn)
            elif opcion == "7":
                reto_7_interactivo(conn)
            elif opcion == "8":
                reto_8(conn)
            elif opcion == "9":
                rp.reto_9()
            elif opcion == "10":
                rp.reto_10()
            elif opcion == "12":
                reto_12_info()
            else:
                print("Opción no válida; elige un número del menú.")
        except KeyboardInterrupt:
            print("\nInterrumpido; volviendo al menú.")
        except sqlite3.Error as exc:
            print(f"Error de base de datos: {exc}")


if __name__ == "__main__":
    main()
