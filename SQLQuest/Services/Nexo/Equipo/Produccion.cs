// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using SQLQuest.Models;

namespace SQLQuest.Services.Nexo.Equipo;

/// <summary>Lo que se guarda en .produccion/estado.json.</summary>
public sealed class EstadoProduccion
{
    /// <summary>Commit que ejecuta producción (null = nunca desplegada).</summary>
    public string? Version { get; set; }
    public string Mensaje { get; set; } = "";
    public DateTime? Desplegado { get; set; }
    /// <summary>Versiones desplegadas, la última es la actual (forja rollback vuelve a la anterior).</summary>
    public List<string> Versiones { get; set; } = new();
    /// <summary>Archivos que puso el último despliegue (para quitar los que ya no están).</summary>
    public List<string> Archivos { get; set; } = new();
    public bool Caida { get; set; }
    public string Motivo { get; set; } = "";
    public DateTime? CaidaDesde { get; set; }
    public double SegundosCaida { get; set; }
    public int Peticiones { get; set; }
    public int Errores { get; set; }
    public int Bloqueadas { get; set; }
    public int UsuariosAfectados { get; set; }
    public List<string> Firewall { get; set; } = new();
    /// <summary>Configuración (.env) de producción: vive en el servidor, no en el repositorio.</summary>
    public Dictionary<string, string> Config { get; set; } = new();
    /// <summary>Valores de los secretos al preparar la misión (para saber si se han rotado).</summary>
    public Dictionary<string, string> ConfigInicial { get; set; } = new();
    /// <summary>La configuración cambió y aún no se ha reiniciado ni desplegado.</summary>
    public bool ConfigPendiente { get; set; }
    public List<string> Logs { get; set; } = new();
    public int Reinicios { get; set; }
    /// <summary>El disco del servidor está lleno (evento en vivo): no arranca hasta «servidor logs rotar».</summary>
    public bool DiscoLleno { get; set; }
}

/// <summary>
/// El servidor de producción de la misión (simulado, dentro del juego): ejecuta la versión DESPLEGADA del código (un
/// commit del repositorio, copiado en <c>.produccion/app/</c>), con su propio .env y, en SQLite, su propia base. Los
/// despliegues pueden tumbarlo (la comprobación de salud falla y los usuarios reciben errores) y «forja rollback»
/// vuelve a la versión anterior. También tiene firewall, configuración/secretos, registros y métricas.
/// </summary>
public sealed class Produccion : IDisposable
{
    public const string Carpeta = RepositorioGit.CarpetaProduccion;
    private const int MaxLogs = 300;

    private readonly string _raizProyecto;
    private readonly Mission _mision;
    private readonly Func<string, CancellationToken, NexoHost> _crearHost;
    private readonly object _candado = new();
    private EstadoProduccion _e;
    private ServidorForja? _srv;
    private int _erroresSeguidos;
    private int _turnoTrafico;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    /// <summary>Línea nueva en los registros de producción (para «servidor logs -f»).</summary>
    public event Action<string>? LineaLog;

    public Produccion(string raizProyecto, Mission mision, Func<string, CancellationToken, NexoHost> crearHost)
    {
        _raizProyecto = raizProyecto;
        _mision = mision;
        _crearHost = crearHost;
        _e = ArchivoSeguro.Leer(RutaEstado, t => JsonSerializer.Deserialize<EstadoProduccion>(t, Json), out _) ?? new EstadoProduccion();
    }

    public string RaizApp => Path.Combine(_raizProyecto, Carpeta, "app");
    private string RutaEstado => Path.Combine(_raizProyecto, Carpeta, "estado.json");
    public EstadoProduccion Estado { get { lock (_candado) return _e; } }
    public bool Desplegada => _e.Version is not null;
    public bool EnLinea => Desplegada && !_e.Caida;
    public double SegundosCaida => _e.SegundosCaida + (_e.Caida && _e.CaidaDesde is { } d ? (DateTime.Now - d).TotalSeconds : 0);

    private void Guardar()
    {
        Directory.CreateDirectory(Path.Combine(_raizProyecto, Carpeta));
        ArchivoSeguro.Escribir(RutaEstado, JsonSerializer.Serialize(_e, Json), conCopia: false);
    }

    public void Log(string linea)
    {
        var l = $"{DateTime.Now:HH:mm:ss} {linea}";
        lock (_candado)
        {
            _e.Logs.Add(l);
            if (_e.Logs.Count > MaxLogs) _e.Logs.RemoveRange(0, _e.Logs.Count - MaxLogs);
        }
        LineaLog?.Invoke(l);
    }

    private void Caer(string motivo)
    {
        if (!_e.Caida) { _e.Caida = true; _e.CaidaDesde = DateTime.Now; }
        _e.Motivo = motivo;
        Log("CRIT servicio caído: " + motivo);
    }

    private void Levantar()
    {
        if (_e.Caida && _e.CaidaDesde is { } d) _e.SegundosCaida += (DateTime.Now - d).TotalSeconds;
        if (_e.Caida) Log("INFO servicio restablecido");
        _e.Caida = false;
        _e.CaidaDesde = null;
        _e.Motivo = "";
        _erroresSeguidos = 0;
    }

    // ══════════════════════════════ preparación ══════════════════════════════

    /// <summary>Configuración inicial de producción: el .env del proyecto con APP_ENTORNO=produccion y lo que pida la misión.</summary>
    public void PrepararConfig()
    {
        lock (_candado)
        {
            var cfg = LeerEnv(Path.Combine(_raizProyecto, ".env"));
            cfg["APP_ENTORNO"] = "produccion";
            foreach (var (k, v) in _mision.Produccion?.Config ?? new Dictionary<string, string>()) cfg[k] = v;
            _e.Config = cfg;
            _e.ConfigInicial = new Dictionary<string, string>(cfg);
            foreach (var l in _mision.Produccion?.Logs ?? new List<string>()) _e.Logs.Add(l);
            Guardar();
        }
    }

    public static Dictionary<string, string> LeerEnv(string ruta)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!File.Exists(ruta)) return d;
        foreach (var bruta in File.ReadAllLines(ruta))
        {
            var l = bruta.Trim();
            if (l.Length == 0 || l.StartsWith('#')) continue;
            var i = l.IndexOf('=');
            if (i <= 0) continue;
            d[l[..i].Trim()] = l[(i + 1)..].Trim().Trim('"');
        }
        return d;
    }

    private void EscribirEnv()
    {
        var sb = new StringBuilder("# .env de PRODUCCIÓN (vive en el servidor, no en el repositorio)\n");
        foreach (var (k, v) in _e.Config) sb.Append(k).Append('=').Append(v).Append('\n');
        Directory.CreateDirectory(RaizApp);
        File.WriteAllText(Path.Combine(RaizApp, ".env"), sb.ToString());
    }

    // ══════════════════════════════ despliegue ══════════════════════════════

    /// <summary>
    /// Pone en producción un commit: copia sus archivos, escribe el .env del servidor, migra y comprueba la salud.
    /// Si algo falla, producción queda CAÍDA con esa versión (hasta un despliegue que funcione o un rollback).
    /// </summary>
    public List<LineaConsola> Desplegar(RepositorioGit repo, CommitGit commit, bool registrar = true)
    {
        var r = new List<LineaConsola>();
        lock (_candado)
        {
            r.Add(new($"→ Desplegando {commit.Corto} «{commit.Mensaje}» ({commit.Autor})…", "sql"));
            _srv?.Soltar();
            // archivos del commit (y fuera los del despliegue anterior que ya no están)
            Directory.CreateDirectory(RaizApp);
            var nuevos = new HashSet<string>(commit.Arbol.Keys);
            foreach (var viejo in _e.Archivos.Where(a => !nuevos.Contains(a)))
            {
                var c = Path.Combine(RaizApp, viejo);
                if (File.Exists(c)) File.Delete(c);
            }
            foreach (var (ruta, bytes) in repo.Contenido(commit))
            {
                var c = Path.GetFullPath(Path.Combine(RaizApp, ruta));
                if (!c.StartsWith(Path.GetFullPath(RaizApp), StringComparison.Ordinal)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(c)!);
                File.WriteAllBytes(c, bytes);
            }
            _e.Archivos = nuevos.ToList();
            if (_e.Config.Count == 0) PrepararConfig();
            EscribirEnv();
            _e.ConfigPendiente = false;
            // SQLite: producción tiene sus propias bases (banco.db, réplicas…); el primer despliegue arranca con los datos de la misión
            foreach (var bdDev in Directory.GetFiles(_raizProyecto, "*.db"))
            {
                var bdProd = Path.Combine(RaizApp, Path.GetFileName(bdDev));
                if (!File.Exists(bdProd)) File.Copy(bdDev, bdProd);
            }
            _e.Version = commit.Id;
            _e.Mensaje = commit.Mensaje;
            _e.Desplegado = DateTime.Now;
            if (registrar) _e.Versiones.Add(commit.Id);
            Log($"INFO despliegue {commit.Corto} «{commit.Mensaje}»");
            _srv?.Dispose();
            _srv = new ServidorForja(RaizApp, ct => _crearHost(RaizApp, ct));
            ComprobarSalud(r, migrar: true);
            Guardar();
        }
        return r;
    }

    /// <summary>Ticket nuevo en el proyecto compartido: producción olvida sus bases y el próximo despliegue copia las del ticket.</summary>
    public void NuevaBase()
    {
        lock (_candado)
        {
            _srv?.Soltar();
            if (!Directory.Exists(RaizApp)) return;
            foreach (var f in Directory.GetFiles(RaizApp, "*.db*"))
                try { File.Delete(f); } catch { /* se pisa en el próximo despliegue */ }
        }
    }

    /// <summary>Vuelve a desplegar la versión anterior.</summary>
    public List<LineaConsola> Rollback(RepositorioGit repo)
    {
        lock (_candado)
        {
            if (_e.Versiones.Count < 2)
                return new List<LineaConsola> { new("No hay una versión anterior a la que volver.", "error") };
            var actual = _e.Versiones[^1];
            _e.Versiones.RemoveAt(_e.Versiones.Count - 1);
            var anterior = repo.Commit(_e.Versiones[^1]);
            if (anterior is null) { _e.Versiones.Add(actual); return new List<LineaConsola> { new("La versión anterior ya no está en el repositorio.", "error") }; }
            Log($"WARN rollback {actual[..7]} → {anterior.Corto}");
            var r = new List<LineaConsola> { new($"↩ Rollback: de {actual[..7]} a {anterior.Corto}.", "pista") };
            r.AddRange(Desplegar(repo, anterior, registrar: false));
            return r;
        }
    }

    /// <summary>Reinicia el proceso de producción: relee el .env del servidor y repite la comprobación de salud.</summary>
    public List<LineaConsola> Reiniciar()
    {
        var r = new List<LineaConsola>();
        lock (_candado)
        {
            if (!Desplegada) { r.Add(new("Producción todavía no tiene ninguna versión: forja desplegar.", "error")); return r; }
            _e.Reinicios++;
            EscribirEnv();
            _e.ConfigPendiente = false;
            _srv?.Dispose();
            _srv = new ServidorForja(RaizApp, ct => _crearHost(RaizApp, ct));
            Log("INFO reinicio del servicio");
            r.Add(new("↻ Reiniciando el servicio…", "sql"));
            ComprobarSalud(r, migrar: false);
            Guardar();
        }
        return r;
    }

    private ServidorForja Servidor()
    {
        if (_srv is null)
        {
            if (Desplegada) EscribirEnv();
            _srv = new ServidorForja(RaizApp, ct => _crearHost(RaizApp, ct));
        }
        return _srv;
    }

    private void ComprobarSalud(List<LineaConsola> r, bool migrar)
    {
        if (_e.DiscoLleno)
        {
            Caer("disco lleno: no queda espacio para los registros ni para la base");
            r.Add(new("✖ El disco del servidor está al 100 %: la app no puede escribir y no arranca.", "error"));
            r.Add(new("🔴 PRODUCCIÓN CAÍDA. Libera espacio (servidor disco · servidor logs rotar) y vuelve a reiniciar.", "error"));
            return;
        }
        var srv = Servidor();
        var errores = srv.ConApp(app => app.ErroresCarga.ToList());
        if (errores.Count > 0)
        {
            var e = errores[0];
            Caer($"la app no arranca: {e.Archivo}:{e.Linea} {e.Mensaje}");
            r.Add(new($"✖ La app no arranca en producción: {e.Archivo}:{e.Linea} {e.Tipo}: {e.Mensaje}", "error"));
            r.Add(new("🔴 PRODUCCIÓN CAÍDA. Arregla y despliega otra vez, o vuelve atrás con forja rollback.", "error"));
            return;
        }
        if (migrar)
        {
            var mig = srv.ConApp(app => app.Migrar());
            if (!mig.Exito)
            {
                var e = mig.Errores.FirstOrDefault();
                Caer("fallan las migraciones: " + (e?.Mensaje ?? "error"));
                r.Add(new($"✖ Las migraciones fallan en producción: {e?.Archivo}:{e?.Linea} {e?.Mensaje}", "error"));
                r.Add(new("🔴 PRODUCCIÓN CAÍDA.", "error"));
                return;
            }
            if (mig.SqlEjecutado.Count > 0) r.Add(new($"  migraciones: {mig.SqlEjecutado.Count} sentencia(s)", "info"));
        }
        var peticiones = _mision.Produccion?.Salud is { Count: > 0 } s
            ? s.Select(p => (p.Metodo, p.Ruta)).ToList()
            : new List<(string, string)> { ("GET", srv.ConApp(app => app.Rutas.Any(x => x.Patron == "/salud")) ? "/salud" : "/") };
        foreach (var (metodo, ruta) in peticiones)
        {
            var req = SolicitudHttp.Crear(metodo, ruta, null, "127.0.0.1");
            req.Cabeceras["User-Agent"] = "comprobacion-salud";
            var resp = srv.Atender(req);
            r.Add(new($"  salud: {metodo} {ruta} → {resp.Estado}", resp.Estado >= 500 ? "error" : "info"));
            if (resp.Estado >= 500)
            {
                var e = resp.Errores.FirstOrDefault();
                Caer($"{metodo} {ruta} responde {resp.Estado}" + (e is null ? "" : $" ({e.Archivo}:{e.Linea} {e.Mensaje})"));
                if (e is not null) r.Add(new($"    {e.Archivo}:{e.Linea} {e.Tipo}: {e.Mensaje}", "error"));
                r.Add(new("🔴 PRODUCCIÓN CAÍDA: la comprobación de salud falla. Los usuarios están recibiendo errores. Arregla y despliega, o forja rollback.", "error"));
                return;
            }
        }
        Levantar();
        r.Add(new($"🟢 Producción en línea con {_e.Version?[..7]} «{_e.Mensaje}».", "exito"));
    }

    // ══════════════════════════════ peticiones ══════════════════════════════

    /// <summary>Una petición a producción: firewall, caída y, si todo va bien, la app desplegada.</summary>
    public RespuestaHttp Atender(SolicitudHttp req, bool usuario = false)
    {
        lock (_candado)
        {
            _e.Peticiones++;
            RespuestaHttp r;
            if (!Desplegada) r = Simple(503, "Producción todavía no tiene ninguna versión desplegada (forja desplegar).");
            else if (_e.Firewall.Contains(req.Ip))
            {
                _e.Bloqueadas++;
                r = Simple(403, "Bloqueado por el firewall.");
            }
            else if (_e.Caida)
            {
                _e.Errores++;
                if (usuario) _e.UsuariosAfectados++;
                r = Simple(503, "Servicio no disponible: " + _e.Motivo);
            }
            else
            {
                r = Servidor().Atender(req);
                if (r.Estado >= 500)
                {
                    _e.Errores++;
                    if (usuario) _e.UsuariosAfectados++;
                    if (++_erroresSeguidos >= 5) Caer("errores 500 continuos en " + req.Ruta);
                }
                else _erroresSeguidos = 0;
            }
            var e = r.Errores.FirstOrDefault();
            Log($"{(r.Estado >= 500 ? "ERROR" : r.Estado >= 400 ? "WARN " : "INFO ")} {req.Ip} \"{req.Metodo} {req.Ruta}\" {r.Estado} {r.Duracion.TotalMilliseconds:0}ms"
                + (e is null ? "" : $" · {e.Archivo}:{e.Linea} {e.Mensaje}"));
            if (_e.Peticiones % 10 == 0) Guardar();
            return r;
        }
    }

    private static RespuestaHttp Simple(int estado, string texto) => new()
    {
        Estado = estado,
        Cuerpo = JsonSerializer.Serialize(new Dictionary<string, string> { ["error"] = texto }),
        TipoContenido = "application/json"
    };

    /// <summary>La siguiente petición de los usuarios simulados (la lista de la misión, o GET /).</summary>
    public (SolicitudHttp Req, RespuestaHttp Resp)? TraficoUsuario()
    {
        if (!Desplegada) return null;
        var lista = _mision.Produccion?.Trafico is { Count: > 0 } t ? t : new List<PeticionSimulada> { new() { Ruta = "/", Ip = "88.12.40.7" } };
        var p = lista[_turnoTrafico++ % lista.Count];
        var req = SolicitudHttp.Crear(p.Metodo, p.Ruta, p.Cuerpo.ToDictionary(kv => kv.Key, kv => (object?)kv.Value), p.Ip);
        foreach (var (k, v) in p.Cabeceras) req.Cabeceras[k] = v;
        return (req, Atender(req, usuario: true));
    }

    // ══════════════════════════════ firewall y configuración ══════════════════════════════

    public List<LineaConsola> Firewall(IReadOnlyList<string> args)
    {
        var r = new List<LineaConsola>();
        lock (_candado)
        {
            var orden = args.Count > 0 ? args[0] : "lista";
            if (orden is "lista" or "list" or "estado")
            {
                r.Add(new(_e.Firewall.Count == 0 ? "Firewall: ninguna IP bloqueada." : "IPs bloqueadas: " + string.Join(", ", _e.Firewall), "info"));
                return r;
            }
            if (args.Count < 2 || !System.Net.IPAddress.TryParse(args[1], out _))
            {
                r.Add(new("firewall bloquear <ip> · firewall desbloquear <ip> · firewall lista", "pista"));
                return r;
            }
            var ip = args[1];
            if (orden is "bloquear" or "block" or "deny")
            {
                if (ip is "127.0.0.1" or "::1") { r.Add(new("No te bloquees a ti mismo (127.0.0.1).", "error")); return r; }
                if (!_e.Firewall.Contains(ip)) _e.Firewall.Add(ip);
                Log("WARN firewall bloquea " + ip);
                r.Add(new($"🛡 {ip} bloqueada: sus peticiones reciben 403 sin llegar a la app.", "exito"));
            }
            else if (orden is "desbloquear" or "allow" or "unblock")
            {
                _e.Firewall.Remove(ip);
                Log("INFO firewall desbloquea " + ip);
                r.Add(new($"{ip} desbloqueada.", "exito"));
            }
            else r.Add(new("firewall bloquear <ip> · firewall desbloquear <ip> · firewall lista", "pista"));
            Guardar();
        }
        return r;
    }

    private static readonly string[] PalabrasSecreto = { "CLAVE", "SECRET", "TOKEN", "PASS", "KEY", "URL" };
    private static bool EsSecreto(string k) => PalabrasSecreto.Any(p => k.Contains(p, StringComparison.OrdinalIgnoreCase));
    private static string Ocultar(string k, string v) => !EsSecreto(k) || v.Length <= 4 ? v : v[..Math.Min(4, v.Length / 4)] + new string('•', Math.Min(12, v.Length - 4));

    /// <summary>servidor config (lista) · servidor config CLAVE=valor</summary>
    public List<LineaConsola> Config(IReadOnlyList<string> args)
    {
        var r = new List<LineaConsola>();
        lock (_candado)
        {
            if (_e.Config.Count == 0) PrepararConfig();
            if (args.Count == 0)
            {
                r.Add(new(".env de producción (los secretos, ocultos):", "info"));
                foreach (var (k, v) in _e.Config) r.Add(new($"  {k}={Ocultar(k, v)}", "tabla"));
                if (_e.ConfigPendiente) r.Add(new("⚠ Hay cambios sin aplicar: servidor reiniciar.", "pista"));
                return r;
            }
            var asignacion = string.Join(' ', args);
            var i = asignacion.IndexOf('=');
            if (i <= 0) { r.Add(new("servidor config CLAVE=valor (sin espacios alrededor del =)", "pista")); return r; }
            var clave = asignacion[..i].Trim();
            var valor = asignacion[(i + 1)..].Trim().Trim('"');
            if (!System.Text.RegularExpressions.Regex.IsMatch(clave, "^[A-Z][A-Z0-9_]*$")) { r.Add(new("Las claves del .env van en MAYÚSCULAS_CON_GUIONES.", "error")); return r; }
            _e.Config[clave] = valor;
            _e.ConfigPendiente = true;
            Log($"INFO config {clave} cambiada");
            Guardar();
            r.Add(new($"{clave} actualizada en el .env de producción. Se aplica al reiniciar: servidor reiniciar.", "exito"));
        }
        return r;
    }

    /// <summary>secretos lista · secretos rotar CLAVE (nuevo valor aleatorio en producción y en tu .env)</summary>
    public List<LineaConsola> Secretos(IReadOnlyList<string> args)
    {
        var r = new List<LineaConsola>();
        lock (_candado)
        {
            if (_e.Config.Count == 0) PrepararConfig();
            if (args.Count == 0 || args[0] is "lista" or "list")
            {
                var secretos = _e.Config.Where(kv => EsSecreto(kv.Key)).ToList();
                r.Add(new(secretos.Count == 0 ? "No hay secretos en el .env de producción." : "Secretos de producción:", "info"));
                foreach (var (k, v) in secretos)
                    r.Add(new($"  {k}={Ocultar(k, v)}{(Rotado(k) ? "  (rotado)" : "")}", "tabla"));
                r.Add(new("secretos rotar <CLAVE> genera uno nuevo (en producción y en tu .env).", "pista"));
                return r;
            }
            if (args[0] is not ("rotar" or "rotate") || args.Count < 2) { r.Add(new("secretos lista · secretos rotar <CLAVE>", "pista")); return r; }
            var clave = args[1];
            if (!_e.Config.ContainsKey(clave)) { r.Add(new($"{clave} no está en el .env de producción (mira secretos lista).", "error")); return r; }
            if (clave.EndsWith("URL", StringComparison.OrdinalIgnoreCase))
            {
                r.Add(new($"{clave} es una dirección: cámbiala con servidor config {clave}=… (la contraseña de la base se cambia en la base).", "pista"));
                return r;
            }
            var nuevo = "bx_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            _e.Config[clave] = nuevo;
            _e.ConfigPendiente = true;
            // también en el .env de desarrollo (si lo tiene), para que todo siga funcionando en local
            var envDev = Path.Combine(_raizProyecto, ".env");
            if (File.Exists(envDev))
            {
                var lineas = File.ReadAllLines(envDev).Select(l => l.TrimStart().StartsWith(clave + "=", StringComparison.Ordinal) ? $"{clave}={nuevo}" : l).ToList();
                File.WriteAllLines(envDev, lineas);
            }
            Log($"WARN secreto {clave} rotado");
            Guardar();
            r.Add(new($"🔑 {clave} rotado: el valor filtrado ya no sirve en cuanto reinicies (servidor reiniciar). Tu .env local también se ha actualizado.", "exito"));
        }
        return r;
    }

    public bool Rotado(string clave) =>
        _e.Config.TryGetValue(clave, out var v) && _e.ConfigInicial.TryGetValue(clave, out var ini) && v != ini && !_e.ConfigPendiente;

    // ══════════════════════════════ estado, registros y métricas ══════════════════════════════

    public List<LineaConsola> Informe()
    {
        lock (_candado)
        {
            var r = new List<LineaConsola>();
            if (!Desplegada) { r.Add(new("⚪ Producción sin desplegar todavía (git push y forja desplegar).", "info")); return r; }
            r.Add(_e.Caida
                ? new($"🔴 PRODUCCIÓN CAÍDA · {_e.Motivo}", "error")
                : new("🟢 Producción EN LÍNEA", "exito"));
            r.Add(new($"  versión: {_e.Version![..7]} «{_e.Mensaje}» · desplegada {_e.Desplegado:HH:mm:ss}", "tabla"));
            r.Add(new($"  peticiones: {_e.Peticiones} · errores 5xx: {_e.Errores} · bloqueadas: {_e.Bloqueadas} · usuarios afectados: {_e.UsuariosAfectados}", "tabla"));
            r.Add(new($"  tiempo caída total: {SegundosCaida:0} s · reinicios: {_e.Reinicios} · firewall: {(_e.Firewall.Count == 0 ? "—" : string.Join(", ", _e.Firewall))}", "tabla"));
            if (_e.ConfigPendiente) r.Add(new("  ⚠ configuración cambiada sin aplicar: servidor reiniciar", "pista"));
            return r;
        }
    }

    public List<LineaConsola> Logs(int n)
    {
        lock (_candado)
        {
            var l = _e.Logs.TakeLast(Math.Clamp(n, 1, MaxLogs)).Select(x => new LineaConsola(x,
                x.Contains(" ERROR ") || x.Contains(" CRIT ") ? "error" : x.Contains(" WARN ") ? "pista" : "tabla")).ToList();
            if (l.Count == 0) l.Add(new("(registros vacíos)", "info"));
            return l;
        }
    }

    public List<LineaConsola> Metricas()
    {
        lock (_candado)
        {
            var total = Math.Max(1, _e.Peticiones);
            return new List<LineaConsola>
            {
                new($"peticiones {_e.Peticiones} · tasa de error {100.0 * _e.Errores / total:0.0} % · bloqueadas por el firewall {_e.Bloqueadas}", "tabla"),
                new($"disponibilidad: {(_e.Caida ? "CAÍDA ahora" : "en línea")} · {SegundosCaida:0} s caída en total · {_e.UsuariosAfectados} usuario(s) afectados", _e.Caida ? "error" : "tabla"),
            };
        }
    }

    // ══════════════════════════════ eventos en vivo ══════════════════════════════

    /// <summary>¿La versión desplegada tiene esta ruta (p. ej. POST /login)?</summary>
    public bool TieneRuta(string metodo, string patron)
    {
        lock (_candado)
        {
            if (!Desplegada) return false;
            try { return Servidor().ConApp(app => app.Rutas.Any(x => x.Metodo.Equals(metodo, StringComparison.OrdinalIgnoreCase) && x.Patron == patron)); }
            catch { return false; }
        }
    }

    /// <summary>Petición de comprobación interna (monitor): pasa por el firewall y la caída, pero no cuenta ni deja registro.</summary>
    public RespuestaHttp Sondear(SolicitudHttp req)
    {
        lock (_candado)
        {
            if (!Desplegada) return Simple(503, "sin desplegar");
            if (_e.Firewall.Contains(req.Ip)) return Simple(403, "Bloqueado por el firewall.");
            if (_e.Caida) return Simple(503, "Servicio no disponible: " + _e.Motivo);
            return Servidor().Atender(req);
        }
    }

    /// <summary>Evento «disco lleno»: los registros ocupan todo el disco y el servicio se cae.</summary>
    public void LlenarDisco()
    {
        lock (_candado)
        {
            _e.DiscoLleno = true;
            Log("CRIT disco /var al 100 %: no se pueden escribir registros");
            Caer("disco lleno: no queda espacio para los registros ni para la base");
            Guardar();
        }
    }

    /// <summary>servidor disco: espacio ocupado.</summary>
    public List<LineaConsola> Disco()
    {
        lock (_candado)
        {
            return _e.DiscoLleno
                ? new List<LineaConsola>
                {
                    new("/dev/sda1  20G  20G  0  100 %  /", "error"),
                    new("  /var/log/app  14G  ← registros sin rotar desde hace meses", "error"),
                    new("Libera espacio con servidor logs rotar (comprime y archiva los registros antiguos).", "pista"),
                }
                : new List<LineaConsola> { new("/dev/sda1  20G  7,4G  12G  38 %  /", "tabla"), new("  /var/log/app  0,3G", "tabla") };
        }
    }

    /// <summary>servidor logs rotar: archiva los registros antiguos y libera el disco.</summary>
    public List<LineaConsola> RotarLogs()
    {
        lock (_candado)
        {
            var antes = _e.DiscoLleno;
            _e.DiscoLleno = false;
            if (_e.Logs.Count > 20) _e.Logs.RemoveRange(0, _e.Logs.Count - 20);
            Log("INFO registros rotados: los antiguos, comprimidos en /var/log/app/archivo");
            Guardar();
            return new List<LineaConsola>
            {
                new(antes ? "🗜 Registros antiguos comprimidos y archivados: el disco baja al 41 %." : "🗜 Registros rotados (el disco no estaba lleno).", "exito"),
                new(antes && _e.Caida ? "El servicio sigue caído: servidor reiniciar para volver a arrancarlo." : "", "pista"),
            }.Where(l => l.Texto.Length > 0).ToList();
        }
    }

    /// <summary>Caída inicial de la misión (p. ej. «el proceso se colgó»).</summary>
    public void CaidaInicial(string motivo)
    {
        lock (_candado) { Caer(motivo); Guardar(); }
    }

    public void Dispose()
    {
        lock (_candado)
        {
            try { Guardar(); } catch { /* carpeta borrada */ }
            _srv?.Dispose();
            _srv = null;
        }
    }

    /// <summary>Suelta la app (y sus conexiones) antes de borrar o restaurar el proyecto.</summary>
    public void Soltar()
    {
        lock (_candado) { _srv?.Dispose(); _srv = null; }
    }
}
