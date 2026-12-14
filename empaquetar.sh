#!/usr/bin/env bash
# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
# © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
# ============================================================
#  SQLQuest — Paquetes listos para jugar (Linux y Windows)
#
#  Cada paquete lleva DENTRO todo lo necesario:
#    · el juego con su runtime de .NET (no hay que instalar .NET)
#    · servidores/ con PostgreSQL 16 y MySQL 8.4 portables
#      (y Redis 7.2 en Windows; en Linux se usa el emulador Redis del juego)
#  Sin Docker y sin instalar nada: se descomprime y se juega.
#
#  Uso:  ./empaquetar.sh            (los dos)
#        ./empaquetar.sh linux      (solo Linux)
#        ./empaquetar.sh windows    (solo Windows)
#  Necesita: SDK de .NET. Los servidores se descargan solos en
#  empaquetado/descargas/ (descargar_servidores.sh, con su SHA-256).
#  SQLQUEST_VERSION=6.5.3 ./empaquetar.sh  fuerza la versión (la usa el CI/CD)
# ============================================================
set -euo pipefail
cd "$(dirname "$0")"
RAIZ=$PWD
DESC=$RAIZ/empaquetado/descargas
TRAB=$RAIZ/empaquetado/trabajo
SAL=$RAIZ/publicado
QUE="${1:-todo}"
VERSION=${SQLQUEST_VERSION:-$(sed -n "s:.*<Version>\(.*\)</Version>.*:\1:p" SQLQuest/SQLQuest.csproj | head -1)}
# el SDK puede estar instalado solo para el usuario (dotnetup o ~/.dotnet)
export PATH="$HOME/.local/share/dotnetup/dotnet:$HOME/.dotnet:$PATH"
export DOTNET_ROOT="${DOTNET_ROOT:-$(dirname "$(readlink -f "$(command -v dotnet)")")}"
mkdir -p "$TRAB" "$SAL"
echo "==> Servidores portables (empaquetado/descargas)…"
DESC=$DESC ./descargar_servidores.sh

extraer() { # extraer <archivo> <destino>
  [ -d "$2" ] && return
  # se extrae en <destino>.tmp y se renombra al terminar: una extracción cortada no se reutiliza
  rm -rf "$2.tmp"; mkdir -p "$2.tmp"
  case "$1" in
    *.tar.gz) tar -xzf "$1" -C "$2.tmp" ;;
    *.tar.xz) tar -xJf "$1" -C "$2.tmp" ;;
    *.zip|*.whl) unzip -q "$1" -d "$2.tmp" ;;
  esac
  mv "$2.tmp" "$2"
}

uno() { # uno <patrón>: la única carpeta que encaja (falla si hay varias versiones extraídas)
  local a=( $1 )
  [ ${#a[@]} -eq 1 ] && [ -e "${a[0]}" ] || { echo "ERROR: se esperaba una sola carpeta para $1 y hay: ${a[*]}" >&2; exit 1; }
  echo "${a[0]}"
}

publicar_juego() { # publicar_juego <rid> <destino>
  echo "==> Compilando el juego ($1)…"
  dotnet publish SQLQuest/SQLQuest.csproj -c Release -r "$1" --self-contained true \
      -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:NuGetAudit=false -p:Version="$VERSION" -o "$2" >/dev/null
}

leeme() { # leeme <destino> <so>
  cat > "$1/LEEME.txt" <<EOF
SQLQuest · Ascenso en BANCOMAX
==============================

CÓMO JUGAR
  $( [ "$2" = windows ] && echo "Doble clic en  SQLQuest.exe  (el del logo)
  Si Windows SmartScreen avisa «Windows protegió su PC»: «Más información» → «Ejecutar de todas formas»
  (pasa con cualquier programa que no esté firmado por una empresa)." || echo "Doble clic en  «SQLQuest · Jugar»  (SQLQuest.desktop, el del logo) o en el ejecutable SQLQuest.
  Si tu gestor de archivos pregunta, elige «Confiar y lanzar» / «Ejecutar».
  Desde una terminal:  ./jugar.sh" )

NO HACE FALTA INSTALAR NADA
  · El juego lleva su propio .NET.
  · La carpeta servidores/ trae PostgreSQL 16 y MySQL 8.4 portables$( [ "$2" = windows ] && echo " y Redis 7.2" ).
    El juego los arranca solo al abrirse y los para al cerrarse.
    Solo escuchan en 127.0.0.1 (nada se abre a la red).
  · No necesitas Docker. Si ya lo tienes instalado y en marcha, el juego usará
    sus contenedores; en ⚙ Entorno puedes elegir los servidores incluidos.

DÓNDE SE GUARDA TU PARTIDA
  $( [ "$2" = windows ] && echo "%APPDATA%\\SQLQuest\\" || echo "~/.config/SQLQuest/" )
  (perfil, proyectos Nexo y los datos de los servidores en servidores/)

LA PRIMERA VEZ
  El arranque tarda un poco más (1-2 minutos): se crean las bases de datos
  de PostgreSQL y MySQL. Las siguientes veces es rápido.
$( [ "$2" = windows ] && echo "
  Si Windows Defender / el firewall pregunta por postgres.exe, mysqld.exe o
  redis-server.exe: puedes permitirlo solo en «redes privadas» o denegarlo;
  el juego solo usa conexiones locales (127.0.0.1) y funciona igual." )

PUERTOS QUE USA (solo en tu equipo)
  PostgreSQL 55432 · MySQL 53306 · Redis 56379

MÚSICA Y SONIDO
  El paquete no trae música: pon tus .mp3 en la carpeta Musica/ y el juego
  los reproduce en bucle (ver Musica/LEEME.txt). Los efectos sí vienen incluidos.
  Abajo a la izquierda: 🎵 música · 🔊 efectos · ⚙ volúmenes y «siguiente canción».
  Atajos: Ctrl+M silencia/activa la música · Ctrl+Shift+M los efectos.
  Si el equipo no tiene sonido, el juego funciona igual en silencio.

NAVEGADOR INTEGRADO
  La carpeta navegador/ trae Chromium para ver tus webs de Nexo/Forja dentro
  del juego (botón 🧭 Navegador del IDE). Solo abre tu servidor local
  (127.0.0.1). Si no arrancara, el juego abre la página en tu navegador.

MANUAL
  Dentro del juego: botón 📖 Manual. También en la carpeta Docs/Manual/.

CRÉDITOS Y LICENCIA
  SQLQuest $VERSION · © 2026 Florat Estudios · Brayan Garcias
  Portafolio del creador: https://byg-dev.vercel.app/
  Código abierto NO comercial (PolyForm Noncommercial 1.0.0): juega, aprende,
  modifica y comparte gratis; prohibido venderlo. Ver LICENSE.md.
  Componentes de terceros y sus licencias: AVISOS_DE_TERCEROS.md y licencias/.
EOF
  # itch.io: la app de itch lanza directamente el ejecutable
  cat > "$1/.itch.toml" <<EOF
[[actions]]
name = "Jugar"
path = "$( [ "$2" = windows ] && echo SQLQuest.exe || echo SQLQuest )"
EOF
}

# ------------------------------------------------------------------ Linux
linux() {
  local D=$SAL/SQLQuest-linux-x64
  rm -rf "$D"; publicar_juego linux-x64 "$D"
  echo "==> Servidores para Linux…"
  extraer "$DESC/pg-linux.tar.gz" "$TRAB/pgl"
  extraer "$DESC/mysql-linux.tar.xz" "$TRAB/myl"
  local PG; PG=$(uno "$TRAB/pgl/postgresql-*")
  local MY; MY=$(uno "$TRAB/myl/mysql-*")
  local S=$D/servidores
  mkdir -p "$S/postgres/bin" "$S/mysql/bin" "$S/mysql/lib/plugin"
  for b in postgres initdb pg_ctl pg_dump pg_dumpall pg_restore psql pg_isready; do cp -a "$PG/bin/$b" "$S/postgres/bin/"; done
  cp -a "$PG/lib" "$PG/share" "$S/postgres/"
  for b in mysqld mysqldump mysqladmin; do cp -a "$MY/bin/$b" "$S/mysql/bin/"; done   # «mysql» lo hace el propio juego
  cp -a "$MY/share" "$S/mysql/"
  mkdir -p "$S/mysql/lib/private"; cp -a "$MY/lib/private/." "$S/mysql/lib/private/"
  cp -a "$MY"/lib/plugin/*.so "$S/mysql/lib/plugin/"
  # libaio / libnuma: cada distro las llama distinto (Ubuntu 24.04: libaio.so.1t64) → viajan con el juego
  for l in libaio.so.1 libnuma.so.1; do
    local f; f=$(ldd "$MY/bin/mysqld" | awk -v n="$l" '$1==n && $3 ~ /^\// {print $3}')
    # Ubuntu 24.04 (el CI/CD) la llama libaio.so.1t64: es la misma biblioteca en x86-64
    [ -n "$f" ] || f=$(ldconfig -p | awk -v n="$l" '$1==n || $1==n"t64" {print $NF; exit}')
    if [ -n "$f" ] && [ -f "$f" ]; then cp -L "$f" "$S/mysql/lib/private/$l"; fi
  done
  # lanzador con el logo (el juego ajusta sus rutas absolutas al abrirse por primera vez)
  cat > "$D/SQLQuest.desktop" <<'EOF'
[Desktop Entry]
Type=Application
Name=SQLQuest · Jugar
Exec=sh -c "cd \\"\\$(dirname \\"\\$0\\")\\" && exec ./SQLQuest" %k
Icon=applications-games
Terminal=false
Categories=Game;Education;
EOF
  chmod +x "$D/SQLQuest.desktop"
  cat > "$D/jugar.sh" <<'EOF'
#!/usr/bin/env bash
# SQLQuest: arranca el juego desde su carpeta (sin instalar nada)
cd "$(dirname "$(readlink -f "$0")")"
chmod +x SQLQuest servidores/*/bin/* 2>/dev/null
exec ./SQLQuest "$@"
EOF
  chmod +x "$D/jugar.sh" "$D/SQLQuest" "$S"/*/bin/*
  leeme "$D" linux
  echo "==> Empaquetando SQLQuest-linux-x64.tar.gz…"
  (cd "$SAL" && tar -czf SQLQuest-linux-x64.tar.gz SQLQuest-linux-x64)
  du -sh "$D" "$SAL/SQLQuest-linux-x64.tar.gz"
}

# ------------------------------------------------------------------ Windows
windows() {
  local D=$SAL/SQLQuest-windows-x64
  rm -rf "$D"; publicar_juego win-x64 "$D"
  # Chromium relanza SQLQuest.exe para sus procesos de render: necesitan la pila de 8 MiB de Chrome (el apphost de
  # .NET trae 1,5 MiB y V8 se quedaría corto). Es lo que haría «editbin /STACK», aquí sin Visual Studio.
  python3 - "$D/SQLQuest.exe" <<'PY'
import struct, sys
ruta = sys.argv[1]
with open(ruta, 'r+b') as f:
    f.seek(0x3C); pe = struct.unpack('<I', f.read(4))[0]
    f.seek(pe); assert f.read(4) == b'PE\0\0', 'no es un ejecutable PE'
    opc = pe + 24
    f.seek(opc); assert struct.unpack('<H', f.read(2))[0] == 0x20B, 'se esperaba PE32+ (64 bits)'
    f.seek(opc + 72); f.write(struct.pack('<Q', 8 * 1024 * 1024))
print('    pila del ejecutable: 8 MiB (procesos de Chromium)')
PY
  echo "==> Servidores para Windows…"
  extraer "$DESC/pg-windows.tar.gz" "$TRAB/pgw"
  extraer "$DESC/mysql-windows.zip" "$TRAB/myw"
  extraer "$DESC/redis-windows.zip" "$TRAB/rw"
  extraer "$(ls "$DESC"/msvc_runtime-*.whl | head -1)" "$TRAB/vc"
  local PG; PG=$(uno "$TRAB/pgw/postgresql-*")
  local MY; MY=$(uno "$TRAB/myw/mysql-*")
  local RD; RD=$(uno "$TRAB/rw/Redis-*")
  local VC; VC=$(uno "$TRAB/vc/*/data/Scripts")
  local S=$D/servidores
  mkdir -p "$S/postgres/bin" "$S/mysql/bin" "$S/mysql/lib/plugin" "$S/redis/bin"
  for b in postgres initdb pg_ctl pg_dump pg_dumpall pg_restore psql pg_isready; do cp -a "$PG/bin/$b.exe" "$S/postgres/bin/"; done
  cp -a "$PG"/bin/*.dll "$S/postgres/bin/"
  rm -f "$S"/postgres/bin/python3*.dll
  cp -a "$PG/lib" "$PG/share" "$S/postgres/"
  find "$S/postgres/lib" \( -name "*.lib" -o -name "*.a" -o -name "*.pdb" \) -delete
  for b in mysqld mysql mysqldump mysqladmin; do cp -a "$MY/bin/$b.exe" "$S/mysql/bin/"; done
  for dll in "$MY"/bin/*.dll; do case "$(basename "$dll")" in *debug*) ;; *) cp -a "$dll" "$S/mysql/bin/" ;; esac; done
  cp -a "$MY/share" "$S/mysql/"
  mkdir -p "$S/mysql/lib/private" && cp -a "$MY/lib/private/." "$S/mysql/lib/private/"   # datos ICU (REGEXP)
  cp -a "$MY"/lib/plugin/*.dll "$S/mysql/lib/plugin/"   # componentes que mysqld de Windows carga al arrancar
  cp -a "$RD"/redis-server.exe "$RD"/redis-cli.exe "$RD"/msys-*.dll "$S/redis/bin/"
  # runtime de Visual C++ (redistribuible, «app-local»): por si el PC no lo tiene
  for b in postgres mysql; do cp -a "$VC"/vcruntime140.dll "$VC"/vcruntime140_1.dll "$VC"/msvcp140.dll "$VC"/msvcp140_1.dll "$VC"/msvcp140_2.dll "$S/$b/bin/"; done
  leeme "$D" windows
  sed -i 's/$/\r/' "$D/LEEME.txt"
  echo "==> Empaquetando SQLQuest-windows-x64.zip…"
  (cd "$SAL" && rm -f SQLQuest-windows-x64.zip && zip -qr9 SQLQuest-windows-x64.zip SQLQuest-windows-x64)
  du -sh "$D" "$SAL/SQLQuest-windows-x64.zip"
}

case "$QUE" in
  linux) linux ;;
  windows) windows ;;
  *) linux; windows ;;
esac
echo "==> Paquetes en $SAL"
