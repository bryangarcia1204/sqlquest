// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Services.Nexo;
using NexoApi = SQLQuest.Services.Nexo.Nexo;

namespace NexoPruebas;

public static partial class Pruebas
{
    private static void Escribir(string raiz, string rel, string contenido)
    {
        var p = Path.Combine(raiz, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, contenido);
    }

    private static int _ip = 1;

    private static void ForjaPruebas()
    {
        Seccion("Forja (framework web)");
        if (!Activa("forja")) return;
        var raiz = Temp();
        Escribir(raiz, "config/db.nx", "const CONEXION = \"sqlite://app.db\";\n");
        Escribir(raiz, "app/modelos/Cliente.nx", """
            use orm.{Modelo, Campo};
            use app.modelos.Cuenta;
            class Cliente extends Modelo {
                static tabla = "clientes";
                static campos = {"nombre": Campo.texto(nulo=false), "email": Campo.texto(unico=true)};
                fn cuentas(self) { return self.tiene_muchos(Cuenta, "cliente_id"); }
            }
            """);
        Escribir(raiz, "app/modelos/Cuenta.nx", """
            use orm.{Modelo, Campo};
            use app.modelos.Cliente;
            class Cuenta extends Modelo {
                static tabla = "cuentas";
                static campos = {"cliente_id": Campo.foranea("clientes"), "saldo": Campo.decimal(defecto=0)};
                fn cliente(self) { return self.pertenece_a(Cliente); }
            }
            """);
        Escribir(raiz, "app/controladores/ClienteControlador.nx", """
            use app.modelos.Cliente;
            class ClienteControlador {
                fn indice(self, req) { return respuesta.json(Cliente.todos()); }
                fn mostrar(self, req, id) {
                    let c = Cliente.buscar_o_fallar(id);
                    return respuesta.json({"cliente": c, "cuentas": len(c.cuentas()), "titular": c.cuentas()[0].cliente().nombre});
                }
                fn crear(self, req) {
                    let c = Cliente.crear({"nombre": req.entrada("nombre"), "email": req.entrada("email")});
                    return respuesta.json(c, 201);
                }
                fn roto(self, req) { return Cliente.donde("columna_inexistente = 1").obtener(); }
            }
            """);
        Escribir(raiz, "app/middleware/SoloAdmin.nx", """
            class SoloAdmin {
                fn manejar(self, req, siguiente) {
                    if req.cabecera("X-Rol") != "admin" { return respuesta.error("Prohibido", 403); }
                    let r = siguiente(req);
                    r.cabeceras["X-Admin"] = "si";
                    return r;
                }
            }
            """);
        Escribir(raiz, "app/comandos/Informe.nx", """
            use app.modelos.Cliente;
            class InformeClientes extends Comando {
                static firma = "clientes:informe";
                fn manejar(self, args) {
                    self.info(f"Clientes: {Cliente.contar()} (args: {args})");
                    self.tabla(["id", "nombre"], Cliente.todos());
                }
            }
            """);
        Escribir(raiz, "rutas/web.nx", """
            Ruta.get("/clientes", "ClienteControlador@indice").middleware("cache", 30);
            Ruta.get("/clientes/{id}", "ClienteControlador@mostrar");
            Ruta.post("/clientes", "ClienteControlador@crear").middleware("SoloAdmin");
            Ruta.get("/roto", "ClienteControlador@roto");
            Ruta.get("/hola", fn(req) => respuesta.texto("hola " + req.entrada("n", "anónimo")));
            Ruta.middleware("limite", 5, 60);
            """);
        Escribir(raiz, "migraciones/2024_01_01_crear_clientes.nx", """
            class CrearClientes {
                fn subir(self, esquema) {
                    esquema.crear("clientes", fn(t) {
                        t.id();
                        t.texto("nombre");
                        t.texto("email").unico().nulo();
                        t.marcas_tiempo();
                    });
                }
            }
            """);
        Escribir(raiz, "migraciones/2024_01_02_crear_cuentas.nx", """
            class CrearCuentas {
                fn subir(self, esquema) {
                    esquema.crear("cuentas", fn(t) {
                        t.id();
                        t.foranea("cliente_id", "clientes");
                        t.decimal("saldo").defecto(0);
                    });
                }
            }
            """);
        Escribir(raiz, "datos/clientes.csv", "nombre,email,saldo\nAna,a@x,100\nLuis,l@x,50\n");
        Escribir(raiz, "semillas/clientes.nx", """
            use csv;
            use app.modelos.{Cliente, Cuenta};
            fn ejecutar() {
                for f in csv.leer("datos/clientes.csv") {
                    let c = Cliente.crear({"nombre": f["nombre"], "email": f["email"]});
                    Cuenta.crear({"cliente_id": c.id, "saldo": f["saldo"]});
                }
            }
            """);

        using var app = ForjaApp.Cargar(raiz, new NexoHost { RaizSandbox = raiz });
        Check("forja: la app carga", app.Valida, string.Join("\n", app.ErroresCarga.Select(e => e.Descripcion)));
        if (!app.Valida) return;
        Check("forja: rutas registradas", app.Rutas.Count == 5 && app.Rutas[1].Patron == "/clientes/{id}" && app.Rutas[2].Metodo == "POST",
            string.Join("\n", app.Rutas));
        var m = app.Migrar();
        Check("forja: migrar", m.Exito && m.Salida.Contains("Migrado: 2024_01_01_crear_clientes") && m.Salida.Contains("Migrado: 2024_01_02_crear_cuentas")
            && m.SqlEjecutado.Any(s => s.StartsWith("CREATE TABLE clientes")), Detalle(m) + string.Join("\n", m.SqlEjecutado));
        var m2 = app.Migrar();
        Check("forja: migrar es idempotente", m2.Exito && m2.Salida.Contains("Nada que migrar"), Detalle(m2));
        var s = app.Sembrar();
        Check("forja: sembrar desde CSV", s.Exito && s.Salida.Contains("Sembrado: clientes") && s.SqlEjecutado.Count(x => x.StartsWith("INSERT INTO cuentas")) == 2, Detalle(s));

        RespuestaHttp Req(string metodo, string ruta, Dictionary<string, object?>? cuerpo = null, string? ip = null, Dictionary<string, string>? cab = null)
        {
            var q = SolicitudHttp.Crear(metodo, ruta, cuerpo, ip ?? $"10.0.0.{_ip++}");
            if (cab != null) foreach (var kv in cab) q.Cabeceras[kv.Key] = kv.Value;
            return app.Despachar(q);
        }

        var r1 = Req("GET", "/clientes");
        Check("forja: GET /clientes (cache MISS)", r1.Estado == 200 && r1.Cuerpo.Contains("\"nombre\":\"Ana\"") && r1.Cabeceras.GetValueOrDefault("X-Cache") == "MISS" && r1.SqlEjecutado.Count == 1
            && r1.TipoContenido == "application/json", r1 + "\n" + string.Join("\n", r1.Errores));
        var r2 = Req("GET", "/clientes");
        Check("forja: GET /clientes (cache HIT, sin SQL)", r2.Estado == 200 && r2.Cuerpo == r1.Cuerpo && r2.Cabeceras.GetValueOrDefault("X-Cache") == "HIT" && r2.SqlEjecutado.Count == 0, r2.ToString());
        var r3 = Req("GET", "/clientes/1");
        Check("forja: GET /clientes/{id}", r3.Estado == 200 && r3.Cuerpo.Contains("\"cuentas\":1") && r3.Cuerpo.Contains("\"titular\":\"Ana\""), r3 + "\n" + string.Join("\n", r3.Errores));
        var r4 = Req("GET", "/clientes/99");
        Check("forja: 404 con buscar_o_fallar", r4.Estado == 404 && r4.Cuerpo.Contains("no encontrado"), r4.ToString());
        var r5 = Req("POST", "/clientes", new() { ["nombre"] = "Eva", ["email"] = "e@x" });
        Check("forja: middleware propio bloquea (403)", r5.Estado == 403, r5.ToString());
        var r6 = Req("POST", "/clientes", new() { ["nombre"] = "Eva", ["email"] = "e@x" }, cab: new() { ["X-Rol"] = "admin" });
        Check("forja: POST con admin crea (201)", r6.Estado == 201 && r6.Cuerpo.Contains("\"id\":3") && r6.Cabeceras.GetValueOrDefault("X-Admin") == "si"
            && r6.SqlEjecutado.Any(x => x.StartsWith("INSERT INTO clientes")), r6 + "\n" + string.Join("\n", r6.Errores));
        var r7 = Req("GET", "/hola?n=Eva");
        Check("forja: ruta con función y query", r7.Estado == 200 && r7.Cuerpo == "hola Eva", r7.ToString());
        var r8 = Req("GET", "/nada");
        Check("forja: ruta inexistente 404", r8.Estado == 404, r8.ToString());
        var r9 = Req("DELETE", "/clientes");
        Check("forja: método no permitido 405", r9.Estado == 405, r9.ToString());
        var r10 = Req("GET", "/roto");
        Check("forja: error interno 500 con detalle", r10.Estado == 500 && r10.Cuerpo.Contains("ErrorDB") && r10.Errores.Count == 1 && r10.Errores[0].Archivo == "app/controladores/ClienteControlador.nx",
            r10 + "\n" + string.Join("\n", r10.Errores));
        var estados = Enumerable.Range(0, 7).Select(_ => Req("GET", "/hola", ip: "192.168.1.50").Estado).ToList();
        Check("forja: middleware limite devuelve 429", estados.Take(5).All(e => e == 200) && estados.Skip(5).All(e => e == 429), string.Join(",", estados));
        Check("forja: limite es por IP", Req("GET", "/hola", ip: "192.168.1.51").Estado == 200);
        var c = app.EjecutarComando("clientes:informe", new[] { "--todos" });
        Check("forja: comando de consola", c.Exito && c.Salida.Contains("Clientes: 3 (args: [\"--todos\"])") && c.Salida.Contains("| id | nombre |") && c.Salida.Contains("| 3  | Eva    |"), Detalle(c));
        Check("forja: comandos listados", app.Comandos.SequenceEqual(new[] { "clientes:informe" }));
        var c2 = app.EjecutarComando("no:existe");
        Check("forja: comando inexistente", !c2.Exito && c2.Errores[0].Tipo == "ErrorNombre");

        // app con error de sintaxis
        var raiz2 = Temp();
        Escribir(raiz2, "config/db.nx", "const CONEXION = \"sqlite://app.db\";\n");
        Escribir(raiz2, "rutas/web.nx", "Ruta.get(\"/\", fn(req) => \"hola\")\n");
        using var mala = ForjaApp.Cargar(raiz2, new NexoHost { RaizSandbox = raiz2 });
        Check("forja: error de carga informado", !mala.Valida && mala.ErroresCarga[0].Tipo == "ErrorSintaxis" && mala.ErroresCarga[0].Archivo == "rutas/web.nx"
            && mala.Despachar(SolicitudHttp.Crear("GET", "/")).Estado == 500, string.Join("\n", mala.ErroresCarga.Select(e => e.Descripcion)));
        using var bloqueada = ForjaApp.Cargar(raiz2, new NexoHost { RaizSandbox = raiz2, Permitidos = new() { "db", "orm" } });
        Check("forja: bloqueada sin desbloquear", !bloqueada.Valida && bloqueada.ErroresCarga[0].Mensaje.Contains("«forja»"));
    }

    private static void Proyecto()
    {
        Seccion("Proyectos con varios archivos");
        var raiz = Temp();
        Escribir(raiz, "main.nx", """
            use app.util.{doble, PREFIJO};
            use app.modelos.Cuenta;
            use app.util as u;
            print(PREFIJO + str(doble(21)));
            let c = Cuenta(5);
            print(c.saldo, u.doble(2));
            """);
        Escribir(raiz, "app/util.nx", "const PREFIJO = \"=> \";\nfn doble(x) { return x * 2; }\n");
        Escribir(raiz, "app/modelos/Cuenta.nx", "class Cuenta { saldo: float = 0; fn __init(self, s) { self.saldo = s; } }\n");
        var r = NexoApi.EjecutarProyecto(raiz, "main.nx", new NexoHost());
        Check("proyecto: use de archivos del proyecto", r.Exito && r.Salida == "=> 42\n5.0 4\n", Detalle(r));
        Escribir(raiz, "otro.nx", "use app.noexiste;\n");
        r = NexoApi.EjecutarProyecto(raiz, "otro.nx", new NexoHost());
        Check("proyecto: módulo inexistente", !r.Exito && r.Errores[0].Tipo == "ErrorNombre" && r.Errores[0].Mensaje.Contains("app/noexiste.nx"), Detalle(r));
        Escribir(raiz, "app/malo.nx", "let x = ;\n");
        Escribir(raiz, "tercero.nx", "print(1);\nuse app.malo;\n");
        r = NexoApi.EjecutarProyecto(raiz, "tercero.nx", new NexoHost());
        Check("proyecto: error de sintaxis en módulo importado", !r.Exito && r.Errores[0].Archivo == "app/malo.nx" && r.Errores[0].Linea == 1, Detalle(r));
    }

    private static void Limites()
    {
        Seccion("Límites y seguridad");
        var r = Falla("bucle infinito → ErrorLimite", "let i = 0;\nwhile true { i += 1; }", "ErrorLimite", 2, "bucle infinito",
            new NexoHost { RaizSandbox = Temp(), LimitePasos = 100_000 });
        Falla("recursión infinita → ErrorRecursion", "fn f(n) { return f(n + 1); }\nf(0);", "ErrorRecursion", 1);
        Salida("recursión profunda permitida", "fn s(n) { return 0 if n == 0 else n + s(n - 1); }\nprint(s(300));", "45150");
        var h = new NexoHost { RaizSandbox = Temp(), LimiteSalida = 50 };
        var rs = Correr("for i in 0..1000 { print(\"línea larga de salida\"); }", h);
        Check("límite de salida", rs.Exito && rs.Salida.Length < 200 && rs.Salida.Contains("salida truncada"), rs.Salida);
        Falla("texto gigante", "let s = \"x\" * 100000000;", "ErrorValor", 1);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var rp = Correr("let t = 0;\nfor i in 0..200000 { t += i * 2; }\nprint(t);");
        Check($"rendimiento: 200k iteraciones ({sw.ElapsedMilliseconds} ms)", rp.Exito && rp.Salida == "39999800000\n" && sw.ElapsedMilliseconds < 5000, Detalle(rp));
        var cts = new CancellationTokenSource();
        cts.CancelAfter(200);
        var rc = Correr("while true { }", new NexoHost { RaizSandbox = Temp(), LimitePasos = int.MaxValue, Cancelacion = cts.Token });
        Check("cancelación desde el anfitrión", !rc.Exito && rc.Errores[0].Mensaje.Contains("cancelada"), Detalle(rc));
    }

    private static void Motores()
    {
        Seccion("PostgreSQL / MySQL (opcional)");
        var pg = Environment.GetEnvironmentVariable("NEXO_PG");
        var my = Environment.GetEnvironmentVariable("NEXO_MYSQL");
        foreach (var (nombre, url) in new[] { ("postgres", pg), ("mysql", my) })
        {
            if (string.IsNullOrEmpty(url)) { Console.WriteLine($"  (omitido {nombre}: define NEXO_{(nombre == "postgres" ? "PG" : "MYSQL")}=url)"); continue; }
            var r = Correr($$"""
                use db; use orm.{Modelo, Campo}; use orm;
                let c = db.conectar("{{url}}");
                c.ejecutar("DROP TABLE IF EXISTS nx_cuentas");
                c.ejecutar("DROP TABLE IF EXISTS nx_clientes");
                class Cliente extends Modelo { static tabla = "nx_clientes"; static campos = {"nombre": Campo.texto(nulo=false), "email": Campo.texto(unico=true), "activo": Campo.booleano(defecto=true)}; }
                class Cuenta extends Modelo { static tabla = "nx_cuentas"; static campos = {"cliente_id": Campo.foranea("nx_clientes"), "saldo": Campo.decimal(defecto=0)}; }
                orm.usar(c);
                orm.migrar([Cliente, Cuenta]);
                let a = Cliente.crear({"nombre": "Ana", "email": "a@x"});
                Cuenta.crear({"cliente_id": a.id, "saldo": 10.25});
                print(a.id, Cliente.buscar(a.id).activo, Cuenta.donde("saldo > ?", [5]).primero().saldo);
                print(c.valor("SELECT COUNT(*) FROM nx_clientes WHERE nombre = :n", {"n": "Ana"}));
                try { Cliente.crear({"nombre": "B", "email": "a@x"}); } catch ErrorIntegridad { print("integridad"); }
                try { c.transaccion(fn() { c.ejecutar("DELETE FROM nx_cuentas"); throw Error("x"); }); } catch Error { }
                print(Cuenta.contar(), c.tablas().contiene("nx_clientes"));
                c.ejecutar("DROP TABLE nx_cuentas");
                c.ejecutar("DROP TABLE nx_clientes");
                """, new NexoHost { RaizSandbox = Temp(), UsuariosBdPermitidos = null });   // NEXO_PG/NEXO_MYSQL usan el administrador
            Check($"{nombre}: db + ORM", r.Exito && r.Salida == "1 true 10.25\n1\nintegridad\n1 true\n", Detalle(r) + string.Join("\n", r.SqlEjecutado));
        }
    }
}
