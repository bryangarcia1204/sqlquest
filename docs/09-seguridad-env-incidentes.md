# 09 · Seguridad, `.env` e incidentes

Un banco vive de la confianza. En las últimas sub-etapas de Scripting aprendes a guardar los secretos bien, a
trabajar con servidores reales y a reaccionar cuando algo se rompe… o cuando alguien ataca.

## Del archivo SQLite al servidor real

Desde la **sub-etapa 3** de Scripting los proyectos ya no usan SQLite: trabajan contra **PostgreSQL o MySQL**, el
que elijas con los botones **🐘 PG** / **🐬 MySQL** de la barra del IDE (la elección se guarda en tu perfil).
Cada misión tiene **su propia base** (`nexo_m<id>`) dentro de los contenedores del juego, así que no se pisan
entre sí. Si los contenedores no están arrancados, la misión sigue con SQLite y la terminal te avisa.

El SQL «al estilo SQLite» de las misiones (`AUTOINCREMENT`, `INSERT OR IGNORE`, `datetime('now')`…) se adapta solo
al servidor, pero algunas diferencias reales sí te tocará resolverlas: por ejemplo, en PostgreSQL insertar ids a
mano **no avanza la secuencia** del id (se arregla con `setval`), cosa que MySQL hace solo. Desde la **sub-etapa 4** se integra además **Redis**
real, con su URL en `REDIS_URL`.

Si una ejecución mala deja la base hecha un desastre, **♻ Restablecer BD** la vuelve a crear en su estado inicial.

## El archivo `.env`

Las contraseñas y URLs **no se escriben en el código**: van en un archivo `.env` en la raíz del proyecto.

```
# .env  —  NO se sube al repositorio
APP_ENTORNO=desarrollo
DB_MOTOR=postgres
DB_URL=postgres://sqlquest_nexo:********@127.0.0.1:55432/nexo_m546
REDIS_URL=redis://127.0.0.1:56379/2        (desde la sub-etapa 4)
APP_CLAVE_SECRETA=…
```

El juego crea `.env`, `.env.ejemplo` y `.gitignore` en cada proyecto desde la sub-etapa 3, y el código de las
misiones ya no lleva `"sqlite://banco.db"` sino `entorno.requerir("DB_URL")`.

`sqlquest_nexo` es el **usuario de la aplicación**: puede hacer de todo dentro de la base de su misión (tablas,
datos, triggers, funciones), pero no es administrador del servidor. Es el principio de mínimo privilegio: aunque
un programa tenga un agujero, no puede ejecutar comandos en el equipo ni leer o escribir archivos del servidor.
Nexo no deja conectarse con otro usuario (por ejemplo, el administrador `sqlquest` o `root`).

Tu programa los lee con el módulo `entorno`:

```nexo
use entorno;
const CONEXION = entorno.requerir("DB_URL");          // error claro si falta
let modo = entorno.obtener("MODO", "desarrollo");     // con valor por defecto
print("Conectando a " + entorno.ocultar(CONEXION));   // postgres://sqlquest_nexo:****@127.0.0.1…
```

| Función | Qué hace |
|---|---|
| `entorno.requerir("CLAVE")` | Valor de la variable; si falta o está vacía, error que dice qué falta |
| `entorno.obtener("CLAVE", defecto)` | Valor o el defecto (null si no se da) |
| `entorno.tiene("CLAVE")` | `true` si existe |
| `entorno.claves()` | Lista de nombres (nunca los valores) |
| `entorno.ocultar(texto)` | Versión segura para logs: tapa la contraseña de una URL o casi todo el secreto |
| `entorno.cargar(".env.pruebas")` | Carga otro archivo de entorno |

El linter del editor subraya en amarillo cualquier URL con contraseña escrita dentro del código.

Buenas prácticas que el juego te hará cumplir:

- **`.env` nunca se sube**: tiene que estar en `.gitignore`.
- **`.env.ejemplo` sí se sube**, con los mismos nombres y valores falsos, para que el equipo sepa qué configurar.
- **Nunca imprimas un secreto** ni lo escribas en un log. Si necesitas comprobarlo, muestra solo que existe.
- **Si una contraseña se filtra, se rota**: se cambia por una nueva en el servidor y en `.env`, y se comprueba que
  la app sigue funcionando. Borrarla del log no basta.
- Un servidor web **nunca debe servir** el `.env` ni copias de la base.

## Incidentes: cuando el banco está en producción

A partir de la **mitad de la sub-etapa 3**, intercalados entre las misiones normales, saltan **incidentes**
(🚨 ciberataques y 🔥 eventos de empresa). Los reconocerás por el **recuadro rojo** en la pestaña MISIÓN y la alarma
de la **jefa de seguridad** (o del **jefe de guardia de sistemas**) en la oficina. Nadie te dice dónde está el fallo:

1. **Averiguar por dónde te atacan o qué ha fallado**: carpeta `logs/` del proyecto, las líneas rojas de la
   TERMINAL (tráfico del ataque), TRÁFICO HTTP, SQL EJECUTADO y BASE DE DATOS.
2. **Parchear** con lo que has aprendido, sin romper lo que ya funcionaba.
3. **Volver a ejecutar** hasta que los objetivos del incidente se cumplan.

### Ciberataques

| Ataque | Cómo se nota | Defensa |
|---|---|---|
| **Inyección SQL** contra un endpoint (por ejemplo un *hotfix* que concatena texto en el SQL) | Peticiones con `' OR '1'='1`, `UNION SELECT`, `; DROP TABLE` que devuelven datos de más | Consultas con parámetros (`?`), el ORM, listas blancas para `ORDER BY` (`seguridad.lista_blanca`) |
| **Fuerza bruta / avalancha** de peticiones | Cientos de intentos de login o peticiones desde la misma IP | Middleware `"limite"` (responde 429), bloqueo por usuario, contraseñas con hash |
| **XSS** | Texto con `<script>` que vuelve tal cual en el HTML | `seguridad.escapar_html` en todo lo que el usuario escribe |
| **Credenciales filtradas** | La contraseña aparece en un log o en un archivo subido | Rotar la contraseña, `.env` en `.gitignore`, `.env.ejemplo` sin secretos, no imprimir secretos |
| **IDOR** | Un cliente pide `/cuentas/7` y ve la cuenta de otro | Comprobar en el controlador que el recurso es del usuario autenticado |

### Eventos de empresa

| Evento | Qué pasa | Qué haces |
|---|---|---|
| **Caída del servidor principal** | `ErrorConexion` | Conectar a la réplica (*failover*) y avisar en el log |
| **Borrado masivo accidental** | Faltan filas tras un `DELETE` sin `WHERE` | Restaurar desde la copia de seguridad (volcado) y conciliar los totales |
| **Consulta lenta** | Un informe tarda y bloquea la API | Índice adecuado (`EXPLAIN`), caché en Redis, paginación |

### Los incidentes del juego

| Código | Sub-etapa | Qué pasa | Qué tienes que hacer |
|---|---|---|---|
| SEC-615 🚨 | 3 | La contraseña de la base está en un commit público y hay bots probándola | Llevarla a `.env`, `.gitignore`, no imprimirla (`entorno.ocultar`) |
| SEC-616 🚨 | 3 | La herramienta de soporte devolvió toda la cartera de clientes | Encontrar la inyección SQL y parametrizar |
| OPS-617 🔥 | 3 | El cron de limpieza vació la tabla de movimientos | Restaurar el backup conservando ids y arreglar el `DELETE` sin `WHERE` |
| OPS-618 🔥 | 3 | Un informe pone la base al 100 % de CPU | Crear el índice que le falta |
| SEC-619 🚨 | 4 | Un escáner encontró un endpoint de depuración que publica la configuración | Quitar la ruta y **rotar** la clave secreta del `.env` |
| SEC-620 🚨 | 4 | Una sesión válida descarga extractos ajenos (IDOR) | Comprobar la propiedad de la cuenta → 404 |
| SEC-621 🚨 | 4 | Fuerza bruta contra el PIN de las tarjetas | Middleware `limite` también en ese endpoint → 429 |

Si en la investigación rompes la base, **♻ Restablecer BD** la deja como al empezar el incidente.

Además de estos incidentes fijos, en la sub-etapa 4 y en la red de retos pueden saltar **eventos en vivo** en
cualquier momento (un escáner, fuerza bruta, una avalancha, el disco lleno, una clave filtrada, una botnet…), con su
nivel de amenaza y la dificultad de la solución. Están explicados en el capítulo 08, «Eventos en vivo».

Los incidentes son simulaciones dentro de los contenedores del juego: nadie ataca tu ordenador de verdad.
