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
| `entrada` | archivo que se ejecuta (por defecto `main.nx`). |
| `setup_sql` | SQL SQLite que crea `banco.db` en la raíz del proyecto antes de cada ejecución (puede ser "" si el programa crea la base). |
| `solucion` | "" (o un resumen en texto). |
| `permitidos` | características Nexo permitidas (ACUMULADAS hasta esa misión, ver plan). Lo que no esté, da "Aún no has desbloqueado". |
| `desbloquea` | características nuevas que la misión introduce (se notifican al completarla). |
| `conexiones` / `conexiones_caidas` | conexiones con nombre para `db.nombrada("replica")` y servidores caídos (failover). URL sqlite relativas al proyecto. |
| `entrada_estandar` | valores para `input()`. |
| `guiado` | NO se usa en scripting (omítelo). |

Objetivos en scripting: `verificacion` (check_sql SQLite sobre `banco.db` tras ejecutar), `salida` (la salida del programa contiene cada celda de `filas_esperadas`; `negado` invierte) y `http`:
```json
{"descripcion": "…", "tipo": "http", "peticion": {"metodo": "GET", "ruta": "/cuentas?titular=Ana", "cuerpo": {}, "cabeceras": {}, "ip": "10.0.0.7", "repetir": 1},
 "estado_esperado": 200, "filas_esperadas": [["Ana"]], "negado": false}
```
Para `http` el juego: ejecuta `entrada` si existe, carga la app Forja del proyecto, `Migrar()`, `Sembrar()`, y envía la petición `repetir` veces; se evalúa la ÚLTIMA respuesta (estado == estado_esperado y el cuerpo contiene / no contiene (`negado`) cada celda). Redis en scripting usa el emulador (se vacía antes de cada ejecución).
El proyecto inicial NO debe cumplir todos los objetivos; la solución sí, sin errores.

## Plan de desbloqueo (respetarlo para que las 4 sub-etapas encajen)
Siempre disponibles (no son ids): let, fn, if/elif/else, while, for, break/continue, return, print, input, listas, dicts, f-strings.
- Sub-etapa 1 (ids 501–520) — scripts de automatización y memoria persistente: introduce en este orden `fs`, `json`, `log`, `tiempo`, `mates`, `const`, `lambda`, `db`, `csv`, `try`, `match`.
- Sub-etapa 2 (ids 521–545) — apps de escritorio y framework: `class`, `static`, `extends`, `interface`, `seguridad`, `forja` (Comandos de consola tipo artisan, migraciones, semillas, estructura de carpetas tipo Laravel).
- Sub-etapa 3 (ids 546–570) — ORM y repoblación desde archivos: `orm` (+ todo lo anterior).
- Sub-etapa 4 (ids 571–620) — web del banco: `http`, `redis` (+ todo).
`permitidos` de cada misión = todo lo desbloqueado hasta esa misión incluida.

## Marcador `{{CLAVE}}`

La contraseña de los servidores es **propia de cada instalación** (la elige el jugador en el primer arranque;
las instalaciones anteriores a la 6.5 conservan `sqlquest`). Nunca la escribas a mano en una misión: usa
`{{CLAVE}}` en enunciados, pistas, `setup_sql`, `ejemplo_real` y `filas_esperadas`. Se sustituye al cargar las
misiones (`MissionBank.Cargar`). El usuario (`sqlquest`, `root`) sí se escribe tal cual.
