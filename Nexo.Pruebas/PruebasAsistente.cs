// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using Avalonia.Media;
using SQLQuest.Controls.Editor;
using SQLQuest.Services.Lenguajes;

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
        AutocompletadoPruebas();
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
}
