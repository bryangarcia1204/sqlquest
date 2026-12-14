// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Globalization;
using System.Text;

namespace SQLQuest.Services.Nexo;

/// <summary>Marco de la pila de llamadas (para la traza de errores).</summary>
public sealed class Marco
{
    public string Nombre = "";
    public string Archivo = "";
    public int Linea;
    public object? Self;
    public NxClase? Clase;
    /// <summary>true mientras se pinta una plantilla de Forja: ahí <c>fila.nombre</c> también lee la clave de un diccionario.</summary>
    public bool EsPlantilla;
}

/// <summary>Origen de un error lanzado (se conserva al relanzarlo).</summary>
internal sealed class OrigenError
{
    public string Archivo = "";
    public int Linea;
    public List<string> Traza = new();
}

/// <summary>Intérprete de Nexo (recorre el árbol sintáctico).</summary>
public sealed partial class Interprete
{
    public NexoHost Host { get; }
    public StringBuilder Salida = new();
    public readonly List<string> SqlEjecutado = new();
    public readonly List<IDisposable> Recursos = new();
    public readonly Entorno Globales = new(null);
    public string RaizProyecto { get; }
    public string? RaizSandbox { get; }
    public readonly Dictionary<string, NxClase> ClasesError = new();
    public Random Azar { get; }
    public object? ValorRetorno;
    public readonly List<Marco> Pila = new();
    public Marco Actual = new() { Nombre = "<principal>" };

    private long _pasos;
    private int _prof;
    private bool _truncada;
    private readonly Dictionary<string, NxModulo> _std = new();
    private readonly Dictionary<string, NxModulo> _archivos = new();
    /// <summary>Estado interno de los módulos (clases nativas, conexiones...).</summary>
    public readonly Dictionary<string, object> Estado = new();
    /// <summary>Módulos que se inyectan automáticamente en cada archivo cargado (lo usa Forja).</summary>
    public readonly Dictionary<string, object?> Inyectados = new();

    public Interprete(NexoHost host, string? raizProyecto)
    {
        Host = host;
        RaizSandbox = string.IsNullOrWhiteSpace(host.RaizSandbox) ? raizProyecto : host.RaizSandbox;
        RaizProyecto = raizProyecto ?? RaizSandbox ?? "";
        Azar = host.Semilla is int s ? new Random(s) : new Random();
        Pila.Add(Actual);
        Builtins.Registrar(this);
    }

    // ───────── control de recursos ─────────

    public void ReiniciarPasos() { _pasos = 0; }

    public void Paso()
    {
        if (++_pasos > Host.LimitePasos)
            throw Abortar($"Se superó el límite de {Host.LimitePasos.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.')} pasos de ejecución: posible bucle infinito.");
        if ((_pasos & 4095) == 0 && Host.Cancelacion.IsCancellationRequested)
            throw Abortar("Ejecución cancelada por el usuario.");
    }

    private NexoAbortar Abortar(string msg) =>
        new("ErrorLimite", msg) { Archivo = Actual.Archivo, Linea = Actual.Linea, Traza = Traza() };

    public void Escribir(string s)
    {
        if (_truncada) return;
        if (Salida.Length + s.Length > Host.LimiteSalida)
        {
            int cabe = Math.Max(0, Host.LimiteSalida - Salida.Length);
            Salida.Append(s, 0, cabe);
            Salida.Append("\n[salida truncada: se superó el límite de caracteres]\n");
            _truncada = true;
            Host.AlEscribir?.Invoke(s[..cabe]);
            return;
        }
        Salida.Append(s);
        Host.AlEscribir?.Invoke(s);
    }

    public void Liberar()
    {
        for (int i = Recursos.Count - 1; i >= 0; i--)
        {
            try { Recursos[i].Dispose(); } catch { /* ignorar */ }
        }
        Recursos.Clear();
    }

    // ───────── errores ─────────

    public NexoError Error(string tipo, string mensaje)
    {
        if (!ClasesError.TryGetValue(tipo, out var c)) c = ClasesError["Error"];
        return Lanzar(CrearError(c, mensaje));
    }

    public NxInstancia CrearError(NxClase c, string mensaje)
    {
        var inst = new NxInstancia(c);
        inst.Campos["mensaje"] = mensaje;
        inst.Campos["linea"] = (long)Actual.Linea;
        return inst;
    }

    /// <summary>Prepara la excepción C# que transporta una instancia de error de Nexo.</summary>
    public NexoError Lanzar(NxInstancia inst)
    {
        var msg = inst.Campos.TryGetValue("mensaje", out var m) ? ATexto(m) : "";
        var ex = new NexoError(inst, msg);
        if (inst.Nativo is OrigenError o)
        {
            ex.Archivo = o.Archivo; ex.Linea = o.Linea; ex.Traza = o.Traza;
        }
        else
        {
            var orig = new OrigenError { Archivo = Actual.Archivo, Linea = Actual.Linea, Traza = Traza() };
            inst.Nativo = orig;
            inst.Campos["linea"] = (long)Actual.Linea;
            ex.Archivo = orig.Archivo; ex.Linea = orig.Linea; ex.Traza = orig.Traza;
        }
        return ex;
    }

    public List<string> Traza()
    {
        var l = new List<string>();
        for (int i = Pila.Count - 1; i >= 0 && l.Count < 8; i--)
        {
            var m = Pila[i];
            if (m.Archivo.Length == 0) continue;
            l.Add(m.Nombre.StartsWith('<') ? $"en {m.Archivo}:{m.Linea}" : $"en {m.Nombre}() — {m.Archivo}:{m.Linea}");
        }
        if (Pila.Count > 8) l.Add($"... ({Pila.Count - 8} llamadas más)");
        return l;
    }

    // ───────── tipos y texto ─────────

    public static string TipoDe(object? v) => v switch
    {
        null => "null",
        bool => "bool",
        long => "int",
        double => "float",
        string => "str",
        NxLista => "list",
        NxDict => "dict",
        NxRango => "rango",
        NxFuncion or NxNativa or NxLigado => "fn",
        NxClase c => c.EsInterfaz ? "interfaz" : "clase",
        NxModulo => "modulo",
        NxInstancia i => i.Clase.Nombre,
        _ => v.GetType().Name,
    };

    public string ATexto(object? v) => v switch
    {
        null => "null",
        string s => s,
        bool b => b ? "true" : "false",
        long l => l.ToString(CultureInfo.InvariantCulture),
        double d => Ops.FormatoReal(d),
        _ => Repr(v, 0),
    };

    public string Repr(object? v, int prof = 0)
    {
        if (prof > 30) return "...";
        switch (v)
        {
            case null: return "null";
            case string s: return prof == 0 ? s : Ops.Comillas(s);
            case bool b: return b ? "true" : "false";
            case long l: return l.ToString(CultureInfo.InvariantCulture);
            case double d: return Ops.FormatoReal(d);
            case NxLista lista:
                {
                    var sb = new StringBuilder("[");
                    for (int i = 0; i < lista.Items.Count; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        if (sb.Length > 100_000) { sb.Append("..."); break; }
                        sb.Append(Repr(lista.Items[i], prof + 1));
                    }
                    return sb.Append(']').ToString();
                }
            case NxDict d:
                {
                    var sb = new StringBuilder("{");
                    bool primero = true;
                    foreach (var kv in d.Items)
                    {
                        if (!primero) sb.Append(", ");
                        primero = false;
                        if (sb.Length > 100_000) { sb.Append("..."); break; }
                        sb.Append(Repr(kv.Key, prof + 1)).Append(": ").Append(Repr(kv.Value, prof + 1));
                    }
                    return sb.Append('}').ToString();
                }
            case NxRango r: return r.Paso == 1 ? $"{r.Inicio}..{r.Fin}" : $"rango({r.Inicio}, {r.Fin}, {r.Paso})";
            case NxFuncion f: return $"<fn {f.Nombre}>";
            case NxNativa n: return $"<fn {n.Nombre}>";
            case NxLigado lg: return $"<método {(lg.Fn is NxFuncion ff ? ff.Nombre : ((NxNativa)lg.Fn).Nombre)}>";
            case NxClase c: return c.EsInterfaz ? $"<interfaz {c.Nombre}>" : $"<clase {c.Nombre}>";
            case NxModulo m: return $"<módulo {m.Nombre}>";
            case NxInstancia inst:
                {
                    var tx = inst.Clase.BuscarMetodo("__texto");
                    if (tx != null) return ATexto(Llamar(tx.Fn, new List<object?>(), null, inst));
                    if (inst.Clase.EsSubclaseDe(ClasesError["Error"]))
                        return $"{inst.Clase.Nombre}: {ATexto(inst["mensaje"])}";
                    var sb = new StringBuilder("<").Append(inst.Clase.Nombre);
                    int n = 0;
                    foreach (var kv in inst.Campos)
                    {
                        if (inst.Clase.TodosCampos.TryGetValue(kv.Key, out var info) && info.Privado) continue;
                        sb.Append(n++ == 0 ? " " : ", ").Append(kv.Key).Append('=').Append(Repr(kv.Value, prof + 1));
                        if (n > 12) { sb.Append(", ..."); break; }
                    }
                    return sb.Append('>').ToString();
                }
        }
        return v.ToString() ?? "";
    }

    // ───────── anotaciones de tipo ─────────

    public object? Coercer(object? v, TipoAnot t, Entorno? env, string contexto)
    {
        if (Cumple(v, t, env, out var conv)) return conv;
        throw Error("ErrorTipo", $"Tipo incorrecto en {contexto}: se esperaba {t} pero se recibió {TipoDe(v)}" +
            (v is string or long or double or bool ? $" ({Repr(v, 1)})." : "."));
    }

    public bool Cumple(object? v, TipoAnot t, Entorno? env, out object? conv)
    {
        conv = v;
        if (v is null) return t.Nulable || t.Nombre is "any" or "null" or "void";
        switch (t.Nombre)
        {
            case "any": return true;
            case "int": return v is long;
            case "float":
                if (v is long l) { conv = (double)l; return true; }
                return v is double;
            case "num": return v is long or double;
            case "str": return v is string;
            case "bool": return v is bool;
            case "list": return v is NxLista;
            case "dict": return v is NxDict;
            case "rango": return v is NxRango;
            case "fn": return v is NxFuncion or NxNativa or NxLigado or NxClase;
            case "void" or "null": return false;
        }
        var r = env?.Buscar(t.Nombre) ?? Globales.Buscar(t.Nombre);
        var tipo = r?.Valor is NxPerezoso p ? Resolver(p) : r?.Valor;
        if (tipo is NxClase clase) return v is NxInstancia inst && inst.Clase.EsSubclaseDe(clase);
        // clases internas (Conexion, Sentencia…): no son nombres globales, pero sí tipos válidos para anotar
        if (TiposNativos.Contains(t.Nombre))
        {
            for (var c = (v as NxInstancia)?.Clase; c != null; c = c.Padre)
                if (c.Nombre == t.Nombre) return true;
            return false;
        }
        throw Error("ErrorTipo", $"Tipo desconocido «{t.Nombre}» en una anotación de tipo.");
    }

    /// <summary>
    /// Clases internas de la biblioteca que se pueden usar en anotaciones de tipo sin importarlas
    /// (<c>let c: Conexion = db.conectar(...)</c>, <c>fn f(req: Solicitud)</c>). Una clase propia con el mismo nombre manda.
    /// </summary>
    public static readonly IReadOnlySet<string> TiposNativos = new HashSet<string>(StringComparer.Ordinal)
    {
        "Conexion", "Sentencia", "Consulta", "Redis", "Solicitud", "Respuesta", "Esquema", "Plano", "Columna",
        "Campo", "Modelo", "Comando", "Controlador", "Ruta", "RutaRegistrada", "Middleware",
    };

    // ───────── llamadas ─────────

    private static readonly List<object?> SinArgs = new();

    public object? Llamar(object? f, List<object?> pos, Dictionary<string, object?>? kw = null, object? receptor = null)
    {
        switch (f)
        {
            case NxFuncion fn: return LlamarFuncion(fn, receptor, pos, kw);
            case NxNativa n: return LlamarNativa(n, receptor, pos, kw);
            case NxLigado b: return Llamar(b.Fn, pos, kw, b.Receptor);
            case NxClase c: return Instanciar(c, pos, kw);
        }
        throw Error("ErrorTipo", $"Un valor de tipo {TipoDe(f)} no se puede llamar como función.");
    }

    public object? Llamar(object? f, params object?[] args) => Llamar(f, new List<object?>(args));

    /// <summary>Número de parámetros declarados (para decidir cómo llamar a callbacks).</summary>
    public static int Aridad(object? f) => f switch
    {
        NxFuncion fn => fn.Decl.Params.Count - (fn.Decl.EsMetodo && !fn.Decl.EsEstatico ? 1 : 0),
        NxLigado b => Aridad(b.Fn) is var n && b.Fn is NxFuncion ? n : -1,
        _ => -1,
    };

    public object? LlamarNativa(NxNativa n, object? receptor, List<object?> pos, Dictionary<string, object?>? kw)
    {
        try
        {
            return n.Fn(this, receptor, new Args(this, n.Nombre, pos, kw));
        }
        catch (NexoError) { throw; }
        catch (NexoAbortar) { throw; }
        catch (NexoSintaxisError) { throw; }
        catch (InsufficientExecutionStackException) { throw Error("ErrorRecursion", "Demasiada profundidad de llamadas."); }
        catch (Exception ex) when (ex.InnerException is NexoError or NexoAbortar)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException!).Throw();
            throw;
        }
        catch (Exception ex)
        {
            throw Error("Error", $"Error interno en {n.Nombre}(): {ex.Message}");
        }
    }

    public object? LlamarFuncion(NxFuncion f, object? receptor, List<object?> pos, Dictionary<string, object?>? kw)
    {
        var d = f.Decl;
        if (_prof >= Host.ProfundidadMaxima)
            throw Error("ErrorRecursion", $"Se superó la profundidad máxima de {Host.ProfundidadMaxima} llamadas anidadas (¿recursión infinita en {f.Nombre}()?).");
        try { System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack(); }
        catch (InsufficientExecutionStackException) { throw Error("ErrorRecursion", $"Demasiada profundidad de llamadas en {f.Nombre}()."); }
        var env = new Entorno(f.Cierre);
        var ps = d.Params;
        int inicio = 0;
        if (d.EsMetodo && !d.EsEstatico && receptor != null)
        {
            env.Definir("self", receptor);
            inicio = 1;
        }
        int iPos = 0;
        int kwUsados = 0;
        _prof++;
        var marco = new Marco { Nombre = f.Nombre, Archivo = d.Archivo, Linea = d.Linea, Clase = f.Duenio, Self = f.SelfCapturado ?? receptor };
        Pila.Add(marco);
        var anterior = Actual;
        try
        {
            for (int k = inicio; k < ps.Count; k++)
            {
                var p = ps[k];
                object? v;
                if (p.Variadico)
                {
                    var resto = new NxLista();
                    while (iPos < pos.Count) resto.Items.Add(pos[iPos++]);
                    env.Definir(p.Nombre, resto);
                    continue;
                }
                if (iPos < pos.Count)
                {
                    v = pos[iPos++];
                    if (kw != null && kw.ContainsKey(p.Nombre))
                        throw Error("ErrorTipo", $"{f.Nombre}() recibió dos valores para el parámetro «{p.Nombre}».");
                }
                else if (kw != null && kw.TryGetValue(p.Nombre, out v)) kwUsados++;
                else if (p.Defecto != null) { Actual = marco; v = p.Defecto.Eval(this, env); Actual = anterior; }
                else throw Error("ErrorTipo", $"Falta el argumento «{p.Nombre}» al llamar a {f.Nombre}().");
                if (p.Tipo != null) v = Coercer(v, p.Tipo, f.Cierre, $"el parámetro «{p.Nombre}» de {f.Nombre}()");
                env.Definir(p.Nombre, v, p.Tipo);
            }
            if (iPos < pos.Count)
            {
                int max = ps.Count - inicio;
                throw Error("ErrorTipo", $"{f.Nombre}() recibe {max} argumento{(max == 1 ? "" : "s")}, pero se pasaron {pos.Count}.");
            }
            if (kw != null && kwUsados < kw.Count)
            {
                foreach (var k in kw.Keys)
                    if (!ps.Any(p => p.Nombre == k && !p.Variadico))
                        throw Error("ErrorTipo", $"{f.Nombre}() no tiene ningún parámetro llamado «{k}».");
            }
            Actual = marco;
            object? res;
            if (d.CuerpoExpr != null) res = d.CuerpoExpr.Eval(this, env);
            else
            {
                Flujo fl;
                try { fl = EjecutarBloque(d.Cuerpo!, env); }
                catch (FlujoEnMatch fm) { fl = fm.Flujo; }
                res = fl == Flujo.Retornar ? ValorRetorno : null;
                ValorRetorno = null;
            }
            if (d.Retorno != null)
            {
                if (d.Retorno.Nombre == "void" && res != null)
                    throw Error("ErrorTipo", $"{f.Nombre}() está declarada «-> void» pero devolvió {TipoDe(res)}.");
                if (d.Retorno.Nombre != "void")
                    res = Coercer(res, d.Retorno, f.Cierre, $"el valor devuelto por {f.Nombre}()");
            }
            return res;
        }
        finally
        {
            Pila.RemoveAt(Pila.Count - 1);
            Actual = anterior;
            _prof--;
        }
    }

    public NxInstancia Instanciar(NxClase c, List<object?> pos, Dictionary<string, object?>? kw)
    {
        if (c.EsInterfaz) throw Error("ErrorTipo", $"No se puede crear un objeto de la interfaz «{c.Nombre}»; crea una clase que la implemente.");
        if (c.NoInstanciable != null) throw Error("ErrorTipo", c.NoInstanciable);
        var inst = new NxInstancia(c);
        InicializarCampos(c, inst);
        var init = c.BuscarMetodo("__init");
        if (init != null) Llamar(init.Fn, pos, kw, inst);
        else if (pos.Count > 0 || kw is { Count: > 0 })
            throw Error("ErrorTipo", $"La clase «{c.Nombre}» no define __init, así que no recibe argumentos.");
        return inst;
    }

    public void InicializarCampos(NxClase c, NxInstancia inst)
    {
        if (c.Padre != null) InicializarCampos(c.Padre, inst);
        foreach (var campo in c.CamposInstancia)
        {
            object? v = campo.Defecto != null ? campo.Defecto.Eval(this, c.EnvDef ?? Globales) : campo.ValorNativo;
            if (campo.Tipo != null && campo.Defecto != null)
                v = Coercer(v, campo.Tipo, c.EnvDef, $"el campo «{campo.Nombre}» de {c.Nombre}");
            inst.Campos[campo.Nombre] = v;
        }
    }

    // ───────── miembros ─────────

    private bool PuedeAcceder(NxClase duenio) => Actual.Clase != null && Actual.Clase.EsSubclaseDe(duenio);

    private void VerificarPrivado(bool privado, NxClase duenio, string nombre)
    {
        if (privado && !PuedeAcceder(duenio))
            throw Error("ErrorAcceso", $"«{nombre}» es privado (priv) de la clase {duenio.Nombre}: solo se puede usar desde sus métodos.");
    }

    public object? ObtenerMiembro(object? obj, string nombre)
    {
        switch (obj)
        {
            case null:
                throw Error("ErrorAtributo", $"Se intentó leer «{nombre}» de null (¿la variable o la consulta no tiene valor?). Usa «?.» si puede ser null.");
            case NxInstancia inst:
                {
                    if (inst.Campos.TryGetValue(nombre, out var v))
                    {
                        if (inst.Clase.TodosCampos.TryGetValue(nombre, out var info)) VerificarPrivado(info.Privado, info.Duenio, nombre);
                        return v;
                    }
                    var m = inst.Clase.BuscarMetodo(nombre);
                    if (m != null)
                    {
                        VerificarPrivado(m.Privado, m.Duenio, nombre);
                        return new NxLigado(m.Estatico ? inst.Clase : inst, m.Fn);
                    }
                    if (inst.Clase.TryEstatico(nombre, out var sv)) return sv;
                    throw Error("ErrorAtributo", $"El objeto {inst.Clase.Nombre} no tiene el atributo o método «{nombre}».");
                }
            case NxClase c:
                {
                    var d = c.DuenioEstatico(nombre);
                    if (d != null)
                    {
                        VerificarPrivado(d.InfoEstaticos[nombre].Privado, d, nombre);
                        return d.Estaticos[nombre];
                    }
                    var m = c.BuscarMetodo(nombre);
                    if (m != null)
                    {
                        VerificarPrivado(m.Privado, m.Duenio, nombre);
                        return m.Estatico ? new NxLigado(c, m.Fn) : m.Fn;
                    }
                    if (nombre == "nombre") return c.Nombre;
                    throw Error("ErrorAtributo", $"La clase {c.Nombre} no tiene el miembro estático «{nombre}».");
                }
            case NxModulo mod:
                {
                    if (mod.TryObtener(nombre, out var v)) return v is NxPerezoso p ? Resolver(p) : v;
                    throw Error("ErrorNombre", $"El módulo «{mod.Nombre}» no tiene «{nombre}».");
                }
        }
        // en las plantillas, {{ fila.nombre }} lee la clave de un diccionario (las filas de db lo son)
        if (Actual.EsPlantilla && obj is NxDict dp && dp.Items.TryGetValue(nombre, out var vp)) return vp;
        var nat = Metodos.Buscar(obj, nombre);
        if (nat != null) return new NxLigado(obj, nat);
        if (obj is NxDict)
            throw Error("ErrorAtributo", $"Los diccionarios no tienen el atributo «{nombre}»: para leer una clave usa d[\"{nombre}\"].");
        throw Error("ErrorAtributo", $"Un valor de tipo {TipoDe(obj)} no tiene el atributo o método «{nombre}».");
    }

    public object? LlamarMetodo(object? obj, string nombre, List<object?> pos, Dictionary<string, object?>? kw)
    {
        switch (obj)
        {
            case null:
                throw Error("ErrorAtributo", $"Se intentó llamar a «{nombre}()» sobre null (¿la variable o la consulta no tiene valor?). Usa «?.» si puede ser null.");
            case NxInstancia inst:
                {
                    if (inst.Campos.TryGetValue(nombre, out var campo))
                    {
                        if (inst.Clase.TodosCampos.TryGetValue(nombre, out var info)) VerificarPrivado(info.Privado, info.Duenio, nombre);
                        return Llamar(campo, pos, kw);
                    }
                    var m = inst.Clase.BuscarMetodo(nombre);
                    if (m != null)
                    {
                        VerificarPrivado(m.Privado, m.Duenio, nombre);
                        return Llamar(m.Fn, pos, kw, m.Estatico ? inst.Clase : inst);
                    }
                    throw Error("ErrorAtributo", $"El objeto {inst.Clase.Nombre} no tiene el método «{nombre}».");
                }
            case NxClase c:
                {
                    var m = c.BuscarMetodo(nombre);
                    if (m != null)
                    {
                        VerificarPrivado(m.Privado, m.Duenio, nombre);
                        return Llamar(m.Fn, pos, kw, m.Estatico ? c : null);
                    }
                    if (c.TryEstatico(nombre, out var v)) return Llamar(v, pos, kw);
                    throw Error("ErrorAtributo", $"La clase {c.Nombre} no tiene el método estático «{nombre}».");
                }
            case NxModulo mod:
                return Llamar(ObtenerMiembro(mod, nombre), pos, kw);
        }
        var nat = Metodos.Buscar(obj, nombre);
        if (nat != null) return LlamarNativa(nat, obj, pos, kw);
        if (obj is NxDict d && d.Items.TryGetValue(nombre, out var fv) && fv is NxFuncion or NxNativa)
            return Llamar(fv, pos, kw);
        throw Error("ErrorAtributo", $"Un valor de tipo {TipoDe(obj)} no tiene el método «{nombre}».");
    }

    public void AsignarMiembro(object? obj, string nombre, object? v)
    {
        switch (obj)
        {
            case NxInstancia inst:
                if (inst.Clase.TodosCampos.TryGetValue(nombre, out var info))
                {
                    VerificarPrivado(info.Privado, info.Duenio, nombre);
                    if (info.Tipo != null) v = Coercer(v, info.Tipo, info.Duenio.EnvDef, $"el campo «{nombre}» de {inst.Clase.Nombre}");
                }
                inst.Campos[nombre] = v;
                return;
            case NxClase c:
                {
                    var d = c.DuenioEstatico(nombre)
                        ?? throw Error("ErrorAtributo", $"La clase {c.Nombre} no tiene el campo estático «{nombre}» (decláralo con «static {nombre} = ...;»).");
                    var ci = d.InfoEstaticos[nombre];
                    if (ci.Const) throw Error("ErrorTipo", $"«{c.Nombre}.{nombre}» es una constante y no se puede modificar.");
                    VerificarPrivado(ci.Privado, d, nombre);
                    if (ci.Tipo != null) v = Coercer(v, ci.Tipo, d.EnvDef, $"el campo estático «{nombre}»");
                    d.Estaticos[nombre] = v;
                    return;
                }
            case null:
                throw Error("ErrorAtributo", $"Se intentó asignar «{nombre}» en null.");
            case NxDict:
                throw Error("ErrorAtributo", $"Para guardar una clave en un diccionario usa d[\"{nombre}\"] = valor;");
            case NxModulo m:
                throw Error("ErrorTipo", $"No se pueden modificar los miembros del módulo «{m.Nombre}».");
        }
        throw Error("ErrorTipo", $"No se pueden asignar atributos a un valor de tipo {TipoDe(obj)}.");
    }

    // ───────── índices ─────────

    private long IndiceEntero(object? idx, string que)
    {
        return idx switch
        {
            long l => l,
            double d when Math.Floor(d) == d => (long)d,
            _ => throw Error("ErrorTipo", $"El índice de {que} debe ser int, no {TipoDe(idx)}."),
        };
    }

    public object? ObtenerIndice(object? obj, object? idx)
    {
        switch (obj)
        {
            case NxLista l:
                {
                    long i = IndiceEntero(idx, "una lista");
                    long n = l.Items.Count;
                    if (i < 0) i += n;
                    if (i < 0 || i >= n) throw Error("ErrorIndice", $"Índice {IndiceEntero(idx, "")} fuera de rango (la lista tiene {n} elemento{(n == 1 ? "" : "s")}).");
                    return l.Items[(int)i];
                }
            case string s:
                {
                    long i = IndiceEntero(idx, "un texto");
                    if (i < 0) i += s.Length;
                    if (i < 0 || i >= s.Length) throw Error("ErrorIndice", $"Índice {IndiceEntero(idx, "")} fuera de rango (el texto tiene {s.Length} caracteres).");
                    return s[(int)i].ToString();
                }
            case NxDict d:
                if (idx != null && d.Items.TryGetValue(idx, out var v)) return v;
                throw Error("ErrorClave", $"La clave {Repr(idx, 1)} no existe en el diccionario. Usa d.obtener(clave, defecto) si puede faltar.");
            case NxRango r:
                {
                    long i = IndiceEntero(idx, "un rango");
                    if (i < 0) i += r.Longitud;
                    if (i < 0 || i >= r.Longitud) throw Error("ErrorIndice", "Índice fuera de rango.");
                    return r.Inicio + i * r.Paso;
                }
            case null:
                throw Error("ErrorTipo", "No se puede indexar null (¿la variable no tiene valor?).");
        }
        throw Error("ErrorTipo", $"Un valor de tipo {TipoDe(obj)} no se puede indexar con [ ].");
    }

    public void AsignarIndice(object? obj, object? idx, object? v)
    {
        switch (obj)
        {
            case NxLista l:
                {
                    long i = IndiceEntero(idx, "una lista");
                    long n = l.Items.Count;
                    if (i < 0) i += n;
                    if (i < 0 || i >= n) throw Error("ErrorIndice", $"Índice {IndiceEntero(idx, "")} fuera de rango (la lista tiene {n} elementos). Usa agregar() para añadir.");
                    l.Items[(int)i] = v;
                    return;
                }
            case NxDict d:
                d.Items[ClaveValida(idx)] = v;
                return;
            case string:
                throw Error("ErrorTipo", "Los textos son inmutables: no se puede cambiar un carácter con s[i] = ...");
        }
        throw Error("ErrorTipo", $"Un valor de tipo {TipoDe(obj)} no admite asignación por índice.");
    }

    public object ClaveValida(object? k)
    {
        if (k is null) throw Error("ErrorTipo", "null no puede ser clave de un diccionario.");
        if (k is NxLista or NxDict) throw Error("ErrorTipo", $"Un valor de tipo {TipoDe(k)} no puede ser clave de un diccionario.");
        return k;
    }

    public object? Rebanar(object? obj, object? desde, object? hasta)
    {
        int n = obj switch { NxLista l => l.Items.Count, string s => s.Length, _ => throw Error("ErrorTipo", $"No se puede rebanar un valor de tipo {TipoDe(obj)}.") };
        long a = desde == null ? 0 : IndiceEntero(desde, "la rebanada");
        long b = hasta == null ? n : IndiceEntero(hasta, "la rebanada");
        if (a < 0) a = Math.Max(0, a + n);
        if (b < 0) b = Math.Max(0, b + n);
        a = Math.Min(a, n); b = Math.Min(b, n);
        if (b < a) b = a;
        return obj is NxLista lista ? new NxLista(lista.Items.GetRange((int)a, (int)(b - a))) : ((string)obj!).Substring((int)a, (int)(b - a));
    }

    // ───────── iteración ─────────

    /// <summary>
    /// Igual que <see cref="Iterar"/> pero para las funciones nativas (suma, min, lista…): cuenta pasos y respeta
    /// «Detener», y corta al llegar a <see cref="Ops.MaxElementos"/>. Sin esto, suma(0..10**18) no se podía parar.
    /// </summary>
    public IEnumerable<object?> IterarNativo(object? v, bool materializa = true)
    {
        long n = 0;
        foreach (var x in Iterar(v))
        {
            if ((++n & 63) == 0) Paso();
            if (materializa && n > Ops.MaxElementos)
                throw Error("ErrorValor", $"Demasiados elementos (más de {Ops.MaxElementos:N0}): usa un rango más pequeño.");
            yield return x;
        }
    }

    public IEnumerable<object?> Iterar(object? v)
    {
        switch (v)
        {
            case NxLista l:
                for (int i = 0; i < l.Items.Count; i++) yield return l.Items[i];
                break;
            case NxRango r:
                foreach (var x in r.Valores()) yield return x;
                break;
            case string s:
                foreach (var c in s) yield return c.ToString();
                break;
            case NxDict d:
                foreach (var k in d.Items.Keys.ToList()) yield return k;
                break;
            default:
                throw Error("ErrorTipo", $"No se puede recorrer un valor de tipo {TipoDe(v)} con for.");
        }
    }

    // ───────── ejecución ─────────

    public Flujo EjecutarBloque(List<Stmt> stmts, Entorno env)
    {
        var marco = Actual;
        for (int i = 0; i < stmts.Count; i++)
        {
            var s = stmts[i];
            Paso();
            marco.Linea = s.Linea;
            var f = s.Exec(this, env);
            if (f != Flujo.Normal) return f;
        }
        return Flujo.Normal;
    }

    /// <summary>Ejecuta un programa como módulo (nivel superior de un archivo).</summary>
    public void EjecutarModulo(Programa prog, NxModulo mod)
    {
        var env = mod.Env ??= new Entorno(Globales);
        foreach (var kv in Inyectados)
            if (env.BuscarLocal(kv.Key) == null) env.Definir(kv.Key, kv.Value);
        // elevación de funciones: se pueden llamar antes de su definición
        foreach (var s in prog.Stmts)
            if (s is FnStmt fs) env.Definir(fs.Decl.Nombre, new NxFuncion(fs.Decl, env));
        var marco = new Marco { Nombre = "<" + prog.Archivo + ">", Archivo = prog.Archivo };
        var anterior = Actual;
        Pila.Add(marco);
        Actual = marco;
        try
        {
            EjecutarBloque(prog.Stmts, env);
        }
        finally
        {
            Pila.RemoveAt(Pila.Count - 1);
            Actual = anterior;
        }
    }

    // ───────── módulos ─────────

    public NxModulo ModuloStd(string nombre)
    {
        if (_std.TryGetValue(nombre, out var m)) return m;
        m = nombre switch
        {
            "fs" => Stdlib.Fs(this),
            "json" => Stdlib.Json(this),
            "csv" => Stdlib.Csv(this),
            "tiempo" => Stdlib.Tiempo(this),
            "mates" => Stdlib.Mates(this),
            "log" => Stdlib.Log(this),
            "entorno" => Stdlib.Entorno(this),
            "seguridad" => Stdlib.Seguridad(this),
            "db" => ModuloDb.Crear(this),
            "redis" => ModuloRedis.Crear(this),
            "orm" => Orm.Crear(this),
            "http" => ModuloHttp.Crear(this),
            "forja" => Forja.CrearModulo(this),
            _ => throw Error("ErrorNombre", $"No existe el módulo estándar «{nombre}»."),
        };
        _std[nombre] = m;
        return m;
    }

    internal void EjecutarUse(UseStmt u, Entorno env)
    {
        var r = u.Ruta;
        if (Parser.ModulosEstandar.Contains(r[0]))
        {
            object? v = ModuloStd(r[0]);
            for (int i = 1; i < r.Count; i++) v = ObtenerMiembro(v, r[i]);
            if (u.Nombres != null)
                foreach (var n in u.Nombres) env.Definir(n, ObtenerMiembro(v, n));
            else env.Definir(u.Alias ?? r[^1], v);
            return;
        }
        if (u.Nombres != null)
        {
            foreach (var n in u.Nombres)
                env.Definir(n, ImportarArchivo(new List<string>(r) { n }, true));
        }
        else env.Definir(u.Alias ?? r[^1], ImportarArchivo(r, false));
    }

    private object? ImportarArchivo(List<string> segs, bool desdeLista)
    {
        var rel1 = string.Join('/', segs) + ".nx";
        if (ExisteArchivoProyecto(rel1))
        {
            var mod = CargarArchivo(rel1);
            return SimboloDe(mod, segs[^1], true);
        }
        if (segs.Count > 1)
        {
            var rel2 = string.Join('/', segs.Take(segs.Count - 1)) + ".nx";
            if (ExisteArchivoProyecto(rel2))
            {
                var mod = CargarArchivo(rel2);
                return SimboloDe(mod, segs[^1], false);
            }
        }
        throw Error("ErrorNombre", $"No se encontró el módulo «{string.Join('.', segs)}» (se buscó el archivo {rel1}).");
    }

    private object? SimboloDe(NxModulo mod, string nombre, bool moduloSiFalta)
    {
        if (mod.TryObtener(nombre, out var v)) return v;
        if (mod.Cargando) return new NxPerezoso(mod, nombre);
        if (moduloSiFalta) return mod;
        throw Error("ErrorNombre", $"El módulo «{mod.Nombre}» no define «{nombre}».");
    }

    public object? Resolver(NxPerezoso p)
    {
        if (p.Modulo.TryObtener(p.Nombre, out var v) && v is not NxPerezoso) return v;
        if (!p.Modulo.Cargando && p.Modulo.Nombre.EndsWith("." + p.Nombre)) return p.Modulo;
        if (!p.Modulo.Cargando && p.Modulo.Nombre == p.Nombre) return p.Modulo;
        throw Error("ErrorNombre", $"«{p.Nombre}» todavía no está definido en el módulo «{p.Modulo.Nombre}» (¿importación circular?).");
    }

    public string RutaProyecto(string rel)
    {
        var raiz = Path.GetFullPath(RaizProyecto);
        var full = Path.GetFullPath(Path.Combine(raiz, rel));
        if (!full.StartsWith(raiz.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw Error("ErrorSeguridad", $"Ruta fuera del proyecto: {rel}");
        return full;
    }

    private bool ExisteArchivoProyecto(string rel) =>
        !string.IsNullOrEmpty(RaizProyecto) && File.Exists(RutaProyecto(rel));

    /// <summary>Carga (una sola vez) un archivo .nx del proyecto como módulo.</summary>
    public NxModulo CargarArchivo(string rel)
    {
        rel = rel.Replace('\\', '/');
        if (_archivos.TryGetValue(rel, out var mod)) return mod;
        var codigo = File.ReadAllText(RutaProyecto(rel));
        var prog = Parser.Analizar(codigo, rel);
        Nexo.VerificarPermisos(prog, Host.Permitidos);
        var nombre = rel.EndsWith(".nx") ? rel[..^3].Replace('/', '.') : rel.Replace('/', '.');
        mod = new NxModulo(nombre) { Cargando = true };
        _archivos[rel] = mod;
        try
        {
            EjecutarModulo(prog, mod);
        }
        finally
        {
            mod.Cargando = false;
        }
        return mod;
    }

    /// <summary>Archivos del proyecto ya cargados (ruta relativa → módulo).</summary>
    public IReadOnlyDictionary<string, NxModulo> ModulosArchivo => _archivos;

    /// <summary>Registra un módulo ya ejecutado (lo usa Forja para el archivo de entrada).</summary>
    public void RegistrarModuloArchivo(string rel, NxModulo m) => _archivos[rel] = m;

    // ───────── clases ─────────

    internal NxClase CrearClase(ClaseDecl d, Entorno env)
    {
        if (d.EsInterfaz)
        {
            var itf = new NxClase(d.Nombre) { EsInterfaz = true, EnvDef = env };
            foreach (var pe in d.PadresInterfaz)
            {
                if (pe.Eval(this, env) is not NxClase { EsInterfaz: true } pi)
                    throw Error("ErrorTipo", $"La interfaz «{d.Nombre}» solo puede extender otras interfaces.");
                itf.Interfaces.Add(pi);
            }
            foreach (var m in d.Metodos)
                itf.Metodos[m.Nombre] = new MetodoInfo { Fn = new NxFuncion(m, env, itf), Estatico = m.EsEstatico, Duenio = itf, Decl = m };
            env.Definir(d.Nombre, itf);
            return itf;
        }
        NxClase? padre = null;
        if (d.Padre != null)
        {
            var pv = d.Padre.Eval(this, env);
            if (pv is not NxClase pc) throw Error("ErrorTipo", $"«{d.Nombre}» solo puede extender una clase, no {TipoDe(pv)}.");
            if (pc.EsInterfaz) throw Error("ErrorTipo", $"«{pc.Nombre}» es una interfaz: usa «implements {pc.Nombre}» en lugar de «extends».");
            padre = pc;
        }
        var c = new NxClase(d.Nombre, padre) { EnvDef = env };
        if (padre?.NoInstanciable != null && padre.Metodos.Count > 0 && padre.Nombre is "Conexion" or "Consulta")
            throw Error("ErrorTipo", $"No se puede extender la clase interna «{padre.Nombre}».");
        env.Definir(d.Nombre, c);
        foreach (var m in d.Metodos)
            c.Metodos[m.Nombre] = new MetodoInfo { Fn = new NxFuncion(m, env, c), Estatico = m.EsEstatico, Privado = m.Privado, Duenio = c, Decl = m };
        foreach (var f in d.Campos)
        {
            var info = new CampoInfo { Nombre = f.Nombre, Tipo = f.Tipo, Defecto = f.Defecto, Privado = f.Privado, Estatico = f.Estatico, Const = f.Const, Duenio = c };
            if (f.Estatico)
            {
                Actual.Linea = f.Linea;
                object? v = f.Defecto?.Eval(this, env);
                if (f.Tipo != null) v = Coercer(v, f.Tipo, env, $"el campo estático «{f.Nombre}»");
                c.Estaticos[f.Nombre] = v;
                c.InfoEstaticos[f.Nombre] = info;
            }
            else
            {
                c.CamposInstancia.Add(info);
                c.TodosCampos[f.Nombre] = info;
            }
        }
        foreach (var ie in d.Interfaces)
        {
            if (ie.Eval(this, env) is not NxClase { EsInterfaz: true } itf)
                throw Error("ErrorTipo", $"«{d.Nombre}» solo puede implementar interfaces.");
            VerificarInterfaz(c, itf);
            c.Interfaces.Add(itf);
        }
        return c;
    }

    private void VerificarInterfaz(NxClase c, NxClase itf)
    {
        foreach (var pi in itf.Interfaces) VerificarInterfaz(c, pi);
        foreach (var (nombre, sig) in itf.Metodos)
        {
            var m = c.BuscarMetodo(nombre);
            if (m == null)
                throw Error("ErrorTipo", $"La clase «{c.Nombre}» implementa «{itf.Nombre}» pero no define el método «{nombre}».");
            if (m.Decl != null && sig.Decl != null && m.Decl.Params.Count != sig.Decl.Params.Count)
                throw Error("ErrorTipo", $"El método «{c.Nombre}.{nombre}» debe recibir {sig.Decl.Params.Count} parámetros, como indica la interfaz «{itf.Nombre}».");
        }
    }

    /// <summary>Crea una clase nativa (implementada en C#).</summary>
    public NxClase ClaseNativa(string nombre, NxClase? padre = null, string? noInstanciable = null)
    {
        var c = new NxClase(nombre, padre) { NoInstanciable = noInstanciable, EnvDef = Globales };
        return c;
    }

    /// <summary>Crea un objeto de una clase nativa sin llamar a __init.</summary>
    public NxInstancia Nuevo(NxClase c, object? nativo = null)
    {
        var i = new NxInstancia(c) { Nativo = nativo };
        InicializarCampos(c, i);
        return i;
    }

    public bool EsCallable(object? v) => v is NxFuncion or NxNativa or NxLigado or NxClase;
}
