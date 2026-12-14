// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using SQLQuest.Models;

namespace SQLQuest.Services.Nexo.Equipo;

/// <summary>
/// El «día a día» de un desarrollador dentro de una misión de Nexo: el repositorio git simulado, el servidor de
/// producción y las órdenes de consola que los manejan (git, forja desplegar/rollback, servidor, firewall, secretos,
/// cache, metricas). Lo usan igual el IDE y el verificador, y evalúa los objetivos git, despliegue, servidor y consola.
/// </summary>
public sealed class EntornoEquipo : IDisposable
{
    private readonly string _raiz;
    private readonly Mission _m;
    private readonly Func<string, CancellationToken, NexoHost> _crearHost;
    private RepositorioGit? _repo;
    private Produccion? _prod;

    public EntornoEquipo(string raiz, Mission mision, Func<string, CancellationToken, NexoHost> crearHost, string autor = "Tú")
    {
        _raiz = raiz;
        _m = mision;
        _crearHost = crearHost;
        Autor = autor;
    }

    /// <summary>Nombre con el que firma el jugador sus commits.</summary>
    public string Autor { get; }

    /// <summary>Órdenes escritas en esta sesión (para depurar y para el registro de la misión).</summary>
    public List<string> Ordenes { get; } = new();

    /// <summary>La última orden cambió archivos del proyecto: el IDE recarga pestañas, árbol y servidor.</summary>
    public bool ArchivosCambiados { get; private set; }

    /// <summary>«servidor logs -f»: las líneas nuevas de producción también salen en la terminal.</summary>
    public bool SeguirLogs { get; set; }

    public RepositorioGit? Repo
    {
        get
        {
            if (_repo is null && RepositorioGit.Existe(_raiz)) _repo = RepositorioGit.Abrir(_raiz);
            if (_repo is not null) { _repo.Autor = Autor; _repo.Mision = _m.Id; }
            return _repo;
        }
    }

    public Produccion Produccion => _prod ??= new Produccion(_raiz, _m, _crearHost);

    /// <summary>Eventos en vivo (ataques de bots y caídas) contra la producción de esta misión.</summary>
    public GestorEventos Eventos => _eventos ??= new GestorEventos(this, _m);
    private GestorEventos? _eventos;

    /// <summary>La misión de este entorno.</summary>
    public Mission Mision => _m;

    /// <summary>La misión tiene (o ya ha tenido) servidor de producción: el IDE enseña su estado.</summary>
    public bool ConProduccion => _m.Produccion is not null || Produccion.Desplegada;

    private static readonly string[] Primeras = { "git", "servidor", "firewall", "secretos", "cache", "metricas", "eventos", "simulacro" };

    /// <summary>¿La línea es una orden de equipo (y no una petición ni una orden de la app Forja)?</summary>
    public static bool EsOrden(string linea)
    {
        var p = linea.TrimStart().Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        if (p.Length == 0) return false;
        var a = p[0].ToLowerInvariant();
        if (Primeras.Contains(a)) return true;
        return a == "forja" && p.Length > 1 && p[1].ToLowerInvariant() is "desplegar" or "deploy" or "rollback";
    }

    /// <summary>En solucion_consola: aquí se escriben los archivos de la solución (si no aparece, se escriben antes de todo).</summary>
    public const string MarcaArchivos = "@archivos";

    public const string Ayuda =
        "Equipo: git … (git help) · forja desplegar · forja rollback · servidor estado|logs [-n 50] [-f]|logs rotar|reiniciar|config [CLAVE=valor]|metricas|disco · " +
        "firewall bloquear|desbloquear <ip> · secretos lista|rotar <CLAVE> · cache limpiar · eventos · simulacro [tipo] · peticiones a producción: GET /ruta --prod";

    /// <summary>Trocea como una shell sencilla (comillas simples y dobles).</summary>
    public static List<string> Palabras(string linea)
    {
        var l = new List<string>();
        var sb = new StringBuilder();
        char? comilla = null;
        var hay = false;
        foreach (var c in linea)
        {
            if (comilla is not null)
            {
                if (c == comilla) comilla = null; else sb.Append(c);
                continue;
            }
            if (c is '"' or '\'') { comilla = c; hay = true; continue; }
            if (char.IsWhiteSpace(c))
            {
                if (hay || sb.Length > 0) { l.Add(sb.ToString()); sb.Clear(); hay = false; }
                continue;
            }
            sb.Append(c);
        }
        if (comilla is not null) throw new FormatException($"Falta cerrar la comilla {comilla}.");
        if (hay || sb.Length > 0) l.Add(sb.ToString());
        return l;
    }

    // ══════════════════════════════ preparación de la misión ══════════════════════════════

    /// <summary>
    /// Prepara el repositorio y producción de la misión. Proyecto nuevo: historia previa, commit con los archivos
    /// iniciales (etiqueta «referencia»), commits de compañeros en el remoto y, si toca, la versión inicial desplegada
    /// (con su caída). Proyecto compartido que ya existía: solo añade los commits de compañeros de esta misión.
    /// </summary>
    /// <summary>Archivos de referencia de la misión (los iniciales, ya adaptados al motor). Hacen falta en un proyecto compartido.</summary>
    public IReadOnlyDictionary<string, string>? ArchivosMision { get; set; }

    /// <summary>¿Abrir la misión va a cambiar de ticket en un proyecto compartido? (el IDE prepara antes la base del ticket)</summary>
    public bool CambiaDeTicket => _m.Proyecto.Length > 0 && Repo is { } r && !r.MisionPreparada(_m.Id);

    public List<LineaConsola> Preparar()
    {
        var r = new List<LineaConsola>();
        var rm = _m.Repositorio;
        if (rm is null && _m.Produccion is null) return r;
        var repo = Repo;
        var nueva = repo is null || !repo.MisionPreparada(_m.Id);
        CommitGit? ini = null;
        if (repo is null)
        {
            repo = _repo = RepositorioGit.Iniciar(_raiz);
            repo.Autor = Autor;
            repo.Mision = _m.Id;
            var hist = rm?.Historial ?? new List<CommitCompanero>();
            for (var i = 0; i < hist.Count; i++)
            {
                var h = hist[i];
                repo.AplicarCompanero(new CommitPendiente { Autor = h.Autor, Mensaje = h.Mensaje, Cambios = h.Cambios }, out _, escribir: false,
                    fecha: DateTime.Now.AddHours(-(hist.Count - i) * 5));
            }
            ini = repo.CommitDeTodo(rm?.AutorInicial ?? "Irene Vidal", rm?.MensajeInicial ?? "Estado del proyecto al recibir el ticket", DateTime.Now.AddMinutes(-30));
            repo.Etiquetar("referencia", ini.Id);
            repo.FijarReferencia(ini.Arbol);
            AplicarYa(repo, rm, r);
            if (rm?.InicialSubido ?? true) repo.MarcarSubido();
        }
        else if (nueva)
        {
            // proyecto compartido de la campaña: la historia sigue; el proyecto pasa a la referencia de este ticket
            // (fusionando con tu trabajo) y luego llegan sus commits ya hechos y los del remoto
            if (_m.Proyecto.Length > 0 && ArchivosMision is { } archivos)
            {
                var fusionados = new List<string>();
                var conflictos = new List<string>();
                var guardados = new List<string>();
                var etiqueta = _m.Tickets.FirstOrDefault()?.Codigo is { Length: > 0 } cod ? cod : $"misión {_m.Id}";
                var c = repo.Sincronizar(archivos, rm?.AutorInicial ?? "Irene Vidal", $"Preparo el entorno del ticket {etiqueta}", fusionados, conflictos, guardados,
                    DateTime.Now.AddMinutes(-30));
                ArchivosCambiados = true;
                r.Add(new($"📦 Ticket nuevo: {c.Autor} ha dejado el proyecto listo para «{_m.Titulo}» ({c.Corto}). La base de desarrollo tiene los datos del ticket.", "sql"));
                if (guardados.Count > 0) r.Add(new($"   Tenías cambios sin confirmar: están a salvo en el commit {guardados[0]} (git log).", "info"));
                if (fusionados.Count > 0) r.Add(new("   Fusionado con tus cambios: " + string.Join(", ", fusionados), "info"));
                if (conflictos.Count > 0)
                    r.Add(new($"   ⚠ Chocaba con tus cambios y manda la versión del ticket: {string.Join(", ", conflictos)}. La tuya sigue en la historia (git log, git show).", "pista"));
            }
            AplicarYa(repo, rm, r);
        }
        if (!nueva) return r;
        repo.AnadirPendientes(rm?.Remotos ?? new List<CommitCompanero>());
        repo.MarcarMision(_m.Id);
        if (ini is null && repo.Pendientes > 0)
            r.Add(new($"📥 Hay {repo.Pendientes} commit(s) nuevos de tus compañeros en origin: git fetch para verlos, git pull para bajarlos.", "pista"));
        if (_m.Produccion is { Desplegada: true } p)
        {
            if (ini is null && _m.Proyecto.Length > 0 && Produccion.Desplegada)
            {
                // ticket nuevo del proyecto compartido: producción pasa a la versión del ticket, con sus datos
                Produccion.PrepararConfig();
                Produccion.NuevaBase();
                var tip = repo.TipRemoto ?? repo.HeadCommit!;
                Produccion.Desplegar(repo, tip);
                repo.Desplegado = tip.Id;
            }
            else if (!Produccion.Desplegada)
            {
                Produccion.PrepararConfig();
                var tip = repo.TipRemoto ?? repo.HeadCommit!;
                // los últimos «Versiones» commits, desplegados en orden (para que haya una versión a la que volver)
                var cadena = repo.Cadena();
                var desde = cadena.FindIndex(c => c.Id == tip.Id);
                var versiones = cadena.Skip(Math.Max(0, desde)).Take(Math.Max(1, p.Versiones)).Reverse().ToList();
                foreach (var v in versiones) Produccion.Desplegar(repo, v);
                repo.Desplegado = tip.Id;
            }
            if (p.Caida.Length > 0) Produccion.CaidaInicial(p.Caida);
        }
        return r;
    }

    /// <summary>Commits de compañeros que ya están hechos al empezar (en tu carpeta y en origin).</summary>
    private static void AplicarYa(RepositorioGit repo, RepositorioMision? rm, List<LineaConsola> r)
    {
        var aplicados = rm?.Aplicados ?? new List<CommitCompanero>();
        for (var i = 0; i < aplicados.Count; i++)
        {
            var a = aplicados[i];
            if (repo.AplicarCompanero(new CommitPendiente { Autor = a.Autor, Mensaje = a.Mensaje, Cambios = a.Cambios }, out var conflicto,
                    fecha: DateTime.Now.AddMinutes(-20 + i * 5)) is null)
                r.Add(new($"El commit «{a.Mensaje}» de {a.Autor} no encaja con tu versión de {conflicto}. Usa «Restaurar proyecto» para volver a la referencia de la misión.", "error"));
        }
    }

    // ══════════════════════════════ órdenes ══════════════════════════════

    public List<LineaConsola> Ejecutar(string linea)
    {
        ArchivosCambiados = false;
        Ordenes.Add(linea.Trim());
        List<string> t;
        try { t = Palabras(linea.Trim()); }
        catch (FormatException ex) { return new List<LineaConsola> { new(ex.Message, "error") }; }
        if (t.Count == 0) return new List<LineaConsola>();
        var orden = t[0].ToLowerInvariant();
        var args = t.Skip(1).ToList();
        try
        {
            switch (orden)
            {
                case "git": return Git(args);
                case "forja": return args.Count > 0 && args[0].ToLowerInvariant() == "rollback" ? Rollback() : Desplegar();
                case "servidor": return Servidor(args);
                case "firewall": return Produccion.Firewall(args);
                case "secretos": return Produccion.Secretos(args);
                case "metricas": return Produccion.Metricas();
                case "cache": return Cache(args);
                case "eventos": return Eventos.Orden(args);
                case "simulacro": return Eventos.Simulacro(args);
                default: return new List<LineaConsola> { new("No entiendo esa orden. " + Ayuda, "pista") };
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.IO.IOException or UnauthorizedAccessException)
        {
            return new List<LineaConsola> { new("Error: " + ex.Message, "error") };
        }
        finally
        {
            // cada orden puede resolver un paso del evento en vivo (firewall, secretos, reinicio, despliegue…)
            if (orden is not ("eventos" or "simulacro")) Eventos.Comprobar();
        }
    }

    private List<LineaConsola> Git(List<string> args)
    {
        if (args.Count > 0 && args[0] == "init")
        {
            if (Repo is not null) return new List<LineaConsola> { new("Ya hay un repositorio en este proyecto (.historial/).", "info") };
            _repo = RepositorioGit.Iniciar(_raiz);
            _ = Repo;
            return new List<LineaConsola>
            {
                new("Repositorio vacío creado en .historial/ (rama main).", "exito"),
                new("Siguiente: revisa .gitignore (que .env y *.db no se suban), git add . y git commit -m \"Primer commit\".", "pista")
            };
        }
        var repo = Repo;
        if (repo is null)
            return new List<LineaConsola> { new("Este proyecto no tiene repositorio todavía: git init", "pista") };
        repo.Desplegado = Produccion.Estado.Version;
        var r = repo.Orden(args);
        ArchivosCambiados = repo.ArchivosCambiados;
        return r;
    }

    private List<LineaConsola> Desplegar()
    {
        var repo = Repo;
        if (repo is null)
            return new List<LineaConsola> { new("Producción despliega desde el repositorio: git init, git add ., git commit -m \"…\" y git push.", "pista") };
        var tip = repo.TipRemoto;
        if (tip is null)
            return new List<LineaConsola> { new("No hay nada en origin/main que desplegar: haz commit y git push primero.", "error") };
        var r = new List<LineaConsola>();
        if (repo.SinSubir > 0)
            r.Add(new($"⚠ Tienes {repo.SinSubir} commit(s) sin subir: producción despliega lo que hay en origin/main ({tip.Corto}). Haz git push para desplegar tus cambios.", "pista"));
        if (repo.HayCambios()) r.Add(new("⚠ Los cambios sin commit de tu carpeta no se despliegan.", "pista"));
        if (repo.Pendientes > 0) r.Add(new($"(origin tiene además {repo.Pendientes} commit(s) de tus compañeros que no has bajado: no van en este despliegue)", "info"));
        r.AddRange(Produccion.Desplegar(repo, tip));
        repo.Desplegado = tip.Id;
        return r;
    }

    private List<LineaConsola> Rollback()
    {
        var repo = Repo;
        if (repo is null) return new List<LineaConsola> { new("No hay repositorio: no hay versiones a las que volver.", "error") };
        var r = Produccion.Rollback(repo);
        repo.Desplegado = Produccion.Estado.Version;
        return r;
    }

    private List<LineaConsola> Servidor(List<string> args)
    {
        var sub = args.Count > 0 ? args[0].ToLowerInvariant() : "estado";
        var resto = args.Skip(1).ToList();
        switch (sub)
        {
            case "estado" or "status": return Produccion.Informe();
            case "reiniciar" or "restart": return Produccion.Reiniciar();
            case "config" or "env": return Produccion.Config(resto);
            case "metricas": return Produccion.Metricas();
            case "disco" or "df": return Produccion.Disco();
            case "logs" or "log" when resto.Count > 0 && resto[0] is "rotar" or "rotate": return Produccion.RotarLogs();
            case "logs" or "log":
                {
                    var n = 30;
                    for (var i = 0; i < resto.Count; i++)
                        if (resto[i] is "-n" && i + 1 < resto.Count && int.TryParse(resto[i + 1], out var v)) n = v;
                        else if (resto[i].StartsWith('-') && int.TryParse(resto[i][1..], out var v2)) n = v2;
                    var r = Produccion.Logs(n);
                    if (resto.Contains("-f") || resto.Contains("--follow"))
                    {
                        SeguirLogs = !SeguirLogs;
                        r.Add(new(SeguirLogs ? "(siguiendo los registros de producción en vivo · servidor logs -f otra vez para parar)" : "(ya no se siguen los registros)", "pista"));
                    }
                    return r;
                }
            default: return new List<LineaConsola> { new("servidor estado · servidor logs [-n 50] [-f] · servidor logs rotar · servidor reiniciar · servidor config [CLAVE=valor] · servidor metricas · servidor disco", "pista") };
        }
    }

    private List<LineaConsola> Cache(List<string> args)
    {
        if (args.Count == 0 || args[0] is not ("limpiar" or "flush" or "vaciar"))
            return new List<LineaConsola> { new("cache limpiar · vacía la caché Redis de la aplicación", "pista") };
        var cfg = Produccion.Estado.Config;
        var env = Produccion.LeerEnv(System.IO.Path.Combine(_raiz, ".env"));
        if (!cfg.ContainsKey("REDIS_URL") && !env.ContainsKey("REDIS_URL"))
            return new List<LineaConsola> { new("Esta aplicación no usa Redis (no hay REDIS_URL en el .env): no hay caché que limpiar.", "info") };
        var host = _crearHost(_raiz, CancellationToken.None);
        using var redis = host.Redis?.Invoke();
        if (redis is null) return new List<LineaConsola> { new("Redis no está disponible.", "error") };
        redis.Ejecutar("FLUSHDB");
        Produccion.Log("WARN caché Redis vaciada");
        return new List<LineaConsola> { new($"🧹 Caché vaciada ({redis.Descripcion}). Las próximas peticiones vuelven a la base de datos.", "exito") };
    }

    // ══════════════════════════════ objetivos ══════════════════════════════

    /// <summary>Evalúa un objetivo git, despliegue, servidor o consola. <paramref name="detalle"/> explica por qué no se cumple.</summary>
    public bool Evaluar(MissionObjective o, out string detalle)
    {
        detalle = "";
        if (o.EsConsola)
        {
            var texto = string.Join("\n", Ejecutar(o.CheckSql).Select(l => l.Texto));
            Ordenes.RemoveAt(Ordenes.Count - 1);
            var contiene = o.FilasEsperadas.SelectMany(f => f).All(t => TextoFlexible.Contiene(texto, t));
            var ok = o.Negado ? !contiene : contiene;
            if (!ok) detalle = $"«{o.CheckSql}» no da lo esperado";
            return ok;
        }
        if (o.EsGit)
        {
            var repo = Repo;
            if (repo is null) { detalle = "el proyecto no tiene repositorio (git init)"; return false; }
            var mios = repo.Cadena().Where(c => c.DelJugador && c.Mision == _m.Id).ToList();
            if (o.Limpio && repo.HayCambios()) { detalle = "hay cambios sin commit (git status)"; return false; }
            if (o.SinPendientes && repo.Pendientes > 0) { detalle = $"faltan {repo.Pendientes} commit(s) de tus compañeros (git pull)"; return false; }
            if (o.Subido && (repo.HeadCommit is null || repo.SinSubir > 0)) { detalle = $"{repo.SinSubir} commit(s) sin subir (git push)"; return false; }
            if (o.CommitsMinimos is { } n && mios.Count < n) { detalle = $"llevas {mios.Count} commit(s) tuyos de {n}"; return false; }
            if (o.MensajeContiene.Length > 0 && !mios.Any(c => c.Mensaje.Contains(o.MensajeContiene, StringComparison.OrdinalIgnoreCase)))
            { detalle = $"ningún commit tuyo menciona «{o.MensajeContiene}»"; return false; }
            foreach (var ruta in o.NoEnHistorial)
                if (repo.Cadena().Any(c => c.Arbol.ContainsKey(ruta))) { detalle = $"«{ruta}» sigue en la historia del repositorio"; return false; }
            foreach (var ruta in o.NoEnHead)
                if (repo.ArbolHead.ContainsKey(ruta)) { detalle = $"«{ruta}» sigue en el último commit (git rm --cached {ruta})"; return false; }
            return true;
        }
        var prod = Produccion;
        if (o.EsServidor)
        {
            if (o.EnLinea && !prod.EnLinea) { detalle = prod.Desplegada ? "producción está caída" : "producción no está desplegada"; return false; }
            foreach (var ip in o.IpBloqueada)
                if (!prod.Estado.Firewall.Contains(ip)) { detalle = $"{ip} no está bloqueada en el firewall"; return false; }
            foreach (var k in o.SecretoRotado)
                if (!prod.Rotado(k)) { detalle = prod.Estado.ConfigPendiente ? $"{k} rotado pero falta servidor reiniciar" : $"{k} no se ha rotado"; return false; }
            return true;
        }
        if (o.EsDespliegue)
        {
            if (!prod.EnLinea) { detalle = prod.Desplegada ? "producción está caída: " + prod.Estado.Motivo : "producción no está desplegada"; return false; }
            if (o.DesplegadoUltimo)
            {
                var tip = Repo?.TipRemoto;
                if (tip is null || prod.Estado.Version != tip.Id) { detalle = "producción no ejecuta tu último commit subido (git push y forja desplegar)"; return false; }
                // lo desplegado tiene que llevar trabajo tuyo de este ticket (al empezar, producción ya ejecuta lo de origin)
                if (!Repo!.Cadena().SkipWhile(c => c.Id != tip.Id).Any(c => c.DelJugador && c.Mision == _m.Id))
                { detalle = "producción todavía no lleva ningún commit tuyo de este ticket"; return false; }
            }
            if (o.Peticion is { } p)
            {
                var req = SolicitudHttp.Crear(p.Metodo, p.Ruta, p.Cuerpo.ToDictionary(kv => kv.Key, kv => (object?)kv.Value), p.Ip);
                foreach (var (k, v) in p.Cabeceras) req.Cabeceras[k] = v;
                var resp = prod.Atender(req);
                var cont = o.FilasEsperadas.SelectMany(f => f).All(t => TextoFlexible.Contiene(resp.Cuerpo, t));
                var ok = resp.Estado == o.EstadoEsperado && (o.Negado ? !cont || o.FilasEsperadas.Count == 0 : cont);
                if (!ok) detalle = $"producción responde {resp.Estado} a {p.Metodo} {p.Ruta}";
                return ok;
            }
            return true;
        }
        detalle = "tipo de objetivo no es de equipo";
        return false;
    }

    public void Soltar() => _prod?.Soltar();

    public void Dispose() => _prod?.Dispose();
}
