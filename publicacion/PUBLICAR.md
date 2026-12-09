# Cómo publicar SQLQuest

Guía para Florat Estudios. Orden recomendado: **1 · paquetes → 2 · GitHub → 3 · web → 4 · itch.io**.

> 🤖 **CI/CD automático** (`.github/workflows/ci-cd.yml`): desde la 6.5.0 los pasos 1 y 2 los hace GitHub solo.
> - **Cada push o pull request:** compila y pasa las pruebas (`./verificar_todo.sh rapido`).
> - **Cada push a `main` con las pruebas en verde:** sube la versión, empaqueta Linux y Windows (descarga los
>   servidores con `descargar_servidores.sh` y comprueba su SHA-256) y publica la Release `vX.Y.Z` con
>   `SHA256SUMS.txt`. Las notas salen de `publicacion/notas-vX.Y.Z.md` si existe, o de los commits.
> - **Versión:** normalmente sube el parche (6.5.0 → 6.5.1). Con `[menor]` o `[mayor]` en el mensaje del commit,
>   6.5.3 → 6.6.0 / 7.0.0. Si `<Version>` del `.csproj` va por delante de la última Release, se usa esa.
> - **`[sin release]`** en el mensaje del commit: solo pruebas, no se publica nada.
> - **A mano:** GitHub → *Actions* → *CI/CD* → *Run workflow* (elige parche, menor o mayor).
>
> Los pasos de abajo siguen sirviendo para empaquetar y publicar desde tu equipo.

> 🎵 **Música:** los paquetes salen sin MP3 (`CopyToPublishDirectory=Never` en el `.csproj`): la banda
> sonora local no tiene una licencia que permita redistribuirla. Cada jugador pone la suya en `Musica/`.

## 1 · Paquetes

```bash
./verificar_todo.sh rapido      # que todo compile y pase
./empaquetar.sh                 # publicado/SQLQuest-windows-x64.zip y SQLQuest-linux-x64.tar.gz
./preparar_web.sh               # publicado/SHA256SUMS.txt y web/descargas/ (enlaces duros, sin ocupar más)
```

Cada paquete ya lleva `LICENSE.md`, `AVISOS_DE_TERCEROS.md`, `licencias/`, `LEEME.txt` con los créditos y
`.itch.toml` (la app de itch.io sabe qué ejecutable lanzar).

## 2 · GitHub (código + descargas)

Los paquetes pesan más de 100 MB: **no** se suben al repositorio (ya están en `.gitignore`), sino como archivos de
una **Release**, que admite hasta 2 GB por archivo.

```bash
git init -b main && git add . && git commit -m "SQLQuest 6.5.0"
gh repo create sqlquest --public --source . --push
gh release create v6.5.0 --title "SQLQuest 6.5.0" --notes-file publicacion/notas-v6.5.0.md \
  publicado/SQLQuest-windows-x64.zip publicado/SQLQuest-linux-x64.tar.gz publicado/SHA256SUMS.txt
```

En el repositorio: *About* → descripción «Juego para aprender bases de datos trabajando en un banco», web (la URL de
la página del paso 3) y temas: `sql`, `database`, `educational-game`, `postgresql`, `mysql`, `redis`, `sqlite`,
`avalonia`, `dotnet`, `spanish`.

## 3 · Página web (`web/`)

1. En `web/index.html`, busca `const ENLACES` y rellena `github` con la URL del repositorio (y `itch` cuando
   tengas la página de itch.io). Con `github` relleno, los botones descargan de la **última Release**.
2. Publica la carpeta `web/` en cualquier hosting estático. En **Vercel** (como tu portafolio):
   ```bash
   cd web && npx vercel --prod      # .vercelignore deja fuera descargas/
   ```
   o en el panel de Vercel: *Add New → Project*, el repositorio y **Root Directory = `web`** (sin build).
3. Si tu hosting admite archivos grandes y prefieres servir tú las descargas, deja `github` vacío y sube también
   `web/descargas/`.

Vista previa local: `python3 -m http.server -d web 8080` → <http://localhost:8080>.

## 4 · itch.io

1. *Upload new project* con los datos de [`ITCH.md`](ITCH.md) (textos listos para pegar).
2. Imágenes: portada `web/img/portada-itch.png` (630×500), capturas `web/img/0*.png`, imagen para redes
   `web/img/compartir.png`.
3. Sube los paquetes con **butler** (actualizaciones parciales y la app de itch):
   ```bash
   butler login
   butler push publicado/SQLQuest-windows-x64 florat-estudios/sqlquest:windows --userversion 6.5.0
   butler push publicado/SQLQuest-linux-x64   florat-estudios/sqlquest:linux   --userversion 6.5.0
   ```
   (cambia `florat-estudios/sqlquest` por tu usuario y proyecto de itch). Los canales `windows` y `linux` marcan
   la plataforma automáticamente. También vale subir los `.zip`/`.tar.gz` a mano en *Uploads*.
4. Pon la URL de itch.io en `ENLACES.itch` de la web y en la descripción del repositorio.

## Nueva versión

1. Sube `<Version>` en `SQLQuest/SQLQuest.csproj` (y las de Assembly/File), añade la entrada en `CHANGELOG.md`.
2. Repite los pasos 1, 2 (`gh release create vX.Y.Z …`) y 4 (`--userversion X.Y.Z`). La web no cambia: siempre
   apunta a la última Release. Actualiza solo la etiqueta de versión y los tamaños del `index.html` si cambian.
