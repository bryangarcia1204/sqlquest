# 12 · Laboratorio: tu sala de pruebas

El **🧪 Laboratorio** es el modo libre del juego: **no hay misiones, ni objetivos, ni XP**. Solo tú y tus ganas
de aprender de verdad. Se abre desde el menú principal → **🧪 Laboratorio** y te deja elegir:

## 🗄 Base de datos

El mismo IDE de las misiones de PostgreSQL y MySQL: editor inteligente, terminal, diagrama, la oficina que
representa cada consulta y los archivadores de comandos.

- **Motor**: si escribes sin elegir nada, trabajas en **SQLite**. Abajo, donde en las misiones va el comando de
  conexión, hay un **desplegable** para cambiar a **PostgreSQL** o **MySQL** (necesitan los servidores del juego en
  marcha: ⚙ Entorno). La conexión es automática.
- **Cada motor tiene su propio espacio**, que ninguna misión toca:
  - SQLite → el archivo `laboratorio/laboratorio.db` de tu carpeta del juego.
  - PostgreSQL → el esquema `laboratorio` (las misiones usan sus esquemas `qNNN`).
  - MySQL → la base `laboratorio` (las misiones usan sus bases `qNNN`).
- **El código del editor también se guarda**, uno por motor.
- **♻ Empezar de cero** borra el laboratorio de ese motor (pide un segundo clic para confirmar).

## 🧬 Nexo

Tu propio centro de desarrollo con **todo desbloqueado**: `db`, `orm`, `fs`, `json`, `csv`, `tiempo`, `mates`,
`log`, `seguridad`, `redis`, `entorno` y el framework **Forja** desde el primer minuto.

- `main.nx` es tu script libre: **▶ Ejecutar (F5)** lo corre. La base **no** se reinicia sola entre ejecuciones
  (puedes activar «Reiniciar BD» si lo quieres).
- Trae una **app Forja de ejemplo** (`config/db.nx`, `migraciones/`, `app/modelos`, `app/controladores`, `rutas/web.nx`).
- **Terminal de Forja** (debajo de la salida):

  | Orden | Qué hace |
  |---|---|
  | `forja migrar` / `forja sembrar` | ejecuta `migraciones/` y `semillas/` |
  | `forja rutas` / `forja comandos` | lista las rutas y los comandos de tu app |
  | `forja <firma> args` | ejecuta un comando propio (`clientes:informe`…) |
  | `GET /notas` | petición a tu app; la respuesta sale en la terminal y en **TRÁFICO HTTP** |
  | `POST /notas {"titulo": "hola"}` | también `PUT`, `PATCH` y `DELETE`, con cuerpo JSON |

- **🪶 SQLite / 🐘 PG / 🐬 MySQL** cambian la base del proyecto (`DB_URL` del `.env`); cada motor conserva la suya.
- **♻ Empezar de cero (proyecto)** vuelve al ejemplo inicial; **♻ Vaciar BD** borra solo la base.

## 💾 Conservar o no

Por defecto **todo queda como lo dejaste** al salir y volver (incluso tras cerrar el juego). Si desmarcas
**«Conservar mi trabajo al salir»**, el laboratorio es efímero: al salir se borra lo que hiciste en él.
Los archivos se reescriben siempre en el mismo sitio: no se acumulan copias.
