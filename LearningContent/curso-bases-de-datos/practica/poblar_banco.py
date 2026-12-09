#!/usr/bin/env python3
"""Pobla el esquema del banco con datos de prueba.
Uso: python poblar_banco.py [--sqlite banco.db | --pg dsn]
Por defecto crea banco.db en SQLite (no requiere instalar nada)."""
import argparse, random, sqlite3, sys

random.seed(7)
CIUDADES = ["Madrid","Bogota","Lima","CDMX","Buenos Aires"]
NOMBRES = ["Ana Torres","Luis Gomez","Maria Rojas","Carlos Diaz","Sofia Vega","Jorge Ramos",
           "Lucia Pared","Diego Soto","Elena Mora","Pablo Cruz","Valeria Nunez","Andres Silva"]

def main(dsn=None, sqlite_path=None):
    conn = sqlite3.connect(sqlite_path or "banco.db")
    cur = conn.cursor()
    # adaptaciones SQLite del esquema SERIAL
    import os
    sql_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "datos", "esquema_banco.sql")
    cur.executescript(open(sql_path, encoding="utf-8").read()
                      .replace("BIGSERIAL", "INTEGER").replace("SERIAL", "INTEGER")
                      .replace(" CASCADE;", ";")
                      .replace("DEFAULT CURRENT_TIMESTAMP","DEFAULT CURRENT_TIMESTAMP")
                      .replace("CREATE INDEX","CREATE INDEX IF NOT EXISTS"))
    for s in range(1, 4):
        cur.execute("INSERT INTO sucursales(nombre,ciudad,gerente,fecha_apertura) VALUES(?,?,?,?)",
                    (f"Sucursal Central {s}", random.choice(CIUDADES), random.choice(NOMBRES), f"20{random.randint(10,22)}-01-15"))
    for c in range(1, 13):
        cur.execute("INSERT INTO clientes_banco(nombre,dni,email,telefono,score_crediticio,fecha_alta) VALUES(?,?,?,?,?,?)",
                    (NOMBRES[c-1], f"DNI{c:08d}", f"cliente{c}@bancomax.test", f"+34 600 10{c:04d}",
                     random.randint(300, 850), f"202{random.randint(0,4)}-0{random.randint(1,9)}-10"))
        for _ in range(random.randint(1, 3)):
            cur.execute("INSERT INTO cuentas(id_cliente,id_sucursal,tipo,moneda,saldo,estado) VALUES(?,?,?,?,?,?)",
                        (c, random.randint(1,3), random.choice(["ahorro","corriente","plazo"]),
                         "EUR", round(random.uniform(50, 50000), 2), random.choice(["activa","activa","activa","bloqueada"])))
    cuentas = [r[0] for r in cur.execute("SELECT id_cuenta FROM cuentas WHERE estado='activa'").fetchall()]
    for _ in range(300):
        origen = random.choice(cuentas)
        tipo = random.choice(["deposito","retiro","transferencia","comision"])
        monto = round(random.uniform(10, 4000), 2)
        dest = random.choice(cuentas) if tipo == "transferencia" else None
        cur.execute("INSERT INTO transacciones(id_cuenta,tipo,monto,cuenta_destino,descripcion) VALUES(?,?,?,?,?)",
                    (origen, tipo, monto, dest, f"{tipo} automatico de prueba"))
    for p in range(1, 9):
        monto = round(random.uniform(1000, 60000), 2)
        cur.execute("INSERT INTO prestamos(id_cliente,monto,tasa_interes,plazos,pagado,estado) VALUES(?,?,?,?,?,?)",
                    (random.randint(1,12), monto, round(random.uniform(4, 18), 2), random.choice([12,24,36,48]),
                     round(monto * random.uniform(0, 0.8), 2), random.choice(["vigente","pagado","moroso"])))
    conn.commit()
    print(f"Listo: 3 sucursales, 12 clientes, cuentas, 300 transacciones y 8 prestamos.")

if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--sqlite", default=None, help="ruta del archivo SQLite")
    a = ap.parse_args()
    main(sqlite_path=a.sqlite)
