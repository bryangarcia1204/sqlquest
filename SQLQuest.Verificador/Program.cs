// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Text.Json;
using System.Text.RegularExpressions;
using SQLQuest.Models;
using SQLQuest.Services;
using SQLQuest.Services.Sandbox;
using SQLQuest.Services.Nexo;
using NexoApi = SQLQuest.Services.Nexo.Nexo;

// ======================================================================
//  Verificador de misiones de etapa (SQLQuest 6).
//  Uso: dotnet SQLQuest.Verificador.dll <archivo.json> [idMision...]
//  Para cada misión: estructura → setup → "sin hacer nada no se cumple" →
//  comandos de consola de la solución → solución → objetivos → sin transacción
//  abierta → modo Estudiante (huecos canónicos) → conexión manual simulada.
// ======================================================================

var opciones = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    PropertyNameCaseInsensitive = true
};

if (args.Length == 0)
{
    Console.WriteLine("Uso: SQLQuest.Verificador <archivo.json> [id ...]");
    return 2;
}

var ruta = args[0];
var filtro = args.Skip(1).Select(int.Parse).ToHashSet();
// la contraseña de los servidores de esta instalación (la misma que usa el juego); {{CLAVE}} en las misiones
CredencialesServidores.Cargar();
List<Mission> misiones;
try
{
    var texto = File.ReadAllText(ruta).Replace("{{CLAVE}}", SandboxManager.Clave);
    misiones = JsonSerializer.Deserialize<List<Mission>>(texto, opciones) ?? new();
}
catch (Exception ex)
{
    Console.WriteLine("JSON inválido: " + ex.Message);
    return 1;
}

foreach (var m in misiones) if (m.Campana != "banco") m.Campana = m.EsDeRed ? "red" : "etapa";   // las misiones Banco conservan su campaña (rol sin privilegios)

var fallos = 0;
void Fallo(Mission m, string msg)
{
    fallos++;
    Console.WriteLine($"   ✗ [{m.Id}] {msg}");
}

// ---------- estructura ----------
var ids = new HashSet<int>();
foreach (var m in misiones)
{
    if (!ids.Add(m.Id)) Fallo(m, "id duplicado");
    if (string.IsNullOrWhiteSpace(m.Titulo)) Fallo(m, "sin título");
    if (string.IsNullOrWhiteSpace(m.Historia) || string.IsNullOrWhiteSpace(m.Briefing)) Fallo(m, "sin historia o briefing");
    if (m.XpRecompensa <= 0 || m.MonedasRecompensa <= 0) Fallo(m, "xp/monedas no positivos");
    if (m.Objetivos.Count == 0) Fallo(m, "sin objetivos");
    if (MissionBank.ValidarEtapa(m) is { } invalida) Fallo(m, "EL JUEGO LA DESCARTARÍA AL CARGAR: " + invalida);
    if (m.Pistas.Count < 2) Fallo(m, "menos de 2 pistas");
    if (m.Etapa == "scripting" && m.Objetivos.Any(o => o.EsPeticion && o.Peticion is null)) Fallo(m, "objetivo http/pagina sin peticion");
    if (m.Clase is null || m.Clase.Contenido.Length < 200) Fallo(m, "falta 'clase' o su contenido es muy corto (<200 caracteres)");
    if (m.Ayuda.Count < 2) Fallo(m, "menos de 2 entradas de 'ayuda'");
    if (m.TipoMision is not ("tutorial" or "principal" or "desafio")) Fallo(m, "tipo_mision inválido: " + m.TipoMision);
    if (m.Etapa is not ("postgres" or "redis" or "mysql" or "scripting")) Fallo(m, "etapa inválida: " + m.Etapa);
    if (m.Etapa == "scripting" && m.Objetivos.Any(o => o.EsConsulta)) Fallo(m, "scripting no admite objetivos consulta");
    if (m.Etapa == "scripting" && m.Objetivos.Any(o => o.EsConsola || o.EsEquipo) && m.Repositorio is null && m.Produccion is null)
        Fallo(m, "los objetivos consola/git/despliegue/servidor necesitan «repositorio» o «produccion» en la misión");
    if (m.Etapa != "scripting" && Dialectos.Normalizar(m.Motor) != (m.Etapa == "postgres" ? Dialectos.Postgres : m.Etapa == "mysql" ? Dialectos.MySql : Dialectos.Redis))
        Fallo(m, $"motor '{m.Motor}' no corresponde con la etapa '{m.Etapa}'");
    foreach (var o in m.Objetivos)
    {
        if (o.Tipo is not ("consulta" or "verificacion" or "consola" or "salida" or "http" or "archivo" or "pagina" or "git" or "despliegue" or "servidor"))
            Fallo(m, "tipo de objetivo inválido: " + o.Tipo);
        if ((o.Tipo is "verificacion" or "consola") && string.IsNullOrWhiteSpace(o.CheckSql)) Fallo(m, "objetivo sin check_sql: " + o.Descripcion);
        // http, pagina y los de equipo comprueban otras cosas (estado, selectores, git, producción): las filas son opcionales
        if (o.Tipo is not ("http" or "pagina" or "git" or "despliegue" or "servidor") && o.FilasEsperadas.Count == 0 && !o.Negado)
            Fallo(m, "objetivo sin filas_esperadas: " + o.Descripcion);
    }
}
var porEtapa = misiones.GroupBy(m => m.Etapa);
foreach (var g in porEtapa)
{
    Console.WriteLine($"Etapa {g.Key}: {g.Count(m => m.EsTutorial)} tutoriales · {g.Count(m => m.TipoMision == "principal")} principales · {g.Count(m => m.EsDesafio)} desafíos · {g.Count(m => m.ConexionManual)} con conexión manual");
}

// ---------- entorno ----------
var necesitaDocker = misiones.Where(m => filtro.Count == 0 || filtro.Contains(m.Id))
    .Any(m => Dialectos.Normalizar(m.Motor) is Dialectos.Postgres or Dialectos.MySql or Dialectos.Redis || m.EsScripting && ProyectoNexo.Motor(m, "postgres") != ProyectoNexo.Sqlite);
if (necesitaDocker)
{
    Console.WriteLine("Preparando entorno Docker…");
    await SandboxManager.PrepararAsync(new Progress<ProgresoSandbox>(p => { if (p.Clase == "error") Console.WriteLine("   " + p.Mensaje); }));
    foreach (var s in SandboxManager.Servicios) Console.WriteLine($"   {s.Nombre}: {s.Estado} {s.Detalle}");
}

var carpeta = Path.Combine(Path.GetTempPath(), "sqlquest_verificador" + (Environment.GetEnvironmentVariable("NEXO_MOTOR") is { Length: > 0 } nm ? "_" + nm : ""));
Directory.CreateDirectory(carpeta);

foreach (var m in misiones.Where(x => filtro.Count == 0 || filtro.Contains(x.Id)).OrderBy(x => x.Id))
{
    if (m.Etapa == "scripting")
    {
        Console.WriteLine($"[{m.Id}] {m.TipoMision} · S{m.Subetapa} · {m.Titulo}");
        var antes = fallos;
        try
        {
            if (m.Subetapa is < 1 or > 4) Fallo(m, "subetapa debe ser 1..4");
            if (m.Archivos.Count == 0) Fallo(m, "sin archivos iniciales");
            if (m.SolucionArchivos.Count == 0 && m.SolucionConsola.Count == 0) Fallo(m, "sin solucion_archivos ni solucion_consola");
            if (m.SolucionConsola.Count > 0 && m.Repositorio is null && m.Produccion is null)
                Fallo(m, "solucion_consola en una misión de Nexo sin repositorio ni produccion");
            foreach (var f in m.Permitidos.Concat(m.Desbloquea))
                if (NexoCaracteristicas.Todas.All(c => c.Id != f)) Fallo(m, "característica Nexo desconocida: " + f);
            // 1) proyecto inicial: no debe cumplir todos los objetivos
            var inicial = EjecutarNexo(m, carpeta, false);
            if (inicial.Ok.Count > 0 && inicial.Ok.All(x => x)) Fallo(m, "¡el proyecto inicial ya cumple todos los objetivos!");
            // 2) solución: debe cumplirlos todos, sin errores de bloqueo
            var sol = EjecutarNexo(m, carpeta, true);
            foreach (var e in sol.Errores) Fallo(m, "SOLUCIÓN error: " + e);
            for (var i = 0; i < sol.Ok.Count; i++)
                if (!sol.Ok[i]) Fallo(m, $"SOLUCIÓN: objetivo no cumplido: {m.Objetivos[i].Descripcion} → {sol.Detalle[i]}");
        }
        catch (Exception ex) { Fallo(m, "excepción: " + ex.Message); }
        if (fallos == antes) Console.WriteLine("   ✓ OK");
        continue;
    }
    Console.WriteLine($"[{m.Id}] {m.TipoMision} · {m.Titulo}");
    var fallosAntes = fallos;
    try
    {
        // 1) sin hacer nada no se cumple todo
        using (var motor = MotorFactory.Crear(m, Path.Combine(carpeta, $"m{m.Id}_a.db")))
        {
            motor.EjecutarSetup(m.SetupSql);
            var cumplidos = Evaluar(motor, m, new List<ResultadoConsulta>(), null).Result;
            if (cumplidos.All(x => x)) Fallo(m, "¡todos los objetivos se cumplen sin hacer nada!");
        }

        // 2) solución oficial (comandos de consola + SQL) en la consola del juego
        using (var consola = new ConsolaJuego(m, Path.Combine(carpeta, $"m{m.Id}_b.db")))
        {
            var motor = MotorFactory.Crear(m, Path.Combine(carpeta, $"m{m.Id}_b.db"));
            motor.EjecutarSetup(m.SetupSql);
            consola.AsignarMotor(motor);
            var consultas = new List<ResultadoConsulta>();
            foreach (var cmd in m.SolucionConsola)
            {
                // Los comandos de shell se ejecutan "desconectado" (como en una terminal aparte).
                using var shell = new ConsolaJuego(m, null);
                var r = await shell.EjecutarAsync(cmd);
                if (r.PideClave) r = await shell.EjecutarAsync(SandboxManager.Clave);
                if (r.Lineas.Any(l => l.Clase == "error"))
                    Fallo(m, $"comando de consola '{cmd}' falló: {string.Join(" | ", r.Lineas.Where(l => l.Clase == "error").Select(l => l.Texto))}");
                consultas.AddRange(r.Consultas);
            }
            if (!string.IsNullOrWhiteSpace(m.Solucion))
            {
                var salida = consola.Motor!.EjecutarJugador(m.Solucion, out var c);
                consultas.AddRange(c);
                var errores = salida.Where(l => l.Clase == "error").ToList();
                if (errores.Count > 0) Fallo(m, "la solución da error: " + string.Join(" | ", errores.Select(e => e.Texto)));
            }
            var ok = await Evaluar(consola.Motor!, m, consultas, consola);
            for (var i = 0; i < ok.Count; i++)
                if (!ok[i]) Fallo(m, $"SOLUCIÓN: objetivo no cumplido: {m.Objetivos[i].Descripcion} → check: {m.Objetivos[i].CheckSql} → obtenido: {Obtenido(consola.Motor!, m.Objetivos[i])}");
            if (consola.Motor!.TransaccionAbierta) Fallo(m, "la solución deja una transacción abierta");
        }

        // 3) modo Estudiante: plantillas guiadas con la primera alternativa de cada hueco
        if (m.SolucionConsola.Count == 0)
        {
            var pasos = m.Guiado.Count > 0 ? m.Guiado : GuiadoAutomatico.Generar(m);
            using var motor = MotorFactory.Crear(m, Path.Combine(carpeta, $"m{m.Id}_c.db"));
            motor.EjecutarSetup(m.SetupSql);
            var consultas = new List<ResultadoConsulta>();
            var huecos = 0;
            foreach (var p in pasos)
            {
                huecos += Regex.Matches(p.Plantilla, @"\[\[(.+?)\]\]").Count;
                var sql = Regex.Replace(p.Plantilla, @"\[\[(.+?)\]\]", mm => mm.Groups[1].Value.Split('|')[0]);
                var salida = motor.EjecutarJugador(sql, out var c);
                consultas.AddRange(c);
                if (salida.Any(l => l.Clase == "error")) Fallo(m, $"GUIADO paso '{p.Titulo}' da error: {string.Join(" | ", salida.Where(l => l.Clase == "error").Select(l => l.Texto))}");
            }
            if (huecos == 0) Fallo(m, "GUIADO: los pasos no tienen ningún hueco [[...]]");
            var ok = await Evaluar(motor, m, consultas, null);
            if (!ok.All(x => x)) Fallo(m, $"GUIADO: objetivos sin cumplir [{string.Join(",", ok)}]");
        }

        // 4) conexión manual simulada
        if (m.ConexionManual)
        {
            using var consola = new ConsolaJuego(m, null);
            var r = await consola.EjecutarAsync(consola.ComandoConexionSugerido);
            if (r.PideClave) r = await consola.EjecutarAsync(SandboxManager.Clave);
            if (!consola.Conectado) Fallo(m, "la conexión manual sugerida no conecta: " + string.Join(" | ", r.Lineas.Select(l => l.Texto)));
        }
    }
    catch (Exception ex)
    {
        Fallo(m, "excepción: " + ex.Message);
    }
    if (fallos == fallosAntes) Console.WriteLine("   ✓ OK");
}

Console.WriteLine();
Console.WriteLine(fallos == 0 ? $"RESULTADO: {misiones.Count} misiones verificadas sin fallos." : $"RESULTADO: {fallos} fallo(s).");
return fallos == 0 ? 0 : 1;

static (List<bool> Ok, List<string> Detalle, List<string> Errores) EjecutarNexo(Mission m, string carpeta, bool conSolucion)
{
    // mismo proyecto que el IDE: motor de la sub-etapa (NEXO_MOTOR=postgres|mysql elige el servidor desde la sub-etapa 3)
    var motor = ProyectoNexo.Motor(m, Environment.GetEnvironmentVariable("NEXO_MOTOR") ?? ProyectoNexo.Postgres);
    var raiz = Path.Combine(carpeta, $"nx{m.Id}_{(conSolucion ? "sol" : "ini")}");
    if (Directory.Exists(raiz)) Directory.Delete(raiz, true);
    Directory.CreateDirectory(raiz);
    // con repositorio/producción: primero el proyecto inicial (lo que se versiona y se despliega al empezar) y luego
    // la solución, en el punto que marque «@archivos» dentro de solucion_consola (o antes de las órdenes)
    var conEquipo = m.Repositorio is not null || m.Produccion is not null;
    void EscribirArchivos(bool solucion)
    {
        var iniciales = ProyectoNexo.Archivos(m, motor, false);
        foreach (var (k, v) in ProyectoNexo.Archivos(m, motor, solucion))
        {
            if (conEquipo && solucion && iniciales.TryGetValue(k, out var ini) && ini == v) continue;
            var d = Path.Combine(raiz, k);
            Directory.CreateDirectory(Path.GetDirectoryName(d)!);
            File.WriteAllText(d, v);
        }
    }
    EscribirArchivos(conSolucion && !conEquipo);
    ProyectoNexo.PrepararBd(m, motor, raiz);
    var permitidos = ProyectoNexo.Permitidos(m, motor);
    var errores = new List<string>();
    using var equipo = conEquipo ? new SQLQuest.Services.Nexo.Equipo.EntornoEquipo(raiz, m, (r, ct) => Host(r), "Tú") : null;
    if (equipo is not null)
    {
        equipo.Preparar();
        if (conSolucion)
        {
            var ordenes = m.SolucionConsola;
            if (!ordenes.Contains(SQLQuest.Services.Nexo.Equipo.EntornoEquipo.MarcaArchivos)) EscribirArchivos(true);
            foreach (var orden in ordenes)
            {
                if (orden == SQLQuest.Services.Nexo.Equipo.EntornoEquipo.MarcaArchivos) { EscribirArchivos(true); continue; }
                var lineas = equipo.Ejecutar(orden);
                if (Environment.GetEnvironmentVariable("VERIFICADOR_DETALLE") == "1")
                    foreach (var l in lineas) Console.WriteLine($"      {orden} │ {l.Texto}");
                if (lineas.Any(l => l.Texto.StartsWith("Error:") || l.Texto.Contains("no entiendo", StringComparison.OrdinalIgnoreCase)))
                    errores.Add($"orden «{orden}»: " + string.Join(" | ", lineas.Select(l => l.Texto)));
            }
        }
    }

    NexoHost Host(string? r = null)
    {
        var h = new NexoHost { RaizSandbox = r ?? raiz, Permitidos = permitidos, Semilla = 42, Redis = () => new SQLQuest.Services.Redis.RedisEmulador() };
        foreach (var (k, v) in m.Conexiones) h.Conexiones[k] = v;
        foreach (var c in m.ConexionesCaidas) h.ConexionesCaidas.Add(c);
        foreach (var e in m.EntradaEstandar) h.Entrada.Enqueue(e);
        return h;
    }
    SQLQuest.Services.Redis.RedisEmulador.Reiniciar();
    var salida = "";
    if (File.Exists(Path.Combine(raiz, m.Entrada)))
    {
        var r = NexoApi.EjecutarProyecto(raiz, m.Entrada, Host());
        salida = r.Salida;
        errores.AddRange(r.Errores.Select(e => $"{e.Archivo}:{e.Linea} {e.Tipo}: {e.Mensaje}"));
    }
    var respuestas = new Dictionary<MissionObjective, RespuestaHttp>();
    if (m.Objetivos.Any(o => o.EsPeticion))
    {
        using var app = ForjaApp.Cargar(raiz, Host());
        errores.AddRange(app.ErroresCarga.Select(e => $"carga {e.Archivo}:{e.Linea} {e.Mensaje}"));
        var mig = app.Migrar(); errores.AddRange(mig.Errores.Select(e => "migrar: " + e.Mensaje));
        var sem = app.Sembrar(); errores.AddRange(sem.Errores.Select(e => "sembrar: " + e.Mensaje));
        foreach (var o in m.Objetivos.Where(o => o.EsPeticion))
        {
            var p = o.Peticion!;
            RespuestaHttp? ultima = null;
            for (var i = 0; i < Math.Max(1, p.Repetir); i++)
            {
                var req = SolicitudHttp.Crear(p.Metodo, p.Ruta, p.Cuerpo.ToDictionary(kv => kv.Key, kv => (object?)kv.Value), p.Ip);
                foreach (var (k, v) in p.Cabeceras) req.Cabeceras[k] = v;
                ultima = app.Despachar(req);
            }
            respuestas[o] = ultima!;
        }
    }
    var ok = new List<bool>();
    var det = new List<string>();
    using var bd = ProyectoNexo.AbrirBd(m, motor, raiz);
    foreach (var o in m.Objetivos)
    {
        bool c; string d;
        if (!ProyectoNexo.Aplica(o, motor)) { c = true; d = "no aplica a " + motor; }
        else if (o.EsSalida)
        {
            var cont = o.FilasEsperadas.SelectMany(f => f).All(t => TextoFlexible.Contiene(salida, t));
            c = o.Negado ? !cont : cont; d = "salida: " + (salida.Length > 300 ? salida[..300] + "…" : salida);
        }
        else if (o.EsArchivo)
        {
            var ruta = Path.Combine(raiz, o.Archivo);
            var texto = File.Exists(ruta) ? File.ReadAllText(ruta) : null;
            var cont = texto is not null && o.FilasEsperadas.SelectMany(f => f).All(t => TextoFlexible.Contiene(texto, t));
            c = texto is not null && (o.Negado ? !cont : cont); d = texto is null ? "archivo inexistente" : "archivo: " + (texto.Length > 200 ? texto[..200] : texto);
        }
        else if (o.EsPagina)
        {
            var r = respuestas.GetValueOrDefault(o);
            c = ObjetivoPagina.Evaluar(o, r, out var detalle);
            d = detalle + (r is null ? "" : $" · {(r.Cuerpo.Length > 300 ? r.Cuerpo[..300] : r.Cuerpo)} {string.Join(" | ", r.Errores.Select(e => e.Mensaje))}");
        }
        else if (o.EsEquipo || o.EsConsola)
        {
            if (equipo is null) { c = false; d = "objetivo de equipo sin repositorio ni produccion"; }
            else { c = equipo.Evaluar(o, out var detalle); d = detalle; }
        }
        else if (o.EsHttp)
        {
            var r = respuestas.GetValueOrDefault(o);
            var cont = r is not null && o.FilasEsperadas.SelectMany(f => f).All(t => TextoFlexible.Contiene(r.Cuerpo, t));
            c = r is not null && r.Estado == o.EstadoEsperado && (o.Negado ? !cont || o.FilasEsperadas.Count == 0 : cont);
            d = r is null ? "sin respuesta" : $"HTTP {r.Estado}: {(r.Cuerpo.Length > 300 ? r.Cuerpo[..300] : r.Cuerpo)} {string.Join(" | ", r.Errores.Select(e => e.Mensaje))}";
        }
        else
        {
            var sql = ProyectoNexo.CheckSql(o, motor);
            var res = bd?.Consultar(sql);
            c = ProyectoNexo.Coincide(res, o.FilasEsperadas, o.OrdenExacto);
            d = res is null ? $"check_sql ERROR/NULL ({motor}): {sql}" : "[" + string.Join("; ", res.Filas.Take(5).Select(f => string.Join(",", f))) + "]";
        }
        ok.Add(c); det.Add(d);
    }
    return (ok, det, errores);
}

static async Task<List<bool>> Evaluar(IMotorSql motor, Mission m, List<ResultadoConsulta> consultas, ConsolaJuego? consola)
{
    var res = new List<bool>();
    foreach (var o in m.Objetivos)
    {
        bool ok;
        if (o.EsConsulta) ok = consultas.Any(c => MotorSql.Coincide(c, o.FilasEsperadas, o.OrdenExacto));
        else if (o.EsConsola)
        {
            if (consola is null) { ok = false; }
            else
            {
                using var shell = new ConsolaJuego(m, null);
                var texto = await shell.TextoDeComandoAsync(o.CheckSql);
                var contiene = o.FilasEsperadas.SelectMany(f => f).All(t => TextoFlexible.Contiene(texto, t));
                ok = o.Negado ? !contiene : contiene;
            }
        }
        else if (o.EsSalida || o.EsPeticion) ok = false;
        else ok = MotorSql.Coincide(motor.Consultar(o.CheckSql), o.FilasEsperadas, o.OrdenExacto);
        res.Add(ok);
    }
    return res;
}

static string Obtenido(IMotorSql motor, MissionObjective o)
{
    if (o.EsConsulta || o.EsConsola) return "(depende de la ejecución)";
    var r = motor.Consultar(o.CheckSql);
    return r is null ? "ERROR/NULL" : "[" + string.Join("; ", r.Filas.Take(5).Select(f => string.Join(",", f))) + "]";
}
