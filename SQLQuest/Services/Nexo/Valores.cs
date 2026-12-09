// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Runtime.CompilerServices;

namespace SQLQuest.Services.Nexo;

// Modelo de valores en tiempo de ejecución:
//   null → null, bool → bool, int → long, float → double, str → string,
//   list → NxLista, dict → NxDict, rango → NxRango, funciones → NxFuncion/NxNativa/NxLigado,
//   clases → NxClase, objetos → NxInstancia, módulos → NxModulo.

/// <summary>Lista de Nexo.</summary>
public sealed class NxLista
{
    public readonly List<object?> Items;
    public NxLista() { Items = new List<object?>(); }
    public NxLista(List<object?> items) { Items = items; }
    public NxLista(IEnumerable<object?> items) { Items = new List<object?>(items); }
}

/// <summary>Diccionario de Nexo (mantiene el orden de inserción).</summary>
public sealed class NxDict
{
    public readonly OrderedDictionary<object, object?> Items = new(ComparadorClave.Instancia);
    public object? this[string k] { get => Items.TryGetValue(k, out var v) ? v : null; set => Items[k] = value; }
    public static NxDict De(IEnumerable<KeyValuePair<string, object?>> pares)
    {
        var d = new NxDict();
        foreach (var kv in pares) d.Items[kv.Key] = kv.Value;
        return d;
    }
}

/// <summary>Rango de enteros [Inicio, Fin) con paso.</summary>
public sealed class NxRango
{
    public long Inicio, Fin, Paso = 1;
    // Int128: con rangos de extremo a extremo (long.MinValue..long.MaxValue) la resta desbordaba
    public long Longitud => (long)Int128.Min(long.MaxValue, Paso > 0
        ? Int128.Max(0, ((Int128)Fin - Inicio + Paso - 1) / Paso)
        : Int128.Max(0, ((Int128)Inicio - Fin - Paso - 1) / -(Int128)Paso));
    public bool Contiene(long v) => Paso > 0 ? v >= Inicio && v < Fin && (v - Inicio) % Paso == 0 : v <= Inicio && v > Fin && (Inicio - v) % -Paso == 0;
    public IEnumerable<long> Valores()
    {
        // se para antes de que i + Paso desborde (si no, daba la vuelta a negativo y seguía para siempre)
        if (Paso > 0)
            for (long i = Inicio; i < Fin; i += Paso) { yield return i; if (i > long.MaxValue - Paso) yield break; }
        else
            for (long i = Inicio; i > Fin; i += Paso) { yield return i; if (i < long.MinValue - Paso) yield break; }
    }
}

/// <summary>Función definida en Nexo (con su entorno capturado: closure).</summary>
public sealed class NxFuncion
{
    public FnDecl Decl;
    public Entorno Cierre;
    public NxClase? Duenio;
    /// <summary>Para funciones anónimas creadas dentro de un método: el self de ese método.</summary>
    public object? SelfCapturado;
    public NxFuncion(FnDecl d, Entorno cierre, NxClase? duenio = null) { Decl = d; Cierre = cierre; Duenio = duenio; }
    public string Nombre => Duenio != null ? $"{Duenio.Nombre}.{Decl.Nombre}" : Decl.Nombre;
}

/// <summary>Firma de una función nativa. <paramref name="self"/> es el receptor (objeto o clase) si es un método.</summary>
public delegate object? NativaFn(Interprete it, object? self, Args a);

/// <summary>Función implementada en C#.</summary>
public sealed class NxNativa
{
    public string Nombre;
    public NativaFn Fn;
    public NxNativa(string nombre, NativaFn fn) { Nombre = nombre; Fn = fn; }
}

/// <summary>Método ligado a un receptor (obj.metodo sin llamar).</summary>
public sealed class NxLigado
{
    public object Receptor;
    public object Fn;
    public NxLigado(object receptor, object fn) { Receptor = receptor; Fn = fn; }
}

/// <summary>Información de un método de clase.</summary>
public sealed class MetodoInfo
{
    public object Fn = null!; // NxFuncion o NxNativa
    public bool Estatico, Privado;
    public NxClase Duenio = null!;
    public FnDecl? Decl;
}

/// <summary>Información de un campo (de instancia o estático).</summary>
public sealed class CampoInfo
{
    public string Nombre = "";
    public TipoAnot? Tipo;
    public Expr? Defecto;
    public bool Privado, Estatico, Const;
    public NxClase Duenio = null!;
    public object? ValorNativo; // valor por defecto para campos de clases nativas
}

/// <summary>Clase (o interfaz) de Nexo.</summary>
public sealed class NxClase
{
    public string Nombre;
    public NxClase? Padre;
    public bool EsInterfaz;
    public readonly Dictionary<string, MetodoInfo> Metodos = new();
    public readonly Dictionary<string, object?> Estaticos = new();
    public readonly Dictionary<string, CampoInfo> InfoEstaticos = new();
    public readonly List<CampoInfo> CamposInstancia = new();
    public readonly Dictionary<string, CampoInfo> TodosCampos = new();
    public readonly List<NxClase> Interfaces = new();
    public Entorno? EnvDef;
    /// <summary>Si no es null, la clase no se puede instanciar desde Nexo (objetos creados solo por la biblioteca).</summary>
    public string? NoInstanciable;
    public NxClase(string nombre, NxClase? padre = null)
    {
        Nombre = nombre; Padre = padre;
        if (padre != null) foreach (var kv in padre.TodosCampos) TodosCampos[kv.Key] = kv.Value;
    }

    public MetodoInfo? BuscarMetodo(string nombre)
    {
        for (var c = this; c != null; c = c.Padre)
            if (c.Metodos.TryGetValue(nombre, out var m)) return m;
        return null;
    }

    public NxClase? DuenioEstatico(string nombre)
    {
        for (var c = this; c != null; c = c.Padre)
            if (c.Estaticos.ContainsKey(nombre)) return c;
        return null;
    }

    public bool TryEstatico(string nombre, out object? valor)
    {
        var d = DuenioEstatico(nombre);
        if (d != null) { valor = d.Estaticos[nombre]; return true; }
        valor = null; return false;
    }

    public bool EsSubclaseDe(NxClase otra)
    {
        for (var c = this; c != null; c = c.Padre)
        {
            if (ReferenceEquals(c, otra)) return true;
            foreach (var i in c.Interfaces) if (i.EsSubclaseDe(otra)) return true;
        }
        return false;
    }

    public void Nativo(string nombre, NativaFn fn, bool estatico = false) =>
        Metodos[nombre] = new MetodoInfo { Fn = new NxNativa($"{Nombre}.{nombre}", fn), Estatico = estatico, Duenio = this };

    public void Estatico(string nombre, object? valor)
    {
        Estaticos[nombre] = valor;
        InfoEstaticos[nombre] = new CampoInfo { Nombre = nombre, Estatico = true, Duenio = this };
    }

    public override string ToString() => Nombre;
}

/// <summary>Objeto (instancia de una clase).</summary>
public sealed class NxInstancia
{
    public NxClase Clase;
    public readonly Dictionary<string, object?> Campos = new();
    public object? Nativo;
    public NxInstancia(NxClase c) { Clase = c; }
    public object? this[string k] { get => Campos.TryGetValue(k, out var v) ? v : null; set => Campos[k] = value; }
}

/// <summary>Módulo (de la biblioteca estándar o un archivo del proyecto).</summary>
public sealed class NxModulo
{
    public string Nombre;
    public readonly Dictionary<string, object?> Miembros = new();
    public Entorno? Env;
    public bool Cargando;
    public NxModulo(string nombre) { Nombre = nombre; }

    public bool TryObtener(string n, out object? v)
    {
        if (Miembros.TryGetValue(n, out v)) return true;
        if (Env != null && Env.BuscarLocal(n) is { } r) { v = r.Valor; return true; }
        v = null; return false;
    }

    public void Fn(string nombre, NativaFn fn) => Miembros[nombre] = new NxNativa($"{Nombre}.{nombre}", fn);
}

/// <summary>Importación perezosa (para dependencias circulares entre archivos).</summary>
public sealed class NxPerezoso
{
    public NxModulo Modulo;
    public string Nombre;
    public NxPerezoso(NxModulo m, string n) { Modulo = m; Nombre = n; }
}

/// <summary>Variable (ranura) de un entorno.</summary>
public sealed class Ranura
{
    public object? Valor;
    public TipoAnot? Tipo;
    public bool Const;
}

/// <summary>Ámbito léxico de variables.</summary>
public sealed class Entorno
{
    private Dictionary<string, Ranura>? _vars;
    public readonly Entorno? Padre;
    public Entorno(Entorno? padre) { Padre = padre; }

    public Ranura? BuscarLocal(string n) => _vars != null && _vars.TryGetValue(n, out var r) ? r : null;

    /// <summary>Nombres definidos en este ámbito (para el autocompletado del editor).</summary>
    public IEnumerable<string> NombresLocales => (IEnumerable<string>?)_vars?.Keys ?? Array.Empty<string>();

    public Ranura? Buscar(string n)
    {
        for (var e = this; e != null; e = e.Padre)
            if (e._vars != null && e._vars.TryGetValue(n, out var r)) return r;
        return null;
    }

    public Ranura Definir(string n, object? v, TipoAnot? tipo = null, bool esConst = false)
    {
        _vars ??= new Dictionary<string, Ranura>();
        var r = new Ranura { Valor = v, Tipo = tipo, Const = esConst };
        _vars[n] = r;
        return r;
    }

    public IEnumerable<KeyValuePair<string, Ranura>> Locales => _vars ?? Enumerable.Empty<KeyValuePair<string, Ranura>>();
}

/// <summary>Comparador de claves de diccionario con la igualdad de Nexo (1 == 1.0).</summary>
public sealed class ComparadorClave : IEqualityComparer<object>
{
    public static readonly ComparadorClave Instancia = new();
    public new bool Equals(object? a, object? b) => Ops.Iguales(a, b);
    public int GetHashCode(object o) => o switch
    {
        long l => l.GetHashCode(),
        double d when Math.Floor(d) == d && Math.Abs(d) < 9e18 => ((long)d).GetHashCode(),
        double d => d.GetHashCode(),
        string s => StringComparer.Ordinal.GetHashCode(s),
        bool b => b ? 1 : 0,
        _ => RuntimeHelpers.GetHashCode(o),
    };
}

/// <summary>Argumentos recibidos por una función nativa (posicionales + con nombre).</summary>
public sealed class Args
{
    public readonly List<object?> P;
    public readonly Dictionary<string, object?>? K;
    public readonly string Fn;
    private readonly Interprete _it;

    public Args(Interprete it, string fn, List<object?> p, Dictionary<string, object?>? k)
    {
        _it = it; Fn = fn; P = p; K = k;
    }

    public int Count => P.Count;
    public object? this[int i] => i < P.Count ? P[i] : null;

    public bool Tiene(int i, string nombre) => i < P.Count || (K != null && K.ContainsKey(nombre));

    public object? Get(int i, string nombre, object? def = null)
    {
        if (i >= 0 && i < P.Count) return P[i];
        if (K != null && K.TryGetValue(nombre, out var v)) return v;
        return def;
    }

    private object? Req(int i, string nombre)
    {
        if (!Tiene(i, nombre)) throw _it.Error("ErrorTipo", $"{Fn}(): falta el argumento «{nombre}».");
        return Get(i, nombre);
    }

    private NexoError Tipo(string nombre, string esperado, object? v) =>
        _it.Error("ErrorTipo", $"{Fn}(): el argumento «{nombre}» debe ser {esperado}, pero se recibió {Interprete.TipoDe(v)}.");

    public string Str(int i, string nombre) => Req(i, nombre) is string s ? s : throw Tipo(nombre, "str", Get(i, nombre));
    public string? StrOpt(int i, string nombre, string? def = null)
    {
        var v = Get(i, nombre, def);
        return v is null ? null : v as string ?? throw Tipo(nombre, "str", v);
    }
    public long Int(int i, string nombre) => Req(i, nombre) switch
    {
        long l => l,
        double d when Math.Floor(d) == d => (long)d,
        var v => throw Tipo(nombre, "int", v),
    };
    public long IntOpt(int i, string nombre, long def) => Tiene(i, nombre) && Get(i, nombre) != null ? Int(i, nombre) : def;
    public double Num(int i, string nombre) => Req(i, nombre) switch
    {
        long l => l,
        double d => d,
        var v => throw Tipo(nombre, "un número", v),
    };
    public NxLista Lista(int i, string nombre) => Req(i, nombre) as NxLista ?? throw Tipo(nombre, "list", Get(i, nombre));
    public NxDict Dict(int i, string nombre) => Req(i, nombre) as NxDict ?? throw Tipo(nombre, "dict", Get(i, nombre));
    public object Fun(int i, string nombre)
    {
        var v = Req(i, nombre);
        return v is NxFuncion or NxNativa or NxLigado or NxClase ? v! : throw Tipo(nombre, "una función", v);
    }
    public NxClase Clase(int i, string nombre) => Req(i, nombre) as NxClase ?? throw Tipo(nombre, "una clase", Get(i, nombre));
    public bool Bool(int i, string nombre, bool def = false) => Tiene(i, nombre) ? Ops.Verdad(Get(i, nombre)) : def;
    public object? Any(int i, string nombre) => Req(i, nombre);
}

/// <summary>Error de Nexo lanzado (instancia de una clase Error) en tiempo de ejecución.</summary>
public sealed class NexoError : Exception
{
    public NxInstancia Valor { get; }
    public string Archivo { get; set; } = "";
    public int Linea { get; set; }
    public List<string> Traza { get; set; } = new();
    public NexoError(NxInstancia valor, string mensaje) : base(mensaje) { Valor = valor; }
    public string Tipo => Valor.Clase.Nombre;
    public string Mensaje => Valor.Campos.TryGetValue("mensaje", out var m) ? m?.ToString() ?? "" : "";
}

/// <summary>Interrupción no capturable (límite de pasos, cancelación).</summary>
public sealed class NexoAbortar : Exception
{
    public string Tipo { get; }
    public string Archivo { get; set; } = "";
    public int Linea { get; set; }
    public List<string> Traza { get; set; } = new();
    public NexoAbortar(string tipo, string mensaje) : base(mensaje) { Tipo = tipo; }
}
