# Módulo 00 — Instalación: tu primer motor de bases de datos

Bienvenido al punto de partida del curso. Antes de escribir una sola línea de SQL necesitamos responder dos preguntas: ¿qué es exactamente un "motor de bases de datos" y cuál debo instalar? Este módulo responde ambas y te deja con el software funcionando en tu computadora (o dentro de Docker), verificado y listo para el Módulo 01. Si en algún momento una instalación se atasca, no te preocupes: la sección de errores típicos al final recoge los problemas más comunes y su solución. Y recuerda que para seguir este curso **no necesitas instalar nada obligatoriamente**: SQLite viene incluido con Python y PHP, y con él puedes completar todos los módulos prácticos.

## 1. ¿Qué es un SGBD?

Un **SGBD** (Sistema de Gestión de Bases de Datos, en inglés *DBMS*) es un programa que se encarga de guardar información de forma organizada, segura y eficiente, y de permitirnos consultarla y modificarla mediante un lenguaje estándar llamado **SQL** (Structured Query Language). Piensa en la diferencia entre guardar la lista de clientes de tu tienda en un archivo de Excel y guardarla en un SGBD: el Excel vive en un archivo que puede borrarse, duplicarse o corromperse sin aviso; el SGBD, en cambio, controla quién accede, evita que dos personas escriban a la vez y se estropeen los datos, valida reglas (por ejemplo, que no existan dos clientes con el mismo email) y puede recuperar la información si falla la energía.

Para que quede claro el vocabulario que usaremos todo el curso:

- **Base de datos**: la colección organizada de datos (las tablas, sus relaciones, etc.).
- **SGBD o motor**: el software que gestiona esa base de datos (SQLite, MySQL, PostgreSQL, MongoDB, Redis...).
- **Servidor**: cuando el SGBD funciona como un servicio de red al que otros programas se conectan (MySQL, PostgreSQL, MongoDB y Redis funcionan así; SQLite no, porque es una simple biblioteca dentro de tu programa).

## 2. Relacional vs NoSQL

Los motores se dividen en dos grandes familias. Los **relacionales** (SQLite, MySQL, PostgreSQL) almacenan los datos en **tablas**: cada tabla tiene filas y columnas, cada columna tiene un tipo de dato (texto, número, fecha...) y las tablas se relacionan entre sí mediante claves. Este modelo, inventado en los años 70, sigue siendo el estándar para la mayoría de las aplicaciones: bancos, tiendas, hospitales, ERPs.

La familia **NoSQL** ("no solo SQL") agrupa motores que guardan los datos con otros modelos, normalmente más flexibles:

- **Documentales** como **MongoDB**: guardan "documentos" parecidos a JSON, donde cada registro puede tener una estructura distinta. Útil cuando los datos no encajan bien en columnas fijas (por ejemplo, fichas de productos con atributos muy variables).
- **Clave-valor** como **Redis**: una gigantesca tabla hash en memoria que asocia una clave a un valor, con tiempos de respuesta de milisegundos. Se usa como caché, para sesiones, contadores y colas, no como almacén principal de datos de negocio.

La regla práctica para empezar: **si tus datos tienen estructura clara y relaciones entre ellos (clientes, pedidos, productos), usa un motor relacional**. NoSQL no es "mejor", es distinto, y en este curso lo tocarás en el Módulo 07.

## 3. Los cinco motores del curso y cómo instalarlos

### 3.1 SQLite — cero instalación

SQLite no es un servidor: es una biblioteca que lee y escribe un archivo normal (por ejemplo `tienda.db`). Toda la base de datos cabe en ese archivo y se copia con un simple `cp`. Por eso es el motor de millones de aplicaciones (móviles, navegadores) y el que usaremos para practicar.

- **Con Python ya lo tienes**: el módulo `sqlite3` viene de serie. Verifícalo con `python3 -c "import sqlite3; print(sqlite3.sqlite_version)"`.
- **Con PHP 8 también**: el driver PDO SQLite está incluido en la mayoría de las distribuciones.
- **Herramienta de consola (opcional)**:
  - Windows: descarga `sqlite-tools-win-x64-*.zip` desde sqlite.org/download, descomprime y añade la carpeta al PATH.
  - macOS: `brew install sqlite` (ya viene una versión con el sistema).
  - Linux Debian/Ubuntu: `sudo apt update && sudo apt install sqlite3`; Fedora/RHEL: `sudo dnf install sqlite`.
  - Docker: `docker run --rm -it -v "$PWD":/datos -w /datos alpine sqlite3 tienda.db` (la imagen alpine incluye sqlite3; también existe `keinos/sqlite3`).

Verificación:

```consola
sqlite3 tienda.db "SELECT 'funciona';"
# debe imprimir: funciona
```

### 3.2 MySQL / MariaDB

MySQL es el motor relacional más usado en hosting web (WordPress, por ejemplo, lo requiere). **MariaDB** es su "hermano" libre, creado por el autor original; los comandos son casi idénticos, así que lo que aprendas vale para ambos.

- Windows: descarga el instalador de MySQL Installer (dev.mysql.com/downloads/installer) o de MariaDB (mariadb.org), acepta el asistente y **anota la contraseña de root** que te pide.
- macOS: `brew install mysql` (o `brew install mariadb`) y luego `brew services start mysql`.
- Linux Debian/Ubuntu: `sudo apt install mysql-server` (o `mariadb-server`); Fedora/RHEL: `sudo dnf install mysql-server` y `sudo systemctl start mysqld`.
- Docker (puerto 3306, usuario `root`, contraseña de ejemplo `curso123`, base inicial `cursodb`):

```consola
docker run -d --name mysql-curso -p 3306:3306 \
  -e MYSQL_ROOT_PASSWORD=curso123 \
  -e MYSQL_DATABASE=cursodb \
  mysql:8
```

Verificación (pedirá la contraseña):

```consola
mysql -u root -p
# dentro: SELECT VERSION();   SHOW DATABASES;   exit
```

### 3.3 PostgreSQL

PostgreSQL es el motor relacional libre más avanzado y el objetivo del proyecto final del curso (el esquema del banco). Es la recomendación por defecto para aplicaciones serias.

- Windows: instalador gráfico de EDB (enterprisedb.com/downloads) que incluye `pgAdmin`; anota la contraseña del usuario `postgres`.
- macOS: `brew install postgresql@16` y `brew services start postgresql@16`.
- Linux Debian/Ubuntu: `sudo apt install postgresql`; Fedora/RHEL: `sudo dnf install postgresql-server` y luego `sudo postgresql-setup --initdb` y `sudo systemctl start postgresql`.
- Docker (puerto 5432, usuario `postgres`, contraseña de ejemplo `curso123`, base inicial `cursodb`):

```consola
docker run -d --name postgres-curso -p 5432:5432 \
  -e POSTGRES_PASSWORD=curso123 \
  -e POSTGRES_DB=cursodb \
  postgres:16
```

Verificación:

```consola
psql -U postgres
# dentro: SELECT version();   \l   (lista bases)   \q
# con Docker: docker exec -it postgres-curso psql -U postgres
```

### 3.4 MongoDB

MongoDB guarda documentos JSON flexibles en "colecciones". Se consulta con un lenguaje propio (no SQL) desde `mongosh`, su consola interactiva.

- Windows/macOS: instalador oficial o `brew tap mongodb/brew && brew install mongodb-community` (macOS). En Windows descarga el MSI de mongodb.com/try, marca "Install MongoDB as a Service".
- Linux Debian/Ubuntu: Mongo no está en los repos base; añade el repositorio oficial siguiendo la guía "Install MongoDB Community Edition on Ubuntu" (importa la clave GPG y crea `/etc/apt/sources.list.d/mongodb-org-7.0.list`), luego `sudo apt install mongodb-org` y `sudo systemctl start mongod`.
- Docker (puerto 27017, usuario y contraseña de ejemplo):

```consola
docker run -d --name mongo-curso -p 27017:27017 \
  -e MONGO_INITDB_ROOT_USERNAME=admin \
  -e MONGO_INITDB_ROOT_PASSWORD=curso123 \
  mongo:7
```

Verificación:

```consola
mongosh "mongodb://admin:curso123@localhost:27017"
# dentro: show dbs   db.version()   exit
# con Docker: docker exec -it mongo-curso mongosh -u admin -p curso123
```

### 3.5 Redis

Redis guarda pares clave-valor en memoria. No tiene tablas ni SQL: su consola `redis-cli` usa comandos como `SET`, `GET` y `DEL`. Es el complemento rápido de un motor relacional, no su sustituto.

- Windows: no hay versión oficial nativa; usa WSL2 o Docker (recomendado).
- macOS: `brew install redis` y `brew services start redis`.
- Linux Debian/Ubuntu: `sudo apt install redis-server`; Fedora/RHEL: `sudo dnf install redis` y `sudo systemctl start redis`.
- Docker (puerto 6379, sin contraseña por defecto; aquí añadimos una de ejemplo):

```consola
docker run -d --name redis-curso -p 6379:6379 redis:7 redis-server --requirepass curso123
```

Verificación:

```consola
redis-cli
# dentro: PING   (responde PONG)
# con contraseña: redis-cli -a curso123 PING
# con Docker: docker exec -it redis-curso redis-cli -a curso123 PING
```

## 4. Tabla comparativa: ¿cuándo usar cada motor?

| Motor   | Familia    | ¿Servidor?          | Ideal para                                        | Cuándo NO usarlo                                |
|---------|------------|---------------------|---------------------------------------------------|-------------------------------------------------|
| SQLite  | Relacional | No (biblioteca)     | Aprender, apps pequeñas, móviles, prototipos      | Muchos usuarios escribiendo a la vez, red       |
| MySQL   | Relacional | Sí (puerto 3306)    | Web clásica, hosting compartido, WordPress        | Necesidades muy avanzadas de tipos y extensiones |
| PostgreSQL | Relacional | Sí (puerto 5432) | Aplicaciones serias, datos financieros, análisis  | Casos muy simples donde pesa más administrarlo   |
| MongoDB | Documental | Sí (puerto 27017)   | Datos flexibles/variables, catálogos, prototipos NoSQL | Datos muy relacionados (facturación, banco)  |
| Redis   | Clave-valor | Sí (puerto 6379)   | Caché, sesiones, contadores, colas rápidas        | Almacén principal con consultas complejas        |

Para este curso: haz todo con **SQLite** (ya lo tienes) y, si quieres comparar en el proyecto final, levanta **PostgreSQL con Docker** y ejecuta el mismo `esquema_banco.sql`.

## 5. Errores típicos de instalación y solución

- **"`mysql` no se reconoce como comando"** (Windows): la carpeta `bin` del motor no está en el PATH. Solución: añádela al PATH (Variables de entorno) o usa la ruta completa, por ejemplo `"C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql" -u root -p`.
- **"Access denied for user 'root'@'localhost'"**: la contraseña no coincide. En una instalación Docker recién creada, la contraseña es la que pusiste en `-e MYSQL_ROOT_PASSWORD`. Si la olvidaste con instalación nativa, reinicia el servicio con `--skip-grant-tables` o recrea el contenedor.
- **"Connection refused" / "Can't connect to local MySQL server"**: el servidor no está arrancado. Linux: `sudo systemctl start mysql` (o `postgresql`, `mongod`, `redis-server`); macOS con brew: `brew services start <motor>`; Docker: revisa `docker ps` y arranca el contenedor con `docker start <nombre>`.
- **"port is already allocated"** (Docker): otro programa ya usa el puerto (quizá tienes MySQL instalado de antes). Cambia el mapeo: `-p 3307:3306` y conecta al puerto 3307.
- **PostgreSQL: "Peer authentication failed for user postgres"** (Linux): la consola solo acepta a tu usuario del sistema. Solución rápida: `sudo -u postgres psql`, o edita `pg_hba.conf` para usar `md5`/`scram`.
- **MongoDB en Ubuntu no instala**: olvidaste añadir el repositorio oficial; `apt install mongodb-org` falla porque el paquete no está en los repos de la distribución. Sigue primero el paso de la clave GPG y el archivo `.list` (sección 3.4).
- **Redis en Windows falla**: no existe instalador oficial; usa Docker o WSL2, tal como se indica arriba.
- **Servidor instalado pero no arranca tras reiniciar**: activa el arranque automático con `sudo systemctl enable mysql` (nombre del servicio según motor).

## 6. Checklist final del módulo

Cumples los requisitos del curso si al menos uno de estos comandos te responde correctamente:

```consola
python3 -c "import sqlite3; print(sqlite3.sqlite_version)"   # imprescindible
sqlite3 tienda.db "SELECT 'funciona';"                        # opcional
mysql -u root -p -e "SELECT VERSION();"                       # opcional
psql -U postgres -c "SELECT version();"                       # opcional
mongosh --eval "db.version()"                                 # opcional
redis-cli PING                                                # opcional
```

Con Python y SQLite verificados ya puedes pasar al Módulo 01, donde crearás tu primera base de datos real con las tablas de la tienda que usaremos durante todo el curso.
