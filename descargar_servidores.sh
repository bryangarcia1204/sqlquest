#!/usr/bin/env bash
# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
# © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
# ============================================================
#  Descarga los servidores portables que van dentro de los paquetes
#  (PostgreSQL, MySQL, Redis para Windows y el runtime de Visual C++)
#  en empaquetado/descargas/, comprobando su SHA-256.
#
#  Lo usa empaquetar.sh (y el CI/CD de GitHub). Si un archivo ya está
#  y su suma coincide, no se vuelve a descargar.
#  Para cambiar de versión: cambia la URL y pon la suma nueva
#  (sha256sum <archivo>), y actualiza AVISOS_DE_TERCEROS.md.
# ============================================================
set -euo pipefail
cd "$(dirname "$0")"
DESC=${DESC:-$PWD/empaquetado/descargas}
mkdir -p "$DESC"

# archivo local | sha256 | url oficial
LISTA='
pg-linux.tar.gz|f668fbc685cdcb71d6a82f57035bed7d97b059e2d8a1d3adf317ec36c5e861d2|https://github.com/theseus-rs/postgresql-binaries/releases/download/16.16.0/postgresql-16.16.0-x86_64-unknown-linux-gnu.tar.gz
pg-windows.tar.gz|4557b8251bb967c1c09eab57439fb2f1179d35c70debfc692fe637bb08d2f20c|https://github.com/theseus-rs/postgresql-binaries/releases/download/16.16.0/postgresql-16.16.0-x86_64-pc-windows-msvc.tar.gz
mysql-linux.tar.xz|8ba0d1324e10c12037f5a409ed7bc05f2a1c5f8ea6031612b59e58a80ba74242|https://cdn.mysql.com/archives/mysql-8.4/mysql-8.4.10-linux-glibc2.17-x86_64-minimal.tar.xz
mysql-windows.zip|3b950db31c33fb59252568c012bd9ee5fac50811e778ca7c8f1a0dc91686cd6f|https://cdn.mysql.com/archives/mysql-8.4/mysql-8.4.10-winx64.zip
redis-windows.zip|bcbfda1dda027beaea4d616f8992f9b6353613c1b1f4d0e4a6776940bb036347|https://github.com/redis-windows/redis-windows/releases/download/7.2.16/Redis-7.2.16-Windows-x64-msys2.zip
msvc_runtime-14.51.36231-cp312-cp312-win_amd64.whl|89f70d1a37bb64164cdb09d02dd82d6b1400e1310be2995b4ed5a9f23efe2222|https://files.pythonhosted.org/packages/98/33/be9ef68901200813fc174a06758b4ae48ca4eb58fa783280dd879d5fd048/msvc_runtime-14.51.36231-cp312-cp312-win_amd64.whl
'

suma_ok() { [ -f "$1" ] && [ "$(sha256sum "$1" | cut -d' ' -f1)" = "$2" ]; }

while IFS='|' read -r nombre suma url; do
  [ -n "$nombre" ] || continue
  destino=$DESC/$nombre
  if suma_ok "$destino" "$suma"; then echo "  ✔ $nombre"; continue; fi
  echo "  ↓ $nombre"
  curl -fL --retry 4 --retry-delay 5 --retry-all-errors -sS -o "$destino.part" "$url"
  if ! suma_ok "$destino.part" "$suma"; then
    rm -f "$destino.part"
    echo "ERROR: la suma SHA-256 de $nombre no coincide (¿archivo cambiado en el servidor?)" >&2
    exit 1
  fi
  mv "$destino.part" "$destino"
done <<< "$LISTA"
