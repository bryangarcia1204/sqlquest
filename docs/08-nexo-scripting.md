# 08 · Scripting: el lenguaje Nexo y el centro de desarrollo

En la última etapa dejas la terminal de SQL y **programas**: scripts, aplicaciones y la web del banco, en
**Nexo**, un lenguaje propio del juego parecido a Python/JavaScript. Tu código habla con las bases de datos y la
oficina del **centro de desarrollo** repite cada sentencia SQL que lanzó tu programa. Te guía el **jefe de
desarrollo**.

Referencia completa del lenguaje: [`SQLQuest/Services/Nexo/REFERENCIA.md`](../SQLQuest/Services/Nexo/REFERENCIA.md)
(en el IDE, pestaña **LENGUAJE**).

## El IDE

```
┌ EXPLORADOR ──────┬ CENTRO DE DESARROLLO (oficina, plegable) ─┬ MISIÓN · CLASE · LENGUAJE · AYUDA ┐
│ main.nx          │ pestañas de archivos                       │ historia, tarea, objetivos         │
│ app/…  rutas/…   │ EDITOR (linter, Tab, colores por tipo)     │                                    │
│ ♻ Restaurar      │ TERMINAL · PROBLEMAS · SQL EJECUTADO ·     │                                    │
│   proyecto       │ BASE DE DATOS · TRÁFICO HTTP               │                                    │
└──────────────────┴────────────────────────────────────────────┴────────────────────────────────────┘
```

- **▶ Ejecutar (F5)** corre el archivo de entrada (`main.nx`) o, en las misiones web, arranca tu app y le lanza
  el **tráfico simulado** (pestaña TRÁFICO HTTP: cada petición con su respuesta).
- **■ Detener** corta un programa colgado (los bucles infinitos se paran solos con `ErrorLimite`).
- **💾** / `Ctrl+S` guarda. **♻ Restaurar proyecto** devuelve los archivos al estado inicial de la misión.
- **Reiniciar BD** (casilla): si está marcada, la base se recrea antes de cada ejecución.
- **♻ Restablecer BD**: recrea la base de datos de la misión a su estado inicial cuando una ejecución mala ha
  borrado o estropeado datos (un `DELETE` sin `WHERE`, una importación a medias…). Funciona igual con el archivo
  SQLite que con la base de PostgreSQL/MySQL de la misión. Tu código no se toca.
- **SQL EJECUTADO** lista cada consulta que lanzó tu programa con sus parámetros; **BASE DE DATOS** muestra las tablas.
- **PROBLEMAS** recoge los errores del analizador con archivo, línea y columna.

## Lo básico del lenguaje

```nexo
use db;                                   // importar un módulo
const IVA: float = 0.21;                  // constante con tipo
let saldo = 1200;                         // variable (tipo deducido: int)
fn interes(s: float) -> float { return s * 0.05; }
for c in clientes { print(f"{c['nombre']}: {c['saldo']:.2f}"); }
try { … } catch ErrorConexion as e { log.aviso(e.mensaje); }
class Cuenta { fn __init(self, saldo) { self.saldo = saldo; } }
let tipo = "VIP" if saldo > 10000 else "normal";               // ternario (x if cond else y)
let negativos = [c for c in cuentas if c["saldo"] < 0];      // lista por comprensión
let nombres = {c["id"]: c["nombre"] for c in clientes};      // diccionario por comprensión
```

Módulos de la biblioteca: `fs`, `json`, `csv`, `tiempo`, `mates`, `log`, `seguridad`, `db`, `redis`, `orm`,
`forja`, `http`, `entorno` (lee el `.env`) (algunos se **desbloquean** al avanzar; si usas uno bloqueado el editor te lo dice).

## Hablar con la base de datos

```nexo
use db;
let c = db.conectar("sqlite://banco.db");          // o postgres://…, mysql://…
let ricos = c.consultar("SELECT nombre FROM clientes WHERE saldo > ?", [1000]);   // SIEMPRE con parámetros
c.transaccion(fn() {
    c.ejecutar("UPDATE cuentas SET saldo = saldo - ? WHERE id = ?", [100, 1]);
    c.ejecutar("UPDATE cuentas SET saldo = saldo + ? WHERE id = ?", [100, 2]);
});
```

- **Nunca** construyas SQL sumando textos con datos del usuario: eso es **inyección SQL**. Usa `?` con una lista o
  `:nombre` con un diccionario.
- Desde la **sub-etapa 3** la URL de la base no se escribe en el código: sale del archivo `.env`
  (`entorno.requerir("DB_URL")`) y apunta a **PostgreSQL o MySQL**, el que elijas. Ver
  [09 · Seguridad, .env e incidentes](09-seguridad-env-incidentes.md).

## El framework Forja (estilo Laravel)

Un proyecto Forja tiene esta estructura:

```
config/db.nx               la conexión (const CONEXION = …)
app/modelos/*.nx           modelos del ORM (class Cliente extends Modelo)
app/controladores/*.nx     controladores (fn mostrar(self, req, id))
app/middleware/*.nx        middlewares (fn manejar(self, req, siguiente))
app/comandos/*.nx          comandos de consola (static firma = "clientes:informe")
rutas/web.nx               Ruta.get("/clientes/{id}", "ClienteControlador@mostrar")
migraciones/*.nx           cambios del esquema, en orden
semillas/*.nx              datos iniciales
```

En los archivos de una app ya tienes `Ruta`, `respuesta`, `Comando`, `Controlador`, `Modelo` y `Campo` sin
importarlos. Las respuestas: `respuesta.json(datos, 201)`, `respuesta.error("No existe", 404)`… Middlewares
integrados: `"limite"` (máximo de peticiones por IP, responde 429) y `"cache"`.

### Páginas web: plantillas y archivos estáticos

- **Plantillas** en `vistas/*.html`: `return respuesta.vista("clientes/indice", {"clientes": Cliente.todos()});`.
  Dentro, `{{ c.nombre }}` pinta el valor **escapado** (un `<script>` en los datos no se ejecuta: así se evita el
  **XSS**), `{{ html | crudo }}` lo pinta sin escapar, `{% if %}`, `{% for c in clientes %}`, `{% extiende "base.html" %}`
  con `{% bloque contenido %}`, `{% incluye "parciales/menu.html" %}` y filtros como `{{ saldo | moneda }}` o
  `{{ alta | fecha("larga") }}`. Todo cierra con `{% fin %}`. Referencia completa en la ayuda del lenguaje.
- **Estáticos** en `publico/` (css, js, imágenes): `publico/css/app.css` se pide como `/css/app.css`. El `.env`, las
  bases de datos y el código **nunca** se sirven.
- El editor colorea las plantillas, avisa de los errores con su línea, de una plantilla que no existe y de cada
  `| crudo`, y autocompleta los filtros tras `|` y las etiquetas tras `{%`.

### Probar la web tú mismo

- **🌐 Web** arranca tu app en un servidor de verdad, solo en tu equipo (`http://127.0.0.1:<puerto>/`), y abre la
  página en tu navegador. Guarda y recarga para ver los cambios; el servidor se para al salir de la misión.
- La consola **`forja>`** de la terminal envía peticiones a esa misma app: `GET /clientes`,
  `POST /clientes {"nombre": "Ana"} -H "X-Rol: admin"`, `curl -X POST /login -d "usuario=ana&clave=1234"`… Enseña el
  estado, las cabeceras, el cuerpo, el tiempo y cuántas consultas SQL hizo. ↑ recupera las órdenes anteriores y
  `ayuda` las lista todas. La pestaña **TRÁFICO HTTP** apunta cada petición, venga de la consola o del navegador.

### El navegador del juego

**🧭 Navegador** cambia la oficina por un navegador de verdad (Chromium, incluido en el juego) con tu web: CSS,
JavaScript, formularios y `fetch` funcionan como en cualquier navegador. Se recarga solo al guardar o al ejecutar; los
`console.log` y los errores de JavaScript salen en la terminal con 🧭, y **🛠 DevTools** abre las herramientas de
desarrollo. Solo navega por tu servidor local: otras webs, ventanas emergentes y scripts externos se bloquean.
**🏢 Oficina** vuelve a la oficina y **↗** abre la página en tu navegador de siempre.

## Trabajo en equipo: git, despliegues y el servidor

En las misiones de desarrollador web el proyecto es un **repositorio** con la historia del equipo, y lo que ven los
clientes es **producción**, una copia aparte de la app con su propio `.env` y su propia base. El indicador de la barra
dice cómo está: 🟢 PROD (en línea, con qué versión) o 🔴 CAÍDA (segundos de caída y usuarios afectados). Todo se maneja
desde la consola `forja>`:

| Orden | Para qué |
|---|---|
| `git status` · `git diff` | qué has cambiado y las líneas exactas |
| `git add <archivo>` · `git commit -m "…"` (o `-am`) | guardar una versión con un mensaje que explique el porqué |
| `git log --oneline` · `git show <id>` | la historia: quién cambió qué y cuándo |
| `git pull` · `git push` | bajar los commits de tus compañeros y subir los tuyos |
| `git revert <id>` | deshacer un commit con otro commit (sin borrar historia) |
| `git restore <archivo>` · `git reset --hard <id>` | descartar cambios locales o volver atrás en tu copia |
| `forja desplegar` · `forja rollback` | llevar a producción lo último de origin, o volver a la versión anterior |
| `GET /ruta --prod` | la misma petición, pero a producción |
| `servidor estado` · `servidor logs [-f]` · `servidor reiniciar` | cómo está, qué ha pasado y reiniciarlo |
| `firewall bloquear <ip>` · `secretos rotar <CLAVE>` · `cache limpiar` | cortar un ataque, cambiar un secreto filtrado, vaciar Redis |
| `servidor disco` · `servidor logs rotar` | cuánto disco queda y archivar los registros antiguos para liberarlo |
| `eventos` · `eventos pista` · `eventos dejar` | el evento en vivo en marcha: sus pasos, una pista o dejarlo pasar |
| `simulacro [tipo]` | lanzar un evento a propósito para practicar (no cuesta reputación) |

Cosas que conviene saber:

- **Producción despliega lo que está en origin**, no tu carpeta: sin `git push`, `forja desplegar` te avisa y sube
  la versión anterior.
- Al desplegar se migra la base y se hace una **comprobación de salud** (`GET /salud`). Si falla, el servicio se cae
  y los clientes ven errores hasta que despliegas un arreglo o haces `forja rollback`.
- `git pull` puede chocar con tus cambios: te dice qué esperaba tu compañero. `git pull --saltar` lo descarta (y lo
  aplicas tú a mano) y `git pull --referencia` vuelve a la versión de referencia de la misión y aplica el suyo.
- `.gitignore` deja fuera `.env` y las bases. Si un secreto llega al repositorio, sácalo con `git rm --cached .env`
  **y rótalo** (`secretos rotar` + `servidor reiniciar`): sigue en los commits antiguos.
- Los **tickets** de la pestaña MISIÓN dicen quién pide el trabajo, con qué prioridad y para cuándo: dentro de plazo,
  +10 % de XP.
- **La web de BANCOMAX es una sola** (desde la mitad de la sub-etapa 3): todas sus misiones abren la misma carpeta
  (`nexo/proyectos/web-bancomax`), el mismo repositorio y la misma producción. Al abrir un ticket nuevo, un compañero
  deja el proyecto listo para él: lo que tenías sin confirmar se guarda en un commit tuyo, lo que el ticket no toca se
  queda como lo dejaste, y lo que sí toca se fusiona con tus cambios (si chocáis, manda el ticket y tu versión sigue en
  `git log`). La base de desarrollo se prepara con los datos del ticket. **Restaurar proyecto** no borra nada: vuelve a
  los archivos del ticket con un commit nuevo.

### Eventos en vivo: alarmas en mitad del trabajo

En las misiones con producción de la sub-etapa 4 y de la red de retos, **en cualquier momento** puede saltar una alarma:
un bot que ataca tu web o una avería del servidor. Suena la alarma y aparece una franja roja encima del editor con:

- el **nivel de amenaza** (BAJO, MEDIO, ALTO o CRÍTICO) y la **dificultad de la solución** (de ★ a ★★★★★);
- qué está pasando, los **pasos** que faltan (se marcan ✔ solos en cuanto los consigues) y el reloj;
- las **consecuencias**: segundos de caída, clientes afectados y tu **reputación**.

| Evento | Amenaza | Cómo se resuelve |
|---|---|---|
| Escáner de vulnerabilidades | BAJO ★ | `servidor logs`, encontrar la IP y `firewall bloquear <ip>` |
| El proceso se ha colgado | ALTO ★ | `servidor reiniciar` |
| Fuerza bruta contra el login | ALTO ★★ | bloquear la IP del bot |
| Avalancha de peticiones | MEDIO ★★ | bloquear al bot antes de que sature el servidor (si se cae, también `servidor reiniciar`) |
| Disco lleno | MEDIO ★★ | `servidor disco`, `servidor logs rotar` y `servidor reiniciar` |
| Credenciales filtradas | CRÍTICO ★★★ | `secretos rotar <CLAVE>`, `servidor reiniciar` y bloquear a quien la usa |
| Botnet contra el login | CRÍTICO ★★★★ | el firewall no basta: `.middleware("limite", 5, 60)` en `POST /login`, commit, push y `forja desplegar` |

- Mientras haya un evento abierto **no se cierra el ticket**: primero se apaga el fuego.
- Resolverlo da monedas (más si es difícil y rápido). Tardar más de un minuto o **dejarlo pasar** baja la reputación.
- 💡 **Pista** (o `eventos pista`) da la siguiente pista en la terminal.
- Nunca saltan en tutoriales ni en las misiones que ya son un incidente, ni en el primer minuto de una misión. Después,
  como mucho dos por misión y con unos minutos de calma entre uno y otro.
- `simulacro` sirve para practicar cualquiera de ellos cuando quieras. Todo es simulado: nadie ataca tu equipo de verdad.

### La red de retos

En la sub-etapa 4 aparece el botón **🌐 Red de retos** en la pantalla de la etapa. Es un esquema de red: tu PC en el
centro y, alrededor, los servidores de otras empresas que te contratan para arreglar sus webs.

- **Enlace verde**: hay conexión y puedes trabajar en ese servidor. **Rojo discontinuo**: todavía no. Los cinco
  servidores de alrededor se conectan al llegar a la sub-etapa 4; cada uno abre otros dos cuando completas 5 de sus
  misiones.
- Cada servidor es **otra web, con su propio repositorio y su producción**: lo que hagas en Farmacias Lumen no toca
  la web de BANCOMAX ni la de otra empresa. Sus 10 misiones van en orden y de menos a más difíciles (las estrellas del
  panel), y la última es un desafío.
- Se trabaja igual que en BANCOMAX: lee el ticket, prueba en la consola `forja>`, arregla, `git add`, `git commit`,
  `git push` y `forja desplegar`. En los incidentes, primero contener (`firewall`, `secretos rotar`, `forja rollback`)
  y después arreglar el código.

## El ORM

```nexo
class Cliente extends Modelo {
    static tabla = "clientes";
    static campos = { "nombre": Campo.texto(nulo=false), "email": Campo.texto(unico=true) };
    fn cuentas(self) { return self.tiene_muchos(Cuenta, "cliente_id"); }
}
let ana = Cliente.crear({"nombre": "Ana", "email": "ana@x.com"});
Cuenta.donde("saldo > ?", [100]).ordenar("saldo", "DESC").limite(5).obtener();
```

Cuidado con el **problema N+1** (una consulta por cada fila de una lista): la oficina lo deja a la vista cuando
ves a los programadores ir y venir 31 veces al rack.

## El editor de Nexo

- **Colores por tipo**: int verde, float verde agua, str naranja, bool azul, list violeta, dict amarillo; funciones,
  clases y módulos con su color; las constantes en negrita.
- **Linter**: errores de sintaxis, variables no declaradas o sin usar, constantes reasignadas, tipo anotado que no
  coincide (`let total: str = 5`) y características aún bloqueadas.
- **Importaciones**: resuelve los `use` como el intérprete (`use app.modelos.Cuenta;` → `app/modelos/Cuenta.nx`).
  Avisa si el archivo no existe o si el módulo no define el nombre que importas. Conoce la herencia
  (`Cuenta.buscar` muestra la ayuda de `Modelo.buscar`).
- **Tarjeta al pasar el ratón**: firma, qué hace, qué devuelve y ejemplo de funciones, métodos, módulos y de tus
  propias funciones (pon un comentario `//` encima y saldrá en la tarjeta).
- **Tab** acepta la sugerencia gris, también después del punto (`partes.fil` → `filtrar`).

## Errores típicos

| Error | Qué significa | Qué hacer |
|---|---|---|
| `ErrorNombre` | Variable o módulo no definido | Declárala con `let` o impórtala con `use` (el linter ya lo subraya) |
| `ErrorTipo` | Tipo equivocado | Mira la tarjeta del ratón: dice qué tipo espera |
| `ErrorClave` | La clave no está en el diccionario | `d.obtener("k", defecto)` |
| `ErrorDB` / `ErrorIntegridad` | El SQL falló o violó una restricción | Lee el mensaje; mira SQL EJECUTADO |
| `ErrorConexion` | El servidor no responde | Revisa `.env`; en las misiones de failover, usa la réplica |
| `ErrorSeguridad` | Ruta fuera de la carpeta o valor no permitido | Rutas relativas sin `..`; lista blanca |
| `ErrorLimite` | Bucle infinito | Revisa la condición de salida del `while` |
