#!/usr/bin/env python3
"""orm_avanzado.py — Relación N:M autores-libros con tabla intermedia.

Demuestra:
  1. Una relación muchos-a-muchos modelada con un modelo explícito
     AutorLibro (tabla intermedia con columna extra: rol).
  2. Navegación bidireccional: libro.autores y autor.libros.
  3. Consultas con JOIN a la tabla intermedia y agregaciones.

Se crea una base propia autores_libros.db junto a este script, con datos de
ejemplo cargados en cada ejecución (la borra y repuebla para ser repetible).

Requiere SQLAlchemy 2.x:  pip install sqlalchemy
Uso:  python3 -I orm_avanzado.py
"""
import os
import sys

try:
    from sqlalchemy import (create_engine, ForeignKey, String, select, func,
                            UniqueConstraint)
    from sqlalchemy.orm import (DeclarativeBase, Mapped, mapped_column,
                                relationship, Session)
except ImportError:
    print("Este script necesita SQLAlchemy 2.x. Instálalo con:")
    print("    pip install sqlalchemy")
    sys.exit(1)

DB_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                       "autores_libros.db")
ENGINE = create_engine(f"sqlite:///{DB_PATH}", echo=False)


class Base(DeclarativeBase):
    pass


class Autor(Base):
    __tablename__ = "autores"

    id_autor: Mapped[int] = mapped_column(primary_key=True)
    nombre: Mapped[str] = mapped_column(String(100), unique=True)
    pais: Mapped[str] = mapped_column(String(60), default="")

    libros: Mapped[list["Libro"]] = relationship(
        secondary="autores_libros", back_populates="autores", viewonly=True)

    def __repr__(self):
        return f"Autor({self.nombre}, {self.pais})"


class Libro(Base):
    __tablename__ = "libros"

    id_libro: Mapped[int] = mapped_column(primary_key=True)
    titulo: Mapped[str] = mapped_column(String(150))
    anio: Mapped[int] = mapped_column(default=0)

    autores: Mapped[list["Autor"]] = relationship(
        secondary="autores_libros", back_populates="libros", viewonly=True)

    def __repr__(self):
        return f"Libro({self.titulo}, {self.anio})"


class AutorLibro(Base):
    """Tabla intermedia N:M. Una clave primaria compuesta evita duplicar
    la misma pareja (autor, libro); el atributo extra 'rol' es la razón
    por la que usamos un modelo explícito en vez de una simple Table."""
    __tablename__ = "autores_libros"
    __table_args__ = (UniqueConstraint("id_autor", "id_libro"),)

    id_autor: Mapped[int] = mapped_column(
        ForeignKey("autores.id_autor"), primary_key=True)
    id_libro: Mapped[int] = mapped_column(
        ForeignKey("libros.id_libro"), primary_key=True)
    rol: Mapped[str] = mapped_column(String(30), default="autor")


def poblar_demo(session: Session) -> None:
    """Borra la base y la repuebla con datos fijos y repetibles."""
    Base.metadata.drop_all(ENGINE)
    Base.metadata.create_all(ENGINE)

    autores = [
        Autor(id_autor=1, nombre="Gabriel Garcia Marquez", pais="Colombia"),
        Autor(id_autor=2, nombre="Isabel Allende", pais="Chile"),
        Autor(id_autor=3, nombre="Jorge Luis Borges", pais="Argentina"),
        Autor(id_autor=4, nombre="Mario Vargas Llosa", pais="Peru"),
    ]
    libros = [
        Libro(id_libro=1, titulo="Cien anos de soledad", anio=1967),
        Libro(id_libro=2, titulo="La casa de los espiritus", anio=1982),
        Libro(id_libro=3, titulo="Ficciones", anio=1944),
        Libro(id_libro=4, titulo="El aleph", anio=1949),
        Libro(id_libro=5, titulo="La ciudad y los perros", anio=1963),
    ]
    session.add_all(autores + libros)

    # Relaciones N:M: "Cien anos de soledad" escrito por 2 autores, y
    # Borges participa en 2 libros; todo pasa por la tabla intermedia.
    enlaces = [
        AutorLibro(id_autor=1, id_libro=1, rol="autor"),
        AutorLibro(id_autor=4, id_libro=1, rol="prologo"),
        AutorLibro(id_autor=2, id_libro=2, rol="autor"),
        AutorLibro(id_autor=3, id_libro=3, rol="autor"),
        AutorLibro(id_autor=3, id_libro=4, rol="autor"),
        AutorLibro(id_autor=4, id_libro=5, rol="autor"),
    ]
    session.add_all(enlaces)
    session.commit()


def demo_navegacion(session: Session) -> None:
    print("\n=== 1) Navegación N:M en ambas direcciones ===")
    borges = session.scalar(select(Autor).where(Autor.nombre == "Jorge Luis Borges"))
    print(f"Libros de {borges.nombre}:")
    for libro in borges.libros:
        print(f"   - {libro.titulo} ({libro.anio})")

    cien = session.scalar(select(Libro).where(Libro.titulo == "Cien anos de soledad"))
    print(f"Autores/participantes de '{cien.titulo}':")
    for autor in cien.autores:
        print(f"   - {autor.nombre} ({autor.pais})")


def demo_rol_por_libro(session: Session) -> None:
    print("\n=== 2) Datos extra de la tabla intermedia (rol) ===")
    stmt = (
        select(Libro.titulo, Autor.nombre, AutorLibro.rol)
        .join(AutorLibro, AutorLibro.id_libro == Libro.id_libro)
        .join(Autor, Autor.id_autor == AutorLibro.id_autor)
        .order_by(Libro.titulo, Autor.nombre)
    )
    for titulo, autor, rol in session.execute(stmt):
        print(f"   {titulo:28s} | {autor:24s} | {rol}")


def demo_agregaciones(session: Session) -> None:
    print("\n=== 3) Agregaciones a través de la tabla intermedia ===")
    # Autores con más de un libro: JOIN doble + GROUP BY + HAVING
    stmt = (
        select(Autor.nombre, func.count(AutorLibro.id_libro).label("n"))
        .join(AutorLibro, AutorLibro.id_autor == Autor.id_autor)
        .group_by(Autor.id_autor)
        .having(func.count(AutorLibro.id_libro) > 1)
    )
    print("Autores con mas de un libro:")
    for nombre, n in session.execute(stmt):
        print(f"   {nombre}: {n} participaciones")

    # Libros sin autor asignado (LEFT JOIN + IS NULL, como en SQL puro)
    stmt2 = (
        select(Libro.titulo)
        .outerjoin(AutorLibro, AutorLibro.id_libro == Libro.id_libro)
        .where(AutorLibro.id_autor.is_(None))
    )
    huerfanos = session.scalars(stmt2).all()
    print(f"Libros sin autor: {huerfanos if huerfanos else '(ninguno)'}")


def main():
    print("=== Relación N:M con SQLAlchemy: autores y libros ===")
    ENGINE.dispose()
    os.remove(DB_PATH) if os.path.exists(DB_PATH) else None
    with Session(ENGINE) as session:
        poblar_demo(session)
        demo_navegacion(session)
        demo_rol_por_libro(session)
        demo_agregaciones(session)
    print("\nBase de ejemplo: " + DB_PATH)


if __name__ == "__main__":
    main()
