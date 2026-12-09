# SQLQuest 2.1: Ascenso en Bancomax — aprende SQL jugando

Juego educativo de bases de datos en **C# con Avalonia UI 11** (MVVM). Las **mismas 8 misiones** se juegan de dos formas, y en las dos el SQL se ejecuta contra una **base SQLite real** que se crea como archivo `.db`.

## Modos de juego

### 🧩 Modo Guiado (plug and play, con algo de escritura)

Cada misión se divide en **pasos**. Cada paso trae una explicación corta de la sintaxis y el SQL ya escrito, con **huecos** que completas con las palabras clave:

```text
SELECT nombre FROM clientes WHERE ciudad = 'Madrid';
[ SELECT ] nombre [ FROM ] clientes [ WHERE ] ciudad = [ 'Madrid' ];
```

- El borde del hueco se pone **verde** cuando lo escrito es correcto (no importan mayúsculas ni espacios extra).
- **▶ Ejecutar paso** ejecuta el SQL completo contra la base real; el terminal muestra el resultado y las **tablas en vivo** se actualizan.
- Los pasos se desbloquean en orden. Al terminar todos y cumplir los objetivos, la misión se da por cumplida.
- **💡 Revelar hueco** (5 monedas) rellena un hueco si te atascas.

### 🏦 Modo Empresa (SQL libre, consola de DBA)

Escribes SQL libre en el editor y lo ejecutas contra la base real. Herramientas:

- **Ejecutar SQL**: ejecuta el script; cada consulta se compara con los objetivos (vale cualquiera de ellas, no solo la última).
- **✔ Verificar misión**: comprueba el estado de la base y lista qué objetivos faltan (✓/✗).
- **Explorador de esquemas** con tablas, columnas y filas en vivo.
- **📥 Cargar lote CSV**, **💾 Backup (.sql)** y **♻ Restaurar base**.
- Si abres una transacción (`BEGIN`) y no la cierras (`COMMIT`/`ROLLBACK`), la misión **no** se da por cumplida.

## Dónde se guardan las cosas

Carpeta de datos del juego (`~/.local/share/SQLQuest` en Linux, `%APPDATA%\SQLQuest` en Windows):

| Ruta | Contenido |
| --- | --- |
| `perfil.json` | XP, monedas y niveles completados |
| `bases/bancomax_misionN_<modo>.db` | La base SQLite real de la misión (se recrea al empezar; ábrela con `sqlite3` o DB Browser) |
| `backups/backup_bancomax_*.sql` | Backups generados desde el modo Empresa |

## Las 8 misiones

| Nivel | Misión | Qué aprendes | Objetivos | Pasos guiados |
| --- | --- | --- | --- | --- |
| 1 | Tu primera tabla | CREATE TABLE, INSERT | 4 | 5 |
| 2 | SELECT: leer la base | SELECT, WHERE, ORDER BY, LIMIT | 3 | 3 |
| 3 | Filtrar como un profesional | LIKE, AND, OR, comparaciones | 3 | 3 |
| 4 | Actualizar la realidad | UPDATE, DELETE (y el peligro de olvidar el WHERE) | 3 | 3 |
| 5 | JOIN: unir las tablas | INNER JOIN, LEFT JOIN, IS NULL | 3 | 3 |
| 6 | Agregaciones | GROUP BY, COUNT, SUM, AVG, HAVING | 3 | 3 |
| 7 | Transacciones | BEGIN, COMMIT, ROLLBACK, integridad | 4 | 5 |
| 8 | JEFE FINAL: esquema Bancomax | claves ajenas, índices, informe corporativo | 6 | 6 |

Economía: las **pistas** cuestan 15 monedas, **ver la solución** 40 y **revelar un hueco** 5; usar pistas o la solución reduce el XP. Rangos: Becario → Junior → Analista → Senior → Arquitecto → **DBA Maestro**.

## Instalación y ejecución

```bash
cd juego_csharp
./jugar.sh                      # compila la versión autocontenida la primera vez y arranca
# o:
dotnet run --project SQLQuest   # con el SDK de .NET 10
```

En Windows: `dotnet run --project SQLQuest` o `dotnet publish SQLQuest/SQLQuest.csproj -c Release -r win-x64 --self-contained true -o publicado\win-x64`.

Requisitos: SDK de .NET 10 (solo para compilar), Avalonia 11.3.23, Microsoft.Data.Sqlite 10.0.15, internet la primera vez para descargar los paquetes NuGet.

## Verificar las misiones sin .NET

```bash
python3 verificar_misiones.py
```

Reproduce en Python la lógica del juego contra SQLite real y comprueba, para las 8 misiones: que **sin hacer nada no se cumple ningún objetivo**, que la solución oficial cumple todos (modo Empresa), que las plantillas del modo Guiado cumplen todos y que cada hueco acepta sus respuestas y rechaza basura.

## Estructura

```
juego_csharp/
├── jugar.sh / publicar.sh / verificar_misiones.py
├── SQLQuest.sln
└── SQLQuest/
    ├── Data/Missions.json        # misiones: setup, objetivos, pistas, solución y pasos guiados (claves snake_case)
    ├── Models/                   # Mission (+ MissionBank con validación al cargar), PlayerProfile, RankCalculator...
    ├── Services/MotorSql.cs      # SQLite real (archivo .db), divisor de sentencias, tablas ASCII, comparador de resultados
    ├── ViewModels/               # MissionViewModel (ambos modos, pasos/huecos), navegación, resultados
    └── Views/                    # MissionView (editor o pasos + terminal + tablas), inicio, victoria
```

## Solución de problemas

- **Una misión no se marca** → pulsa **✔ Verificar misión** (Empresa) o mira el log: dice cuántos objetivos van y por qué una consulta no coincide.
- **Perfil raro de versiones anteriores** → pulsa «Reiniciar perfil» en el menú o borra `perfil.json`.
- **"You must install .NET to run this application"** → usa `./jugar.sh` o `./publicar.sh`.
- **No abre la ventana sin escritorio** → el juego es gráfico (usa `xvfb` para pruebas).
