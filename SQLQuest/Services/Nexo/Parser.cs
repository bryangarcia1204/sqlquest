// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
namespace SQLQuest.Services.Nexo;

/// <summary>Analizador sintáctico descendente recursivo de Nexo.</summary>
public sealed class Parser
{
    /// <summary>Módulos de la biblioteca estándar (cada uno es también una característica desbloqueable).</summary>
    public static readonly HashSet<string> ModulosEstandar = new()
    {
        "db", "fs", "json", "csv", "tiempo", "mates", "redis", "orm", "forja", "http", "seguridad", "log", "entorno",
    };

    private readonly List<Token> _t;
    private int _p;
    private readonly string _archivo;
    private readonly List<(string, int, int)> _usos;
    private int _profFn, _profBucle;

    private Parser(List<Token> toks, string archivo, List<(string, int, int)> usos)
    {
        _t = toks; _archivo = archivo; _usos = usos;
    }

    /// <summary>Analiza un archivo completo.</summary>
    public static Programa Analizar(string codigo, string archivo)
    {
        var toks = new Lexer(codigo, archivo).Tokenizar();
        var prog = new Programa { Archivo = archivo };
        var p = new Parser(toks, archivo, prog.Usos);
        while (p.Act.Tipo != TT.Fin) prog.Stmts.Add(p.Sentencia(true));
        return prog;
    }

    /// <summary>
    /// Analiza una sola expresión (la usan las plantillas de Forja: {{ expr }}, {% if expr %}...).
    /// <paramref name="linea"/> y <paramref name="col"/> son su posición dentro del archivo, para que los errores la señalen.
    /// Los usos de características bloqueadas se añaden a <paramref name="usos"/>.
    /// </summary>
    public static Expr AnalizarExpresion(string fuente, string archivo, int linea, int col, List<(string, int, int)> usos)
    {
        var toks = new Lexer(fuente, archivo, linea, col).Tokenizar();
        var p = new Parser(toks, archivo, usos);
        if (p.Es(TT.Fin)) throw new NexoSintaxisError("Falta la expresión.", linea, col, archivo);
        var e = p.Expresion();
        if (!p.Es(TT.Fin)) throw p.Err($"Expresión mal formada: sobra {Lexer.Describir(p.Act)}.");
        return e;
    }

    // ───────── utilidades ─────────

    private Token Act => _t[_p];
    private Token Ver(int n) => _t[Math.Min(_p + n, _t.Count - 1)];
    private Token Previo => _t[Math.Max(_p - 1, 0)];
    private bool Es(TT t) => Act.Tipo == t;
    private Token Avanzar() { var t = _t[_p]; if (_p < _t.Count - 1) _p++; return t; }
    private bool Acepta(TT t) { if (Act.Tipo == t) { Avanzar(); return true; } return false; }

    private NexoSintaxisError Err(string msg, Token? t = null)
    {
        t ??= Act;
        return new NexoSintaxisError(msg, t.Linea, t.Col, _archivo);
    }

    private Token Esperar(TT t, string contexto)
    {
        if (Act.Tipo == t) return Avanzar();
        if (t == TT.PuntoComa && _p > 0 && Act.Linea > Previo.Linea)
            throw new NexoSintaxisError($"Falta «;» al final de la sentencia {contexto}.", Previo.Linea, Previo.Col + Math.Max(Previo.Texto.Length, 1), _archivo);
        throw Err($"Se esperaba {Lexer.Simbolo(t)} {contexto}, pero se encontró {Lexer.Describir(Act)}.");
    }

    private string Ident(string contexto)
    {
        if (Act.Tipo == TT.Ident) return Avanzar().Texto;
        throw Err($"Se esperaba un nombre {contexto}, pero se encontró {Lexer.Describir(Act)}.");
    }

    private void Usar(string id, Token t) => _usos.Add((id, t.Linea, t.Col));

    private static T Pos<T>(T n, Token t) where T : Nodo { n.Linea = t.Linea; n.Col = t.Col; return n; }

    // ───────── sentencias ─────────

    private List<Stmt> Bloque(string contexto)
    {
        Esperar(TT.LlaveIzq, contexto);
        var l = new List<Stmt>();
        while (!Es(TT.LlaveDer))
        {
            if (Es(TT.Fin)) throw Err("Falta «}» para cerrar el bloque " + contexto + ".");
            l.Add(Sentencia(false));
        }
        Avanzar();
        return l;
    }

    private Stmt Sentencia(bool nivelSuperior)
    {
        var t = Act;
        if (!System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw Err("Los bloques están anidados demasiado profundamente.");
        switch (t.Tipo)
        {
            case TT.KwUse:
                if (!nivelSuperior) throw Err("«use» solo puede aparecer en el nivel superior del archivo.");
                return Use();
            case TT.KwLet: return Let(false);
            case TT.KwConst: Usar("const", t); return Let(true);
            case TT.KwFn when Ver(1).Tipo == TT.Ident:
                Avanzar();
                return Pos(new FnStmt { Decl = Funcion(Ident("de la función"), false, false, t) }, t);
            case TT.KwClass: Usar("class", t); return Clase();
            case TT.KwInterface: Usar("interface", t); return Interfaz();
            case TT.KwIf: return If();
            case TT.KwWhile:
                {
                    Avanzar();
                    var c = Expresion();
                    _profBucle++;
                    var b = Bloque("del while");
                    _profBucle--;
                    return Pos(new WhileStmt { Cond = c, Cuerpo = b }, t);
                }
            case TT.KwFor: return For();
            case TT.KwBreak:
                Avanzar();
                if (_profBucle == 0) throw Err("«break» solo puede usarse dentro de un bucle.", t);
                Esperar(TT.PuntoComa, "después de «break»");
                return Pos(new BreakStmt(), t);
            case TT.KwContinue:
                Avanzar();
                if (_profBucle == 0) throw Err("«continue» solo puede usarse dentro de un bucle.", t);
                Esperar(TT.PuntoComa, "después de «continue»");
                return Pos(new ContinueStmt(), t);
            case TT.KwReturn:
                {
                    Avanzar();
                    if (_profFn == 0) throw Err("«return» solo puede usarse dentro de una función.", t);
                    Expr? e = null;
                    if (!Es(TT.PuntoComa)) e = Expresion();
                    Esperar(TT.PuntoComa, "después de «return»");
                    return Pos(new ReturnStmt { E = e }, t);
                }
            case TT.KwThrow:
                {
                    Usar("try", t);
                    Avanzar();
                    var e = Expresion();
                    Esperar(TT.PuntoComa, "después de «throw»");
                    return Pos(new ThrowStmt { E = e }, t);
                }
            case TT.KwTry: Usar("try", t); return Try();
            case TT.KwMatch:
                {
                    var m = Match();
                    Acepta(TT.PuntoComa);
                    return Pos(new ExprStmt { E = m }, t);
                }
            case TT.LlaveIzq:
                return Pos(new BloqueStmt { Stmts = Bloque("") }, t);
            case TT.KwElse or TT.KwElif:
                throw Err($"«{t.Texto}» sin un «if» previo.");
            case TT.KwCatch or TT.KwFinally:
                throw Err($"«{t.Texto}» sin un «try» previo.");
            case TT.KwPub or TT.KwPriv or TT.KwStatic:
                throw Err($"«{t.Texto}» solo puede usarse dentro de una clase.");
        }
        var ex = Expresion();
        if (Act.Tipo is TT.Asig or TT.MasAsig or TT.MenosAsig or TT.PorAsig or TT.EntreAsig or TT.PorcientoAsig or TT.CoalAsig)
        {
            var op = Avanzar();
            if (ex is not (Var or Miembro or Indice))
                throw Err("No se puede asignar a esta expresión (solo a variables, atributos o elementos).", op);
            if (ex is Miembro { Seguro: true }) throw Err("No se puede asignar a través de «?.».", op);
            var v = Expresion();
            Esperar(TT.PuntoComa, "después de la asignación");
            return Pos(new Asignacion { Destino = ex, Op = op.Tipo, Valor = v }, t);
        }
        if (Es(TT.Igual) && ex is Var) { }
        Esperar(TT.PuntoComa, "después de la expresión");
        return Pos(new ExprStmt { E = ex }, t);
    }

    private Stmt Use()
    {
        var t = Avanzar();
        var u = Pos(new UseStmt(), t);
        u.Ruta.Add(Ident("del módulo después de «use»"));
        while (Acepta(TT.Punto))
        {
            if (Es(TT.LlaveIzq))
            {
                Avanzar();
                u.Nombres = new List<string>();
                do
                {
                    if (Es(TT.LlaveDer)) break;
                    u.Nombres.Add(Ident("a importar"));
                } while (Acepta(TT.Coma));
                Esperar(TT.LlaveDer, "para cerrar la lista de nombres importados");
                break;
            }
            u.Ruta.Add(Ident("en la ruta del módulo"));
        }
        if (Acepta(TT.KwAs))
        {
            if (u.Nombres != null) throw Err("No se puede usar «as» con una lista de nombres { }.");
            u.Alias = Ident("después de «as»");
        }
        Esperar(TT.PuntoComa, "después de «use»");
        if (ModulosEstandar.Contains(u.Ruta[0])) Usar(u.Ruta[0], t);
        return u;
    }

    private Stmt Let(bool esConst)
    {
        var t = Avanzar();
        var nombre = Ident(esConst ? "de la constante" : "de la variable después de «let»");
        TipoAnot? tipo = null;
        if (Acepta(TT.DosPuntos)) tipo = Tipo();
        Expr? valor = null;
        if (Acepta(TT.Asig)) valor = Expresion();
        else if (esConst) throw Err($"La constante «{nombre}» necesita un valor: const {nombre} = ...;");
        Esperar(TT.PuntoComa, "después de la declaración");
        return Pos(new LetStmt { Nombre = nombre, Tipo = tipo, Valor = valor, Const = esConst }, t);
    }

    private TipoAnot Tipo()
    {
        var t = Act;
        string nombre;
        if (t.Tipo == TT.Ident) nombre = Avanzar().Texto;
        else if (t.Tipo == TT.KwFn) { Avanzar(); nombre = "fn"; }
        else if (t.Tipo == TT.KwNull) { Avanzar(); nombre = "null"; }
        else throw Err($"Se esperaba un tipo (int, float, str, bool, list, dict, any o una clase), pero se encontró {Lexer.Describir(t)}.");
        var tipo = new TipoAnot { Nombre = nombre };
        if (Acepta(TT.CorIzq))
        {
            tipo.Args = new List<TipoAnot>();
            do tipo.Args.Add(Tipo()); while (Acepta(TT.Coma));
            Esperar(TT.CorDer, "para cerrar el tipo genérico");
        }
        if (Acepta(TT.Interrog)) tipo.Nulable = true;
        return tipo;
    }

    private FnDecl Funcion(string nombre, bool esMetodo, bool esEstatico, Token t)
    {
        var d = new FnDecl { Nombre = nombre, EsMetodo = esMetodo, EsEstatico = esEstatico, Linea = t.Linea, Archivo = _archivo };
        Esperar(TT.ParIzq, $"después del nombre de la función «{nombre}»");
        d.Params = Parametros();
        if (esMetodo && !esEstatico && (d.Params.Count == 0 || d.Params[0].Nombre != "self"))
            throw Err($"El método «{nombre}» debe recibir «self» como primer parámetro (o declararse «static fn»).", t);
        if (Acepta(TT.Flecha)) d.Retorno = Tipo();
        int bucles = _profBucle;
        _profFn++; _profBucle = 0;
        d.Cuerpo = Bloque($"de la función «{nombre}»");
        _profFn--; _profBucle = bucles;
        return d;
    }

    private List<Param> Parametros()
    {
        var l = new List<Param>();
        bool hayDefecto = false;
        while (!Es(TT.ParDer))
        {
            var p = new Param();
            if (Acepta(TT.TresPuntos)) p.Variadico = true;
            if (Es(TT.KwFn)) throw Err("«fn» es una palabra reservada y no puede ser nombre de parámetro.");
            p.Nombre = Ident("del parámetro");
            if (l.Any(x => x.Nombre == p.Nombre)) throw Err($"Parámetro «{p.Nombre}» repetido.", Previo);
            if (Acepta(TT.DosPuntos)) p.Tipo = Tipo();
            if (Acepta(TT.Asig)) { p.Defecto = Expresion(); hayDefecto = true; }
            else if (hayDefecto && !p.Variadico) throw Err($"El parámetro «{p.Nombre}» sin valor por defecto no puede ir después de uno con valor por defecto.", Previo);
            l.Add(p);
            if (p.Variadico && !Es(TT.ParDer)) throw Err("El parámetro variádico «...» debe ser el último.");
            if (!Acepta(TT.Coma)) break;
        }
        Esperar(TT.ParDer, "para cerrar la lista de parámetros");
        return l;
    }

    private Expr RutaNombre(string contexto)
    {
        var t = Act;
        Expr e = Pos(new Var { Nombre = Ident(contexto) }, t);
        while (Es(TT.Punto))
        {
            var tp = Avanzar();
            e = Pos(new Miembro { Obj = e, Nombre = Ident(contexto) }, tp);
        }
        return e;
    }

    private Stmt Clase()
    {
        var t = Avanzar();
        var d = new ClaseDecl { Nombre = Ident("de la clase") };
        if (Es(TT.KwExtends)) { Usar("extends", Act); Avanzar(); d.Padre = RutaNombre("de la clase padre"); }
        if (Es(TT.KwImplements))
        {
            Usar("interface", Act); Avanzar();
            do d.Interfaces.Add(RutaNombre("de la interfaz")); while (Acepta(TT.Coma));
        }
        Esperar(TT.LlaveIzq, $"para abrir el cuerpo de la clase «{d.Nombre}»");
        while (!Acepta(TT.LlaveDer))
        {
            if (Es(TT.Fin)) throw Err($"Falta «}}» para cerrar la clase «{d.Nombre}».");
            var tm = Act;
            bool priv = false, estatico = false;
            if (Acepta(TT.KwPub)) { }
            else if (Acepta(TT.KwPriv)) priv = true;
            if (Es(TT.KwStatic)) { Usar("static", Act); Avanzar(); estatico = true; }
            if (Es(TT.KwFn))
            {
                var tf = Avanzar();
                var nombre = Ident("del método");
                var f = Funcion(nombre, true, estatico, tf);
                f.Privado = priv;
                if (d.Metodos.Any(m => m.Nombre == nombre)) throw Err($"El método «{nombre}» está definido dos veces.", tf);
                d.Metodos.Add(f);
            }
            else if (Es(TT.KwConst))
            {
                Usar("const", Act); Avanzar();
                var c = new CampoDecl { Nombre = Ident("de la constante"), Estatico = true, Const = true, Privado = priv, Linea = tm.Linea };
                if (Acepta(TT.DosPuntos)) c.Tipo = Tipo();
                Esperar(TT.Asig, "en la constante de clase");
                c.Defecto = Expresion();
                Esperar(TT.PuntoComa, "después de la constante");
                d.Campos.Add(c);
            }
            else if (Es(TT.Ident))
            {
                var c = new CampoDecl { Nombre = Avanzar().Texto, Estatico = estatico, Privado = priv, Linea = tm.Linea };
                if (Acepta(TT.DosPuntos)) c.Tipo = Tipo();
                if (Acepta(TT.Asig)) c.Defecto = Expresion();
                Esperar(TT.PuntoComa, "después del campo");
                d.Campos.Add(c);
            }
            else if (Es(TT.KwLet))
                throw Err("Dentro de una clase los campos se declaran sin «let»: nombre: tipo = valor;");
            else
                throw Err($"Se esperaba un campo o un método («fn») dentro de la clase, pero se encontró {Lexer.Describir(Act)}.");
        }
        return Pos(new ClaseStmt { Decl = d }, t);
    }

    private Stmt Interfaz()
    {
        var t = Avanzar();
        var d = new ClaseDecl { Nombre = Ident("de la interfaz"), EsInterfaz = true };
        if (Acepta(TT.KwExtends))
            do d.PadresInterfaz.Add(RutaNombre("de la interfaz padre")); while (Acepta(TT.Coma));
        Esperar(TT.LlaveIzq, "para abrir la interfaz");
        while (!Acepta(TT.LlaveDer))
        {
            if (Es(TT.Fin)) throw Err("Falta «}» para cerrar la interfaz.");
            bool estatico = false;
            if (Es(TT.KwStatic)) { Usar("static", Act); Avanzar(); estatico = true; }
            var tf = Esperar(TT.KwFn, "en la interfaz (solo se declaran firmas de métodos)");
            var f = new FnDecl { Nombre = Ident("del método"), EsMetodo = true, EsEstatico = estatico, Linea = tf.Linea, Archivo = _archivo };
            Esperar(TT.ParIzq, "después del nombre del método");
            f.Params = Parametros();
            if (Acepta(TT.Flecha)) f.Retorno = Tipo();
            if (Es(TT.LlaveIzq)) throw Err("Los métodos de una interfaz no tienen cuerpo: termina la firma con «;».");
            Esperar(TT.PuntoComa, "después de la firma del método");
            d.Metodos.Add(f);
        }
        return Pos(new ClaseStmt { Decl = d }, t);
    }

    private Stmt If()
    {
        var t = Avanzar();
        var s = Pos(new IfStmt(), t);
        s.Conds.Add(Expresion());
        s.Bloques.Add(Bloque("del if"));
        while (true)
        {
            if (Es(TT.KwElif) || (Es(TT.KwElse) && Ver(1).Tipo == TT.KwIf))
            {
                if (Avanzar().Tipo == TT.KwElse) Avanzar();
                s.Conds.Add(Expresion());
                s.Bloques.Add(Bloque("del elif"));
                continue;
            }
            if (Acepta(TT.KwElse)) s.Sino = Bloque("del else");
            break;
        }
        return s;
    }

    private Stmt For()
    {
        var t = Avanzar();
        bool par = Acepta(TT.ParIzq);
        var s = Pos(new ForStmt { V1 = Ident("de la variable del for") }, t);
        if (Acepta(TT.Coma)) s.V2 = Ident("de la segunda variable del for");
        Esperar(TT.KwIn, "en el for (for x in lista { ... })");
        s.Iter = Expresion();
        if (par) Esperar(TT.ParDer, "para cerrar el for");
        _profBucle++;
        s.Cuerpo = Bloque("del for");
        _profBucle--;
        return s;
    }

    private Stmt Try()
    {
        var t = Avanzar();
        var s = Pos(new TryStmt { Cuerpo = Bloque("del try") }, t);
        while (Es(TT.KwCatch))
        {
            var tc = Avanzar();
            var c = new CatchClause { Linea = tc.Linea };
            bool par = Acepta(TT.ParIzq);
            if (Es(TT.Ident))
            {
                var primero = Avanzar().Texto;
                if (Es(TT.KwAs) || Es(TT.Barra) || char.IsUpper(primero[0]) || Es(TT.Ident))
                {
                    c.Tipos.Add(primero);
                    while (Acepta(TT.Barra)) c.Tipos.Add(Ident("del tipo de error"));
                    if (Acepta(TT.KwAs)) c.Var = Ident("después de «as»");
                    else if (Es(TT.Ident)) c.Var = Avanzar().Texto; // estilo catch (ErrorDB e)
                }
                else c.Var = primero;
            }
            if (par) Esperar(TT.ParDer, "para cerrar el catch");
            c.Cuerpo = Bloque("del catch");
            s.Catches.Add(c);
        }
        if (Acepta(TT.KwFinally)) s.Finally = Bloque("del finally");
        if (s.Catches.Count == 0 && s.Finally == null) throw Err("Un «try» necesita al menos un «catch» o un «finally».", t);
        return s;
    }

    // ───────── expresiones ─────────

    public Expr Expresion()
    {
        if (!System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw Err("La expresión está anidada demasiado profundamente.");
        return Ternario();
    }

    /// <summary>Resto de una comprensión tras el elemento: for v[, w] in iterable [if condición].</summary>
    private Expr Comprension(Expr elem, Expr? valor, Token t)
    {
        Avanzar(); // for
        var c = Pos(new Comprension { Elem = elem, Valor = valor, V1 = Ident("de la variable de la comprensión") }, t);
        if (Acepta(TT.Coma)) c.V2 = Ident("de la segunda variable de la comprensión");
        Esperar(TT.KwIn, "en la comprensión ([x for x in lista])");
        c.Iter = Coalesce();
        if (Acepta(TT.KwIf)) c.Filtro = Coalesce();
        return c;
    }

    private Expr Ternario()
    {
        var a = Coalesce();
        if (Es(TT.KwIf))
        {
            var t = Avanzar();
            var c = Coalesce();
            Esperar(TT.KwElse, "en la expresión condicional (x if cond else y)");
            var b = Ternario();
            return Pos(new Ternario { Cond = c, Si = a, No = b }, t);
        }
        return a;
    }

    private Expr Coalesce()
    {
        var a = O();
        while (Es(TT.Coalesce))
        {
            var t = Avanzar();
            a = Pos(new Logico { Op = TT.Coalesce, A = a, B = O() }, t);
        }
        return a;
    }

    private Expr O()
    {
        var a = Y();
        while (Es(TT.KwOr) || Es(TT.OO))
        {
            var t = Avanzar();
            a = Pos(new Logico { Op = TT.KwOr, A = a, B = Y() }, t);
        }
        return a;
    }

    private Expr Y()
    {
        var a = No();
        while (Es(TT.KwAnd) || Es(TT.YY))
        {
            var t = Avanzar();
            a = Pos(new Logico { Op = TT.KwAnd, A = a, B = No() }, t);
        }
        return a;
    }

    private Expr No()
    {
        if (Es(TT.KwNot))
        {
            var t = Avanzar();
            return Pos(new Unario { Op = TT.KwNot, E = No() }, t);
        }
        return Comparacion();
    }

    private Expr Comparacion()
    {
        var a = RangoE();
        while (true)
        {
            var t = Act;
            TT op;
            if (t.Tipo is TT.Igual or TT.Distinto or TT.Menor or TT.MenorIg or TT.Mayor or TT.MayorIg or TT.KwIn) { Avanzar(); op = t.Tipo; }
            else if (t.Tipo == TT.KwNot && Ver(1).Tipo == TT.KwIn) { Avanzar(); Avanzar(); op = TT.KwNot; }
            else break;
            a = Pos(new Binario { Op = op, A = a, B = RangoE() }, t);
        }
        return a;
    }

    private Expr RangoE()
    {
        var a = Suma();
        if (Es(TT.Rango) || Es(TT.RangoIncl))
        {
            var t = Avanzar();
            return Pos(new RangoExpr { A = a, B = Suma(), Inclusivo = t.Tipo == TT.RangoIncl }, t);
        }
        return a;
    }

    private Expr Suma()
    {
        var a = Producto();
        while (Es(TT.Mas) || Es(TT.Menos))
        {
            var t = Avanzar();
            a = Pos(new Binario { Op = t.Tipo, A = a, B = Producto() }, t);
        }
        return a;
    }

    private Expr Producto()
    {
        var a = Unario();
        while (Act.Tipo is TT.Por or TT.Entre or TT.Porciento or TT.KwDiv)
        {
            var t = Avanzar();
            a = Pos(new Binario { Op = t.Tipo, A = a, B = Unario() }, t);
        }
        return a;
    }

    private Expr Unario()
    {
        if (Act.Tipo is TT.Menos or TT.Mas or TT.Exclam)
        {
            var t = Avanzar();
            var e = Unario();
            if (t.Tipo == TT.Menos && e is Literal { Valor: long l }) return Pos(new Literal { Valor = -l }, t);
            if (t.Tipo == TT.Menos && e is Literal { Valor: double d }) return Pos(new Literal { Valor = -d }, t);
            return Pos(new Unario { Op = t.Tipo == TT.Exclam ? TT.KwNot : t.Tipo, E = e }, t);
        }
        return Potencia();
    }

    private Expr Potencia()
    {
        var a = Postfijo(Primario());
        if (Es(TT.Potencia))
        {
            var t = Avanzar();
            return Pos(new Binario { Op = TT.Potencia, A = a, B = Unario() }, t);
        }
        return a;
    }

    private Expr Postfijo(Expr e)
    {
        while (true)
        {
            var t = Act;
            if (t.Tipo == TT.ParIzq)
            {
                Avanzar();
                var ll = Pos(new Llamada { Callee = e }, t);
                Argumentos(ll);
                e = ll;
            }
            else if (t.Tipo is TT.Punto or TT.PuntoSeguro)
            {
                Avanzar();
                string nombre = Act.Tipo == TT.Ident || Act.Tipo.ToString().StartsWith("Kw") && Act.Texto.Length > 0 && char.IsLetter(Act.Texto[0])
                    ? Avanzar().Texto
                    : throw Err($"Se esperaba el nombre de un atributo o método después de «{t.Texto}».");
                e = Pos(new Miembro { Obj = e, Nombre = nombre, Seguro = t.Tipo == TT.PuntoSeguro }, t);
            }
            else if (t.Tipo == TT.CorIzq)
            {
                Avanzar();
                Expr? desde = null, hasta = null;
                if (!Es(TT.DosPuntos)) desde = Expresion();
                if (Acepta(TT.DosPuntos))
                {
                    if (!Es(TT.CorDer)) hasta = Expresion();
                    Esperar(TT.CorDer, "para cerrar la rebanada [a:b]");
                    e = Pos(new Rebanada { Obj = e, Desde = desde, Hasta = hasta }, t);
                }
                else
                {
                    Esperar(TT.CorDer, "para cerrar el índice");
                    e = Pos(new Indice { Obj = e, Idx = desde! }, t);
                }
            }
            else return e;
        }
    }

    private void Argumentos(Llamada ll)
    {
        while (!Es(TT.ParDer))
        {
            if (Es(TT.Ident) && Ver(1).Tipo == TT.Asig)
            {
                var n = Avanzar().Texto; Avanzar();
                ll.KwNombres ??= new(); ll.KwValores ??= new();
                if (ll.KwNombres.Contains(n)) throw Err($"El argumento con nombre «{n}» está repetido.", Previo);
                ll.KwNombres.Add(n); ll.KwValores.Add(Expresion());
            }
            else
            {
                if (ll.KwNombres != null) throw Err("Los argumentos posicionales deben ir antes de los argumentos con nombre.");
                ll.Args.Add(Expresion());
            }
            if (!Acepta(TT.Coma)) break;
        }
        Esperar(TT.ParDer, "para cerrar la llamada");
    }

    private Expr Primario()
    {
        var t = Act;
        switch (t.Tipo)
        {
            case TT.Entero: case TT.Real: Avanzar(); return Pos(new Literal { Valor = t.Valor }, t);
            case TT.Cadena: Avanzar(); return Pos(new Literal { Valor = t.Texto }, t);
            case TT.FCadena: Avanzar(); return FCadena(t);
            case TT.KwTrue: Avanzar(); return Pos(new Literal { Valor = true }, t);
            case TT.KwFalse: Avanzar(); return Pos(new Literal { Valor = false }, t);
            case TT.KwNull: Avanzar(); return Pos(new Literal { Valor = null }, t);
            case TT.Ident: Avanzar(); return Pos(new Var { Nombre = t.Texto }, t);
            case TT.KwSuper:
                Avanzar();
                Usar("extends", t);
                Esperar(TT.Punto, "después de «super» (super.metodo(...))");
                return Pos(new SuperMiembro { Nombre = Ident("del método de la clase padre") }, t);
            case TT.ParIzq:
                {
                    Avanzar();
                    var e = Expresion();
                    Esperar(TT.ParDer, "para cerrar el paréntesis");
                    return e;
                }
            case TT.CorIzq:
                {
                    Avanzar();
                    var l = Pos(new ListaLit(), t);
                    while (!Es(TT.CorDer))
                    {
                        l.Items.Add(Expresion());
                        // [x * 2 for x in lista if x > 0]
                        if (l.Items.Count == 1 && Es(TT.KwFor))
                        {
                            var c = Comprension(l.Items[0], null, t);
                            Esperar(TT.CorDer, "para cerrar la lista por comprensión");
                            return c;
                        }
                        if (!Acepta(TT.Coma)) break;
                    }
                    Esperar(TT.CorDer, "para cerrar la lista");
                    return l;
                }
            case TT.LlaveIzq:
                {
                    Avanzar();
                    var d = Pos(new DictLit(), t);
                    while (!Es(TT.LlaveDer))
                    {
                        d.Claves.Add(Expresion());
                        Esperar(TT.DosPuntos, "entre la clave y el valor del diccionario");
                        d.Valores.Add(Expresion());
                        // {k: v * 2 for k, v in precios if v > 0}
                        if (d.Claves.Count == 1 && Es(TT.KwFor))
                        {
                            var c = Comprension(d.Claves[0], d.Valores[0], t);
                            Esperar(TT.LlaveDer, "para cerrar el diccionario por comprensión");
                            return c;
                        }
                        if (!Acepta(TT.Coma)) break;
                    }
                    Esperar(TT.LlaveDer, "para cerrar el diccionario");
                    return d;
                }
            case TT.KwFn:
                {
                    Avanzar();
                    Usar("lambda", t);
                    var d = new FnDecl { Linea = t.Linea, Archivo = _archivo };
                    Esperar(TT.ParIzq, "después de «fn» en la función anónima");
                    d.Params = Parametros();
                    if (Acepta(TT.Flecha)) d.Retorno = Tipo();
                    int bucles = _profBucle;
                    _profFn++; _profBucle = 0;
                    if (Acepta(TT.FlechaGorda)) d.CuerpoExpr = Expresion();
                    else d.Cuerpo = Bloque("de la función anónima");
                    _profFn--; _profBucle = bucles;
                    return Pos(new LambdaExpr { Decl = d }, t);
                }
            case TT.KwNew:
                {
                    Avanzar();
                    var clase = RutaNombre("de la clase después de «new»");
                    var ll = Pos(new Llamada { Callee = clase, EsNew = true }, t);
                    Esperar(TT.ParIzq, "después del nombre de la clase en «new»");
                    Argumentos(ll);
                    return ll;
                }
            case TT.KwMatch: return Match();
        }
        throw Err($"Expresión inesperada: {Lexer.Describir(t)}.");
    }

    private Expr Match()
    {
        var t = Avanzar();
        Usar("match", t);
        var m = Pos(new MatchExpr { Sujeto = Expresion() }, t);
        Esperar(TT.LlaveIzq, "para abrir el match");
        while (!Acepta(TT.LlaveDer))
        {
            if (Es(TT.Fin)) throw Err("Falta «}» para cerrar el match.");
            var b = new Brazo { Linea = Act.Linea };
            do
            {
                if (Es(TT.Ident) && Act.Texto == "_") { Avanzar(); b.Patrones.Add(null); }
                else b.Patrones.Add(Coalesce());
            } while (Acepta(TT.Barra));
            Esperar(TT.FlechaGorda, "después del patrón del match");
            if (Es(TT.LlaveIzq))
            {
                b.Bloque = Bloque("del brazo del match");
                Acepta(TT.Coma);
            }
            else
            {
                b.Valor = Expresion();
                if (!Es(TT.LlaveDer)) Esperar(TT.Coma, "entre los brazos del match");
            }
            m.Brazos.Add(b);
        }
        return m;
    }

    private Expr FCadena(Token t)
    {
        var f = Pos(new FTexto(), t);
        var raw = t.Texto;
        var pos = (int[])t.Valor!;
        var lit = new System.Text.StringBuilder();
        int i = 0;
        while (i < raw.Length)
        {
            char c = raw[i];
            if (c == '\\' && i + 1 < raw.Length) { lit.Append(c).Append(raw[i + 1]); i += 2; continue; }
            if (c == '{' && i + 1 < raw.Length && raw[i + 1] == '{') { lit.Append('{'); i += 2; continue; }
            if (c == '}' && i + 1 < raw.Length && raw[i + 1] == '}') { lit.Append('}'); i += 2; continue; }
            if (c == '}') throw Err("«}» suelto en la f-string (usa «}}» para escribir una llave).", t);
            if (c != '{') { lit.Append(c); i++; continue; }
            if (lit.Length > 0) { f.Partes.Add(new ParteF { Texto = Lexer.Desescapar(lit.ToString()) }); lit.Clear(); }
            int prof = 0, j = i + 1, dosPuntos = -1;
            char? comilla = null;
            for (; j < raw.Length; j++)
            {
                char d = raw[j];
                if (comilla != null) { if (d == '\\') j++; else if (d == comilla) comilla = null; continue; }
                if (d == '"' || d == '\'') { comilla = d; continue; }
                if (d is '(' or '[' or '{') prof++;
                else if (d is ')' or ']') prof--;
                else if (d == '}') { if (prof == 0) break; prof--; }
                else if (d == ':' && prof == 0 && dosPuntos < 0) dosPuntos = j;
            }
            if (j >= raw.Length) throw Err("Falta «}» en la f-string.", t);
            var fuente = raw.Substring(i + 1, (dosPuntos > 0 ? dosPuntos : j) - i - 1);
            if (string.IsNullOrWhiteSpace(fuente)) throw Err("Expresión vacía «{}» en la f-string.", t);
            // calcula la línea aproximada de la expresión
            int linea = pos[0] + raw.Take(i).Count(ch => ch == '\n');
            var toks = new Lexer(fuente, _archivo, linea, 1).Tokenizar();
            var sub = new Parser(toks, _archivo, _usos) { _profFn = _profFn, _profBucle = _profBucle };
            var ex = sub.Expresion();
            if (sub.Act.Tipo != TT.Fin) throw sub.Err($"Expresión mal formada dentro de la f-string: sobra {Lexer.Describir(sub.Act)}.");
            f.Partes.Add(new ParteF { Ex = ex, Formato = dosPuntos > 0 ? raw.Substring(dosPuntos + 1, j - dosPuntos - 1) : null });
            i = j + 1;
        }
        if (lit.Length > 0) f.Partes.Add(new ParteF { Texto = Lexer.Desescapar(lit.ToString()) });
        return f;
    }
}
