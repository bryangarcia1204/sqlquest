#!/usr/bin/env bash
# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
# © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
# ============================================================
#  Calcula la versión de la próxima Release (la usa el CI/CD).
#
#  Uso: .github/siguiente-version.sh [auto|parche|menor|mayor] ["mensaje del commit"]
#
#  · Si <Version> de SQLQuest.csproj es mayor que la última etiqueta vX.Y.Z,
#    se usa esa (así se elige a mano un salto: poner 7.0.0 en el .csproj).
#  · Si no, se sube la última etiqueta:
#      parche  6.5.0 → 6.5.1   (lo normal: cada actualización)
#      menor   6.5.3 → 6.6.0   (o «[menor]» en el mensaje del commit)
#      mayor   6.5.3 → 7.0.0   (o «[mayor]» en el mensaje del commit)
# ============================================================
set -euo pipefail
cd "$(dirname "$0")/.."
TIPO=${1:-auto}
MENSAJE=${2:-}

if [ "$TIPO" = auto ]; then
  case "$MENSAJE" in
    *"[mayor]"*|*"[major]"*) TIPO=mayor ;;
    *"[menor]"*|*"[minor]"*) TIPO=menor ;;
    *) TIPO=parche ;;
  esac
fi

BASE=$(sed -n "s:.*<Version>\([0-9]*\.[0-9]*\.[0-9]*\)</Version>.*:\1:p" SQLQuest/SQLQuest.csproj | head -1)
[ -n "$BASE" ] || { echo "No encuentro <Version> en SQLQuest/SQLQuest.csproj" >&2; exit 1; }
ULTIMA=$(git tag -l 'v[0-9]*.[0-9]*.[0-9]*' | sed 's/^v//' | grep -E '^[0-9]+\.[0-9]+\.[0-9]+$' | sort -V | tail -1 || true)

if [ -z "$ULTIMA" ]; then echo "$BASE"; exit 0; fi
# el .csproj manda si va por delante de la última Release
if [ "$BASE" != "$ULTIMA" ] && [ "$(printf '%s\n%s\n' "$BASE" "$ULTIMA" | sort -V | tail -1)" = "$BASE" ]; then
  echo "$BASE"; exit 0
fi
IFS=. read -r MA ME PA <<< "$ULTIMA"
case "$TIPO" in
  mayor) echo "$((MA + 1)).0.0" ;;
  menor) echo "$MA.$((ME + 1)).0" ;;
  parche) echo "$MA.$ME.$((PA + 1))" ;;
  *) echo "Tipo de versión desconocido: $TIPO (auto, parche, menor o mayor)" >&2; exit 1 ;;
esac
