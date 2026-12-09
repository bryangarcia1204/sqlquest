# Ficha de itch.io — textos listos para pegar

## Datos del proyecto

| Campo | Valor |
|---|---|
| **Title** | SQLQuest · Ascenso en BANCOMAX |
| **Project URL** | `sqlquest` |
| **Short description / tagline** | Aprende bases de datos trabajando en un banco: SQL real, servidores reales, 267 misiones. |
| **Classification** | Games |
| **Kind of project** | Downloadable |
| **Release status** | Released |
| **Pricing** | No payments (gratis) — o *Donate* con 0 € mínimo |
| **Genre** | Educational |
| **Tags** | `sql`, `database`, `educational`, `programming`, `learning`, `postgresql`, `mysql`, `redis`, `simulation`, `spanish` |
| **AI generation disclosure** | Indícalo según cómo se hicieron el código, el arte y la música |
| **Custom noun** | juego |
| **Languages** | Spanish |
| **Inputs** | Keyboard, Mouse |
| **Accessibility** | Interactive tutorial |
| **Links** | Página oficial: tu URL de `web/` · Código: tu repositorio de GitHub · Creador: https://byg-dev.vercel.app/ |
| **Cover image** | `web/img/portada-itch.png` (630×500) |
| **Screenshots** | `web/img/06-mision.png`, `02-inicio.png`, `05-laboratorio-nexo.png`, `03-laboratorio.png`, `04-laboratorio-sql.png`, `01-arranque.png` |
| **Uploads** | canal `windows` → carpeta `publicado/SQLQuest-windows-x64` · canal `linux` → `publicado/SQLQuest-linux-x64` (butler; ver PUBLICAR.md) |

## Descripción (pegar en *Description*)

---

### Aprende bases de datos trabajando en un banco.

En **SQLQuest** entras como becario en **BANCOMAX** y asciendes hasta DBA resolviendo **267 misiones** con SQL de
verdad, contra bases reales de **SQLite, PostgreSQL y MySQL** y comandos de **Redis**. Una oficina animada te
enseña qué le pasa a cada fila, y al final programas tus propias apps con **Nexo**, un lenguaje creado para el
juego. **Descomprime y juega: no hay que instalar nada.**

#### Qué vas a hacer

- 🏦 **Una carrera en 5 etapas** — SQLite → PostgreSQL → Redis → MySQL → Scripting. Cada etapa abre la siguiente.
- 🎞 **La oficina reacciona a tu SQL** — los empleados archivan, mueven y tiran fichas en directo. Ves qué hace un
  JOIN… o un DELETE sin WHERE.
- 🐘 **Servidores reales incluidos** — PostgreSQL 16 y MySQL 8.4 viajan dentro del juego (y Redis 7 en Windows).
  Se arrancan solos, solo en tu equipo.
- 🧠 **Un IDE que enseña** — autocompletado, archivadores de comandos explicados, diagrama, pistas y un director
  que te guía.
- 🧬 **Nexo y Forja** — un lenguaje propio con ORM, migraciones, JSON, CSV y un framework para montar APIs.
- 🧪 **Laboratorio** — modo libre sin misiones: tus bases, tus teorías, todo desbloqueado.
- 📖 **Manual, glosario y un curso completo** de bases de datos incluidos.

#### Cómo se juega

- **Windows:** descomprime el .zip y abre `SQLQuest.exe`. Si SmartScreen avisa: «Más información» → «Ejecutar de
  todas formas».
- **Linux:** descomprime el .tar.gz y abre «SQLQuest · Jugar» o ejecuta `./jugar.sh`.
- Sin Docker, sin cuenta y sin permisos de administrador. La primera vez tarda 1–2 minutos en preparar sus bases.

#### Licencia

Gratis y de **código abierto no comercial** (PolyForm Noncommercial 1.0.0): juégalo, úsalo en clase, estúdialo y
modifícalo; no se puede vender. BANCOMAX y todos sus datos son ficticios.

Creado por **Brayan Garcias · Florat Estudios** — https://byg-dev.vercel.app/

---

## Devlog de lanzamiento (opcional)

**Título:** SQLQuest 6.4 ya está aquí: llega el Laboratorio 🧪

Después de 267 misiones, faltaba un sitio para experimentar sin reglas. El **Laboratorio** es exactamente eso:
eliges motor (SQLite, PostgreSQL o MySQL) o el lenguaje Nexo con todas sus librerías y el framework Forja
desbloqueados, y pruebas lo que quieras. Al salir, todo queda como lo dejaste.

También llegan un guardado más seguro, un cierre sin esperas con los servidores en marcha y decenas de
correcciones. ¡Gracias por jugar!
