# Historial de versiones

Todas las versiones de **SQLQuest** — © 2026 Florat Estudios · Brayan Garcias.

## [Sin publicar]

### Añadido
- 🤖 **CI/CD en GitHub Actions**: cada push compila y pasa las pruebas; cada push a `main` publica una Release
  nueva con los paquetes de Linux y Windows y la versión siguiente (parche, o `[menor]`/`[mayor]` en el commit).
  `descargar_servidores.sh` baja los servidores portables de sus webs oficiales y comprueba su SHA-256.

## [6.5.0] — 2026-12-09

### Añadido
- 🔐 **Contraseña de los servidores propia de cada instalación**: en el primer arranque el juego pide una
  contraseña para PostgreSQL/MySQL (se guarda solo en `servidores.json`, legible solo por el usuario). Las
  instalaciones anteriores conservan `sqlquest`. Las misiones usan el marcador `{{CLAVE}}`.
- 📘 Guía visual: nueva clase de introducción **«¿Qué es una base de datos?»** (datos e información, SGBD,
  modelo relacional, SQL, ACID y familias NoSQL), con su teoría en `LearningContent/`.
- Editor de Nexo: dentro de las llaves de un f-string (`f"…"` y `F"…"`) hay colores, ayuda y autocompletado; los
  tipos de cadenas de llamadas con lambdas (`filtrar(…).ordenar(…)`), rebanadas y comprensiones son correctos.
- Editor de Nexo: **lista de autocompletado** al escribir «.» (↑/↓ para elegir, Tab para aceptar) con los métodos
  reales del tipo: variables anotadas (`let ruta:str`), cadenas de llamadas (también en varias líneas), literales,
  módulos (`db.`, `fs.`), `self.` y clases propias con herencia, parámetros de lambdas y llaves de f-strings.

- 📋 **Todo el texto se puede copiar**: historia, tarea, objetivos, clase, guía, manual y terminal se seleccionan
  con el ratón (Ctrl+C), y la terminal, la clase, la guía y el manual tienen un botón «📋 Copiar» que copia todo.
- 💡 **Pista y Solución salen en un globo** junto a su botón, con el texto seleccionable y «📋 Copiar». La
  solución trae además **«⇄ Usar en mi código»** (pide confirmar): pone la solución en el editor, rellena los
  huecos del modo guiado o, en Nexo, escribe los archivos de la solución. Volver a pulsar el botón reabre gratis
  lo ya comprado.

- 🗂 **Archivadores de comandos mucho más completos**: PostgreSQL pasa de ~95 a 244 fichas, MySQL de ~85 a 219
  y SQLite a 121. Nuevos archivadores **Tipos de datos**, **Fechas y horas** y **Terminal y copias** (psql,
  pg_dump, pg_restore, mysqldump…), y fichas de funciones de texto y de ventana (RANK, LAG, LEAD…), secuencias,
  particiones, índices GIN/FULLTEXT, VACUUM, PL/pgSQL (DECLARE, RAISE, NEW/OLD, TG_OP…), handlers y SIGNAL de
  MySQL, seguridad de cuentas, JSON y todo lo demás que usan las misiones y no tenía ficha.
- Terminal de PostgreSQL: nuevos `\x` (vista expandida), `\c`, `\dp` (permisos), `\ds` (secuencias), `\dT`
  (tipos/ENUM) y `\dx` (extensiones); antes `\x`, `\c` y `\dp` salían en la ayuda pero daban «invalid command».
  MySQL: `SELECT … \G` muestra el resultado en vertical.

### Cambiado
- ✅ **Las comprobaciones no exigen tildes**: «Limites actualizados: 3» vale por «Límites actualizados: 3». Da igual
  escribir tildes, ñ, ü, ¿ ¡, comillas tipográficas o guiones largos (teclados en inglés), en la salida de los
  programas, los archivos, las respuestas HTTP y los resultados SQL. Los números y las palabras siguen contando.
- 🏆 **Dos tipos de XP que no se mezclan**: la XP de **campaña** abre las etapas; la XP de **entrenamiento**
  (Estudiante y Empresarial, por etapa y por sub-etapa en Scripting) abre los **⚔ Retos** de esa etapa. Superar un
  reto da XP de campaña y completar todos los de una etapa abre la siguiente. Cada modo de entrenamiento premia la
  primera vez por separado. Los perfiles anteriores se migran solos (toda su XP pasa a ser de campaña).
- La etapa **SQLite usa la misma pantalla que las demás**: Campaña = Banco plug-and-play, Estudiante/Empresarial =
  misiones clásicas, Retos = los 12 contratos.
- 🎵 Los paquetes se publican **sin música** (su licencia no permite redistribuirla): cada jugador pone sus
  `.mp3` en `Musica/` (ver `Musica/LEEME.txt`). Los MP3 locales tampoco se suben al repositorio.

### Seguridad
- Los programas Nexo se conectan a PostgreSQL y MySQL con un usuario sin privilegios (`sqlquest_nexo`) en vez del
  administrador: con los servidores incluidos, un script podía ejecutar comandos en el equipo
  (`COPY … TO PROGRAM`), leer archivos (`pg_read_file`) o escribirlos (`INTO OUTFILE`). Nexo rechaza cualquier
  otro usuario aunque se escriba la URL a mano. Las bases `nexo_m*` y los `.env` de partidas anteriores se
  migran solos al abrir el proyecto.
- El límite de bases adjuntas de SQLite (la barrera real contra `ATTACH` / `VACUUM INTO`) se aplica también a la
  conexión principal que inyecta el anfitrión.
- MySQL incluido: la clave de root se fija durante la inicialización (`--init-file`); antes quedaba sin contraseña
  desde que el servidor escuchaba hasta el primer `ALTER USER`.
- Sandbox de Nexo: `csv.escribir` respeta el tamaño máximo y la cuota; las bases SQLite no crecen más de 50 MB;
  la cuota cuenta bytes UTF-8; `unir()`, `reemplazar()` y `número + texto` tienen el tope de tamaño de texto; las
  rutas que pasan por un enlace simbólico (también roto) se rechazan.

### Corregido
- Modo Banco: salir con el programa en marcha dejaba un bucle ejecutándose para siempre en segundo plano.
- Misiones: una excepción tras ejecutar ya no deja la misión bloqueada; la terminal, ver tabla, verificar, cargar
  lote y copia esperan a que termine la operación en curso (antes podían usar la misma conexión a la vez).
- SQLite: `CREATE TRIGGER … BEGIN …; END` ya no se parte en los `;` internos; `INSERT/UPDATE/DELETE … RETURNING`
  y `EXPLAIN` devuelven sus filas.
- MySQL: `#` es comentario de línea; un `DELIMITER` propio no corta dentro de textos; el DDL cierra la transacción
  (commit implícito) y el juego ya no pide un `COMMIT` que ya ocurrió.
- Fechas: un `DATE` de PostgreSQL sale `2026-12-01` (no `… 00:00:00`) y un `DATETIME` de MySQL a medianoche
  conserva la hora.
- Redis real: tras un timeout la conexión se descarta y se reabre (antes las respuestas quedaban desfasadas);
  `BRPOP`, `BLPOP`, `XREAD BLOCK`… esperan lo que indica el comando.
- Copia y listados SQLite: las tablas que empiezan por `sqlite` + otro carácter (`sqlite1`) ya no se omiten.
- Perfil: guardar después de recuperar `perfil.json` desde `.bak` ya no pisa la copia buena.
- Laboratorio Nexo: no se puede ejecutar mientras se cambia de motor.
- Las listas con desplazamiento ya no esconden el final: el margen interior de los paneles se comía el último
  trozo (12–24 px) del panel de misión/clase, la terminal y el resto de paneles.
- Terminal de PostgreSQL/MySQL: el comando de conexión y la contraseña salen solos en su línea, y pegar una
  línea copiada con «Escribe:», «$ » o el prompt (`jugador@bancomax:~$`, `mysql>`, `sqlquest_lab=#`) ya funciona.
  La contraseña ya no falla por espacios copiados de más.
- IDE de Nexo: pulsar «Solución» otra vez ya no vuelve a cobrar; reabre la solución comprada.
- La ventana ya no se congela con servidores lentos: abrir/reiniciar la misión, comprobar objetivos, «ver tabla»
  y cargar el lote CSV leen la base en segundo plano.
- Borrar archivos desde Nexo devuelve el espacio a la cuota de la carpeta.
- Fugas menores: los manejadores de los controles de cada pantalla se quitan con la vista y el IDE de Nexo
  libera los `CancellationTokenSource` de cada ejecución.
- `verificar_todo.sh` ejecutaba un binario viejo de `Nexo.Pruebas`: las pruebas y el verificador no estaban en
  `SQLQuest.sln` y no se recompilaban.

## [6.4.0] — 2026-12-08

### Añadido
- 🧪 **Laboratorio**: modo libre sin misiones. Base de datos (SQLite por defecto, PostgreSQL o MySQL desde un
  desplegable) o Nexo con todas las librerías y Forja desbloqueadas, terminal de Forja (`forja migrar`,
  `GET /notas`, `POST /notas {...}`) y persistencia opcional entre sesiones.
- Créditos dentro del juego (`> creditos()`, capítulo 13 del manual) y enlace al portafolio del creador.
- Licencia PolyForm Noncommercial 1.0.0, avisos de terceros y carpeta `licencias/` en cada paquete.
- Paquetes listos para itch.io (`.itch.toml`) y página web de presentación (`web/`).

### Corregido
- Guardado atómico del perfil con una única copia de seguridad (`.bak`); recuperación automática si se corrompe.
- Arranque de los servidores incluidos tras una primera inicialización interrumpida.
- Cierre del juego sin bloqueos con PostgreSQL/MySQL en marcha (de 25 s a ~2 s).
- Restauración de volcados de MySQL con triggers y procedimientos (`DELIMITER`).
- `DROP/CREATE DATABASE` en PostgreSQL con discos lentos ya no se corta a los 30 s.
- Límites de seguridad del intérprete Nexo (recursión, conexiones, cuota de disco, consultas eternas).

## [6.3.0]
- Servidores reales portables, `.env`, incidentes de seguridad y manual del jugador.

## [6.2.0]
- Editor tipo VS Code y oficinas propias para Redis y Nexo.

## [6.1.0]
- El back-office del banco.

## [6.0.0]
- Carrera DBA por etapas (SQLite → PostgreSQL → Redis → MySQL → Scripting), entorno virtual e IDE.
