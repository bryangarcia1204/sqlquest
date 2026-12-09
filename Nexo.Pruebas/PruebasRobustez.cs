// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Diagnostics;
using SQLQuest.Services;
using SQLQuest.Services.Nexo;

namespace NexoPruebas;

/// <summary>Pruebas de los arreglos de la revisión de diciembre de 2026 (sandbox, límites, guardado seguro).</summary>
public static partial class Pruebas
{
    private static void Robustez()
    {
        Seccion("Robustez: sandbox SQLite");
        Falla("VACUUM main INTO bloqueado", "use db;\nlet c = db.conectar(\"sqlite://a.db\");\nc.ejecutar(\"VACUUM main INTO '/tmp/nexo_fuga.db'\");",
            "ErrorSeguridad", 3);
        Falla("VACUUM/**/INTO bloqueado", "use db;\nlet c = db.conectar(\"sqlite://a.db\");\nc.ejecutar(\"VACUUM/**/INTO '/tmp/nexo_fuga.db'\");",
            "ErrorSeguridad", 3);
        Check("no se creó el archivo de la fuga", !File.Exists("/tmp/nexo_fuga.db"));

        // Comillas dentro de comentarios engañan al filtro de texto (QuitarLiterales va antes que QuitarComentarios):
        // la barrera que de verdad lo para es SQLITE_LIMIT_ATTACHED = 0 en cada conexión SQLite de Nexo.
        var fuga = Path.Combine(Path.GetTempPath(), "nexo_fuga_camuflada.db").Replace('\\', '/');
        var camuflado = $"VACUUM /* ' */ INTO '{fuga}' /* ' */";
        File.Delete(fuga);
        var rv = Correr($"use db;\nlet c = db.conectar(\"sqlite://a.db\");\nc.ejecutar(\"{camuflado}\");");
        Check("VACUUM INTO camuflado con comillas en comentarios no escribe fuera", !rv.Exito && !File.Exists(fuga), Detalle(rv));
        using (var mem = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:"))
        {
            mem.Open();
            File.Delete(fuga);
            var rp = Correr($"use db;\nlet c = db.principal();\nc.ejecutar(\"{camuflado}\");",
                new NexoHost { RaizSandbox = Temp(), ConexionPorDefecto = () => mem });
            Check("…tampoco por la conexión principal del anfitrión", !rp.Exito && !File.Exists(fuga), Detalle(rp));
        }
        File.Delete(fuga);
        Salida("un comentario con VACUUM no bloquea un INSERT INTO", "use db;\nlet c = db.conectar(\"sqlite://a.db\");\nc.ejecutar(\"CREATE TABLE t(x)\");\nc.ejecutar(\"/* sin VACUUM */ INSERT INTO t VALUES (1)\");\nprint(c.valor(\"SELECT count(*) FROM t\"));", "1");
        Seccion("Robustez: usuarios de los servidores");
        // Rechazo antes de conectar: no necesita servidores (puerto 1, nadie escucha)
        Falla("Nexo no entra en PostgreSQL como administrador", "use db;\ndb.conectar(\"postgres://sqlquest:sqlquest@127.0.0.1:1/nexo_m1\");", "ErrorSeguridad", 2, "sqlquest_nexo");
        Falla("…ni en MySQL como root", "use db;\ndb.conectar(\"mysql://root:sqlquest@localhost:1/nexo_m1\");", "ErrorSeguridad", 2, "sqlquest_nexo");
        Falla("…ni con el usuario codificado en la URL", "use db;\ndb.conectar(\"postgres://sql%71uest:sqlquest@127.0.0.1:1/x\");", "ErrorSeguridad", 2);
        var rn = Correr("use db;\ndb.conectar(\"postgres://sqlquest_nexo:sqlquest@127.0.0.1:1/nexo_m1\");");
        Check("el usuario de Nexo sí pasa el filtro (falla al conectar, no por seguridad)",
            !rn.Exito && rn.Errores[0].Tipo == "ErrorConexion", Detalle(rn));
        var mision = new SQLQuest.Models.Mission { Id = 7 };
        Check("DB_URL del .env usa el usuario de Nexo",
            ProyectoNexo.Url(mision, ProyectoNexo.Postgres).StartsWith("postgres://sqlquest_nexo:") &&
            ProyectoNexo.Url(mision, ProyectoNexo.MySql).StartsWith("mysql://sqlquest_nexo:"));
        var viejo = Temp();
        Directory.CreateDirectory(Path.Combine(viejo, "src"));
        File.WriteAllText(Path.Combine(viejo, ".env"), "DB_URL=postgres://sqlquest:sqlquest@127.0.0.1:55432/nexo_m7\n");
        File.WriteAllText(Path.Combine(viejo, "src", "main.nx"), "let u = \"mysql://root:sqlquest@127.0.0.1:53306/nexo_m7\";\n");
        File.WriteAllText(Path.Combine(viejo, "notas.txt"), "postgres://sqlquest:sqlquest@x");
        var migrados = ProyectoNexo.MigrarUrlsAntiguas(viejo);
        Check("proyectos antiguos: la URL del administrador pasa a la de Nexo (.env y código)",
            migrados == 2
            && File.ReadAllText(Path.Combine(viejo, ".env")).Contains("postgres://sqlquest_nexo:sqlquest@127.0.0.1:55432/nexo_m7")
            && File.ReadAllText(Path.Combine(viejo, "src", "main.nx")).Contains("mysql://sqlquest_nexo:sqlquest@")
            && File.ReadAllText(Path.Combine(viejo, "notas.txt")) == "postgres://sqlquest:sqlquest@x"
            && ProyectoNexo.MigrarUrlsAntiguas(viejo) == 0, $"migrados={migrados}");

        Seccion("Robustez: sandbox SQLite (2)");
        Falla("«;» en la URL sqlite rechazado", "use db;\nlet c = db.conectar(\"sqlite://a.db;Data Source=/tmp/otra.db\");", "ErrorSeguridad", 2);
        Salida("conexiones: abrir y cerrar 40 veces", "use db;\nfor i in 0..40 { let c = db.conectar(\"sqlite://a.db\"); c.cerrar(); }\nprint(\"ok\");", "ok");
        Falla("conexiones: abrir sin cerrar tiene tope", "use db;\nlet l = [];\nfor i in 0..40 { l.agregar(db.conectar(\"sqlite://a.db\")); }", "ErrorConexion", 3, "conexiones");

        var cts = new CancellationTokenSource();
        cts.CancelAfter(500);
        var sw = Stopwatch.StartNew();
        var rq = Correr("use db;\nlet c = db.conectar(\"sqlite://a.db\");\nprint(c.valor(\"WITH RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x+1 FROM n) SELECT count(*) FROM n\"));",
            new NexoHost { RaizSandbox = Temp(), LimitePasos = int.MaxValue, Cancelacion = cts.Token });
        Check($"«Detener» interrumpe una consulta SQLite infinita ({sw.ElapsedMilliseconds} ms)",
            !rq.Exito && sw.ElapsedMilliseconds < 5000 && rq.Errores[0].Mensaje.Contains("cancelada"), Detalle(rq));

        Seccion("Robustez: archivos");
        Falla("fs.borrar(\".\") no borra la carpeta de la misión", "use fs;\nfs.escribir(\"x.txt\", \"hola\");\nfs.borrar(\".\");", "ErrorSeguridad", 3);
        Salida("fs.borrar de una subcarpeta sí funciona", "use fs;\nfs.crear_carpeta(\"tmp\");\nfs.escribir(\"tmp/a.txt\", \"1\");\nprint(fs.borrar(\"tmp\"), fs.existe(\"tmp\"));", "true false");
        Falla("cuota de disco de la carpeta (50 MB)", "use fs;\nlet t = \"a\" * 9000000;\nfor i in 0..10 { fs.escribir(f\"g{i}.txt\", t); }", "ErrorArchivo", 3, "MB");
        Falla("csv.escribir respeta el tamaño máximo de archivo", "use csv;\nlet s = \"a\" * 6000000;\ncsv.escribir(\"g.csv\", [[s], [s]]);", "ErrorArchivo", 3);
        Falla("csv.escribir respeta la cuota de la carpeta", "use csv;\nlet s = \"a\" * 9000000;\nfor i in 0..10 { csv.escribir(f\"c{i}.csv\", [[s]]); }", "ErrorArchivo", 3, "MB");
        Falla("la cuota cuenta bytes UTF-8, no caracteres", "use fs;\nlet t = \"€\" * 3600000;\nfs.escribir(\"e.txt\", t);", "ErrorArchivo", 3);
        var rb = Correr("use db;\nlet c = db.conectar(\"sqlite://grande.db\");\nc.ejecutar(\"CREATE TABLE b(x)\");\n" +
            "c.ejecutar(\"WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 70) INSERT INTO b SELECT randomblob(1000000) FROM n\");");
        Check("una base SQLite de Nexo no crece más allá de la cuota (50 MB)",
            !rb.Exito && rb.Errores[0].Mensaje.Contains("full", StringComparison.OrdinalIgnoreCase), Detalle(rb));

        if (!OperatingSystem.IsWindows())   // en Windows crear enlaces exige permisos especiales
        {
            var raizEnlace = Temp();
            var fuera = Temp();
            Directory.CreateSymbolicLink(Path.Combine(raizEnlace, "salida"), fuera);
            File.CreateSymbolicLink(Path.Combine(raizEnlace, "roto.txt"), Path.Combine(fuera, "creado_por_enlace.txt"));
            var hEnlace = new NexoHost { RaizSandbox = raizEnlace };
            Falla("un enlace simbólico a una carpeta de fuera no sirve para escapar", "use fs;\nfs.escribir(\"salida/x.txt\", \"fuga\");", "ErrorSeguridad", 2, "enlace", hEnlace);
            Falla("…ni un enlace roto (crearía el destino fuera)", "use fs;\nfs.escribir(\"roto.txt\", \"fuga\");", "ErrorSeguridad", 2, "enlace", hEnlace);
            Check("no se escribió nada fuera de la carpeta", !Directory.EnumerateFileSystemEntries(fuera).Any());
        }

        Seccion("Robustez: textos enormes");
        Falla("unir() no supera el tamaño máximo de texto", "let s = \"a\" * 10000000;\nlet t = [s, s, s].unir(\"\");", "ErrorValor", 2);
        Falla("reemplazar() calcula el tamaño final antes de reservar memoria", "let s = \"a\" * 1000000;\nlet t = s.reemplazar(\"a\", \"bbbbbbbbbbbbbbbbbbbbbbbbb\");", "ErrorValor", 2);
        Falla("número + texto enorme también tiene límite", "let s = \"a\" * 20000000;\nlet t = 5 + s;", "ErrorValor", 2);
        Salida("unir() y reemplazar() normales siguen igual", "print([1, \"b\", 3].unir(\"-\"), \"banana\".reemplazar(\"a\", \"o\"), 1 + \"x\");", "1-b-3 bonono 1x");
        Salida("borrar devuelve el espacio a la cuota", "use fs;\nlet t = \"a\" * 9000000;\nfor i in 0..10 { fs.escribir(f\"g{i}.txt\", t); fs.borrar(f\"g{i}.txt\"); }\nprint(\"ok\");", "ok");
        Salida("reescribir el mismo archivo no gasta cuota", "use fs;\nlet t = \"a\" * 9000000;\nfor i in 0..10 { fs.escribir(\"mismo.txt\", t); }\nprint(\"ok\");", "ok");

        Seccion("Robustez: bucles nativos y estructuras cíclicas");
        sw.Restart();
        Salida("1 ** 9223372036854775807 es instantáneo", "print(1 ** 9223372036854775807, 2 ** 10, (-1) ** 9223372036854775807);", "1 1024 -1");
        Check($"  … y tardó {sw.ElapsedMilliseconds} ms", sw.ElapsedMilliseconds < 3000);
        Salida("potencia que desborda pasa a real", "print(3 ** 40 > 1e18);", "true");
        var lim = new NexoHost { RaizSandbox = Temp(), LimitePasos = 100_000 };
        Salida("suma de 5 millones (sin tope de elementos, no materializa)", "print(suma(0..5000000));", "12499997500000",
            new NexoHost { RaizSandbox = Temp(), LimitePasos = int.MaxValue });
        Falla("suma(0..10**18) respeta el límite de pasos", "print(suma(0..10**18));", "ErrorLimite", 1, null, lim);
        Falla("(0..10**18).lista() no agota la memoria", "let l = (0..10**18).lista();", "ErrorValor", 1, "Demasiados", new NexoHost { RaizSandbox = Temp(), LimitePasos = 100_000 });
        Falla("lista(0..10**8) se corta por tamaño", "let l = lista(0..100000000);", "ErrorValor", 1, "Demasiados", new NexoHost { RaizSandbox = Temp(), LimitePasos = int.MaxValue });
        Salida("rango junto a long.MaxValue no da la vuelta", "print(rango(9223372036854775800, 9223372036854775807, 10).lista(), len(rango(9223372036854775800, 9223372036854775807, 10)));", "[9223372036854775800] 1");
        Salida("len de un rango de extremo a extremo", "print(len(rango(-9223372036854775807 - 1, 9223372036854775807, 4611686018427387904)));", "4");
        Falla("lista que se contiene a sí misma: == no tumba el juego", "let a = [];\na.agregar(a);\nlet b = [];\nb.agregar(b);\nprint(a == b);", "ErrorLimite", 5, "sí mismo");
        Salida("listas anidadas normales siguen comparando", "print([[1, [2]], {\"a\": [3]}] == [[1, [2]], {\"a\": [3]}], [[1, 2]] < [[1, 3]]);", "true true");
        Salida("tras el error de ciclo, la siguiente ejecución compara bien", "print([[1]] == [[1]]);", "true");

        Seccion("Robustez: errores que antes salían como «ErrorInterno»");
        Falla("int mínimo div -1", "print((-9223372036854775807 - 1) div -1);", "ErrorValor", 1, "Desbordamiento");
        Salida("int mínimo % -1 = 0", "print((-9223372036854775807 - 1) % -1, 7 div -1, -7 % -1);", "0 -7 0");
        Falla("f-string con ancho gigante", "let x = 1;\nprint(f\"{x:>1000000000}\");", "ErrorValor", 2, "ancho");
        Falla("f-string con número de ancho imposible", "let x = 1;\nprint(f\"{x:99999999999}\");", "ErrorValor", 2);
        Salida("f-strings normales siguen igual", "let x = 3.14159;\nprint(f\"[{x:.2f}] [{7:>4}] [{\"a\":^5}]\");", "[3.14] [   7] [  a  ]");
        Falla("comprensión de dict con clave null", "let d = {x: 1 for x in [null]};", "ErrorTipo", 1, "clave");
        Salida("rellenar con ancho enorme no reserva GB", "let s = \"x\".rellenar(5);\nprint(len(s));", "5");

        Seccion("Robustez: guardado seguro (ArchivoSeguro)");
        var dir = Temp();
        var ruta = Path.Combine(dir, "perfil.json");
        ArchivoSeguro.Escribir(ruta, "{\"v\":1}");
        ArchivoSeguro.Escribir(ruta, "{\"v\":2}");
        ArchivoSeguro.Escribir(ruta, "{\"v\":3}");
        Check("el principal tiene el último guardado", File.ReadAllText(ruta) == "{\"v\":3}");
        Check("una sola copia .bak con el anterior", File.ReadAllText(ruta + ".bak") == "{\"v\":2}");
        var archivos = Directory.GetFiles(dir).Select(Path.GetFileName).OrderBy(x => x).ToArray();
        Check("no se acumulan archivos (solo perfil.json y perfil.json.bak)",
            archivos.SequenceEqual(new[] { "perfil.json", "perfil.json.bak" }), string.Join(", ", archivos));
        File.WriteAllText(ruta, "{\"v\":3, cortado a mit");
        string? Valida(string json) { using var d = System.Text.Json.JsonDocument.Parse(json); return json; }
        var leido = ArchivoSeguro.Leer(ruta, Valida, out var deCopia);
        Check("perfil dañado → se recupera de la copia", leido == "{\"v\":2}" && deCopia, leido ?? "null");
        Check("el dañado se aparta a .danado para no perderlo", File.Exists(ruta + ".danado"));
        Check("tras recuperar, el principal vuelve a ser la copia buena", File.ReadAllText(ruta) == "{\"v\":2}");
        ArchivoSeguro.Escribir(ruta, "{\"v\":4}");
        Check("guardar después de recuperar no pisa la copia buena con el dañado", File.ReadAllText(ruta + ".bak") == "{\"v\":2}",
            File.ReadAllText(ruta + ".bak"));
        File.WriteAllText(ruta, "{roto");
        var otraVez = ArchivoSeguro.Leer(ruta, Valida, out var deCopia2);
        Check("un segundo fallo también se recupera", otraVez == "{\"v\":2}" && deCopia2, otraVez ?? "null");
        File.WriteAllText(ruta, "{roto");
        File.Delete(ruta + ".bak");
        var nada = ArchivoSeguro.Leer(ruta, Valida, out _);
        Check("sin copia y dañado → null (perfil nuevo, el dañado queda apartado)", nada is null && File.Exists(ruta + ".danado"));
        var vacio = ArchivoSeguro.Leer(Path.Combine(dir, "no-existe.json"), Valida, out var dc2);
        Check("sin archivos → null sin crear nada", vacio is null && !dc2 && !File.Exists(Path.Combine(dir, "no-existe.json.danado")));
    }
}
