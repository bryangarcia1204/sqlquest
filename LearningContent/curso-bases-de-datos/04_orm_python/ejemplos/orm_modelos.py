#!/usr/bin/env python3
"""orm_modelos.py — Modelos SQLAlchemy de la tienda + migración de los CSV.

Este módulo define los modelos Cliente, Producto y Venta (igual que los CSV
de practica/datos/), crea la base tienda_orm.db junto a este script y, si la
base está vacía, migra automáticamente los datos de clientes.csv,
productos.csv y ventas.csv.

Al ejecutarlo directamente lanza una demostración: CRUD completo, relaciones
1:N y agregaciones con JOIN.

Requiere SQLAlchemy 2.x:  pip install sqlalchemy

Uso:  python3 -I orm_modelos.py
"""
import csv
import os
import sys

try:
    import sqlalchemy
    from sqlalchemy import (create_engine, select, func, ForeignKey, String,
                            text)
    from sqlalchemy.orm import (
        DeclarativeBase, Mapped, mapped_column, relationship, Session,
    )
except ImportError:
    print("Este script necesita SQLAlchemy 2.x. Instálalo con:")
    print("    pip install sqlalchemy")
    sys.exit(1)

if sqlalchemy.__version__.split(".")[0] != "2":
    print(f"Aviso: tienes SQLAlchemy {sqlalchemy.__version__}; este código "
          "está escrito para la serie 2.x y podría no funcionar en 1.x.")

# ---------------------------------------------------------------------------
# Rutas absolutas derivadas de __file__ (nunca rutas relativas al cwd)
# ---------------------------------------------------------------------------
AQUI = os.path.dirname(os.path.abspath(__file__))            # .../04_orm_python/ejemplos
CURSO = os.path.dirname(os.path.dirname(AQUI))               # .../curso-bases-de-datos
DATOS = os.path.join(CURSO, "practica", "datos")
DB_PATH = os.path.join(AQUI, "tienda_orm.db")
ENGINE = create_engine(f"sqlite:///{DB_PATH}", echo=False)


# ---------------------------------------------------------------------------
# Modelos (tablas clientes, productos y ventas de la tienda)
# ---------------------------------------------------------------------------
class Base(DeclarativeBase):
    """Clase raíz: SQLAlchemy registra aquí todos los modelos."""


class Cliente(Base):
    __tablename__ = "clientes"

    id_cliente: Mapped[int] = mapped_column(primary_key=True)
    nombre: Mapped[str] = mapped_column(String(100))
    email: Mapped[str] = mapped_column(String(150), unique=True)
    ciudad: Mapped[str] = mapped_column(String(80))
    fecha_registro: Mapped[str] = mapped_column(String(10), default="")
    edad: Mapped[int] = mapped_column(default=0)

    ventas: Mapped[list["Venta"]] = relationship(back_populates="cliente")

    def __repr__(self):
        return f"Cliente(id={self.id_cliente}, {self.nombre}, {self.ciudad})"


class Producto(Base):
    __tablename__ = "productos"

    id_producto: Mapped[int] = mapped_column(primary_key=True)
    nombre: Mapped[str] = mapped_column(String(150))
    categoria: Mapped[str] = mapped_column(String(60), default="")
    precio: Mapped[float] = mapped_column(default=0.0)
    stock: Mapped[int] = mapped_column(default=0)

    ventas: Mapped[list["Venta"]] = relationship(back_populates="producto")

    def __repr__(self):
        return f"Producto(id={self.id_producto}, {self.nombre}, {self.precio:.2f} EUR)"


class Venta(Base):
    __tablename__ = "ventas"

    id_venta: Mapped[int] = mapped_column(primary_key=True)
    id_cliente: Mapped[int] = mapped_column(ForeignKey("clientes.id_cliente"))
    id_producto: Mapped[int] = mapped_column(ForeignKey("productos.id_producto"))
    cantidad: Mapped[int]
    fecha: Mapped[str] = mapped_column(String(10), default="")
    total: Mapped[float] = mapped_column(default=0.0)

    cliente: Mapped[Cliente] = relationship(back_populates="ventas")
    producto: Mapped[Producto] = relationship(back_populates="ventas")

    def __repr__(self):
        return f"Venta(id={self.id_venta}, cliente={self.id_cliente}, total={self.total:.2f})"


# ---------------------------------------------------------------------------
# Creación de tablas y migración de los CSV la primera vez
# ---------------------------------------------------------------------------
def preparar_base() -> None:
    """Crea las tablas y, si no hay datos, migra los CSV de practica/datos."""
    Base.metadata.create_all(ENGINE)
    with Session(ENGINE) as session:
        ya_hay_datos = session.scalar(select(func.count(Cliente.id_cliente))) or 0
    if ya_hay_datos:
        return  # la base ya está poblada; no la duplicamos

    def leer_csv(nombre):
        ruta = os.path.join(DATOS, nombre)
        with open(ruta, encoding="utf-8", newline="") as f:
            return list(csv.DictReader(f))

    with Session(ENGINE) as session:
        for fila in leer_csv("clientes.csv"):
            session.add(Cliente(
                id_cliente=int(fila["id_cliente"]),
                nombre=fila["nombre"], email=fila["email"],
                ciudad=fila["ciudad"], fecha_registro=fila["fecha_registro"],
                edad=int(fila["edad"]),
            ))
        for fila in leer_csv("productos.csv"):
            session.add(Producto(
                id_producto=int(fila["id_producto"]),
                nombre=fila["nombre"], categoria=fila["categoria"],
                precio=float(fila["precio"]), stock=int(fila["stock"]),
            ))
        for fila in leer_csv("ventas.csv"):
            session.add(Venta(
                id_venta=int(fila["id_venta"]),
                id_cliente=int(fila["id_cliente"]),
                id_producto=int(fila["id_producto"]),
                cantidad=int(fila["cantidad"]), fecha=fila["fecha"],
                total=float(fila["total"]),
            ))
        session.commit()
    print(f"[migración] Datos copiados de {DATOS} a {DB_PATH}")


# ---------------------------------------------------------------------------
# Demostración: CRUD, relaciones y agregaciones
# ---------------------------------------------------------------------------
def demo_crud() -> None:
    print("\n=== 1) CRUD de clientes ===")
    with Session(ENGINE) as session:
        # CREATE
        nuevo = Cliente(nombre="Prueba Temporal", email="prueba.temporal@demo.test",
                        ciudad="Madrid", edad=30)
        session.add(nuevo)
        session.commit()
        print("CREATE ->", nuevo)

        # READ por clave primaria y con WHERE
        leido = session.get(Cliente, nuevo.id_cliente)
        print("READ por id ->", leido)
        stmt = select(Cliente).where(Cliente.ciudad == "Lima").order_by(Cliente.nombre)
        print("READ ciudad=Lima ->", session.scalars(stmt).all()[:3], "...")

        # UPDATE
        leido.ciudad = "Quito"
        session.commit()
        print("UPDATE ->", session.get(Cliente, leido.id_cliente))

        # DELETE
        session.delete(leido)
        session.commit()
        print("DELETE hecho; el cliente ya no existe:",
              session.get(Cliente, leido.id_cliente) is None)


def demo_relaciones() -> None:
    print("\n=== 2) Relación 1:N (navegación sin JOIN manual) ===")
    with Session(ENGINE) as session:
        cliente = session.get(Cliente, 1)
        print(f"Cliente 1: {cliente.nombre} ({cliente.ciudad})")
        for v in cliente.ventas:
            print(f"   venta {v.id_venta}: {v.cantidad} x {v.producto.nombre} = {v.total:.2f} EUR")

        venta = session.get(Venta, 1)
        print(f"Venta 1 invertida: cliente={venta.cliente.nombre}, "
              f"producto={venta.producto.nombre}")


def demo_agregaciones() -> None:
    print("\n=== 3) JOIN + GROUP BY + agregaciones desde el ORM ===")
    with Session(ENGINE) as session:
        # Total gastado por ciudad (equivalente: JOIN + GROUP BY + SUM en SQL)
        stmt = (
            select(Cliente.ciudad,
                   func.count(Venta.id_venta).label("n_ventas"),
                   func.sum(Venta.total).label("gastado"))
            .join(Venta, Venta.id_cliente == Cliente.id_cliente)
            .group_by(Cliente.ciudad)
            .order_by(func.sum(Venta.total).desc())
        )
        print("Total de ventas por ciudad (top 5):")
        for ciudad, n_ventas, gastado in session.execute(stmt).fetchall()[:5]:
            print(f"   {ciudad:12s} ventas={n_ventas:2d}  gastado={gastado:9.2f} EUR")

        # HAVING: clientes cuyo gasto total supera 400
        stmt2 = (
            select(Cliente.nombre, func.sum(Venta.total).label("gastado"))
            .join(Venta, Venta.id_cliente == Cliente.id_cliente)
            .group_by(Cliente.id_cliente)
            .having(func.sum(Venta.total) > 400)
            .order_by(func.sum(Venta.total).desc())
        )
        print("\nClientes con gasto total > 400 EUR:")
        for nombre, gastado in session.execute(stmt2):
            print(f"   {nombre:15s} {gastado:9.2f} EUR")


def demo_sql_vs_orm() -> None:
    print("\n=== 4) La misma consulta en SQL puro y en ORM ===")
    consulta = ("total gastado por cliente, solo quienes superan 300 EUR")
    print(f"Consulta: {consulta}")
    with ENGINE.connect() as conn:
        # SQL puro con sqlite3 (parametrizado)
        filas_sql = conn.execute(text(
            """SELECT c.nombre, SUM(v.total) AS gastado
               FROM clientes c JOIN ventas v ON v.id_cliente = c.id_cliente
               GROUP BY c.id_cliente HAVING SUM(v.total) > :limite
               ORDER BY gastado DESC"""),
            {"limite": 300},
        ).fetchall()
    with Session(ENGINE) as session:
        stmt = (
            select(Cliente.nombre, func.sum(Venta.total).label("gastado"))
            .join(Venta, Venta.id_cliente == Cliente.id_cliente)
            .group_by(Cliente.id_cliente)
            .having(func.sum(Venta.total) > 300)
            .order_by(func.sum(Venta.total).desc())
        )
        filas_orm = session.execute(stmt).fetchall()
    print(f"SQL puro devolvió {len(filas_sql)} filas; ORM devolvió {len(filas_orm)}. "
          "¿Iguales?", filas_sql == filas_orm)
    for nombre, gastado in filas_sql[:3]:
        print(f"   {nombre:15s} {gastado:9.2f} EUR")


if __name__ == "__main__":
    preparar_base()
    demo_crud()
    demo_relaciones()
    demo_agregaciones()
    demo_sql_vs_orm()
    print("\nDemo terminada. Prueba ahora: python3 -I orm_crud_interactivo.py")
