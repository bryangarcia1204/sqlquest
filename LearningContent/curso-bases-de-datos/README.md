# Curso de Bases de Datos de Principiante a Proyecto Empresarial

Curso completo en espanol para principiantes absolutos. Cubre la teoria con ejemplos paso a paso, scripts interactivos en Python y PHP, tareas con soluciones, practica con archivos de datos reales, ORM en Python y PHP, metodologias de proteccion contra SQL injection, cinco motores de base de datos (instalacion y uso en Windows, macOS y Linux) y un juego en C# con Avalonia para entrenar lo aprendido.

## Requisitos

- Python 3.10 o superior (incluye el modulo `sqlite3`, no necesita instalar nada mas para empezar).
- PHP 8.x para los ejemplos y tareas de PHP (instalacion detallada en `00_instalacion/README.md`).
- Docker opcional para practicar con MySQL, PostgreSQL, MongoDB y Redis sin instalarlos nativamente.
- .NET 10 SDK para compilar el juego (solo para `juego_csharp/`; para jugar sin instalar .NET, usa la compilacion autocontenida de `juego_csharp/jugar.sh`).

## Estructura del curso

| Carpeta | Contenido |
| --- | --- |
| `00_instalacion/` | Que es un SGBD, relacional vs NoSQL, instalacion de SQLite, MySQL, PostgreSQL, MongoDB y Redis en Windows/macOS/Linux y con Docker, verificacion y errores tipicos, tabla comparativa de motores. |
| `01_fundamentos_sql/` | Tablas, filas, claves primarias, SELECT, WHERE, INSERT, UPDATE, DELETE y CREATE TABLE. Ejemplo interactivo que construye una base de datos de tienda desde los CSV. |
| `02_sql_intermedio/` | JOINs, GROUP BY y HAVING, agregaciones, subconsultas, vistas y transacciones con un ejemplo de transferencia bancaria. |
| `03_diseno_normalizacion/` | Relaciones 1:1, 1:N y N:M, las tres formas normales paso a paso, anomalias, indices y diagramas ER. |
| `04_orm_python/` | SQLAlchemy 2.x: modelos, sesiones, CRUD, relaciones 1:N y N:M, consultas avanzadas y comparacion SQL puro vs ORM. |
| `05_orm_php/` | PDO (MySQL y SQLite), Active Record vs Data Mapper, Eloquent standalone, mini API REST con PDO. |
| `06_seguridad_sql_injection/` | Que es la inyeccion SQL, tipos de ataque, laboratorio vulnerable vs seguro en Python y PHP, validacion de entrada, minimo privilegio, hash de contrasenas y checklist de defensa en profundidad. |
| `07_mongodb_redis/` | NoSQL: CRUD y agregaciones en MongoDB (con pymongo y modo simulado), tipos de datos y cache en Redis (con redis-py y modo simulado), cuando usar cada motor. |
| `08_proyecto_final_banco/` | Proyecto guiado sobre el esquema empresarial BANCOMAX: 12 retos escalonados de SQL, transacciones, indices, ORM y API segura, con pistas y rubrica. |
| `juego_csharp/` | SQLQuest 2.1: Ascenso en Bancomax, juego Avalonia (MVVM) con DOS modos sobre las mismas 8 misiones: **Modo Guiado** (plug and play: SQL paso a paso con huecos que completas, con explicación de la sintaxis) y **Modo Empresa** (consola de DBA: SQL libre contra una base SQLite real en archivo `.db`, explorador de esquemas, verificación de misión, carga masiva CSV, backups .sql). 29 objetivos SQL verificables, tablas en vivo, terminal, XP, monedas, pistas, 6 rangos de carrera y jefe final. `verificar_misiones.py` comprueba las 8 misiones sin necesitar .NET. |
| `practica/` | Datos de practica (CSV y JSON), `tienda.sql`, `esquema_banco.sql`, generador `poblar_banco.py` y TODAS las soluciones de los modulos en `soluciones/`. |

## Como empezar (ruta recomendada)

1. Lee `00_instalacion/README.md` y instala SQLite (viene con Python) y al menos otro motor.
2. Ejecuta `python3 01_fundamentos_sql/ejemplos/01_crear_tienda.py`: crea `practica/tienda.db` con los datos de la tienda y tiene un menu de consultas guiadas.
3. Sigue los modulos en orden. Cada modulo tiene: `README.md` (teoria), `ejemplos/` (scripts ejecutables), `tareas.md` (ejercicios) y sus soluciones en `practica/soluciones/moduloXX/`.
4. Los scripts interactivos de Python se ejecutan con `python3 nombre.py`; los de PHP con `php nombre.php` (cada archivo indica como probarlo, incluida la API REST con `php -S localhost:8000`).
5. Termina con el proyecto del banco: `python3 practica/poblar_banco.py --sqlite practica/banco.db` y luego `python3 08_proyecto_final_banco/ejemplos/proyecto_interactivo.py`.
6. Juega SQLQuest para consolidar todo: ver instrucciones en `juego_csharp/README.md`.

## Archivos de practica incluidos

- `practica/datos/clientes.csv` (20 clientes), `productos.csv` (15 productos), `ventas.csv` (60 ventas), `logs_accesos.csv` (200 registros), `empleados.json` (30 documentos para MongoDB).
- `practica/datos/tienda.sql`: DDL universal compatible con SQLite, MySQL y PostgreSQL.
- `practica/datos/esquema_banco.sql`: esquema empresarial del banco con 5 tablas, restricciones CHECK, claves foraneas e indices.
- `practica/poblar_banco.py`: genera `banco.db` en SQLite con 3 sucursales, 12 clientes, cuentas, 300 transacciones y 8 prestamos.

## Notas sobre los ejemplos de MongoDB y Redis

Los scripts `mongodb_pymongo.py` y `redis_cache.py` detectan automaticamente si los servidores o librerias estan disponibles. Si no lo estan, ejecutan un modo simulado educativo en Python puro que emula el comportamiento (find, agregaciones, cache con TTL) sobre los mismos datos, para que puedas aprender sin instalar nada. Al instalar pymongo/redis y arrancar los servidores, los mismos scripts usan los clientes reales.

## Notas sobre el juego

SQLQuest 2.0 sustituye el modo de preguntas por **misiones de codigo**: cada mision prepara una base de datos SQLite real (archivo .db), el jugador escribe SQL (libre en modo Empresa o completando huecos en modo Guiado), lo ejecuta y las verificaciones de los objetivos corren contra esa base. Las 8 misiones y sus 29 objetivos fueron validados programaticamente contra SQLite antes de empaquetarse (la solucion oficial pasa todos los objetivos y sin hacer nada no pasa ninguno). El README de `juego_csharp/` explica como generar la version autocontenida que corre sin instalar .NET.
