// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Diagnostics;
using SQLQuest.Services.Nexo;
using SQLQuest.Services.Redis;
using NexoApi = SQLQuest.Services.Nexo.Nexo;

namespace NexoPruebas;

/// <summary>Batería de pruebas del intérprete Nexo.</summary>
public static partial class Pruebas
{
    private static int _ok, _fallos;
    private static readonly List<string> Fallidas = new();
    private static string? _filtro;
    private static readonly List<string> Temporales = new();

    public static int Ejecutar(string? filtro)
    {
        _filtro = filtro;
        new RedisEmulador().Ejecutar("FLUSHALL");
        var sw = Stopwatch.StartNew();
        try
        {
            Lenguaje();
            Clases();
            Errores();
            Desbloqueo();
            Sintaxis();
            Biblioteca();
            BaseDeDatos();
            OrmPruebas();
            RedisPruebas();
            ForjaPruebas();
            PlantillasPruebas();
            ServidorPruebas();
            EquipoPruebas();
            RedRetosPruebas();
            EventosPruebas();
            ConsolaPruebas();
            PaginaPruebas();
            Proyecto();
            Limites();
            Robustez();
            Medios();
            Arquitectura();
            LaboratorioPruebas();
            Motores();
            AsistentePruebas();
            Progresion();
            Credenciales();   // la última: cambia la clave del proceso (al terminar vuelve a «sqlquest»)
        }
        finally
        {
            foreach (var d in Temporales) try { Directory.Delete(d, true); } catch { }
        }
        Console.WriteLine();
        Console.WriteLine($"Resultado: {_ok} correctas, {_fallos} fallidas ({sw.ElapsedMilliseconds} ms).");
        foreach (var f in Fallidas) Console.WriteLine("  ✗ " + f);
        return _fallos == 0 ? 0 : 1;
    }

    // ───────── utilidades ─────────

    public static string Temp()
    {
        var d = Path.Combine(Path.GetTempPath(), "nexo-pruebas-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(d);
        Temporales.Add(d);
        return d;
    }

    private static bool Activa(string nombre) => _filtro == null || nombre.Contains(_filtro, StringComparison.OrdinalIgnoreCase);

    public static void Check(string nombre, bool cond, string detalle = "")
    {
        if (!Activa(nombre)) return;
        if (cond) { _ok++; Console.WriteLine("  ✓ " + nombre); }
        else
        {
            _fallos++;
            Fallidas.Add(nombre);
            Console.WriteLine("  ✗ " + nombre + (detalle.Length > 0 ? "\n" + Sangrar(detalle) : ""));
        }
    }

    private static string Sangrar(string s) => string.Join("\n", s.Split('\n').Select(l => "      " + l));

    private static string Detalle(NexoResultado r) =>
        "salida:\n" + r.Salida + "\nerrores:\n" + string.Join("\n", r.Errores.Select(e => e.Descripcion));

    public static NexoResultado Correr(string codigo, NexoHost? host = null) =>
        NexoApi.EjecutarCodigo(codigo, host ?? new NexoHost { RaizSandbox = Temp() });

    /// <summary>Ejecuta y compara la salida exacta.</summary>
    public static void Salida(string nombre, string codigo, string esperado, NexoHost? host = null)
    {
        if (!Activa(nombre)) return;
        var r = Correr(codigo, host);
        var ok = r.Exito && r.Salida.Replace("\r", "").TrimEnd('\n') == esperado.Replace("\r", "").TrimEnd('\n');
        Check(nombre, ok, "esperado:\n" + esperado + "\n" + Detalle(r));
    }

    /// <summary>Ejecuta y espera un error no capturado de cierto tipo (y opcionalmente línea / texto).</summary>
    public static NexoResultado? Falla(string nombre, string codigo, string tipo, int? linea = null, string? contiene = null, NexoHost? host = null)
    {
        if (!Activa(nombre)) return null;
        var r = Correr(codigo, host);
        var e = r.Errores.FirstOrDefault();
        var ok = !r.Exito && e != null && e.Tipo == tipo && (linea == null || e.Linea == linea) && (contiene == null || e.Mensaje.Contains(contiene));
        Check(nombre, ok, $"esperado {tipo} en línea {linea} con «{contiene}»\n" + Detalle(r));
        return r;
    }

    public static void Seccion(string s) => Console.WriteLine("\n■ " + s);
}
