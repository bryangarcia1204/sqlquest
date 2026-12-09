#!/usr/bin/env bash
# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
# © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
# ============================================================
#  SQLQuest — Compilación autocontenida (sin instalar .NET)
#
#  Genera un ejecutable que INCLUYE el runtime de .NET dentro,
#  por lo que corre en cualquier máquina igual (no aparece el
#  error "You must install .NET to run this application").
#
#  Requiere el SDK de .NET SOLO para compilar (una vez).
# ============================================================
set -e
cd "$(dirname "$0")"

RUNTIME="${1:-linux-x64}"   # parámetro opcional: ./publicar.sh win-x64

echo "==> Compilando SQLQuest (Release, autocontenido, $RUNTIME)..."
dotnet publish SQLQuest/SQLQuest.csproj \
    -c Release \
    -r "$RUNTIME" \
    --self-contained true \
    -p:PublishSingleFile=false \
    -o "publicado/$RUNTIME"

echo ""
echo "==> Listo. Ejecutable en: publicado/$RUNTIME/SQLQuest"
echo "    En Linux:   ./jugar.sh   (o directamente ./publicado/$RUNTIME/SQLQuest)"
echo "    En Windows: publicado\\$RUNTIME\\SQLQuest.exe"
