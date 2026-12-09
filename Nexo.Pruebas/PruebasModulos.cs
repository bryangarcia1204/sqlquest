// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Services.Nexo;
using NexoApi = SQLQuest.Services.Nexo.Nexo;

namespace NexoPruebas;

public static partial class Pruebas
{
    private static void Biblioteca()
    {
        Seccion("Biblioteca estándar");
        var dir = Temp();
        var h = new NexoHost { RaizSandbox = dir };
        Salida("fs: escribir, leer, listar y sandbox", """
            use fs;
            fs.escribir("datos/a.txt", "hola");
            fs.agregar("datos/a.txt", " mundo");
            print(fs.leer("datos/a.txt"), fs.existe("datos/a.txt"), fs.listar("datos"));
            try { fs.leer("../secreto.txt"); } catch ErrorSeguridad as e { print("bloqueado"); }
            try { fs.escribir("/etc/x", "y"); } catch ErrorSeguridad { print("bloqueado2"); }
            try { fs.leer("datos/../../x"); } catch ErrorSeguridad { print("bloqueado3"); }
            try { fs.leer("no.txt"); } catch ErrorArchivo { print("no existe"); }
            """, "hola mundo true [\"a.txt\"]\nbloqueado\nbloqueado2\nbloqueado3\nno existe", h);
        Salida("fs: los archivos persisten entre ejecuciones", """
            use fs;
            print(fs.leer("datos/a.txt"));
            print(fs.borrar("datos/a.txt"), fs.existe("datos/a.txt"));
            """, "hola mundo\ntrue false", h);
        Check("fs no escribe fuera del sandbox", !File.Exists(Path.Combine(Path.GetDirectoryName(dir)!, "secreto.txt")));

        Salida("json", """
            use json;
            let t = json.codificar({"a": [1, 2.5, true, null], "b": "x", "ñ": "ü"});
            print(t);
            let d = json.decodificar(t);
            print(d["a"][1] + 1, d["b"], tipo(d["a"][0]));
            print(json.codificar([1, {"x": 2}], 2));
            class P { nombre = "Ana"; priv clave = "x"; }
            print(json.codificar(P()));
            try { json.decodificar("{mal"); } catch ErrorValor { print("inválido"); }
            """, "{\"a\":[1,2.5,true,null],\"b\":\"x\",\"ñ\":\"ü\"}\n3.5 x int\n[\n  1,\n  {\n    \"x\": 2\n  }\n]\n{\"nombre\":\"Ana\"}\ninválido");

        Salida("csv", """
            use csv; use fs;
            fs.escribir("c.csv", "nombre,edad\nAna,30\n\"Pérez, Luis\",41\n");
            let filas = csv.leer("c.csv");
            print(len(filas), filas[1]["nombre"], filas[0]["edad"] + "!");
            print(csv.leer("c.csv", convertir=true)[0]["edad"] + 1);
            csv.escribir("s.csv", [{"a": 1, "b": "x,y"}, {"a": 2, "b": "z"}]);
            print(fs.leer("s.csv"));
            """, "2 Pérez, Luis 30!\n31\na,b\n1,\"x,y\"\n2,z");

        Salida("log, mates y tiempo", """
            use log; use mates; use tiempo;
            log.info("hola");
            log.aviso("cuidado", 3);
            log.error("fallo");
            print(mates.redondear(3.14159, 2), mates.raiz(16), mates.max(3, 9, 2), mates.piso(2.7), mates.techo(2.1));
            let a = mates.aleatorio(1, 6);
            print(a >= 1 and a <= 6, mates.PI > 3.14);
            print(len(tiempo.ahora()) == 19, tiempo.marca() > 0);
            tiempo.dormir(5);
            """, "[INFO] hola\n[AVISO] cuidado 3\n[ERROR] fallo\n3.14 4.0 9 2 3\ntrue true\ntrue true");

        var r1 = Correr("use mates;\nprint(mates.aleatorio(1, 1000000), mates.aleatorio(1, 1000000));", new NexoHost { RaizSandbox = Temp(), Semilla = 42 });
        var r2 = Correr("use mates;\nprint(mates.aleatorio(1, 1000000), mates.aleatorio(1, 1000000));", new NexoHost { RaizSandbox = Temp(), Semilla = 42 });
        Check("semilla hace aleatorio reproducible", r1.Exito && r1.Salida == r2.Salida, r1.Salida + " / " + r2.Salida);

        Salida("seguridad", """
            use seguridad;
            let h = seguridad.hash("clave123");
            print(h.empieza("pbkdf2_sha256$"), seguridad.verificar("clave123", h), seguridad.verificar("otra", h));
            print(seguridad.escapar_html("<b>&</b>"));
            print(seguridad.es_entero("42"), seguridad.es_entero("4x"));
            print(seguridad.lista_blanca("nombre", ["nombre", "saldo"]));
            print(seguridad.lista_blanca("x", ["a"], "a"));
            try { seguridad.lista_blanca("x; DROP", ["nombre"]); } catch ErrorSeguridad { print("rechazado"); }
            """, "true true false\n&lt;b&gt;&amp;&lt;/b&gt;\ntrue false\nnombre\na\nrechazado");
    }

    private static void BaseDeDatos()
    {
        Seccion("Módulo db (SQLite)");
        var dir = Temp();
        var h = new NexoHost { RaizSandbox = dir };
        var codigo = """
            use db;
            let c = db.conectar("sqlite://banco.db");
            print(c.motor);
            c.ejecutar("DROP TABLE IF EXISTS clientes");
            c.ejecutar("CREATE TABLE clientes (id INTEGER PRIMARY KEY, nombre TEXT NOT NULL, saldo REAL, email TEXT UNIQUE)");
            c.ejecutar("INSERT INTO clientes (nombre, saldo, email) VALUES (?, ?, ?)", ["Ana", 100.5, "a@x"]);
            print(c.insertar_id());
            print(c.ejecutar("INSERT INTO clientes (nombre, saldo, email) VALUES (:n, :s, :e)", {"n": "Luis", "s": 50, "e": "l@x"}));
            let filas = c.consultar("SELECT nombre, saldo FROM clientes ORDER BY id");
            for f in filas { print(f["nombre"], f["saldo"]); }
            print(c.valor("SELECT COUNT(*) FROM clientes"));
            print(c.uno("SELECT * FROM clientes WHERE id = ?", [99]));
            print(c.uno("SELECT nombre FROM clientes WHERE id = ?", [1]));
            try { c.ejecutar("INSERT INTO clientes (nombre, email) VALUES ('X', 'a@x')"); } catch ErrorIntegridad as e { print("duplicado"); }
            try { c.ejecutar("INSERT INTO clientes (email) VALUES ('z@x')"); } catch ErrorIntegridad as e { print("nulo"); }
            try { c.consultar("SELEC mal"); } catch ErrorDB as e { print("sql malo", e.sql); }
            try { c.consultar("SELECT * FROM clientes WHERE id = ?", []); } catch ErrorDB as e { print("faltan parámetros"); }
            try {
                c.transaccion(fn() {
                    c.ejecutar("UPDATE clientes SET saldo = saldo - 30 WHERE id = 1");
                    throw ErrorValor("falla a mitad");
                });
            } catch ErrorValor { print("revertido"); }
            print(c.valor("SELECT saldo FROM clientes WHERE id = 1"));
            c.transaccion(fn() { c.ejecutar("UPDATE clientes SET saldo = saldo - 30 WHERE id = 1"); });
            print(c.valor("SELECT saldo FROM clientes WHERE id = 1"));
            c.iniciar();
            c.ejecutar("DELETE FROM clientes");
            c.revertir();
            print(c.valor("SELECT COUNT(*) FROM clientes"));
            print(c.tablas());
            let st = c.preparar("SELECT nombre FROM clientes WHERE id = ?");
            print(st.valor([2]));
            print(c.valor("SELECT ':no_es_param' || ?", ["!"]));
            try { c.ejecutar("ATTACH DATABASE 'otro.db' AS otro"); } catch ErrorSeguridad { print("attach bloqueado"); }
            c.cerrar();
            try { c.consultar("SELECT 1"); } catch ErrorConexion { print("cerrada"); }
            """;
        var r = Correr(codigo, h);
        var esperado = "sqlite\n1\n1\nAna 100.5\nLuis 50.0\n2\nnull\n{\"nombre\": \"Ana\"}\nduplicado\nnulo\nsql malo SELEC mal\nfaltan parámetros\nrevertido\n100.5\n70.5\n2\n[\"clientes\"]\nLuis\n:no_es_param!\nattach bloqueado\ncerrada";
        Check("db sqlite: consultas, parámetros, errores y transacciones", r.Exito && r.Salida.TrimEnd('\n') == esperado, "esperado:\n" + esperado + "\n" + Detalle(r));
        Check("SqlEjecutado registra consultas, BEGIN y ROLLBACK", r.SqlEjecutado.Contains("BEGIN") && r.SqlEjecutado.Contains("ROLLBACK") && r.SqlEjecutado.Contains("COMMIT")
            && r.SqlEjecutado.Any(s => s.StartsWith("INSERT INTO clientes (nombre, saldo, email) VALUES (?, ?, ?)  -- parámetros: [\"Ana\", 100.5, \"a@x\"]")), string.Join("\n", r.SqlEjecutado));
        Check("la base sqlite persiste en el sandbox", File.Exists(Path.Combine(dir, "banco.db")));

        Salida("inyección SQL: concatenar es vulnerable, parámetros no", """
            use db;
            let c = db.conectar("sqlite://:memory:");
            c.ejecutar("CREATE TABLE usuarios (nombre TEXT, clave TEXT)");
            c.ejecutar("INSERT INTO usuarios VALUES ('admin', 'secreta')");
            let entrada = "' OR '1'='1";
            let inseguro = c.consultar("SELECT * FROM usuarios WHERE nombre = 'x' AND clave = '" + entrada + "'");
            print(len(inseguro), inseguro[0]["nombre"]);
            let seguro = c.consultar("SELECT * FROM usuarios WHERE nombre = ? AND clave = ?", ["x", entrada]);
            print(len(seguro));
            let id = "1; DROP TABLE usuarios";
            try { c.ejecutar("DELETE FROM usuarios WHERE rowid = " + id); } catch ErrorDB { print("error"); }
            print(c.tablas());
            """, "1 admin\n0\n[]");

        var hc = new NexoHost { RaizSandbox = Temp() };
        hc.Conexiones["principal"] = "sqlite://principal.db";
        hc.Conexiones["replica"] = "sqlite://replica.db";
        hc.ConexionesCaidas.Add("principal");
        Salida("conexión caída y failover a réplica", """
            use db;
            let c = null;
            try { c = db.principal(); } catch ErrorConexion as e { print("caída:", e.mensaje); c = db.nombrada("replica"); }
            print(c.motor, es_instancia(ErrorConexion("x"), ErrorDB));
            try { db.nombrada("otra"); } catch ErrorConexion { print("no configurada"); }
            """, "caída: No se pudo conectar con «principal»: servidor no responde.\nsqlite true\nno configurada", hc);

        var mem = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        mem.Open();
        using (var cmd = mem.CreateCommand()) { cmd.CommandText = "CREATE TABLE t (x INTEGER); INSERT INTO t VALUES (7);"; cmd.ExecuteNonQuery(); }
        var hp = new NexoHost { RaizSandbox = Temp(), ConexionPorDefecto = () => mem };
        Salida("conexión por defecto inyectada por el anfitrión", """
            use db;
            print(db.principal().valor("SELECT x FROM t"));
            """, "7", hp);
        Check("la conexión inyectada abierta no se cierra", mem.State == System.Data.ConnectionState.Open);
        mem.Dispose();

        Falla("postgres solo a localhost", "use db;\ndb.conectar(\"postgres://u:p@ejemplo.com:5432/x\");", "ErrorSeguridad", 2);
        Falla("sqlite fuera del sandbox", "use db;\ndb.conectar(\"sqlite://../fuera.db\");", "ErrorSeguridad", 2);
    }

    private static void OrmPruebas()
    {
        Seccion("ORM");
        var r = Correr("""
            use db; use orm.{Modelo, Campo}; use orm;
            class Cliente extends Modelo {
                static tabla = "clientes";
                static campos = { "id": Campo.entero(pk=true), "nombre": Campo.texto(nulo=false), "email": Campo.texto(unico=true) };
                fn cuentas(self) { return self.tiene_muchos(Cuenta, "cliente_id"); }
            }
            class Cuenta extends Modelo {
                static tabla = "cuentas";
                static campos = { "cliente_id": Campo.foranea("clientes"), "saldo": Campo.decimal(defecto=0), "activa": Campo.booleano(defecto=true) };
                fn cliente(self) { return self.pertenece_a(Cliente, "cliente_id"); }
            }
            orm.usar(db.conectar("sqlite://:memory:"));
            print(orm.migrar([Cliente, Cuenta]));
            let ana = Cliente.crear({"nombre": "Ana", "email": "a@x"});
            let luis = Cliente.crear(nombre="Luis", email="l@x");
            print(ana.id, luis.id);
            Cuenta.crear({"cliente_id": ana.id, "saldo": "150.5"});
            Cuenta.crear({"cliente_id": ana, "saldo": 20});
            Cuenta.crear({"cliente_id": luis.id, "saldo": 500});
            let x = Cliente.buscar(1);
            x.nombre = "Ana B";
            x.guardar();
            print(Cliente.buscar(1).nombre, Cliente.buscar(99));
            print(len(x.cuentas()), x.cuentas()[0].saldo);
            print(Cuenta.buscar(3).cliente().nombre);
            let ricas = Cuenta.donde("saldo > ?", [100]).ordenar("saldo", "DESC").limite(5).obtener();
            print(ricas.mapear(fn(c) => c.saldo));
            print(Cuenta.donde({"cliente_id": 1}).contar(), Cuenta.contar());
            print(Cuenta.primero().activa, Cuenta.buscar(1).a_dict());
            print(Cliente.todos().longitud());
            try { luis.borrar(); } catch ErrorIntegridad { print("fk"); }
            try { Cliente.crear({"nombre": "Otro", "email": "a@x"}); } catch ErrorIntegridad { print("email repetido"); }
            try { Cliente.crear({"email": "z@x"}); } catch ErrorIntegridad { print("nombre obligatorio"); }
            print(Cuenta.donde("saldo > ?", [100]).ordenar("saldo desc").sql());
            try { Cuenta.consulta().ordenar("saldo; DROP TABLE x"); } catch ErrorSeguridad { print("orden inseguro"); }
            print(Cuenta.donde("saldo < ?", 100).actualizar({"activa": false}));
            print(Cuenta.donde({"activa": false}).contar());
            let nuevo = Cliente(nombre="Eva");
            print(nuevo.id);
            nuevo.guardar();
            print(nuevo.id, nuevo);
            print(nuevo.borrar(), Cliente.contar());
            let sql = orm.sql_generado();
            print(sql[0].empieza("CREATE TABLE IF NOT EXISTS clientes"));
            print(sql.filtrar(fn(s) => s.contiene("INSERT INTO clientes")).longitud());
            orm.transaccion(fn() { Cliente.crear({"nombre": "Tx", "email": "t@x"}); });
            try { orm.transaccion(fn() { Cliente.crear({"nombre": "Tx2", "email": "t2@x"}); throw Error("no"); }); } catch Error { }
            print(Cliente.donde("nombre LIKE ?", ["Tx%"]).contar());
            """);
        var esperado = string.Join("\n",
            "[\"clientes\", \"cuentas\"]", "1 2", "Ana B null", "2 150.5", "Luis", "[500.0, 150.5]", "2 3",
            "true {\"id\": 1, \"cliente_id\": 1, \"saldo\": 150.5, \"activa\": true}", "2", "fk", "email repetido", "nombre obligatorio",
            "SELECT * FROM cuentas WHERE saldo > ? ORDER BY saldo DESC", "orden inseguro", "1", "1", "null",
            "3 <Cliente id=3, nombre=\"Eva\", email=null>", "true 2", "true", "5", "1");
        Check("ORM: migrar, crear, buscar, guardar, donde, relaciones, sql_generado", r.Exito && r.Salida.TrimEnd('\n') == esperado, "esperado:\n" + esperado + "\n" + Detalle(r));
        Check("ORM: el SQL generado aparece en SqlEjecutado", r.SqlEjecutado.Any(s => s.StartsWith("CREATE TABLE IF NOT EXISTS cuentas (\n    id INTEGER PRIMARY KEY AUTOINCREMENT,\n    cliente_id INTEGER REFERENCES clientes(id)")),
            string.Join("\n", r.SqlEjecutado.Take(3)));

        Salida("repoblar la base desde CSV (seeder)", """
            use fs; use csv; use db; use orm.{Modelo, Campo}; use orm;
            fs.escribir("clientes.csv", "nombre,email,saldo\nAna,a@x,10.5\n\"Pérez, Luis\",l@x,20\n");
            class Cliente extends Modelo { static tabla = "clientes"; static campos = {"nombre": Campo.texto(), "email": Campo.texto(), "saldo": Campo.decimal()}; }
            orm.usar(db.conectar("sqlite://semilla.db"));
            orm.migrar([Cliente]);
            for fila in csv.leer("clientes.csv") { Cliente.crear(fila); }
            print(Cliente.contar(), Cliente.buscar(2).nombre, Cliente.buscar(2).saldo);
            csv.escribir("salida.csv", Cliente.todos().mapear(fn(c) => c.a_dict()));
            print(fs.leer("salida.csv").dividir("\n")[0]);
            """, "2 Pérez, Luis 20.0\nid,nombre,email,saldo");

        Falla("ORM sin conexión", """
            use orm.{Modelo, Campo};
            class A extends Modelo { static campos = {"x": Campo.texto()}; }
            A.todos();
            """, "ErrorDB", 3, "orm.usar");
    }

    private static void RedisPruebas()
    {
        Seccion("Redis");
        Salida("módulo redis con el emulador", """
            use redis;
            let r = redis.conectar();
            r.vaciar();
            r.poner("visitas", 0);
            r.incr("visitas");
            r.incr("visitas", 5);
            print(r.obtener("visitas"), r.get("visitas"));
            r.poner("temp", "x", 10);
            print(r.ttl("temp") > 0, r.existe("temp"), r.existe("nada"));
            r.hset("u:1", {"nombre": "Ana", "edad": 30});
            print(r.hget("u:1", "nombre"), r.hgetall("u:1"));
            r.rpush("cola", "a", "b");
            r.lpush("cola", "z");
            print(r.lrange("cola", 0, -1), r.llen("cola"));
            r.zadd("rank", 10, "ana");
            r.zadd("rank", 30, "luis");
            print(r.zrevrange("rank", 0, 0), r.zrange("rank", 0, -1, con_puntos=true));
            r.sadd("tags", "sql", "nosql", "sql");
            print(r.smembers("tags"), r.sismember("tags", "sql"));
            print(r.comando("PING"), r.borrar("visitas"), r.obtener("visitas"));
            try { r.comando("NOEXISTE"); } catch ErrorDB { print("comando desconocido"); }
            """, "6 6\ntrue true false\nAna {\"nombre\": \"Ana\", \"edad\": \"30\"}\n[\"z\", \"a\", \"b\"] 3\n[\"luis\"] [\"ana\", \"10\", \"luis\", \"30\"]\n[\"nosql\", \"sql\"] true\nPONG 1 null\ncomando desconocido");
    }
}
