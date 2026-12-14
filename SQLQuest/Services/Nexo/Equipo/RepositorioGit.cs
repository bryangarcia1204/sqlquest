// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SQLQuest.Models;

namespace SQLQuest.Services.Nexo.Equipo;

/// <summary>Un commit del repositorio simulado: el árbol completo (ruta → huella del contenido).</summary>
public sealed class CommitGit
{
    public string Id { get; set; } = "";
    public string? Padre { get; set; }
    public string Autor { get; set; } = "";
    public DateTime Fecha { get; set; }
    public string Mensaje { get; set; } = "";
    public Dictionary<string, string> Arbol { get; set; } = new();
    /// <summary>Lo hizo el jugador (y no un compañero ni la preparación de la misión).</summary>
    public bool DelJugador { get; set; }
    /// <summary>Misión durante la que se hizo (para «commits tuyos en esta misión»).</summary>
    public int Mision { get; set; }
    public string Corto => Id.Length >= 7 ? Id[..7] : Id;
}

/// <summary>Commit de un compañero que espera en el remoto a que hagas «git pull».</summary>
public sealed class CommitPendiente
{
    public string Autor { get; set; } = "";
    public string Mensaje { get; set; } = "";
    public List<CambioArchivo> Cambios { get; set; } = new();
}

/// <summary>Lo que se guarda en .historial/repo.json.</summary>
public sealed class DatosRepositorio
{
    public string? Head { get; set; }
    public Dictionary<string, string> Indice { get; set; } = new();
    public List<CommitGit> Commits { get; set; } = new();
    public Dictionary<string, string> Etiquetas { get; set; } = new();
    /// <summary>Commits que están en el remoto (origin/main).</summary>
    public HashSet<string> Remoto { get; set; } = new();
    public List<CommitPendiente> Pendientes { get; set; } = new();
    /// <summary>Misiones que ya prepararon este repositorio (proyecto compartido de la campaña).</summary>
    public List<int> Misiones { get; set; } = new();
    /// <summary>Árbol de referencia del ticket actual (ruta → huella): la base para fusionar el del siguiente ticket.</summary>
    public Dictionary<string, string> Referencia { get; set; } = new();
}

/// <summary>
/// Git simulado del juego, igual en Windows y Linux y sin git instalado: la historia vive en <c>.historial/</c> dentro
/// del proyecto (repo.json + objetos/ con el contenido de cada versión, sin duplicados). Una sola rama (main) y un
/// remoto (origin) donde los compañeros dejan sus commits, que llegan con «git pull» y pueden romper cosas.
/// Las órdenes devuelven líneas para la terminal; las que tocan archivos dejan <see cref="ArchivosCambiados"/> a true.
/// </summary>
public sealed class RepositorioGit
{
    public const string Carpeta = ".historial";
    public const string CarpetaProduccion = ".produccion";
    private const long MaxArchivo = 5_000_000;

    private readonly string _raiz;
    private DatosRepositorio _d;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    /// <summary>Nombre con el que firma el jugador.</summary>
    public string Autor { get; set; } = "Tú";
    /// <summary>Misión en curso (se anota en los commits del jugador).</summary>
    public int Mision { get; set; }
    /// <summary>La última orden cambió archivos del proyecto (el IDE recarga pestañas y servidor).</summary>
    public bool ArchivosCambiados { get; set; }
    /// <summary>Commit desplegado en producción (lo pone el entorno, para «git log»).</summary>
    public string? Desplegado { get; set; }

    private RepositorioGit(string raiz, DatosRepositorio d) { _raiz = raiz; _d = d; }

    public static bool Existe(string raiz) => File.Exists(Path.Combine(raiz, Carpeta, "repo.json"));

    public static RepositorioGit Abrir(string raiz)
    {
        var ruta = Path.Combine(raiz, Carpeta, "repo.json");
        var d = ArchivoSeguro.Leer(ruta, t => JsonSerializer.Deserialize<DatosRepositorio>(t, Json), out _) ?? new DatosRepositorio();
        return new RepositorioGit(raiz, d);
    }

    public static RepositorioGit Iniciar(string raiz)
    {
        Directory.CreateDirectory(Path.Combine(raiz, Carpeta, "objetos"));
        var r = new RepositorioGit(raiz, new DatosRepositorio());
        r.Guardar();
        return r;
    }

    public DatosRepositorio Datos => _d;
    public string Raiz => _raiz;

    private void Guardar()
    {
        Directory.CreateDirectory(Path.Combine(_raiz, Carpeta, "objetos"));
        ArchivoSeguro.Escribir(Path.Combine(_raiz, Carpeta, "repo.json"), JsonSerializer.Serialize(_d, Json), conCopia: false);
    }

    // ══════════════════════════════ objetos y árboles ══════════════════════════════

    private static string Huella(byte[] b) => Convert.ToHexString(SHA1.HashData(b)).ToLowerInvariant();

    /// <summary>Guarda un contenido en objetos/ (si no estaba) y devuelve su huella.</summary>
    public string GuardarObjeto(byte[] contenido)
    {
        var h = Huella(contenido);
        var ruta = Path.Combine(_raiz, Carpeta, "objetos", h);
        if (!File.Exists(ruta))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
            File.WriteAllBytes(ruta, contenido);
        }
        return h;
    }

    public string GuardarObjeto(string texto) => GuardarObjeto(Encoding.UTF8.GetBytes(texto));

    public byte[]? LeerObjeto(string huella)
    {
        var ruta = Path.Combine(_raiz, Carpeta, "objetos", huella);
        return File.Exists(ruta) ? File.ReadAllBytes(ruta) : null;
    }

    public string? LeerTexto(string? huella) => huella is null ? null : LeerObjeto(huella) is { } b ? Encoding.UTF8.GetString(b) : null;

    private static bool EsTexto(byte[] b) => b.Length < 2_000_000 && Array.IndexOf(b, (byte)0) < 0;

    public CommitGit? Commit(string? id) => id is null ? null : _d.Commits.FirstOrDefault(c => c.Id == id);
    public CommitGit? HeadCommit => Commit(_d.Head);
    public Dictionary<string, string> ArbolHead => HeadCommit?.Arbol ?? new Dictionary<string, string>();

    /// <summary>Commits de la historia actual, del último al primero.</summary>
    public List<CommitGit> Cadena()
    {
        var l = new List<CommitGit>();
        var vistos = new HashSet<string>();
        for (var c = HeadCommit; c is not null && vistos.Add(c.Id); c = Commit(c.Padre)) l.Add(c);
        return l;
    }

    /// <summary>Último commit de la historia que ya está en el remoto (origin/main).</summary>
    public CommitGit? TipRemoto => Cadena().FirstOrDefault(c => _d.Remoto.Contains(c.Id));

    public int SinSubir => Cadena().TakeWhile(c => !_d.Remoto.Contains(c.Id)).Count();
    public int Pendientes => _d.Pendientes.Count;

    // ══════════════════════════════ árbol de trabajo ══════════════════════════════

    private List<(string Patron, bool Negado)> Reglas()
    {
        var gi = Path.Combine(_raiz, ".gitignore");
        return ReglasDe(File.Exists(gi) ? File.ReadAllText(gi) : "");
    }

    private static List<(string Patron, bool Negado)> ReglasDe(string texto)
    {
        var l = new List<(string, bool)>();
        foreach (var bruta in texto.Replace("\r\n", "\n").Split('\n'))
        {
            var t = bruta.Trim();
            if (t.Length == 0 || t.StartsWith('#')) continue;
            var neg = t.StartsWith('!');
            l.Add((neg ? t[1..] : t, neg));
        }
        return l;
    }

    private static Regex Glob(string p) => new("^" + Regex.Escape(p).Replace(@"\*\*", "\u0001").Replace(@"\*", "[^/]*").Replace(@"\?", "[^/]").Replace("\u0001", ".*") + "$",
        RegexOptions.CultureInvariant);

    /// <summary>¿La ruta (a/b/c.txt) está excluida por .gitignore? (solo cuenta para archivos sin seguimiento, como git)</summary>
    public bool Ignorado(string ruta) => Ignorado(ruta, Reglas());

    private static bool Ignorado(string ruta, List<(string Patron, bool Negado)> reglas)
    {
        var seg = ruta.Split('/');
        if (seg[0] is Carpeta or CarpetaProduccion) return true;
        var resultado = false;
        foreach (var (bruto, neg) in reglas)
        {
            var soloDir = bruto.EndsWith('/');
            var p = bruto.TrimEnd('/');
            var anclado = p.StartsWith('/') || p.Contains('/');
            p = p.TrimStart('/');
            if (p.Length == 0) continue;
            var rx = Glob(p);
            var casa = false;
            if (anclado)
            {
                for (var i = 1; i <= seg.Length && !casa; i++)
                {
                    if (soloDir && i == seg.Length) break;
                    casa = rx.IsMatch(string.Join('/', seg[..i]));
                }
            }
            else
            {
                for (var i = 0; i < seg.Length && !casa; i++)
                {
                    if (soloDir && i == seg.Length - 1) break;
                    casa = rx.IsMatch(seg[i]);
                }
            }
            if (casa) resultado = !neg;
        }
        return resultado;
    }

    /// <summary>Archivos del proyecto (ruta relativa con «/» → ruta completa), sin .historial ni .produccion.</summary>
    private IEnumerable<(string Rel, string Completa)> Archivos()
    {
        if (!Directory.Exists(_raiz)) yield break;
        var pila = new Stack<string>();
        pila.Push(_raiz);
        var n = 0;
        while (pila.Count > 0)
        {
            var dir = pila.Pop();
            foreach (var sub in Directory.EnumerateDirectories(dir))
            {
                var nombre = Path.GetFileName(sub);
                if (dir == _raiz && nombre is Carpeta or CarpetaProduccion) continue;
                if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue;
                pila.Push(sub);
            }
            foreach (var f in Directory.EnumerateFiles(dir))
            {
                if (++n > 3000) yield break;
                yield return (Path.GetRelativePath(_raiz, f).Replace('\\', '/'), f);
            }
        }
    }

    /// <summary>Árbol de trabajo: archivos con seguimiento (aunque casen con .gitignore) y los no ignorados.</summary>
    public Dictionary<string, string> ArbolTrabajo(bool guardarObjetos = false)
    {
        var reglas = Reglas();
        var r = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (rel, completa) in Archivos())
        {
            if (!_d.Indice.ContainsKey(rel) && Ignorado(rel, reglas)) continue;
            var info = new FileInfo(completa);
            if (info.Length > MaxArchivo) continue;
            byte[] b;
            try { b = File.ReadAllBytes(completa); } catch { continue; }
            r[rel] = guardarObjetos ? GuardarObjeto(b) : Huella(b);
        }
        return r;
    }

    private string RutaCompleta(string rel)
    {
        var c = Path.GetFullPath(Path.Combine(_raiz, rel));
        var raiz = Path.GetFullPath(_raiz);
        if (!c.StartsWith(raiz.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Ruta fuera del proyecto: " + rel);
        return c;
    }

    private void Escribir(string rel, string? huella)
    {
        var c = RutaCompleta(rel);
        if (huella is null)
        {
            if (File.Exists(c)) File.Delete(c);
            // carpetas que se quedan vacías
            var raiz = Path.GetFullPath(_raiz).TrimEnd(Path.DirectorySeparatorChar);
            for (var d = Path.GetDirectoryName(c); d is not null && d.Length > raiz.Length && Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d))
                Directory.Delete(d);
        }
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(c)!);
            File.WriteAllBytes(c, LeerObjeto(huella) ?? Array.Empty<byte>());
        }
        ArchivosCambiados = true;
    }

    /// <summary>Normaliza una ruta escrita por el jugador (./a/b, a\b) a la forma del repositorio (a/b).</summary>
    private static string Norm(string ruta)
    {
        var r = ruta.Replace('\\', '/').Trim();
        while (r.StartsWith("./")) r = r[2..];
        return r.TrimEnd('/');
    }

    /// <summary>¿La ruta del repositorio está dentro de lo que el jugador nombró (archivo o carpeta, «.» = todo)?</summary>
    private static bool Dentro(string rutaRepo, string nombrada) =>
        nombrada is "" or "." || rutaRepo == nombrada || rutaRepo.StartsWith(nombrada + "/", StringComparison.Ordinal);

    // ══════════════════════════════ operaciones (también para preparar misiones) ══════════════════════════════

    /// <summary>Crea un commit con el árbol dado (y deja índice y HEAD en él).</summary>
    public CommitGit CrearCommit(Dictionary<string, string> arbol, string autor, string mensaje, bool delJugador, DateTime? fecha = null)
    {
        var f = fecha ?? DateTime.Now;
        var sb = new StringBuilder().Append(_d.Head).Append('\n').Append(autor).Append('\n').Append(f.ToString("o")).Append('\n').Append(mensaje).Append('\n');
        foreach (var (k, v) in arbol.OrderBy(k => k.Key, StringComparer.Ordinal)) sb.Append(k).Append(' ').Append(v).Append('\n');
        var c = new CommitGit
        {
            Id = Huella(Encoding.UTF8.GetBytes(sb.ToString())),
            Padre = _d.Head,
            Autor = autor,
            Fecha = f,
            Mensaje = mensaje,
            Arbol = new Dictionary<string, string>(arbol),
            DelJugador = delJugador,
            Mision = Mision
        };
        _d.Commits.Add(c);
        _d.Head = c.Id;
        _d.Indice = new Dictionary<string, string>(arbol);
        Guardar();
        return c;
    }

    /// <summary>Commit con todo el árbol de trabajo actual (preparación de la misión).</summary>
    public CommitGit CommitDeTodo(string autor, string mensaje, DateTime? fecha = null) =>
        CrearCommit(ArbolTrabajo(guardarObjetos: true), autor, mensaje, false, fecha);

    /// <summary>Aplica un commit de compañero sobre HEAD sin tocar el árbol de trabajo salvo los archivos que cambia.</summary>
    public CommitGit? AplicarCompanero(CommitPendiente p, out string? conflicto, bool escribir = true, DateTime? fecha = null)
    {
        conflicto = null;
        var arbol = new Dictionary<string, string>(ArbolHead);
        var tocados = new List<string>();
        foreach (var c in p.Cambios)
        {
            var ruta = Norm(c.Archivo);
            tocados.Add(ruta);
            if (c.Borrar) { arbol.Remove(ruta); continue; }
            if (c.Contenido is not null) { arbol[ruta] = GuardarObjeto(c.Contenido); continue; }
            var actual = LeerTexto(arbol.GetValueOrDefault(ruta))?.Replace("\r\n", "\n");
            var buscar = (c.Buscar ?? "").Replace("\r\n", "\n");
            if (actual is null || buscar.Length == 0 || !actual.Contains(buscar, StringComparison.Ordinal))
            {
                conflicto = ruta;
                return null;
            }
            var idx = actual.IndexOf(buscar, StringComparison.Ordinal);
            arbol[ruta] = GuardarObjeto(actual[..idx] + (c.Reemplazar ?? "").Replace("\r\n", "\n") + actual[(idx + buscar.Length)..]);
        }
        var commit = CrearCommit(arbol, p.Autor, p.Mensaje, false, fecha);
        _d.Remoto.Add(commit.Id);
        Guardar();
        if (escribir) foreach (var t in tocados) Escribir(t, arbol.GetValueOrDefault(t));
        return commit;
    }

    public void Etiquetar(string nombre, string id) { _d.Etiquetas[nombre] = id; Guardar(); }
    public void FijarReferencia(Dictionary<string, string> arbol) { _d.Referencia = new Dictionary<string, string>(arbol); Guardar(); }

    /// <summary>
    /// Proyecto compartido: lleva el repositorio a la referencia de un ticket nuevo sin perder tu trabajo.
    /// 1) Lo que tengas sin confirmar se guarda en un commit tuyo. 2) Cada archivo que el ticket cambia respecto a la
    /// referencia anterior: si no lo habías tocado, se actualiza; si lo tocaste, se fusiona por líneas (como git merge)
    /// y, si chocáis, gana la versión del ticket (la tuya queda en la historia). Lo que el ticket no cambia sigue como lo
    /// dejaste. 3) Todo va en un commit de un compañero, subido y etiquetado «referencia».
    /// Los archivos ignorados (.env…) se escriben tal cual, sin pasar por el repositorio.
    /// </summary>
    public CommitGit Sincronizar(IReadOnlyDictionary<string, string> archivos, string autor, string mensaje,
        List<string> fusionados, List<string> conflictos, List<string> guardados, DateTime? fecha = null)
    {
        if (HayCambios())
        {
            var mision = Mision;
            Mision = 0;   // no cuenta como trabajo de ninguna misión
            var wip = CrearCommit(ArbolTrabajo(guardarObjetos: true), Autor, "Trabajo sin confirmar, guardado antes del ticket nuevo", true, fecha?.AddSeconds(-1));
            Mision = mision;
            guardados.Add(wip.Corto);
        }
        // la .gitignore del ticket manda sobre qué es «ignorado»
        var reglas = archivos.TryGetValue(".gitignore", out var gi) ? ReglasDe(gi) : Reglas();
        var nuevo = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (rutaBruta, texto) in archivos)
        {
            var ruta = Norm(rutaBruta);
            if (Ignorado(ruta, reglas))
            {
                var c = RutaCompleta(ruta);
                Directory.CreateDirectory(Path.GetDirectoryName(c)!);
                if (!File.Exists(c) || File.ReadAllText(c) != texto) { File.WriteAllText(c, texto); ArchivosCambiados = true; }
                continue;
            }
            nuevo[ruta] = GuardarObjeto(texto);
        }
        var anterior = _d.Referencia.Count > 0 ? _d.Referencia
            : _d.Etiquetas.TryGetValue("referencia", out var et) && Commit(et) is { } cr ? cr.Arbol : new Dictionary<string, string>();
        var head = ArbolHead;
        var arbol = new Dictionary<string, string>(head);
        foreach (var ruta in anterior.Keys.Union(nuevo.Keys).ToList())
        {
            anterior.TryGetValue(ruta, out var b);
            nuevo.TryGetValue(ruta, out var t);
            arbol.TryGetValue(ruta, out var o);
            if (b == t) continue;                         // el ticket no lo cambia: se queda lo tuyo
            if (o == b || o == t)
            {
                if (t is null) arbol.Remove(ruta); else arbol[ruta] = t;
                continue;
            }
            // los dos lo cambiasteis
            if (t is null) { arbol.Remove(ruta); conflictos.Add(ruta); continue; }
            if (o is null) { arbol[ruta] = t; conflictos.Add(ruta); continue; }
            var fusion = Diferencias.Fusionar(LeerTexto(b) ?? "", LeerTexto(o) ?? "", LeerTexto(t) ?? "");
            if (fusion is not null) { arbol[ruta] = GuardarObjeto(fusion); fusionados.Add(ruta); }
            else { arbol[ruta] = t; conflictos.Add(ruta); }
        }
        foreach (var ruta in head.Keys.Union(arbol.Keys).ToList())
        {
            head.TryGetValue(ruta, out var antes);
            arbol.TryGetValue(ruta, out var despues);
            if (antes != despues) Escribir(ruta, despues);
        }
        var commit = arbol.Count == head.Count && arbol.All(kv => head.TryGetValue(kv.Key, out var v) && v == kv.Value)
            ? HeadCommit! : CrearCommit(arbol, autor, mensaje, false, fecha);
        _d.Referencia = nuevo;
        _d.Etiquetas["referencia"] = commit.Id;
        MarcarSubido();
        return commit;
    }
    public void MarcarSubido() { foreach (var c in Cadena()) _d.Remoto.Add(c.Id); Guardar(); }
    public void AnadirPendientes(IEnumerable<CommitCompanero> commits)
    {
        foreach (var c in commits) _d.Pendientes.Add(new CommitPendiente { Autor = c.Autor, Mensaje = c.Mensaje, Cambios = c.Cambios });
        Guardar();
    }
    public bool MisionPreparada(int id) => _d.Misiones.Contains(id);
    public void MarcarMision(int id) { if (!_d.Misiones.Contains(id)) _d.Misiones.Add(id); Guardar(); }

    /// <summary>Hay cambios sin commit (índice distinto de HEAD o archivos con seguimiento modificados o borrados).</summary>
    public bool HayCambios()
    {
        if (!MismoArbol(_d.Indice, ArbolHead)) return true;
        var t = ArbolTrabajo();
        return _d.Indice.Any(kv => !t.TryGetValue(kv.Key, out var h) || h != kv.Value);
    }

    private static bool MismoArbol(Dictionary<string, string> a, Dictionary<string, string> b) =>
        a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var v) && v == kv.Value);

    /// <summary>Resuelve HEAD, HEAD~n, HEAD^, una etiqueta, origin(/main) o un id (al menos 4 caracteres).</summary>
    public CommitGit? Resolver(string referencia, out string? error)
    {
        error = null;
        var r = referencia.Trim();
        var atras = 0;
        var m = Regex.Match(r, @"^(.+?)(?:~(\d+)|(\^+))$");
        if (m.Success)
        {
            r = m.Groups[1].Value;
            atras = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : m.Groups[3].Value.Length;
        }
        CommitGit? c;
        if (r.Equals("HEAD", StringComparison.OrdinalIgnoreCase)) c = HeadCommit;
        else if (r is "origin" or "origin/main") c = TipRemoto;
        else if (_d.Etiquetas.TryGetValue(r, out var e)) c = Commit(e);
        else if (r.Length >= 4 && Regex.IsMatch(r, "^[0-9a-fA-F]+$"))
        {
            var cands = _d.Commits.Where(x => x.Id.StartsWith(r.ToLowerInvariant(), StringComparison.Ordinal)).ToList();
            if (cands.Count > 1) { error = $"«{referencia}» es ambiguo: escribe más caracteres del id."; return null; }
            c = cands.FirstOrDefault();
        }
        else c = null;
        for (var i = 0; i < atras && c is not null; i++) c = Commit(c.Padre);
        if (c is null) error = $"No existe el commit «{referencia}». Mira los ids con git log --oneline.";
        return c;
    }

    // ══════════════════════════════ órdenes ══════════════════════════════

    public static readonly string[] Subordenes =
        { "status", "add", "commit", "log", "diff", "show", "restore", "checkout", "reset", "revert", "rm", "pull", "fetch", "push", "tag", "init", "help" };

    public const string Ayuda =
        "git status · git add <archivo|.> · git commit -m \"mensaje\" (-am para añadir y confirmar) · git log [--oneline] · " +
        "git diff [--staged] [archivo] · git show <id> · git restore [--staged] <archivo> · git checkout <id> -- <archivo> · " +
        "git reset [--hard] <id> · git revert <id> · git rm --cached <archivo> · git fetch · git pull · git push · git tag";

    /// <summary>Ejecuta «git …» (args sin la palabra git).</summary>
    public List<LineaConsola> Orden(IReadOnlyList<string> args)
    {
        ArchivosCambiados = false;
        var r = new List<LineaConsola>();
        if (args.Count == 0 || args[0] is "help" or "--help" or "-h") { r.Add(new(Ayuda, "pista")); return r; }
        var resto = args.Skip(1).ToList();
        try
        {
            switch (args[0])
            {
                case "init": r.Add(new("El repositorio ya existe (.historial/).", "info")); break;
                case "status": Estado(r); break;
                case "add": Anadir(resto, r); break;
                case "rm": Quitar(resto, r); break;
                case "commit": Confirmar(resto, r); break;
                case "log": Log(resto, r); break;
                case "diff": Diff(resto, r); break;
                case "show": Mostrar(resto, r); break;
                case "restore": Restaurar(resto, r); break;
                case "checkout": Checkout(resto, r); break;
                case "reset": Reset(resto, r); break;
                case "revert": Revertir(resto, r); break;
                case "fetch": Fetch(r); break;
                case "pull": Pull(resto, r); break;
                case "push": Push(resto, r); break;
                case "tag": Etiquetas(resto, r); break;
                case "branch": r.Add(new("* main  (en el juego hay una sola rama; para volver atrás usa git reset o git revert)", "info")); break;
                case "switch" or "merge" or "rebase" or "stash" or "clone" or "remote" or "config":
                    r.Add(new($"git {args[0]} no está en el git del juego. {Ayuda}", "pista")); break;
                default: r.Add(new($"git: «{args[0]}» no es una orden de git. {Ayuda}", "error")); break;
            }
        }
        catch (InvalidOperationException ex) { r.Add(new(ex.Message, "error")); }
        return r;
    }

    private void Estado(List<LineaConsola> r)
    {
        var head = ArbolHead;
        var trabajo = ArbolTrabajo();
        var sinSubir = SinSubir;
        var cabecera = "En la rama main";
        if (HeadCommit is null) cabecera += " · todavía sin commits";
        if (sinSubir > 0) cabecera += $" · {sinSubir} commit(s) sin subir (git push)";
        if (Pendientes > 0) cabecera += $" · {Pendientes} commit(s) de tus compañeros sin bajar (git pull)";
        if (sinSubir == 0 && Pendientes == 0 && HeadCommit is not null) cabecera += " · al día con origin/main";
        r.Add(new(cabecera, "info"));

        var preparados = Comparar(head, _d.Indice);
        var sinPreparar = new List<(string, string)>();
        foreach (var (ruta, h) in _d.Indice.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            if (!trabajo.TryGetValue(ruta, out var ht)) sinPreparar.Add(("borrado:   ", ruta));
            else if (ht != h) sinPreparar.Add(("modificado:", ruta));
        }
        var nuevos = trabajo.Keys.Where(k => !_d.Indice.ContainsKey(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        if (preparados.Count > 0)
        {
            r.Add(new("Cambios preparados para el commit (git restore --staged <archivo> para sacarlos):", "exito"));
            foreach (var (t, ruta) in preparados) r.Add(new($"    {t} {ruta}", "exito"));
        }
        if (sinPreparar.Count > 0)
        {
            r.Add(new("Cambios sin preparar (git add <archivo> · git restore <archivo> para descartarlos):", "error"));
            foreach (var (t, ruta) in sinPreparar) r.Add(new($"    {t} {ruta}", "error"));
        }
        if (nuevos.Count > 0)
        {
            r.Add(new("Archivos sin seguimiento (git add <archivo>):", "error"));
            foreach (var n in nuevos) r.Add(new("    " + n, "error"));
        }
        if (preparados.Count == 0 && sinPreparar.Count == 0 && nuevos.Count == 0)
            r.Add(new("Nada que confirmar: el árbol de trabajo está limpio.", "exito"));
    }

    private static List<(string Tipo, string Ruta)> Comparar(Dictionary<string, string> antes, Dictionary<string, string> despues)
    {
        var l = new List<(string, string)>();
        foreach (var k in antes.Keys.Union(despues.Keys).OrderBy(k => k, StringComparer.Ordinal))
        {
            var a = antes.GetValueOrDefault(k);
            var d = despues.GetValueOrDefault(k);
            if (a == d) continue;
            l.Add((a is null ? "nuevo:     " : d is null ? "borrado:   " : "modificado:", k));
        }
        return l;
    }

    private void Anadir(List<string> args, List<LineaConsola> r)
    {
        var forzar = args.Remove("-f") | args.Remove("--force");
        if (args.Remove("-A") | args.Remove("--all")) args.Add(".");
        if (args.Count == 0) throw new InvalidOperationException("¿Qué añado? git add <archivo> · git add . (todo)");
        var reglas = Reglas();
        var trabajo = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (rel, completa) in Archivos())
        {
            if (new FileInfo(completa).Length > MaxArchivo) continue;
            trabajo[rel] = completa;
        }
        var anadidos = 0;
        foreach (var bruta in args)
        {
            var nombrada = Norm(bruta);
            var casados = 0;
            foreach (var (rel, completa) in trabajo)
            {
                if (!Dentro(rel, nombrada)) continue;
                var conSeguimiento = _d.Indice.ContainsKey(rel);
                if (!conSeguimiento && Ignorado(rel, reglas))
                {
                    // nombrado a mano y en .gitignore: git avisa y no lo añade (salvo -f)
                    if (rel == nombrada && !forzar)
                    {
                        r.Add(new($"«{rel}» está en .gitignore y no se añade (así no se suben secretos). Si de verdad quieres: git add -f {rel}", "pista"));
                        casados++;
                        continue;
                    }
                    if (!forzar) continue;
                }
                casados++;
                var h = GuardarObjeto(File.ReadAllBytes(completa));
                if (_d.Indice.GetValueOrDefault(rel) != h) { _d.Indice[rel] = h; anadidos++; }
            }
            // borrados: con seguimiento y ya no en el árbol de trabajo
            foreach (var rel in _d.Indice.Keys.Where(k => Dentro(k, nombrada) && !trabajo.ContainsKey(k)).ToList())
            {
                _d.Indice.Remove(rel);
                anadidos++;
                casados++;
            }
            if (casados == 0) r.Add(new($"«{bruta}» no coincide con ningún archivo del proyecto.", "error"));
        }
        Guardar();
        r.Add(new(anadidos == 0 ? "Nada nuevo que añadir." : $"{anadidos} cambio(s) preparado(s) para el commit. Mira git status.", anadidos == 0 ? "info" : "exito"));
    }

    private void Quitar(List<string> args, List<LineaConsola> r)
    {
        var cached = args.Remove("--cached");
        args.Remove("-r");
        if (args.Count == 0) throw new InvalidOperationException("git rm --cached <archivo> lo saca del repositorio sin borrarlo de tu disco · git rm <archivo> lo borra.");
        foreach (var bruta in args)
        {
            var nombrada = Norm(bruta);
            var rutas = _d.Indice.Keys.Where(k => Dentro(k, nombrada)).ToList();
            if (rutas.Count == 0) { r.Add(new($"«{bruta}» no está en el repositorio.", "error")); continue; }
            foreach (var ruta in rutas)
            {
                _d.Indice.Remove(ruta);
                if (!cached) Escribir(ruta, null);
                r.Add(new($"rm '{ruta}'{(cached ? "  (sigue en tu disco; añádelo a .gitignore para que no vuelva)" : "")}", "exito"));
            }
        }
        Guardar();
    }

    private void Confirmar(List<string> args, List<LineaConsola> r)
    {
        string? mensaje = null;
        var todo = false;
        for (var i = 0; i < args.Count; i++)
        {
            var a = args[i];
            if (a is "-a" or "--all") todo = true;
            else if (a is "-am" or "-ma") { todo = true; if (i + 1 < args.Count) mensaje = args[++i]; }
            else if (a is "-m" or "--message") { if (i + 1 < args.Count) mensaje = args[++i]; }
            else if (a.StartsWith("-m") && a.Length > 2) mensaje = a[2..];
        }
        if (string.IsNullOrWhiteSpace(mensaje))
            throw new InvalidOperationException("Falta el mensaje: git commit -m \"Qué cambias y por qué\"");
        if (todo)
        {
            var trabajo = ArbolTrabajo(guardarObjetos: true);
            foreach (var ruta in _d.Indice.Keys.ToList())
            {
                if (trabajo.TryGetValue(ruta, out var h)) _d.Indice[ruta] = h;
                else _d.Indice.Remove(ruta);
            }
        }
        if (HeadCommit is not null && MismoArbol(_d.Indice, ArbolHead))
        {
            r.Add(new("Nada que confirmar: prepara antes los cambios con git add <archivo> (o git commit -am \"…\").", "pista"));
            return;
        }
        var cambios = Comparar(ArbolHead, _d.Indice);
        var c = CrearCommit(_d.Indice, Autor, mensaje.Trim(), true);
        int mas = 0, menos = 0;
        foreach (var (_, ruta) in cambios)
        {
            var (a, b) = Diferencias.Cuenta(LeerTexto(Commit(c.Padre)?.Arbol.GetValueOrDefault(ruta)), LeerTexto(c.Arbol.GetValueOrDefault(ruta)));
            mas += a; menos += b;
        }
        r.Add(new($"[main {c.Corto}] {c.Mensaje}", "exito"));
        r.Add(new($" {cambios.Count} archivo(s) cambiado(s), {mas} inserción(es)(+), {menos} borrado(s)(-)", "info"));
        if (_d.Indice.ContainsKey(".env")) r.Add(new("⚠ Este commit lleva .env con tus secretos: sácalo con git rm --cached .env y añádelo a .gitignore.", "error"));
    }

    private void Log(List<string> args, List<LineaConsola> r)
    {
        var corto = args.Contains("--oneline");
        var n = int.MaxValue;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] is "-n" && i + 1 < args.Count && int.TryParse(args[i + 1], out var v)) n = v;
            else if (Regex.IsMatch(args[i], @"^-\d+$")) n = int.Parse(args[i][1..]);
        }
        var cadena = Cadena();
        if (cadena.Count == 0) { r.Add(new("Todavía no hay commits: git add . y git commit -m \"Primer commit\".", "pista")); return; }
        var tip = TipRemoto?.Id;
        foreach (var c in cadena.Take(n))
        {
            var marcas = new List<string>();
            if (c.Id == _d.Head) marcas.Add("HEAD -> main");
            if (c.Id == tip) marcas.Add("origin/main");
            if (c.Id == Desplegado) marcas.Add("producción");
            marcas.AddRange(_d.Etiquetas.Where(e => e.Value == c.Id).Select(e => "tag: " + e.Key));
            var deco = marcas.Count > 0 ? " (" + string.Join(", ", marcas) + ")" : "";
            if (corto) r.Add(new($"{c.Corto}{deco} {c.Mensaje}  · {c.Autor}", c.DelJugador ? "exito" : "tabla"));
            else
            {
                r.Add(new($"commit {c.Corto}{deco}", "sql"));
                r.Add(new($"Autor: {c.Autor} · {Hace(c.Fecha)}", "info"));
                r.Add(new("    " + c.Mensaje, c.DelJugador ? "exito" : "tabla"));
            }
        }
        if (Pendientes > 0) r.Add(new($"(en origin hay {Pendientes} commit(s) más de tus compañeros: git pull)", "pista"));
    }

    private static string Hace(DateTime f)
    {
        var d = DateTime.Now - f;
        return d.TotalMinutes < 1 ? "hace un momento" : d.TotalHours < 1 ? $"hace {(int)d.TotalMinutes} min" : d.TotalDays < 1 ? $"hace {(int)d.TotalHours} h" : $"hace {(int)d.TotalDays} días";
    }

    private void Diff(List<string> args, List<LineaConsola> r)
    {
        var preparados = args.Remove("--staged") | args.Remove("--cached");
        var filtro = args.Where(a => !a.StartsWith('-')).Select(Norm).ToList();
        bool Pasa(string ruta) => filtro.Count == 0 || filtro.Any(f => Dentro(ruta, f));
        var antes = preparados ? ArbolHead : _d.Indice;
        Dictionary<string, string> despues;
        if (preparados) despues = _d.Indice;
        else
        {
            var trabajo = ArbolTrabajo(guardarObjetos: true);
            despues = _d.Indice.Keys.Where(trabajo.ContainsKey).ToDictionary(k => k, k => trabajo[k]);
        }
        var hubo = false;
        foreach (var (_, ruta) in Comparar(antes, despues))
        {
            if (!Pasa(ruta)) continue;
            hubo = true;
            r.AddRange(DiffArchivo(ruta, antes.GetValueOrDefault(ruta), despues.GetValueOrDefault(ruta)));
        }
        if (!hubo) r.Add(new(preparados ? "No hay cambios preparados (git add <archivo>)." : "No hay cambios sin preparar respecto al índice (mira git diff --staged).", "info"));
    }

    private List<LineaConsola> DiffArchivo(string ruta, string? antes, string? despues)
    {
        var a = antes is null ? null : LeerObjeto(antes);
        var d = despues is null ? null : LeerObjeto(despues);
        if ((a is not null && !EsTexto(a)) || (d is not null && !EsTexto(d)))
            return new List<LineaConsola> { new($"diff --git a/{ruta} b/{ruta}", "info"), new("Archivos binarios distintos", "pista") };
        return Diferencias.Unificado(ruta, a is null ? null : Encoding.UTF8.GetString(a), d is null ? null : Encoding.UTF8.GetString(d));
    }

    private void Mostrar(List<string> args, List<LineaConsola> r)
    {
        var c = Resolver(args.FirstOrDefault(a => !a.StartsWith('-')) ?? "HEAD", out var error) ?? throw new InvalidOperationException(error);
        r.Add(new($"commit {c.Corto}", "sql"));
        r.Add(new($"Autor: {c.Autor} · {Hace(c.Fecha)}", "info"));
        r.Add(new("    " + c.Mensaje, "tabla"));
        var padre = Commit(c.Padre)?.Arbol ?? new Dictionary<string, string>();
        foreach (var (_, ruta) in Comparar(padre, c.Arbol))
            r.AddRange(DiffArchivo(ruta, padre.GetValueOrDefault(ruta), c.Arbol.GetValueOrDefault(ruta)));
    }

    private void Restaurar(List<string> args, List<LineaConsola> r)
    {
        var preparados = args.Remove("--staged") | args.Remove("-S");
        string? fuente = null;
        foreach (var a in args.Where(a => a.StartsWith("--source=")).ToList()) { fuente = a["--source=".Length..]; args.Remove(a); }
        args.Remove("--worktree"); args.Remove("-W");
        if (args.Count == 0) throw new InvalidOperationException("git restore <archivo> descarta tus cambios · git restore --staged <archivo> lo saca del commit");
        var origen = fuente is null ? null : (Resolver(fuente, out var e) ?? throw new InvalidOperationException(e)).Arbol;
        foreach (var nombrada in args.Select(Norm))
        {
            if (preparados)
            {
                var head = ArbolHead;
                var rutas = _d.Indice.Keys.Union(head.Keys).Where(k => Dentro(k, nombrada)).ToList();
                foreach (var ruta in rutas)
                {
                    if (head.TryGetValue(ruta, out var h)) _d.Indice[ruta] = h; else _d.Indice.Remove(ruta);
                }
                r.Add(new(rutas.Count == 0 ? $"«{nombrada}» no estaba preparado." : $"Fuera del próximo commit: {string.Join(", ", rutas)}", rutas.Count == 0 ? "info" : "exito"));
            }
            else
            {
                var desde = origen ?? _d.Indice;
                var rutas = desde.Keys.Where(k => Dentro(k, nombrada)).ToList();
                if (rutas.Count == 0) { r.Add(new($"«{nombrada}» no tiene versión guardada a la que volver.", "error")); continue; }
                foreach (var ruta in rutas) Escribir(ruta, desde[ruta]);
                r.Add(new($"Restaurado: {string.Join(", ", rutas)}", "exito"));
            }
        }
        Guardar();
    }

    private void Checkout(List<string> args, List<LineaConsola> r)
    {
        var guion = args.IndexOf("--");
        if (guion < 0)
        {
            if (args.Count == 1 && Resolver(args[0], out _) is not null)
                throw new InvalidOperationException("En el git del juego no hay ramas ni HEAD separado: para volver atrás usa git reset --hard <id> o git revert <id>; para un archivo, git checkout <id> -- <archivo>.");
            Restaurar(args, r);
            return;
        }
        var refe = args.Take(guion).FirstOrDefault();
        var rutas = args.Skip(guion + 1).Select(Norm).ToList();
        if (rutas.Count == 0) throw new InvalidOperationException("git checkout <id> -- <archivo>");
        var arbol = refe is null ? _d.Indice : (Resolver(refe, out var e) ?? throw new InvalidOperationException(e)).Arbol;
        foreach (var nombrada in rutas)
        {
            var casan = arbol.Keys.Where(k => Dentro(k, nombrada)).ToList();
            if (casan.Count == 0) { r.Add(new($"«{nombrada}» no existe en {(refe ?? "el índice")}.", "error")); continue; }
            foreach (var ruta in casan) { Escribir(ruta, arbol[ruta]); if (refe is not null) _d.Indice[ruta] = arbol[ruta]; }
            r.Add(new($"Actualizado desde {refe ?? "el índice"}: {string.Join(", ", casan)}", "exito"));
        }
        Guardar();
    }

    private void Reset(List<string> args, List<LineaConsola> r)
    {
        var duro = args.Remove("--hard");
        var suave = args.Remove("--soft");
        args.Remove("--mixed");
        var guion = args.IndexOf("--");
        // git reset <archivo> = sacarlo del próximo commit
        if (!duro && !suave && args.Count > 0 && (guion >= 0 || Resolver(args[0], out _) is null))
        {
            Restaurar(new List<string> { "--staged" }.Concat(args.Where(a => a != "--")).ToList(), r);
            return;
        }
        var destino = args.Count == 0 ? HeadCommit : Resolver(args[0], out var e) ?? throw new InvalidOperationException(e);
        if (destino is null) throw new InvalidOperationException("Todavía no hay commits.");
        var antes = new Dictionary<string, string>(_d.Indice);
        _d.Head = destino.Id;
        if (!suave) _d.Indice = new Dictionary<string, string>(destino.Arbol);
        if (duro)
        {
            foreach (var ruta in antes.Keys.Where(k => !destino.Arbol.ContainsKey(k))) Escribir(ruta, null);
            foreach (var (ruta, h) in destino.Arbol) Escribir(ruta, h);
        }
        Guardar();
        r.Add(new($"HEAD está ahora en {destino.Corto} {destino.Mensaje}" + (duro ? " · archivos devueltos a esa versión" : suave ? " · tus cambios siguen preparados" : " · tus cambios siguen en los archivos, sin preparar"), "exito"));
        var fuera = _d.Remoto.Count(id => Cadena().All(c => c.Id != id));
        if (fuera > 0) r.Add(new($"⚠ Has quitado de tu historia {fuera} commit(s) que ya estaban subidos: para subir esto haría falta git push --force (mejor git revert en un equipo).", "pista"));
    }

    private void Revertir(List<string> args, List<LineaConsola> r)
    {
        var refe = args.FirstOrDefault(a => !a.StartsWith('-')) ?? throw new InvalidOperationException("git revert <id> crea un commit que deshace ese commit.");
        var c = Resolver(refe, out var e) ?? throw new InvalidOperationException(e);
        if (Cadena().All(x => x.Id != c.Id)) throw new InvalidOperationException($"{c.Corto} no está en tu historia actual.");
        var padre = Commit(c.Padre)?.Arbol ?? new Dictionary<string, string>();
        var head = ArbolHead;
        var trabajo = ArbolTrabajo();
        var nuevo = new Dictionary<string, string>(head);
        var rutas = Comparar(padre, c.Arbol).Select(x => x.Ruta).ToList();
        if (rutas.Count == 0) throw new InvalidOperationException($"{c.Corto} no cambia ningún archivo.");
        foreach (var ruta in rutas)
        {
            if (head.GetValueOrDefault(ruta) != c.Arbol.GetValueOrDefault(ruta))
                throw new InvalidOperationException($"No se puede revertir {c.Corto} automáticamente: «{ruta}» cambió después de ese commit. Arréglalo a mano (git show {c.Corto} te enseña qué cambió).");
            if (_d.Indice.GetValueOrDefault(ruta) != head.GetValueOrDefault(ruta) || trabajo.GetValueOrDefault(ruta) != head.GetValueOrDefault(ruta))
                throw new InvalidOperationException($"Tienes cambios sin commit en «{ruta}»: haz commit o descártalos (git restore {ruta}) antes de revertir.");
            if (padre.TryGetValue(ruta, out var h)) nuevo[ruta] = h; else nuevo.Remove(ruta);
        }
        var commit = CrearCommit(nuevo, Autor, $"Revert \"{c.Mensaje}\"", true);
        foreach (var ruta in rutas) Escribir(ruta, nuevo.GetValueOrDefault(ruta));
        r.Add(new($"[main {commit.Corto}] {commit.Mensaje}", "exito"));
        r.Add(new($" deshechos los cambios de {c.Corto} en: {string.Join(", ", rutas)}", "info"));
    }

    private void Fetch(List<LineaConsola> r)
    {
        if (Pendientes == 0) { r.Add(new("origin/main no tiene nada nuevo.", "info")); return; }
        r.Add(new($"En origin/main hay {Pendientes} commit(s) que aún no tienes:", "info"));
        foreach (var p in _d.Pendientes)
            r.Add(new($"   {p.Autor}: {p.Mensaje}  ({string.Join(", ", p.Cambios.Select(c => Norm(c.Archivo)).Distinct())})", "tabla"));
        r.Add(new("Bájalos con git pull (y prueba la app antes de desplegar: un commit ajeno también puede romperla).", "pista"));
    }

    private void Pull(List<string> args, List<LineaConsola> r)
    {
        var saltar = args.Remove("--saltar");
        var referencia = args.Remove("--referencia");
        if (Pendientes == 0) { r.Add(new("Ya está actualizado.", "info")); return; }
        var aplicados = new List<CommitGit>();
        while (_d.Pendientes.Count > 0)
        {
            var p = _d.Pendientes[0];
            var tocados = p.Cambios.Select(c => Norm(c.Archivo)).Distinct().ToList();
            var trabajo = ArbolTrabajo();
            var head = ArbolHead;
            var sucios = tocados.Where(t => trabajo.GetValueOrDefault(t) != head.GetValueOrDefault(t) || _d.Indice.GetValueOrDefault(t) != head.GetValueOrDefault(t)).ToList();
            if (sucios.Count > 0)
            {
                r.Add(new($"error: tus cambios sin commit en {string.Join(", ", sucios)} se perderían con el commit de {p.Autor}.", "error"));
                r.Add(new("Haz commit (git commit -am \"…\") o descártalos (git restore <archivo>) y repite git pull.", "pista"));
                break;
            }
            var c = AplicarCompanero(p, out var conflicto);
            if (c is null && referencia && _d.Etiquetas.TryGetValue("referencia", out var idRef) && Commit(idRef) is { } refe)
            {
                // vuelta a la versión de referencia del equipo (un commit tuyo) y otra vez el commit del compañero
                foreach (var ruta in ArbolHead.Keys.Where(k => !refe.Arbol.ContainsKey(k)).ToList()) Escribir(ruta, null);
                foreach (var (ruta, h) in refe.Arbol) Escribir(ruta, h);
                CrearCommit(new Dictionary<string, string>(refe.Arbol), Autor, "Vuelta a la versión de referencia del equipo", true);
                r.Add(new("Proyecto devuelto a la versión de referencia del equipo (tu versión anterior sigue en git log).", "pista"));
                c = AplicarCompanero(p, out conflicto);
            }
            if (c is null)
            {
                if (saltar)
                {
                    _d.Pendientes.RemoveAt(0);
                    Guardar();
                    r.Add(new($"Commit de {p.Autor} «{p.Mensaje}» descartado: tendrás que integrar sus cambios a mano.", "pista"));
                    continue;
                }
                r.Add(new($"CONFLICTO en {conflicto}: el commit de {p.Autor} «{p.Mensaje}» no encaja con tu versión del archivo.", "error"));
                var cambio = p.Cambios.FirstOrDefault(x => Norm(x.Archivo) == conflicto && x.Buscar is not null);
                if (cambio is not null)
                {
                    r.Add(new("Su cambio esperaba encontrar:", "info"));
                    foreach (var l in cambio.Buscar!.Replace("\r", "").Split('\n')) r.Add(new("  - " + l, "error"));
                    r.Add(new("y dejarlo así:", "info"));
                    foreach (var l in (cambio.Reemplazar ?? "").Replace("\r", "").Split('\n')) r.Add(new("  + " + l, "exito"));
                }
                r.Add(new("Opciones: git pull --referencia (vuelve a la versión de referencia del equipo y aplica su commit) · git pull --saltar (lo integras tú a mano).", "pista"));
                break;
            }
            _d.Pendientes.RemoveAt(0);
            Guardar();
            aplicados.Add(c);
        }
        if (aplicados.Count > 0)
        {
            r.Add(new($"Actualizado: {aplicados.Count} commit(s) de tus compañeros.", "exito"));
            foreach (var c in aplicados)
                r.Add(new($"   {c.Corto} {c.Autor}: {c.Mensaje}", "tabla"));
            r.Add(new("Prueba la app (▶ Ejecutar o peticiones) antes de desplegar: los commits ajenos también rompen cosas.", "pista"));
        }
    }

    private void Push(List<string> args, List<LineaConsola> r)
    {
        var forzar = args.Remove("--force") | args.Remove("-f") | args.Remove("--force-with-lease");
        var cadena = Cadena();
        if (cadena.Count == 0) throw new InvalidOperationException("No hay commits que subir: git add . y git commit -m \"…\".");
        if (Pendientes > 0 && !forzar)
        {
            r.Add(new($"! [rechazado] main -> main: origin tiene {Pendientes} commit(s) que tú no tienes.", "error"));
            r.Add(new("Bájalos primero con git pull (y prueba que todo sigue funcionando).", "pista"));
            return;
        }
        var ids = cadena.Select(c => c.Id).ToHashSet();
        var fuera = _d.Remoto.Where(id => !ids.Contains(id)).ToList();
        if (fuera.Count > 0 && !forzar)
        {
            r.Add(new($"! [rechazado] main -> main (no es avance rápido): has quitado {fuera.Count} commit(s) que ya estaban en origin.", "error"));
            r.Add(new("En un equipo se deshace con git revert (no se reescribe la historia). Si de verdad quieres pisarla: git push --force", "pista"));
            return;
        }
        var nuevos = cadena.Count(c => !_d.Remoto.Contains(c.Id));
        if (forzar)
        {
            _d.Remoto = ids;
            _d.Pendientes.Clear();
        }
        else _d.Remoto.UnionWith(ids);
        Guardar();
        r.Add(new(nuevos == 0 && !forzar ? "Todo estaba ya subido." : $"Subido{(forzar ? " (forzado)" : "")}: {nuevos} commit(s) → origin/main ({cadena[0].Corto}).", "exito"));
    }

    private void Etiquetas(List<string> args, List<LineaConsola> r)
    {
        if (args.Count == 0)
        {
            if (_d.Etiquetas.Count == 0) r.Add(new("No hay etiquetas.", "info"));
            foreach (var (k, v) in _d.Etiquetas) r.Add(new($"{k}  → {Commit(v)?.Corto} {Commit(v)?.Mensaje}", "tabla"));
            return;
        }
        if (args[0] == "-d" && args.Count > 1) { _d.Etiquetas.Remove(args[1]); Guardar(); r.Add(new($"Etiqueta {args[1]} borrada.", "exito")); return; }
        var c = args.Count > 1 ? Resolver(args[1], out var e) ?? throw new InvalidOperationException(e) : HeadCommit ?? throw new InvalidOperationException("Todavía no hay commits.");
        if (!Regex.IsMatch(args[0], @"^[\w.\-/]+$")) throw new InvalidOperationException("Nombre de etiqueta no válido (letras, números, . - _ /).");
        _d.Etiquetas[args[0]] = c.Id;
        Guardar();
        r.Add(new($"Etiqueta {args[0]} → {c.Corto} {c.Mensaje}", "exito"));
    }

    // ══════════════════════════════ consultas para objetivos y despliegues ══════════════════════════════

    /// <summary>Archivos de un commit (ruta → bytes) para desplegarlo.</summary>
    public IEnumerable<(string Ruta, byte[] Contenido)> Contenido(CommitGit c)
    {
        foreach (var (ruta, h) in c.Arbol) yield return (ruta, LeerObjeto(h) ?? Array.Empty<byte>());
    }
}
