// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Services.Nexo;
using NexoApi = SQLQuest.Services.Nexo.Nexo;

namespace NexoPruebas;

public static partial class Pruebas
{
    /// <summary>Pinta una vista con <c>respuesta.vista</c> desde un script y devuelve el resultado (salida = HTML).</summary>
    private static NexoResultado Vista(Dictionary<string, string> archivos, string vista, string datos)
    {
        var raiz = Temp();
        foreach (var kv in archivos) Escribir(raiz, kv.Key, kv.Value);
        var codigo = $"use forja.{{respuesta}};\nlet r = respuesta.vista(\"{vista}\", {datos});\nprint(r.cuerpo);\n";
        return NexoApi.EjecutarCodigo(codigo, new NexoHost { RaizSandbox = raiz });
    }

    private static void VistaIgual(string nombre, Dictionary<string, string> archivos, string vista, string datos, string esperado)
    {
        if (!Activa(nombre)) return;
        var r = Vista(archivos, vista, datos);
        var ok = r.Exito && r.Salida.Replace("\r", "").TrimEnd('\n') == esperado.Replace("\r", "").TrimEnd('\n');
        Check(nombre, ok, "esperado:\n" + esperado + "\n" + Detalle(r));
    }

    private static void VistaFalla(string nombre, Dictionary<string, string> archivos, string vista, string datos,
        string tipo, string archivo, int linea, string? contiene = null)
    {
        if (!Activa(nombre)) return;
        var r = Vista(archivos, vista, datos);
        var e = r.Errores.FirstOrDefault();
        var ok = !r.Exito && e != null && e.Tipo == tipo && e.Archivo == archivo && e.Linea == linea
                 && (contiene == null || e.Mensaje.Contains(contiene));
        Check(nombre, ok, $"esperado {tipo} en {archivo}:{linea} con «{contiene}»\n" + Detalle(r));
    }

    private static Dictionary<string, string> Una(string ruta, string contenido) => new() { [ruta] = contenido };

    private static void PlantillasPruebas()
    {
        Seccion("Plantillas de Forja (vistas/*.html)");
        if (!Activa("plantilla")) return;

        // ── escape (base de las misiones de XSS) ──
        VistaIgual("plantilla: {{ }} escapa el HTML", Una("vistas/x.html", "<p>{{ n }}</p>"), "x",
            "{\"n\": \"<script>alert('x')</script> & \\\"co\\\"\"}",
            "<p>&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt; &amp; &quot;co&quot;</p>");
        VistaIgual("plantilla: | crudo no escapa", Una("vistas/x.html", "{{ n | crudo }}"), "x", "{\"n\": \"<b>hola</b>\"}", "<b>hola</b>");
        VistaIgual("plantilla: null se pinta vacío y los números tal cual", Una("vistas/x.html", "[{{ a }}|{{ b }}|{{ c }}]"), "x",
            "{\"a\": null, \"b\": 42, \"c\": true}", "[|42|true]");
        VistaIgual("plantilla: el nombre admite vistas/ y .html", Una("vistas/clientes/indice.html", "ok"), "vistas/clientes/indice.html", "{}", "ok");

        // ── if / elif / else ──
        var si = Una("vistas/si.html", "{% if saldo < 0 %}negativo{% elif saldo == 0 %}cero{% else %}positivo{% fin %}");
        VistaIgual("plantilla: if", si, "si", "{\"saldo\": -5}", "negativo");
        VistaIgual("plantilla: elif", si, "si", "{\"saldo\": 0}", "cero");
        VistaIgual("plantilla: else", si, "si", "{\"saldo\": 10}", "positivo");
        VistaIgual("plantilla: condición con and/not y llamadas", Una("vistas/c.html", "{% if len(l) > 1 and not vacio %}sí{% fin %}"), "c",
            "{\"l\": [1, 2], \"vacio\": false}", "sí");

        // ── for (con bucle.*, else, clave/valor) y líneas de etiqueta que no dejan huecos ──
        VistaIgual("plantilla: for y las etiquetas solas en su línea no dejan huecos",
            Una("vistas/l.html", "<ul>\n  {% for c in clientes %}\n  <li>{{ bucle.indice }}. {{ c.nombre }}{% if not bucle.ultimo %},{% fin %}</li>\n  {% fin %}\n</ul>"), "l",
            "{\"clientes\": [{\"nombre\": \"Ana\"}, {\"nombre\": \"Luis\"}]}",
            "<ul>\n  <li>1. Ana,</li>\n  <li>2. Luis</li>\n</ul>");
        VistaIgual("plantilla: for … else cuando la lista está vacía",
            Una("vistas/l.html", "{% for c in clientes %}{{ c }}{% else %}Sin clientes{% fin %}"), "l", "{\"clientes\": []}", "Sin clientes");
        VistaIgual("plantilla: for clave, valor en un dict",
            Una("vistas/d.html", "{% for k, v in saldos %}{{ k }}={{ v }};{% fin %}"), "d", "{\"saldos\": {\"ana\": 10, \"luis\": 5}}", "ana=10;luis=5;");
        VistaIgual("plantilla: let y expresiones de Nexo",
            Una("vistas/t.html", "{% let total = suma([c[\"saldo\"] for c in cuentas]) %}Total: {{ total }} ({{ len(cuentas) }} cuentas){{ \" ok\" if total > 0 else \"\" }}"), "t",
            "{\"cuentas\": [{\"saldo\": 10}, {\"saldo\": 15}]}", "Total: 25 (2 cuentas) ok");
        VistaIgual("plantilla: un dict literal con «}}» dentro de {{ }}",
            Una("vistas/t.html", "{{ {\"a\": {\"b\": 7}}[\"a\"][\"b\"] }}"), "t", "{}", "7");

        // ── herencia e inclusión ──
        var web = new Dictionary<string, string>
        {
            ["vistas/base.html"] = "<title>{% bloque titulo %}BANCOMAX{% fin %}</title>\n{% incluye \"parciales/menu.html\" %}\n<main>{% bloque contenido %}vacío{% fin %}</main>\n<footer>{% bloque pie %}© BANCOMAX{% fin %}</footer>",
            ["vistas/parciales/menu.html"] = "<nav>Hola, {{ usuario }}</nav>",
            ["vistas/seccion.html"] = "{% extiende \"base.html\" %}\n{% bloque titulo %}Clientes · BANCOMAX{% fin %}\n{% bloque contenido %}<h1>Sección</h1>{% bloque detalle %}{% fin %}{% fin %}",
            ["vistas/clientes/indice.html"] = "{# hereda de la sección #}\n{% extiende \"seccion.html\" %}\n{% bloque detalle %}<p>{{ len(clientes) }} clientes</p>{% fin %}",
        };
        VistaIgual("plantilla: extiende + bloque + incluye (tres niveles)", web, "clientes/indice", "{\"usuario\": \"<Ana>\", \"clientes\": [1, 2, 3]}",
            "<title>Clientes · BANCOMAX</title>\n<nav>Hola, &lt;Ana&gt;</nav>\n<main><h1>Sección</h1><p>3 clientes</p></main>\n<footer>© BANCOMAX</footer>");

        // ── filtros ──
        VistaIgual("plantilla: filtros de texto",
            Una("vistas/f.html", "{{ n | mayus }}|{{ n | minus }}|{{ \"hola MUNDO\" | capital }}|{{ \"ana pérez\" | titulo }}|{{ \"  x \" | recortar }}|{{ n | largo }}|{{ nada | defecto(\"—\") }}|{{ largo_txt | truncar(5) }}"),
            "f", "{\"n\": \"Ñandú\", \"nada\": null, \"largo_txt\": \"abcdefghij\"}",
            "ÑANDÚ|ñandú|Hola mundo|Ana Pérez|x|5|—|abcde…");
        VistaIgual("plantilla: filtros de listas",
            Una("vistas/f.html", "{{ l | unir(\" / \") }}|{{ l | primero }}|{{ l | ultimo }}|{{ l | largo }}"), "f", "{\"l\": [\"a\", \"b\", \"c\"]}", "a / b / c|a|c|3");
        VistaIgual("plantilla: moneda, numero y redondear",
            Una("vistas/f.html", "{{ 1234.5 | moneda }}|{{ -20 | moneda(\"$\") }}|{{ 1234567 | numero }}|{{ 2.345 | numero(2) }}|{{ 2.5 | redondear }}|{{ 3.14159 | redondear(2) }}"),
            "f", "{}", "1.234,50 €|-20,00 $|1.234.567|2,35|3|3.14");
        VistaIgual("plantilla: fecha",
            Una("vistas/f.html", "{{ d | fecha }}|{{ d | fecha(\"larga\") }}|{{ h | fecha(\"hora\") }}|{{ d | fecha(\"MM/yyyy\") }}"),
            "f", "{\"d\": \"2026-12-14\", \"h\": \"2026-12-14T09:05:00\"}", "14/12/2026|14 de diciembre de 2026|14/12/2026 09:05|12/2026");
        VistaIgual("plantilla: json es seguro dentro de <script>",
            Una("vistas/f.html", "<script>const d = {{ d | json }};</script>"), "f", "{\"d\": {\"t\": \"</script><b>\"}}",
            "<script>const d = {\"t\":\"\\u003c/script\\u003e\\u003cb\\u003e\"};</script>");
        VistaIgual("plantilla: url y saltos",
            Una("vistas/f.html", "{{ q | url }}|{{ t | saltos }}"), "f", "{\"q\": \"a b&c\", \"t\": \"<i>\\nx\"}", "a%20b%26c|&lt;i&gt;<br>\nx");

        // ── errores con archivo y línea de la plantilla ──
        VistaFalla("plantilla: variable sin definir → ErrorNombre con la línea de la vista",
            Una("vistas/e.html", "<h1>Hola</h1>\n<p>\n{{ nombre }}\n</p>"), "e", "{}", "ErrorNombre", "vistas/e.html", 3, "nombre");
        VistaFalla("plantilla: if sin fin → ErrorSintaxis en la línea del if",
            Una("vistas/e.html", "a\n{% if x %}\nb\n"), "e", "{\"x\": 1}", "ErrorSintaxis", "vistas/e.html", 2, "fin");
        VistaFalla("plantilla: filtro desconocido",
            Una("vistas/e.html", "\n\n{{ x | gritar }}"), "e", "{\"x\": 1}", "ErrorSintaxis", "vistas/e.html", 3, "Filtro desconocido");
        VistaFalla("plantilla: etiqueta desconocida",
            Una("vistas/e.html", "{% mientras x %}"), "e", "{}", "ErrorSintaxis", "vistas/e.html", 1, "Etiqueta desconocida");
        VistaFalla("plantilla: expresión mal escrita",
            Una("vistas/e.html", "ok\n{{ 1 + }}"), "e", "{}", "ErrorSintaxis", "vistas/e.html", 2);
        VistaFalla("plantilla: «}}» sin cerrar",
            Una("vistas/e.html", "ok\n<p>{{ x </p>"), "e", "{}", "ErrorSintaxis", "vistas/e.html", 2, "}}");
        VistaFalla("plantilla: error dentro de una parcial señala la parcial",
            new() { ["vistas/p.html"] = "{% incluye \"parciales/m.html\" %}", ["vistas/parciales/m.html"] = "x\n{{ 1 / 0 }}" },
            "p", "{}", "ErrorValor", "vistas/parciales/m.html", 2);
        VistaFalla("plantilla: extiende fuera del principio",
            Una("vistas/e.html", "<p>hola</p>\n{% extiende \"base.html\" %}"), "e", "{}", "ErrorSintaxis", "vistas/e.html", 2, "primero");
        if (Activa("plantilla: rutas"))
        {
            var r1 = Vista(Una("config/db.nx", "const CONEXION = \"x\";"), "../config/db.nx", "{}");
            Check("plantilla: rutas fuera de vistas/ → ErrorSeguridad", !r1.Exito && r1.Errores[0].Tipo == "ErrorSeguridad", Detalle(r1));
            var r2 = Vista(new(), "no/existe", "{}");
            Check("plantilla: rutas: plantilla que no existe → ErrorArchivo con su ruta",
                !r2.Exito && r2.Errores[0].Tipo == "ErrorArchivo" && r2.Errores[0].Mensaje.Contains("vistas/no/existe.html"), Detalle(r2));
            var r3 = Vista(Una("vistas/a.html", "{% incluye \"a.html\" %}"), "a", "{}");
            Check("plantilla: rutas: una parcial que se incluye a sí misma no cuelga", !r3.Exito && r3.Errores[0].Tipo == "ErrorRecursion", Detalle(r3));
            var r4 = Vista(Una("vistas/a.html", "x"), "a", "[1, 2]");
            Check("plantilla: rutas: los datos tienen que ser un dict", !r4.Exito && r4.Errores[0].Tipo == "ErrorTipo", Detalle(r4));
        }
        // dentro de una plantilla fila.nombre lee la clave, pero fuera (en el código Nexo) sigue siendo un error
        Falla("plantilla: fuera de las vistas, d.clave sigue sin valer en un dict", "let d = {\"a\": 1};\nprint(d.a);", "ErrorAtributo", 2);

        // ── linter de plantillas (editor) ──
        if (Activa("plantilla: linter"))
        {
            var proyecto = new Dictionary<string, string> { ["vistas/base.html"] = "", ["rutas/web.nx"] = "" };
            var asis = new SQLQuest.Services.Lenguajes.AsistentePlantilla("vistas/x.html", () => null, () => proyecto);
            var d1 = asis.Diagnosticar("<p>\n{% if x %}\nhola");
            Check("plantilla: linter: if sin fin es un error en su línea",
                d1.Count == 1 && d1[0].Gravedad == SQLQuest.Controls.Editor.Gravedad.Error && d1[0].Inicio == 4 && d1[0].Mensaje.Contains("fin"),
                string.Join("\n", d1));
            var d2 = asis.Diagnosticar("{% extiende \"base.html\" %}\n{% bloque a %}{% incluye \"parciales/menu.html\" %}{{ x | crudo }}{% fin %}");
            Check("plantilla: linter: avisa de la parcial que falta y de «crudo», no de la base que existe",
                d2.Count == 2 && d2.Any(d => d.Gravedad == SQLQuest.Controls.Editor.Gravedad.Aviso && d.Mensaje.Contains("vistas/parciales/menu.html"))
                && d2.Any(d => d.Gravedad == SQLQuest.Controls.Editor.Gravedad.Info && d.Mensaje.Contains("XSS")), string.Join("\n", d2));
            var d3 = asis.Diagnosticar("{{ c.nombre | mayus }} {% for c in l %}{{ bucle.indice }}{% fin %}");
            Check("plantilla: linter: una plantilla correcta no tiene avisos", d3.Count == 0, string.Join("\n", d3));
            var d4 = new SQLQuest.Services.Lenguajes.AsistentePlantilla("vistas/x.html", () => new HashSet<string>(), () => proyecto).Diagnosticar("ok\n{{ (fn(x) => x)(1) }}");
            Check("plantilla: linter: una lambda sin desbloquear es un error, igual que al pintar",
                d4.Count == 1 && d4[0].Mensaje.Contains("lambda") && d4[0].Inicio >= 3, string.Join("\n", d4));
            if (Activa("plantilla: linter: bloqueo"))
            {
                var raiz = Temp();
                Escribir(raiz, "vistas/x.html", "ok\n{{ (fn(x) => x)(1) }}");
                var r = NexoApi.EjecutarCodigo("use forja.{respuesta};\nprint(respuesta.vista(\"x\", {}).cuerpo);",
                    new NexoHost { RaizSandbox = raiz, Permitidos = new HashSet<string> { "forja" } });
                Check("plantilla: linter: bloqueo: al pintar también falla la lambda bloqueada",
                    !r.Exito && r.Errores[0].Tipo == "ErrorBloqueo" && r.Errores[0].Archivo == "vistas/x.html" && r.Errores[0].Linea == 2, Detalle(r));
            }
            var txt = "{{ total | mon";
            Check("plantilla: linter: autocompleta filtros tras «|»", asis.Sugerir(txt, txt.Length) == "eda", asis.Sugerir(txt, txt.Length) ?? "null");
            var txt2 = "<ul>{% fo";
            Check("plantilla: linter: autocompleta etiquetas tras «{%»", asis.Sugerir(txt2, txt2.Length) == "r", asis.Sugerir(txt2, txt2.Length) ?? "null");
            Check("plantilla: linter: en publico/ el HTML no es plantilla (sin errores por {{)",
                new SQLQuest.Services.Lenguajes.AsistentePlantilla("publico/x.html", () => null).Diagnosticar("{{ roto").Count == 0);
            var colores = asis.Colorear("<a href=\"/x\">{{ n | gritar }}</a>");
            Check("plantilla: linter: el filtro desconocido se pinta de error", colores.Any(c => c.Color == SQLQuest.Controls.Editor.EditorInteligente.ColorError), string.Join("\n", colores));
            var nexo = new SQLQuest.Services.Lenguajes.AsistenteNexo(() => null, "app/controladores/C.nx", () => proyecto);
            var d5 = nexo.Diagnosticar("class C {\n    fn a(self, req) { return respuesta.vista(\"base\", {}); }\n    fn b(self, req) { return respuesta.vista(\"clientes/indice\", {}); }\n    fn c(self, req) { return respuesta.vista(\"../config/db\", {}); }\n}");
            Check("plantilla: linter: respuesta.vista avisa si la plantilla no existe y da error si sale de vistas/",
                d5.Count(d => d.Mensaje.Contains("vistas/clientes/indice.html")) == 1 && d5.Count(d => d.Mensaje.Contains("solo se buscan dentro de vistas/")) == 1
                && !d5.Any(d => d.Mensaje.Contains("vistas/base.html")), string.Join("\n", d5));
        }

        // ── en una app Forja ──
        if (Activa("plantilla: forja"))
        {
            var raiz = Temp();
            Escribir(raiz, "vistas/base.html", "<html><body>{% bloque contenido %}{% fin %}</body></html>");
            Escribir(raiz, "vistas/saludo.html", "{% extiende \"base.html\" %}\n{% bloque contenido %}<h1>Hola, {{ nombre }}</h1>{% fin %}");
            Escribir(raiz, "rutas/web.nx", """
                Ruta.get("/hola/{nombre}", fn(req, nombre) => respuesta.vista("saludo", {"nombre": nombre}));
                Ruta.get("/rota", fn(req) => respuesta.vista("saludo", {}));
                Ruta.get("/creada", fn(req) => respuesta.vista("saludo", {"nombre": "x"}, 201));
                """);
            using var app = ForjaApp.Cargar(raiz, new NexoHost { RaizSandbox = raiz });
            var r = app.Despachar(SolicitudHttp.Crear("GET", "/hola/%3Cb%3EAna%3C%2Fb%3E"));
            Check("plantilla: forja: respuesta.vista responde HTML escapado",
                r.Estado == 200 && r.TipoContenido == "text/html" && r.Cuerpo == "<html><body><h1>Hola, &lt;b&gt;Ana&lt;/b&gt;</h1></body></html>", r + "\n" + string.Join("\n", r.Errores));
            var r2 = app.Despachar(SolicitudHttp.Crear("GET", "/rota"));
            Check("plantilla: forja: un error en la vista da 500 con archivo y línea",
                r2.Estado == 500 && r2.Errores.Count == 1 && r2.Errores[0].Archivo == "vistas/saludo.html" && r2.Errores[0].Linea == 2, r2 + "\n" + string.Join("\n", r2.Errores));
            var r3 = app.Despachar(SolicitudHttp.Crear("GET", "/creada"));
            Check("plantilla: forja: estado propio", r3.Estado == 201, r3.ToString());
            // la caché de plantillas se invalida al guardar
            Escribir(raiz, "vistas/saludo.html", "{% extiende \"base.html\" %}\n{% bloque contenido %}<h2>Adiós, {{ nombre }}</h2>{% fin %}");
            File.SetLastWriteTimeUtc(Path.Combine(raiz, "vistas/saludo.html"), DateTime.UtcNow.AddSeconds(5));
            var r4 = app.Despachar(SolicitudHttp.Crear("GET", "/hola/Ana"));
            Check("plantilla: forja: al guardar la vista se ve el cambio", r4.Cuerpo.Contains("<h2>Adiós, Ana</h2>"), r4.ToString());
        }
    }
}
