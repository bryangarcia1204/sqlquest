# Módulo 04 — ORM en Python con SQLAlchemy

## Recordatorio rápido de lo que ya sabes

En los módulos anteriores aprendiste a hablar directamente con la base de datos: `SELECT` con `WHERE`, `ORDER BY` y `LIMIT` (módulo 01), `JOIN`, `GROUP BY`, subconsultas y agregaciones como `COUNT` y `SUM` (módulo 02), y a diseñar tablas normalizadas con claves primarias y foráneas (módulo 03). También trabajaste con los CSV de la tienda (`clientes.csv` con 20 clientes, `productos.csv` con 15 productos y `ventas.csv` con 60 ventas) y con el esquema de la tienda en `tienda.sql`.

Hay un detalle que quizá notaste: en Python, cada consulta era una cadena de texto (`cur.execute("SELECT ... WHERE id_cliente = ?", (5,))`). Eso funciona, pero mezcla dos lenguajes en el mismo archivo: Python para la lógica y SQL para los datos. Cuando el proyecto crece, ese ir y venir entre cadenas y resultados se vuelve difícil de mantener. El ORM existe para resolver exactamente ese problema.

## ¿Qué es un ORM y por qué existe?

**ORM** significa *Object-Relational Mapper* (mapeador objeto-relacional). Es una capa de software que traduce automáticamente entre dos mundos:

- El mundo **relacional**: tablas, filas y columnas (lo que conoces de SQLite, MySQL o PostgreSQL).
- El mundo **orientado a objetos**: clases, objetos y atributos (lo que usas en Python o PHP).

En lugar de escribir `SELECT * FROM clientes WHERE ciudad = 'Lima'`, escribes algo como `session.query(Cliente).where(Cliente.ciudad == "Lima")` y el ORM genera el SQL por ti. Cada fila de la tabla `clientes` se convierte en un objeto `Cliente` de Python, con atributos reales: `cliente.nombre`, `cliente.email`, `cliente.ciudad`. Y al revés: si modificas `cliente.ciudad = "Quito"` y guardas la sesión, el ORM genera el `UPDATE` correspondiente.

¿Por qué existe? Tres motivos principales:

1. **Productividad.** Escribir `cliente.email = nuevo_email` y `session.commit()` es más rápido y menos propenso a errores que construir cadenas SQL, ejecutarlas y procesar cursores manualmente.
2. **Seguridad.** El ORM parametriza todas las consultas internamente, así que la inyección SQL (que veremos a fondo en el módulo 06) deja de ser un riesgo en el 95 % de los casos.
3. **Portabilidad.** El mismo código de modelos funciona sobre SQLite, MySQL y PostgreSQL con un cambio mínimo: la cadena de conexión. Ideal para desarrollar en local con SQLite y desplegar en producción con PostgreSQL.

## Instalación de SQLAlchemy 2.x

El ORM más usado en Python es **SQLAlchemy**. Instálalo con pip:

```bash
pip install sqlalchemy
```

Para comprobar la versión instalada:

```bash
python3 -c "import sqlalchemy; print(sqlalchemy.__version__)"
```

Este curso usa la serie **2.x** (por ejemplo 2.0 o superior). La versión 2 introdujo una forma de declarar modelos con tipos de Python (`Mapped` y `mapped_column`) que es mucho más clara que la antigua. Todo el código de este módulo sigue ese estilo moderno.

Si no puedes instalar paquetes en tu entorno, los scripts de `ejemplos/` te mostrarán un mensaje amigable en lugar de un error críptico, pero necesitarás SQLAlchemy para ejecutarlos.

## Modelos con DeclarativeBase, Mapped y mapped_column

Un "modelo" es una clase de Python que representa una tabla. La conexión tabla-clase y columna-atributo se llama "mapeo". En SQLAlchemy 2.x se declara así:

```python
from sqlalchemy import String, ForeignKey
from sqlalchemy.orm import DeclarativeBase, Mapped, mapped_column, relationship

class Base(DeclarativeBase):
    pass  # clase raíz de todos los modelos

class Cliente(Base):
    __tablename__ = "clientes"

    id_cliente: Mapped[int] = mapped_column(primary_key=True)
    nombre: Mapped[str] = mapped_column(String(100))
    email: Mapped[str] = mapped_column(String(150), unique=True)
    ciudad: Mapped[str] = mapped_column(String(80))

    ventas: Mapped[list["Venta"]] = relationship(back_populates="cliente")
```

Léelo así:

- `Base(DeclarativeBase)` es la clase madre; SQLAlchemy registra en ella todos los modelos para poder crear las tablas.
- `__tablename__` fija el nombre de la tabla en la base de datos.
- `Mapped[int]` y `Mapped[str]` indican el tipo de Python de cada atributo; SQLAlchemy lo traduce al tipo SQL adecuado (un `int` sin más será `INTEGER`, un `str` con `String(100)` será `VARCHAR(100)`).
- `mapped_column(primary_key=True)` marca la clave primaria; `unique=True` añade un índice único (recuerda el módulo 03).
- `relationship` declara la relación 1:N: un cliente tiene muchas ventas. `ForeignKey` en la tabla hija apunta a la clave primaria del padre.

Para crear las tablas reales en SQLite se usa el **motor** y el **creador de esquemas**:

```python
from sqlalchemy import create_engine
engine = create_engine("sqlite:///tienda_orm.db", echo=False)
Base.metadata.create_all(engine)
```

La cadena de conexión (`sqlite:///...`) es lo único que cambiarías para usar PostgreSQL: `postgresql+psycopg://usuario:clave@localhost/tienda`.

## La sesión: tu unidad de trabajo

La **sesión** (`Session`) es el objeto que agrupa tus operaciones y las envía a la base de datos en forma de transacción. El patrón recomendado en 2.x es el contexto `with`:

```python
from sqlalchemy.orm import Session

with Session(engine) as session:
    session.add(Cliente(nombre="Ana Torres", email="ana@ejemplo.com", ciudad="Bogota"))
    session.commit()  # aqui se ejecuta el INSERT
```

Conceptos clave:

- `session.add(obj)` encola un INSERT (o UPDATE si el objeto ya existe y cambiaste atributos).
- `session.get(Cliente, 5)` busca por clave primaria; si el objeto ya está en memoria de la sesión, no vuelve a consultar (es el llamado "mapa de identidad").
- `session.commit()` confirma la transacción; si algo falla, `session.rollback()` deshace todo (igual que las transacciones del módulo 02).
- Al salir del bloque `with`, la sesión se cierra sola y devuelve la conexión al pool.

## CRUD completo desde el ORM

Las cuatro operaciones básicas, en versión ORM:

```python
from sqlalchemy import select

with Session(engine) as session:
    # CREATE
    nuevo = Cliente(nombre="Luis Gomez", email="luis@ejemplo.com", ciudad="Lima")
    session.add(nuevo)
    session.commit()

    # READ (uno por clave primaria)
    c = session.get(Cliente, nuevo.id_cliente)

    # READ (varios con WHERE)
    stmt = select(Cliente).where(Cliente.ciudad == "Lima").order_by(Cliente.nombre)
    for cliente in session.scalars(stmt):
        print(cliente.nombre)

    # UPDATE
    c.ciudad = "Quito"
    session.commit()  # genera UPDATE clientes SET ciudad='Quito' WHERE ...

    # DELETE
    session.delete(c)
    session.commit()  # genera DELETE FROM clientes WHERE ...
```

Fíjate en `select(Cliente)`: la consulta ya no es texto, sino un objeto que se construye con métodos encadenados. `session.scalars(stmt)` devuelve los objetos directamente (y `.first()`, `.all()` o `.one()` controlan cuántos quieres).

## Relaciones 1:N y N:M

**Uno a muchos (1:N).** En la tienda: un cliente tiene muchas ventas, y un producto aparece en muchas ventas. El lado "muchos" lleva la `ForeignKey`:

```python
class Venta(Base):
    __tablename__ = "ventas"
    id_venta: Mapped[int] = mapped_column(primary_key=True)
    id_cliente: Mapped[int] = mapped_column(ForeignKey("clientes.id_cliente"))
    id_producto: Mapped[int] = mapped_column(ForeignKey("productos.id_producto"))
    cantidad: Mapped[int]
    total: Mapped[float]

    cliente: Mapped["Cliente"] = relationship(back_populates="ventas")
    producto: Mapped["Producto"] = relationship(back_populates="ventas")
```

Con esto puedes navegar en ambas direcciones: `venta.cliente.nombre` y `cliente.ventas[0].total`, sin escribir ni un JOIN a mano. `back_populates` conecta los dos lados para que se mantengan sincronizados.

**Muchos a muchos (N:M).** Cuando un autor escribe muchos libros y un libro tiene muchos autores, necesitas una tabla intermedia (la tercera forma normal del módulo 03 en acción). SQLAlchemy la declara con `Table` o, como haremos en `orm_avanzado.py`, con un modelo explícito que además puede guardar datos extra (por ejemplo, el rol del autor en el libro):

```python
class AutorLibro(Base):
    __tablename__ = "autores_libros"
    id_autor: Mapped[int] = mapped_column(ForeignKey("autores.id_autor"), primary_key=True)
    id_libro: Mapped[int] = mapped_column(ForeignKey("libros.id_libro"), primary_key=True)
    rol: Mapped[str] = mapped_column(String(30), default="autor")

class Libro(Base):
    __tablename__ = "libros"
    id_libro: Mapped[int] = mapped_column(primary_key=True)
    titulo: Mapped[str] = mapped_column(String(150))
    autores: Mapped[list["Autor"]] = relationship(secondary="autores_libros", back_populates="libros")
```

## Consultas con JOIN y agregaciones desde el ORM

Los joins y agregaciones que aprendiste en SQL puro tienen su equivalente:

```python
from sqlalchemy import select, func

# INNER JOIN entre ventas y clientes
stmt = (
    select(Cliente.nombre, Venta.total)
    .join_from(Venta, Cliente)
    .where(Venta.total > 500)
)

# GROUP BY + COUNT + SUM (equivalente SQL: GROUP BY ciudad)
stmt = (
    select(Cliente.ciudad, func.count(Cliente.id_cliente), func.sum(Venta.total))
    .join(Venta, Venta.id_cliente == Cliente.id_cliente)
    .group_by(Cliente.ciudad)
    .order_by(func.sum(Venta.total).desc())
)
for ciudad, n_ventas, total in session.execute(stmt):
    print(ciudad, n_ventas, total)
```

`func` es el generador de funciones SQL: `func.count()`, `func.sum()`, `func.avg()`, `func.upper()`, etc. El resultado llega como tuplas con nombre, igual que un SELECT de varias columnas.

## SQL puro vs ORM: la misma consulta, lado a lado

Esta consulta, "total gastado por cada cliente, solo los que superan 300":

**SQL puro (sqlite3):**

```python
cur.execute("""
    SELECT c.nombre, SUM(v.total) AS gastado
    FROM clientes c JOIN ventas v ON v.id_cliente = c.id_cliente
    GROUP BY c.id_cliente HAVING SUM(v.total) > 300
    ORDER BY gastado DESC
""")
for nombre, gastado in cur.fetchall():
    print(nombre, gastado)
```

**ORM (SQLAlchemy):**

```python
stmt = (
    select(Cliente.nombre, func.sum(Venta.total).label("gastado"))
    .join(Venta)
    .group_by(Cliente.id_cliente)
    .having(func.sum(Venta.total) > 300)
    .order_by(func.sum(Venta.total).desc())
)
for nombre, gastado in session.execute(stmt):
    print(nombre, gastado)
```

Observa: la lógica es idéntica (JOIN, GROUP BY, HAVING, ORDER BY), solo cambia la notación. Ventajas del ORM aquí: parámetros siempre seguros, errores de columna detectados en Python (si escribes `Cliente.nombr`, es un AttributeError inmediato) y reutilización. Ventajas del SQL puro: control total y mejor rendimiento en consultas muy complejas.

## ¿Cuándo NO usar un ORM?

El ORM es una herramienta, no una religión. Piénsalo dos veces en estos casos:

1. **Consultas analíticas muy complejas**: ventanas (`OVER`), CTE recursivos, consultas de cientos de líneas. El SQL generado por el ORM puede ser ineficiente o imposible de expresar; escribe el SQL a mano con `session.execute(text("..."))`.
2. **Cargas masivas de datos** (migrar millones de filas): los objetos del ORM consumen memoria; usa el driver a bajo nivel o `INSERT ... SELECT`.
3. **Aprendizaje**: si aún dominas poco el SQL, el ORM te oculta lo que la base de datos realmente hace. Primero SQL sólido, luego ORM. Por eso este curso va en ese orden.
4. **Administración de la base de datos**: crear índices específicos, particiones, usuarios y permisos se hace con SQL del motor, no con el ORM.
5. **Proyectos muy pequeños o scripts de una sola vez**: instalar y mapear puede ser más trabajo que tres líneas de sqlite3.

Una regla práctica: el ORM para la lógica de negocio del día a día (CRUD, relaciones, formularios), SQL puro para reporting y operaciones avanzadas.

## Los ejemplos de este módulo

En `ejemplos/` tienes tres programas:

- **`orm_modelos.py`**: define los modelos `Cliente`, `Producto` y `Venta` de la tienda, migra los CSV de `practica/datos/` a una base `tienda_orm.db` la primera vez que se ejecuta, y lanza una demostración de CRUD, relaciones y agregaciones. Es también el módulo que los otros dos scripts importan.
- **`orm_crud_interactivo.py`**: menú numérico para crear, listar, buscar, actualizar y borrar clientes, más el total de ventas por cliente. Todo sobre la misma base.
- **`orm_avanzado.py`**: autores y libros con relación N:M mediante tabla intermedia, con consultas JOIN y agregadas.

Ejecútalos así (desde la carpeta `04_orm_python/ejemplos/`):

```bash
python3 -I orm_modelos.py
python3 -I orm_crud_interactivo.py
python3 -I orm_avanzado.py
```

En `tareas.md` tienes 7 ejercicios para practicar, y sus soluciones en `practica/soluciones/modulo04/`.

En el próximo módulo veremos el mismo concepto de ORM en el mundo PHP: PDO, Eloquent y la comparación entre ambos ecosistemas.
