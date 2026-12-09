#!/usr/bin/env bash
# ============================================================
#  SQLQuest — Lanzador
#
#  1. Si existe la versión autocontenida (publicado/), la ejecuta
#     directamente: no necesita .NET instalado ni DOTNET_ROOT.
#  2. Si no, la compila y la genera (una sola vez).
#  3. Como último recurso, corre con "dotnet run".
# ============================================================
set -e
cd "$(dirname "$0")"

BINARIO="publicado/linux-x64/SQLQuest"

if [ -x "$BINARIO" ]; then
    exec "$BINARIO"
fi

if command -v dotnet >/dev/null 2>&1; then
    echo "==> No hay versión autocontenida todavía; generándola (una sola vez)..."
    chmod +x publicar.sh
    ./publicar.sh linux-x64
    exec "$BINARIO"
fi

echo "No se encontró 'dotnet' ni una compilación autocontenida."
echo "Ejecuta antes: ./publicar.sh   (necesita el SDK de .NET instalado)"
exit 1
