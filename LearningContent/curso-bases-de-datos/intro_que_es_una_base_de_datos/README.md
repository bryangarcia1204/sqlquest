# Introducción: ¿qué es una base de datos?

Antes de instalar nada y antes de escribir una sola línea de SQL, conviene tener claro **qué problema resuelve una
base de datos**. Esta clase es como la primera clase de un curso de programación: ideas, vocabulario y un mapa
mental para todo lo que viene después.

---

## 1. Datos, información y conocimiento

- **Dato**: un hecho suelto, sin contexto. `1250.50`, `"Ana"`, `2026-12-01`.
- **Información**: datos con contexto que responden una pregunta. *«Ana tiene 1250,50 € en su cuenta a 1 de diciembre».*
- **Conocimiento**: lo que decides con esa información. *«Ana puede pedir el préstamo».*

Una base de datos guarda **datos** de forma que se puedan convertir en **información** de manera rápida, fiable y
sin contradicciones.

## 2. Definición

> Una **base de datos** es un conjunto **organizado** de datos **relacionados entre sí**, guardado de forma
> **persistente** (sobrevive al apagar el equipo) y pensado para que **muchos usuarios y programas** lo consulten y
> lo modifiquen a la vez **sin estropearlo**.

Cada palabra en negrita importa:

| Palabra | Qué significa | Ejemplo en un banco |
|---|---|---|
| Organizado | Los datos siguen una estructura conocida | Toda cuenta tiene número, titular y saldo |
| Relacionados | Unos datos apuntan a otros | Un movimiento pertenece a una cuenta |
| Persistente | No se pierde al cerrar el programa | El saldo sigue ahí mañana |
| Concurrente | Muchos a la vez | 500 cajeros consultando al mismo tiempo |
| Íntegro | Nunca queda a medias ni contradictorio | Una transferencia no resta sin sumar |

## 3. ¿Por qué no usar simplemente archivos o una hoja de cálculo?

Puedes guardar clientes en un `.txt` o en Excel… hasta que el sistema crece. Entonces aparecen los problemas:

1. **Duplicados e incoherencias**: la dirección de Ana está en tres archivos y en uno quedó vieja.
2. **Accesos simultáneos**: dos personas guardan el mismo archivo a la vez y una pierde sus cambios.
3. **Búsquedas lentas**: encontrar un cliente entre 10 millones de líneas, leyendo una por una.
4. **Fallos a mitad**: se va la luz cuando se había restado el dinero pero no sumado en la otra cuenta.
5. **Seguridad**: o tienes acceso a todo el archivo o a nada.

Una base de datos resuelve cada uno de esos problemas con herramientas concretas que verás en el curso:
**claves e integridad** (1), **control de concurrencia** (2), **índices** (3), **transacciones** (4) y
**usuarios y permisos** (5).

## 4. Base de datos, SGBD y servidor: no son lo mismo

- **Base de datos**: los datos en sí (tablas, filas…).
- **SGBD** (*Sistema Gestor de Bases de Datos*, en inglés DBMS): el **programa** que guarda, protege y consulta
  esos datos. PostgreSQL, MySQL, SQLite, Redis y MongoDB son SGBD. También se les llama *motores*.
- **Servidor**: la máquina o el proceso donde corre el SGBD, al que se conectan los clientes.

Analogía: la **biblioteca** (base de datos) tiene libros; el **bibliotecario** (SGBD) sabe dónde está cada uno, quién
puede llevárselo y apunta cada préstamo; el **edificio** (servidor) es donde todo eso ocurre.

```
  Tu programa  ──(SQL por la red)──▶  Servidor ── SGBD (PostgreSQL) ── archivos de la base
  (cliente)    ◀──(filas de vuelta)──
```

SQLite es la excepción que confirma la regla: no hay servidor, el motor va **dentro** de tu programa y la base es un
único archivo. Por eso se usa en móviles, navegadores… y en las primeras misiones de SQLQuest.

## 5. El modelo relacional en cinco palabras

La familia más usada (y la de casi todo este curso) organiza los datos en **tablas**:

```
  clientes                          cuentas
  ┌────┬────────────┬────────┐      ┌───────┬────────────┬─────────┐
  │ id │ nombre     │ ciudad │      │ id    │ cliente_id │ saldo   │
  ├────┼────────────┼────────┤      ├───────┼────────────┼─────────┤
  │ 1  │ Ana Torres │ Quito  │◀─────│ 1001  │ 1          │ 1250.50 │
  │ 2  │ Luis Gómez │ Lima   │◀─────│ 1002  │ 2          │  300.00 │
  └────┴────────────┴────────┘      └───────┴────────────┴─────────┘
```

| Término | Qué es | En el ejemplo |
|---|---|---|
| **Tabla** (entidad) | Un tipo de cosa que guardas | `clientes`, `cuentas` |
| **Columna** (atributo) | Una característica, con un tipo de dato | `nombre` (texto), `saldo` (decimal) |
| **Fila** (registro) | Un elemento concreto | Ana Torres |
| **Clave primaria** (PK) | Identifica cada fila sin repetirse | `clientes.id` |
| **Clave foránea** (FK) | Apunta a la PK de otra tabla | `cuentas.cliente_id` → `clientes.id` |

Las claves foráneas son lo que hace *relacional* al modelo: en vez de copiar el nombre de Ana en cada cuenta, la
cuenta guarda solo su `id`. Si Ana cambia de nombre, se cambia en **un solo sitio**.

## 6. ¿Cómo se habla con una base de datos? SQL

**SQL** (*Structured Query Language*) es el idioma estándar de las bases relacionales. Es **declarativo**: dices
*qué* quieres, no *cómo* buscarlo; el SGBD decide el camino más rápido.

```sql
SELECT nombre, ciudad          -- qué columnas quiero
FROM clientes                  -- de qué tabla
WHERE ciudad = 'Quito';        -- con qué condición
```

Sus órdenes se agrupan por para qué sirven:

- **Consultar**: `SELECT`.
- **Cambiar datos**: `INSERT`, `UPDATE`, `DELETE`.
- **Definir la estructura**: `CREATE`, `ALTER`, `DROP`.
- **Controlar el acceso**: `GRANT`, `REVOKE`.
- **Transacciones**: `BEGIN`, `COMMIT`, `ROLLBACK`.

## 7. Transacciones: todo o nada

Una **transacción** agrupa varias operaciones que deben ocurrir juntas. La transferencia de 100 € de Ana a Luis son
dos cambios: restar a Ana y sumar a Luis. Si el segundo falla, el primero se deshace. Las bases relacionales
garantizan las propiedades **ACID**:

- **A**tomicidad: todo o nada.
- **C**onsistencia: las reglas (claves, `CHECK`…) se cumplen siempre.
- A**I**slamiento: las transacciones simultáneas no se pisan.
- **D**urabilidad: lo confirmado (`COMMIT`) sobrevive a un apagón.

## 8. No todo es relacional: las familias NoSQL

| Familia | Cómo guarda | Ejemplo | Para qué brilla |
|---|---|---|---|
| Relacional | Tablas con esquema fijo | PostgreSQL, MySQL, SQLite | Dinero, inventario, todo lo que exige integridad |
| Clave-valor | Un valor por clave, en memoria | Redis | Caché, sesiones, colas, rankings |
| Documental | Documentos JSON flexibles | MongoDB | Catálogos, perfiles con campos variables |
| Grafos | Nodos y relaciones | Neo4j | Redes sociales, recomendaciones |

No compiten: una aplicación real suele combinar varias. En BANCOMAX, el dinero vive en PostgreSQL/MySQL y los saldos
más consultados se cachean en Redis.

## 9. ¿Quién trabaja con bases de datos?

- **Desarrollador/a**: escribe las consultas que usa la aplicación (lo harás con Nexo y su ORM).
- **Analista de datos**: consulta y resume para tomar decisiones.
- **DBA** (*Database Administrator*): diseña, protege, optimiza y hace copias de seguridad. Es el puesto al que
  asciendes en SQLQuest.

## 10. Mapa del curso

1. **Instalación**: prepara un motor y comprueba que responde.
2. **Fundamentos SQL**: tablas, `SELECT`, `INSERT`, `UPDATE`, `DELETE`.
3. **SQL intermedio**: `JOIN`, agregaciones, transacciones.
4. **Diseño**: modelar entidades y normalizar.
5. **ORM y seguridad**: usar la base desde un programa sin inyecciones.
6. **NoSQL**: MongoDB y Redis.
7. **Proyecto BANCOMAX**: todo junto.

## Comprueba que lo has entendido

1. ¿Qué diferencia hay entre una base de datos y un SGBD?
2. Nombra tres problemas de guardar los datos de un banco en una hoja de cálculo.
3. En las tablas del ejemplo, ¿qué columna es clave foránea y a qué apunta?
4. ¿Por qué una transferencia debe ser una transacción?
5. ¿Qué familia de base de datos usarías para guardar sesiones de usuario que caducan? ¿Por qué?

<details>
<summary>Respuestas</summary>

1. La base de datos son los datos; el SGBD es el programa que los gestiona.
2. Duplicados/incoherencias, cambios simultáneos que se pisan, búsquedas lentas, fallos a mitad, permisos de todo o nada.
3. `cuentas.cliente_id`, que apunta a `clientes.id`.
4. Porque restar y sumar deben ocurrir juntas: si una falla, la otra se deshace (atomicidad).
5. Clave-valor (Redis): es rápida, en memoria, y las claves pueden caducar solas (`EXPIRE`).
</details>
