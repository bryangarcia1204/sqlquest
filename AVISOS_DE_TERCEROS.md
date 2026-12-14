# Avisos de terceros

SQLQuest (© 2026 Florat Estudios · Brayan Garcias, [PolyForm Noncommercial 1.0.0](LICENSE.md)) se apoya en el
software libre que se lista abajo. Cada componente conserva **su propia licencia**; los textos completos están en
la carpeta [`licencias/`](licencias/), que también viaja dentro de los paquetes del juego.

La licencia no comercial de SQLQuest se aplica **solo al código y contenido propios del juego**; nunca restringe
los derechos que estas licencias te dan sobre cada componente.

## Bibliotecas del juego (NuGet, enlazadas en el ejecutable)

| Componente | Versión | Licencia | Texto |
|---|---|---|---|
| Avalonia UI (Avalonia, Desktop, Skia, X11, Win32, FreeDesktop, Native, Themes.Fluent…) | 11.3.23 | MIT | `licencias/Avalonia.txt` |
| AvaloniaEdit | 11.3.0 | MIT | `licencias/AvaloniaEdit.txt` |
| Fuente Inter (Avalonia.Fonts.Inter) | 11.3.23 | SIL Open Font License 1.1 | `licencias/Inter-OFL.txt` |
| SkiaSharp / HarfBuzzSharp | 2.88.9 / 8.3.1.1 | MIT | `licencias/SkiaSharp.txt` |
| Microsoft.Data.Sqlite, .NET runtime y bibliotecas Microsoft.Extensions.* | 10.0 / 11.0 | MIT | `licencias/dotnet.txt` |
| SQLitePCLRaw (bundle_e_sqlite3) | 2.1.13 | Apache-2.0 | `licencias/Apache-2.0.txt` |
| SQLite | (incluido en SQLitePCLRaw) | Dominio público | — |
| Npgsql | 11.0.0 | PostgreSQL License | `licencias/Npgsql.txt` |
| MySqlConnector | 2.6.2 | MIT | `licencias/MySqlConnector.txt` |
| Silk.NET (Core, OpenAL) | 2.23.0 | MIT | `licencias/Silk.NET.txt` |
| OpenAL Soft (Silk.NET.OpenAL.Soft.Native, biblioteca dinámica) | 1.23.1 | LGPL-2.0-or-later | `licencias/OpenAL-Soft.txt` · fuente: <https://github.com/kcat/openal-soft/tree/1.23.1> |
| NLayer (decodificador MP3) | 3.0.1 | MIT | `licencias/NLayer.txt` |
| Tmds.DBus.Protocol, MicroCom.Runtime | 0.21.3 / 0.11.0 | MIT | `licencias/dotnet.txt` (texto MIT equivalente) |
| CefGlue (CefGlue.Next.Avalonia, Common, Core, BrowserProcess.Core): enlace .NET de CEF para el navegador del IDE | 156.8078.80 | MIT | `licencias/CefGlue.txt` |
| ReactiveUI, ReactiveUI.Avalonia, Splat, DynamicData, System.Reactive (dependencias de CefGlue) | 23.2.28 / 11.4.13 / 19.4.1 / 9.4.31 / 6.1.0 | MIT | `licencias/ReactiveUI.txt` |

OpenAL Soft se carga como biblioteca dinámica separada (`libopenal.so` / `soft_oal.dll`): puedes sustituirla por tu
propia versión compilada, como permite la LGPL.

## Navegador integrado (`navegador/`)

El navegador del IDE de Nexo (panel «🧭 Navegador», para ver tu web Forja con JavaScript) es **Chromium Embedded
Framework (CEF)** incluido en la carpeta `navegador/` de los paquetes: `libcef.so` / `libcef.dll` y sus recursos
(`*.pak`, `icudtl.dat`, `v8_context_snapshot.bin`, SwiftShader/Vulkan y los idiomas es, es-419 y en-US). Son los
binarios oficiales sin modificar de los paquetes NuGet `cef.runtime.linux-x64` / `cef.runtime.win-x64` 156.0.15.
Solo abre el servidor local del juego (127.0.0.1).

| Componente | Versión | Licencia | Texto | Código fuente |
|---|---|---|---|---|
| Chromium Embedded Framework (CEF) | 156.0.15 | BSD-3-Clause | `licencias/CEF.txt` | <https://github.com/chromiumembedded/cef> |
| Chromium | 156.0.8078.80 | BSD-3-Clause, más las licencias de sus componentes de terceros | `licencias/Chromium.txt`; la lista completa de componentes y licencias se ve en el propio navegador integrado escribiendo `chrome://credits` en su barra de dirección | <https://chromium.googlesource.com/chromium/src/+/refs/tags/156.0.8078.80> |

## Servidores incluidos en los paquetes (`servidores/`)

Son programas **independientes** que el juego arranca en tu equipo; no se enlazan con el juego (agregación).

| Servidor | Versión | Licencia | Texto | Código fuente |
|---|---|---|---|---|
| PostgreSQL (binarios portables de theseus-rs) | 16.16 | PostgreSQL License | `licencias/PostgreSQL.txt` | <https://www.postgresql.org/ftp/source/v16.16/> |
| MySQL Community Server | 8.4.10 | GPL-2.0 (con excepciones de Oracle) | `licencias/MySQL.txt` | <https://github.com/mysql/mysql-server/tree/mysql-8.4.10> · <https://downloads.mysql.com/archives/community/> |
| Redis para Windows (solo paquete Windows, compilación msys2 de redis-windows) | 7.2.16 | BSD-3-Clause (Redis) · Apache-2.0 (empaquetado) | `licencias/Redis.txt`, `licencias/redis-windows.txt` | <https://github.com/redis/redis/tree/7.2.16> · <https://github.com/redis-windows/redis-windows> |
| Runtime msys2 y OpenSSL que acompañan a Redis (Windows) | — | LGPL-3.0 (msys2-runtime) · Apache-2.0 (OpenSSL) | `licencias/OpenSSL.txt` | <https://github.com/msys2/msys2-runtime> |
| Runtime de Visual C++ (`vcruntime140*.dll`, `msvcp140*.dll`, solo Windows) | 14.x | Archivos redistribuibles de Microsoft Visual Studio | — | Copia «app-local» permitida por Microsoft: <https://learn.microsoft.com/cpp/windows/redistributing-visual-cpp-files> |

**Oferta de código fuente (GPL/LGPL):** el código fuente exacto de MySQL 8.4.10, OpenAL Soft 1.23.1 y msys2-runtime
está en los enlaces anteriores. Si alguno dejara de estar disponible, Florat Estudios te facilitará una copia
durante al menos tres años desde la publicación de esta versión: abre una incidencia en el repositorio del juego.

MySQL es una marca de Oracle; PostgreSQL, de la PostgreSQL Community Association; Redis, de Redis Ltd. SQLQuest no
está afiliado, patrocinado ni respaldado por ninguno de ellos.

## Contenido del juego

- **BANCOMAX**, sus personajes, clientes y datos son ficticios. Cualquier parecido con entidades reales es casual.
- **Música**: los paquetes publicados **no incluyen música**. La carpeta `Musica/` viene vacía (con
  `LEEME.txt`) para que cada jugador ponga sus propios `.mp3`. Los efectos de sonido son sintetizados por el
  propio juego (`Services/Audio/Sintetizador.cs`).
- Logo, lenguaje **Nexo**, framework **Forja**, misiones, manual y curso incluido: © 2026 Florat Estudios.
