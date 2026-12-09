# 03 · Las etapas: tu carrera en BANCOMAX

Empiezas como becario en una sucursal y acabas programando la web del banco. Cada etapa es un departamento con
su oficina, su jefe y su motor de datos.

| # | Etapa | Departamento | Misiones | Se abre con |
|---|---|---|---|---|
| 1 | **SQLite** | Sucursal: el back-office | 48: 22 de campaña (Banco plug-and-play), 14 clásicas para Estudiante/Empresarial y 12 contratos (retos) | Desde el principio |
| 2 | **PostgreSQL** | Equipo de DBA: el núcleo del banco | 35 (3 tutoriales, 25 principales, 7 retos) | ≈ 1 300 XP de campaña, terminar la campaña de SQLite o todos sus retos |
| 3 | **Redis** | La cámara acorazada: caché, sesiones, colas | 30 (3 tutoriales, 20 principales, 7 retos) | ≈ 3 000 XP de campaña, terminar PostgreSQL o todos sus retos |
| 4 | **MySQL** | PayLibre, la fintech que compró el banco | 33 (3 tutoriales, 23 principales, 7 retos) | ≈ 4 200 XP de campaña, terminar Redis o todos sus retos |
| 5 | **Scripting · Nexo** | Centro de desarrollo | 114 en 4 sub-etapas | ≈ 5 700 XP de campaña, terminar MySQL o todos sus retos |

## Cómo se abren las etapas

Una etapa se abre de **tres maneras**, la que llegue antes:

1. Completando la **campaña** de la etapa anterior (en SQLite: el jefe final del Banco o su última misión en SQLite).
2. Completando **todos los retos** de la etapa anterior, aunque no tengas la XP de campaña.
3. Reuniendo **XP de campaña**: el **60 %** de la XP de las misiones de campaña de todas las etapas anteriores
   (redondeado a 100). Las cifras de la tabla son las del contenido actual; el juego las recalcula si cambian las
   misiones. Cuando una etapa cerrada aparece en el menú, te dice cuánta XP de campaña te falta.

La **XP de entrenamiento** (Estudiante y Empresarial) **no abre etapas**. Cuando abres una etapa nueva, el juego te
avisa con una notificación.

## Cómo se abren las misiones y los retos

- **Campaña**: primero los **tutoriales**, luego las **principales**, en orden.
- **Estudiante** y **Empresarial**: la misma lista, también en orden, pero cuenta lo que hayas terminado en
  cualquier pestaña (si vas por la misión 5 de la campaña, puedes entrenar hasta la 6).
- **Retos**: se abren todos a la vez, sin orden, cuando tu **XP de entrenamiento de la etapa** llega a la mitad
  de la XP de sus misiones principales (sin tutoriales), redondeada a 10. Es más o menos terminar la mitad de
  Estudiante o de Empresarial. En Scripting cada sub-etapa tiene sus propios retos y su propia XP de entrenamiento
  (en Nexo, Estudiante da la mitad de XP). Cifras actuales:

| Ámbito | XP de entrenamiento para abrir los retos |
|---|---|
| SQLite (contratos del Banco) | 420 |
| PostgreSQL | 1 360 |
| Redis | 930 |
| MySQL | 1 220 |
| Scripting 1 · 2 · 3 · 4 | 680 · 950 · 1 350 · 1 980 |

Un reto bloqueado te dice cuánta XP de entrenamiento te falta. Con **🐞 Debug** (en Entorno) todo está abierto.

### Si ya jugabas antes de este cambio

Al abrir el juego, tu perfil se actualiza una vez: **toda tu XP anterior pasa a ser XP de campaña** (no se cierra
ninguna etapa que tuvieras abierta) y las misiones que ya habías completado siguen completadas. La XP de
entrenamiento empieza en 0: los retos que ya habías terminado siguen abiertos; los demás se abren entrenando.

## La primera misión de cada etapa

La primera misión de cada etapa es un **tutorial**: el jefe de ese departamento te enseña cómo se juega en su
oficina y te da consejos de principiante sobre su motor (cómo conectarte, qué comandos usar primero, los errores
típicos). Las **3 primeras misiones** de PostgreSQL, Redis y MySQL te obligan a **conectarte a mano** en la
terminal, como haría un DBA de verdad:

```
psql -h 127.0.0.1 -p 55432 -U sqlquest -d sqlquest_lab        (contraseña: la tuya)
redis-cli -h 127.0.0.1 -p 56379 -n 1
mysql -h 127.0.0.1 -P 53306 -u root -p sqlquest_lab           (contraseña: la tuya)
```

Después la conexión es automática.

## Las sub-etapas de Scripting (Nexo)

| Sub-etapa | Misiones | Qué aprendes |
|---|---|---|
| 1 · Scripts y memoria persistente | 501–520 | Archivos, JSON, logs, constantes, conectar con la base, CSV, errores, failover |
| 2 · Apps de escritorio y framework Forja | 521–545 | Clases, repositorios, herencia, interfaces, contraseñas con hash, listas blancas, el framework Forja (migraciones, semillas, comandos, rutas, middleware) |
| 3 · ORM y repoblación desde archivos | 546–570 | Modelos, relaciones, N+1, transacciones del ORM, migraciones de datos, importar/exportar y restaurar volcados |
| 4 · La web del banco bajo ataque | 571–614 | API con Forja, Redis, inyección SQL, XSS, hashes, tokens, roles, IDOR, idempotencia, fuerza bruta, caché, réplicas, caídas |

Desde la sub-etapa 3 los proyectos trabajan contra un servidor real (**PostgreSQL o MySQL, a tu elección**) en
lugar de SQLite, guardan la configuración en un archivo **`.env`** y, a partir de su mitad, pueden aparecer
**incidentes** (ciberataques y averías) que tendrás que detectar y resolver. Desde la sub-etapa 4 entra también
**Redis** real. Todo esto está explicado en [09 · Seguridad, .env e incidentes](09-seguridad-env-incidentes.md).

## Experiencia, monedas y rango

- Cada misión da **XP** (de campaña o de entrenamiento, según la pestaña) y **monedas**. Las monedas pagan
  **pistas** (💡) y la **solución** (🔓). Repetir una misión ya premiada en esa pestaña da 10 monedas y 0 XP.
- El **rango** (de becario a DBA Maestro) sigue la XP total: campaña + entrenamiento.
- Los objetivos se comprueban solos contra la base real; no basta con que el código «parezca» bien.
- Terminar una misión sin pistas es la mejor forma de aprender: usa primero la ayuda interactiva, la clase y la
  guía del comando, que son gratis.
