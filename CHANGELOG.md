# Historial de versiones

Todas las versiones de **SQLQuest** — © 2026 Florat Estudios · Brayan Garcias.

## [Sin publicar]

### Añadido
- 🖼️ **Plantillas HTML en Forja**. Hasta ahora una página había que montarla a mano en un texto con
  `respuesta.html("<h1>" + nombre + "</h1>")`, y un nombre con `<script>` se ejecutaba en el navegador. Ahora las
  páginas van en `vistas/*.html` y se pintan con `respuesta.vista("clientes/indice", {"clientes": …})`: `{{ valor }}`
  escapa el HTML por defecto (el XSS deja de colarse), `{{ valor | crudo }}` no escapa, y hay `{% if %}`, `{% for %}`
  (con `bucle.indice`, `bucle.ultimo`…), `{% extiende "base.html" %}` con `{% bloque %}`, `{% incluye %}`, `{% let %}`
  y filtros como `moneda` (1.234,50 €), `fecha` («14 de diciembre de 2026»), `mayus`, `json`, `truncar`… Si algo
  falla, el error dice la plantilla y la línea.
- 📁 **Archivos estáticos**: lo que pongas en `publico/` (css, js, imágenes) se sirve con su tipo, por ejemplo
  `publico/css/app.css` en `/css/app.css`. El `.env`, las bases de datos, el código y `config/` nunca se sirven,
  aunque alguien pida `/../.env`.
- 🌐 **Tu web, de verdad**: el botón **🌐 Web** de las misiones web y del laboratorio arranca tu app en un servidor
  HTTP real, solo en tu equipo, y abre la página en tu navegador. Antes solo se podía ver la app a través del
  simulador del juego. Guardas, recargas y ves el cambio; si algo falla, el navegador enseña el error con su archivo
  y su línea. El servidor se para al salir de la misión.
- 🧭 **Navegador dentro del juego**. El botón **🧭 Navegador** de las misiones web cambia la oficina por un navegador
  de verdad (Chromium, incluido en el paquete: no hay que instalar nada) con tu web, su CSS y su JavaScript
  funcionando. Tiene barra de dirección, atrás/adelante, recargar y DevTools; se recarga solo al guardar o al
  ejecutar, y los `console.log`, avisos y errores de JavaScript de la página salen en la terminal. Solo navega por
  tu servidor local: cualquier otra web, ventana emergente o script externo se bloquea y se avisa. **🏢 Oficina**
  vuelve a la oficina y «↗» abre la misma página en tu navegador de siempre.
- ⌨️ **Consola de peticiones en todas las misiones web** (antes solo existía en el laboratorio): `GET /clientes`,
  `POST /clientes {"nombre": "Ana"} -H "X-Rol: admin"`, `curl -X POST /login -d "usuario=ana&clave=1234"`, `--ip`
  para hacerse pasar por otro cliente, ↑/↓ para el historial y `ayuda`. Enseña el estado, las cabeceras, el cuerpo
  (el JSON con sangría), el tiempo y cuántas consultas SQL hizo. Habla con la misma app que ve el navegador, y la
  pestaña TRÁFICO HTTP apunta todas las peticiones.
- 🧭 **El editor entiende las plantillas**: colorea el HTML y las partes `{{ }}`/`{% %}`, marca los errores con su
  línea mientras escribes, avisa de cada `| crudo` (riesgo de XSS) y de `{% incluye %}`/`{% extiende %}` a plantillas
  que no existen, y autocompleta los filtros tras `|` y las etiquetas tras `{%`. En el código Nexo,
  `respuesta.vista("x")` avisa si la plantilla `vistas/x.html` no existe.
- Objetivo de misión nuevo, `pagina`, que comprueba el HTML de una ruta: qué textos están y cuáles no, y cuántos
  elementos casan con un selector sencillo (`table#clientes tr.fila`). Lo entienden el juego y el verificador.
- 👥 **Trabajo en equipo: git, despliegues y producción**. Las misiones de desarrollador web ya no se limitan a tu
  carpeta: el proyecto es un repositorio con la historia de tus compañeros, y lo que ven los clientes es
  **producción**, que solo cambia cuando despliegas. Desde la consola de Forja: `git status`, `diff`, `add`,
  `commit`, `log`, `show`, `revert`, `reset`, `pull` y `push` (simulados: no hace falta tener git instalado), y
  `forja desplegar` / `forja rollback`. Un despliegue con código roto **tumba el servicio**: indicador 🔴 CAÍDA en la
  barra, usuarios que reciben errores y un contador de caída hasta que lo arreglas o vuelves atrás. Con
  `GET /ruta --prod` pruebas producción en vez de tu copia local.
- 🖥️ **Consola de servidor**: `servidor estado`, `servidor logs [-f]`, `servidor reiniciar`, `servidor config`,
  `servidor metricas`, `firewall bloquear <ip>`, `secretos rotar <CLAVE>` y `cache limpiar`. Los usuarios simulados
  visitan producción cada pocos segundos (👥 en TRÁFICO HTTP).
- 📨 **Tickets**: la pestaña MISIÓN enseña quién pide el trabajo (gerencia, soporte, seguridad…), con prioridad y
  cuenta atrás. Cerrar la misión dentro de plazo da un 10 % más de XP.
- Tres misiones nuevas al final de la sub-etapa 4: tu primer commit llega a producción, el commit de un compañero
  tumba la web (rollback + `git revert`) y un ataque de fuerza bruta con la clave secreta subida al repositorio
  (firewall, rotar el secreto y sacar `.env` del repositorio).
- 🏦 **La web de BANCOMAX, de principio a fin**. La segunda mitad de la sub-etapa 3 es ahora un proyecto que dura toda la
  campaña, la web pública del banco, construida ticket a ticket en la misma carpeta, con el mismo repositorio y el
  mismo servidor de producción:
  - portada y hoja de estilos;
  - catálogo con migración y semilla;
  - formulario de contacto con validación y sin XSS;
  - API JSON para la app móvil;
  - simulador de préstamos;
  - zona interna protegida con la clave del `.env`;
  - un incidente y el desafío de lanzamiento.
- 🛠️ **Sub-etapa 4: ingeniero de software sobre la web fija**. Todas sus misiones trabajan sobre la web de BANCOMAX que
  construiste, cada una con su ticket (quién lo pide, prioridad y plazo), commits de tus compañeros que llegan con
  `git pull` (uno de cada tres no carga y, si lo despliegas sin mirar, tumba producción) y el objetivo de dejar tu
  arreglo subido y desplegado. Al pasar de un ticket al siguiente tu trabajo no se pierde: se fusiona con el código del
  ticket como haría `git merge`, y si chocáis, tu versión queda en la historia. Dos tickets nuevos de páginas: la landing
  de la campaña de primavera y el buscador de oficinas (con una inyección SQL y un XSS que arreglar).
- 🧩 **Plantillas desde la sub-etapa 2**: tres misiones nuevas (la primera página con `respuesta.vista`, el XSS de
  `| crudo` y la plantilla base con el CSS en `publico/`).
- La web con Forja y Redis (las dos primeras misiones de la antigua sub-etapa 4) pasan a la mitad de la sub-etapa 3: a
  mitad de la 3 ya has visto scripting, Forja, PostgreSQL/MySQL desde Nexo y Redis. Tu progreso se conserva: las
  misiones mantienen su número y las que ya tenías completadas siguen completadas.
- 🧭 **El editor de Nexo conoce la «t» de las migraciones**. En `esquema.crear("tarjetas", fn(t) { … })` la `t` es
  ahora un `Plano`: al escribir `t.` salen sus métodos (`id`, `texto`, `entero`, `decimal`, `booleano`, `fecha`,
  `foranea`, `marcas_tiempo`) con su ayuda, y tras `t.texto("email").` salen los de la columna (`nulo`, `unico`,
  `defecto`). Antes la `t` era «tipo dinámico»: ni ayuda ni autocompletado, y no había forma de saber qué se podía
  hacer con ella.
- El editor también sabe qué son otros valores que Nexo rellena solo, se llamen como se llamen: el parámetro de
  `Ruta.get("/x", fn(r) => …)` (una `Solicitud`), el de `c.transaccion(fn(cx) { … })` (la `Conexion`), el
  `esquema` de `fn subir(self, e)` en una migración, `fn manejar(self, req, siguiente)` de un middleware y los
  `args` de `fn manejar(self, args)` de un comando (lista de textos).
- Ayuda y autocompletado para lo que faltaba en el editor: el módulo `entorno` (`requerir`, `obtener`, `ocultar`…),
  las clases `Sentencia`, `Redis`, `Respuesta` (y `con_cabecera`), `Consulta` y `Middleware`, `Ruta.patch`,
  `Ruta.borrar`, `Ruta.lista`, `mates.E`, `orm.conexion`, `orm.limpiar_sql`, `Campo.real` y los alias de Redis
  (`del`, `exists`, `expire`, `keys`, `flushdb`). Una prueba nueva comprueba que todo lo que existe en el intérprete
  tiene su ayuda en el editor, para que no vuelva a quedarse nada fuera.
- 🌐 **Red de retos** (sub-etapa 4 de Scripting). Hasta ahora, terminada la web de BANCOMAX solo quedaban sus
  tickets. Ahora, en cuanto llegas a la sub-etapa 4, aparece el botón **🌐 Red de retos** junto a las pestañas de la
  etapa: un esquema de red con tu PC en el centro latiendo en verde y **15 servidores** de empresas de ficción
  (Farmacias Lumen, Hotel Brisa Marina, Biblioteca Municipal Alcor, Clínica Veterinaria Huellas, Mercado Verde y sus
  proveedores, vecinos y socios). Los cinco de alrededor tienen conexión desde el principio (enlace verde, con
  paquetes viajando); cada uno abre dos servidores más cuando completas 5 de sus misiones (hasta entonces, enlace rojo
  discontinuo y «sin conexión»).
- Cada servidor es una web distinta, con su propio repositorio, su producción y su equipo, y **10 misiones** de
  dificultad creciente (de ★ a ★★★★★): una web que no arranca, una página que falta, XSS, inyección SQL u `ORDER BY`
  inyectable, una ruta de depuración que enseña la clave secreta, fuerza bruta contra el login, clientes que ven datos
  de otros, altas sin validar, un compañero que tumba producción y un desafío final en el que hay que integrar el
  trabajo de los demás. **150 misiones** en total, todas comprobadas con el verificador. Al terminar una, «Volver al
  mapa de red» te deja en el mismo servidor.
- 🚨 **Eventos en vivo**. Antes los ciberataques y las caídas solo existían como misiones fijas. Ahora, mientras
  trabajas en una misión con producción de la sub-etapa 4 o de la red de retos, puede saltar una **alarma en
  cualquier momento**: un escáner buscando archivos olvidados, fuerza bruta contra el login, una avalancha de
  peticiones que acaba tumbando el servidor, el proceso colgado, el disco lleno de registros, una clave secreta
  filtrada o una botnet contra el login. Suena una alarma y aparece una franja roja con el **nivel de amenaza**
  (BAJO, MEDIO, ALTO, CRÍTICO), la **dificultad de la solución** (★ a ★★★★★), los pasos que faltan (se marcan solos),
  el tiempo, los clientes afectados y tu **reputación**. Se resuelven desde la consola (`firewall`, `secretos rotar`,
  `servidor reiniciar`, `servidor logs rotar`…) y, la botnet, con código: un límite de intentos desplegado.
  Resolverlos da monedas; tardar o dejarlos pasar baja la reputación. Con un evento abierto el ticket no se cierra.
  Nunca saltan en tutoriales, ni en misiones que ya son un incidente, ni en el primer minuto; como mucho dos por
  misión. Con `simulacro <tipo>` puedes practicar cualquiera cuando quieras, sin coste.
- Consola del servidor: `servidor disco` (espacio libre) y `servidor logs rotar` (archiva los registros antiguos).

### Corregido
- **🌐 Web no abría tu navegador**. El botón decía «Abriendo http://127.0.0.1:… en tu navegador» pero no pasaba
  nada, y el «↗» del navegador del juego tampoco: solo se dejaban abrir direcciones `https://` y tu web local es
  `http://`. Ahora tu página se abre en tu navegador de siempre (solo las de tu propio equipo); si no hay navegador
  que la abra, la terminal te da la dirección para copiarla.
- Tras `Ruta.get(…).` el editor ofrecía `get`, `post`… como si fuera la clase `Ruta`; ahora ofrece lo que tiene la
  ruta creada (`.middleware(…)`), y la ayuda de `Ruta.middleware` explica que, escrito así, es global.

## [6.5.1] — 2026-12-11

### Añadido
- 🤖 **CI/CD en GitHub Actions**: cada push compila y pasa las pruebas; cada push a `main` publica una Release
  nueva con los paquetes de Linux y Windows y la versión siguiente (parche, o `[menor]`/`[mayor]` en el commit).
  `descargar_servidores.sh` baja los servidores portables de sus webs oficiales y comprueba su SHA-256.
- 🧭 **Linter de Nexo: tipos en clases, ámbitos y llamadas**. Avisa antes de ejecutar de lo mismo que comprueba el
  intérprete:
  - campos de clase con tipo (`saldo: float = 0;`): valor inicial, `self.saldo = …`, `obj.saldo = …`, `priv` desde
    fuera, `const` de clase y métodos que no existen («¿Quisiste decir…?»);
  - reasignar variables con tipo (`edad = "treinta"`, `n /= 2` con `n: int`) y `null` en tipos sin `?`;
  - número, nombre y tipo de los argumentos de funciones, métodos y constructores (`__init`);
  - `return` que no encaja con `-> Tipo` (o que devuelve algo en `-> void`) y tipos que no existen.
- Cada bloque `{ }` tiene su ámbito en el linter, como en el intérprete: un `let` dentro de un `if`, los
  parámetros, los `static`/`const` de una clase y los métodos ya no cuentan como nombres globales.

### Corregido
- `Conexion`, `Sentencia`, `Consulta`, `Redis`, `Solicitud`, `Respuesta`, `Esquema`… se pueden usar como tipo
  (`let c: Conexion = db.conectar(…)`, `fn f(c: Conexion)`, campos de clase). Antes el editor lo sugería pero al
  ejecutar daba «Tipo desconocido».
- El linter ya no da por constante una variable global que se llama igual que un `const` de una clase.
- **Modo Banco bloqueado**: si el motor fallaba de forma no prevista (en PostgreSQL, `SELECT 'NaN'::numeric` o
  `SELECT factorial(30)`, valores que no caben en un decimal), la pantalla se quedaba ejecutando para siempre:
  sin Restaurar, sin editar y sin poder volver al menú. Ahora la sentencia se marca como rechazada con su error en
  la consola, y PostgreSQL informa de esos errores de conversión como hace MySQL.
- **`reiniciar__perfil()` pide confirmación**: borraba todo el progreso con un solo clic. Ahora hay que pulsarlo
  otra vez en 6 segundos (el botón cambia a «¿seguro? pulsa otra vez») y se avisa de lo que se pierde.
- **La compilación fallaba en local** con «SourceRoot.RevisionId … no es un hash de confirmación válido»: SourceLink
  no entiende los hashes SHA-256 del repositorio. Se desactiva en `Directory.Build.props` (el juego no publica
  símbolos de depuración).
- **Transacciones en PostgreSQL**: la foto de la oficina leía la base entre el `BEGIN` del jugador y su siguiente
  sentencia, así que `BEGIN; SET TRANSACTION ISOLATION LEVEL …` fallaba con «debe ser llamado antes de cualquier
  consulta». Ahora la oficina y el panel de tablas esperan (enseñan la última foto) mientras la transacción solo lleva
  órdenes de control, y `START TRANSACTION` también cuenta como inicio. Además, una lectura interna del juego que
  fallaba dentro de una transacción la dejaba abortada («current transaction is aborted…»): ahora va protegida con
  un punto de guardado.
- **Contraseña de los servidores y contenedores ya creados**: si los contenedores Docker se crearon con otra
  contraseña (otra instalación, o tras borrar la configuración), el juego esperaba 1–2 minutos y decía «no respondió a
  tiempo». Ahora detecta el rechazo de la contraseña al momento, adopta la del contenedor y, si no puede, explica
  que hay que usar «Recrear». Los usuarios `sqlquest_app` y `sqlquest_nexo` que ya existían se actualizan a la
  contraseña actual (antes conservaban la vieja y los programas Nexo no podían conectar).
- **Cerrar el juego durante la primera inicialización** (`initdb` / `mysqld --initialize`, de 1 a 5 minutos) dejaba
  esos procesos vivos sin el juego. Ahora se cierran con él.
- **«Recrear» con los servidores incluidos** ocultaba los errores al borrar los datos: si algún programa los tenía
  abiertos podía quedar un clúster a medias que ya no arrancaba. Ahora la carpeta se aparta antes de borrarla; si no
  se puede, los datos quedan intactos y se avisa.
- **Volcados de MySQL**: los comentarios ejecutables de `mysqldump` (`/*!40014 SET FOREIGN_KEY_CHECKS=0 */;`) se
  descartaban como comentarios normales, y restaurar un volcado fallaba al borrar tablas con claves ajenas.
- **Acciones a la vez sobre la misma conexión**: «Ejecutar paso» del modo guiado no marcaba la misión como ocupada y
  un Enter en la terminal podía lanzar otra consulta a la vez («A command is already in progress»). En los programas
  Nexo, «Restaurar» ya no se puede pulsar mientras el programa se ejecuta (borraba el proyecto que estaba usando).
- **Volver de la Guía, el Manual o el Entorno** repetía el discurso del director y la animación de la oficina. Ahora
  se enseña el estado final (para volver a verlos están «🎩 Director» y «⟲»). En el modo Banco, al pasar a la
  siguiente misión ya no quedan el discurso, la ficha del bloque y la oficina de la anterior.
- **Dos ventanas del juego a la vez**: compartían perfil y servidores; al cerrar una se apagaban los servidores de
  la otra y el último en guardar pisaba el progreso. Ahora solo se puede abrir una por usuario; la segunda avisa
  («SQLQuest ya está abierto») y se cierra sin tocar nada. El bloqueo lo libera el sistema aunque el juego se cuelgue.
- **La terminal se quedaba esperando para siempre** con un apóstrofo escapado (`'it\'s'` en MySQL) o metido en un
  comentario (`-- don't`): contaba las comillas a mano. Ahora usa el mismo análisis que el separador de sentencias.
- **Terminar una misión sin COMMIT**: en SQLite un `SAVEPOINT` sin `BEGIN` abre una transacción y no se detectaba (ahora
  se pregunta al propio SQLite); en MySQL tampoco se detectaban `SET autocommit = 0` ni `COMMIT AND CHAIN`.
- **La contraseña se veía con `ps`** mientras duraban `mysqldump` y las restauraciones de MySQL (`-pCLAVE`). Ahora va
  por la variable `MYSQL_PWD`.
- **`verificar_todo.sh`** usaba la contraseña antigua `sqlquest`; ahora lee la de `servidores.json` (o
  `SQLQUEST_CLAVE`).
- **Guía, módulo 08**: la tarjeta «Progresión visual del modo Banco» salía vacía (enlazaba una lista que no existía).
  Ahora enseña las misiones principales con su tramo del curso, y su número real en lugar de un «22» fijo.
- **Copiar al portapapeles** podía cerrar el juego si el sistema no dejaba copiar; ahora avisa.
- **Emulador de Redis**: `SET k v EX` sin segundos decía «Conexión con Redis perdida»; ahora responde
  `ERR syntax error`, como Redis.
- **La pantalla de misión cumplida cortaba la animación de la oficina**: aparecía a los 2,8 s (3 s en los
  programas Nexo) aunque los empleados siguieran trabajando. Ahora espera a que la oficina termine, incluido el sello
  de aprobado, y deja unos segundos para la felicitación del director. Si la oficina no está a la vista no espera.
- **Los créditos mostraban la versión 6.4.0**: la versión del ensamblado estaba fijada a mano; ahora sale de la del juego.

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
