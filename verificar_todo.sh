#!/usr/bin/env bash
# SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
# © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
# ============================================================
#  SQLQuest — Verificación completa en un solo comando
#
#  1. Misiones clásicas/Banco (verificar_misiones.py, SQLite real)
#  2. Batería del lenguaje Nexo, sandbox, recompensas, copia… (Nexo.Pruebas)
#     + ORM contra PostgreSQL y MySQL reales si los servidores del juego responden
#  3. Misiones de cada etapa (SQLQuest.Verificador) contra los servidores del juego;
#     Scripting se verifica con PostgreSQL y otra vez con MySQL.
#
#  Uso:  ./verificar_todo.sh            (todo)
#        ./verificar_todo.sh rapido     (solo 1 y 2, sin servidores)
#  Solo usa los contenedores/servidores propios del juego (puertos 55432/53306/56379).
# ============================================================
set -uo pipefail
cd "$(dirname "$0")"
for d in "$HOME/.local/share/dotnetup/dotnet" "$HOME/.dotnet"; do
    [ -x "$d/dotnet" ] && ! command -v dotnet >/dev/null 2>&1 && export PATH="$d:$PATH" DOTNET_ROOT="$d"
done
MODO="${1:-todo}"
FALLOS=()
LOG=$(mktemp -d)
trap 'rm -rf "$LOG"' EXIT

paso() { echo; echo "════ $1"; }
resultado() { # resultado <nombre> <código>
  if [ "$2" -eq 0 ]; then echo "  ✔ $1"; else echo "  ✘ $1 (código $2)"; FALLOS+=("$1"); fi
}
abierto() { (exec 3<>"/dev/tcp/127.0.0.1/$1") 2>/dev/null; }

paso "Compilando"
# sin red, restaurar paquetes tarda minutos en fallar: primero con lo que ya hay en ~/.nuget
dotnet build SQLQuest.sln -c Debug --no-restore -p:NuGetAudit=false -v q -nologo >"$LOG/build.txt" 2>&1 \
  || dotnet build SQLQuest.sln -c Debug -p:NuGetAudit=false -v q -nologo >"$LOG/build.txt" 2>&1
resultado "compilación" $? || true
[ ${#FALLOS[@]} -gt 0 ] && { tail -30 "$LOG/build.txt"; exit 1; }

paso "1 · Misiones clásicas y Banco (SQLite)"
python3 -I verificar_misiones.py >"$LOG/py.txt" 2>&1; c=$?
tail -3 "$LOG/py.txt"; resultado "verificar_misiones.py" $c

paso "2 · Pruebas de Nexo y del juego"
# Desde la 6.5 cada instalación elige su contraseña (servidores.json); «sqlquest» solo vale en las anteriores.
# SQLQUEST_CLAVE la fuerza a mano.
CLAVE="${SQLQUEST_CLAVE:-$(python3 -I -c 'import json,os,sys
p=os.path.join(os.environ.get("XDG_CONFIG_HOME") or os.path.expanduser("~/.config"),"SQLQuest","servidores.json")
try: print(json.load(open(p))["Clave"])
except Exception: print("sqlquest")' 2>/dev/null || echo sqlquest)}"
if [ "$MODO" != rapido ] && abierto 55432; then export NEXO_PG="postgres://sqlquest:$CLAVE@127.0.0.1:55432/sqlquest_lab"; fi
if [ "$MODO" != rapido ] && abierto 53306; then export NEXO_MYSQL="mysql://sqlquest:$CLAVE@127.0.0.1:53306/sqlquest_lab"; fi
dotnet Nexo.Pruebas/bin/Debug/net10.0/Nexo.Pruebas.dll test >"$LOG/nexo.txt" 2>&1; c=$?
grep -E '✗|omitido|Resultado' "$LOG/nexo.txt" | head -20; resultado "Nexo.Pruebas" $c

if [ "$MODO" = rapido ]; then
  paso "3 · Etapas: omitido (modo rápido)"
else
  paso "3 · Misiones de etapa contra los servidores del juego"
  VERIF=SQLQuest.Verificador/bin/Debug/net10.0/SQLQuest.Verificador.dll
  for json in SQLQuest/Data/Etapas/*.json; do
    nombre=$(basename "$json" .json)
    dotnet "$VERIF" "$json" >"$LOG/$nombre.txt" 2>&1; c=$?
    tail -2 "$LOG/$nombre.txt" | sed 's/^/    /'; resultado "etapa $nombre" $c
    [ $c -ne 0 ] && grep '✗' "$LOG/$nombre.txt" | head -10
  done
  for json in SQLQuest/Data/Etapas/scripting_*.json; do
    nombre=$(basename "$json" .json)
    NEXO_MOTOR=mysql dotnet "$VERIF" "$json" >"$LOG/$nombre-mysql.txt" 2>&1; c=$?
    tail -2 "$LOG/$nombre-mysql.txt" | sed 's/^/    /'; resultado "etapa $nombre (MySQL)" $c
    [ $c -ne 0 ] && grep '✗' "$LOG/$nombre-mysql.txt" | head -10
  done
fi

echo
if [ ${#FALLOS[@]} -eq 0 ]; then echo "TODO CORRECTO"; exit 0; fi
echo "FALLARON: ${FALLOS[*]}"; exit 1
