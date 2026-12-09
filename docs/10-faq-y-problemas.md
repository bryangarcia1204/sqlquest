# 10 · Preguntas frecuentes y solución de problemas

## El juego y el entorno

**El boot dice que no encuentra Docker.**
Instala Docker o Podman (con el alias `docker`) y pulsa **⚙ Entorno → ⟳ Re-detectar y arrancar**. Mientras tanto
puedes jugar con el **sandbox propio** (SQLite y Redis emulado).

**Un servidor no responde o se quedó en un estado raro.**
**⚙ Entorno** → en ese servidor, **⏹ Detener** y **▶ Iniciar**; si sigue mal, **♻ Recrear desde cero** (borra solo
el laboratorio de ese contenedor). Desde la terminal del juego también puedes usar
`docker restart sqlquest-pg` (solo funciona con los contenedores del juego).

**¿El juego toca mis bases de datos?**
No. Solo usa sus contenedores en `127.0.0.1:55432/53306/56379`. Ignora a propósito cualquier PostgreSQL o MySQL
que tengas instalado.

**Quiero probar todas las misiones sin hacerlas en orden.**
**⚙ Entorno → 🐞 Debug (versión beta)**.

**¿Dónde está mi partida?**
En `perfil.json`, en la carpeta de datos de la aplicación (en Linux `~/.config/SQLQuest/`).

## En una misión

**«Tablas y datos» o el Diagrama salen vacíos.**
En PostgreSQL y MySQL primero hay que **conectarse** en la terminal (el panel te dice el comando). Al conectar, las
tablas, el diagrama y la oficina se cargan solos.

**He borrado datos que no debía.**
En las misiones SQL, **♻ Restaurar** devuelve la base al estado inicial. En el IDE de Nexo,
**♻ Restablecer BD** recrea la base de la misión (SQLite o PostgreSQL/MySQL); **♻ Restaurar proyecto** devuelve los
archivos de código.

**Mi SQL es correcto pero el objetivo no se marca.**
Los objetivos comprueban la base real: lee el objetivo exacto (valores, orden, nombres). Pulsa
**✔ Verificar misión**. Mira el visor de tabla para ver qué filas cambiaron de verdad.

**El editor subraya algo en amarillo pero funciona.**
Amarillo es un **aviso** (por ejemplo `UPDATE` sin `WHERE`, o `SELECT *`): funciona, pero puede no ser lo que
quieres. Rojo es error; azul información; los puntos grises son sugerencias. Pasa el ratón para leer el motivo.

**¿Cómo acepto la sugerencia gris?**
Con **Tab**. Con **Esc** la descartas.

**La oficina va muy rápida / muy lenta.**
Cambia la velocidad (½×–4×), páusala (⏸) o avanza paso a paso (⏭). «⟲» repite la última animación.

**Quiero volver a oír al jefe.**
Botón **🎩 Director**. La guía de la pantalla está en **❓ Cómo jugar**.

## En el IDE de Nexo

**El programa no termina.**
**■ Detener**. Un bucle infinito acaba solo con `ErrorLimite`.

**`ErrorNombre` con algo que sí existe en otro archivo.**
Falta el `use` (`use app.modelos.Cuenta;`) o la ruta no coincide con la carpeta. El linter te dice qué archivo buscó.

**`ErrorConexion` en las sub-etapas 3 y 4.**
Revisa el `.env` (`DB_URL`, `REDIS_URL`) y que los contenedores estén arrancados en **⚙ Entorno**. En las misiones de
failover el servidor principal está caído a propósito.

**Me aparece una alerta de seguridad en mitad de la misión.**
Es un **incidente**: lee la alerta, busca en TRÁFICO HTTP / TERMINAL qué está pasando y corrige el código. Ver
[09 · Seguridad, .env e incidentes](09-seguridad-env-incidentes.md).
