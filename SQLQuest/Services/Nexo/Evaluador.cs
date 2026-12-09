// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Text;

namespace SQLQuest.Services.Nexo;

// Implementación de la evaluación de cada nodo del árbol.

public sealed partial class Literal { public override object? Eval(Interprete it, Entorno env) => Valor; }

public sealed partial class FTexto
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var sb = new StringBuilder();
        foreach (var p in Partes)
        {
            if (p.Texto != null) { sb.Append(p.Texto); continue; }
            var v = p.Ex!.Eval(it, env);
            sb.Append(p.Formato != null ? Ops.AplicarFormato(it, v, p.Formato) : it.ATexto(v));
        }
        return sb.ToString();
    }
}

public sealed partial class Var
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var r = env.Buscar(Nombre);
        if (r == null)
        {
            if (Nombre == "self") throw it.Error("ErrorNombre", "«self» solo existe dentro de los métodos de instancia.");
            throw it.Error("ErrorNombre", $"La variable «{Nombre}» no está definida.");
        }
        if (r.Valor is NxPerezoso p) r.Valor = it.Resolver(p);
        return r.Valor;
    }
}

public sealed partial class ListaLit
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var l = new List<object?>(Items.Count);
        foreach (var e in Items) l.Add(e.Eval(it, env));
        return new NxLista(l);
    }
}

public sealed partial class DictLit
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var d = new NxDict();
        for (int i = 0; i < Claves.Count; i++)
        {
            var k = it.ClaveValida(Claves[i].Eval(it, env));
            d.Items[k] = Valores[i].Eval(it, env);
        }
        return d;
    }
}

public sealed partial class Unario
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var v = E.Eval(it, env);
        switch (Op)
        {
            case TT.KwNot: return !Ops.Verdad(v);
            case TT.Menos:
                if (v is long l) return l == long.MinValue ? throw it.Error("ErrorValor", "Desbordamiento de entero.") : -l;
                if (v is double d) return -d;
                break;
            case TT.Mas:
                if (v is long or double) return v;
                break;
        }
        throw it.Error("ErrorTipo", $"No se puede aplicar «{(Op == TT.Menos ? "-" : "+")}» a un valor de tipo {Interprete.TipoDe(v)}.");
    }
}

public sealed partial class Binario
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var a = A.Eval(it, env);
        var b = B.Eval(it, env);
        if (Op == TT.Mas && a is long x && b is long y)
        {
            long r = x + y;
            if (((x ^ r) & (y ^ r)) >= 0) return r;
        }
        return Ops.Binaria(it, Op, a, b);
    }
}

public sealed partial class Logico
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var a = A.Eval(it, env);
        switch (Op)
        {
            case TT.KwAnd: return Ops.Verdad(a) ? B.Eval(it, env) : a;
            case TT.KwOr: return Ops.Verdad(a) ? a : B.Eval(it, env);
            default: return a ?? B.Eval(it, env);
        }
    }
}

public sealed partial class Comprension
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var col = Iter.Eval(it, env);
        var lista = Valor is null ? new NxLista() : null;
        var dict = Valor is not null ? new NxDict() : null;
        void Uno(object? a, object? b)
        {
            it.Paso();
            var e = new Entorno(env);
            e.Definir(V1, a);
            if (V2 != null) e.Definir(V2, b);
            if (Filtro is not null && !Ops.Verdad(Filtro.Eval(it, e))) return;
            if (lista is not null) lista.Items.Add(Elem.Eval(it, e));
            else dict!.Items[it.ClaveValida(Elem.Eval(it, e))] = Valor!.Eval(it, e);
        }
        if (V2 != null && col is NxDict d)
            foreach (var k in d.Items.Keys.ToList()) Uno(k, d.Items[k]);
        else if (V2 != null)
        {
            long i = 0;
            foreach (var x in it.Iterar(col)) Uno(i++, x);
        }
        else if (col is NxRango r) foreach (var x in r.Valores()) Uno(x, null);
        else foreach (var x in it.Iterar(col)) Uno(x, null);
        return (object?)lista ?? dict;
    }
}

public sealed partial class Ternario
{
    public override object? Eval(Interprete it, Entorno env) =>
        Ops.Verdad(Cond.Eval(it, env)) ? Si.Eval(it, env) : No.Eval(it, env);
}

public sealed partial class RangoExpr
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var a = A.Eval(it, env);
        var b = B.Eval(it, env);
        if (a is not long ia || b is not long ib)
            throw it.Error("ErrorTipo", $"Los extremos de un rango deben ser int, no {Interprete.TipoDe(a)} y {Interprete.TipoDe(b)}.");
        return new NxRango { Inicio = ia, Fin = Inclusivo ? ib + 1 : ib };
    }
}

public sealed partial class Llamada
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var marco = it.Actual;
        int linea = marco.Linea;
        if (Linea > linea) marco.Linea = Linea;
        if (Callee is Miembro m && !EsNew)
        {
            var obj = m.Obj.Eval(it, env);
            if (m.Seguro && obj == null) return null;
            var (pos, kw) = Argumentos(it, env);
            if (obj is NxModulo or NxInstancia or NxClase || obj is null) { }
            return it.LlamarMetodo(obj, m.Nombre, pos, kw);
        }
        if (Callee is SuperMiembro sm)
        {
            var (pos, kw) = Argumentos(it, env);
            return it.LlamarSuper(sm.Nombre, pos, kw);
        }
        var f = Callee.Eval(it, env);
        var (p, k) = Argumentos(it, env);
        if (EsNew && f is not NxClase)
            throw it.Error("ErrorTipo", $"«new» solo se puede usar con clases, no con {Interprete.TipoDe(f)}.");
        if (f is NxClase c && c.NoInstanciable == null && !c.EsInterfaz) return it.Instanciar(c, p, k);
        return it.Llamar(f, p, k);
    }

    private (List<object?>, Dictionary<string, object?>?) Argumentos(Interprete it, Entorno env)
    {
        var pos = new List<object?>(Args.Count);
        foreach (var a in Args) pos.Add(a.Eval(it, env));
        Dictionary<string, object?>? kw = null;
        if (KwNombres != null)
        {
            kw = new Dictionary<string, object?>(KwNombres.Count);
            for (int i = 0; i < KwNombres.Count; i++) kw[KwNombres[i]] = KwValores![i].Eval(it, env);
        }
        return (pos, kw);
    }
}

public sealed partial class Miembro
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var obj = Obj.Eval(it, env);
        if (Seguro && obj == null) return null;
        return it.ObtenerMiembro(obj, Nombre);
    }
}

public sealed partial class SuperMiembro
{
    public override object? Eval(Interprete it, Entorno env) => it.ObtenerSuper(Nombre);
}

public sealed partial class Indice
{
    public override object? Eval(Interprete it, Entorno env) => it.ObtenerIndice(Obj.Eval(it, env), Idx.Eval(it, env));
}

public sealed partial class Rebanada
{
    public override object? Eval(Interprete it, Entorno env) =>
        it.Rebanar(Obj.Eval(it, env), Desde?.Eval(it, env), Hasta?.Eval(it, env));
}

public sealed partial class LambdaExpr
{
    public override object? Eval(Interprete it, Entorno env) =>
        new NxFuncion(Decl, env, it.Actual.Clase) { SelfCapturado = it.Actual.Self };
}

public sealed partial class MatchExpr
{
    public override object? Eval(Interprete it, Entorno env)
    {
        var v = Sujeto.Eval(it, env);
        foreach (var b in Brazos)
        {
            bool coincide = false;
            foreach (var p in b.Patrones)
            {
                if (p == null) { coincide = true; break; }
                var pv = p.Eval(it, env);
                if (pv is NxRango r && v is long or double)
                {
                    if (Ops.Contiene(it, r, v)) { coincide = true; break; }
                }
                else if (pv is NxClase c && v is not NxClase)
                {
                    if (v is NxInstancia inst && inst.Clase.EsSubclaseDe(c)) { coincide = true; break; }
                }
                else if (Ops.Iguales(v, pv)) { coincide = true; break; }
            }
            if (!coincide) continue;
            if (b.Valor != null) return b.Valor.Eval(it, env);
            var fl = it.EjecutarBloque(b.Bloque!, new Entorno(env));
            if (fl != Flujo.Normal) throw new FlujoEnMatch(fl);
            return null;
        }
        return null;
    }
}

/// <summary>Propaga return/break/continue desde un bloque dentro de un match.</summary>
internal sealed class FlujoEnMatch : Exception
{
    public Flujo Flujo { get; }
    public FlujoEnMatch(Flujo f) { Flujo = f; }
}

// ───────────────────────── Sentencias ─────────────────────────

public sealed partial class ExprStmt
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        if (E is MatchExpr)
        {
            try { E.Eval(it, env); }
            catch (FlujoEnMatch fm) { return fm.Flujo; }
            return Flujo.Normal;
        }
        E.Eval(it, env);
        return Flujo.Normal;
    }
}

public sealed partial class Asignacion
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        switch (Destino)
        {
            case Var v:
                {
                    var r = env.Buscar(v.Nombre)
                        ?? throw it.Error("ErrorNombre", $"La variable «{v.Nombre}» no está declarada: usa «let {v.Nombre} = ...;» la primera vez.");
                    if (r.Const) throw it.Error("ErrorTipo", $"«{v.Nombre}» es una constante y no se puede modificar.");
                    var nuevo = Calcular(it, env, () => r.Valor is NxPerezoso p ? it.Resolver(p) : r.Valor);
                    if (r.Tipo != null) nuevo = it.Coercer(nuevo, r.Tipo, env, $"la variable «{v.Nombre}»");
                    r.Valor = nuevo;
                    break;
                }
            case Miembro m:
                {
                    var obj = m.Obj.Eval(it, env);
                    var nuevo = Calcular(it, env, () => it.ObtenerMiembro(obj, m.Nombre));
                    it.AsignarMiembro(obj, m.Nombre, nuevo);
                    break;
                }
            case Indice ix:
                {
                    var obj = ix.Obj.Eval(it, env);
                    var idx = ix.Idx.Eval(it, env);
                    var nuevo = Calcular(it, env, () => it.ObtenerIndice(obj, idx));
                    it.AsignarIndice(obj, idx, nuevo);
                    break;
                }
        }
        return Flujo.Normal;
    }

    private object? Calcular(Interprete it, Entorno env, Func<object?> actual)
    {
        if (Op == TT.Asig) return Valor.Eval(it, env);
        if (Op == TT.CoalAsig) return actual() ?? Valor.Eval(it, env);
        var a = actual();
        var b = Valor.Eval(it, env);
        var op = Op switch
        {
            TT.MasAsig => TT.Mas, TT.MenosAsig => TT.Menos, TT.PorAsig => TT.Por, TT.EntreAsig => TT.Entre, _ => TT.Porciento,
        };
        if (op == TT.Mas && a is NxLista la && b is NxLista lb) { la.Items.AddRange(lb.Items); return la; }
        return Ops.Binaria(it, op, a, b);
    }
}

public sealed partial class LetStmt
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        var v = Valor?.Eval(it, env);
        if (Tipo != null && (Valor != null || !Tipo.Nulable && Tipo.Nombre != "any"))
        {
            if (Valor == null)
                throw it.Error("ErrorTipo", $"La variable «{Nombre}: {Tipo}» necesita un valor inicial (o declara el tipo como «{Tipo}?»).");
            v = it.Coercer(v, Tipo, env, $"la variable «{Nombre}»");
        }
        env.Definir(Nombre, v, Tipo, Const);
        return Flujo.Normal;
    }
}

public sealed partial class FnStmt
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        var r = env.BuscarLocal(Decl.Nombre);
        if (r?.Valor is NxFuncion f && f.Decl == Decl) return Flujo.Normal; // ya elevada
        env.Definir(Decl.Nombre, new NxFuncion(Decl, env, it.Actual.Clase) { SelfCapturado = it.Actual.Self });
        return Flujo.Normal;
    }
}

public sealed partial class ClaseStmt
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        it.CrearClase(Decl, env);
        return Flujo.Normal;
    }
}

public sealed partial class IfStmt
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        for (int i = 0; i < Conds.Count; i++)
        {
            if (Ops.Verdad(Conds[i].Eval(it, env)))
                return it.EjecutarBloque(Bloques[i], new Entorno(env));
        }
        return Sino != null ? it.EjecutarBloque(Sino, new Entorno(env)) : Flujo.Normal;
    }
}

public sealed partial class WhileStmt
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        while (true)
        {
            it.Paso();
            if (!Ops.Verdad(Cond.Eval(it, env))) break;
            var f = it.EjecutarBloque(Cuerpo, new Entorno(env));
            if (f == Flujo.Romper) break;
            if (f == Flujo.Retornar) return f;
        }
        return Flujo.Normal;
    }
}

public sealed partial class ForStmt
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        var col = Iter.Eval(it, env);
        if (V2 != null)
        {
            switch (col)
            {
                case NxDict d:
                    foreach (var k in d.Items.Keys.ToList())
                    {
                        if (!d.Items.TryGetValue(k, out var val)) continue;
                        var f = Iteracion(it, env, k, val);
                        if (f == Flujo.Romper) break;
                        if (f == Flujo.Retornar) return f;
                    }
                    return Flujo.Normal;
                case NxLista or NxRango or string:
                    {
                        long i = 0;
                        foreach (var x in it.Iterar(col))
                        {
                            var f = Iteracion(it, env, i++, x);
                            if (f == Flujo.Romper) break;
                            if (f == Flujo.Retornar) return f;
                        }
                        return Flujo.Normal;
                    }
                default:
                    throw it.Error("ErrorTipo", $"No se puede recorrer un valor de tipo {Interprete.TipoDe(col)} con for.");
            }
        }
        if (col is NxRango r)
        {
            foreach (var x in r.Valores())
            {
                var f = Iteracion(it, env, x, null);
                if (f == Flujo.Romper) break;
                if (f == Flujo.Retornar) return f;
            }
            return Flujo.Normal;
        }
        foreach (var x in it.Iterar(col))
        {
            var f = Iteracion(it, env, x, null);
            if (f == Flujo.Romper) break;
            if (f == Flujo.Retornar) return f;
        }
        return Flujo.Normal;
    }

    private Flujo Iteracion(Interprete it, Entorno env, object? a, object? b)
    {
        it.Paso();
        var e = new Entorno(env);
        e.Definir(V1, a);
        if (V2 != null) e.Definir(V2, b);
        return it.EjecutarBloque(Cuerpo, e);
    }
}

public sealed partial class BreakStmt { public override Flujo Exec(Interprete it, Entorno env) => Flujo.Romper; }

public sealed partial class ContinueStmt { public override Flujo Exec(Interprete it, Entorno env) => Flujo.Continuar; }

public sealed partial class ReturnStmt
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        it.ValorRetorno = E?.Eval(it, env);
        return Flujo.Retornar;
    }
}

public sealed partial class ThrowStmt
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        var v = E.Eval(it, env);
        if (v is string s) throw it.Error("Error", s);
        if (v is NxClase c && c.EsSubclaseDe(it.ClasesError["Error"]))
            throw it.Lanzar((NxInstancia)it.Instanciar(c, new List<object?> { c.Nombre }, null));
        if (v is NxInstancia inst && inst.Clase.EsSubclaseDe(it.ClasesError["Error"]))
            throw it.Lanzar(inst);
        throw it.Error("ErrorTipo", $"Solo se pueden lanzar errores (objetos de Error o sus subclases), no {Interprete.TipoDe(v)}.");
    }
}

public sealed partial class TryStmt
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        Flujo f = Flujo.Normal;
        NexoError? pendiente = null;
        int pila = it.Pila.Count;
        var actual = it.Actual;
        try
        {
            f = it.EjecutarBloque(Cuerpo, new Entorno(env));
        }
        catch (NexoError e)
        {
            // restaurar la pila de llamadas al punto del try
            while (it.Pila.Count > pila) it.Pila.RemoveAt(it.Pila.Count - 1);
            it.Actual = actual;
            CatchClause? cl = null;
            foreach (var c in Catches)
            {
                if (c.Tipos.Count == 0) { cl = c; break; }
                foreach (var t in c.Tipos)
                {
                    var tv = env.Buscar(t)?.Valor ?? it.Globales.Buscar(t)?.Valor;
                    if (tv is NxPerezoso p) tv = it.Resolver(p);
                    if (tv is not NxClase clase)
                        throw it.Error("ErrorNombre", $"«{t}» en el catch no es una clase de error conocida.");
                    if (e.Valor.Clase.EsSubclaseDe(clase)) { cl = c; break; }
                }
                if (cl != null) break;
            }
            if (cl == null) pendiente = e;
            else
            {
                var ce = new Entorno(env);
                if (cl.Var != null) ce.Definir(cl.Var, e.Valor);
                try { f = it.EjecutarBloque(cl.Cuerpo, ce); }
                catch (NexoError e2) { pendiente = e2; }
            }
        }
        if (Finally != null)
        {
            var rv = it.ValorRetorno;
            var ff = it.EjecutarBloque(Finally, new Entorno(env));
            if (ff != Flujo.Normal) return ff;
            it.ValorRetorno = rv;
        }
        if (pendiente != null) throw pendiente;
        return f;
    }
}

public sealed partial class BloqueStmt
{
    public override Flujo Exec(Interprete it, Entorno env) => it.EjecutarBloque(Stmts, new Entorno(env));
}

public sealed partial class UseStmt
{
    public override Flujo Exec(Interprete it, Entorno env)
    {
        it.EjecutarUse(this, env);
        return Flujo.Normal;
    }
}

public sealed partial class Interprete
{
    private (NxClase padre, object? self) ContextoSuper(string nombre)
    {
        var clase = Actual.Clase ?? throw Error("ErrorNombre", "«super» solo se puede usar dentro de los métodos de una clase.");
        var padre = clase.Padre ?? throw Error("ErrorNombre", $"La clase {clase.Nombre} no tiene clase padre para usar «super.{nombre}».");
        return (padre, Actual.Self);
    }

    public object? LlamarSuper(string nombre, List<object?> pos, Dictionary<string, object?>? kw)
    {
        var (padre, self) = ContextoSuper(nombre);
        var m = padre.BuscarMetodo(nombre);
        if (m == null)
        {
            if (nombre == "__init") return null; // el padre no define __init: no hay nada que hacer
            throw Error("ErrorAtributo", $"La clase padre {padre.Nombre} no tiene el método «{nombre}».");
        }
        return Llamar(m.Fn, pos, kw, self);
    }

    public object? ObtenerSuper(string nombre)
    {
        var (padre, self) = ContextoSuper(nombre);
        var m = padre.BuscarMetodo(nombre) ?? throw Error("ErrorAtributo", $"La clase padre {padre.Nombre} no tiene el método «{nombre}».");
        return self != null ? new NxLigado(self, m.Fn) : m.Fn;
    }
}
