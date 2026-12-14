// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SQLQuest.Services.Nexo;

/// <summary>Ruta registrada en una app Forja (para mostrarla en el juego).</summary>
public sealed record ForjaRuta(string Metodo, string Patron, string Accion);

internal sealed class MwDef
{
    public string? Integrado;          // "limite" | "cache"
    public NxClase? Clase;             // middleware de usuario
    public List<object?> Args = new();
    public string Ambito = "global";
}

internal sealed class RutaDef
{
    public string Metodo = "GET";
    public string Patron = "/";
    public object Accion = null!;      // "Ctrl@metodo" o función
    public Regex Regex = null!;
    public List<string> Params = new();
    public List<MwDef> Middlewares = new();
}

internal sealed class ForjaEstado
{
    public readonly List<RutaDef> Rutas = new();
    public readonly List<MwDef> Globales = new();
}

/// <summary>
/// Una aplicación del framework Forja cargada desde una carpeta con estructura tipo Laravel:
/// config/db.nx, app/modelos, app/controladores, app/middleware, app/comandos, rutas/web.nx, migraciones, semillas.
/// </summary>
public sealed class ForjaApp : IDisposable
{
    private readonly Interprete _it;
    private readonly string _raiz;

    /// <summary>Errores al cargar la app (sintaxis, desbloqueos, config...). Si hay alguno, la app no atiende solicitudes.</summary>
    public List<NexoErrorInfo> ErroresCarga { get; } = new();
    /// <summary>true si la app cargó sin errores.</summary>
    public bool Valida => ErroresCarga.Count == 0;
    /// <summary>Salida producida durante la carga.</summary>
    public string SalidaCarga { get; private set; } = "";
    /// <summary>Todo el SQL ejecutado desde que se cargó la app.</summary>
    public IReadOnlyList<string> SqlEjecutado => _it.SqlEjecutado;

    /// <summary>Rutas registradas en rutas/*.nx.</summary>
    public IReadOnlyList<ForjaRuta> Rutas => Forja.Estado(_it).Rutas
        .Select(r => new ForjaRuta(r.Metodo, r.Patron, r.Accion as string ?? "<función>")).ToList();

    /// <summary>Firmas de los comandos disponibles (app/comandos).</summary>
    public IReadOnlyList<string> Comandos => BuscarClases().Where(c => c.TryEstatico("firma", out var f) && f is string)
        .Select(c => (string)c.Estaticos["firma"]!).OrderBy(x => x).ToList();

    private ForjaApp(Interprete it, string raiz) { _it = it; _raiz = raiz; }

    /// <summary>Carga una app Forja desde <paramref name="raiz"/>. Nunca lanza: los problemas quedan en <see cref="ErroresCarga"/>.</summary>
    public static ForjaApp Cargar(string raiz, NexoHost host)
    {
        var it = new Interprete(host, raiz);
        var app = new ForjaApp(it, raiz);
        if (host.Permitidos != null && !host.Permitidos.Contains("forja"))
        {
            app.ErroresCarga.Add(new NexoErrorInfo { Tipo = "ErrorBloqueo", Mensaje = NexoCaracteristicas.MensajeBloqueo("forja"), Archivo = "", Linea = 0 });
            return app;
        }
        var res = Nexo.Correr(it, i => app.CargarInterno(i), liberar: false, permitidos: host.Permitidos);
        app.SalidaCarga = res.Salida;
        app.ErroresCarga.AddRange(res.Errores);
        return app;
    }

    private IEnumerable<string> Archivos(string carpeta)
    {
        var dir = Path.Combine(_raiz, carpeta);
        if (!Directory.Exists(dir)) return Enumerable.Empty<string>();
        return Directory.GetFiles(dir, "*.nx", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(_raiz, f).Replace('\\', '/'))
            .OrderBy(f => f, StringComparer.Ordinal);
    }

    private void CargarInterno(Interprete it)
    {
        var permitidos = it.Host.Permitidos;
        bool P(string id) => permitidos == null || permitidos.Contains(id);
        var forja = it.ModuloStd("forja");
        it.Inyectados["Ruta"] = forja.Miembros["Ruta"];
        it.Inyectados["respuesta"] = forja.Miembros["respuesta"];
        it.Inyectados["Comando"] = forja.Miembros["Comando"];
        it.Inyectados["Controlador"] = forja.Miembros["Controlador"];
        if (P("orm"))
        {
            var orm = it.ModuloStd("orm");
            it.Inyectados["Modelo"] = orm.Miembros["Modelo"];
            it.Inyectados["Campo"] = orm.Miembros["Campo"];
        }
        // config
        if (File.Exists(Path.Combine(_raiz, "config/db.nx")))
        {
            var cfg = it.CargarArchivo("config/db.nx");
            if (!cfg.TryObtener("CONEXION", out var url) || url is not string u)
                throw it.Error("ErrorNombre", "config/db.nx debe definir: const CONEXION = \"sqlite://banco.db\";");
            var cx = u.Contains("://") ? ModuloDb.Abrir(it, u, "config") : ModuloDb.DeValor(it.LlamarMetodo(it.ModuloStd("db"), "nombrada", new List<object?> { u }, null))!;
            Orm.Estado(it).Conexion = cx;
        }
        foreach (var f in Archivos("config")) if (f != "config/db.nx") it.CargarArchivo(f);
        foreach (var f in Archivos("app")) it.CargarArchivo(f);
        foreach (var f in Archivos("rutas")) it.CargarArchivo(f);
    }

    private List<NxClase> BuscarClases()
    {
        var l = new List<NxClase>();
        foreach (var m in _it.ModulosArchivo.Values)
            if (m.Env != null)
                foreach (var kv in m.Env.Locales)
                    if (kv.Value.Valor is NxClase c && !c.EsInterfaz && !l.Contains(c)) l.Add(c);
        return l;
    }

    private NxClase? Clase(string nombre) => BuscarClases().FirstOrDefault(c => c.Nombre == nombre);

    private NexoResultado ConConexion(Action<Interprete, ConexionNx> accion)
    {
        if (!Valida) return new NexoResultado { Errores = new(ErroresCarga) };
        _it.Salida = new StringBuilder();
        return Nexo.Correr(_it, i =>
        {
            var cx = Orm.Estado(i).Conexion ?? throw i.Error("ErrorDB", "La app no tiene conexión: revisa config/db.nx.");
            accion(i, cx);
        }, liberar: false, permitidos: _it.Host.Permitidos);
    }

    /// <summary>Ejecuta las migraciones pendientes de migraciones/*.nx (en orden de nombre) y las registra en la tabla «migraciones».</summary>
    public NexoResultado Migrar() => ConConexion((it, cx) =>
    {
        var d = cx.Dialecto;
        var idCol = Orm.ColumnaSql(it, "id", new CampoDef { Tipo = "entero", Pk = true, Auto = true }, d);
        ModuloDb.Ejecutar(it, cx, $"CREATE TABLE IF NOT EXISTS migraciones ({idCol}, nombre {Orm.TipoSql("texto", d)} NOT NULL UNIQUE, ejecutada_en {Orm.TipoSql("texto", d)})", null, ModuloDb.Modo.Ejecutar);
        var hechas = ((NxLista)ModuloDb.Ejecutar(it, cx, "SELECT nombre FROM migraciones", null, ModuloDb.Modo.Filas)!)
            .Items.Select(f => it.ATexto(((NxDict)f!)["nombre"])).ToHashSet();
        int n = 0;
        foreach (var f in Archivos("migraciones"))
        {
            var nombre = Path.GetFileNameWithoutExtension(f);
            if (hechas.Contains(nombre)) continue;
            var mod = it.CargarArchivo(f);
            var esquema = Forja.NuevoEsquema(it, cx);
            bool alguna = false;
            if (mod.Env != null)
            {
                foreach (var kv in mod.Env.Locales.ToList())
                {
                    if (kv.Value.Valor is NxClase c && c.BuscarMetodo("subir") is { } sub && sub.Fn is NxFuncion)
                    {
                        var inst = it.Instanciar(c, new List<object?>(), null);
                        it.Llamar(sub.Fn, new List<object?> { esquema }, null, inst);
                        alguna = true;
                    }
                    else if (kv.Key == "subir" && kv.Value.Valor is NxFuncion fn)
                    {
                        it.Llamar(fn, new List<object?> { esquema });
                        alguna = true;
                    }
                }
            }
            if (!alguna) throw it.Error("ErrorNombre", $"La migración {f} no define ninguna clase con «fn subir(self, esquema)».");
            ModuloDb.Ejecutar(it, cx, "INSERT INTO migraciones (nombre, ejecutada_en) VALUES (?, ?)",
                new NxLista(new List<object?> { nombre, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) }), ModuloDb.Modo.Ejecutar);
            it.Escribir($"Migrado: {nombre}\n");
            n++;
        }
        if (n == 0) it.Escribir("Nada que migrar.\n");
    });

    /// <summary>Ejecuta los sembradores de semillas/*.nx (función <c>ejecutar()</c> o clases con <c>fn ejecutar(self)</c>).</summary>
    public NexoResultado Sembrar() => ConConexion((it, _) =>
    {
        foreach (var f in Archivos("semillas"))
        {
            var mod = it.CargarArchivo(f);
            bool alguna = false;
            if (mod.Env?.BuscarLocal("ejecutar")?.Valor is NxFuncion fn)
            {
                it.Llamar(fn, new List<object?>());
                alguna = true;
            }
            else if (mod.Env != null)
            {
                foreach (var kv in mod.Env.Locales.ToList())
                    if (kv.Value.Valor is NxClase c && c.BuscarMetodo("ejecutar") is { Fn: NxFuncion } m)
                    {
                        it.Llamar(m.Fn, new List<object?>(), null, it.Instanciar(c, new List<object?>(), null));
                        alguna = true;
                    }
            }
            if (!alguna) throw it.Error("ErrorNombre", $"El sembrador {f} no define «fn ejecutar()».");
            it.Escribir($"Sembrado: {Path.GetFileNameWithoutExtension(f)}\n");
        }
    });

    /// <summary>Ejecuta un comando de consola (app/comandos) por su firma, p. ej. "cuentas:informe".</summary>
    public NexoResultado EjecutarComando(string firma, IEnumerable<string>? args = null)
    {
        if (!Valida) return new NexoResultado { Errores = new(ErroresCarga) };
        _it.Salida = new StringBuilder();
        return Nexo.Correr(_it, it =>
        {
            var c = BuscarClases().FirstOrDefault(x => x.TryEstatico("firma", out var f) && f is string s && s == firma)
                ?? throw it.Error("ErrorNombre", $"No existe el comando «{firma}». Disponibles: {string.Join(", ", Comandos)}.");
            var inst = it.Instanciar(c, new List<object?>(), null);
            var lista = new NxLista((args ?? Enumerable.Empty<string>()).Select(a => (object?)a));
            it.LlamarMetodo(inst, "manejar", new List<object?> { lista }, null);
        }, liberar: false, permitidos: _it.Host.Permitidos);
    }

    /// <summary>Atiende una solicitud HTTP simulada: enruta, ejecuta los middlewares y el controlador.</summary>
    public RespuestaHttp Despachar(SolicitudHttp req)
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var r = DespacharSinMedir(req);
        r.Duracion = reloj.Elapsed;
        return r;
    }

    private RespuestaHttp DespacharSinMedir(SolicitudHttp req)
    {
        // publico/: los archivos estáticos se sirven antes que las rutas (como haría el servidor web), aunque la app no cargue
        if (Estaticos.Servir(_raiz, req) is { } estatico) return estatico;
        if (!Valida)
            return new RespuestaHttp { Estado = 500, Cuerpo = "{\"error\":\"La aplicación no cargó\"}", TipoContenido = "application/json", Errores = new(ErroresCarga) };
        _it.Salida = new StringBuilder();
        RespuestaHttp? salida = null;
        var res = Nexo.Correr(_it, it => salida = DespacharInterno(it, req), liberar: false, permitidos: _it.Host.Permitidos);
        if (salida == null)
        {
            var e = res.Errores.FirstOrDefault();
            salida = new RespuestaHttp
            {
                Estado = 500, TipoContenido = "application/json",
                Cuerpo = Stdlib.AJson(_it, NxDict.De(new Dictionary<string, object?> { ["error"] = "Error interno del servidor", ["detalle"] = e == null ? "" : $"{e.Tipo}: {e.Mensaje}" })),
            };
            salida.Cabeceras["Content-Type"] = salida.TipoContenido;
        }
        salida.Errores.AddRange(res.Errores);
        salida.SqlEjecutado = res.SqlEjecutado;
        salida.Salida = res.Salida;
        return salida;
    }

    private RespuestaHttp DespacharInterno(Interprete it, SolicitudHttp req)
    {
        var est = Forja.Estado(it);
        var ruta = "/" + req.Ruta.Trim().Trim('/');
        var metodo = req.Metodo.ToUpperInvariant();
        if (metodo == "HEAD") metodo = "GET";
        RutaDef? encontrada = null;
        Match? m = null;
        bool otroMetodo = false;
        foreach (var r in est.Rutas)
        {
            var mm = r.Regex.Match(ruta);
            if (!mm.Success) continue;
            if (r.Metodo != metodo) { otroMetodo = true; continue; }
            encontrada = r; m = mm;
            break;
        }
        if (encontrada == null)
        {
            // sin ruta para «/» o para una carpeta: su index.html de publico/, si existe
            if (!otroMetodo && Estaticos.Servir(_raiz, req, indice: true) is { } indice) return indice;
            var err = new NxDict();
            err.Items["error"] = otroMetodo ? $"Método {metodo} no permitido en {ruta}" : $"Ruta no encontrada: {metodo} {ruta}";
            return ModuloHttp.ACSharp(it, ModuloHttp.NuevaRespuesta(it, Stdlib.AJson(it, err), otroMetodo ? 405 : 404, "application/json"));
        }
        var ps = new NxDict();
        foreach (var p in encontrada.Params)
        {
            var v = Uri.UnescapeDataString(m!.Groups[p].Value);
            ps.Items[p] = long.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : v;
        }
        var reqObj = ModuloHttp.DesdeCSharp(it, req, ps);
        var cadena = est.Globales.Concat(encontrada.Middlewares).ToList();
        NxInstancia resp;
        try
        {
            resp = Paso(it, cadena, 0, reqObj, encontrada, ps);
        }
        catch (NexoError e) when (e.Valor.Clase.EsSubclaseDe(it.ClasesError["ErrorHttp"]))
        {
            var err = new NxDict();
            err.Items["error"] = e.Mensaje;
            resp = ModuloHttp.NuevaRespuesta(it, Stdlib.AJson(it, err), e.Valor["estado"] is long l ? l : 500, "application/json");
        }
        return ModuloHttp.ACSharp(it, resp);
    }

    private NxInstancia Paso(Interprete it, List<MwDef> cadena, int i, NxInstancia req, RutaDef ruta, NxDict ps)
    {
        if (i >= cadena.Count) return ModuloHttp.Normalizar(it, LlamarAccion(it, ruta, req, ps));
        var mw = cadena[i];
        NxInstancia Siguiente(NxInstancia r) => Paso(it, cadena, i + 1, r, ruta, ps);
        if (mw.Integrado == "limite") return Forja.Limite(it, mw, req, Siguiente);
        if (mw.Integrado == "cache") return Forja.Cache(it, mw, req, Siguiente);
        var inst = it.Instanciar(mw.Clase!, mw.Args, null);
        var sig = new NxNativa("siguiente", (it2, _, a) => Siguiente(a[0] as NxInstancia ?? req));
        return ModuloHttp.Normalizar(it, it.LlamarMetodo(inst, "manejar", new List<object?> { req, sig }, null));
    }

    private object? LlamarAccion(Interprete it, RutaDef ruta, NxInstancia req, NxDict ps)
    {
        if (ruta.Accion is string s)
        {
            var partes = s.Split('@');
            if (partes.Length != 2) throw it.Error("ErrorValor", $"Acción de ruta no válida «{s}»: usa \"Controlador@metodo\".");
            var cls = Clase(partes[0]) ?? throw it.Error("ErrorNombre", $"No existe el controlador «{partes[0]}» (búscalo en app/controladores).");
            var inst = it.Instanciar(cls, new List<object?>(), null);
            var met = cls.BuscarMetodo(partes[1]) ?? throw it.Error("ErrorAtributo", $"El controlador {partes[0]} no tiene el método «{partes[1]}».");
            var args = new List<object?> { req };
            if (Interprete.Aridad(met.Fn) > 1) args.AddRange(ps.Items.Values.Take(Interprete.Aridad(met.Fn) - 1));
            return it.Llamar(met.Fn, args, null, inst);
        }
        var aridad = Interprete.Aridad(ruta.Accion);
        var a2 = new List<object?>();
        if (aridad != 0) a2.Add(req);
        if (aridad > 1) a2.AddRange(ps.Items.Values.Take(aridad - 1));
        return it.Llamar(ruta.Accion, a2);
    }

    public void Dispose() => _it.Liberar();
}

/// <summary>Módulo <c>forja</c> (lado Nexo): Ruta, respuesta, Comando, Controlador, Middleware.</summary>
internal static class Forja
{
    public static ForjaEstado Estado(Interprete it)
    {
        if (it.Estado.TryGetValue("forja", out var o)) return (ForjaEstado)o;
        var e = new ForjaEstado();
        it.Estado["forja"] = e;
        return e;
    }

    public static NxModulo CrearModulo(Interprete it)
    {
        var m = new NxModulo("forja");
        m.Miembros["Ruta"] = ClaseRuta(it);
        m.Miembros["respuesta"] = ModuloHttp.Ayudante(it);
        m.Miembros["Solicitud"] = ModuloHttp.ClaseSolicitud(it);
        m.Miembros["Respuesta"] = ModuloHttp.ClaseRespuesta(it);
        m.Miembros["Comando"] = ClaseComando(it);
        m.Miembros["Controlador"] = it.ClaseNativa("Controlador");
        m.Miembros["Middleware"] = it.ClaseNativa("Middleware");
        return m;
    }

    private static MwDef CrearMw(Interprete it, Args a, int desde, string ambito)
    {
        var x = a.Any(desde, "middleware");
        var mw = new MwDef { Args = a.P.Skip(desde + 1).ToList(), Ambito = ambito };
        switch (x)
        {
            case "limite" or "cache": mw.Integrado = (string)x; break;
            case NxClase c: mw.Clase = c; break;
            case string s:
                {
                    // buscar la clase por nombre entre los archivos cargados (app/middleware...)
                    var cls = it.ModulosArchivo.Values.Select(md => md.Env?.BuscarLocal(s)?.Valor).OfType<NxClase>().FirstOrDefault();
                    if (cls == null)
                        throw it.Error("ErrorNombre", $"Middleware desconocido «{s}». Los integrados son \"limite\" y \"cache\"; para uno propio pasa la clase: Ruta.middleware(MiMiddleware).");
                    mw.Clase = cls;
                    break;
                }
            default: throw it.Error("ErrorTipo", "middleware(): pasa \"limite\", \"cache\" o una clase con fn manejar(self, req, siguiente).");
        }
        if (mw.Clase != null && mw.Clase.BuscarMetodo("manejar") == null)
            throw it.Error("ErrorTipo", $"El middleware {mw.Clase.Nombre} debe definir fn manejar(self, req, siguiente).");
        return mw;
    }

    private static NxClase ClaseRuta(Interprete it)
    {
        var c = it.ClaseNativa("Ruta", null, "Usa Ruta.get(...), Ruta.post(...) para registrar rutas.");
        var objRuta = it.ClaseNativa("RutaRegistrada", null, "Se crea con Ruta.get(...).");
        objRuta.Nativo("middleware", (it2, s, a) =>
        {
            var def = (RutaDef)((NxInstancia)s!).Nativo!;
            def.Middlewares.Add(CrearMw(it2, a, 0, def.Patron));
            return s;
        });
        foreach (var (nombre, verbo) in new[] { ("get", "GET"), ("post", "POST"), ("put", "PUT"), ("patch", "PATCH"), ("delete", "DELETE"), ("borrar", "DELETE") })
        {
            var v = verbo;
            c.Nativo(nombre, (it2, _, a) =>
            {
                var patron = "/" + a.Str(0, "ruta").Trim().Trim('/');
                var accion = a.Any(1, "accion");
                if (accion is not (string or NxFuncion or NxNativa or NxLigado))
                    throw it2.Error("ErrorTipo", "La acción de la ruta debe ser \"Controlador@metodo\" o una función.");
                var def = new RutaDef { Metodo = v, Patron = patron, Accion = accion! };
                var rx = new StringBuilder("^");
                foreach (Match mm in Regex.Matches(patron, @"\{(\w+)\}|[^{]+"))
                {
                    if (mm.Groups[1].Success) { def.Params.Add(mm.Groups[1].Value); rx.Append($"(?<{mm.Groups[1].Value}>[^/]+)"); }
                    else rx.Append(Regex.Escape(mm.Value));
                }
                rx.Append("/?$");
                def.Regex = new Regex(rx.ToString(), RegexOptions.IgnoreCase);
                Estado(it2).Rutas.Add(def);
                return it2.Nuevo(objRuta, def);
            }, estatico: true);
        }
        c.Nativo("middleware", (it2, _, a) =>
        {
            Estado(it2).Globales.Add(CrearMw(it2, a, 0, "global"));
            return null;
        }, estatico: true);
        c.Nativo("lista", (it2, _, _) => new NxLista(Estado(it2).Rutas.Select(r => (object?)$"{r.Metodo} {r.Patron}")), estatico: true);
        return c;
    }

    private static NxClase ClaseComando(Interprete it)
    {
        var c = it.ClaseNativa("Comando");
        c.Nativo("linea", (it2, _, a) => { it2.Escribir(it2.ATexto(a.Get(0, "texto", "")) + "\n"); return null; });
        c.Nativo("info", (it2, _, a) => { it2.Escribir(it2.ATexto(a.Get(0, "texto", "")) + "\n"); return null; });
        c.Nativo("error", (it2, _, a) => { it2.Escribir("ERROR: " + it2.ATexto(a.Get(0, "texto", "")) + "\n"); return null; });
        c.Nativo("tabla", (it2, _, a) =>
        {
            var cab = a.Lista(0, "cabeceras").Items.Select(it2.ATexto).ToList();
            var filas = a.Lista(1, "filas").Items.Select(f => f switch
            {
                NxLista l => l.Items.Select(it2.ATexto).ToList(),
                NxDict d => cab.Select(h => d.Items.TryGetValue(h, out var v) ? it2.ATexto(v) : "").ToList(),
                NxInstancia inst => cab.Select(h => it2.ATexto(inst[h])).ToList(),
                _ => new List<string> { it2.ATexto(f) },
            }).ToList();
            var anchos = cab.Select((h, i) => Math.Max(h.Length, filas.Count == 0 ? 0 : filas.Max(f => i < f.Count ? f[i].Length : 0))).ToList();
            string Sep() => "+" + string.Join("+", anchos.Select(w => new string('-', w + 2))) + "+\n";
            string Fila(List<string> f) => "|" + string.Join("|", anchos.Select((w, i) => " " + (i < f.Count ? f[i] : "").PadRight(w) + " ")) + "|\n";
            var sb = new StringBuilder(Sep()).Append(Fila(cab)).Append(Sep());
            foreach (var f in filas) sb.Append(Fila(f));
            sb.Append(Sep());
            it2.Escribir(sb.ToString());
            return null;
        });
        return c;
    }

    // ───────────────────────── esquema (migraciones) ─────────────────────────

    private sealed class TablaDef
    {
        public string Nombre = "";
        public readonly List<(string Nombre, CampoDef Def)> Columnas = new();
    }

    public static NxInstancia NuevoEsquema(Interprete it, ConexionNx cx)
    {
        if (!it.Estado.TryGetValue("forja.Esquema", out var o))
        {
            var ce = it.ClaseNativa("Esquema", null, "El esquema lo recibe fn subir(self, esquema).");
            var ct = it.ClaseNativa("Plano", null, "La tabla la recibe la función de esquema.crear(...).");
            var cc = it.ClaseNativa("Columna", null, "Las columnas se crean con t.texto(...), t.entero(...)...");
            ConexionNx C(object? s) => (ConexionNx)((NxInstancia)s!).Nativo!;
            string Id(Interprete i, string n) => Regex.IsMatch(n, @"^[A-Za-z_][A-Za-z0-9_]*$") ? n : throw i.Error("ErrorSeguridad", $"Nombre no válido: «{n}».");

            cc.Nativo("nulo", (_, s, _) => { ((CampoDef)((NxInstancia)s!).Nativo!).Nulo = true; return s; });
            cc.Nativo("unico", (_, s, _) => { ((CampoDef)((NxInstancia)s!).Nativo!).Unico = true; return s; });
            cc.Nativo("defecto", (_, s, a) => { var d = (CampoDef)((NxInstancia)s!).Nativo!; d.Defecto = a[0]; d.TieneDefecto = true; return s; });

            NxInstancia Col(Interprete i, object? t, string nombre, CampoDef d)
            {
                ((TablaDef)((NxInstancia)t!).Nativo!).Columnas.Add((Id(i, nombre), d));
                return i.Nuevo(cc, d);
            }
            ct.Nativo("id", (i, t, a) => Col(i, t, a.StrOpt(0, "nombre", "id")!, new CampoDef { Tipo = "entero", Pk = true, Auto = true, Nulo = false }));
            foreach (var tipo in new[] { "entero", "texto", "decimal", "booleano", "fecha" })
            {
                var tp = tipo;
                ct.Nativo(tp, (i, t, a) => Col(i, t, a.Str(0, "nombre"), new CampoDef { Tipo = tp, Nulo = false }));
            }
            ct.Nativo("foranea", (i, t, a) => Col(i, t, a.Str(0, "nombre"), new CampoDef { Tipo = "entero", Nulo = false, Ref = Id(i, a.Str(1, "tabla")) }));
            ct.Nativo("marcas_tiempo", (i, t, _) =>
            {
                Col(i, t, "creado_en", new CampoDef { Tipo = "fecha", Nulo = true });
                Col(i, t, "actualizado_en", new CampoDef { Tipo = "fecha", Nulo = true });
                return null;
            });

            ce.Nativo("crear", (i, s, a) =>
            {
                var cx2 = C(s);
                var td = new TablaDef { Nombre = Id(i, a.Str(0, "tabla")) };
                i.Llamar(a.Fun(1, "definicion"), i.Nuevo(ct, td));
                if (td.Columnas.Count == 0) throw i.Error("ErrorValor", $"La tabla «{td.Nombre}» no tiene columnas.");
                var cols = td.Columnas.Select(c => "    " + Orm.ColumnaSql(i, c.Nombre, c.Def, cx2.Dialecto));
                ModuloDb.Ejecutar(i, cx2, $"CREATE TABLE {td.Nombre} (\n{string.Join(",\n", cols)}\n)", null, ModuloDb.Modo.Ejecutar);
                return null;
            });
            ce.Nativo("eliminar", (i, s, a) => ModuloDb.Ejecutar(i, C(s), $"DROP TABLE IF EXISTS {Id(i, a.Str(0, "tabla"))}", null, ModuloDb.Modo.Ejecutar));
            ce.Nativo("existe", (i, s, a) => ModuloDb.Tablas(i, C(s)).Items.Any(x => Ops.Iguales(x, a.Str(0, "tabla"))));
            ce.Nativo("sql", (i, s, a) => ModuloDb.Ejecutar(i, C(s), a.Str(0, "sql"), a.Get(1, "parametros"), ModuloDb.Modo.Ejecutar));
            it.Estado["forja.Esquema"] = o = ce;
        }
        return it.Nuevo((NxClase)o, cx);
    }

    // ───────────────────────── middlewares integrados ─────────────────────────

    private static long ArgInt(MwDef mw, int i, long def) => i < mw.Args.Count && mw.Args[i] is long l ? l : def;

    /// <summary>Limita el número de solicitudes por IP en una ventana de tiempo (contador en Redis).</summary>
    public static NxInstancia Limite(Interprete it, MwDef mw, NxInstancia req, Func<NxInstancia, NxInstancia> siguiente)
    {
        long max = ArgInt(mw, 0, 60), ventana = Math.Max(1, ArgInt(mw, 1, 60));
        var ip = it.ATexto(req["ip"]);
        long bloque = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / ventana;
        var clave = $"limite:{mw.Ambito}:{ip}:{bloque}";
        var n = ModuloRedis.Cmd(it, "INCR", clave) is long l ? l : 1;
        if (n == 1) ModuloRedis.Cmd(it, "EXPIRE", clave, ventana.ToString(CultureInfo.InvariantCulture));
        if (n > max)
        {
            var err = new NxDict();
            err.Items["error"] = "Demasiadas solicitudes. Intenta de nuevo más tarde.";
            var r = ModuloHttp.NuevaRespuesta(it, Stdlib.AJson(it, err), 429, "application/json");
            var h = (NxDict)r["cabeceras"]!;
            h.Items["Retry-After"] = ventana.ToString(CultureInfo.InvariantCulture);
            h.Items["X-Limite-Restante"] = "0";
            return r;
        }
        var resp = siguiente(req);
        if (resp["cabeceras"] is not NxDict cab) resp["cabeceras"] = cab = new NxDict();
        cab.Items["X-Limite-Restante"] = (max - n).ToString(CultureInfo.InvariantCulture);
        return resp;
    }

    /// <summary>Guarda en Redis las respuestas 200 de GET durante N segundos.</summary>
    public static NxInstancia Cache(Interprete it, MwDef mw, NxInstancia req, Func<NxInstancia, NxInstancia> siguiente)
    {
        if (it.ATexto(req["metodo"]) != "GET") return siguiente(req);
        long ttl = Math.Max(1, ArgInt(mw, 0, 60));
        var q = req["query"] as NxDict;
        var clave = "cache:" + it.ATexto(req["ruta"]) + (q is { Items.Count: > 0 }
            ? "?" + string.Join("&", q.Items.OrderBy(kv => it.ATexto(kv.Key), StringComparer.Ordinal).Select(kv => it.ATexto(kv.Key) + "=" + it.ATexto(kv.Value)))
            : "");
        if (ModuloRedis.Cmd(it, "GET", clave) is string guardado)
        {
            var d = Stdlib.DesdeJson(it, guardado) as NxDict;
            if (d != null)
            {
                var r = ModuloHttp.NuevaRespuesta(it, it.ATexto(d["cuerpo"]), d["estado"] is long e ? e : 200, it.ATexto(d["tipo"]));
                ((NxDict)r["cabeceras"]!).Items["X-Cache"] = "HIT";
                return r;
            }
        }
        var resp = siguiente(req);
        if (resp["estado"] is 200L)
        {
            var d = new NxDict();
            d.Items["estado"] = resp["estado"]; d.Items["cuerpo"] = resp["cuerpo"]; d.Items["tipo"] = resp["tipo"];
            ModuloRedis.Cmd(it, "SET", clave, Stdlib.AJson(it, d), "EX", ttl.ToString(CultureInfo.InvariantCulture));
        }
        if (resp["cabeceras"] is not NxDict cab) resp["cabeceras"] = cab = new NxDict();
        cab.Items["X-Cache"] = "MISS";
        return resp;
    }
}
