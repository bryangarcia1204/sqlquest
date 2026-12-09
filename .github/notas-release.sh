#!/usr/bin/env bash
# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
# © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
# ============================================================
#  Escribe las notas de la Release <versión> (las usa el CI/CD).
#  Si existe publicacion/notas-v<versión>.md se usan tal cual; si no, se
#  generan con los commits desde la Release anterior.
#  Uso: .github/notas-release.sh 6.5.1
# ============================================================
set -euo pipefail
cd "$(dirname "$0")/.."
V=$1
if [ -f "publicacion/notas-v$V.md" ]; then cat "publicacion/notas-v$V.md"; exit 0; fi

ANTERIOR=$(git tag -l 'v[0-9]*.[0-9]*.[0-9]*' | grep -vx "v$V" | sort -V | tail -1 || true)
RANGO=${ANTERIOR:+$ANTERIOR..}HEAD
CAMBIOS=$(git log --no-merges --format='- %s' "$RANGO" \
  | grep -viE '^- (Merge |.*\[sin release\]|.*\[skip release\])' || true)

cat <<EOF
## SQLQuest $V

**Aprende bases de datos trabajando en un banco.** Descomprime y juega: no hay que instalar nada.

### Descargas
| Sistema | Archivo |
|---|---|
| 🪟 Windows 10/11 x64 | \`SQLQuest-windows-x64.zip\` → doble clic en \`SQLQuest.exe\` |
| 🐧 Linux x64 | \`SQLQuest-linux-x64.tar.gz\` → «SQLQuest · Jugar» o \`./jugar.sh\` |

Comprueba la descarga con \`SHA256SUMS.txt\` (\`sha256sum -c SHA256SUMS.txt\`).

### Cambios${ANTERIOR:+ desde $ANTERIOR}
${CAMBIOS:-- Correcciones menores.}

Historial completo en \`CHANGELOG.md\`.

© 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/ · Licencia PolyForm Noncommercial 1.0.0
EOF
