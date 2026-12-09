#!/usr/bin/env bash
# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
# © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
# ============================================================
#  SQLQuest — Lanzador
#
#  1. Si existe el paquete completo (publicado/SQLQuest-linux-x64,
#     generado por ./empaquetar.sh linux), lo ejecuta: lleva .NET y
#     los servidores portables, no necesita instalar nada.
#  2. Si no, usa la compilación simple de ./publicar.sh
#     (publicado/linux-x64, sin servidores incluidos).
#  3. Si no hay ninguna, la genera con ./publicar.sh (necesita el SDK).
# ============================================================
set -e
cd "$(dirname "$0")"

# El SDK puede estar fuera del PATH (instalación de usuario): se busca en los sitios habituales.
for d in "$HOME/.local/share/dotnetup/dotnet" "$HOME/.dotnet"; do
    [ -x "$d/dotnet" ] && ! command -v dotnet >/dev/null 2>&1 && export PATH="$d:$PATH" DOTNET_ROOT="$d"
done

for BINARIO in "publicado/SQLQuest-linux-x64/SQLQuest" "publicado/linux-x64/SQLQuest"; do
    [ -x "$BINARIO" ] && exec "$BINARIO" "$@"
done

if command -v dotnet >/dev/null 2>&1; then
    echo "==> No hay versión compilada todavía; generándola (una sola vez)..."
    chmod +x publicar.sh
    ./publicar.sh linux-x64
    exec "publicado/linux-x64/SQLQuest" "$@"
fi

echo "No se encontró 'dotnet' ni una compilación del juego."
echo "Ejecuta antes: ./empaquetar.sh linux   (o ./publicar.sh; necesitan el SDK de .NET)"
exit 1
