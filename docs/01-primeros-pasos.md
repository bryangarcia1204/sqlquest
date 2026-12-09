# 01 · Primeros pasos

## Qué necesitas

- La versión publicada (`publicado/linux-x64/SQLQuest`, o `./jugar.sh`) o el **SDK de .NET 10** para compilar.
- **Docker o Podman** para los servidores reales de PostgreSQL, MySQL y Redis. Sin ellos el juego sigue
  funcionando con su **sandbox propio** (SQLite y un emulador de Redis en memoria), pero las etapas de servidor
  son mucho mejores con los contenedores.

## Arrancar el juego

```bash
cd juego_csharp
./jugar.sh                 # o: ./publicado/linux-x64/SQLQuest
```

Al arrancar verás una terminal de *boot*: detecta Docker/Podman, crea o arranca tres contenedores y espera a que
acepten conexiones:

| Contenedor | Servidor | Puerto en tu PC |
|---|---|---|
| `sqlquest-pg` | PostgreSQL 16 | 127.0.0.1:55432 |
| `sqlquest-mysql` | MySQL 8.4 | 127.0.0.1:53306 |
| `sqlquest-redis` | Redis 7 | 127.0.0.1:56379 |

> 🔐 **Primer arranque:** el juego te pide una contraseña para tus servidores de PostgreSQL y MySQL (mínimo 8
> caracteres: letras sin tilde, números y `_ . -`). Solo se guarda en tu equipo; si la olvidas, la ves en
> **⚙ Entorno**. Si vienes de la versión 6.4 o anterior, se conserva la de siempre (`sqlquest`).

Credenciales del laboratorio: usuario `sqlquest`, la **contraseña que eliges en el primer arranque**, base `sqlquest_lab` (en MySQL el usuario
es `root`). Los contenedores solo escuchan en `127.0.0.1`, no montan carpetas de tu ordenador y tienen la memoria y
la CPU limitadas. El juego **nunca** se conecta a un PostgreSQL o MySQL que tengas instalado aparte.

## El entorno virtual (⚙ Entorno)

Desde el menú principal (**⚙ Entorno** o `> entorno__virtual()`):

- **⟳ Re-detectar y arrancar** / **⏹ Detener todo**: controlar los contenedores.
- Por servidor: **▶ Iniciar**, **⏹ Detener** y **♻ Recrear desde cero** (borra ese laboratorio y lo crea limpio).
- **🧪 Usar sandbox propio** / **🐳 Usar Docker**: forzar el modo sin contenedores o volver a ellos.
- **🎓 Modo profesor**: abre todas las etapas (para dar clase).
- **🐞 Debug (versión beta)**: abre **todas las misiones de todas las etapas** para probarlas sin completar las
  anteriores. Aparece una franja rosa en el menú mientras está activo. Desmárcalo para volver a la progresión normal.

## Tu perfil

El progreso (misiones completadas, XP, monedas, pistas compradas, guías vistas) se guarda solo en
`perfil.json`, dentro de la carpeta de datos de la aplicación (en Linux, `~/.config/SQLQuest/`). Ahí también están
las bases SQLite de las misiones (`bases/`) y los proyectos del IDE de Nexo (`nexo/misionNNN/`).

- **Reiniciar perfil**: menú principal → `> reiniciar__perfil()` (pide confirmación).
- Puedes copiar `perfil.json` para llevarte tu partida a otro ordenador.

## Controles útiles

| Tecla | Qué hace |
|---|---|
| `Ctrl+Enter` o `F5` | Ejecutar el editor |
| `F10` | Un paso (modo Banco) |
| `Tab` | Aceptar la sugerencia gris del editor |
| `Esc` | Descartar la sugerencia / menú de pausa |
| `Ctrl +` / `Ctrl −` / `Ctrl 0` | Zoom de la interfaz |
| `Ctrl+S` | Guardar (IDE de Nexo) |

## Tu primer minuto

1. Pulsa `> jugar()` en el menú. Empiezas en la etapa **SQLite**, en la sucursal de BANCOMAX.
2. El **director de la sucursal** te explica el encargo (puedes saltarlo y repetirlo con «🎩 Director»).
3. La primera vez se abre la **guía en vivo** («❓ Cómo jugar»), que recorre la pantalla panel por panel.
4. Lee el **ticket** (derecha), mira los **objetivos** (izquierda), escribe SQL y pulsa `Ctrl+Enter`.
5. Mira la oficina: los empleados hacen con fichas de papel exactamente lo que ha hecho tu SQL.
