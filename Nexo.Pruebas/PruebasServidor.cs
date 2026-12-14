// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Net;
using System.Net.Sockets;
using System.Text;
using SQLQuest.Models;
using SQLQuest.Services.Nexo;

namespace NexoPruebas;

public static partial class Pruebas
{
    /// <summary>Proyecto Forja pequeño con vistas, estáticos y secretos que no se deben servir.</summary>
    private static string ProyectoWeb()
    {
        var raiz = Temp();
        Escribir(raiz, ".env", "DB_CLAVE=supersecreta\n");
        Escribir(raiz, "banco.db", "no soy una base");
        Escribir(raiz, "config/db.nx", "const CONEXION = \"sqlite://app.db\";\n");
        Escribir(raiz, "publico/css/app.css", "body { color: #123; }");
        Escribir(raiz, "publico/js/app.js", "document.title = 'ok';");
        Escribir(raiz, "publico/index.html", "<h1>Portada estática</h1>");
        Escribir(raiz, "publico/.env", "COPIA=secreta");
        Escribir(raiz, "publico/config/x.txt", "no");
        Escribir(raiz, "publico/copia.db", "no");
        File.WriteAllBytes(Path.Combine(raiz, "publico/logo.png"), new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 1, 2, 255 });
        Escribir(raiz, "vistas/hola.html", "<p>Hola, {{ nombre }}</p>");
        Escribir(raiz, "rutas/web.nx", """
            Ruta.get("/hola", fn(req) => respuesta.vista("hola", {"nombre": req.entrada("n", "visitante")}));
            Ruta.post("/eco", fn(req) => respuesta.json({"todo": req.todo(), "rol": req.cabecera("X-Rol", "")}));
            Ruta.get("/roto", fn(req) => respuesta.vista("no_existe", {}));
            Ruta.get("/cabecera", fn(req) => respuesta.texto("x").con_cabecera("X-Mala", "a\r\nSet-Cookie: robada=1"));
            """);
        return raiz;
    }

    private static void ServidorPruebas()
    {
        Seccion("Forja: archivos estáticos (publico/) y servidor HTTP real");
        if (!Activa("servidor") && !Activa("estatico")) return;
        // «🌐 Web» abre tu servidor local en el navegador del sistema, pero nada que no sea de este equipo
        Check("web: el navegador del sistema solo abre direcciones de este equipo",
            !SQLQuest.Services.Creditos.AbrirLocal("http://example.com/") && !SQLQuest.Services.Creditos.AbrirLocal("http://10.0.0.5:8080/")
            && !SQLQuest.Services.Creditos.AbrirLocal("file:///etc/passwd") && !SQLQuest.Services.Creditos.AbrirLocal("no es una url"));
        Check("web: 127.0.0.1 y localhost son locales (la dirección que da el servidor de la misión)",
            Uri.TryCreate("http://127.0.0.1:51234/", UriKind.Absolute, out var u1) && u1.IsLoopback
            && Uri.TryCreate("http://localhost:51234/", UriKind.Absolute, out var u2) && u2.IsLoopback);
        var raiz = ProyectoWeb();

        // ── estáticos, sin red ──
        RespuestaHttp? Est(string ruta, bool indice = false) => Estaticos.Servir(raiz, SolicitudHttp.Crear("GET", ruta), indice);
        var css = Est("/css/app.css");
        Check("estatico: css con su tipo MIME", css is { Estado: 200, TipoContenido: "text/css" } && css.Cuerpo.Contains("#123"), css?.ToString() ?? "null");
        var png = Est("/logo.png");
        Check("estatico: imagen binaria intacta", png is { TipoContenido: "image/png", CuerpoBytes.Length: 12 } && png.CuerpoBytes[11] == 255, png?.ToString() ?? "null");
        foreach (var malo in new[] { "/.env", "/../.env", "/%2e%2e/.env", "/..%2f.env", "/%2E%2E/banco.db", "/config/x.txt", "/copia.db", "/css/../../.env", "/..\\.env", "/C:/x" })
            Check($"estatico: no se sirve {malo}", Est(malo) == null && Est(malo, true) == null);
        Check("estatico: «/» sin ruta sirve publico/index.html", Est("/", true)?.Cuerpo.Contains("Portada") == true);
        Check("estatico: POST no sirve archivos", Estaticos.Servir(raiz, SolicitudHttp.Crear("POST", "/css/app.css")) == null);

        // ── a través de la app ──
        using (var app = ForjaApp.Cargar(raiz, new NexoHost { RaizSandbox = raiz }))
        {
            var r1 = app.Despachar(SolicitudHttp.Crear("GET", "/css/app.css"));
            Check("estatico: la app sirve publico/ antes que las rutas", r1.Estado == 200 && r1.Estatico && r1.TipoContenido == "text/css", r1.ToString());
            var r2 = app.Despachar(SolicitudHttp.Crear("GET", "/.env"));
            Check("estatico: GET /.env en la app → 404 sin el secreto", r2.Estado == 404 && !r2.Cuerpo.Contains("supersecreta"), r2.ToString());
            var r3 = app.Despachar(SolicitudHttp.Crear("GET", "/"));
            Check("estatico: «/» sin ruta → index.html de publico/", r3.Estado == 200 && r3.Cuerpo.Contains("Portada"), r3.ToString());
        }

        if (!Activa("servidor")) return;
        // ── servidor real ──
        using var srv = new ServidorForja(raiz, ct => new NexoHost { RaizSandbox = raiz, Cancelacion = ct });
        srv.Iniciar();
        Check("servidor: escucha en 127.0.0.1 en un puerto libre", srv.Activo && srv.Puerto > 0 && srv.Url == $"http://127.0.0.1:{srv.Puerto}/", srv.Url);
        var atendidas = new List<string>();
        srv.Atendida += (q, r) => { lock (atendidas) atendidas.Add($"{q.Metodo} {q.Ruta} {r.Estado}"); };
        using var http = new HttpClient { BaseAddress = new Uri(srv.Url), Timeout = TimeSpan.FromSeconds(20) };

        var g = http.GetAsync("hola?n=%3Cb%3EAna").Result;
        var gTxt = g.Content.ReadAsStringAsync().Result;
        Check("servidor: GET de una vista con HTML escapado y charset",
            g.StatusCode == HttpStatusCode.OK && gTxt == "<p>Hola, &lt;b&gt;Ana</p>" && g.Content.Headers.ContentType?.ToString() == "text/html; charset=utf-8", g + "\n" + gTxt);
        var post = new HttpRequestMessage(HttpMethod.Post, "eco") { Content = new StringContent("{\"importe\": 25.5, \"nota\": \"ñ\"}", Encoding.UTF8, "application/json") };
        post.Headers.Add("X-Rol", "admin");
        var p = http.SendAsync(post).Result;
        var pTxt = p.Content.ReadAsStringAsync().Result;
        Check("servidor: POST JSON llega como cuerpo y cabeceras", p.StatusCode == HttpStatusCode.OK && pTxt.Contains("\"importe\":25.5") && pTxt.Contains("\"nota\":\"ñ\"") && pTxt.Contains("\"rol\":\"admin\""), pTxt);
        var f = http.PostAsync("eco", new FormUrlEncodedContent(new Dictionary<string, string> { ["usuario"] = "ana pérez", ["clave"] = "a&b" })).Result;
        var fTxt = f.Content.ReadAsStringAsync().Result;
        Check("servidor: POST de formulario", fTxt.Contains("\"usuario\":\"ana pérez\"") && fTxt.Contains("\"clave\":\"a&b\""), fTxt);
        var e = http.GetAsync(".env").Result;
        Check("servidor: GET /.env → 404 y sin el secreto", e.StatusCode == HttpStatusCode.NotFound && !e.Content.ReadAsStringAsync().Result.Contains("supersecreta"));
        var ec = http.GetAsync("%2e%2e/.env").Result;
        Check("servidor: GET /%2e%2e/.env → 404", ec.StatusCode == HttpStatusCode.NotFound);
        var img = http.GetAsync("logo.png").Result;
        var bytes = img.Content.ReadAsByteArrayAsync().Result;
        Check("servidor: imagen binaria", img.Content.Headers.ContentType?.MediaType == "image/png" && bytes.Length == 12 && bytes[11] == 255);
        var head = http.SendAsync(new HttpRequestMessage(HttpMethod.Head, "css/app.css")).Result;
        Check("servidor: HEAD sin cuerpo pero con su longitud", head.StatusCode == HttpStatusCode.OK && head.Content.Headers.ContentLength == 21, head.ToString());
        var roto = new HttpRequestMessage(HttpMethod.Get, "roto");
        roto.Headers.Accept.ParseAdd("text/html");
        var rr = http.SendAsync(roto).Result;
        var rrTxt = rr.Content.ReadAsStringAsync().Result;
        Check("servidor: un error 500 se ve en una página de desarrollo con archivo y línea",
            rr.StatusCode == HttpStatusCode.InternalServerError && rrTxt.Contains("<h1>500") && rrTxt.Contains("rutas/web.nx:3") && rrTxt.Contains("vistas/no_existe.html"), rrTxt);
        var rj = http.GetAsync("roto").Result;
        Check("servidor: el mismo error pedido como API sigue siendo JSON", rj.Content.Headers.ContentType?.MediaType == "application/json");
        var cab = http.GetAsync("cabecera").Result;
        Check("servidor: una cabecera con saltos de línea no inyecta otra", !cab.Headers.Contains("Set-Cookie") && cab.Headers.TryGetValues("X-Mala", out var xm) && !xm.First().Contains('\n'));

        // varias peticiones a la vez: el intérprete las atiende de una en una y todas responden bien
        var tareas = Enumerable.Range(0, 12).Select(i => http.GetAsync($"hola?n=p{i}")).ToArray();
        try { Task.WaitAll(tareas); } catch { }
        Check("servidor: 12 peticiones simultáneas responden bien",
            tareas.Select((t, i) => t.IsCompletedSuccessfully && t.Result.Content.ReadAsStringAsync().Result == $"<p>Hola, p{i}</p>").All(x => x));

        // a mano por TCP: keep-alive (dos peticiones en la misma conexión) y Host ajeno (DNS rebinding)
        string Crudo(string texto)
        {
            using var c = new TcpClient();
            c.Connect(IPAddress.Loopback, srv.Puerto);
            var s = c.GetStream();
            s.ReadTimeout = 5000;
            var b = Encoding.ASCII.GetBytes(texto);
            s.Write(b);
            var ms = new MemoryStream();
            var buf = new byte[4096];
            try { int n; while ((n = s.Read(buf)) > 0) ms.Write(buf, 0, n); } catch (IOException) { }
            return Encoding.UTF8.GetString(ms.ToArray());
        }
        var dos = Crudo($"GET /hola?n=uno HTTP/1.1\r\nHost: 127.0.0.1:{srv.Puerto}\r\n\r\nGET /hola?n=dos HTTP/1.1\r\nHost: localhost:{srv.Puerto}\r\nConnection: close\r\n\r\n");
        Check("servidor: keep-alive, dos peticiones en una conexión", dos.Contains("Hola, uno") && dos.Contains("Hola, dos") && dos.Contains("Connection: close"), dos);
        var ajeno = Crudo($"GET /hola HTTP/1.1\r\nHost: banco-falso.com\r\nConnection: close\r\n\r\n");
        Check("servidor: Host ajeno → 421 (protección contra DNS rebinding)", ajeno.StartsWith("HTTP/1.1 421"), ajeno);
        var basura = Crudo("ESTO NO ES HTTP\r\n\r\n");
        Check("servidor: una petición mal formada → 400", basura.StartsWith("HTTP/1.1 400"), basura);
        var grande = Crudo($"POST /eco HTTP/1.1\r\nHost: 127.0.0.1\r\nContent-Length: 99999999\r\n\r\n");
        Check("servidor: un cuerpo de más de 1 MB → 413", grande.StartsWith("HTTP/1.1 413"), grande);

        // recargar: el cambio de una ruta se ve en la siguiente petición
        Escribir(raiz, "rutas/web.nx", "Ruta.get(\"/hola\", fn(req) => respuesta.texto(\"recargada\"));\n");
        srv.Recargar();
        Check("servidor: Recargar aplica los cambios del código", http.GetStringAsync("hola").Result == "recargada");
        Check("servidor: avisa de cada petición atendida", atendidas.Count >= 20, atendidas.Count.ToString());

        srv.Detener();
        var parado = false;
        try { new HttpClient { Timeout = TimeSpan.FromSeconds(3) }.GetAsync(srv.Url).Wait(); }
        catch { parado = true; }
        Check("servidor: al detenerlo deja de escuchar", parado && !srv.Activo);
    }

    private static void ConsolaPruebas()
    {
        Seccion("Forja: consola de peticiones (GET /ruta, POST {json}, -H, curl)");
        if (!Activa("consola")) return;
        OrdenPeticion? O(string l) => ConsolaPeticiones.Interpretar(l, out _);
        string? Err(string l) { ConsolaPeticiones.Interpretar(l, out var e); return e; }

        var a = O("GET /clientes?pagina=2")?.Solicitud();
        Check("consola: GET con query", a is { Metodo: "GET", Ruta: "/clientes" } && a.Query["pagina"] == "2");
        var b = O("POST /clientes {\"nombre\": \"Ana Pérez\", \"vip\": true} -H \"X-Rol: admin\"")?.Solicitud();
        Check("consola: POST con JSON sin comillas y cabecera",
            b is { Metodo: "POST" } && b.Cabeceras["X-Rol"] == "admin" && b.Cabeceras["Content-Type"] == "application/json"
            && b.Cuerpo["nombre"] is System.Text.Json.JsonElement n && n.GetString() == "Ana Pérez" && b.Cuerpo["vip"] is System.Text.Json.JsonElement v && v.GetBoolean(), b?.ToString() ?? "null");
        var c = O("curl -X POST http://127.0.0.1:8123/login -d 'usuario=ana&clave=1 2' -H 'X-Trace: 1'")?.Solicitud();
        Check("consola: curl con formulario y URL completa",
            c is { Metodo: "POST", Ruta: "/login" } && c.Cuerpo["usuario"] as string == "ana" && c.Cuerpo["clave"] as string == "1 2" && c.Cabeceras["X-Trace"] == "1");
        var d = O("curl http://localhost:80/x -d '{\"a\": [1, 2]}'");
        Check("consola: curl con -d pasa a POST y detecta JSON entre comillas",
            d?.Peticion is { Metodo: "POST" } dp && dp.Cabeceras["Content-Type"] == "application/json" && d.Solicitud().Ruta == "/x");
        var e = O("curl --json {\"importe\": 10} /transferir --ip 10.0.0.66");
        Check("consola: --json y --ip", e is { Ip: "10.0.0.66" } && e.Peticion.Metodo == "POST" && e.Peticion.Cabeceras["Accept"] == "application/json");
        Check("consola: DELETE", O("delete /clientes/3")?.Peticion.Metodo == "DELETE");
        Check("consola: método desconocido", Err("BORRAR /x")?.Contains("no es un método") == true);
        Check("consola: JSON roto", Err("POST /x {\"a\": }")?.Contains("JSON") == true);
        Check("consola: cabecera sin dos puntos", Err("GET /x -H \"Malformada\"")?.Contains("Cabecera no válida") == true);
        Check("consola: comilla sin cerrar", Err("GET /x -H \"X: 1")?.Contains("comillas") == true);
        Check("consola: no sale de 127.0.0.1", Err("curl http://banco-real.com/robar")?.Contains("127.0.0.1") == true);
        Check("consola: falta la ruta", Err("GET")?.Contains("Falta la ruta") == true);
        Check("consola: reconoce peticiones", ConsolaPeticiones.EsPeticion("curl /x") && ConsolaPeticiones.EsPeticion("post /x") && !ConsolaPeticiones.EsPeticion("forja migrar"));

        // contra una app de verdad y formateado
        var raiz = ProyectoWeb();
        using var srv = new ServidorForja(raiz, ct => new NexoHost { RaizSandbox = raiz, Cancelacion = ct });
        var orden = O("POST /eco {\"x\": 1} -H \"X-Rol: admin\"")!;
        var req = orden.Solicitud();
        var r = srv.Atender(req);
        var lineas = ConsolaPeticiones.Formatear(req, r);
        Check("consola: formatea estado, tiempo, SQL y JSON con sangría",
            lineas[0].Texto.StartsWith("HTTP 200 OK · ") && lineas[0].Texto.Contains(" SQL") && lineas[0].Estilo == "exito"
            && lineas.Any(l => l.Texto.Contains("\"rol\": \"admin\"")) && lineas.Any(l => l.Texto == "  Content-Type: application/json"),
            string.Join("\n", lineas.Select(l => l.Texto)));
        var r404 = srv.Atender(O("GET /nada")!.Solicitud());
        Check("consola: 404 en color de aviso", ConsolaPeticiones.Formatear(SolicitudHttp.Crear("GET", "/nada"), r404)[0].Estilo == "pista");
        var rImg = srv.Atender(O("GET /logo.png")!.Solicitud());
        Check("consola: un binario no se vuelca", ConsolaPeticiones.Formatear(SolicitudHttp.Crear("GET", "/logo.png"), rImg).Any(l => l.Texto == "(binario: 12 bytes)"));
    }

    private static void PaginaPruebas()
    {
        Seccion("Objetivo «pagina»: HTML, selectores y textos");
        if (!Activa("pagina")) return;
        const string html = """
            <!DOCTYPE html>
            <html><head><title>Clientes · BANCOMAX</title><style>.x{color:red}</style></head>
            <body>
              <!-- <p class="oculto">comentado</p> -->
              <h1 id="titulo">Clientes</h1>
              <table id="clientes" class="tabla datos">
                <tr class="cab"><th>Nombre</th><th>Saldo</th></tr>
                <tr class="fila"><td>Ana Ruiz</td><td>1.234,50 €</td>
                <tr class="fila moroso"><td>Luis &amp; Cía</td><td>-20,00 €</td></tr>
              </table>
              <ul><li>uno<li>dos</ul>
              <form action="/login"><input name="usuario"><input type=password name=clave><br></form>
              <script>if (a < b) { document.write("<p>falso</p>"); }</script>
              <p>Buscado: &lt;script&gt;alert(1)&lt;/script&gt;</p>
            </body></html>
            """;
        var doc = HtmlSimple.Analizar(html);
        int N(string sel) => HtmlSimple.Seleccionar(doc, sel).Count;
        Check("pagina: etiqueta, #id y .clase", N("h1") == 1 && N("#titulo") == 1 && N(".fila") == 2 && N("tr.fila.moroso") == 1 && N("table.tabla.datos") == 1);
        Check("pagina: descendiente e hijo directo", N("table#clientes tr") == 3 && N("table > tr") == 3 && N("body > tr") == 0 && N("#clientes td") == 4);
        Check("pagina: atributos", N("input[name=clave]") == 1 && N("input[type=password]") == 1 && N("form[action='/login'] input") == 2 && N("[name]") == 2);
        Check("pagina: etiquetas sin cerrar (tr, li) como un navegador", N("ul > li") == 2 && N("tr.fila td") == 4);
        Check("pagina: ni comentarios ni el texto de <script> son elementos", N("p.oculto") == 0 && N("p") == 1);
        Check("pagina: varias alternativas con coma", N("h1, ul") == 2);
        var sinCerrar = HtmlSimple.Analizar("<table><tr><td>a<td>b<tr><td>c</table><ul><li>x<ul><li>y</ul><li>z</ul>");
        Check("pagina: <tr> y <td> sin cerrar, y listas anidadas", HtmlSimple.Seleccionar(sinCerrar, "table > tr").Count == 2
            && HtmlSimple.Seleccionar(sinCerrar, "tr > td").Count == 3 && HtmlSimple.Seleccionar(sinCerrar, "ul > li").Count == 3
            && HtmlSimple.Seleccionar(sinCerrar, "li li").Count == 1);
        var fila = HtmlSimple.Seleccionar(doc, "tr.moroso")[0];
        Check("pagina: el texto decodifica entidades y compacta espacios", fila.Texto == "Luis & Cía -20,00 €", fila.Texto);
        var malo = false;
        try { HtmlSimple.Seleccionar(doc, "tr:nth-child(2)"); } catch (FormatException) { malo = true; }
        Check("pagina: un selector no admitido se explica", malo);

        RespuestaHttp R(int estado = 200) => new() { Estado = estado, TipoContenido = "text/html", Cuerpo = html };
        MissionObjective O(string json) => System.Text.Json.JsonSerializer.Deserialize<MissionObjective>(json,
            new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower, PropertyNameCaseInsensitive = true })!;
        var o1 = O("""{"tipo": "pagina", "peticion": {"ruta": "/clientes"}, "contiene": ["<h1 id=\"titulo\">Clientes</h1>", "&lt;script&gt;"], "no_contiene": ["<script>alert"], "selector": "tr.fila", "cantidad": 2, "texto": "ana ruiz"}""");
        Check("pagina: se lee del JSON de la misión", o1.EsPagina && o1.EsPeticion && !o1.EsHttp && o1.Contiene.Count == 2 && o1.NoContiene.Count == 1 && o1.Cantidad == 2 && o1.Texto == "ana ruiz" && o1.Peticion?.Ruta == "/clientes");
        Check("pagina: objetivo cumplido", ObjetivoPagina.Evaluar(o1, R(), out var d1), d1);
        Check("pagina: estado distinto", !ObjetivoPagina.Evaluar(o1, R(500), out var d2) && d2.Contains("500"), d2);
        var o3 = O("""{"tipo": "pagina", "no_contiene": ["<script>"]}""");
        Check("pagina: el <script> de verdad de la página cuenta (sin normalizar)", !ObjetivoPagina.Evaluar(o3, R(), out var d3) && d3.Contains("<script>"), d3);
        var o4 = O("""{"tipo": "pagina", "contiene": ["<script>alert(1)"]}""");
        Check("pagina: lo escapado no cuenta como el texto crudo", !ObjetivoPagina.Evaluar(o4, R(), out _));
        Check("pagina: mínimo", ObjetivoPagina.Evaluar(O("""{"tipo": "pagina", "selector": "td", "minimo": 4}"""), R(), out _)
            && !ObjetivoPagina.Evaluar(O("""{"tipo": "pagina", "selector": "td", "minimo": 5}"""), R(), out _));
        Check("pagina: selector sin coincidencias", !ObjetivoPagina.Evaluar(O("""{"tipo": "pagina", "selector": "table#otra"}"""), R(), out var d5) && d5.Contains("table#otra"), d5);
        Check("pagina: sin respuesta", !ObjetivoPagina.Evaluar(o1, null, out _));
    }
}
