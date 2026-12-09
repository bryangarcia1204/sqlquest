#!/usr/bin/env python3
"""Solución Tarea 6 — N:M estudiantes y cursos con notas (Módulo 04).
Crea escuela.db en esta misma carpeta.
Uso: python3 -I solucion_06.py"""
import os
import sys

try:
    from sqlalchemy import (create_engine, ForeignKey, String, select, func)
    from sqlalchemy.orm import (DeclarativeBase, Mapped, mapped_column,
                                relationship, Session)
except ImportError:
    print("Requiere SQLAlchemy 2.x: pip install sqlalchemy"); sys.exit(1)

DB_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "escuela.db")
ENGINE = create_engine(f"sqlite:///{DB_PATH}", echo=False)

class Base(DeclarativeBase):
    pass

class Estudiante(Base):
    __tablename__ = "estudiantes"
    id_estudiante: Mapped[int] = mapped_column(primary_key=True)
    nombre: Mapped[str] = mapped_column(String(100))
    cursos: Mapped[list["Curso"]] = relationship(
        secondary="inscripciones", back_populates="estudiantes", viewonly=True)

class Curso(Base):
    __tablename__ = "cursos"
    id_curso: Mapped[int] = mapped_column(primary_key=True)
    titulo: Mapped[str] = mapped_column(String(100))
    estudiantes: Mapped[list["Estudiante"]] = relationship(
        secondary="inscripciones", back_populates="cursos", viewonly=True)

class Inscripcion(Base):
    """Tabla intermedia con datos extra: nota y fecha."""
    __tablename__ = "inscripciones"
    id_estudiante: Mapped[int] = mapped_column(
        ForeignKey("estudiantes.id_estudiante"), primary_key=True)
    id_curso: Mapped[int] = mapped_column(
        ForeignKey("cursos.id_curso"), primary_key=True)
    nota: Mapped[float] = mapped_column(default=0.0)
    fecha: Mapped[str] = mapped_column(String(10), default="")

def poblar(session: Session):
    Base.metadata.drop_all(ENGINE)
    Base.metadata.create_all(ENGINE)
    session.add_all([
        Estudiante(id_estudiante=1, nombre="Ana"),
        Estudiante(id_estudiante=2, nombre="Luis"),
        Estudiante(id_estudiante=3, nombre="Maria"),
        Estudiante(id_estudiante=4, nombre="Diego"),
        Curso(id_curso=1, titulo="SQL basico"),
        Curso(id_curso=2, titulo="Modelado de datos"),
        Curso(id_curso=3, titulo="ORM con SQLAlchemy"),
    ])
    session.add_all([
        Inscripcion(id_estudiante=1, id_curso=1, nota=8.5, fecha="2025-09-01"),
        Inscripcion(id_estudiante=1, id_curso=2, nota=7.0, fecha="2025-09-02"),
        Inscripcion(id_estudiante=2, id_curso=1, nota=6.5, fecha="2025-09-01"),
        Inscripcion(id_estudiante=3, id_curso=2, nota=9.0, fecha="2025-09-03"),
        Inscripcion(id_estudiante=3, id_curso=3, nota=8.0, fecha="2025-09-04"),
    ])
    session.commit()

def main():
    with Session(ENGINE) as session:
        poblar(session)
        ana = session.get(Estudiante, 1)
        print(f"Cursos de {ana.nombre}:")
        for curso in ana.cursos:
            inscripcion = session.get(Inscripcion, (ana.id_estudiante, curso.id_curso))
            print(f"  - {curso.titulo}: nota {inscripcion.nota}")

        print("\nNota media por curso (func.avg en la base de datos):")
        stmt = (
            select(Curso.titulo, func.avg(Inscripcion.nota))
            .join(Inscripcion, Inscripcion.id_curso == Curso.id_curso)
            .group_by(Curso.id_curso)
            .order_by(func.avg(Inscripcion.nota).desc())
        )
        for titulo, media in session.execute(stmt):
            print(f"  {titulo:22s} media={media:.2f}")

if __name__ == "__main__":
    main()
