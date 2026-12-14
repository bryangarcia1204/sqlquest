# Formato de misiones de etapa (SQLQuest 6)

Cada etapa es un archivo JSON (array de misiones) en `SQLQuest/Data/Etapas/<etapa>.json`.
Claves en snake_case (se deserializan con `JsonNamingPolicy.SnakeCaseLower`). Todo el texto visible en **español**.

Carrera: **SQLite (ya existe) → PostgreSQL → Redis → MySQL → Scripting (Nexo)**. Al completar las misiones
principales de una etapa se abre la siguiente, y se desbloquean las misiones de modo Estudiante (huecos guiados)
y Empresarial (SQL libre) de esa etapa: CADA misión se puede jugar en ambos modos con la misma validación.

## Campos de una misión

| Campo | Tipo | Notas |
|---|---|---|
| `id` | int | Rango por etapa: postgres 201–299, redis 301–399, mysql 401–499, scripting 501–699 |
| `etapa` | "postgres" \| "redis" \| "mysql" \| "scripting" | |
| `motor` | "postgres" \| "redis" \| "mysql" \| "nexo" | igual que la etapa (scripting → "nexo") |
| `tipo_mision` | "tutorial" \| "principal" \| "desafio" | Tutoriales primero; desafíos al final |
| `conexion_manual` | bool | **true en las 3 primeras misiones de la etapa** (los tutoriales): el jugador debe abrir la sesión escribiendo `psql -h 127.0.0.1 -p 55432 -U sqlquest -d sqlquest_lab` + contraseña `{{CLAVE}}`, `mysql -h 127.0.0.1 -P 53306 -u root -p sqlquest_lab` + `{{CLAVE}}`, o `redis-cli -h 127.0.0.1 -p 56379 -n 1`. Después la conexión es automática. |
| `titulo`, `historia`, `briefing` | string | Historia en el banco BANCOMAX (el jugador es becario → DBA). El briefing dice exactamente qué debe quedar hecho (nombres de tablas/columnas/claves y valores esperados), en lenguaje de incidencia/ticket real. |
| `setup_sql` | string | Prepara el escenario (oculto). Ver aislamiento abajo. |
| `sql_inicial` | string | Comentarios de partida para el editor (puede ser ""). |
| `solucion` | string | Solución oficial (SQL o comandos redis, uno por línea). |
| `solucion_consola` | [string] | Opcional: comandos de terminal que se ejecutan ANTES de `solucion` (backups, restauraciones, docker restart). |
| `xp_recompensa`, `monedas_recompensa` | int | tutorial 30–50 XP; principal 60–150; desafío 150–250 |
| `pistas` | [string] | ≥2, de menos a más concretas. |
| `objetivos` | [objetivo] | ver abajo |
| `guiado` | [paso] | Modo Estudiante: 2–4 pasos `{titulo, explicacion, plantilla}`; la plantilla es la solución con huecos `[[PALABRA]]` (alternativas con `|`: `[[COMMIT|END]]`). Si se omite se genera automáticamente, pero es MEJOR escribirlos con explicación didáctica. Las plantillas deben, juntas, cumplir todos los objetivos usando la 1ª alternativa de cada hueco. Para misiones con `solucion_consola` el modo guiado no se verifica. |
| `clase` | {titulo, modulo, contenido} | **Lección** de la misión (≥ 600 caracteres, Markdown simple: `#`, `##`, `-`, ```` ``` ```` bloques). Explica el concepto, por qué existe, cómo se usa en empresas reales, errores típicos. `modulo` = carpeta relacionada del curso (`00_instalacion`, `01_fundamentos_sql`, `02_sql_intermedio`, `03_diseno_normalizacion`, `04_orm_python`, `05_orm_php`, `06_seguridad_sql_injection`, `07_mongodb_redis`, `08_proyecto_final_banco`). Revisa `LearningContent/curso-bases-de-datos/*/README.md` y basa las clases en ese temario cuando aplique. |
| `ayuda` | [{pregunta, respuesta}] | ≥3 preguntas frecuentes de ayuda interactiva sobre el tema y el objetivo (no solo pistas: "¿qué diferencia hay entre X e Y?", "¿por qué falla con el error Z?"). |
| `conceptos` | [string] | Palabras clave (p. ej. ["JSONB","GIN","->>"]). |
| `ejemplo_real` + `ejemplo_lenguaje` | string | Código REAL corto (Python psycopg/redis-py, PHP PDO, Node.js pg/mysql2/ioredis…) que hace lo mismo desde una aplicación. Muestra cómo se usa de verdad. |

## Objetivos

```json
{"descripcion": "…", "tipo": "verificacion", "check_sql": "SELECT …", "filas_esperadas": [["…"]], "orden_exacto": false}
```
- `verificacion`: el juego ejecuta `check_sql` (oculto) sobre la base tras cada ejecución; el resultado debe coincidir con `filas_esperadas` (números por valor, texto sin mayúsculas; mismo nº de filas y columnas). En Redis `check_sql` es un comando (`HGET cliente:1 nombre`) y cada elemento de la respuesta es una fila de una columna; `(nil)` es `NULL`.
- `consulta`: se cumple cuando ALGUNA consulta que ejecuta el jugador devuelve exactamente esas filas.
- `consola`: `check_sql` es un comando de terminal (p. ej. `ls backups`) y su salida debe contener cada celda de `filas_esperadas`. `negado: true` invierte.
- Sin hacer nada (solo setup) NO deben cumplirse todos los objetivos.
- Objetivos sobre el catálogo del sistema (pg_indexes, pg_policies, information_schema, SHOW…) son buenos para DDL.

## Aislamiento (obligatorio)
- **PostgreSQL**: `setup_sql` empieza por `DROP SCHEMA IF EXISTS q<ID> CASCADE; CREATE SCHEMA q<ID>; SET search_path TO q<ID>;`. Roles: nómbralos `q<ID>_<rol>` y créalos con `DROP ROLE IF EXISTS` previo (revoca/elimina dependencias antes si hace falta: `DROP OWNED BY` dentro de un DO block si existe). Backups: `pg_dump -U sqlquest -d sqlquest_lab -n q<ID> -f backups/q<ID>.sql`; restaurar con `psql -U sqlquest -d sqlquest_lab -f backups/q<ID>.sql`.
- **MySQL**: `setup_sql` empieza por `DROP DATABASE IF EXISTS q<ID>; CREATE DATABASE q<ID>; USE q<ID>;`. Usuarios: `'q<ID>_x'@'%'` con `DROP USER IF EXISTS` previo. Backups: `mysqldump -u root -p --databases q<ID> > backups/q<ID>.sql` y `mysql -u root -p < backups/q<ID>.sql` (con --databases el volcado incluye CREATE DATABASE/USE). Procedimientos/triggers con `DELIMITER //` … `//` + `DELIMITER ;`.
- **Redis**: base lógica 1, el setup hace FLUSHDB automáticamente; `setup_sql` es una lista de comandos (uno por línea). Prefijo de claves libre.

## Terminal del juego (disponible para el jugador y para `solucion_consola`/objetivos `consola`)
psql/mysql/redis-cli (conexión), metacomandos psql `\dt \d T \dv \di \dn \du \df \l \conninfo \q`, `pg_dump … -f backups/X` / `> backups/X` (opciones -n -t -Fc --clean --if-exists --data-only --schema-only…), `psql … -f backups/X`, `pg_restore -U sqlquest -d sqlquest_lab [--clean] backups/X`, `mysqldump …`, `mysql … < backups/X`, `ls backups`, `cat backups/X`, `docker ps|start|stop|restart|logs sqlquest-pg|sqlquest-mysql|sqlquest-redis`, `pg_isready`.
Los volcados viven DENTRO del contenedor (`/tmp/backups`), nunca en el PC del jugador.

## Verificación (obligatoria antes de terminar)
```
export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet
dotnet /tmp/claude-1000/s/763613300754/scratchpad/verif/SQLQuest.Verificador.dll SQLQuest/Data/Etapas/<etapa>.json [ids...]
```
(desde `juego_csharp/`). Debe terminar con `RESULTADO: N misiones verificadas sin fallos.` Los contenedores ya están creados y el verificador los arranca si hace falta.

---

# Etapa Scripting (lenguaje Nexo)

Lee `SQLQuest/Services/Nexo/REFERENCIA.md` (referencia completa del lenguaje, biblioteca estándar, ORM y framework Forja).
Ejecutar un proyecto a mano: `dotnet run --project Nexo.Pruebas -- run <carpeta> [main.nx]`.

Campos específicos (además de los comunes: titulo, historia, briefing, pistas ≥2, clase ≥600 caracteres, ayuda ≥3, conceptos, ejemplo_real + ejemplo_lenguaje con el equivalente REAL en Python/PHP/JavaScript):

| Campo | Notas |
|---|---|
| `etapa` | "scripting" · `motor`: "nexo" · `subetapa`: 1..4 |
| `archivos` | {ruta: contenido} proyecto inicial que ve el jugador (con TODOs/comentarios guía; puede tener código roto o vulnerable que hay que arreglar). |
| `solucion_archivos` | {ruta: contenido} archivos que se superponen a `archivos` para formar la solución oficial. |
| `entrada` | archivo que se ejecuta (por defecto `main.nx`). `""` = no hay script: ▶ Ejecutar solo carga la app Forja (misiones de equipo). |
| `setup_sql` | SQL SQLite que crea `banco.db` en la raíz del proyecto antes de cada ejecución (puede ser "" si el programa crea la base). |
| `solucion` | "" (o un resumen en texto). |
| `permitidos` | características Nexo permitidas (ACUMULADAS hasta esa misión, ver plan). Lo que no esté, da "Aún no has desbloqueado". |
| `desbloquea` | características nuevas que la misión introduce (se notifican al completarla). |
| `conexiones` / `conexiones_caidas` | conexiones con nombre para `db.nombrada("replica")` y servidores caídos (failover). URL sqlite relativas al proyecto. |
| `entrada_estandar` | valores para `input()`. |
| `guiado` | NO se usa en scripting (omítelo). |
| `motor_nexo` | `"sqlite"` fuerza SQLite aunque la misión sea de la sub-etapa 3 o 4 (por defecto, desde la 3 se usa el motor que elige el jugador: PostgreSQL o MySQL). Las misiones de equipo lo llevan: se verifican en segundos y sin servidores. |
| `repositorio` | Trabajo en equipo: el proyecto llega como **repositorio git simulado** (ver «Misiones de equipo»). |
| `produccion` | Trabajo en equipo: hay un **servidor de producción** con su propia copia de la app, su `.env` y su `banco.db`. |
| `tickets` | [ticket] bandeja de la pestaña MISIÓN: `{codigo, de, rol, prioridad, plazo_min, asunto, texto}`. `rol`: gerente, marketing, seguridad, soporte, auditoria, sistemas, desarrollo. `prioridad`: baja, media, alta, critica. Con `plazo_min` > 0 hay cuenta atrás y cerrar la misión a tiempo da +10 % de XP. |
| `proyecto` | Nombre del **proyecto compartido** de la campaña (p. ej. `"web-bancomax"`): todas las misiones con el mismo nombre trabajan en la misma carpeta (`nexo/proyectos/<nombre>`) con la misma historia git y la misma producción. Cada misión añade sus commits (`aplicados`, `remotos`) y su caída la primera vez que se abre. «Restaurar proyecto» no borra nada: pone los archivos de la misión en un commit nuevo. |
| `solucion_consola` | En scripting (solo con `repositorio` o `produccion`): órdenes que el verificador escribe en la consola de Forja, en orden. `"@archivos"` marca el momento en que se escriben los `solucion_archivos` (si no aparece, se escriben antes de la primera orden). |

Objetivos en scripting: `verificacion` (check_sql SQLite sobre `banco.db` tras ejecutar), `salida` (la salida del programa contiene cada celda de `filas_esperadas`; `negado` invierte) y `http`:
```json
{"descripcion": "…", "tipo": "http", "peticion": {"metodo": "GET", "ruta": "/cuentas?titular=Ana", "cuerpo": {}, "cabeceras": {}, "ip": "10.0.0.7", "repetir": 1},
 "estado_esperado": 200, "filas_esperadas": [["Ana"]], "negado": false}
```
Objetivo `pagina` (páginas HTML de Forja): pide la ruta y comprueba el HTML **tal cual** (sin normalizar: `&lt;script&gt;`
escapado no es `<script>`):
```json
{"descripcion": "…", "tipo": "pagina", "peticion": {"metodo": "GET", "ruta": "/buscar?q=<script>", "cuerpo": {}, "cabeceras": {}, "ip": "10.0.0.7", "repetir": 1},
 "estado_esperado": 200, "contiene": ["&lt;script&gt;"], "no_contiene": ["<script>"],
 "selector": "table#clientes tr.fila", "cantidad": 6, "minimo": null, "texto": "Ana Ruiz"}
```
`contiene`/`no_contiene`: textos que deben estar o no. `selector` (opcional): CSS sencillo — `etiqueta`, `.clase`, `#id`,
`[atributo]`, `[atributo=valor]`, combinados (`tr.moroso`), descendiente (`table td`), hijo (`ul > li`) y alternativas con
coma; las etiquetas sin cerrar se cierran como en un navegador (sin `<tbody>` implícito). Con `cantidad` = número exacto,
`minimo` = al menos, sin ninguno = al menos uno; `texto` = alguno de ellos contiene ese texto (sin distinguir mayúsculas,
entidades decodificadas). Hace falta al menos `contiene`, `no_contiene` o `selector`.

Para `http` y `pagina` el juego: ejecuta `entrada` si existe, carga la app Forja del proyecto, `Migrar()`, `Sembrar()`, y envía la petición `repetir` veces; se evalúa la ÚLTIMA respuesta (estado == estado_esperado y el cuerpo contiene / no contiene (`negado`) cada celda). Redis en scripting usa el emulador (se vacía antes de cada ejecución).
El proyecto inicial NO debe cumplir todos los objetivos; la solución sí, sin errores.

## Misiones de equipo (git simulado, producción, servidor)

Para el día a día de un desarrollador: el código del jugador vive en un repositorio y lo que ven los clientes es
**producción**, que solo cambia con `forja desplegar`. Todo es simulado dentro del juego (no hace falta git instalado)
y funciona igual en Linux y Windows. Los objetivos comprueban **comportamiento** (historia, producción, servidor), nunca
el código exacto: el jugador puede arreglarlo a su manera.

```json
"repositorio": {
  "historial": [{"autor": "Irene Vidal", "mensaje": "Estructura Forja", "cambios": [{"archivo": "config/db.nx", "contenido": "…"}]}],
  "autor_inicial": "Pablo Ríos", "mensaje_inicial": "Portada con plantillas",
  "aplicados": [{"autor": "Pablo Ríos", "mensaje": "Optimizo la portada",
                 "cambios": [{"archivo": "app/controladores/PortadaControlador.nx", "buscar": "texto exacto", "reemplazar": "texto roto"}]}],
  "remotos":   [{"autor": "Marta Gil", "mensaje": "…", "cambios": [{"archivo": "docs/notas.md", "borrar": true}]}],
  "inicial_subido": true
},
"produccion": {"desplegada": true, "versiones": 2, "caida": "", "config": {"MODO": "x"},
               "salud": [{"metodo": "GET", "ruta": "/salud"}], "trafico": [{"metodo": "GET", "ruta": "/", "ip": "88.12.40.7"}],
               "logs": ["08:10:05 WARN  203.0.113.66 \"POST /login\" 401 3ms"]}
```

- `historial`: commits antiguos que solo están en la historia (no tocan la carpeta). Después se hace el commit inicial
  con TODOS los `archivos` de la misión (autor `autor_inicial`), etiquetado `referencia`.
- `aplicados`: commits de compañeros **ya hechos** sobre ese estado (en la carpeta y en origin), p. ej. el que acaba de
  romper producción. `remotos`: los que esperan en origin y llegan con `git pull` (pueden chocar con los cambios del
  jugador: `git pull --saltar` o `git pull --referencia`).
- Un cambio es `contenido` (archivo entero), `buscar` + `reemplazar` (parche: si `buscar` no está, es un conflicto) o
  `borrar`.
- `.gitignore` se respeta (`.env`, `*.db`…). `.historial/` y `.produccion/` no se ven en el explorador.
- `produccion.versiones`: cuántos de los últimos commits se despliegan uno tras otro al empezar (2 = hay una versión a
  la que volver con `forja rollback`). `caida`: producción empieza caída con ese motivo. `config`: claves que se añaden
  al `.env` de producción (que se construye con el `.env` del proyecto + `APP_ENTORNO=produccion`). `salud`: peticiones
  de la comprobación de salud (por defecto `GET /salud` si existe la ruta, si no `GET /`); un 5xx = **CAÍDA**.
  `trafico`: usuarios que visitan producción cada ~3 s (pestaña TRÁFICO HTTP, 👥); si está caída, suman «afectados».
  `logs`: líneas que ya están en `servidor logs` al empezar.

Órdenes de la consola de Forja: `git init|status|add [-f]|rm --cached|commit -m|-am|log --oneline|diff [--staged]|show|restore|checkout <id> -- <archivo>|reset [--hard] <id>|revert <id>|fetch|pull [--saltar|--referencia]|push [--force]|tag`,
`forja desplegar`, `forja rollback`, `servidor estado|logs [-n N] [-f]|reiniciar|config CLAVE=valor|metricas`,
`firewall bloquear|desbloquear|lista`, `secretos lista|rotar CLAVE`, `cache limpiar`, y las peticiones
`GET /ruta --prod` (a producción en vez de a la app local).

Objetivos de equipo (sin `filas_esperadas` obligatorias):
```json
{"descripcion": "…", "tipo": "git", "commits_minimos": 1, "mensaje_contiene": "portada", "limpio": true, "subido": true,
 "sin_pendientes": true, "no_en_head": [".env"], "no_en_historial": [".env"]}
{"descripcion": "…", "tipo": "despliegue", "desplegado_ultimo": true,
 "peticion": {"metodo": "GET", "ruta": "/", "ip": "88.12.40.7"}, "estado_esperado": 200, "filas_esperadas": [["BANCOMAX"]]}
{"descripcion": "…", "tipo": "servidor", "en_linea": true, "ip_bloqueada": ["203.0.113.66"], "secreto_rotado": ["APP_CLAVE_SECRETA"]}
{"descripcion": "…", "tipo": "consola", "check_sql": "servidor estado", "filas_esperadas": [["EN LÍNEA"]]}
```
- `git`: `commits_minimos` y `mensaje_contiene` cuentan solo commits **del jugador en esta misión**; `limpio` = nada sin
  commit; `subido` = nada sin `git push`; `sin_pendientes` = hizo `git pull`; `no_en_head` = el archivo no está en el
  último commit; `no_en_historial` = en ningún commit (casi imposible: para eso se rota el secreto).
- `despliegue`: producción en línea; `desplegado_ultimo` = ejecuta el último commit subido; con `peticion`, se le hace
  a producción y se comprueban `estado_esperado` y las celdas (`negado` invierte).
- `servidor`: `en_linea`, IPs bloqueadas y secretos rotados **y aplicados** (`servidor reiniciar`).
- `consola`: ejecuta una orden de la consola (de solo lectura) y su salida debe contener las celdas.
- Se reevalúan tras cada orden de consola (también los de tipo `archivo`), sin pulsar ▶ Ejecutar.

## Retos de red (`SQLQuest/Data/Retos/`)

El mapa de red de la sub-etapa 4 se describe en `Data/Retos/servidores.json` (una entrada por servidor) y las misiones
de cada servidor en `Data/Retos/<id>.json`, con el mismo formato que las de Scripting (embebidos con
`Data/Retos/*.json`). El juego las carga con `campana: "red"`: no salen en las listas de la etapa y se juegan desde el
mapa.

```json
{"id": "anfora", "nombre": "Laboratorio Ánfora", "sector": "Distribución farmacéutica", "ip": "10.13.11.10",
 "padre": "lumen", "descripcion": "…", "misiones": [750, 751, …]}
```
- `padre`: `null` = primer anillo (conectado a tu PC en cuanto se llega a la sub-etapa 4); si no, se conecta al
  completar `RedRetos.ParaAbrirHijos` (5) misiones del padre. Dentro de un servidor las misiones van en el orden de
  `misiones`.
- Campos propios de cada misión: `servidor_red` (el `id` del servidor) y `dificultad` (1–5 estrellas). Llevan
  `subetapa: 4`, `proyecto: "red-<id>"` (un repositorio y una producción por empresa), `motor_nexo: "sqlite"`,
  `repositorio`, `produccion`, `tickets` y objetivos `git`/`despliegue`, como las misiones de equipo.
- Ids: 700–849 (diez por servidor). Se verifican igual: `SQLQuest.Verificador Data/Retos/<id>.json`.

## Eventos en vivo

No se escriben en las misiones: los lanza el juego (`Services/Nexo/Equipo/EventosEnVivo.cs`, `GestorEventos`) en
cualquier misión con `produccion` que no sea tutorial ni tenga `incidente`, a partir del minuto y cuarto, con
enfriamiento y como mucho dos por misión. Un evento abierto impide cerrar el ticket, así que **una misión con
`produccion` debe poder cumplirse aunque producción reciba ataques** (bloqueos de firewall, secretos rotados o un
reinicio no deben romper sus objetivos). El verificador no lanza eventos; `SQLQUEST_SIN_EVENTOS=1` los apaga en el juego.

## Plan de desbloqueo (respetarlo para que las 4 sub-etapas encajen)
Siempre disponibles (no son ids): let, fn, if/elif/else, while, for, break/continue, return, print, input, listas, dicts, f-strings.
- Sub-etapa 1 (ids 501–520) — scripts de automatización y memoria persistente: introduce en este orden `fs`, `json`, `log`, `tiempo`, `mates`, `const`, `lambda`, `db`, `csv`, `try`, `match`.
- Sub-etapa 2 (ids 521–545 y 625–627) — apps de escritorio y framework: `class`, `static`, `extends`, `interface`, `seguridad`, `forja` (Comandos de consola tipo artisan, migraciones, semillas, estructura de carpetas tipo Laravel) y, tras la 540, las **plantillas** (625 vistas, 626 XSS, 627 base + estáticos).
- Sub-etapa 3 — primera mitad: ORM (546–556, 615) sobre PostgreSQL/MySQL (el motor que elige el jugador), la web con Forja (571, introduce `http`) y Redis (572, introduce `redis`). Segunda mitad: datos (557–567, 616–618) y el **proyecto BANCOMAX** (`proyecto: "web-bancomax"`, SQLite): 622 git, 628 base y CSS, 629 catálogo, 630 contacto, 631 API, 632 simulador, 633 zona interna, 623 incidente, 634 desafío de lanzamiento. La solución de cada una es el punto de partida de la siguiente (si cambias una, revisa las que vienen detrás).
- Sub-etapa 4 (571–621 menos 571–572, más 624, 636, 637) — ingeniero de software sobre la **web fija**: cada misión lleva los archivos de la web de BANCOMAX (los de la 634 resuelta) más los suyos, `proyecto`, `motor_nexo: "sqlite"`, `repositorio` con un commit de compañero en origin (uno de cada tres no carga: hay que arreglarlo o `git revert`), `produccion`, `tickets` y los objetivos `git` + `despliegue`. Las rutas de la misión van primero y se añaden las de la web que no choquen.
`permitidos` de cada misión = todo lo desbloqueado hasta esa misión incluida.

## Marcador `{{CLAVE}}`

La contraseña de los servidores es **propia de cada instalación** (la elige el jugador en el primer arranque;
las instalaciones anteriores a la 6.5 conservan `sqlquest`). Nunca la escribas a mano en una misión: usa
`{{CLAVE}}` en enunciados, pistas, `setup_sql`, `ejemplo_real` y `filas_esperadas`. Se sustituye al cargar las
misiones (`MissionBank.Cargar`). El usuario (`sqlquest`, `root`) sí se escribe tal cual.
