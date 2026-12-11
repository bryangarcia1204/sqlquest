// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Net;
using System.Net.Sockets;
using SQLQuest.Models;
using SQLQuest.Services;
using SQLQuest.Services.Nexo;
using SQLQuest.Services.Redis;

namespace NexoPruebas;

/// <summary>Pruebas de los problemas medios de la revisión (recompensas, separador SQL, traductor, cliente Redis).</summary>
public static partial class Pruebas
{
    private static void Medios()
    {
        Seccion("Recompensas: una sola regla");
        var perfil = new PlayerProfile();
        var m = new Mission { Id = 1, XpRecompensa = 40, MonedasRecompensa = 25, Objetivos = { new MissionObjective(), new MissionObjective() } };
        var r1 = Recompensas.Aplicar(perfil, m, 40, 3);
        Check("primera vez: XP y monedas de la misión", r1.PrimeraVez && r1.Xp == 40 && r1.Monedas == 25 && perfil.XpTotal == 40 && perfil.Monedas == 55);
        for (var i = 0; i < 50; i++) Recompensas.Aplicar(perfil, m, 40, 1);
        Check("repetir 50 veces no da XP (antes abría etapas)", perfil.XpTotal == 40, $"XP = {perfil.XpTotal}");
        Check("repetir da 10 monedas cada vez", perfil.Monedas == 55 + 50 * Recompensas.MonedasRepeticion, $"monedas = {perfil.Monedas}");
        Check("objetivos y misiones completadas solo cuentan una vez", perfil.ObjetivosCompletados == 2 && perfil.NivelesCompletados.Count(x => x == 1) == 1);
        Check("las ejecuciones sí se acumulan", perfil.EjecucionesRealizadas == 53);
        perfil.ModoDebug = true; perfil.TutorialesVistos.Add("sqlite"); perfil.DirectorPresentado = true;
        var p2 = System.Text.Json.JsonSerializer.Deserialize<PlayerProfile>(System.Text.Json.JsonSerializer.Serialize(perfil))!;
        Check("el perfil serializa sin el campo interno RecuperadoDeCopia", !System.Text.Json.JsonSerializer.Serialize(perfil).Contains("RecuperadoDeCopia") && p2.XpTotal == 40);

        Seccion("Comprobación de objetivos sin tildes (teclados sin ñ ni acentos)");
        Check("«Limites actualizados: 3» vale por «Límites actualizados: 3»", TextoFlexible.Contiene("Limites actualizados: 3\n", "Límites actualizados: 3"));
        Check("ñ, ü, ¿¡, comillas tipográficas, guion largo y espacios dobles",
            TextoFlexible.Contiene("anos de pinguino: ?Seguro? \"ok\" - fin  total", "Años de pingüino: ¿Seguro? «ok» — fin total"));
        Check("pero un texto distinto sigue sin valer", !TextoFlexible.Contiene("Limite actualizado: 3", "Límites actualizados: 3")
            && !TextoFlexible.Contiene("Limites actualizados: 4", "Límites actualizados: 3"));
        Check("resultados SQL: 'Ana Muñoz' = 'Ana Munoz' (y los números siguen comparándose como números)",
            MotorSql.Coincide(new ResultadoConsulta(new List<string> { "n", "s" }, new List<string[]> { new[] { "Ana Munoz", "10.50" } }),
                new List<List<string>> { new() { "Ana Muñoz", "10.5" } }, true));

        Seccion("Archivadores de comandos SQL (catálogo)");
        foreach (var d in new[] { Dialectos.Postgres, Dialectos.MySql, Dialectos.Sqlite })
        {
            var fichas = SQLQuest.Services.Lenguajes.CatalogoSql.Para(d);
            var huerfanas = fichas.Where(f => !SQLQuest.Services.Lenguajes.CatalogoSql.Grupos.Contains(f.Grupo)).Select(f => f.Nombre + "→" + f.Grupo).ToList();
            var vacias = fichas.Where(f => string.IsNullOrWhiteSpace(f.Sintaxis) || string.IsNullOrWhiteSpace(f.Descripcion) || string.IsNullOrWhiteSpace(f.Ejemplo)).Select(f => f.Nombre).ToList();
            var panel = SQLQuest.Services.Lenguajes.CatalogoSql.Panel(d, "");
            Check($"{d}: {fichas.Count} fichas en {panel.Count} archivadores, todas en un archivador conocido y completas",
                huerfanas.Count == 0 && vacias.Count == 0 && panel.Sum(g => g.Comandos.Count) == fichas.Count,
                "sin archivador: " + string.Join(", ", huerfanas) + " · vacías: " + string.Join(", ", vacias));
        }
        var nombresPg = SQLQuest.Services.Lenguajes.CatalogoSql.Para(Dialectos.Postgres).Select(f => f.Nombre).ToHashSet();
        var nombresMy = SQLQuest.Services.Lenguajes.CatalogoSql.Para(Dialectos.MySql).Select(f => f.Nombre).ToHashSet();
        Check("hay fichas de tipos, fechas, ventana y terminal (INTEGER, NUMERIC, INTERVAL, LAG, pg_dump / DECIMAL, DATE_FORMAT, mysqldump)",
            new[] { "INTEGER", "NUMERIC", "TIMESTAMPTZ", "INTERVAL", "DATE_TRUNC", "LAG", "DENSE_RANK", "pg_dump", "pg_restore", "\\dT", "nextval", "RAISE" }.All(nombresPg.Contains)
            && new[] { "DECIMAL", "VARCHAR", "DATE_FORMAT", "DATEDIFF", "mysqldump", "SIGNAL", "DECLARE HANDLER", "\\G" }.All(nombresMy.Contains));

        Seccion("Terminal: pegar una línea copiada de las instrucciones");
        Check("«Escribe:  mysql …» → mysql …", ConsolaJuego.QuitarPrefijoShell("Escribe:  mysql -h 127.0.0.1 -P 53306 -u root -p sqlquest_lab") == "mysql -h 127.0.0.1 -P 53306 -u root -p sqlquest_lab");
        Check("con el prompt copiado: «jugador@bancomax:~$ Escribe:  psql …» → psql …",
            ConsolaJuego.QuitarPrefijoShell("jugador@bancomax:~$ Escribe:  psql -h 127.0.0.1 -U sqlquest") == "psql -h 127.0.0.1 -U sqlquest");
        Check("«$ pg_dump …» y «Usa: psql …»", ConsolaJuego.QuitarPrefijoShell("$ pg_dump -f copia.sql") == "pg_dump -f copia.sql"
            && ConsolaJuego.QuitarPrefijoShell("Usa: psql") == "psql");
        Check("un comando normal no cambia", ConsolaJuego.QuitarPrefijoShell("mysql -u root -p") == "mysql -u root -p"
            && ConsolaJuego.QuitarPrefijoShell("ls") == "ls");
        Check("en sesión: «sqlquest_lab=# SELECT 1;», «mysql> SELECT 1;», «127.0.0.1:56379[1]> GET a»",
            ConsolaJuego.QuitarPrefijoSesion("sqlquest_lab=# SELECT 1;") == "SELECT 1;" && ConsolaJuego.QuitarPrefijoSesion("mysql> SELECT 1;") == "SELECT 1;"
            && ConsolaJuego.QuitarPrefijoSesion("127.0.0.1:56379[1]> GET a") == "GET a");
        Check("en sesión el SQL normal no cambia (ni $$ de PostgreSQL ni ->> de JSON)",
            ConsolaJuego.QuitarPrefijoSesion("SELECT datos->>'a' FROM t;") == "SELECT datos->>'a' FROM t;"
            && ConsolaJuego.QuitarPrefijoSesion("$$ LANGUAGE plpgsql;") == "$$ LANGUAGE plpgsql;");

        Seccion("Separador de sentencias");
        var pgBarra = SqlScriptSplitter.Split(@"UPDATE t SET ruta='C:\dir\'; DELETE FROM t WHERE id = 1;");
        Check("PostgreSQL/SQLite: la barra no escapa la comilla", pgBarra.Count == 2, string.Join(" | ", pgBarra));
        var myBarra = SqlScriptSplitter.Split(@"INSERT INTO t VALUES ('it\'s; ok'); SELECT 1;", barraEscapa: true);
        Check("MySQL: «\\'» sigue escapando", myBarra.Count == 2 && myBarra[0].Contains("ok')"), string.Join(" | ", myBarra));
        const string volcado = "-- MySQL dump 10.13\n/*!40101 SET NAMES utf8mb4 */;\n/*!40014 SET @OLD_FOREIGN_KEY_CHECKS=@@FOREIGN_KEY_CHECKS, FOREIGN_KEY_CHECKS=0 */;\n" +
                               "/* comentario normal */;\nDROP TABLE IF EXISTS `clientes`;\n/*!40014 SET FOREIGN_KEY_CHECKS=@OLD_FOREIGN_KEY_CHECKS */;";
        var dump = SqlScriptSplitter.Split(volcado, barraEscapa: true);
        Check("MySQL: los comentarios ejecutables /*!…*/ de mysqldump se ejecutan; los normales no",
            dump.Count == 4 && dump[1].Contains("FOREIGN_KEY_CHECKS=0") && dump[3].Contains("@OLD_FOREIGN_KEY_CHECKS"), string.Join(" | ", dump));
        Check("PostgreSQL/SQLite: /*!…*/ sigue siendo solo un comentario", SqlScriptSplitter.Split("/*!40101 SET NAMES utf8 */;").Count == 0);
        // terminal: ¿ya se puede enviar lo escrito? (antes contaba comillas y se quedaba esperando para siempre)
        Check("terminal: «'it\\'s';» en MySQL está completa", SqlScriptSplitter.Completa(@"INSERT INTO t VALUES ('it\'s');", true));
        Check("terminal: un «don't» en un comentario no la deja abierta",
            SqlScriptSplitter.Completa("-- don't panic\nSELECT 1;") && SqlScriptSplitter.Completa("SELECT 1; -- y no olvides el 'commit"));
        Check("terminal: /* it's */ tampoco", SqlScriptSplitter.Completa("SELECT /* it's */ 1;"));
        Check("terminal: sigue esperando si falta el «;», la comilla o el $$",
            !SqlScriptSplitter.Completa("SELECT 1") && !SqlScriptSplitter.Completa("SELECT 'a;") &&
            !SqlScriptSplitter.Completa("CREATE FUNCTION f() RETURNS int AS $$ BEGIN RETURN 1;") &&
            !SqlScriptSplitter.Completa("SELECT 1; /* sin cerrar;"));
        Check("terminal: un trigger de SQLite espera hasta su END;",
            !SqlScriptSplitter.Completa("CREATE TRIGGER tr AFTER INSERT ON t BEGIN\n  UPDATE t SET b = 1;") &&
            SqlScriptSplitter.Completa("CREATE TRIGGER tr AFTER INSERT ON t BEGIN\n  UPDATE t SET b = 1;\nEND;"));
        Check("terminal: solo comentarios cuenta como completa (no hay nada que esperar)", SqlScriptSplitter.Completa("-- nada"));
        var eStr = SqlScriptSplitter.Split(@"SELECT E'a\'; b'; SELECT 2;");
        Check("PostgreSQL E'…': la barra escapa", eStr.Count == 2, string.Join(" | ", eStr));
        var normal = SqlScriptSplitter.Split("SELECT 'a;b'; SELECT 'x''y;'; CREATE FUNCTION f() RETURNS int AS $$ BEGIN RETURN 1; END $$ LANGUAGE plpgsql;");
        Check("comillas dobladas y $$ siguen bien", normal.Count == 3, string.Join(" | ", normal));
        var trig = SqlScriptSplitter.Split("CREATE TABLE t(a, b);\nCREATE TRIGGER tr AFTER INSERT ON t BEGIN\n  UPDATE t SET b = CASE WHEN NEW.a > 0 THEN 1 ELSE 0 END WHERE rowid = NEW.rowid;\n  INSERT INTO log VALUES (NEW.end);\nEND;\nINSERT INTO t(a) VALUES (5);");
        Check("SQLite: CREATE TRIGGER … BEGIN …; END va entero (con CASE … END y una columna «end» dentro)",
            trig.Count == 3 && trig[1].StartsWith("CREATE TRIGGER") && trig[1].TrimEnd().EndsWith("END"), string.Join(" | ", trig));
        var temp = SqlScriptSplitter.Split("create temp trigger if not exists x before delete on t begin select raise(abort, 'no'); end; select 1;");
        Check("…también TEMP TRIGGER en minúsculas", temp.Count == 2, string.Join(" | ", temp));
        var pgTrig = SqlScriptSplitter.Split("CREATE TRIGGER t1 BEFORE INSERT ON t FOR EACH ROW EXECUTE FUNCTION f(); SELECT 1;");
        Check("…y un trigger de PostgreSQL sin BEGIN se separa normal", pgTrig.Count == 2, string.Join(" | ", pgTrig));
        var almohadilla = SqlScriptSplitter.Split("# it's a comment; really\nSELECT 1; # otra ' más\nSELECT 2;", barraEscapa: true);
        Check("MySQL: «#» es comentario de línea (una comilla dentro no abre un texto)",
            almohadilla.Count == 2 && almohadilla[0].EndsWith("SELECT 1") && almohadilla[1].TrimEnd().EndsWith("SELECT 2"), string.Join(" | ", almohadilla));
        Check("…pero no en PostgreSQL/SQLite, y $$ en MySQL no es un bloque",
            SqlScriptSplitter.Split("SELECT '#'; SELECT 2;").Count == 2 &&
            SqlScriptSplitter.Split("SELECT '$$'; SELECT $$a; b$$;", barraEscapa: true).Count == 3);
        using (var sq = new MotorSql(null))
        {
            sq.EjecutarSetup("CREATE TABLE t(a, b); CREATE TRIGGER tr AFTER INSERT ON t BEGIN UPDATE t SET b = NEW.a * 2 WHERE rowid = NEW.rowid; END; INSERT INTO t(a) VALUES (21);");
            var b = sq.Consultar("SELECT b FROM t")?.Filas.FirstOrDefault()?[0];
            Check("SQLite real: el trigger se crea y funciona", b == "42", b ?? "null");
        }
        Check("MySQL con DELIMITER",SQLQuest.Services.MotorMySql.Dividir("DELIMITER ;;\nCREATE TRIGGER x BEFORE INSERT ON t FOR EACH ROW BEGIN SET NEW.a = 1; END;;\nDELIMITER ;\nINSERT INTO t VALUES (1);").Count == 2);

        var delimComillas = SQLQuest.Services.MotorMySql.Dividir("DELIMITER //\nCREATE PROCEDURE p() BEGIN SELECT 'http://x//y'; SELECT \"a//b\"; -- fin // no\n SELECT 1; END //\nDELIMITER ;\nSELECT 2;");
        Check("MySQL DELIMITER //: no corta dentro de textos ni comentarios", delimComillas.Count == 2 && delimComillas[0].Contains("'http://x//y'") && delimComillas[0].TrimEnd().EndsWith("END"),
            string.Join(" | ", delimComillas));

        Seccion("Transacción abierta al terminar la misión (SQLite)");
        using (var tx = new MotorSql())
        {
            tx.EjecutarSetup("CREATE TABLE c(id INTEGER PRIMARY KEY, s INT); INSERT INTO c VALUES (1, 10);");
            tx.EjecutarJugador("SAVEPOINT a; UPDATE c SET s = 0;", out _);
            Check("SAVEPOINT sin BEGIN abre una transacción (antes se podía terminar sin confirmar)", tx.TransaccionAbierta);
            tx.EjecutarJugador("RELEASE a;", out _);
            Check("RELEASE del savepoint exterior la confirma", !tx.TransaccionAbierta);
            tx.EjecutarJugador("BEGIN; UPDATE c SET s = 5;", out _);
            Check("BEGIN … sin COMMIT sigue abierta", tx.TransaccionAbierta);
            tx.EjecutarJugador("COMMIT;", out _);
            Check("tras COMMIT ya no", !tx.TransaccionAbierta);
            tx.EjecutarJugador("BEGIN; ROLLBACK;", out _);
            Check("BEGIN; ROLLBACK la cierra", !tx.TransaccionAbierta);
        }

        Seccion("Traductor SQL de Nexo (SQLite → PostgreSQL/MySQL)");
        var tr = TraductorSql.Traducir("CREATE TABLE notas (id INTEGER PRIMARY KEY AUTOINCREMENT, t TEXT, v REAL); INSERT INTO notas(t, v) VALUES ('Cuenta REAL; PRAGMA x;', 1.5);", ProyectoNexo.Postgres);
        Check("los tipos se traducen", tr.Contains("SERIAL PRIMARY KEY") && tr.Contains("v DOUBLE PRECISION"), tr);
        Check("el texto entre comillas queda intacto", tr.Contains("'Cuenta REAL; PRAGMA x;'"), tr);
        var trF = TraductorSql.Traducir("INSERT INTO log(f, g) SELECT datetime('now'), GROUP_CONCAT(nombre, '; ') FROM c;", ProyectoNexo.Postgres);
        Check("funciones con textos se siguen traduciendo", trF.Contains("CURRENT_TIMESTAMP") && trF.Contains("STRING_AGG((nombre)::text, '; ')"), trF);
        var trM = TraductorSql.Traducir("SELECT IFNULL(x, 'BLOB') FROM t", ProyectoNexo.MySql);
        Check("MySQL: IFNULL → COALESCE sin tocar 'BLOB'", trM.Contains("COALESCE(x, 'BLOB')"), trM);
        var trO = TraductorSql.Traducir("SELECT 'it''s REAL' AS a", ProyectoNexo.Postgres);
        Check("comillas dobladas dentro del literal", trO == "SELECT 'it''s REAL' AS a", trO);

        Seccion("Cliente Redis");
        var srv = new TcpListener(IPAddress.Loopback, 0);
        srv.Start();
        var puerto = ((IPEndPoint)srv.LocalEndpoint).Port;
        _ = Task.Run(async () =>
        {
            using var c = await srv.AcceptTcpClientAsync();
            var s = c.GetStream();
            var buf = new byte[1024];
            await s.ReadAsync(buf);
            await s.WriteAsync("$100\r\nsolo unos bytes"u8.ToArray());
            await s.FlushAsync();
            c.Close();
        });
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Exception? error = null;
        var hilo = new Thread(() =>
        {
            try { using var cli = new RedisRespClient("127.0.0.1", puerto); cli.Ejecutar("GET", "x"); }
            catch (Exception e) { error = e; }
        }) { IsBackground = true };
        hilo.Start();
        var termino = hilo.Join(5000);
        srv.Stop();
        Check($"si Redis corta a mitad de respuesta, error en vez de bucle infinito ({sw.ElapsedMilliseconds} ms)",
            termino && error is IOException, error?.ToString() ?? "sin error / colgado");

        var emu = new RedisEmulador();
        string? errSet = null;
        try { emu.Ejecutar("SET", "prueba:ex", "v", "EX"); } catch (RedisError e) { errSet = e.Message; } catch (Exception e) { errSet = "NO RedisError: " + e.GetType().Name; }
        Check("emulador: «SET k v EX» sin segundos da «syntax error» (no «conexión perdida»)", errSet == "ERR syntax error", errSet ?? "sin error");
        Check("emulador: «SET k v EX 60» sigue funcionando", emu.Ejecutar("SET", "prueba:ex", "v", "EX", "60") as string == "OK");
        emu.Ejecutar("DEL", "prueba:ex");
    }
}
