# 02 · Cómo jugar

## El menú principal

- `> continuar()` y `> jugar()` abren la siguiente misión disponible de la pestaña que tengas elegida.
- Arriba eliges la **etapa** (SQLite, PostgreSQL, Redis, MySQL, Scripting); debajo, la **pestaña**. Todas las
  etapas, SQLite incluida, tienen las mismas cuatro:

| Pestaña | Qué es | Qué XP da | Qué abre |
|---|---|---|---|
| **▶ Campaña** | La historia en orden | **XP de campaña** | Las **etapas** siguientes |
| **🧩 Estudiante** | Las misiones con huecos guiados, paso a paso | **XP de entrenamiento** de la etapa | Los **retos** de la etapa |
| **🏢 Empresarial** | Las mismas misiones escribiendo todo tú, sin ayudas | **XP de entrenamiento** de la etapa | Los **retos** de la etapa |
| **⚔ Retos** (desafíos) | Encargos difíciles que mezclan temas; no van en orden | **XP de campaña** | Completarlos **todos** abre la siguiente etapa |

- `> guia__y__clases()` abre la **guía visual** del curso y **📖 Manual** abre este manual.

## Dos tipos de experiencia

- **🏆 XP de campaña**: la ganas en la pestaña Campaña y en los Retos. Es la que **abre etapas**.
- **🎓 XP de entrenamiento**: la ganas en Estudiante y Empresarial, y es **de cada etapa** (en Scripting, de cada
  sub-etapa). Es la que **abre los retos** de esa etapa: más o menos al terminar la mitad de uno de los dos modos.
  Nunca abre etapas.
- Las dos **no se suman** para desbloquear nada. Tu **rango** sí usa la suma (XP total).
- Cada misión premia **una vez por pestaña**: la primera vez en Campaña, la primera en Estudiante y la primera en
  Empresarial dan su XP; repetirla después da solo 10 monedas.
- La cabecera muestra las dos (`🏆 XP campaña 640 · 🎓 XP entrenamiento 180`) y, en cada etapa, cuánta XP de
  entrenamiento llevas y cuánta abre sus retos. Al terminar una misión verás qué XP has ganado
  («+80 XP de campaña» o «+80 XP de entrenamiento (PostgreSQL)»).

## Las pestañas de la etapa SQLite

| Pestaña | Misiones | Cómo se juega |
|---|---|---|
| **▶ Campaña** | Las 22 misiones principales del **Banco plug-and-play** (las primeras en SQLite, las últimas en PostgreSQL) | Montas el programa SQL arrastrando **fichas** de palabras clave (SELECT, FROM, WHERE…) y escribes tú las tablas, columnas y valores. `F10` ejecuta sentencia a sentencia. |
| **🧩 Estudiante** | Las 14 misiones clásicas | Completas huecos dentro de SQL auténtico, paso a paso, con la explicación de cada concepto. |
| **🏢 Empresarial** | Las 14 misiones clásicas | Escribes el SQL tú solo en la consola del banco, como en un trabajo real. |
| **⚔ Retos** | Los 12 **contratos aleatorios** del Banco (PostgreSQL) | Como la campaña del Banco, pero más difíciles. |

## La pantalla de misión

```
┌ izquierda ─────────┬ centro ─────────────────────────────┬ derecha ─────────────┐
│ OBJETIVOS          │ LA OFICINA (animada)  │ VISOR TABLA  │ TICKET DE LA MISIÓN  │
│ TABLAS Y DATOS     │───────────────────────┴──────────────│ GUÍA DEL COMANDO     │
│ ⌨ COMANDOS …       │ EDITOR / Diagrama / Datos / Clase    │ AYUDA INTERACTIVA    │
│ HERRAMIENTAS       │ TERMINAL (psql, mysql, redis-cli…)   │ PREGUNTAS FRECUENTES │
└────────────────────┴──────────────────────────────────────┴──────────────────────┘
```

- **Objetivos**: se marcan solos cuando los cumples; «✔ Verificar misión» los vuelve a comprobar.
- **Ticket**: la historia y la tarea concreta. Léelo entero: suele decir qué tabla, qué columnas y qué valores.
- **Terminal**: un cliente real (`psql`, `mysql`, `redis-cli`, `sqlite3`) con historial. Escribe `ayuda` para ver
  todo lo que entiende (metacomandos, `pg_dump`, `mysqldump`, `docker start|stop|restart|logs` de los
  contenedores del juego…).
- **Pestañas del centro**: el editor (o los pasos guiados), **◈ Diagrama** (tablas, claves y relaciones; doble clic
  en una tabla la consulta), **▦ Datos**, **📖 Clase** (la lección de la misión) y **⟨/⟩ Uso real** (lo mismo en
  Python/PHP/Node).
- **Pistas y solución**: cuestan monedas (💡 Pista, 🔓 Solución). Las pistas compradas quedan en su panel.
- **Ayuda interactiva**: escribe una pregunta («¿qué es un LEFT JOIN?») y busca en los apuntes del curso y en
  las clases de las misiones.

## La oficina y el jefe de departamento

Cada etapa tiene su propia oficina y su jefe:

| Etapa | Oficina | Quién te habla |
|---|---|---|
| SQLite, PostgreSQL, MySQL | Back-office de la sucursal: archivadores = tablas, fichas = filas | El director de la sucursal |
| Redis | Cámara acorazada: cajas de seguridad = claves, etiqueta de color = tipo | La jefa de la cámara |
| Scripting (Nexo) | Centro de desarrollo: racks = tablas, programadores | El jefe de desarrollo |

Lo que ves es lo que ha hecho tu código, con los **datos reales**:

- `SELECT`: un empleado saca las fichas; las que no cumplen el `WHERE` van a la trituradora y el informe llega a
  la ventanilla. Si pides solo algunas columnas, reorganiza las fichas en la mesa; con `SELECT *` las entrega tal cual.
- `INSERT` llega por mensajería, `UPDATE` se sella en la mesa de operaciones, `DELETE` tritura, `CREATE TABLE`
  trae un archivador nuevo y `DROP` lo retira.
- En Redis, `EXPIRE` pone un reloj de arena a la caja y al caducar va al horno de expiración.
- Controles: ▶ ⏸ ⏭ (paso a paso) ⟲ (repetir) y la velocidad ½×–4×. «🎩 Director» repite la explicación.
- **📋 Tabla** abre el **visor en vivo**: la tabla con cada fila coloreada (cumple el filtro, descartada, nueva,
  modificada con la celda en ámbar, borrada tachada). Pulsa un archivador para verlo.

## Fichas arrastrables

- **🗂 Tablas y datos**: los nombres de las tablas, sus columnas y valores reales. Arrástralos al editor, a la
  terminal o a un hueco; tócalos para ver la tabla en el visor. En PostgreSQL y MySQL aparecen **después de
  conectarte** en la terminal.
- **⌨ Comandos …**: todos los comandos del motor guardados en **archivadores desplegables** (explorar la base,
  consultar, filtrar, agrupar, unir tablas, funciones, modificar datos, estructura, índices y vistas, transacciones,
  usuarios y permisos, avanzado, programar en la base, JSON; en Redis por tipo de dato). Los de la misión van en
  morado y su archivador viene abierto (★). Al tocar uno, **📘 Guía del comando** explica qué hace, cómo se escribe,
  un ejemplo y los cuidados, con botones para insertarlo.

## El editor inteligente (como VS Code)

- **Linter en vivo**: en cada pulsación subraya con una línea ondulada `~~~`:
  rojo = error, amarillo = aviso, azul = información, puntos grises = sugerencia. Pasa el ratón por encima para leer
  el mensaje; la barra inferior cuenta los problemas (`✖ 1 ⚠ 2 ● 1`).
- **Autocompletado fantasma**: lo que falta aparece en gris; **Tab** lo escribe, **Esc** lo descarta
  (`ORD` → `ORDER BY`, `db.con` → `db.conectar`).
- **Colores con significado**: tablas, columnas y funciones en SQL; cada clave de Redis con el color de su tipo;
  cada variable de Nexo según su tipo.
- **Tarjeta al pasar el ratón** (Nexo): firma, qué hace, qué devuelve y un ejemplo, también para tus propias
  funciones (el comentario `//` que pongas encima sale en la tarjeta).

## Guía en vivo

«❓ Cómo jugar» recorre la pantalla resaltando cada panel. Sale sola la primera vez y puedes repetirla cuando
quieras. En la primera misión de cada etapa, el jefe de ese departamento te da además consejos de principiante
para su motor.
