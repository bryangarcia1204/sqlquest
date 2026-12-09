#!/usr/bin/env bash
# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
# © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
# ============================================================
#  Prepara web/descargas/ con los paquetes de publicado/ y sus sumas SHA-256.
#  Usa ENLACES DUROS: no ocupa espacio extra en el disco (mismo archivo, dos nombres).
#  También deja publicado/SHA256SUMS.txt para subirlo a la Release de GitHub.
#  Uso:  ./empaquetar.sh && ./preparar_web.sh
# ============================================================
set -euo pipefail
cd "$(dirname "$0")"
PAQ=(SQLQuest-windows-x64.zip SQLQuest-linux-x64.tar.gz)
for p in "${PAQ[@]}"; do [ -f "publicado/$p" ] || { echo "Falta publicado/$p: ejecuta antes ./empaquetar.sh" >&2; exit 1; }; done
(cd publicado && sha256sum "${PAQ[@]}" > SHA256SUMS.txt)
mkdir -p web/descargas
for p in "${PAQ[@]}"; do ln -f "publicado/$p" "web/descargas/$p" 2>/dev/null || cp -f "publicado/$p" "web/descargas/$p"; done
cp -f publicado/SHA256SUMS.txt web/descargas/
echo "==> web/ lista:"; du -sh --apparent-size web/descargas/* | sed 's/^/    /'
cat publicado/SHA256SUMS.txt | sed 's/^/    /'
echo "    Ábrela en local con:  python3 -m http.server -d web 8080   →  http://localhost:8080"
