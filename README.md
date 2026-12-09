<p align="center"><img src="web/img/logo.png" width="96" alt="Logo de SQLQuest"></p>

<h1 align="center">SQLQuest · Ascenso en BANCOMAX</h1>

<p align="center"><b>Aprende bases de datos trabajando en un banco.</b><br>
Juego gratuito para Windows y Linux · SQLite · PostgreSQL · Redis · MySQL · lenguaje Nexo</p>

<p align="center">
  <img alt="Versión" src="https://img.shields.io/badge/versión-6.5-22D3EE">
  <img alt="Plataformas" src="https://img.shields.io/badge/plataformas-Windows%20%7C%20Linux-0E7490">
  <img alt="Licencia" src="https://img.shields.io/badge/licencia-PolyForm%20Noncommercial%201.0.0-A78BFA">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4">
</p>

En **SQLQuest** entras como becario en **BANCOMAX** y asciendes hasta DBA resolviendo **267 misiones** con SQL de
verdad, contra bases reales de **SQLite, PostgreSQL y MySQL** y comandos de **Redis**. Una oficina animada te enseña
qué le pasa a cada fila, y al final programas tus propias apps con **Nexo**, un lenguaje creado para el juego, y su
framework web **Forja**. Descomprime y juega: no hay que instalar nada.

![Una misión de SQLQuest: objetivos, oficina del banco, ticket y editor](web/img/06-mision.png)

## Descargar y jugar

| Sistema | Paquete | Cómo se abre |
|---|---|---|
| 🪟 Windows 10/11 x64 | `SQLQuest-windows-x64.zip` (172 MB) | Descomprime y doble clic en `SQLQuest.exe` |
| 🐧 Linux x64 | `SQLQuest-linux-x64.tar.gz` (183 MB) | `tar xzf …` y doble clic en «SQLQuest · Jugar» o `./jugar.sh` |

Los paquetes están en la sección **Releases** de este repositorio. Llevan su propio .NET, PostgreSQL 16 y MySQL 8.4
portables (y Redis 7 en Windows): no hace falta Docker, cuenta ni permisos de administrador. Los servidores solo
escuchan en `127.0.0.1` y se paran al cerrar el juego.

## Qué tiene

- 🏦 **Carrera en 5 etapas**: SQLite → PostgreSQL → Redis → MySQL → Scripting con Nexo.
- 🎞 **La oficina reacciona** a tu SQL: los empleados archivan, mueven y borran fichas en directo.
- 🧠 **IDE que enseña**: autocompletado, archivadores de comandos explicados, diagrama, pistas, ayuda y un director.
- 🧬 **Nexo y Forja**: lenguaje propio con ORM, migraciones, JSON, CSV, Redis y un framework para montar APIs.
- 🧪 **Laboratorio**: modo libre sin misiones para crear tus bases y programar con todo desbloqueado.
- 📖 **Manual, glosario y un curso completo** de bases de datos incluidos ([`docs/`](docs/README.md)).

| | |
|---|---|
| ![Mapa de etapas](web/img/02-inicio.png) | ![IDE de Nexo](web/img/05-laboratorio-nexo.png) |
| ![Laboratorio](web/img/03-laboratorio.png) | ![Arranque con los servidores](web/img/01-arranque.png) |

## Compilar desde el código

Necesitas el [SDK de .NET 10](https://dotnet.microsoft.com/download).

```bash
dotnet build SQLQuest.sln -c Release
dotnet run --project SQLQuest            # jugar desde el código
./verificar_todo.sh rapido               # compilar, verificar misiones y pruebas de Nexo
./empaquetar.sh                          # paquetes de Windows y Linux en publicado/
./preparar_web.sh                        # descargas y sumas SHA-256 para la web
```

Cómo publicar una versión (GitHub Releases, itch.io y la web): [`publicacion/PUBLICAR.md`](publicacion/PUBLICAR.md).

## Licencia

© 2026 **Florat Estudios** · Brayan Garcias. SQLQuest es **código abierto no comercial** con la licencia
[PolyForm Noncommercial 1.0.0](LICENSE.md): puedes jugarlo, estudiarlo, modificarlo y compartirlo gratis, pero no
venderlo ni usarlo en un producto comercial sin permiso. Los componentes de terceros conservan sus licencias:
[AVISOS_DE_TERCEROS.md](AVISOS_DE_TERCEROS.md). Para contribuir: [CONTRIBUTING.md](CONTRIBUTING.md) ·
cambios: [CHANGELOG.md](CHANGELOG.md).

## Creador

**Brayan Garcias** — Florat Estudios · portafolio: **https://byg-dev.vercel.app/**

---

# Notas técnicas y de versiones

> Todo lo que había en la 5.2 (modos Guiado, Empresa y Banco, guía visual, paneles acoplables) se conserva.
> La 6.0 **añade** encima una carrera por etapas, un entorno virtual con Docker, una interfaz tipo IDE y una etapa de programación con un lenguaje propio.

## Paquetes para jugar sin instalar nada (Linux y Windows)

`./empaquetar.sh` genera en `publicado/`:

| Paquete | Contenido |
|---|---|
| `SQLQuest-linux-x64.tar.gz` | ejecutable único `SQLQuest` (con .NET dentro), lanzador `SQLQuest.desktop` con el logo, `servidores/` con PostgreSQL 16 y MySQL 8.4 portables (Redis: emulador del juego) |
| `SQLQuest-windows-x64.zip` | `SQLQuest.exe` con el logo, `servidores/` con PostgreSQL 16, MySQL 8.4 y Redis 7.2 portables (+ runtime de Visual C++) |

Sin Docker, el juego arranca él mismo esos servidores (solo en 127.0.0.1, mismos puertos y usuarios que los
contenedores), guarda sus datos en la carpeta del jugador y los para al cerrarse. Si el equipo tiene Docker,
se siguen usando los contenedores; en ⚙ Entorno se puede elegir los servidores incluidos.
Las descargas de los servidores van en `empaquetado/descargas/` (no se versionan).

## Novedades 6.4 — 🧪 Laboratorio y revisión de robustez (diciembre de 2026)

- **🧪 Laboratorio** (menú principal): modo libre sin misiones. **Base de datos** con el IDE de las misiones y un
  desplegable de motor junto a la terminal (SQLite por defecto, PostgreSQL o MySQL), o **Nexo** con todas las
  librerías y Forja desbloqueadas y una terminal de Forja (`forja migrar`, `GET /notas`, `POST /notas {...}`).
  Todo se conserva al salir (opcional) en espacios propios que las misiones no tocan. Manual: `docs/12-laboratorio.md`.

- **El progreso ya no se pierde**: `perfil.json` se guarda de forma atómica (archivo temporal + renombrado) y deja
  **una sola** copia del guardado anterior en `perfil.json.bak`, que se reescribe cada vez. Si el perfil se daña,
  el juego lo recupera de la copia y avisa al arrancar.
- **Cerrar el juego ya no congela la ventana** con los servidores incluidos, y un primer arranque interrumpido
  (initdb / mysqld --initialize) ya no deja los datos rotos: se inicializa en una carpeta temporal y se renombra al terminar.
- **Sandbox de Nexo más estricto**: `VACUUM … INTO` en todas sus formas, `;` en la URL `sqlite://`, `fs.borrar(".")`,
  cuota de 50 MB por misión, tope de 16 conexiones abiertas, consultas SQLite interrumpibles (Detener o 20 s),
  funciones nativas (`suma`, `min`, `lista`, rangos, potencias) que respetan el límite de pasos, y listas que se
  contienen a sí mismas ya no cierran el juego.
- **Una sola regla de recompensas** en todas las pantallas: la XP se gana la primera vez; repetir da 10 monedas.
- La interfaz ya no se congela al abrir o reiniciar una misión ni tras cada ejecución (la base se prepara y se lee
  en segundo plano). Errores al abrir una misión se notifican en vez de perderse.
- Copia de seguridad SQLite fiel (`quote()`: textos como `'00123'` no se vuelven números) en **un único archivo**
  `backup_bancomax.sql` que se reescribe; incluye índices, vistas y triggers.
- Restaurar volcados MySQL con triggers/procedimientos (`DELIMITER`) funciona con los servidores incluidos.
- Etiquetas, jefes finales y el cierre de la etapa SQLite se calculan desde los datos (antes, ids escritos a mano).
- Los paquetes ya no incluyen la copia histórica del juego (`LearningContent/.../juego_csharp`).
- **`./verificar_todo.sh`**: compila y pasa en un solo comando el verificador de misiones clásicas, las pruebas de
  Nexo (y del ORM contra PostgreSQL/MySQL reales) y el verificador de todas las etapas (Scripting con PG y con MySQL).
  `./verificar_todo.sh rapido` no necesita servidores.

## Novedades 6.3 — servidores reales, `.env`, incidentes y manual

- **Manual del jugador** en `docs/` (12 capítulos) y dentro del juego: botón **📖 Manual** del menú principal.
- **Tutorial del jefe de departamento** en la primera misión de cada etapa (SQLite, PostgreSQL, Redis, MySQL,
  Scripting y sus sub-etapas 3 y 4): cómo se juega + consejos de principiante del lenguaje y del motor, con la
  guía en vivo señalando cada panel. Se ve una vez por etapa y se repite con «❓ Tutorial» / «Cómo jugar».
- **♻ Restablecer BD** en el IDE de Nexo: si un programa borra o estropea datos, la base de la misión vuelve a su
  estado inicial sin tocar tu código.
- **Scripting en servidores reales**: desde la sub-etapa 3 las misiones usan **PostgreSQL o MySQL** (botones
  🐘 PG / 🐬 MySQL de la barra, se guarda en el perfil), con una base por misión (`nexo_m<id>`) en los contenedores
  del juego. Desde la sub-etapa 4, además, **Redis real** (`REDIS_URL`). Sin contenedores, se sigue con SQLite.
- **`.env`**: módulo nuevo `entorno` (`requerir`, `obtener`, `tiene`, `claves`, `ocultar`, `cargar`); cada proyecto
  trae `.env`, `.env.ejemplo` y `.gitignore`; el linter avisa de contraseñas escritas en el código.
- **Incidentes** desde la mitad de la sub-etapa 3: 5 ciberataques (secreto filtrado, inyección en una herramienta
  interna, endpoint de depuración expuesto, IDOR, fuerza bruta contra el PIN) y eventos de empresa (cron que vacía
  una tabla, consulta que satura la CPU). Alarma de la jefa de seguridad, tráfico del ataque en la terminal y
  `logs/` para investigar.
- **Nexo**: listas y diccionarios por comprensión, `[x for x in items if x == true]`, `{k: v for k, v in d}`
  (el ternario `a if cond else b` ya existía).
- Verificador: `NEXO_MOTOR=postgres|mysql` verifica las sub-etapas 3 y 4 contra el servidor elegido.
- **Pantalla de carga en las esperas**: al abrir una misión, ejecutar SQL, conectar en la terminal, restablecer o
  cambiar de base, o arrancar contenedores, la ventana se atenúa y aparece la pantalla de carga (en pequeño) con lo
  que se está esperando y los segundos, hasta que el servidor responde.
- **Linter SQL para PostgreSQL y MySQL**: reconoce `SHOW TABLES/DATABASES/PROCESSLIST…`, `DESCRIBE`, metacomandos
  `\dt` / `\d tabla` sin `;`, `DELIMITER //` con procedimientos, `::tipo`, `ILIKE`, `REGEXP`, `GROUPING SETS`,
  particiones (`LESS THAN`) y cientos de funciones propias; ya no toma columnas como `referencia` o `limite` por
  erratas de palabras clave, y los ejemplos-fragmento de los archivadores (`WHERE …`) no salen como error.
  Barrido de comprobación: 368 SQL oficiales → 0 errores falsos.

## Novedades 6.2 — editor tipo VS Code y oficinas propias para Redis y Nexo

- **Editor inteligente** en las misiones (SQL y Redis), en el modo Banco y en el IDE de Nexo:
  - **Linter en vivo**: analiza en cada pulsación y subraya con una línea ondulada `~~~` de color según la gravedad:
    rojo = error, amarillo = aviso, azul = información y puntos grises = sugerencia.
    Pasa el ratón por encima para ver el mensaje. La barra inferior cuenta los problemas.
  - **Autocompletado fantasma**: lo que falta por escribir aparece en gris difuminado y **Tab** lo acepta; Esc lo descarta.
    En SQL sugiere tablas, columnas, alias y palabras clave (`ORD` → `ORDER BY`), en Redis comandos, claves y campos, y en Nexo variables, palabras clave y miembros de módulos (`db.con` → `db.conectar`).
  - **Colores semánticos**:
    - SQL: tablas, columnas, funciones y alias.
    - Redis: cada clave con el color de su tipo, el mismo que su caja en la cámara.
    - Nexo: cada variable según su tipo (int, float, str, bool, list, dict, función, clase, módulo; las constantes en negrita). El tooltip dice «variable saldo: int».
  - **Qué detecta**:
    - SQL: erratas de palabras clave (FORM → FROM), tablas y columnas que no existen con sugerencia, paréntesis y comillas sin cerrar, `= NULL`, UPDATE/DELETE sin WHERE, `;` olvidado y comillas dobles usadas para textos.
    - Redis: comandos desconocidos, número de argumentos, WRONGTYPE antes de ejecutar, claves inexistentes y comandos peligrosos (KEYS, FLUSHDB).
    - Nexo: errores del analizador, variables no declaradas o sin usar, constantes reasignadas y tipo anotado distinto del valor.
- **Ayuda al pasar el ratón (Nexo)**, como en VS Code con Python: tarjeta con la firma, qué hace, qué devuelve y un ejemplo.
  - Cubre funciones incorporadas (`print`, `len`…), métodos de `str`, `list` y `dict`, módulos (`fs`, `db`, `json`, `csv`, `tiempo`, `mates`, `log`, `seguridad`, `redis`, `orm`), conexiones (`c.consultar`, `c.transaccion`…), errores y palabras reservadas.
  - Nexo deduce el tipo del objeto: `let c = db.conectar(...)` hace que `c.consultar` muestre la ayuda de Conexion.
  - Las funciones y los métodos de tus clases muestran su firma y el comentario `//` que tengan encima.
  - Tras el punto, Tab completa los métodos del tipo (`partes.fil` → `filtrar`).
- **Linter de Nexo para proyectos (Forja / estilo Laravel)**:
  - Resuelve los `use` igual que el intérprete: `use app.modelos.Cuenta;` lee `app/modelos/Cuenta.nx`, y `use config.db.{CONEXION};` lee `config/db.nx`. Usa también las pestañas abiertas aunque no estén guardadas.
  - Avisa si el archivo no existe o si el módulo no define el nombre que importas.
  - En los archivos de una app Forja conoce los nombres que inyecta el framework (`Ruta`, `respuesta`, `Comando`, `Controlador`, `Modelo`, `Campo`), la herencia (`Cuenta extends Modelo` → `Cuenta.buscar`) y los parámetros `req` y `esquema`.
  - Entiende también los argumentos con nombre (`Campo.texto(unico=true)`), los campos de clase, `catch A | B as e`, el `_` del `match` y las f-strings con formato o con comillas dentro.
  - Los 347 archivos .nx de las soluciones de las misiones de Nexo no dan ningún error ni aviso.
- **Redis tiene su apartado especial**:
  - El panel «⌨ COMANDOS REDIS» muestra unos 90 comandos por grupos (claves, caducidad, strings, hashes, listas, sets, sorted sets, streams, transacciones y servidor). Los comandos de la misión salen resaltados en morado.
  - Se arrastran al editor o a la terminal; al tocarlos se abre «📘 GUÍA DEL COMANDO» (qué hace, sintaxis, ejemplo y cuidado), con botones para insertar el comando o su ejemplo.
- **Comandos de SQL en archivadores desplegables**:
  - En PostgreSQL, MySQL y SQLite, el panel «⌨ COMANDOS …» tiene todos los comandos por grupos: explorar la base (`\dt`, `\d`, `SHOW TABLES`, `DESCRIBE`…), consultar, filtrar, agrupar, unir tablas, funciones, modificar datos, estructura, índices y vistas, transacciones, usuarios y permisos, avanzado (CTE y ventanas), programar en la base y JSON.
  - Los comandos de la misión van resaltados y su archivador viene abierto. Al tocar uno se abre su guía a la derecha.
  - Redis usa los mismos archivadores.
- Al conectarse a mano en la terminal (PostgreSQL y MySQL) se recargan las tablas, el diagrama y el esquema. Antes el diagrama se quedaba vacío.
- **Oficinas propias**:
  - Redis se juega en la **cámara acorazada**: cajas de seguridad, guardias, la **jefa de la cámara**, horno de expiración y ventanilla de entrega.
  - Nexo se juega en el **centro de desarrollo**: racks de servidores, programadores con sudadera y portátil, el **jefe de desarrollo**, pantalla de salida y papelera de reciclaje.
  - Los paneles son los mismos de siempre.

## Novedades 6.1 — el back-office del banco

- **Oficina animada (estilo puzzle de oficina):** el panel superior del centro es el *back-office* de BANCOMAX.
  Cada archivador es una tabla y cada ficha una fila **real**. Al ejecutar SQL los empleados lo representan:
  `SELECT` saca fichas, las que no cumplen el `WHERE` van a la trituradora y el informe llega a la ventanilla;
  `INSERT` entra por mensajería, `UPDATE` se sella en la mesa de operaciones, `DELETE` tritura, `CREATE`/`DROP`
  montan o retiran archivadores. Controles: ▶ ⏸ ⏭ (paso a paso) ⟲ y velocidad ½×–4×.
- **El director de la sucursal** explica cada misión al abrirla (historia, lección, conceptos, objetivos) en un
  diálogo que se puede saltar, y comenta tus resultados. Botón «🎩 Director» para repetirlo.
- **Guía en vivo** («❓ Cómo jugar»): recorre la pantalla resaltando cada panel. Sale sola la primera vez.
- La misma oficina sustituye a la antigua «planta de operaciones» del modo Banco.
- Zoom de la interfaz con **Ctrl + / Ctrl − / Ctrl 0**; se adapta a pantallas pequeñas (p. ej. 1366×768).
- **Modo Banco con la misma pantalla** que Empresarial y Estudiante (dock izquierdo, oficina, editor + consola,
  dock derecho). Los bloques SQL son fichas pequeñas: se **arrastran** al editor y, al **tocarlas**, la «Guía del
  bloque» explica qué hacen, cómo se escriben, un ejemplo y el error típico.
- **Tablas y datos arrastrables**: el panel «🗂 TABLAS Y DATOS» ofrece los nombres de las tablas, sus columnas y
  valores reales como fichas para soltar en el editor, la terminal o los huecos guiados. Escribir sigue funcionando igual.
- **Visor de la tabla en tiempo real** («📋 Tabla», junto a la oficina): mientras los empleados trabajan muestra la
  tabla y qué le pasa a cada fila (cumple el WHERE, descartada, nueva, modificada con la celda resaltada, eliminada).
  Pulsar un archivador o una ficha de tabla la muestra en el visor.
- **SELECT con columnas**: si pides solo algunas columnas (`SELECT id, nombre …`) el empleado reorganiza las fichas en
  la mesa antes de entregarlas; con `SELECT *` las entrega tal cual.
- **Redis** tiene su cámara de cajas de seguridad: cada clave es una caja con su tipo (string, hash, list, set, zset,
  stream); los comandos se representan con los datos reales y el director explica cada misión.
- **IDE de Nexo** con oficina plegable: los empleados repiten el SQL que lanzó tu programa (con sus parámetros) y
  el director comenta el resultado.

## Manual del jugador

La documentación para jugar está en [`docs/`](docs/README.md): primeros pasos, cómo jugar, las etapas, consejos de
SQLite, PostgreSQL, Redis y MySQL, el lenguaje Nexo, seguridad/`.env`/incidentes, preguntas frecuentes y glosario.
Dentro del juego se abre con **📖 Manual** (menú principal).

## Requisitos

- **.NET SDK 10** para compilar (`./publicar.sh`), o la versión autocontenida en `publicado/`.
- **Docker** (o Podman con el alias `docker`) para las etapas PostgreSQL y MySQL con servidores reales.
  Sin Docker el juego usa su **sandbox propio**: SQLite en la carpeta del juego, un emulador Redis en memoria
  y un sistema de archivos virtual para Nexo.

## Pantalla de carga y entorno virtual

Al arrancar, una terminal de *boot* muestra cómo se prepara el entorno: detecta Docker, crea o arranca
los contenedores `sqlquest-pg` (PostgreSQL 16, puerto 55432), `sqlquest-mysql` (MySQL 8.4, puerto 53306)
y `sqlquest-redis` (Redis 7, puerto 56379) y espera a que acepten conexiones. Al terminar aparece una notificación.

Aislamiento: los contenedores solo escuchan en `127.0.0.1`, no montan carpetas de tu PC, tienen 512 MB y 1 CPU
como máximo y `no-new-privileges`. Las copias de seguridad que hagas en las misiones se guardan **dentro** del
contenedor (`/tmp/backups`). Desde **⚙ Entorno** puedes iniciar, detener o recrear cada servidor, forzar el
sandbox propio o abrir todas las etapas (modo profesor). Credenciales del laboratorio: `sqlquest` / `sqlquest`, base `sqlquest_lab`
(MySQL: usuario `root`).

## Carrera por etapas

| Etapa | Contenido | Misiones |
|---|---|---|
| 1 · SQLite | Los modos clásicos Guiado / Empresa / Banco (sin cambios) | 48 |
| 2 · PostgreSQL | psql, esquemas, tipos, JSONB, texto completo, PL/pgSQL, RLS, particiones, pg_dump, restauración, caídas | ver `Data/Etapas/postgres.json` |
| 3 · Redis | caché, sesiones, colas, rankings, rate limiting, locks, streams, persistencia | 3 tutoriales · 20 principales · 7 desafíos |
| 4 · MySQL | InnoDB, JSON, procedimientos, eventos, usuarios, mysqldump, recuperación | ver `Data/Etapas/mysql.json` |
| 5 · Scripting (Nexo) | 4 sub-etapas: scripts y persistencia · apps y framework Forja · ORM · la web del banco | ver `Data/Etapas/scripting.json` |

- Una etapa se abre al completar las misiones principales de la anterior.
- Cada etapa tiene **Campaña**, **Estudiante** (huecos guiados), **Empresarial** (rejugar en SQL libre) y **Desafíos**.
- Las **3 primeras misiones** de cada etapa obligan a **conectarse a mano** desde la terminal del juego
  (`psql -h 127.0.0.1 -p 55432 -U sqlquest -d sqlquest_lab`, `mysql -h 127.0.0.1 -P 53306 -u root -p sqlquest_lab`,
  `redis-cli -h 127.0.0.1 -p 56379 -n 1`); después la conexión es automática.

## Zona de misión (estilo IDE de bases de datos)

- **Barra superior** con etapa, modo, estado de la conexión, XP, monedas, pistas y solución.
- **Paneles desplegables** a la izquierda: ticket, objetivos, *planta de operaciones* (el personaje se mueve entre
  Editor, Terminal, Servidor y Auditoría según lo que haces) y herramientas.
- **Pestañas centrales**: editor o pasos guiados, **Diagrama** (visor de esquema 2D desplazable tipo nodos:
  tablas con PK/FK, tipos y datos de muestra, enlaces entre tablas, zoom, minimapa; doble clic consulta la tabla),
  Datos, **Clase** (lección de la misión basada en los apuntes) y **Uso real** (el mismo trabajo en Python/PHP/Node).
- **Terminal** real con `psql`/`mysql`/`redis-cli`, metacomandos (`\dt`, `\d`, `\du`…), `pg_dump`, `pg_restore`,
  `mysqldump`, `docker start|stop|restart|logs` (solo sobre los contenedores del juego) y `ayuda`.
- **Ayuda interactiva** a la derecha: preguntas libres que se responden con los apuntes `.md` del curso,
  las clases de las misiones y la documentación de bloques; además, preguntas frecuentes por misión.
- **Menú de pausa** con `Esc`; `Ctrl+Enter`/`F5` ejecuta.

El IDE de bloques del modo Banco adopta la misma estética, muestra el diagrama 2D en el diseñador de esquema
y documenta cada bloque (sintaxis, explicación, ejemplo y advertencias) al pasar el ratón.

## Verificación de contenido

```bash
dotnet run --project SQLQuest.Verificador -- SQLQuest/Data/Etapas/postgres.json   # PostgreSQL real
python3 verificar_misiones.py                                                    # campaña clásica (SQLite)
```
El verificador ejecuta, para cada misión, el escenario, comprueba que sin hacer nada no se cumple,
ejecuta los comandos de consola y la solución, valida los objetivos, el modo Estudiante y la conexión manual.

---

# SQLQuest 5.2 — Guía visual y paneles acoplables del IDE Banco

Esta revisión incorpora dentro del juego la documentación del curso de Bases de Datos como una guía visual por módulos (00–08). Incluye metodología de estudio, mapas de conceptos, objetivos, prácticas y acceso desde la interfaz a los apuntes y tareas originales. La guía se puede abrir desde el menú principal, el IDE Banco y las misiones Guiado/Empresa; al volver, se recupera la pantalla anterior sin cerrar el laboratorio activo.

Videojuego educativo en **C# + Avalonia UI 11**. SQLQuest enseña SQL y tareas reales de administración de bases de datos mediante tres modos. El modo Banco utiliza una mecánica de bloques plug-and-play inspirada en los rompecabezas de automatización, pero cada bloque contiene una sentencia SQL real que se ejecuta en el motor de datos asignado a la misión.

## Guía visual de estudio integrada

La pantalla **Guía visual del curso** sigue el temario que acompaña al proyecto y conserva el orden original:

| Módulo | Tema | Enfoque |
| --- | --- | --- |
| 00 | Instalación y motores | SGBD, relacional/NoSQL y verificación de motores |
| 01 | Fundamentos SQL | Tablas, PK, tipos, SELECT, WHERE, orden, CRUD y restricciones |
| 02 | SQL intermedio | JOIN, agregaciones, subconsultas, UNION, vistas y transacciones |
| 03 | Diseño y normalización | Claves, relaciones, anomalías, 1FN/2FN/3FN, índices y diagramas ER |
| 04 | ORM con Python | SQLAlchemy 2.x, modelos, sesiones, CRUD y relaciones |
| 05 | PDO y Eloquent | Acceso desde PHP, consultas preparadas, ORM y API REST |
| 06 | Seguridad SQL | Inyección, parametrización, listas blancas, privilegios y hashes |
| 07 | MongoDB y Redis | Documentos, agregaciones, caché, TTL y sorted sets |
| 08 | Proyecto BANCOMAX | 12 retos de SQL, transacciones, índices, ORM y API segura |

Cada módulo muestra objetivo, ruta conceptual, conceptos clave, actividades prácticas, un ejemplo y su relación con SQLQuest. Los botones **Leer teoría completa** y **Abrir tareas originales** cargan dentro del juego los README, tareas o enunciado entregados con el curso. La guía propone esta metodología: teoría → ejemplo ejecutable → tareas → comparación con soluciones/verificadores → proyecto BANCOMAX.

El material original se incluye en `LearningContent/curso-bases-de-datos/`. No se modifica ni se sustituye por un temario genérico. En el módulo 08, el botón de tareas abre `enunciado.md`, que contiene los 12 retos del proyecto final.


## Paneles acoplables del IDE Banco (5.2)

El espacio de trabajo del modo Banco incorpora gestión de paneles, al estilo de un IDE:

- **Redimensionar:** arrastra las barras divisorias entre bandeja, zona central, inspector, supervisor, editor, esquema y planta de operaciones.
- **Minimizar o cerrar:** usa `–` o `×` en el encabezado del panel. El área se libera y el panel puede abrirse de nuevo desde la barra superior **PANELES**.
- **Maximizar:** pulsa `□` en el encabezado para llevar ese panel al área de trabajo completa.
- **Restaurar:** pulsa **Restaurar acoplamiento** para devolver un panel maximizado a su posición anterior; **Restaurar diseño** vuelve a abrir todos los paneles y recupera las proporciones iniciales.
- **Reabrir:** los botones Bloques, Supervisor, Editor SQL, Esquema, Operaciones e Inspector en la barra superior sirven para volver a mostrar paneles minimizados o cerrados.

La distribución de paneles se aplica al IDE del modo Banco. No altera el SQL escrito, las misiones ni la base de datos del laboratorio.

## Los tres modos

### 1. Modo Guiado — aprender SQL paso a paso

Completa huecos dentro de SQL auténtico. Cada paso explica el concepto, ejecuta la consulta y permite inspeccionar las tablas y los resultados. Cubre fundamentos como `CREATE TABLE`, `INSERT`, `SELECT`, `WHERE`, `ORDER BY`, `JOIN`, agregaciones, actualizaciones y transacciones.

### 2. Modo Empresa — laboratorio SQL libre

Escribe SQL directamente en el editor y trabaja sobre una base de datos aislada. Incluye ejecución de scripts, comprobación automática de objetivos, explorador de tablas, carga CSV, backups y restauración.

### 3. Modo Banco — SQL plug-and-play y carrera DBA

Esta es la campaña de bloques. Cada encargo empieza con una charla del supervisor que explica la incidencia y el resultado esperado. El jugador **arrastra fragmentos SQL pequeños** desde la bandeja hasta el editor, o usa el botón `+` para insertarlos. El código se forma en el editor y el jugador escribe por su cuenta los nombres de tablas, columnas, alias y valores: esos identificadores nunca vienen resueltos en la bandeja.

Mientras se escribe, el diseñador de esquema dibuja tarjetas por tabla con sus columnas, marca las tablas entregadas frente a las que están pendientes de crear y muestra las relaciones `FOREIGN KEY`/`REFERENCES` que detecta. Todo esto aparece antes de ejecutar. Al iniciar, el empleado animado cambia de puesto y tarea según lo que hace el SQL: dibuja tablas, escribe registros, relaciona datos, trabaja con índices y pasa la operación a auditoría. Se puede ejecutar toda la secuencia o avanzar sentencia por sentencia. La evaluación consulta la base de datos real de la misión.

La campaña tiene **22 misiones principales y 12 contratos aleatorios**. En cada encargo hay una paleta limitada de comandos; los niveles de especialización y el examen final abren más fragmentos, hasta llegar al catálogo completo.

- **Misiones 1–6 (SQLite):** lectura de clientes, filtros de riesgo, ranking de saldos, altas, bloqueo de cuentas y depuración de tarjetas.
- **Misiones 7–14 (SQLite):** creación de tablas y restricciones, `INNER JOIN`, `LEFT JOIN`, agregaciones, subconsultas, `UNION`, vistas, normalización y transferencias transaccionales. Algunas misiones entregan un esquema preparado; otras exigen construirlo desde cero.
- **Misiones 15–22 (PostgreSQL):** informes SQL, índices e `EXPLAIN ANALYZE`, triggers y PL/pgSQL, seguridad por filas (RLS), cargas idempotentes, `SAVEPOINT`/recuperación, integridad relacional y reconstrucción completa de BANCOMAX con CTE, funciones de ventana y vistas materializadas.
- **12 contratos PostgreSQL:** `ON CONFLICT`, alertas de saldo, idempotencia de transferencias, `JSONB`, `GROUPING SETS`, intervalos de fechas, agregados `FILTER`, `RETURNING`, integridad de cheques, analítica de riesgo, particionamiento y control de calidad de lotes.

Los casos son simulaciones educativas. No se conectan a sistemas bancarios reales.

## Configurar PostgreSQL para las misiones DBA

Las primeras 14 misiones bancarias funcionan localmente con SQLite y no requieren servidor externo. Las misiones 15–22 y los 12 contratos requieren **un servidor PostgreSQL** y una base de laboratorio dedicada. El proyecto no crea ni modifica bases de datos de producción.

**Ya no hace falta instalar ni configurar PostgreSQL.** Desde la 6.0 el juego usa **solo su propio contenedor**
`sqlquest-pg` (puerto 55432, base `sqlquest_lab`), que crea y arranca él mismo con Docker/Podman.
Nunca se conecta a un PostgreSQL local fuera del contenedor, aunque exista la variable `SQLQUEST_POSTGRES`
(se ignora a propósito para no tocar tus bases reales).

- Las misiones bancarias PostgreSQL se ejecutan con el rol **`sqlquest_app`** (sin `SUPERUSER` ni `BYPASSRLS`),
  que el juego crea dentro del contenedor; así la misión de seguridad por filas (RLS) funciona de verdad.
- Las misiones crean y eliminan únicamente sus esquemas reservados `bank_m115` a `bank_m134`.

Si PostgreSQL no está configurado, las misiones avanzadas muestran instrucciones de conexión en la pantalla y las misiones SQLite continúan disponibles. Cada misión PostgreSQL crea su propio esquema aislado con `search_path`; al reiniciar la misión se elimina y se reconstruye solo ese esquema.

El controlador utilizado es **Npgsql 11.0.0**, compatible con .NET 10 según su ficha de NuGet. Referencia: https://www.nuget.org/packages/Npgsql

## Instalación y ejecución

Requisitos: SDK de .NET 10 y acceso a NuGet para descargar Avalonia, Microsoft.Data.Sqlite y Npgsql.

```bash
cd juego_csharp
./jugar.sh
# o
 dotnet run --project SQLQuest
```

Para publicar en Windows:

```powershell
dotnet publish SQLQuest/SQLQuest.csproj -c Release -r win-x64 --self-contained true -o publicado\win-x64
```

## Datos guardados

El perfil se guarda como `perfil.json` y las bases SQLite de las misiones se guardan en la carpeta de datos de SQLQuest, dentro de `bases/`. Los laboratorios PostgreSQL viven en la base dedicada que configures y usan esquemas `bank_m115`–`bank_m134`.

## Verificación disponible sin .NET

En esta revisión se validaron los archivos XAML y el proyecto `.csproj` como XML, se comprobó la presencia de los nueve módulos y sus README/tareas originales, y se volvió a ejecutar el verificador de misiones SQLite. También se revisó la estructura de los paneles acoplables y los controladores de eventos. No se pudo compilar el proyecto en el entorno de preparación porque no dispone del SDK de .NET 10; confirma la compilación en tu equipo con `bash publicar.sh`.

```bash
python3 verificar_misiones.py
```

El script reproduce y verifica las 28 misiones que usan SQLite, incluyendo la secuencia SQL oficial de la campaña Banco y los pasos de los modos clásicos. Para las 20 misiones PostgreSQL comprueba la estructura del contenido, la distribución de las campañas y que cada caso declara su motor, esquema y objetivo; **no ejecuta PostgreSQL**, porque para eso se necesita un servidor PostgreSQL configurado. La validación completa de esas misiones debe hacerse contra el servidor real.

## Estructura del proyecto

```text
juego_csharp/
├── jugar.sh / publicar.sh / verificar_misiones.py
├── SQLQuest.sln
└── SQLQuest/
    ├── Data/Missions.json
    ├── Views/GuideView.axaml        # Guía visual de estudio del curso
    ├── ViewModels/GuideViewModel.cs # Módulos 00–08 y visor de apuntes/tareas
    ├── Models/                 # Misiones, objetivos, perfil y rangos
    ├── Services/
    │   ├── IMotorSql.cs        # Contrato común
    │   ├── MotorSql.cs         # SQLite
    │   ├── MotorPostgres.cs    # PostgreSQL mediante Npgsql
    │   ├── MotorFactory.cs     # Selección de motor por misión
    │   └── SqlScriptSplitter.cs# Separador SQL con soporte dollar-quoted
    ├── ViewModels/             # Flujos de los tres modos
    └── Views/                  # Pantallas, guía visual y tablero Banco
├── LearningContent/curso-bases-de-datos/  # Documentación, tareas, ejemplos y prácticas del curso
```
