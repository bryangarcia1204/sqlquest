// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Globalization;

namespace SQLQuest.Services.Nexo;

/// <summary>Solicitud HTTP simulada que el juego envía a una app Forja.</summary>
public sealed class SolicitudHttp
{
    /// <summary>GET, POST, PUT, PATCH, DELETE.</summary>
    public string Metodo { get; set; } = "GET";
    /// <summary>Ruta sin la query: "/clientes/5".</summary>
    public string Ruta { get; set; } = "/";
    /// <summary>Parámetros de la query (?pagina=2).</summary>
    public Dictionary<string, string> Query { get; set; } = new();
    /// <summary>Cuerpo (formulario o JSON ya decodificado). Valores: string, números, bool o null.</summary>
    public Dictionary<string, object?> Cuerpo { get; set; } = new();
    /// <summary>Cabeceras (sin distinguir mayúsculas).</summary>
    public Dictionary<string, string> Cabeceras { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>IP del cliente (la usa el middleware «limite»).</summary>
    public string Ip { get; set; } = "127.0.0.1";

    /// <summary>Crea una solicitud a partir de "metodo" y "ruta?query".</summary>
    public static SolicitudHttp Crear(string metodo, string rutaConQuery, Dictionary<string, object?>? cuerpo = null, string ip = "127.0.0.1")
    {
        var s = new SolicitudHttp { Metodo = metodo.ToUpperInvariant(), Ip = ip, Cuerpo = cuerpo ?? new() };
        var q = rutaConQuery.IndexOf('?');
        s.Ruta = q >= 0 ? rutaConQuery[..q] : rutaConQuery;
        if (q >= 0)
        {
            foreach (var par in rutaConQuery[(q + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = par.Split('=', 2);
                s.Query[Uri.UnescapeDataString(kv[0])] = kv.Length > 1 ? Uri.UnescapeDataString(kv[1].Replace('+', ' ')) : "";
            }
        }
        return s;
    }

    public override string ToString() => $"{Metodo} {Ruta}" + (Query.Count > 0 ? "?" + string.Join("&", Query.Select(kv => kv.Key + "=" + kv.Value)) : "");
}

/// <summary>Respuesta producida por una app Forja.</summary>
public sealed class RespuestaHttp
{
    public int Estado { get; set; } = 200;
    public string Cuerpo { get; set; } = "";
    public string TipoContenido { get; set; } = "text/plain";
    public Dictionary<string, string> Cabeceras { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>SQL ejecutado durante esta solicitud.</summary>
    public List<string> SqlEjecutado { get; set; } = new();
    /// <summary>Salida (print/log) producida durante esta solicitud.</summary>
    public string Salida { get; set; } = "";
    /// <summary>Errores no capturados (respuesta 500) o de carga.</summary>
    public List<NexoErrorInfo> Errores { get; set; } = new();
    /// <summary>Cuerpo binario (imágenes, fuentes… de publico/). Si no es null, manda sobre <see cref="Cuerpo"/>.</summary>
    public byte[]? CuerpoBytes { get; set; }
    /// <summary>true si la sirvió un archivo de publico/ (sin pasar por rutas ni middlewares).</summary>
    public bool Estatico { get; set; }
    /// <summary>Tiempo que tardó la app en atender la solicitud.</summary>
    public TimeSpan Duracion { get; set; }

    /// <summary>Bytes del cuerpo tal como viajan por la red (texto en UTF-8).</summary>
    public byte[] Bytes() => CuerpoBytes ?? System.Text.Encoding.UTF8.GetBytes(Cuerpo);

    public override string ToString() => $"HTTP {Estado} ({TipoContenido})\n" + (CuerpoBytes != null ? $"(binario, {CuerpoBytes.Length} bytes)" : Cuerpo);
}

/// <summary>Módulo <c>http</c>: clases Solicitud/Respuesta y el ayudante <c>respuesta</c>.</summary>
internal static class ModuloHttp
{
    public static NxModulo Crear(Interprete it)
    {
        var m = new NxModulo("http");
        m.Miembros["Solicitud"] = ClaseSolicitud(it);
        m.Miembros["Respuesta"] = ClaseRespuesta(it);
        m.Miembros["respuesta"] = Ayudante(it);
        return m;
    }

    public static NxClase ClaseSolicitud(Interprete it)
    {
        if (it.Estado.TryGetValue("http.Solicitud", out var o)) return (NxClase)o;
        var c = it.ClaseNativa("Solicitud");
        foreach (var (campo, def) in new (string, object?)[] { ("metodo", "GET"), ("ruta", "/"), ("ip", "127.0.0.1") })
            c.CamposInstancia.Add(new CampoInfo { Nombre = campo, ValorNativo = def, Duenio = c });
        c.Nativo("__init", (it2, s, a) =>
        {
            var inst = (NxInstancia)s!;
            inst["metodo"] = (a.StrOpt(0, "metodo", "GET") ?? "GET").ToUpperInvariant();
            inst["ruta"] = a.StrOpt(1, "ruta", "/");
            inst["cuerpo"] = a.Get(2, "cuerpo") as NxDict ?? new NxDict();
            inst["query"] = a.Get(3, "query") as NxDict ?? new NxDict();
            inst["cabeceras"] = new NxDict();
            inst["params"] = new NxDict();
            return null;
        });
        static NxDict D(NxInstancia i, string k) => i[k] as NxDict ?? new NxDict();
        c.Nativo("param", (it2, s, a) => D((NxInstancia)s!, "params").Items.TryGetValue(a.Str(0, "nombre"), out var v) ? v : a.Get(1, "defecto"));
        c.Nativo("entrada", (it2, s, a) =>
        {
            var i = (NxInstancia)s!;
            var k = a.Str(0, "nombre");
            if (D(i, "cuerpo").Items.TryGetValue(k, out var v)) return v;
            if (D(i, "query").Items.TryGetValue(k, out v)) return v;
            return a.Get(1, "defecto");
        });
        c.Nativo("tiene", (it2, s, a) =>
        {
            var i = (NxInstancia)s!;
            var k = a.Str(0, "nombre");
            return D(i, "cuerpo").Items.ContainsKey(k) || D(i, "query").Items.ContainsKey(k);
        });
        c.Nativo("todo", (it2, s, _) =>
        {
            var i = (NxInstancia)s!;
            var r = new NxDict();
            foreach (var kv in D(i, "query").Items) r.Items[kv.Key] = kv.Value;
            foreach (var kv in D(i, "cuerpo").Items) r.Items[kv.Key] = kv.Value;
            return r;
        });
        c.Nativo("cabecera", (it2, s, a) =>
        {
            var k = a.Str(0, "nombre").ToLowerInvariant();
            return D((NxInstancia)s!, "cabeceras").Items.TryGetValue(k, out var v) ? v : a.Get(1, "defecto");
        });
        c.Nativo("__texto", (it2, s, _) => $"<Solicitud {((NxInstancia)s!)["metodo"]} {((NxInstancia)s!)["ruta"]}>");
        it.Estado["http.Solicitud"] = c;
        return c;
    }

    public static NxClase ClaseRespuesta(Interprete it)
    {
        if (it.Estado.TryGetValue("http.Respuesta", out var o)) return (NxClase)o;
        var c = it.ClaseNativa("Respuesta");
        foreach (var (campo, def) in new (string, object?)[] { ("estado", 200L), ("cuerpo", ""), ("tipo", "text/plain") })
            c.CamposInstancia.Add(new CampoInfo { Nombre = campo, ValorNativo = def, Duenio = c });
        c.Nativo("__init", (it2, s, a) =>
        {
            var inst = (NxInstancia)s!;
            inst["cuerpo"] = it2.ATexto(a.Get(0, "cuerpo", ""));
            inst["estado"] = a.IntOpt(1, "estado", 200);
            inst["tipo"] = a.StrOpt(2, "tipo", "text/plain");
            inst["cabeceras"] = new NxDict();
            return null;
        });
        c.Nativo("con_cabecera", (it2, s, a) =>
        {
            var inst = (NxInstancia)s!;
            if (inst["cabeceras"] is not NxDict d) inst["cabeceras"] = d = new NxDict();
            d.Items[a.Str(0, "nombre")] = it2.ATexto(a.Any(1, "valor"));
            return s;
        });
        c.Nativo("__texto", (it2, s, _) => $"<Respuesta {((NxInstancia)s!)["estado"]} {((NxInstancia)s!)["tipo"]}>");
        it.Estado["http.Respuesta"] = c;
        return c;
    }

    public static NxInstancia NuevaRespuesta(Interprete it, string cuerpo, long estado, string tipo)
    {
        var r = it.Nuevo(ClaseRespuesta(it));
        r["cuerpo"] = cuerpo; r["estado"] = estado; r["tipo"] = tipo; r["cabeceras"] = new NxDict();
        return r;
    }

    /// <summary>El objeto <c>respuesta</c>: respuesta.json(...), respuesta.texto(...)...</summary>
    public static NxModulo Ayudante(Interprete it)
    {
        if (it.Estado.TryGetValue("http.ayudante", out var o)) return (NxModulo)o;
        var m = new NxModulo("respuesta");
        m.Fn("json", (it2, _, a) => NuevaRespuesta(it2, Stdlib.AJson(it2, a.Get(0, "datos")), a.IntOpt(1, "estado", 200), "application/json"));
        m.Fn("texto", (it2, _, a) => NuevaRespuesta(it2, it2.ATexto(a.Get(0, "texto", "")), a.IntOpt(1, "estado", 200), "text/plain"));
        m.Fn("html", (it2, _, a) => NuevaRespuesta(it2, it2.ATexto(a.Get(0, "html", "")), a.IntOpt(1, "estado", 200), "text/html"));
        m.Fn("vista", (it2, _, a) =>
        {
            var datos = a.Get(1, "datos");
            if (datos is not (null or NxDict))
                throw it2.Error("ErrorTipo", $"respuesta.vista(): los datos van en un diccionario, p. ej. {{\"clientes\": clientes}}, pero se recibió {Interprete.TipoDe(datos)}.");
            var html = Plantillas.Renderizar(it2, a.Str(0, "nombre"), datos as NxDict);
            return NuevaRespuesta(it2, html, a.IntOpt(2, "estado", 200), "text/html");
        });
        m.Fn("error", (it2, _, a) =>
        {
            var d = new NxDict();
            d.Items["error"] = it2.ATexto(a.Get(0, "mensaje", "Error"));
            return NuevaRespuesta(it2, Stdlib.AJson(it2, d), a.IntOpt(1, "estado", 400), "application/json");
        });
        m.Fn("vacia", (it2, _, a) => NuevaRespuesta(it2, "", a.IntOpt(0, "estado", 204), "text/plain"));
        m.Fn("redirigir", (it2, _, a) =>
        {
            var r = NuevaRespuesta(it2, "", a.IntOpt(1, "estado", 302), "text/plain");
            ((NxDict)r["cabeceras"]!).Items["Location"] = a.Str(0, "url");
            return r;
        });
        it.Estado["http.ayudante"] = m;
        return m;
    }

    public static bool EsRespuesta(Interprete it, object? v) => v is NxInstancia i && i.Clase.EsSubclaseDe(ClaseRespuesta(it));

    /// <summary>Convierte lo que devuelve un controlador en un objeto Respuesta.</summary>
    public static NxInstancia Normalizar(Interprete it, object? v) => v switch
    {
        _ when EsRespuesta(it, v) => (NxInstancia)v!,
        null => NuevaRespuesta(it, "", 204, "text/plain"),
        string s => NuevaRespuesta(it, s, 200, s.TrimStart().StartsWith('<') ? "text/html" : "text/plain"),
        _ => NuevaRespuesta(it, Stdlib.AJson(it, v), 200, "application/json"),
    };

    public static RespuestaHttp ACSharp(Interprete it, NxInstancia r)
    {
        var res = new RespuestaHttp
        {
            Estado = (int)(r["estado"] is long l ? l : 200),
            Cuerpo = it.ATexto(r["cuerpo"] ?? ""),
            TipoContenido = it.ATexto(r["tipo"] ?? "text/plain"),
        };
        if (r["cabeceras"] is NxDict d)
            foreach (var kv in d.Items) res.Cabeceras[it.ATexto(kv.Key)] = it.ATexto(kv.Value);
        res.Cabeceras["Content-Type"] = res.TipoContenido;
        return res;
    }

    public static NxInstancia DesdeCSharp(Interprete it, SolicitudHttp s, NxDict parametros)
    {
        var r = it.Nuevo(ClaseSolicitud(it));
        r["metodo"] = s.Metodo.ToUpperInvariant();
        r["ruta"] = s.Ruta;
        r["ip"] = s.Ip;
        var q = new NxDict();
        foreach (var kv in s.Query) q.Items[kv.Key] = kv.Value;
        r["query"] = q;
        var c = new NxDict();
        foreach (var kv in s.Cuerpo) c.Items[kv.Key] = ValorNexo(kv.Value);
        r["cuerpo"] = c;
        var h = new NxDict();
        foreach (var kv in s.Cabeceras) h.Items[kv.Key.ToLowerInvariant()] = kv.Value;
        r["cabeceras"] = h;
        r["params"] = parametros;
        return r;
    }

    public static object? ValorNexo(object? v) => v switch
    {
        null => null,
        string or long or double or bool => v,
        int i => (long)i,
        float f => (double)f,
        decimal d => (double)d,
        System.Text.Json.JsonElement je => Stdlib.DesdeElemento(je),
        IEnumerable<object?> l when v is not string => new NxLista(l.Select(ValorNexo)),
        _ => Convert.ToString(v, CultureInfo.InvariantCulture),
    };
}
