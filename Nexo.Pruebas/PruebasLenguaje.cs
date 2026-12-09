// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Services.Nexo;
using NexoApi = SQLQuest.Services.Nexo.Nexo;

namespace NexoPruebas;

public static partial class Pruebas
{
    private static void Lenguaje()
    {
        Seccion("Lenguaje básico");
        Salida("aritmética", """
            print(1 + 2 * 3);
            print(7 / 2);
            print(7 div 2);
            print(-7 div 2);
            print(7 % 3, -7 % 3);
            print(2 ** 10);
            print(10 / 4 * 2);
            print(0.1 + 0.2);
            print(1 == 1.0);
            print(3 > 2 and 2 > 1);
            print(not true || false);
            print(5 if 3 > 2 else 6);
            print(null ?? "def");
            print(-2 ** 2, (2 + 3) * 4);
            """, "7\n3.5\n3\n-4\n1 2\n1024\n5.0\n0.30000000000000004\ntrue\ntrue\nfalse\n5\ndef\n-4 20");

        Salida("textos y f-strings", """"
            let n = "Ana";
            let s = 12.5;
            print(f"Hola {n}, saldo {s:.2f} y {{llaves}}");
            print("abc".mayus() + "-" + "  x ".recortar());
            print("a,b,c".dividir(","));
            print("hola mundo".reemplazar("mundo", "Nexo"));
            print("Total: " + 5);
            print("{} tiene {} años".formato("Ana", 30));
            print(len("ñandú"), "abc"[1], "abcdef"[1:3], "abc"[-1]);
            print(f"{1 + 2} {[1, 2][0]} {"x"}");
            let t = """línea1
            línea2""";
            print(t);
            print(f"{n:>5}|{n:<5}|");
            print('comillas "simples"', "tab\tfin");
            print("x" * 3, "ab" in "cabe", "hola".empieza("ho"));
            """", "Hola Ana, saldo 12.50 y {llaves}\nABC-x\n[\"a\", \"b\", \"c\"]\nhola Nexo\nTotal: 5\nAna tiene 30 años\n5 b bc c\n3 1 x\nlínea1\nlínea2\n  Ana|Ana  |\ncomillas \"simples\" tab\tfin\nxxx true true");

        Salida("listas, diccionarios y bucles", """
            let l = [3, 1, 2];
            l.agregar(5);
            print(l, len(l));
            l.ordenar();
            print(l);
            print(l.mapear(fn(x) => x * 2));
            print(l.filtrar(fn(x) => x % 2 == 1));
            print(l.reducir(fn(a, b) => a + b, 0));
            print(l.unir("-"));
            print(3 in l, 9 in l, 9 not in l);
            print(l[1:3], l[-1]);
            let d = {"a": 1, "b": [1, 2]};
            d["c"] = 3;
            print(d);
            print(d.claves(), d.tiene("a"), d.obtener("z", 0));
            for k, v in d { print(k, v); }
            for i in 0..3 { print(i); }
            for i, x in ["x", "y"] { print(i, x); }
            let total = 0;
            for x in rango(1, 5) { if x == 3 { continue; } total += x; }
            print(total);
            let i = 0;
            while true { i += 1; if i >= 4 { break; } }
            print(i);
            let personas = [{"n": "Eva", "e": 40}, {"n": "Bo", "e": 20}];
            personas.ordenar(fn(p) => p["e"]);
            print(personas[0]["n"], [1, 2] + [3], [0] * 3);
            """, "[3, 1, 2, 5] 4\n[1, 2, 3, 5]\n[2, 4, 6, 10]\n[1, 3, 5]\n11\n1-2-3-5\ntrue false true\n[2, 3] 5\n{\"a\": 1, \"b\": [1, 2], \"c\": 3}\n[\"a\", \"b\", \"c\"] true 0\na 1\nb [1, 2]\nc 3\n0\n1\n2\n0 x\n1 y\n7\n4\nBo [1, 2, 3] [0, 0, 0]");

        Salida("funciones, closures y argumentos con nombre", """
            fn contador() {
                let n = 0;
                return fn() { n += 1; return n; };
            }
            let c = contador();
            c(); c();
            print(c());
            fn aplicar(f, x) { return f(x); }
            print(aplicar(fn(x) => x + 1, 41));
            fn saludar(nombre: str = "mundo", signo = "!") -> str { return f"Hola {nombre}{signo}"; }
            print(saludar());
            print(saludar(signo="?", nombre="Ana"));
            fn suma(...nums) { return nums.reducir(fn(a, b) => a + b, 0); }
            print(suma(1, 2, 3));
            print(fact(5));
            fn fact(n) { return 1 if n <= 1 else n * fact(n - 1); }
            const LIMITE = 1000;
            print(LIMITE);
            let edad: int = 30;
            let precio: float = 3;
            let quizas: str? = null;
            print(edad, precio, quizas);
            """, "3\n42\nHola mundo!\nHola Ana?\n6\n120\n1000\n30 3.0 null");

        Salida("match", """
            fn clasificar(n) {
                return match n {
                    0 => "cero",
                    1 | 2 | 3 => "poco",
                    4..10 => "medio",
                    _ => "mucho",
                };
            }
            print(clasificar(0), clasificar(2), clasificar(5), clasificar(50));
            match "x" {
                "x" => { print("es x"); }
                _ => print("otro"),
            }
            let saldo = 500;
            print(match true { saldo > 1000 => "alto", saldo > 100 => "medio", _ => "bajo" });
            fn primero_par(l) { for x in l { match x % 2 { 0 => { return x; } _ => {} } } return null; }
            print(primero_par([1, 3, 4, 5]));
            """, "cero poco medio mucho\nes x\nmedio\n4");

        Salida("navegación segura y conversiones", """
            let x = null;
            print(x?.nombre, x?.metodo(), x ?? 5);
            print(int("42") + 1, float("2.5"), str(3) + "!", bool(""), bool([1]));
            print(tipo(1), tipo(1.5), tipo("a"), tipo([]), tipo({}), tipo(null), tipo(print));
            print(min([4, 2, 8]), max(1, 9), abs(-3), suma([1, 2, 3]), redondear(2.567, 2));
            let v = null;
            v ??= "por defecto";
            print(v);
            """, "null null 5\n43 2.5 3! false true\nint float str list dict null fn\n2 9 3 6 2.57\npor defecto");

        Salida("comentarios", """
            // comentario de línea
            # otro comentario
            /* comentario
               de bloque */
            print("ok"); // al final
            """, "ok");

        {
            var h = new NexoHost { RaizSandbox = Temp() };
            h.Entrada.Enqueue("Ana");
            Salida("input desde la cola del anfitrión", """
                let n = input("Nombre: ");
                print("Hola " + n);
                print(input() == "");
                """, "Nombre: Ana\nHola Ana\n\ntrue", h);
        }
    }

    private static void Clases()
    {
        Seccion("Clases e interfaces");
        Salida("clases, herencia, super, static, interfaces, visibilidad", """
            interface Describible { fn describir(self) -> str; }
            class Cuenta implements Describible {
                pub saldo: float = 0;
                priv pin: str = "1234";
                static total = 0;
                const BANCO = "Nexo";
                fn __init(self, saldo: float) { self.saldo = saldo; Cuenta.total += 1; }
                fn depositar(self, m: float) -> void {
                    if m <= 0 { throw ErrorValor("monto inválido"); }
                    self.saldo += m;
                }
                fn describir(self) -> str { return f"Cuenta con {self.saldo}"; }
                fn verificar(self, p) { return p == self.pin; }
                static fn crear() { return Cuenta(0); }
                fn __texto(self) { return f"Cuenta({self.saldo})"; }
            }
            class Ahorro extends Cuenta {
                fn depositar(self, m) { super.depositar(m * 2); }
                fn describir(self) -> str { return "Ahorro: " + super.describir(); }
            }
            let c = Cuenta(10);
            c.depositar(5);
            print(c, c.saldo);
            let a = new Ahorro(1);
            a.depositar(10);
            print(a.saldo, a.describir());
            print(Cuenta.total, Cuenta.BANCO);
            let z = Cuenta.crear();
            print(Cuenta.total, z.saldo);
            print(a.verificar("1234"));
            print(tipo(a), es_instancia(a, Cuenta), es_instancia(c, Ahorro), es_instancia(a, Describible));
            try { print(c.pin); } catch ErrorAcceso as e { print("privado"); }
            try { c.saldo = "mucho"; } catch ErrorTipo as e { print("tipo"); }
            try { c.depositar(-1); } catch ErrorValor as e { print(e.mensaje); }
            try { Cuenta.BANCO = "x"; } catch ErrorTipo { print("constante"); }
            let lista = [Cuenta(1), Ahorro(2)];
            for x in lista { print(x.describir()); }
            """, "Cuenta(15.0) 15.0\n21.0 Ahorro: Cuenta con 21.0\n2 Nexo\n3 0.0\ntrue\nAhorro true false true\nprivado\ntipo\nmonto inválido\nconstante\nCuenta con 1.0\nAhorro: Cuenta con 2.0");

        Salida("objeto sin __texto y campos dinámicos", """
            class Punto { x = 0; y = 0; }
            let p = Punto();
            p.x = 3;
            p.etiqueta = "A";
            print(p);
            class Lista { items: list = []; fn poner(self, v) { self.items.agregar(v); } }
            let l1 = Lista(); let l2 = Lista();
            l1.poner(1);
            print(len(l1.items), len(l2.items));
            """, "<Punto x=3, y=0, etiqueta=\"A\">\n1 0");

        Falla("interfaz no implementada", """
            interface Repo { fn buscar(self, id); }
            class RepoMemoria implements Repo { fn guardar(self) {} }
            """, "ErrorTipo", 2, "buscar");

        Falla("método de interfaz con distinta aridad", """
            interface Repo { fn buscar(self, id); }
            class R implements Repo { fn buscar(self) {} }
            """, "ErrorTipo", 2, "parámetros");

        Falla("instanciar interfaz", """
            interface I { fn f(self); }
            let x = I();
            """, "ErrorTipo", 2);

        Falla("tipo de parámetro incorrecto", """
            fn doble(x: int) -> int { return x * 2; }
            print(doble("3"));
            """, "ErrorTipo", 2, "parámetro «x»");

        Falla("tipo de retorno incorrecto", """
            fn nombre() -> str { return 5; }
            nombre();
            """, "ErrorTipo", 1, "devuelto");

        Falla("variable con tipo", "let edad: int = \"treinta\";", "ErrorTipo", 1);
        Falla("asignar sin declarar", "x = 5;", "ErrorNombre", 1, "let x");
        Falla("constante inmutable", "const A = 1;\nA = 2;", "ErrorTipo", 2);
        Falla("argumento con nombre desconocido", "fn f(a) {}\nf(1, b=2);", "ErrorTipo", 2, "«b»");
        Falla("método sin self", "class A { fn m(x) {} }", "ErrorSintaxis", 1, "self");
    }

    private static void Errores()
    {
        Seccion("Excepciones");
        Salida("try/catch/finally y errores propios", """
            class SaldoInsuficiente extends Error {
                fn __init(self, falta) { super.__init(f"faltan {falta}"); self.falta = falta; }
            }
            fn retirar(s, m) { if m > s { throw SaldoInsuficiente(m - s); } return s - m; }
            try { retirar(10, 50); } catch SaldoInsuficiente as e { print(e.mensaje, e.falta, tipo(e)); } finally { print("fin"); }
            try { [1][5]; } catch ErrorIndice | ErrorClave as e { print("indice"); }
            let d = {"a": 1};
            try { d["b"]; } catch e { print(tipo(e)); }
            try { let x = 1 / 0; } catch ErrorValor { print("cero"); }
            fn f() { try { return 1; } finally { print("finally"); } }
            print(f());
            try { throw "texto"; } catch Error as e { print(str(e)); }
            try { try { throw ErrorDB("x"); } catch ErrorValor { print("no"); } } catch ErrorDB as e { print("externo", e.mensaje); }
            try { throw ErrorIntegridad("dup"); } catch ErrorDB as e { print("integridad es ErrorDB:", tipo(e)); }
            try { null.algo; } catch ErrorAtributo as e { print("null"); }
            try { assert(1 == 2, "uno no es dos"); } catch ErrorAsercion as e { print(e.mensaje); }
            let e2 = ErrorHttp("no encontrado", 404);
            print(e2.estado, e2.linea > 0);
            """, "faltan 40 40 SaldoInsuficiente\nfin\nindice\nErrorClave\ncero\nfinally\n1\nError: texto\nexterno x\nintegridad es ErrorDB: ErrorIntegridad\nnull\nuno no es dos\n404 true");

        var r = Falla("error no capturado con traza", """
            fn a() { b(); }
            fn b() {
                throw ErrorValor("malo");
            }
            a();
            """, "ErrorValor", 3, "malo");
        if (r != null)
            Check("traza contiene las funciones", r.Errores[0].Traza?.Contains("b()") == true && r.Errores[0].Traza!.Contains("a()") && r.Errores[0].Descripcion.Contains("línea 3"), r.Errores[0].Descripcion);

        Falla("variable no definida", "print(1);\nprint(noexiste);", "ErrorNombre", 2, "noexiste");
        Falla("índice fuera de rango", "let l = [1, 2];\nprint(l[2]);", "ErrorIndice", 2);
        Falla("suma de tipos incompatibles", "print([1] + 2);", "ErrorTipo", 1);
        Falla("acceso a atributo de null", "let c = null;\nprint(c.nombre);", "ErrorAtributo", 2, "null");
    }

    private static void Desbloqueo()
    {
        Seccion("Desbloqueo progresivo");
        var errs = NexoApi.Analizar("let x = 1;\nclass A {}", new HashSet<string> { "db" });
        Check("Analizar detecta clase bloqueada", errs.Count == 1 && errs[0].Linea == 2 && errs[0].Mensaje == "Aún no has desbloqueado «class». Completa más misiones para usarlo." && errs[0].Tipo == "ErrorBloqueo",
            string.Join("\n", errs.Select(e => e.Descripcion)));
        errs = NexoApi.Analizar("use db;\nlet f = fn(x) => x;\ntry { } catch e { }\nmatch 1 { _ => 1 }", new HashSet<string>());
        Check("Analizar lista varios bloqueos", errs.Select(e => e.Mensaje).SequenceEqual(new[]
        {
            NexoCaracteristicas.MensajeBloqueo("db"), NexoCaracteristicas.MensajeBloqueo("lambda"),
            NexoCaracteristicas.MensajeBloqueo("try"), NexoCaracteristicas.MensajeBloqueo("match"),
        }), string.Join("\n", errs.Select(e => e.Descripcion)));
        Check("Analizar sin bloqueos con todo permitido", NexoApi.Analizar("class A extends B {}", null).Count == 0);
        var h = new NexoHost { RaizSandbox = Temp(), Permitidos = new HashSet<string> { "db" } };
        var r = NexoApi.EjecutarCodigo("print(\"antes\");\nuse fs;", h);
        Check("ejecutar con módulo bloqueado no ejecuta nada", !r.Exito && r.Salida == "" && r.Errores[0].Linea == 2 && r.Errores[0].Mensaje.Contains("«fs»"), Detalle(r));
        r = NexoApi.EjecutarCodigo("use db;\nprint(1);", h);
        Check("ejecutar con módulo desbloqueado funciona", r.Exito && r.Salida == "1\n", Detalle(r));
        // el catálogo crece con el lenguaje (21 con las comprensiones): se comprueba que esté bien formado, no un número fijo
        Check("catálogo de características", NexoCaracteristicas.Todas.Count >= 20
            && NexoCaracteristicas.Todas.Select(c => c.Id).Distinct().Count() == NexoCaracteristicas.Todas.Count
            && NexoCaracteristicas.Todas.All(c => c.Descripcion.Length > 10), $"{NexoCaracteristicas.Todas.Count} características");
        errs = NexoApi.Analizar("class A { static x = 1; }", new HashSet<string> { "class" });
        Check("static bloqueado dentro de clase", errs.Count == 1 && errs[0].Mensaje.Contains("«static»"));
    }

    private static void Sintaxis()
    {
        Seccion("Errores de sintaxis");
        void S(string nombre, string codigo, int linea, string contiene)
        {
            var e = NexoApi.Analizar(codigo, null);
            Check(nombre, e.Count == 1 && e[0].Tipo == "ErrorSintaxis" && e[0].Linea == linea && e[0].Mensaje.Contains(contiene),
                string.Join("\n", e.Select(x => x.Descripcion)));
        }
        S("falta punto y coma", "let x = 1\nprint(x);", 1, "Falta «;»");
        S("falta llave de cierre", "if true {\n  print(1);\n", 3, "Falta «}»");
        S("let sin nombre", "let = 5;", 1, "nombre");
        S("cadena sin cerrar", "print(\"hola);", 1, "Cadena sin cerrar");
        S("break fuera de bucle", "fn f() {\n  break;\n}", 2, "break");
        S("return fuera de función", "return 5;", 1, "return");
        S("carácter inválido", "let a = 5 $ 3;", 1, "Carácter inesperado");
        S("else sin if", "else { }", 1, "else");
        S("asignación inválida", "1 = 2;", 1, "asignar");
        S("f-string mal cerrada", "print(f\"hola {nombre\");", 1, "f-string");
        var e = NexoApi.Analizar("let a = 1;\nlet b = (2 + ;", null);
        Check("columna del error", e.Count == 1 && e[0].Linea == 2 && e[0].Columna == 14, string.Join("\n", e.Select(x => $"{x.Linea}:{x.Columna} {x.Mensaje}")));
    }
}
