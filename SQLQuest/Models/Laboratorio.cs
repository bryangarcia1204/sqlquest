// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.IO;
using SQLQuest.Services;
using SQLQuest.Services.Sandbox;

namespace SQLQuest.Models;

/// <summary>
/// 🧪 Laboratorio: modo libre, sin misiones ni objetivos. El jugador crea sus bases, prueba teorías y programa en
/// Nexo con todo desbloqueado. Lo que hace se conserva entre sesiones (si así lo elige) y nunca lo toca una misión:
///   · SQLite     → laboratorio/laboratorio.db (archivo propio, no el bancomax.db que reinician las misiones)
///   · PostgreSQL → esquema «laboratorio» dentro de sqlquest_lab (las misiones usan sus esquemas qNNN)
///   · MySQL      → base «laboratorio» (las misiones usan sus bases qNNN)
///   · Nexo       → carpeta laboratorio/nexo con su proyecto, su banco.db y su base nexo_m9910 en el servidor
/// Se reescriben siempre los mismos archivos: no se acumulan copias.
/// </summary>
public static class Laboratorio
{
    public const string Campana = "laboratorio";
    public const int IdSqlite = 9901, IdPostgres = 9902, IdMySql = 9903, IdNexo = 9910;
    /// <summary>Esquema (PostgreSQL) / base (MySQL) del laboratorio. Las pruebas usan otro para no tocar el del jugador.</summary>
    public static string Esquema { get; set; } = "laboratorio";

    public static string Carpeta => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLQuest", "laboratorio");
    public static string RutaSqlite => Path.Combine(Carpeta, "laboratorio.db");
    public static string CarpetaNexo => Path.Combine(Carpeta, "nexo");
    private static string RutaEditor(string dialecto) => Path.Combine(Carpeta, $"editor_{dialecto}.sql");

    public static bool Es(Mission m) => m.Campana == Campana;

    public static readonly string[] Motores = { Dialectos.Sqlite, Dialectos.Postgres, Dialectos.MySql };
    public static readonly string[] NombresMotores = { "🪶 SQLite (por defecto, en tu PC)", "🐘 PostgreSQL", "🐬 MySQL" };

    // ───────────────────────── Base de datos ─────────────────────────

    public static Mission MisionBd(string dialecto)
    {
        dialecto = Dialectos.Normalizar(dialecto);
        return new Mission
        {
            Id = dialecto switch { Dialectos.Postgres => IdPostgres, Dialectos.MySql => IdMySql, _ => IdSqlite },
            Campana = Campana,
            Etapa = dialecto switch { Dialectos.Postgres => "postgres", Dialectos.MySql => "mysql", _ => "sqlite" },
            Motor = dialecto,
            Titulo = "Laboratorio de bases de datos",
            Historia = "Sin misiones, sin reloj y sin jefe: solo tú y tus ganas de aprender de verdad.",
            Briefing = "Crea tablas, rómpelas, prueba índices, transacciones o la consulta que no te sale. Lo que dejes aquí seguirá aquí la próxima vez.",
            // el espacio propio del laboratorio: se crea si falta, nunca se borra al entrar
            SetupSql = dialecto switch
            {
                Dialectos.Postgres => $"CREATE SCHEMA IF NOT EXISTS {Esquema}; SET search_path TO {Esquema};",
                Dialectos.MySql => $"CREATE DATABASE IF NOT EXISTS {Esquema}; USE {Esquema};",
                _ => ""
            },
            SqlInicial = LeerEditor(dialecto) ?? CodigoInicial(dialecto),
        };
    }

    private static string CodigoInicial(string dialecto) => dialecto switch
    {
        Dialectos.Postgres => "-- 🧪 Laboratorio · PostgreSQL (esquema «laboratorio»)\n-- Todo lo que crees aquí se conserva. Prueba lo que quieras:\nCREATE TABLE IF NOT EXISTS pruebas (\n    id SERIAL PRIMARY KEY,\n    nota TEXT NOT NULL,\n    creada TIMESTAMPTZ DEFAULT now()\n);\nINSERT INTO pruebas (nota) VALUES ('mi primera prueba');\nSELECT * FROM pruebas ORDER BY id DESC;\n",
        Dialectos.MySql => "-- 🧪 Laboratorio · MySQL (base «laboratorio»)\n-- Todo lo que crees aquí se conserva. Prueba lo que quieras:\nCREATE TABLE IF NOT EXISTS pruebas (\n    id INT AUTO_INCREMENT PRIMARY KEY,\n    nota VARCHAR(200) NOT NULL,\n    creada DATETIME DEFAULT CURRENT_TIMESTAMP\n) ENGINE=InnoDB;\nINSERT INTO pruebas (nota) VALUES ('mi primera prueba');\nSELECT * FROM pruebas ORDER BY id DESC;\n",
        _ => "-- 🧪 Laboratorio · SQLite (archivo laboratorio.db en tu carpeta del juego)\n-- Todo lo que crees aquí se conserva. Prueba lo que quieras:\nCREATE TABLE IF NOT EXISTS pruebas (\n    id INTEGER PRIMARY KEY AUTOINCREMENT,\n    nota TEXT NOT NULL,\n    creada TEXT DEFAULT (datetime('now'))\n);\nINSERT INTO pruebas (nota) VALUES ('mi primera prueba');\nSELECT * FROM pruebas ORDER BY id DESC;\n",
    };

    public static string? LeerEditor(string dialecto)
    {
        try { var r = RutaEditor(Dialectos.Normalizar(dialecto)); return File.Exists(r) ? File.ReadAllText(r) : null; }
        catch { return null; }
    }

    /// <summary>Guarda el código del editor (un archivo por motor, siempre el mismo).</summary>
    public static void GuardarEditor(string dialecto, string codigo)
    {
        try
        {
            Directory.CreateDirectory(Carpeta);
            ArchivoSeguro.Escribir(RutaEditor(Dialectos.Normalizar(dialecto)), codigo, conCopia: false);
        }
        catch { /* sin disco: el laboratorio sigue funcionando en memoria */ }
    }

    /// <summary>
    /// Borra lo que el jugador hizo en un motor (empezar de cero). Solo toca el espacio del laboratorio.
    /// Devuelve un texto de error o null si fue bien.
    /// </summary>
    public static string? VaciarBd(string dialecto)
    {
        dialecto = Dialectos.Normalizar(dialecto);
        try
        {
            try { File.Delete(RutaEditor(dialecto)); } catch { }
            switch (dialecto)
            {
                case Dialectos.Postgres:
                    if (!MotorFactory.Disponible(dialecto, out var mp)) return mp;
                    using (var m = MotorFactory.CrearPorDialecto(dialecto)) m.EjecutarSetup($"DROP SCHEMA IF EXISTS {Esquema} CASCADE");
                    return null;
                case Dialectos.MySql:
                    if (!MotorFactory.Disponible(dialecto, out var mm)) return mm;
                    using (var m = MotorFactory.CrearPorDialecto(dialecto)) m.EjecutarSetup($"DROP DATABASE IF EXISTS {Esquema}");
                    return null;
                default:
                    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                    foreach (var f in new[] { RutaSqlite, RutaSqlite + "-wal", RutaSqlite + "-shm", RutaSqlite + "-journal" })
                        if (File.Exists(f)) File.Delete(f);
                    return null;
            }
        }
        catch (Exception ex) { return ex.Message; }
    }

    // ───────────────────────── Nexo ─────────────────────────

    public static Mission MisionNexo() => new()
    {
        Id = IdNexo,
        Campana = Campana,
        Etapa = "scripting",
        // sub-etapa 4: .env, PostgreSQL/MySQL y Redis reales disponibles; sin «permitidos» = todo desbloqueado
        Subetapa = 4,
        Motor = "nexo",
        Titulo = "Laboratorio de Nexo",
        Historia = "Tu propio centro de desarrollo: sin tickets, sin objetivos. Todas las librerías y Forja abiertas desde el principio.",
        Briefing = "Escribe scripts en main.nx, monta una app Forja (config/, app/, rutas/, migraciones/) y pruébala con peticiones desde la terminal de Forja.",
        Entrada = "main.nx",
        Archivos = ArchivosNexoIniciales(),
    };

    private static Dictionary<string, string> ArchivosNexoIniciales() => new()
    {
        ["main.nx"] = """
            // 🧪 Laboratorio de Nexo · aquí no hay misiones: tú decides qué aprender.
            // Todo está desbloqueado: db, orm, fs, json, csv, tiempo, mates, log, seguridad, redis, entorno y Forja.
            // Tus archivos y tu base se conservan al salir. ▶ Ejecutar (F5) corre este archivo.
            use db;

            let c = db.conectar("sqlite://banco.db");
            c.ejecutar("CREATE TABLE IF NOT EXISTS apuntes (id INTEGER PRIMARY KEY AUTOINCREMENT, texto TEXT NOT NULL)");
            c.ejecutar("INSERT INTO apuntes (texto) VALUES (?)", ["Hola desde el laboratorio"]);
            let total = c.valor("SELECT COUNT(*) FROM apuntes");
            print(f"Apuntes guardados: {total} (ejecuta otra vez y verás cómo crece)");
            """,
        ["config/db.nx"] = """
            // Conexión de la app Forja (la URL real está en DB_URL del .env)
            const CONEXION = "sqlite://banco.db";
            """,
        ["migraciones/2026_01_01_crear_notas.nx"] = """
            class CrearNotas {
                fn subir(self, esquema) {
                    esquema.crear("notas", fn(t) {
                        t.id();
                        t.texto("titulo");
                        t.texto("cuerpo").nulo();
                        t.marcas_tiempo();
                    });
                }
            }
            """,
        ["app/modelos/Nota.nx"] = """
            use orm.{Modelo, Campo};
            class Nota extends Modelo {
                static tabla = "notas";
                static campos = {"titulo": Campo.texto(nulo=false), "cuerpo": Campo.texto()};
            }
            """,
        ["app/controladores/NotaControlador.nx"] = """
            use app.modelos.Nota;
            class NotaControlador {
                fn indice(self, req) { return respuesta.json(Nota.todos()); }
                fn mostrar(self, req, id) { return respuesta.json(Nota.buscar_o_fallar(id)); }
                fn crear(self, req) {
                    let n = Nota.crear({"titulo": req.entrada("titulo"), "cuerpo": req.entrada("cuerpo")});
                    return respuesta.json(n, 201);
                }
            }
            """,
        ["rutas/web.nx"] = """
            // Prueba en la terminal de Forja:  forja migrar  ·  POST /notas {"titulo": "hola"}  ·  GET /notas
            Ruta.get("/notas", "NotaControlador@indice");
            Ruta.get("/notas/{id}", "NotaControlador@mostrar");
            Ruta.post("/notas", "NotaControlador@crear");
            Ruta.get("/hola", fn(req) => respuesta.texto("hola " + req.entrada("nombre", "laboratorio")));
            """,
        ["LEEME.md"] = """
            # 🧪 Laboratorio de Nexo

            - `main.nx`: script libre. ▶ Ejecutar (F5) lo corre.
            - App Forja de ejemplo: `config/db.nx`, `migraciones/`, `app/` y `rutas/web.nx`.
            - Terminal de Forja (abajo): `forja migrar`, `forja sembrar`, `forja rutas`, `forja comandos`,
              `GET /notas`, `POST /notas {"titulo": "hola"}`, `DELETE /notas/1`…
            - 🐘 PG / 🐬 MySQL cambian la base (DB_URL del `.env`); SQLite es la de por defecto.
            - Todo se guarda en tu carpeta del juego; «Empezar de cero» lo devuelve a este estado.
            """,
    };

    /// <summary>Borra el proyecto Nexo del laboratorio y su base en el servidor (empezar de cero).</summary>
    public static string? VaciarNexo()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(CarpetaNexo)) Directory.Delete(CarpetaNexo, true);
            var m = MisionNexo();
            foreach (var motor in new[] { SQLQuest.Services.Nexo.ProyectoNexo.Postgres, SQLQuest.Services.Nexo.ProyectoNexo.MySql })
                if (MotorFactory.Disponible(motor, out _))
                    try { SQLQuest.Services.Nexo.ProyectoNexo.BorrarBd(m, motor); } catch { /* el servidor no responde: se queda */ }
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }

    /// <summary>Al salir del laboratorio sin querer conservar: se borra lo de ese motor / el proyecto Nexo.</summary>
    public static void AlSalir(PlayerProfile perfil, Mission m)
    {
        if (perfil.LaboratorioConservar) return;
        if (m.EsScripting) VaciarNexo();
        else VaciarBd(m.Motor);
    }
}
