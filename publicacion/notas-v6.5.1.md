## SQLQuest 6.5.1 · 🔧 Más fiable: transacciones, servidores y un linter de Nexo que avisa antes

**Aprende bases de datos trabajando en un banco.** Descomprime y juega: no hay que instalar nada.

### Descargas
| Sistema | Archivo |
|---|---|
| 🪟 Windows 10/11 x64 | `SQLQuest-windows-x64.zip` → doble clic en `SQLQuest.exe` |
| 🐧 Linux x64 | `SQLQuest-linux-x64.tar.gz` → «SQLQuest · Jugar» o `./jugar.sh` |

Comprueba la descarga con `SHA256SUMS.txt` (`sha256sum -c SHA256SUMS.txt`).

### Novedades
- 🧭 **El linter de Nexo avisa antes de ejecutar** de lo mismo que comprueba el intérprete: tipos de los campos de
  clase, `self.x = …`, `priv`, `const`, métodos que no existen («¿Quisiste decir…?»), argumentos de funciones y
  constructores, `return` y `null` sin `?`. Ya se pueden anotar los tipos del juego: `let c: Conexion = …`.
- 🎞 **La pantalla de misión cumplida espera a la oficina**: ya no corta la animación de tu última sentencia.
- 🪟 **Una sola ventana del juego a la vez**: dos compartían perfil y servidores y se podía perder progreso.

### Correcciones
- PostgreSQL: `BEGIN; SET TRANSACTION ISOLATION LEVEL …` ya funciona, y una lectura interna del juego ya no aborta
  tu transacción. Tampoco se puede terminar una misión sin `COMMIT` usando `SAVEPOINT` o `autocommit = 0`.
- El modo Banco ya no se queda bloqueado si el motor falla de forma inesperada, y al pasar de misión no arrastra la
  anterior.
- `reiniciar__perfil()` pide confirmación antes de borrar tu progreso.
- La terminal ya no se queda esperando con un apóstrofo escapado o dentro de un comentario.
- Servidores: si los contenedores se crearon con otra contraseña, el juego lo detecta al momento y la adopta; al
  cerrar durante la primera inicialización ya no quedan procesos sueltos; «Recrear» ya no puede dejar datos rotos.
- Restaurar volcados de MySQL (`/*!40014 … */`), contraseña fuera de la línea de órdenes en `mysqldump`, copiar al
  portapapeles sin cerrar el juego, la tarjeta del modo Banco en la Guía, `SET k v EX` en el emulador de Redis y la
  versión que mostraban los créditos.
- Volver de la Guía, el Manual o el Entorno ya no repite el discurso del director ni la animación.

Historial completo en `CHANGELOG.md`.

© 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/ · Licencia PolyForm Noncommercial 1.0.0
