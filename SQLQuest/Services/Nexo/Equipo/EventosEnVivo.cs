// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using SQLQuest.Models;

namespace SQLQuest.Services.Nexo.Equipo;

/// <summary>Nivel de amenaza de un evento en vivo.</summary>
public enum NivelAmenaza { Bajo, Medio, Alto, Critico }

/// <summary>Un paso para resolver un evento: lo que hay que conseguir y cómo se comprueba.</summary>
public sealed record PasoEvento(string Texto, Func<EventoEnVivo, bool> Hecho);

/// <summary>
/// Un tipo de evento en vivo: un bot atacante o una caída que salta sin avisar en mitad de una misión con producción.
/// Todo es simulado dentro del juego: los «bots» son peticiones que el propio juego envía a la producción simulada.
/// </summary>
public sealed class TipoEvento
{
    public required string Id { get; init; }
    public required string Titulo { get; init; }
    public required NivelAmenaza Nivel { get; init; }
    /// <summary>Dificultad de la solución, de 1 a 5 estrellas.</summary>
    public required int Dificultad { get; init; }
    /// <summary>true = ataque (🚨); false = caída o avería (🔥).</summary>
    public required bool EsAtaque { get; init; }
    public required Func<EventoEnVivo, string> Descripcion { get; init; }
    public required Func<EventoEnVivo, List<string>> Pistas { get; init; }
    public required List<PasoEvento> Pasos { get; init; }
    /// <summary>¿Tiene sentido en esta producción? (p. ej. solo si la app tiene POST /login).</summary>
    public Func<EntornoEquipo, bool> Aplicable { get; init; } = _ => true;
    public Action<EventoEnVivo> Empezar { get; init; } = _ => { };
    /// <summary>Lo que hace el bot en cada segundo: peticiones a producción. Devuelve las líneas del panel de tráfico.</summary>
    public Func<EventoEnVivo, List<string>> Actuar { get; init; } = _ => new List<string>();
    /// <summary>Si true, cambiar de versión desplegada (código) forma parte de la solución.</summary>
    public bool PideCodigo { get; init; }

    public string Icono => EsAtaque ? "🚨" : "🔥";
}

/// <summary>Un evento que está pasando (o que ya pasó) en esta misión.</summary>
public sealed class EventoEnVivo
{
    internal EventoEnVivo(TipoEvento tipo, EntornoEquipo equipo, string ip, bool simulacro)
    {
        Tipo = tipo;
        Equipo = equipo;
        Ip = ip;
        Simulacro = simulacro;
        Inicio = DateTime.Now;
        Hechos = new bool[tipo.Pasos.Count];
    }

    public TipoEvento Tipo { get; }
    public EntornoEquipo Equipo { get; }
    public Produccion Prod => Equipo.Produccion;
    /// <summary>IP del atacante (o del bot que causa el problema).</summary>
    public string Ip { get; }
    /// <summary>Lanzado a mano con «simulacro»: no cuenta para la reputación.</summary>
    public bool Simulacro { get; }
    public DateTime Inicio { get; }
    public DateTime? Fin { get; internal set; }
    public bool Resuelto { get; internal set; }
    public bool Abandonado { get; internal set; }
    public bool Activo => Fin is null;
    public bool[] Hechos { get; }
    public int Segundos { get; internal set; }
    public int PistasVistas { get; internal set; }
    /// <summary>Secreto filtrado (evento de credenciales) y su valor al empezar.</summary>
    public string Clave { get; internal set; } = "";
    public string ValorInicial { get; internal set; } = "";
    public TimeSpan Duracion => (Fin ?? DateTime.Now) - Inicio;

    // sondeo del límite de intentos: se repite como mucho cada 10 s o al cambiar la versión desplegada
    private string? _versionSondeada;
    private DateTime _ultimoSondeo = DateTime.MinValue;
    private bool _limiteOk;
    private int _sondeos;

    /// <summary>¿Producción corta los intentos seguidos contra /login con un 429?</summary>
    public bool LimiteEnLogin()
    {
        var version = Prod.Estado.Version;
        if (version == _versionSondeada && (DateTime.Now - _ultimoSondeo).TotalSeconds < 10) return _limiteOk;
        _versionSondeada = version;
        _ultimoSondeo = DateTime.Now;
        _limiteOk = GestorEventos.CortaIntentos(Prod, $"198.51.100.{(++_sondeos % 200) + 20}");
        return _limiteOk;
    }

    public string Amenaza => Tipo.Nivel switch
    {
        NivelAmenaza.Bajo => "BAJO",
        NivelAmenaza.Medio => "MEDIO",
        NivelAmenaza.Alto => "ALTO",
        _ => "CRÍTICO"
    };

    public string Estrellas => new string('★', Tipo.Dificultad) + new string('☆', 5 - Tipo.Dificultad);

    /// <summary>Reputación que se pierde al cerrar el evento: más cuanto más grave y más tarde (o si se deja pasar).</summary>
    public int Perdida
    {
        get
        {
            if (Simulacro) return 0;
            var b = Tipo.Nivel switch { NivelAmenaza.Bajo => 2, NivelAmenaza.Medio => 4, NivelAmenaza.Alto => 6, _ => 10 };
            if (Abandonado) return b * 3;
            return (int)Math.Round(b * Math.Clamp((Duracion.TotalSeconds - 60) / 120.0, 0, 2));
        }
    }

    /// <summary>Monedas por resolverlo (más si es difícil y se hace rápido).</summary>
    public int Premio => Simulacro || !Resuelto ? 0 : 10 * Tipo.Dificultad + (Duracion.TotalSeconds < 90 ? 10 : 0);
}

/// <summary>
/// Eventos en vivo: ataques de bots y caídas que saltan al azar mientras se juega una misión con producción
/// (sub-etapa 4 y retos de red), nunca en tutoriales ni en misiones que ya son un incidente. Se resuelven con la
/// consola (firewall, secretos, reinicios, registros) y, los más difíciles, con código desplegado.
/// </summary>
public sealed class GestorEventos
{
    /// <summary>Eventos al azar activados (SQLQUEST_SIN_EVENTOS=1 los apaga, p. ej. en pruebas automáticas).</summary>
    public static bool Automaticos { get; set; } = Environment.GetEnvironmentVariable("SQLQUEST_SIN_EVENTOS") != "1";
    /// <summary>Segundos de misión antes del primer evento posible (ajustable para las pruebas automáticas).</summary>
    public static int PrimerEventoSeg { get; set; } = 75;
    public static int EnfriamientoSeg { get; set; } = 240;
    public const int MaxPorMision = 2;
    /// <summary>Probabilidad de que salte un evento en cada segundo, pasado el primer minuto.</summary>
    public static double ProbabilidadPorSegundo { get; set; } = 1.0 / 120;

    private readonly EntornoEquipo _eq;
    private readonly Mission _m;
    private readonly Random _rnd = new();
    private readonly object _candado = new();
    private readonly DateTime _abierto = DateTime.Now;
    private DateTime _ultimoFin = DateTime.MinValue;
    private int _lanzados;

    public GestorEventos(EntornoEquipo equipo, Mission mision)
    {
        _eq = equipo;
        _m = mision;
    }

    public EventoEnVivo? Activo { get; private set; }
    public List<EventoEnVivo> Historial { get; } = new();

    /// <summary>Empieza, avanza (un paso hecho) o termina un evento. Puede llegar desde un hilo de fondo.</summary>
    public event Action<EventoEnVivo>? Cambio;

    /// <summary>La misión admite eventos al azar: tiene producción y no es un tutorial, ni un incidente, ni el laboratorio.</summary>
    public bool Permitidos => _m.Produccion is not null && !_m.EsTutorial && !_m.EsIncidente && _m.Campana != "laboratorio";

    // ══════════════════════════════ catálogo ══════════════════════════════

    private static readonly string[] RutasEscaner = { "/.env", "/admin", "/phpmyadmin", "/backup.zip", "/wp-login.php", "/.git/config", "/debug", "/config.php" };
    private static readonly string[] Claves = { "123456", "password", "qwerty", "admin123", "banco2026", "letmein", "000000", "iloveyou" };
    private static readonly string[] Usuarios = { "admin", "ana", "carmen", "raul", "root", "soporte" };

    private static PasoEvento Bloquear() => new("Localiza la IP del atacante en los registros y córtala: firewall bloquear <ip>",
        e => e.Prod.Estado.Firewall.Contains(e.Ip));
    private static PasoEvento EnLinea(string texto) => new(texto, e => e.Prod.EnLinea);

    public static readonly IReadOnlyList<TipoEvento> Catalogo = new List<TipoEvento>
    {
        new()
        {
            Id = "escaner", Titulo = "Escáner de vulnerabilidades", Nivel = NivelAmenaza.Bajo, Dificultad = 1, EsAtaque = true,
            Descripcion = e => $"Un escáner automático está probando en producción rutas típicas de webs mal configuradas (/.env, /admin, /backup.zip…) por si alguien se dejó algo a la vista.",
            Pistas = e => new() { "servidor logs -n 30: verás muchas peticiones 404 seguidas desde la misma IP.", $"La IP del escáner es {e.Ip}: firewall bloquear {e.Ip}" },
            Pasos = new() { Bloquear() },
            Actuar = e =>
            {
                var ruta = RutasEscaner[e.Segundos % RutasEscaner.Length];
                return new() { Peticion(e, "GET", ruta, null) };
            }
        },
        new()
        {
            Id = "proceso", Titulo = "El proceso de la web se ha colgado", Nivel = NivelAmenaza.Alto, Dificultad = 1, EsAtaque = false,
            Descripcion = _ => "El proceso de la web se ha quedado sin memoria y no responde: los clientes ven «Servicio no disponible».",
            Pistas = _ => new() { "servidor estado dice que está caída y por qué.", "Un proceso colgado se arregla reiniciándolo: servidor reiniciar" },
            Pasos = new() { EnLinea("Devuelve el servicio: servidor reiniciar") },
            Aplicable = eq => eq.Produccion.EnLinea,
            Empezar = e => e.Prod.CaidaInicial("el proceso se ha quedado sin memoria y no responde")
        },
        new()
        {
            Id = "fuerza-bruta", Titulo = "Fuerza bruta contra el login", Nivel = NivelAmenaza.Alto, Dificultad = 2, EsAtaque = true,
            Descripcion = _ => "Un bot está probando contraseñas contra POST /login, decenas por minuto, con los usuarios de tus clientes.",
            Pistas = e => new() { "servidor logs -n 30: busca la IP que repite POST /login con 401.", $"firewall bloquear {e.Ip}" },
            Pasos = new() { Bloquear() },
            Aplicable = eq => eq.Produccion.TieneRuta("POST", "/login"),
            Actuar = e => new()
            {
                Peticion(e, "POST", "/login", new() { ["usuario"] = Usuarios[e.Segundos % Usuarios.Length], ["clave"] = Claves[e.Segundos % Claves.Length] }),
                Peticion(e, "POST", "/login", new() { ["usuario"] = Usuarios[(e.Segundos + 3) % Usuarios.Length], ["clave"] = Claves[(e.Segundos + 5) % Claves.Length] }),
            }
        },
        new()
        {
            Id = "avalancha", Titulo = "Avalancha de peticiones", Nivel = NivelAmenaza.Medio, Dificultad = 2, EsAtaque = true,
            Descripcion = _ => "Un bot de scraping pide páginas sin parar. Si no lo cortas, el servidor se saturará y se caerá para todos.",
            Pistas = e => new() { "servidor metricas y servidor logs: una sola IP concentra casi todo el tráfico.", $"firewall bloquear {e.Ip} y, si ya se ha caído, servidor reiniciar." },
            Pasos = new() { Bloquear(), EnLinea("El servicio sigue (o vuelve a estar) en línea") },
            Aplicable = eq => eq.Produccion.EnLinea,
            Actuar = e =>
            {
                var bloqueada = e.Prod.Estado.Firewall.Contains(e.Ip);
                if (!bloqueada && e.Segundos == 35 && e.Prod.EnLinea)
                    e.Prod.CaidaInicial("saturado: demasiadas peticiones de un mismo cliente");
                var ruta = e.Equipo.Mision.Produccion?.Trafico.FirstOrDefault(t => t.Metodo == "GET")?.Ruta ?? "/";
                return Enumerable.Range(0, 3).Select(_ => Peticion(e, "GET", ruta, null)).ToList();
            }
        },
        new()
        {
            Id = "disco", Titulo = "Disco lleno", Nivel = NivelAmenaza.Medio, Dificultad = 2, EsAtaque = false,
            Descripcion = _ => "Los registros llevan meses sin rotarse y han llenado el disco del servidor: la web ha dejado de responder.",
            Pistas = _ => new() { "servidor estado dice por qué está caída; servidor disco enseña qué ocupa el espacio.", "servidor logs rotar archiva los registros antiguos; después, servidor reiniciar." },
            Pasos = new()
            {
                new("Libera espacio: servidor logs rotar", e => !e.Prod.Estado.DiscoLleno),
                EnLinea("Vuelve a arrancar el servicio: servidor reiniciar"),
            },
            Aplicable = eq => eq.Produccion.EnLinea,
            Empezar = e => e.Prod.LlenarDisco()
        },
        new()
        {
            Id = "credenciales", Titulo = "Credenciales filtradas", Nivel = NivelAmenaza.Critico, Dificultad = 3, EsAtaque = true,
            Descripcion = e => $"La clave {e.Clave} de producción ha aparecido en un repositorio público y alguien ya la está usando.",
            Pistas = e => new()
            {
                "Un secreto filtrado ya no es secreto: hay que cambiarlo (rotarlo) aunque cierres la fuga.",
                $"secretos rotar {e.Clave} y después servidor reiniciar (hasta reiniciar, el servidor sigue con la clave vieja).",
                $"Y corta al que la está usando: firewall bloquear {e.Ip}",
            },
            Pasos = new()
            {
                new("Rota el secreto filtrado: secretos rotar <CLAVE>", e => e.Prod.Estado.Config.TryGetValue(e.Clave, out var v) && v != e.ValorInicial),
                new("Aplícalo: servidor reiniciar", e => e.Prod.Estado.Config.TryGetValue(e.Clave, out var v) && v != e.ValorInicial && !e.Prod.Estado.ConfigPendiente),
                Bloquear(),
            },
            Aplicable = eq => SecretoFiltrable(eq.Produccion) is not null,
            Empezar = e =>
            {
                e.Clave = SecretoFiltrable(e.Prod)!;
                e.ValorInicial = e.Prod.Estado.Config[e.Clave];
                e.Prod.Log($"CRIT alerta externa: {e.Clave} publicada en un repositorio público");
            },
            Actuar = e =>
            {
                if (e.Segundos % 4 != 0 || e.Prod.Estado.Firewall.Contains(e.Ip)) return new();
                e.Prod.Log($"WARN {e.Ip} firma peticiones con la {e.Clave} filtrada");
                return new() { $"🤖 {e.Ip,-14} usa la {e.Clave} filtrada  (producción)" };
            }
        },
        new()
        {
            Id = "botnet", Titulo = "Botnet contra el login", Nivel = NivelAmenaza.Critico, Dificultad = 4, EsAtaque = true, PideCodigo = true,
            Descripcion = _ => "Una botnet prueba contraseñas contra POST /login desde cientos de IPs distintas: bloquearlas una a una no sirve.",
            Pistas = _ => new()
            {
                "El firewall no basta: cada intento llega desde una IP distinta. Hace falta un límite de intentos en el código.",
                "En rutas/web.nx: Ruta.post(\"/login\", …).middleware(\"limite\", 5, 60) responde 429 a partir del sexto intento por IP y minuto.",
                "Después: git add ., git commit -m \"…\", git push y forja desplegar.",
            },
            Pasos = new()
            {
                new("Producción corta los intentos seguidos con 429 (middleware \"limite\" en POST /login, commit, push y forja desplegar)", e => e.LimiteEnLogin()),
            },
            Aplicable = eq => eq.Produccion.TieneRuta("POST", "/login") && !CortaIntentos(eq.Produccion, "198.51.100.250"),
            Actuar = e => new()
            {
                Peticion(e, "POST", "/login", new() { ["usuario"] = Usuarios[e.Segundos % Usuarios.Length], ["clave"] = Claves[e.Segundos % Claves.Length] },
                    $"45.83.{(e.Segundos * 7) % 250 + 1}.{(e.Segundos * 13) % 250 + 1}"),
            }
        },
    };

    public static TipoEvento? Tipo(string id) => Catalogo.FirstOrDefault(t => t.Id == id);

    private static string? SecretoFiltrable(Produccion p)
    {
        var cfg = p.Estado.Config;
        if (!p.EnLinea) return null;
        if (cfg.ContainsKey("APP_CLAVE_SECRETA")) return "APP_CLAVE_SECRETA";
        return cfg.Keys.FirstOrDefault(k => !k.EndsWith("URL", StringComparison.OrdinalIgnoreCase)
            && (k.Contains("CLAVE") || k.Contains("SECRET") || k.Contains("TOKEN") || k.Contains("KEY")));
    }

    /// <summary>¿Seis intentos seguidos desde la misma IP contra POST /login acaban en 429?</summary>
    internal static bool CortaIntentos(Produccion p, string ip)
    {
        try
        {
            for (var i = 0; i < 6; i++)
            {
                var req = SolicitudHttp.Crear("POST", "/login", new Dictionary<string, object?> { ["usuario"] = "monitor", ["clave"] = "x" }, ip);
                req.Cabeceras["User-Agent"] = "monitor-seguridad";
                if (p.Sondear(req).Estado == 429) return true;
            }
        }
        catch { /* app sin desplegar o rota: no hay límite */ }
        return false;
    }

    /// <summary>Petición del bot a producción y su línea para el panel de tráfico.</summary>
    private static string Peticion(EventoEnVivo e, string metodo, string ruta, Dictionary<string, string>? cuerpo, string? ip = null)
    {
        var req = SolicitudHttp.Crear(metodo, ruta, cuerpo?.ToDictionary(kv => kv.Key, kv => (object?)kv.Value), ip ?? e.Ip);
        req.Cabeceras["User-Agent"] = "Mozilla/5.0 (compatible; bot)";
        var r = e.Prod.Atender(req);
        return $"🤖 {req.Ip,-14} {metodo} {ruta,-40} {r.Estado}  (producción)";
    }

    private string IpAtacante() => $"{_rnd.Next(5, 223)}.{_rnd.Next(0, 255)}.{_rnd.Next(0, 255)}.{_rnd.Next(2, 254)}";

    // ══════════════════════════════ ciclo de vida ══════════════════════════════

    /// <summary>
    /// Un segundo de juego (desde un hilo de fondo): el evento activo actúa y se comprueba; si no hay ninguno, quizá
    /// salte uno (pasado el primer minuto, con enfriamiento y como mucho <see cref="MaxPorMision"/> por misión).
    /// Devuelve las líneas del bot para el panel de tráfico.
    /// </summary>
    public List<string> Tic()
    {
        EventoEnVivo? a;
        lock (_candado) a = Activo;
        if (a is not null)
        {
            a.Segundos++;
            List<string> lineas;
            try { lineas = a.Tipo.Actuar(a); }
            catch { lineas = new List<string>(); }
            Comprobar();
            return lineas;
        }
        if (!Automaticos || !Permitidos || !_eq.Produccion.Desplegada || _lanzados >= MaxPorMision) return new List<string>();
        var ahora = DateTime.Now;
        if ((ahora - _abierto).TotalSeconds < PrimerEventoSeg || (ahora - _ultimoFin).TotalSeconds < EnfriamientoSeg) return new List<string>();
        if (_rnd.NextDouble() > ProbabilidadPorSegundo) return new List<string>();
        var vistos = Historial.Select(h => h.Tipo.Id).ToHashSet();
        var candidatos = Catalogo.Where(t => !vistos.Contains(t.Id) && SeguroAplicable(t)).ToList();
        if (candidatos.Count > 0) Lanzar(candidatos[_rnd.Next(candidatos.Count)], simulacro: false);
        return new List<string>();
    }

    private bool SeguroAplicable(TipoEvento t)
    {
        try { return t.Aplicable(_eq); }
        catch { return false; }
    }

    /// <summary>Hace saltar un evento (al azar o por «simulacro»). null si ya hay uno o no se puede.</summary>
    public EventoEnVivo? Lanzar(TipoEvento tipo, bool simulacro)
    {
        EventoEnVivo e;
        lock (_candado)
        {
            if (Activo is not null) return null;
            e = new EventoEnVivo(tipo, _eq, IpAtacante(), simulacro);
            Activo = e;
            Historial.Add(e);
            if (!simulacro) _lanzados++;
        }
        tipo.Empezar(e);
        _eq.Produccion.Log($"{(tipo.EsAtaque ? "WARN " : "CRIT ")} evento: {tipo.Titulo}{(tipo.EsAtaque ? " desde " + e.Ip : "")}");
        Cambio?.Invoke(e);
        return e;
    }

    /// <summary>Comprueba los pasos del evento activo. true si con esto queda resuelto.</summary>
    public bool Comprobar()
    {
        EventoEnVivo? e;
        lock (_candado) e = Activo;
        if (e is null) return false;
        var cambio = false;
        for (var i = 0; i < e.Tipo.Pasos.Count; i++)
        {
            bool hecho;
            try { hecho = e.Tipo.Pasos[i].Hecho(e); }
            catch { hecho = false; }
            if (hecho != e.Hechos[i]) { e.Hechos[i] = hecho; cambio = true; }
        }
        var resuelto = e.Hechos.All(h => h);
        if (resuelto) Cerrar(e, abandonado: false);
        else if (cambio) Cambio?.Invoke(e);
        return resuelto;
    }

    /// <summary>Dejar pasar el evento (se cierra sin resolver: cuesta reputación).</summary>
    public EventoEnVivo? DejarPasar()
    {
        EventoEnVivo? e;
        lock (_candado) e = Activo;
        if (e is null) return null;
        Cerrar(e, abandonado: true);
        return e;
    }

    private void Cerrar(EventoEnVivo e, bool abandonado)
    {
        lock (_candado)
        {
            if (Activo != e) return;
            Activo = null;
            e.Fin = DateTime.Now;
            e.Resuelto = !abandonado;
            e.Abandonado = abandonado;
            _ultimoFin = DateTime.Now;
        }
        // el bot se va (o se ha bloqueado) y, si se deja pasar, la avería la arregla otro… tarde
        if (abandonado && e.Tipo.Id == "disco") e.Prod.RotarLogs();
        _eq.Produccion.Log(abandonado ? $"WARN evento sin resolver: {e.Tipo.Titulo}" : $"INFO evento resuelto: {e.Tipo.Titulo} en {e.Duracion.TotalSeconds:0} s");
        Cambio?.Invoke(e);
    }

    /// <summary>Siguiente pista del evento activo.</summary>
    public string? Pista()
    {
        var e = Activo;
        if (e is null) return null;
        var pistas = e.Tipo.Pistas(e);
        var p = pistas[Math.Min(e.PistasVistas, pistas.Count - 1)];
        e.PistasVistas = Math.Min(e.PistasVistas + 1, pistas.Count);
        return p;
    }

    // ══════════════════════════════ órdenes de consola ══════════════════════════════

    /// <summary>eventos · eventos pista · eventos dejar</summary>
    public List<LineaConsola> Orden(IReadOnlyList<string> args)
    {
        var sub = args.Count > 0 ? args[0].ToLowerInvariant() : "";
        if (sub == "pista") return new List<LineaConsola> { new(Pista() is { } p ? "💡 " + p : "No hay ningún evento en marcha.", "pista") };
        if (sub == "dejar")
        {
            var d = DejarPasar();
            return new List<LineaConsola> { d is null ? new("No hay ningún evento en marcha.", "info") : new($"Has dejado pasar «{d.Tipo.Titulo}».", "error") };
        }
        var r = new List<LineaConsola>();
        var a = Activo;
        if (a is null) r.Add(new("Sin eventos en marcha. " + (Permitidos ? "Pueden saltar en cualquier momento mientras trabajas." : "Esta misión no tiene eventos al azar."), "info"));
        else
        {
            r.Add(new($"{a.Tipo.Icono} {a.Tipo.Titulo} · amenaza {a.Amenaza} · dificultad {a.Estrellas} · {a.Duracion.TotalSeconds:0} s", "error"));
            for (var i = 0; i < a.Tipo.Pasos.Count; i++) r.Add(new($"  {(a.Hechos[i] ? "✔" : "○")} {a.Tipo.Pasos[i].Texto}", a.Hechos[i] ? "exito" : "tabla"));
            r.Add(new("eventos pista · eventos dejar (cuesta reputación)", "pista"));
        }
        foreach (var h in Historial.Where(h => !h.Activo))
            r.Add(new($"  {(h.Resuelto ? "✔" : "✖")} {h.Tipo.Titulo} · {h.Duracion.TotalSeconds:0} s{(h.Simulacro ? " (simulacro)" : "")}", "tabla"));
        return r;
    }

    /// <summary>simulacro (lista) · simulacro &lt;tipo&gt;: lanza un evento a propósito para practicar (no cuesta reputación).</summary>
    public List<LineaConsola> Simulacro(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
        {
            var r = new List<LineaConsola> { new("Simulacros (para practicar; no cuestan reputación): simulacro <tipo>", "info") };
            foreach (var t in Catalogo)
                r.Add(new($"  {t.Id,-13} {t.Icono} {t.Titulo} · amenaza {Nivel(t.Nivel)} · {new string('★', t.Dificultad)}{new string('☆', 5 - t.Dificultad)}", "tabla"));
            return r;
        }
        var tipo = Tipo(args[0].ToLowerInvariant());
        if (tipo is null) return new List<LineaConsola> { new($"No hay ningún simulacro «{args[0]}». Escribe simulacro para ver la lista.", "error") };
        if (!_eq.Produccion.Desplegada) return new List<LineaConsola> { new("Producción todavía no está desplegada: no hay nada que atacar.", "error") };
        if (Activo is not null) return new List<LineaConsola> { new("Ya hay un evento en marcha: resuélvelo primero (eventos).", "error") };
        if (!SeguroAplicable(tipo))
            return new List<LineaConsola> { new($"«{tipo.Titulo}» no tiene sentido ahora en esta producción (p. ej. no hay POST /login, ya está protegida o está caída).", "info") };
        var e = Lanzar(tipo, simulacro: true)!;
        return new List<LineaConsola> { new($"{tipo.Icono} Simulacro en marcha: {tipo.Titulo}. {tipo.Descripcion(e)}", "error") };
    }

    public static string Nivel(NivelAmenaza n) => n switch
    {
        NivelAmenaza.Bajo => "BAJO",
        NivelAmenaza.Medio => "MEDIO",
        NivelAmenaza.Alto => "ALTO",
        _ => "CRÍTICO"
    };
}
