// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Models;
using SQLQuest.Services;
using SQLQuest.Services.Nexo;
using SQLQuest.Services.Sandbox;
using NexoApi = SQLQuest.Services.Nexo.Nexo;

namespace NexoPruebas;

/// <summary>🧪 Laboratorio: persistencia, aislamiento de las misiones, todo desbloqueado y Forja libre.</summary>
public static partial class Pruebas
{
    private static void LaboratorioPruebas()
    {
        Seccion("Laboratorio · base de datos (SQLite)");
        // carpeta del jugador falsa: las pruebas nunca tocan tu ~/.config/SQLQuest
        var antes = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        var cfg = Temp();
        Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", cfg);
        try
        {
            Check("la carpeta del laboratorio va a la carpeta del jugador de prueba", Laboratorio.Carpeta.StartsWith(cfg), Laboratorio.Carpeta);
            var m = Laboratorio.MisionBd(Dialectos.Sqlite);
            Check("misión de laboratorio: sin objetivos ni XP, campaña propia", Laboratorio.Es(m) && m.Objetivos.Count == 0 && m.XpRecompensa == 0 && m.Id == Laboratorio.IdSqlite);
            Check("código inicial de ejemplo", m.SqlInicial.Contains("CREATE TABLE IF NOT EXISTS pruebas"));
            Laboratorio.GuardarEditor(Dialectos.Sqlite, "SELECT 'mi teoría';");
            Check("el código del editor se conserva entre sesiones", Laboratorio.MisionBd(Dialectos.Sqlite).SqlInicial == "SELECT 'mi teoría';");
            Laboratorio.GuardarEditor(Dialectos.Sqlite, "SELECT 2;");
            Check("el editor reescribe siempre el mismo archivo (sin copias)",
                Directory.GetFiles(Laboratorio.Carpeta).Select(Path.GetFileName).SequenceEqual(new[] { "editor_sqlite.sql" }),
                string.Join(", ", Directory.GetFiles(Laboratorio.Carpeta).Select(Path.GetFileName)));

            Directory.CreateDirectory(Laboratorio.Carpeta);
            using (var s1 = new MotorSql(Laboratorio.RutaSqlite, conservarArchivo: true))
                s1.EjecutarSetup("CREATE TABLE IF NOT EXISTS t (x INTEGER); INSERT INTO t VALUES (42);");
            using (var s2 = new MotorSql(Laboratorio.RutaSqlite, conservarArchivo: true))
                Check("salir y entrar: las tablas y los datos siguen ahí", s2.Consultar("SELECT x FROM t")?.Filas.FirstOrDefault()?[0] == "42");
            using (var mision = new MotorSql(Path.Combine(cfg, "bancomax.db")))
                mision.EjecutarSetup("CREATE TABLE clientes (id INTEGER)");
            using (var s3 = new MotorSql(Laboratorio.RutaSqlite, conservarArchivo: true))
                Check("las misiones (bancomax.db) no tocan el archivo del laboratorio", s3.NombresTablas().SequenceEqual(new[] { "t" }), string.Join(",", s3.NombresTablas()));
            Check("«empezar de cero» en SQLite", Laboratorio.VaciarBd(Dialectos.Sqlite) is null && !File.Exists(Laboratorio.RutaSqlite) && Laboratorio.LeerEditor(Dialectos.Sqlite) is null);

            var perfil = new PlayerProfile();
            Check("por defecto se conserva el trabajo", perfil.LaboratorioConservar && perfil.MotorLaboratorioNexo == "sqlite");
            using (var s4 = new MotorSql(Laboratorio.RutaSqlite, conservarArchivo: true)) s4.EjecutarSetup("CREATE TABLE a (x)");
            Laboratorio.AlSalir(perfil, Laboratorio.MisionBd(Dialectos.Sqlite));
            Check("conservar = sí: al salir no se borra nada", File.Exists(Laboratorio.RutaSqlite));
            perfil.LaboratorioConservar = false;
            Laboratorio.AlSalir(perfil, Laboratorio.MisionBd(Dialectos.Sqlite));
            Check("conservar = no: al salir se borra el laboratorio de ese motor", !File.Exists(Laboratorio.RutaSqlite));

            Seccion("Laboratorio · Nexo (todo desbloqueado, Forja libre)");
            var mn = Laboratorio.MisionNexo();
            Check("sin lista de permitidos: todas las librerías y palabras clave", ProyectoNexo.Permitidos(mn, ProyectoNexo.Sqlite) is null);
            Check("sin objetivos", mn.Objetivos.Count == 0 && mn.EsScripting && Laboratorio.Es(mn));
            var raiz = Laboratorio.CarpetaNexo;
            Directory.CreateDirectory(raiz);
            foreach (var (ruta, contenido) in ProyectoNexo.Archivos(mn, ProyectoNexo.Sqlite, false))
            {
                var p = Path.Combine(raiz, ruta);
                Directory.CreateDirectory(Path.GetDirectoryName(p)!);
                File.WriteAllText(p, contenido);
            }
            Check("el proyecto trae .env con DB_URL y la app Forja de ejemplo",
                File.ReadAllText(Path.Combine(raiz, ".env")).Contains("DB_URL=sqlite://banco.db") && File.Exists(Path.Combine(raiz, "rutas/web.nx")));
            NexoResultado Correr1() => NexoApi.EjecutarProyecto(raiz, "main.nx", new NexoHost { RaizSandbox = raiz });
            var r1 = Correr1();
            var r2 = Correr1();
            Check("main.nx de ejemplo funciona", r1.Exito && r1.Salida.Contains("Apuntes guardados: 1"), Detalle(r1));
            Check("los datos persisten entre ejecuciones (2.ª vez: 2 apuntes)", r2.Exito && r2.Salida.Contains("Apuntes guardados: 2"), Detalle(r2));
            var todo = NexoApi.EjecutarCodigo("use fs; use json; use csv; use tiempo; use mates; use log; use seguridad; use orm; use entorno; use forja;\nclass A { static x = 1; }\nlet l = [x * 2 for x in 0..3 if x > 0];\nmatch 2 { 1 => print(\"uno\"), _ => print(l) }",
                new NexoHost { RaizSandbox = raiz, Permitidos = ProyectoNexo.Permitidos(mn, ProyectoNexo.Sqlite) });
            Check("todas las librerías y características desbloqueadas", todo.Exito && todo.Salida.Contains("[2, 4]"), Detalle(todo));

            using (var app = ForjaApp.Cargar(raiz, new NexoHost { RaizSandbox = raiz }))
            {
                Check("Forja: la app de ejemplo carga", app.Valida, string.Join("\n", app.ErroresCarga.Select(e => e.Descripcion)));
                if (app.Valida)
                {
                    var mig = app.Migrar();
                    Check("Forja: forja migrar", mig.Exito && mig.Salida.Contains("2026_01_01_crear_notas"), Detalle(mig));
                    var post = app.Despachar(SolicitudHttp.Crear("POST", "/notas", new Dictionary<string, object?> { ["titulo"] = "hola lab" }));
                    Check("Forja: POST /notas → 201", post.Estado == 201, post.Estado + " " + post.Cuerpo + string.Join("\n", post.Errores.Select(e => e.Descripcion)));
                    var get = app.Despachar(SolicitudHttp.Crear("GET", "/notas"));
                    Check("Forja: GET /notas devuelve la nota", get.Estado == 200 && get.Cuerpo.Contains("hola lab"), get.Cuerpo);
                    var hola = app.Despachar(SolicitudHttp.Crear("GET", "/hola?nombre=Ana"));
                    Check("Forja: ruta con función y query", hola.Estado == 200 && hola.Cuerpo.Contains("hola Ana"), hola.Cuerpo);
                    Check("Forja: rutas listadas", app.Rutas.Count == 4);
                }
            }
            using (var app2 = ForjaApp.Cargar(raiz, new NexoHost { RaizSandbox = raiz }))
                Check("Forja: la nota sigue ahí al volver a cargar la app (persistencia)",
                    app2.Valida && app2.Despachar(SolicitudHttp.Crear("GET", "/notas")).Cuerpo.Contains("hola lab"));
            Check("empezar de cero en Nexo borra el proyecto", Laboratorio.VaciarNexo() is null && !Directory.Exists(raiz));

            LaboratorioServidores();
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", antes);
        }
    }

    /// <summary>PostgreSQL y MySQL reales (solo si los servidores del juego responden: NEXO_PG / NEXO_MYSQL).</summary>
    private static void LaboratorioServidores()
    {
        Seccion("Laboratorio · PostgreSQL y MySQL reales (opcional)");
        if (Environment.GetEnvironmentVariable("NEXO_PG") is null && Environment.GetEnvironmentVariable("NEXO_MYSQL") is null)
        {
            Console.WriteLine("  (omitido: define NEXO_PG / NEXO_MYSQL con los servidores del juego en marcha)");
            return;
        }
        SandboxManager.PrepararAsync(new Progress<ProgresoSandbox>(_ => { })).GetAwaiter().GetResult();
        // espacio y proyecto de PRUEBA: el laboratorio real del jugador no se toca
        var esquemaReal = Laboratorio.Esquema;
        Laboratorio.Esquema = "laboratorio_pruebas";
        try { LaboratorioServidoresEn(); }
        finally { Laboratorio.Esquema = esquemaReal; }
    }

    private static void LaboratorioServidoresEn()
    {
        foreach (var d in new[] { Dialectos.Postgres, Dialectos.MySql })
        {
            if (!MotorFactory.Disponible(d, out var motivo)) { Console.WriteLine($"  (omitido {d}: {motivo})"); continue; }
            var m = Laboratorio.MisionBd(d);
            using (var consola = new ConsolaJuego(m, null))
            {
                // como el jugador: copia la línea entera de la instrucción (con el prompt) y la clave con espacios detrás
                var pegado = consola.EjecutarAsync($"jugador@bancomax:~$ Escribe:  {consola.ComandoConexionSugerido}").GetAwaiter().GetResult();
                var pideClave = consola.EsperandoClave;
                var abierta = consola.EjecutarAsync(SandboxManager.Clave + "   ").GetAwaiter().GetResult();
                Check($"{d}: pegar «Escribe:  {consola.ComandoConexionSugerido}» pide la clave y «clave   » abre la sesión",
                    pideClave && abierta.ConexionAbierta && consola.Conectado,
                    string.Join(" | ", pegado.Lineas.Concat(abierta.Lineas).Select(l => l.Texto)));
                string Correr(string linea) => string.Join("\n", consola.EjecutarAsync(linea).GetAwaiter().GetResult().Lineas.Select(l => l.Texto));
                if (d == Dialectos.Postgres)
                {
                    var metas = new[] { "\\dT", "\\ds", "\\dx", "\\dp", "\\c sqlquest_lab", "\\x" }.Select(Correr).ToList();
                    Check("postgres: \\dT \\ds \\dx \\dp \\c \\x responden sin «invalid command» ni errores",
                        metas.All(m => !m.Contains("invalid command") && !m.Contains("ERROR", StringComparison.Ordinal)), string.Join(" || ", metas));
                    var vertical = Correr("SELECT 1 AS uno, 'dos' AS dos;");
                    Check("postgres: con \\x el resultado sale en vertical (-[ RECORD 1 ]-)", vertical.Contains("RECORD 1") && vertical.Contains("dos | dos"), vertical);
                }
                else
                {
                    var vertical = Correr("SELECT 1 AS uno, 'dos' AS dos \\G");
                    Check("mysql: «SELECT … \\G» termina la consulta y la muestra en vertical", vertical.Contains("1. row") && vertical.Contains("dos: dos"), vertical);
                }
            }
            Laboratorio.VaciarBd(d);
            using (var s = MotorFactory.CrearPorDialecto(d))
            {
                s.EjecutarSetup(m.SetupSql);
                s.EjecutarSetup("CREATE TABLE teoria (id INT PRIMARY KEY, idea VARCHAR(40)); INSERT INTO teoria VALUES (1, 'probada');");
            }
            // una misión cualquiera se prepara entretanto (borra y crea SU esquema/base)
            using (var mision = MotorFactory.CrearPorDialecto(d))
                mision.EjecutarSetup(d == Dialectos.Postgres
                    ? "DROP SCHEMA IF EXISTS q299 CASCADE; CREATE SCHEMA q299; SET search_path TO q299; CREATE TABLE teoria (x INT);"
                    : "DROP DATABASE IF EXISTS q499; CREATE DATABASE q499; USE q499; CREATE TABLE teoria (x INT);");
            using (var s = MotorFactory.CrearPorDialecto(d))
            {
                s.EjecutarSetup(m.SetupSql);
                var fila = s.Consultar("SELECT idea FROM teoria WHERE id = 1")?.Filas.FirstOrDefault()?[0];
                Check($"{Dialectos.Nombre(d)}: salir y entrar conserva el trabajo, y las misiones no lo tocan", fila == "probada", fila ?? "null");
                Check($"{Dialectos.Nombre(d)}: el laboratorio solo ve su espacio", s.NombresTablas().SequenceEqual(new[] { "teoria" }), string.Join(",", s.NombresTablas()));
            }
            using (var limpiar = MotorFactory.CrearPorDialecto(d))
                limpiar.EjecutarSetup(d == Dialectos.Postgres ? "DROP SCHEMA IF EXISTS q299 CASCADE" : "DROP DATABASE IF EXISTS q499");
            Check($"{Dialectos.Nombre(d)}: empezar de cero", Laboratorio.VaciarBd(d) is null);
            using (var s = MotorFactory.CrearPorDialecto(d))
            {
                s.EjecutarSetup(m.SetupSql);
                Check($"{Dialectos.Nombre(d)}: tras vaciar, el laboratorio está vacío", s.NombresTablas().Count == 0, string.Join(",", s.NombresTablas()));
            }
            Laboratorio.VaciarBd(d);

            // Nexo en ese servidor: AsegurarBd crea la base una vez y luego la respeta
            var mn = Laboratorio.MisionNexo();
            mn.Id = 9919;   // base nexo_m9919, no la nexo_m9910 del jugador
            var motor = d == Dialectos.Postgres ? ProyectoNexo.Postgres : ProyectoNexo.MySql;
            ProyectoNexo.BorrarBd(mn, motor);
            ProyectoNexo.AsegurarBd(mn, motor, Temp());
            using (var b = ProyectoNexo.AbrirBd(mn, motor, "")!) b.EjecutarSetup("CREATE TABLE apuntes (id INT)");
            ProyectoNexo.AsegurarBd(mn, motor, Temp());
            using (var b = ProyectoNexo.AbrirBd(mn, motor, "")!)
                Check($"Nexo en {Dialectos.Nombre(d)}: volver a entrar no borra la base del proyecto", b.NombresTablas().Contains("apuntes"));

            // «apuntes» la creó el administrador (como las bases de versiones anteriores): AsegurarBd se la entregó
            // al usuario de Nexo, que trabaja con ella pero no tiene ningún poder de superusuario.
            var url = ProyectoNexo.Url(mn, motor);
            var privilegiado = d == Dialectos.Postgres
                ? "COPY (SELECT 1) TO PROGRAM 'true'"
                : "SELECT 1 INTO OUTFILE '/tmp/sqlquest_nexo_fuga.txt'";
            var rs = Correr($$"""
                use db;
                let c = db.conectar("{{url}}");
                c.ejecutar("INSERT INTO apuntes VALUES (1)");
                c.ejecutar("ALTER TABLE apuntes ADD COLUMN nota TEXT");
                c.ejecutar("CREATE TABLE propia (id INT)");
                print(c.valor("SELECT COUNT(*) FROM apuntes"));
                try { c.ejecutar("{{privilegiado}}"); print("PELIGRO"); } catch Error { print("denegado"); }
                """);
            Check($"Nexo en {Dialectos.Nombre(d)}: el usuario de la aplicación usa sus tablas y no tiene privilegios de administrador",
                rs.Exito && rs.Salida == "1\ndenegado\n", Detalle(rs));
            ProyectoNexo.BorrarBd(mn, motor);
        }
    }
}
