// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Reflection;
using Avalonia.Media;
using SQLQuest.Controls.Editor;
using SQLQuest.Services.Lenguajes;
using SQLQuest.Services.Nexo;

namespace NexoPruebas;

/// <summary>Pruebas del asistente del editor de Nexo (colores por tipo, tarjetas de ayuda, linter y autocompletado).</summary>
public static partial class Pruebas
{
    private static readonly Color ColorDict = Color.Parse("#F7C873");
    private static readonly Color ColorInt = Color.Parse("#B5CEA8");

    private static AsistenteNexo Asistente() => new(() => null);

    /// <summary>Token coloreado que cubre la <paramref name="n"/>-ésima aparición de <paramref name="buscar"/> (+ desplazamiento).</summary>
    private static TokenColor? TokenEn(string codigo, string buscar, int n = 0, int desplazamiento = 0)
    {
        var pos = -1;
        for (var k = 0; k <= n; k++) { pos = codigo.IndexOf(buscar, pos + 1, StringComparison.Ordinal); if (pos < 0) return null; }
        var off = pos + desplazamiento;
        return Asistente().Colorear(codigo).Where(t => off >= t.Inicio && off < t.Inicio + t.Longitud).OrderByDescending(t => t.Inicio).FirstOrDefault();
    }

    /// <summary>Primera línea de la tarjeta de ayuda (la firma: «let x: tipo», «dic.obtener(…)»…).</summary>
    private static string Firma(TokenColor? t) => t?.Descripcion?.Split('\u001F')[0] ?? "(sin ayuda)";

    /// <summary>Tipo inferido de una variable según la tarjeta de su declaración «let nombre».</summary>
    private static string TipoDeVariable(string codigo, string nombre) => Firma(TokenEn(codigo, "let " + nombre + " ", 0, 4));

    private static void AsistentePruebas()
    {
        Seccion("Asistente de Nexo: f-strings (colores, ayudas y autocompletado dentro de {…})");
        const string banco = "use db;\nlet c = db.conectar(\"sqlite://banco.db\");\n" +
                             "let nombre = c.uno(\"SELECT nombre FROM clientes ORDER BY saldo DESC\");\n";
        foreach (var prefijo in new[] { "F", "f" })
        {
            var cod = banco + $"print({prefijo}\"Mayor saldo: {{nombre.obtener('nombre')}}\");\n";
            var metodo = TokenEn(cod, "obtener(");
            Check($"{prefijo}\"…{{nombre.obtener(…)}}\": el método tiene la ayuda de dict.obtener",
                metodo?.Descripcion?.Contains("dic.obtener(") == true, Firma(metodo));
            var variable = TokenEn(cod, "{nombre", 0, 1);
            Check($"{prefijo}\"…{{nombre…}}\": la variable se pinta como dict y su ayuda dice su tipo",
                variable is not null && variable.Color == ColorDict && Firma(variable) == "let nombre: dict", Firma(variable));
            Check($"{prefijo}\"…\": sin avisos falsos dentro de la f-string",
                !Asistente().Diagnosticar(cod).Any(d => d.Mensaje.Contains("obtener") || d.Mensaje.Contains("«nombre»")),
                string.Join("\n", Asistente().Diagnosticar(cod).Select(d => d.Mensaje)));
        }
        {
            const string cod = "let valor = 3;\nprint(f\"Clientes: {valor}\");\n";
            var v = TokenEn(cod, "{valor", 0, 1);
            Check("f\"Clientes: {valor}\": valor se pinta como int con su ayuda", v is not null && v.Color == ColorInt && Firma(v) == "let valor: int", Firma(v));
        }
        Salida("el intérprete acepta F\"…\" igual que f\"…\"", "let x = 2;\nprint(F\"x={x}\");\nprint(F'y={x + 1}');", "x=2\ny=3");
        {
            var diag = Asistente().Diagnosticar("print(f\"{noexiste}\");\n");
            Check("variable sin declarar dentro de una f-string: sigue avisando", diag.Any(d => d.Mensaje.Contains("«noexiste»")));
            var d2 = Asistente().Diagnosticar("let saldo = 2.5;\nprint(f\"{saldo:.2f} {{literal}} {saldo:>8}\");\n");
            Check("el formato {x:.2f} y las llaves {{…}} no son variables", d2.Count == 0, string.Join("\n", d2.Select(d => d.Mensaje)));
            var d3 = Asistente().Diagnosticar("let l = [1, 2];\nprint(f\"{l.filtrar(fn(x) => x > 1).unir(\", \")} {len(l)}\");\n");
            Check("cadena con fn anónima dentro de una f-string: sin avisos", d3.Count == 0, string.Join("\n", d3.Select(d => d.Mensaje)));
        }
        {
            const string cod = "let filas = [{\"saldo\": 1}];\nprint(f\"Total: {filas.filtrar(fn(f) => f['saldo'] > 0).longitud()}\");\n";
            var m = TokenEn(cod, "longitud");
            Check("cadena de llamadas dentro de una f-string: ayuda del último método", m?.Descripcion?.Contains("lista.longitud") == true, Firma(m));
            var p = TokenEn(cod, "f['saldo']");
            Check("parámetro de fn anónima dentro de una f-string: es un dict", Firma(p) == "(parámetro) f: dict", Firma(p));
        }
        {
            var a = Asistente();
            var t1 = "let nombre = {\"a\": 1};\nprint(f\"{nombre.cla";
            Check("autocompleta métodos dentro de {…} de una f-string", a.Sugerir(t1, t1.Length) == "ves", a.Sugerir(t1, t1.Length) ?? "null");
            var t2 = "let saldo_total = 5;\nprint(F\"{saldo_t";
            Check("autocompleta variables dentro de {…} de una F-string", a.Sugerir(t2, t2.Length) == "otal", a.Sugerir(t2, t2.Length) ?? "null");
            var t3 = "let saldo_total = 5;\nprint(\"saldo_t";
            Check("en un texto normal no autocompleta", a.Sugerir(t3, t3.Length) is null);
        }

        Seccion("Asistente de Nexo: tipos de cadenas con fn anónimas y comprensiones");
        {
            const string cod = "use json;\nlet clientes = json.decodificar(\"[]\");\n" +
                               "let activos = clientes.filtrar(fn(c) => c['baja'] == false).ordenar(fn(c) => c['saldo'], true);\n" +
                               "let correos = [c['email'] for c in activos];\nlet linea = correos.unir(\";\");\n";
            Check("objeto desconocido .filtrar(fn => a == b).ordenar(…) → list (antes: bool por el == de la fn)", TipoDeVariable(cod, "activos") == "let activos: list", TipoDeVariable(cod, "activos"));
            Check("[c['email'] for c in activos] → list", TipoDeVariable(cod, "correos") == "let correos: list", TipoDeVariable(cod, "correos"));
            Check(".unir(\";\") → str", TipoDeVariable(cod, "linea") == "let linea: str", TipoDeVariable(cod, "linea"));
        }
        {
            const string cod = banco +
                "let filas = c.consultar(\"SELECT * FROM clientes\");\n" +
                "let activos = filas.filtrar(fn(c) => c['baja'] == false).ordenar(fn(c) => c['saldo'], true);\n" +
                "let top = activos[0:3];\nlet mejor = activos[0];\nlet primero = activos.primero();\n" +
                "let correos = activos.mapear(fn(f) => f['email']).unir(\";\");\n" +
                "let n = len(activos);\nlet k = activos.longitud();\nlet hay = activos.alguno(fn(f) => f['saldo'] > 0);\n" +
                "let pares = [x for x in rango(10) if x % 2 == 0];\n" +
                "let todos = [x for x in [1, 2]] + [y * 2 for y in [3]];\n" +
                "let textos = [\"a\"] + [s.mayus() for s in [\"b\", \"c\"]];\n" +
                "let dobles = [1, 5, 9].filtrar(fn(x) => x > 3).mapear(fn(x) => x * 2.5);\n" +
                "let total = [1, 2, 3].reducir(fn(acc, x) => acc + x, 0);\n" +
                "let palabras = \"a b\".dividir(\" \").mapear(fn(p) => p.longitud());\n" +
                "let mitad = len(activos) / 2;\nlet es_vip = mejor['saldo'] > 1000 and n > 0;\n" +
                "let l: list = [1, 2];\n" +
                "for f in activos { print(f.obtener(\"nombre\")); }\n";
            void Tipo(string variable, string esperado, string que) =>
                Check(que, TipoDeVariable(cod, variable) == $"let {variable}: {esperado}", TipoDeVariable(cod, variable));
            Tipo("filas", "list[dict]", "c.consultar(…) → list[dict]");
            Tipo("activos", "list[dict]", "filas.filtrar(fn => a == b).ordenar(fn, true) → list[dict]");
            Tipo("top", "list[dict]", "rebanada [0:3] de una lista → la misma lista");
            Tipo("mejor", "dict", "índice [0] de list[dict] → dict");
            Tipo("primero", "dict", ".primero() de list[dict] → dict");
            Tipo("correos", "str", ".mapear(fn).unir(\";\") → str");
            Tipo("n", "int", "len(lista) → int");
            Tipo("k", "int", ".longitud() → int");
            Tipo("hay", "bool", ".alguno(fn) → bool");
            Tipo("pares", "list[int]", "[x for x in rango(10) if x % 2 == 0] → list[int] (antes: bool)");
            Tipo("todos", "list[int]", "comprensión + comprensión → list[int]");
            Tipo("textos", "list[str]", "[\"a\"] + [s.mayus() for …] → list[str] (antes: str)");
            Tipo("dobles", "list[float]", ".filtrar(fn).mapear(fn(x) => x * 2.5) → list[float]");
            Tipo("total", "int", ".reducir(fn(acc, x) => acc + x, 0) → int");
            Tipo("palabras", "list[int]", "\"a b\".dividir(\" \").mapear(fn(p) => p.longitud()) → list[int]");
            Tipo("mitad", "float", "len(x) / 2 → float");
            Tipo("es_vip", "bool", "comparaciones con and → bool");
            var lambda = TokenEn(cod, "fn(c) => c['baja']", 0, 3);
            Check("parámetro de fn anónima: tipo del elemento (dict), no la conexión «c» global", Firma(lambda) == "(parámetro) c: dict", Firma(lambda));
            var usoLambda = TokenEn(cod, "c['baja']");
            Check("uso del parámetro dentro de la fn anónima: dict", usoLambda is not null && usoLambda.Color == ColorDict, Firma(usoLambda));
            var global = TokenEn(cod, "c.consultar");
            Check("fuera de la fn anónima «c» sigue siendo la conexión", Firma(global) == "let c: Conexion", Firma(global));
            var bucle = TokenEn(cod, "obtener(\"nombre\")");
            Check("variable de un for sobre list[dict]: f.obtener tiene la ayuda de dict", bucle?.Descripcion?.Contains("dic.obtener(") == true, Firma(bucle));
            var diags = Asistente().Diagnosticar(cod);
            Check("sin errores falsos de tipo («let l: list = [1, 2]» es compatible con list[int])",
                !diags.Any(d => d.Gravedad == Gravedad.Error), string.Join("\n", diags.Select(d => d.Mensaje)));
        }
        {
            var d = Asistente().Diagnosticar("let x: int = \"hola\";\nprint(x);\n");
            Check("el linter sigue avisando de un tipo anotado incompatible", d.Any(z => z.Mensaje.Contains("se declara como int")));
        }
        TiposYClasesPruebas();
        AutocompletadoPruebas();
        ParametrosDeNexoPruebas();
        CatalogoCompletoPruebas();
    }

    /// <summary>Errores y avisos del linter (sin sugerencias).</summary>
    private static List<Diagnostico> Problemas(string codigo) =>
        Asistente().Diagnosticar(codigo).Where(d => d.Gravedad is Gravedad.Error or Gravedad.Aviso).ToList();

    /// <summary>
    /// El linter y el intérprete deben estar de acuerdo: avisa (con ese texto) exactamente cuando ejecutar daría error,
    /// y calla cuando el programa funciona.
    /// </summary>
    private static void TiposYClasesPruebas()
    {
        Seccion("Asistente de Nexo: tipos en clases, ámbitos, llamadas y return (de acuerdo con el intérprete)");
        void Falla(string que, string codigo, string mensaje)
        {
            var p = Problemas(codigo);
            var r = Correr(codigo);
            Check(que, !r.Exito && p.Any(d => d.Mensaje.Contains(mensaje)),
                $"ejecución: {(r.Exito ? "sin error" : r.Errores[0].Mensaje)} · linter: {string.Join(" | ", p.Select(d => d.Mensaje))}");
        }
        void Vale(string que, string codigo)
        {
            var p = Problemas(codigo);
            var r = Correr(codigo);
            Check(que, r.Exito && p.Count == 0,
                $"ejecución: {(r.Exito ? "bien" : r.Errores[0].Mensaje)} · linter: {string.Join(" | ", p.Select(d => d.Mensaje))}");
        }

        // tipos internos como anotación (antes: «Tipo desconocido «Conexion»» al ejecutar)
        Vale("let c: Conexion = db.conectar(…) y fn f(c: Conexion) funcionan",
            "use db;\nfn contar(c: Conexion) -> int { return c.valor(\"SELECT 1\"); }\nlet c: Conexion = db.conectar(\"sqlite://:memory:\");\n" +
            "let s: Sentencia = c.preparar(\"SELECT 1\");\nprint(contar(c), s);\n");
        Vale("campo de clase con tipo Conexion",
            "use db;\nclass Repo {\n  con: Conexion;\n  fn __init(self, con: Conexion) { self.con = con; }\n  fn n(self) { return self.con.valor(\"SELECT 1\"); }\n}\nprint(Repo(db.conectar(\"sqlite://:memory:\")).n());\n");
        Falla("let c: Conexion = 5", "use db;\nlet c: Conexion = 5;\nprint(c);\n", "se declara como Conexion pero le das un int");
        Falla("una Sentencia no es una Conexion", "use db;\nlet c = db.conectar(\"sqlite://:memory:\");\nlet s: Conexion = c.preparar(\"SELECT 1\");\nprint(s);\n",
            "le das un Sentencia");
        Falla("pasar un texto a un parámetro Conexion", "use db;\nfn contar(c: Conexion) { return 1; }\nprint(contar(\"sqlite://x\"));\n",
            "es Conexion, pero le pasas un str");
        Falla("tipo que no existe", "let x: Cosa = 5;\nprint(x);\n", "Tipo desconocido «Cosa»");

        // campos de clase con tipo
        Falla("campo int con valor inicial str", "class Cuenta {\n  saldo: int = \"hola\";\n}\nprint(Cuenta().saldo);\n", "su valor inicial es un str");
        Falla("self.campo = otro tipo", "class Cuenta {\n  saldo: float = 0;\n  fn romper(self) { self.saldo = \"mucho\"; }\n}\nCuenta().romper();\n",
            "El campo «saldo» de Cuenta es float: no se le puede asignar un str");
        Falla("obj.campo = otro tipo", "class Cuenta {\n  saldo: float = 0;\n}\nlet c = Cuenta();\nc.saldo = \"mucho\";\n", "no se le puede asignar un str");
        Falla("campo de tipo clase recibe int", "class Cliente {}\nclass Cuenta {\n  titular: Cliente? = null;\n}\nlet c = Cuenta();\nc.titular = 5;\n",
            "es Cliente?: no se le puede asignar un int");
        Falla("campo priv desde fuera", "class Cuenta {\n  priv pin: str = \"0000\";\n}\nprint(Cuenta().pin);\n", "es privado (priv)");
        Falla("constante de clase", "class C {\n  const MAX = 3;\n}\nC.MAX = 4;\n", "«C.MAX» es una constante");
        Falla("método mal escrito", "class Cuenta {\n  fn depositar(self, m) {}\n}\nlet c = Cuenta();\nc.depositr(5);\n", "¿Quisiste decir «depositar»?");
        Falla("constructor con argumento de otro tipo", "class Cuenta {\n  saldo: float = 0;\n  fn __init(self, saldo: float) { self.saldo = saldo; }\n}\nprint(Cuenta(\"mucho\"));\n",
            "El parámetro «saldo» de Cuenta() es float, pero le pasas un str");
        Falla("clase sin __init con argumentos", "class C {}\nprint(C(1));\n", "no define __init");
        Falla("objeto de otra clase", "class A {}\nclass B {}\nlet x: A = B();\nprint(x);\n", "se declara como A pero le das un B");

        // ámbitos: lo de dentro de una clase o un bloque no es global
        Falla("un static de clase no es una variable global", "class Cuenta {\n  static total = 0;\n}\nprint(total);\n", "«total» no está declarada");
        Falla("un método no es una función global", "class Cuenta {\n  fn depositar(self, m) { return m; }\n}\nprint(depositar(5));\n", "«depositar» no está declarada");
        Falla("un let dentro de un if no existe fuera", "if true { let x = 1; }\nprint(x);\n", "«x» no está declarada");
        Vale("const de clase y variable global con el mismo nombre", "class Cuenta {\n  const LIMITE = 5;\n}\nlet LIMITE = 3;\nLIMITE = 4;\nprint(LIMITE);\n");
        Vale("parámetros con el mismo nombre y distinto tipo en dos funciones",
            "fn a(v: int) -> int { return v + 1; }\nfn b(v: str) -> str { return v.mayus(); }\nprint(a(1), b(\"x\"));\n");

        // variables, llamadas y return
        Falla("reasignar una variable con tipo", "let edad: int = 30;\nedad = \"treinta\";\nprint(edad);\n", "«edad» es int: no se le puede asignar un str");
        Falla("n /= 2 con n: int (la división da float)", "let n: int = 4;\nn /= 2;\nprint(n);\n", "no se le puede asignar un float");
        Falla("null en un tipo sin «?»", "let x: int = null;\nprint(x);\n", "no admite null");
        Falla("argumento de otro tipo", "fn doble(x: int) -> int { return x * 2; }\nprint(doble(\"a\"));\n", "es int, pero le pasas un str");
        Falla("falta un argumento", "fn f(a: int, b: int) { return a + b; }\nprint(f(1));\n", "Falta el argumento «b»");
        Falla("argumentos de más", "fn f(a) { return a; }\nprint(f(1, 2));\n", "recibe 1 argumento, pero le pasas 2");
        Falla("argumento con nombre que no existe", "fn f(a = 1) { return a; }\nprint(f(b=2));\n", "no tiene ningún parámetro llamado «b»");
        Falla("return de otro tipo", "fn nombre() -> int { return \"Ana\"; }\nprint(nombre());\n", "debe devolver int, pero aquí devuelve un str");
        Falla("return sin valor en «-> int»", "fn f() -> int { return; }\nprint(f());\n", "return sin valor");
        Falla("«-> void» que devuelve algo", "fn f() -> void { return 5; }\nf();\n", "no puede devolver un valor");

        // código correcto que no debe dar avisos
        Vale("herencia: variable del padre con un hijo que tiene más métodos",
            "class A {\n  fn f(self) { return 1; }\n}\nclass B extends A {\n  fn g(self) { return 2; }\n}\nlet x: A = B();\nprint(x.f(), x.g());\n");
        Vale("interfaz como tipo", "interface Repo {\n  fn buscar(self, id);\n}\nclass Mem implements Repo {\n  datos: dict = {};\n  fn buscar(self, id) { return self.datos.obtener(id); }\n}\n" +
            "let r: Repo = Mem();\nprint(r.buscar(1));\n");
        Vale("error propio con super.__init", "class SaldoInsuficiente extends Error {\n  fn __init(self, falta) {\n    super.__init(f\"faltan {falta}\");\n    self.falta = falta;\n  }\n}\n" +
            "try { throw SaldoInsuficiente(30); } catch SaldoInsuficiente as e { print(e.mensaje, e.falta); }\n");
        Vale("argumentos con nombre, por defecto y variádicos",
            "fn saludar(nombre: str = \"mundo\", signo = \"!\") -> str {\n  return f\"Hola {nombre}{signo}\";\n}\nfn sumar(...numeros) { return suma(numeros); }\n" +
            "print(saludar(), saludar(\"Ana\"), saludar(signo=\"?\", nombre=\"Eva\"), sumar(1, 2, 3));\n");
        Vale("asignaciones compuestas y tipos con «?»",
            "let n: int = 0;\nn += 1;\nlet f: float = 0;\nf += 1;\nlet s: str? = null;\ns = \"x\";\nfn g() -> int? { return null; }\nfn h() -> void { return; }\nprint(n, f, s, g(), h());\n");
        Vale("métodos, self, super, static y const de clase",
            "class Cuenta {\n  saldo: float = 0;\n  static total: int = 0;\n  const BANCO = \"Nexo\";\n  fn __init(self, saldo: float) { self.saldo = saldo; Cuenta.total += 1; }\n" +
            "  fn depositar(self, monto: float) -> void { self.saldo += monto; }\n  static fn crear() -> Cuenta { return Cuenta(0); }\n}\n" +
            "class Ahorro extends Cuenta {\n  fn depositar(self, monto: float) -> void { super.depositar(monto * 1.01); }\n}\n" +
            "let c = Cuenta.crear();\nc.depositar(5);\nlet a = Ahorro(10);\na.depositar(1);\nprint(c.saldo, a.saldo, Cuenta.total, Cuenta.BANCO);\n");
        Vale("campo cuyo tipo es una clase definida más abajo",
            "class Banco {\n  titular: Cliente? = null;\n  fn poner(self, c: Cliente) { self.titular = c; }\n}\nclass Cliente {\n  nombre: str = \"\";\n}\nlet b = Banco();\nb.poner(Cliente());\nprint(b.titular.nombre);\n");
        Vale("función local que usa una variable de fuera (closure)",
            "fn contador() {\n  let n = 0;\n  fn sumar() { n += 1; return n; }\n  return sumar;\n}\nlet c = contador();\nprint(c(), c());\n");
        Vale("match con bloques y fn anónimas que devuelven diccionarios",
            "fn clasificar(x: int) -> str {\n  let r = match true {\n    x > 10 => \"alto\",\n    x > 5 => { let y = x * 2; print(y); }\n    _ => \"bajo\",\n  };\n  return \"alto\" if x > 10 else \"bajo\";\n}\n" +
            "let l = [1, 2, 3].mapear(fn(v) => {\"v\": v});\nlet dobles = [1, 2].mapear(fn(v) { return v * 2; });\nprint(clasificar(3), l, dobles);\n");
        Vale("modelo del ORM con su propia clase como tipo",
            "use db;\nuse orm.{Modelo, Campo};\nuse orm;\nclass Cliente extends Modelo {\n  static tabla = \"clientes\";\n  static campos = {\"nombre\": Campo.texto(nulo=false)};\n}\n" +
            "orm.usar(db.conectar(\"sqlite://:memory:\"));\norm.migrar([Cliente]);\nlet ana: Cliente = Cliente.crear({\"nombre\": \"Ana\"});\nlet x: Cliente? = Cliente.buscar(1);\n" +
            "ana.nombre = \"Ana B\";\nana.guardar();\nprint(x.nombre, Cliente.todos().longitud());\n");

        // ayudas del editor
        const string cuenta = "class Cuenta {\n  priv saldo: float = 0;\n}\nlet c: Conexion = null;\n";
        Check("hover del campo en el cuerpo de la clase: su tipo", Firma(TokenEn(cuenta, "saldo")) == "priv Cuenta.saldo: float", Firma(TokenEn(cuenta, "saldo")));
        Check("hover del tipo Conexion en una anotación", TokenEn(cuenta, "Conexion")?.Descripcion?.Contains("Conexi") == true, Firma(TokenEn(cuenta, "Conexion")));
        Check("autocompletado: parámetros de la función en la que está el cursor",
            Asistente().Sugerir("fn f(valor_total: int) {\n  print(valor_t", "fn f(valor_total: int) {\n  print(valor_t".Length) == "otal");
    }

    /// <summary>Opciones de autocompletado con el cursor al final del texto.</summary>
    private static IReadOnlyList<string> Opciones(string texto) => Asistente().Candidatas(texto, texto.Length);

    private static void AutocompletadoPruebas()
    {
        Seccion("Asistente de Nexo: autocompletado tras «.» (anotaciones, cadenas, literales, módulos, clases)");
        void Tiene(string que, string texto, params string[] esperados)
        {
            var o = Opciones(texto);
            Check(que, esperados.All(o.Contains), "opciones: " + string.Join(", ", o));
        }
        void Completa(string que, string texto, string esperado)
        {
            var s = Asistente().Sugerir(texto, texto.Length);
            Check(que, s == esperado, $"esperado «{esperado}», sugerido «{s ?? "null"}»; opciones: " + string.Join(", ", Opciones(texto)));
        }
        void Nada(string que, string texto)
        {
            var o = Opciones(texto);
            Check(que, o.Count == 0 && Asistente().Sugerir(texto, texto.Length) is null, "opciones: " + string.Join(", ", o));
        }

        // 1) variables y parámetros con anotación de tipo
        Tiene("let ruta:str = ''; ruta. → métodos de str", "let ruta:str = '';\nruta.", "mayus", "dividir", "reemplazar");
        Completa("let ruta:str = ''; ruta.may → «us»", "let ruta:str = '';\nruta.may", "us");
        Tiene("let d:dict = {}; d. → métodos de dict", "let d:dict = {};\nd.", "claves", "obtener", "tiene");
        Tiene("let l:list = []; l. → métodos de list", "let l:list = [];\nl.", "filtrar", "mapear", "agregar");
        Tiene("let l: list[str] = []; l[0]. → métodos de str (anotación genérica)", "let l: list[str] = [];\nl[0].", "mayus");
        Nada("let n:int = 0; n. → nada (int no tiene métodos)", "let n:int = 0;\nn.");
        Tiene("fn f(x:str) { x. → métodos de str", "fn f(x:str) {\n    return x.", "mayus", "recortar");
        Tiene("parámetro de clase anotado: fn f(c: Cuenta) { c. → métodos de Cuenta",
            "class Cuenta {\n    fn ingresar(self, x) { }\n}\nfn f(c: Cuenta) {\n    c.", "ingresar");
        Tiene("let c: Conexion = db.conectar(…); c. → métodos de Conexion", "use db;\nlet c: Conexion = db.conectar(\"sqlite://x.db\");\nc.", "consultar", "ejecutar");
        Tiene("anotación de modelo del ORM: Cliente.", "use orm;\nclass Cliente extends Modelo { }\nCliente.", "buscar", "donde", "todos");

        // 2) cadenas de llamadas y literales
        Tiene("lista.filtrar(fn).mapear(fn). → métodos de list", "let lista = [];\nlista.filtrar(fn(i) => not i).mapear(fn(i) => i).", "unir", "filtrar");
        Tiene("\"a,b\".dividir(\",\"). → métodos de list", "\"a,b\".dividir(\",\").", "unir", "mapear");
        Tiene("c.consultar(\"…\"). → métodos de list", "use db;\nlet c = db.conectar(\"sqlite://x.db\");\nc.consultar(\"SELECT 1\").", "filtrar", "primero");
        Tiene("c.consultar(\"…\")[0]. → métodos de dict", "use db;\nlet c = db.conectar(\"sqlite://x.db\");\nc.consultar(\"SELECT 1\")[0].", "obtener");
        Tiene("x[0]. con x: list[str] → métodos de str", "let x = [\"a\"];\nx[0].", "mayus");
        Tiene("(a + b). con textos → métodos de str", "let a = \"x\";\nlet b = \"y\";\n(a + b).", "mayus");
        Tiene("f\"…\". → métodos de str", "let n = 1;\nf\"{n} €\".", "mayus");
        Tiene("[1, 2]. → métodos de list", "[1, 2].", "filtrar");
        Tiene("{\"a\": 1}. → métodos de dict", "{\"a\": 1}.", "claves");
        Tiene("\"texto\". → métodos de str", "\"texto\".", "mayus");
        Tiene("cadena partida en varias líneas (el «.» al principio de la línea)", "let lista = [1];\nlista\n    .filtrar(fn(i) => i > 0)\n    .", "mapear", "unir");
        Completa("cadena partida en varias líneas con prefijo: .map → «ear»", "let lista = [1];\nlista\n    .filtrar(fn(i) => i > 0)\n    .map", "ear");

        // 3) módulos, clases propias, lambdas, f-strings, comentarios y textos
        Tiene("use db; db. → funciones del módulo", "use db;\ndb.", "conectar");
        Tiene("use fs; fs. → funciones del módulo", "use fs;\nfs.", "leer", "existe");
        Tiene("use entorno; entorno. → funciones del módulo", "use entorno;\nentorno.", "requerir");
        Tiene("use db as base; base. → funciones de db", "use db as base;\nbase.", "conectar");
        const string cuenta = "class Cuenta {\n    fn __init(self, saldo) { self.saldo = saldo; }\n    fn ingresar(self, x) { self.saldo += x; }\n    fn ver(self) {\n        self.";
        Tiene("self. dentro de un método → métodos y campos de la clase", cuenta, "ingresar", "saldo", "ver");
        Check("self. no ofrece __init", !Opciones(cuenta).Contains("__init"));
        var tokSelf = TokenEn(cuenta, "self.saldo = ");
        Check("hover de self dentro de un método: el objeto de la clase", Firma(tokSelf) == "self: Cuenta", Firma(tokSelf));
        var tokCampo = TokenEn(cuenta, "saldo += x");
        Check("hover de self.campo: campo de la clase", Firma(tokCampo) == "Cuenta.saldo", Firma(tokCampo));
        Tiene("let obj = Cuenta(); obj. → métodos de la clase", "class Cuenta {\n    fn ingresar(self, x) { }\n}\nlet obj = Cuenta();\nobj.", "ingresar");
        Tiene("let obj = new Cuenta(); obj. → métodos de la clase", "class Cuenta {\n    fn ingresar(self, x) { }\n}\nlet obj = new Cuenta();\nobj.", "ingresar");
        Tiene("herencia: métodos del padre", "class A {\n    fn hola(self) { }\n}\nclass B extends A { }\nlet b = B();\nb.", "hola");
        Completa("cursor tras un prefijo ya escrito: ruta.reem → «plazar»", "let ruta = \"\";\nruta.reem", "plazar");
        var pre = Opciones("let ruta = \"\";\nruta.re");
        Check("las opciones se filtran por lo escrito (ruta.re)", pre.Contains("reemplazar") && pre.Contains("recortar") && !pre.Contains("mayus"), string.Join(", ", pre));
        Tiene("fn(c) => c. con c elemento de list[dict] → métodos de dict", "let filas = [{\"a\": 1}];\nlet r = filas.filtrar(fn(c) => c.", "obtener", "tiene");
        Tiene("for f in filas { f. → métodos de dict", "let filas = [{\"a\": 1}];\nfor f in filas {\n    f.", "obtener");
        Tiene("dentro de {…} de una f-string: nombre. → métodos de str", "let nombre = \"x\";\nprint(f\"{nombre.", "mayus");
        Completa("dentro de {…} de una f-string con prefijo: nombre.may → «us»", "let nombre = \"x\";\nprint(f\"{nombre.may", "us");
        Nada("en un comentario no sugiere: // ruta.", "let ruta = \"\";\n// ruta.");
        Nada("en un comentario no sugiere: // ruta.may", "let ruta = \"\";\n// ruta.may");
        Nada("en un texto normal no sugiere: \"ruta.", "let ruta = \"\";\nprint(\"ruta.");
        Nada("número decimal a medio escribir: 3.", "let x = 3.");
        Completa("nombres sin punto siguen funcionando: sal → «do_total»", "let saldo_total = 1;\nprint(sal", "do_total");
    }

    /// <summary>Ayuda (firma|explicación|ejemplo) del token en la <paramref name="n"/>-ésima aparición de <paramref name="buscar"/>, en un archivo del proyecto.</summary>
    private static string AyudaEn(string archivo, string codigo, string buscar, int n = 0)
    {
        var pos = -1;
        for (var k = 0; k <= n; k++) { pos = codigo.IndexOf(buscar, pos + 1, StringComparison.Ordinal); if (pos < 0) return "(no está)"; }
        var tok = new AsistenteNexo(() => null, archivo).Colorear(codigo)
            .Where(t => pos >= t.Inicio && pos < t.Inicio + t.Longitud).OrderByDescending(t => t.Inicio).FirstOrDefault();
        return tok?.Descripcion?.Replace('\u001F', '|') ?? "(sin ayuda)";
    }

    /// <summary>
    /// Valores que Nexo pasa por su cuenta: la «t» de esquema.crear, el req de una ruta con fn, la conexión de transaccion
    /// y los parámetros de subir/manejar que rellena Forja, se llamen como se llamen. El linter les da el tipo que tienen
    /// al ejecutar (lo que dice tipo(x) en el intérprete), con su ayuda y su autocompletado.
    /// </summary>
    private static void ParametrosDeNexoPruebas()
    {
        Seccion("Asistente de Nexo: parámetros que rellena Nexo (la «t» de esquema.crear, req, args…)");
        void TieneEn(string que, string archivo, string texto, params string[] esperados)
        {
            var o = new AsistenteNexo(() => null, archivo).Candidatas(texto, texto.Length);
            Check(que, esperados.All(o.Contains), "opciones: " + string.Join(", ", o));
        }
        void NoTieneEn(string que, string archivo, string texto, string noEsperado)
        {
            var o = new AsistenteNexo(() => null, archivo).Candidatas(texto, texto.Length);
            Check(que, !o.Contains(noEsperado), "opciones: " + string.Join(", ", o));
        }
        void AyudaEmpieza(string que, string archivo, string codigo, string buscar, string firma)
        {
            var ayuda = AyudaEn(archivo, codigo, buscar);
            Check(que, ayuda.StartsWith(firma + "|"), ayuda);
        }

        // la migración tal cual la escribe un jugador (antes «t» era any: ni ayuda ni autocompletado)
        const string mig = "migraciones/2024_05_01_crear_tarjetas.nx";
        const string tarjetas = """
            class CrearTarjetas {
                fn subir(self, esquema){
                    esquema.crear("tarjetas", fn(t) {
                        t.id();
                        t.foranea("cuenta_id", "cuentas");
                        t.texto("ultimos4");
                        t.texto("caducidad");
                        t.booleano("activa").defecto(true);
                        t.marcas_tiempo();
                    });
                }
            }
            """;
        AyudaEmpieza("la «t» de esquema.crear(…, fn(t) {…}) es un Plano", mig, tarjetas, "t) {", "(parámetro) t: Plano");
        AyudaEmpieza("t.id(): ayuda con lo que devuelve", mig, tarjetas, "id()", "t.id(nombre=\"id\") -> Columna");
        AyudaEmpieza("t.foranea(…): ayuda", mig, tarjetas, "foranea", "t.foranea(nombre, tabla) -> Columna");
        AyudaEmpieza("t.marcas_tiempo(): ayuda", mig, tarjetas, "marcas_tiempo", "t.marcas_tiempo()");
        AyudaEmpieza("t.booleano(…).defecto(…): ayuda de Columna", mig, tarjetas, "defecto", "columna.defecto(valor) -> Columna");
        var diag = new AsistenteNexo(() => null, mig).Diagnosticar(tarjetas);
        Check("la migración no da avisos", diag.Count == 0, string.Join(" | ", diag.Select(d => d.Mensaje)));

        const string dentro = "class M {\n    fn subir(self, esquema) {\n        esquema.crear(\"x\", fn(t) {\n            t.";
        TieneEn("t. → columnas que se pueden añadir", mig, dentro, "id", "entero", "texto", "decimal", "booleano", "fecha", "foranea", "marcas_tiempo");
        TieneEn("t.texto(\"email\"). → métodos de Columna", mig, dentro + "texto(\"email\").", "nulo", "unico", "defecto");
        TieneEn("t.texto(\"email\").unico(). → se sigue encadenando", mig, dentro + "texto(\"email\").unico().", "nulo", "defecto");
        TieneEn("fn(t: Plano) anotado también vale fuera de una migración", "main.nx", "let f = fn(t: Plano) {\n    t.", "texto", "foranea");

        // lo que Forja pasa a subir/manejar, se llame como se llame el parámetro
        TieneEn("migración: fn subir(self, e) → e es el Esquema", mig, "class M {\n    fn subir(self, e) {\n        e.", "crear", "eliminar", "existe", "sql");
        TieneEn("migración con función suelta: fn subir(s) → s es el Esquema", mig, "fn subir(s) {\n    s.", "crear");
        NoTieneEn("fuera de migraciones/, un subir(self, x) cualquiera no es un Esquema", "app/servicios/Limites.nx",
            "class Limite {\n    fn subir(self, x) {\n        x.", "crear");
        TieneEn("middleware: fn manejar(self, peticion, sig) → peticion es la Solicitud", "app/middleware/SoloAdmin.nx",
            "class SoloAdmin {\n    fn manejar(self, peticion, sig) {\n        peticion.", "cabecera", "entrada");
        TieneEn("comando: fn manejar(self, opciones) de un Comando → lista de textos", "app/comandos/Informe.nx",
            "class Informe extends Comando {\n    static firma = \"i:x\";\n    fn manejar(self, opciones) {\n        opciones.", "filtrar", "agregar");

        // fn que Nexo llama con sus propios valores
        TieneEn("Ruta.get(\"/x\", fn(r) => r. → métodos de Solicitud", "rutas/web.nx", "Ruta.get(\"/hola\", fn(r) => r.", "entrada", "param", "cabecera");
        TieneEn("Ruta.get(…). → la ruta creada (middleware)", "rutas/web.nx", "Ruta.get(\"/x\", \"C@m\").", "middleware");
        NoTieneEn("Ruta.get(…). no ofrece post (no es la clase Ruta)", "rutas/web.nx", "Ruta.get(\"/x\", \"C@m\").", "post");
        TieneEn("c.transaccion(fn(cx) { cx. → métodos de Conexion", "main.nx",
            "use db;\nlet c = db.conectar(\"sqlite://:memory:\");\nc.transaccion(fn(cx) {\n    cx.", "consultar", "ejecutar");
        TieneEn("respuesta.json(…). → métodos de Respuesta", "app/controladores/C.nx",
            "class C {\n    fn f(self, req) {\n        return respuesta.json({}).", "con_cabecera");
        Check("entorno.requerir(…) devuelve str", TipoDeVariable("use entorno;\nlet u = entorno.requerir(\"X\");\n", "u") == "let u: str",
            TipoDeVariable("use entorno;\nlet u = entorno.requerir(\"X\");\n", "u"));

        // el intérprete da a esos valores el mismo tipo que el linter
        var raiz = Temp();
        Escribir(raiz, "config/db.nx", "const CONEXION = \"sqlite://app.db\";\n");
        Escribir(raiz, "migraciones/2024_05_01_crear_tarjetas.nx", """
            class CrearTarjetas {
                fn subir(self, e) {
                    print("migración:", tipo(e));
                    e.crear("tarjetas", fn(t) {
                        print("tabla:", tipo(t), tipo(t.id()), tipo(t.texto("ultimos4").unico().defecto("0000")));
                    });
                }
            }
            """);
        Escribir(raiz, "app/comandos/Informe.nx",
            "class Informe extends Comando {\n    static firma = \"tarjetas:informe\";\n    fn manejar(self, opciones) { print(\"comando:\", tipo(opciones)); }\n}\n");
        Escribir(raiz, "rutas/web.nx", "print(\"ruta:\", tipo(Ruta.get(\"/tipo\", fn(r) => respuesta.texto(tipo(r)))), tipo(respuesta.json({})));\n");
        using var app = ForjaApp.Cargar(raiz, new NexoHost { RaizSandbox = raiz });
        var m = app.Migrar();
        var c = app.EjecutarComando("tarjetas:informe", new[] { "--todos" });
        var r = app.Despachar(SolicitudHttp.Crear("GET", "/tipo"));
        var todo = $"{app.SalidaCarga}{m.Salida}{c.Salida}[{r.Cuerpo}]";
        Check("al ejecutar son Esquema, Plano, Columna, list, RutaRegistrada, Respuesta y Solicitud (los tipos del linter)",
            todo.Contains("migración: Esquema") && todo.Contains("tabla: Plano Columna Columna") && todo.Contains("comando: list") &&
            todo.Contains("ruta: RutaRegistrada Respuesta") && r.Cuerpo == "Solicitud",
            todo + string.Join("\n", app.ErroresCarga.Concat(m.Errores).Concat(c.Errores).Select(e => e.Descripcion)));
    }

    /// <summary>
    /// Todo lo que existe en el intérprete (módulos, clases internas y sus métodos) tiene ayuda en el catálogo del editor,
    /// que es también de donde sale el autocompletado tras «.». Si alguien añade un método al intérprete sin documentarlo,
    /// esta prueba lo dice.
    /// </summary>
    private static void CatalogoCompletoPruebas()
    {
        Seccion("Asistente de Nexo: todo lo del intérprete tiene ayuda y autocompletado");
        var dir = Temp();
        var it = new Interprete(new NexoHost { RaizSandbox = dir }, dir);
        var clases = new Dictionary<string, NxClase>();
        void Reg(object? o)
        {
            if (o is NxClase c) clases.TryAdd(c.Nombre, c);
            else if (o is NxInstancia i) clases.TryAdd(i.Clase.Nombre, i.Clase);
        }
        var faltan = new List<string>();
        foreach (var m in Parser.ModulosEstandar.OrderBy(x => x))
        {
            if (CatalogoNexo.Buscar(m) is null) faltan.Add($"módulo {m}");
            foreach (var (k, v) in it.ModuloStd(m).Miembros)
            {
                Reg(v);
                if (v is NxModulo sub)
                    foreach (var k2 in sub.Miembros.Keys)
                        if (CatalogoNexo.Buscar($"{k}.{k2}") is null) faltan.Add($"{k}.{k2}");
                if (CatalogoNexo.Buscar($"{m}.{k}") is null && CatalogoNexo.Buscar(k) is null) faltan.Add($"{m}.{k}");
            }
        }
        // clases que solo aparecen al usar otras: conexión, sentencia, Redis, ruta creada…
        var cx = it.LlamarMetodo(it.ModuloStd("db"), "conectar", new List<object?> { "sqlite://:memory:" }, null);
        Reg(cx);
        Reg(it.LlamarMetodo(cx, "preparar", new List<object?> { "SELECT 1" }, null));
        Reg(it.LlamarMetodo(it.ModuloStd("redis"), "conectar", new List<object?>(), null));
        Reg(it.LlamarMetodo(it.ModuloStd("forja").Miembros["Ruta"], "get", new List<object?> { "/x", "A@b" }, null));
        // las de las migraciones y las consultas del ORM se crean por dentro: se piden por reflexión
        var asm = typeof(Interprete).Assembly;
        var esquema = asm.GetType("SQLQuest.Services.Nexo.Forja")?.GetMethod("NuevoEsquema")?.Invoke(null, new[] { it, ((NxInstancia)cx!).Nativo! });
        Reg(esquema);
        it.LlamarMetodo(esquema, "crear", new List<object?> { "tmp", new NxNativa("definicion", (i, _, a) =>
        {
            Reg(a[0]);
            Reg(i.LlamarMetodo(a[0], "id", new List<object?>(), null));
            return null;
        }) }, null);
        Reg(asm.GetType("SQLQuest.Services.Nexo.Orm")?.GetMethod("CrearConsulta", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, new object[] { it }));

        foreach (var c in clases.Values.OrderBy(c => c.Nombre))
        {
            if (CatalogoNexo.Buscar(c.Nombre) is null) faltan.Add($"clase {c.Nombre}");
            foreach (var met in c.Metodos.Keys.Where(x => !x.StartsWith("__")).OrderBy(x => x))
                if (CatalogoNexo.Buscar($"{c.Nombre}.{met}") is null) faltan.Add($"{c.Nombre}.{met}");
        }
        var sinVer = Interprete.TiposNativos.Where(n => !clases.ContainsKey(n)).ToList();
        Check("la comprobación llega a todas las clases internas (Esquema, Plano, Columna, Consulta…)", sinVer.Count == 0, "sin ver: " + string.Join(", ", sinVer));
        Check($"cada módulo, clase y método del intérprete tiene ayuda ({clases.Count} clases)", faltan.Count == 0, "sin ayuda: " + string.Join(", ", faltan));
    }
}
