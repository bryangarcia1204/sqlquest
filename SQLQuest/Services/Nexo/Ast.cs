// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
namespace SQLQuest.Services.Nexo;

/// <summary>Resultado del control de flujo al ejecutar una sentencia.</summary>
public enum Flujo { Normal, Romper, Continuar, Retornar }

/// <summary>Anotación de tipo opcional: int, float, str?, list[int], Cuenta...</summary>
public sealed class TipoAnot
{
    public string Nombre = "any";
    public bool Nulable;
    public List<TipoAnot>? Args;
    public override string ToString() =>
        Nombre + (Args is { Count: > 0 } ? "[" + string.Join(", ", Args) + "]" : "") + (Nulable ? "?" : "");
}

public abstract partial class Nodo
{
    public int Linea;
    public int Col;
}

public abstract partial class Expr : Nodo
{
    public abstract object? Eval(Interprete it, Entorno env);
}

public abstract partial class Stmt : Nodo
{
    public abstract Flujo Exec(Interprete it, Entorno env);
}

// ───────────────────────── Expresiones ─────────────────────────

public sealed partial class Literal : Expr { public object? Valor; }

public sealed class ParteF { public string? Texto; public Expr? Ex; public string? Formato; }

public sealed partial class FTexto : Expr { public List<ParteF> Partes = new(); }

public sealed partial class Var : Expr { public string Nombre = ""; }

public sealed partial class ListaLit : Expr { public List<Expr> Items = new(); }
/// <summary>Comprensión: [elem for v in iter if filtro] o {clave: valor for k, v in iter if filtro}.</summary>
public sealed partial class Comprension : Expr { public Expr Elem = null!; public Expr? Valor; public string V1 = ""; public string? V2; public Expr Iter = null!; public Expr? Filtro; }

public sealed partial class DictLit : Expr { public List<Expr> Claves = new(); public List<Expr> Valores = new(); }

public sealed partial class Unario : Expr { public TT Op; public Expr E = null!; }

public sealed partial class Binario : Expr { public TT Op; public Expr A = null!, B = null!; }

public sealed partial class Logico : Expr { public TT Op; public Expr A = null!, B = null!; }

public sealed partial class Ternario : Expr { public Expr Cond = null!, Si = null!, No = null!; }

public sealed partial class RangoExpr : Expr { public Expr A = null!, B = null!; public bool Inclusivo; }

public sealed partial class Llamada : Expr
{
    public Expr Callee = null!;
    public List<Expr> Args = new();
    public List<string>? KwNombres;
    public List<Expr>? KwValores;
    public bool EsNew;
}

public sealed partial class Miembro : Expr { public Expr Obj = null!; public string Nombre = ""; public bool Seguro; }

public sealed partial class SuperMiembro : Expr { public string Nombre = ""; }

public sealed partial class Indice : Expr { public Expr Obj = null!; public Expr Idx = null!; }

public sealed partial class Rebanada : Expr { public Expr Obj = null!; public Expr? Desde, Hasta; }

public sealed partial class LambdaExpr : Expr { public FnDecl Decl = null!; }

public sealed class Brazo { public List<Expr?> Patrones = new(); public Expr? Valor; public List<Stmt>? Bloque; public int Linea; }

public sealed partial class MatchExpr : Expr { public Expr Sujeto = null!; public List<Brazo> Brazos = new(); }

// ───────────────────────── Declaraciones ─────────────────────────

public sealed class Param
{
    public string Nombre = "";
    public TipoAnot? Tipo;
    public Expr? Defecto;
    public bool Variadico;
}

public sealed class FnDecl
{
    public string Nombre = "<anónima>";
    public List<Param> Params = new();
    public TipoAnot? Retorno;
    public List<Stmt>? Cuerpo;
    public Expr? CuerpoExpr;
    public bool EsMetodo, EsEstatico, Privado;
    public int Linea;
    public string Archivo = "";
}

public sealed class CampoDecl
{
    public string Nombre = "";
    public TipoAnot? Tipo;
    public Expr? Defecto;
    public bool Estatico, Privado, Const;
    public int Linea;
}

public sealed class ClaseDecl
{
    public string Nombre = "";
    public Expr? Padre;
    public List<Expr> Interfaces = new();
    public List<CampoDecl> Campos = new();
    public List<FnDecl> Metodos = new();
    public bool EsInterfaz;
    public List<Expr> PadresInterfaz = new();
}

// ───────────────────────── Sentencias ─────────────────────────

public sealed partial class ExprStmt : Stmt { public Expr E = null!; }

public sealed partial class Asignacion : Stmt { public Expr Destino = null!; public TT Op; public Expr Valor = null!; }

public sealed partial class LetStmt : Stmt { public string Nombre = ""; public TipoAnot? Tipo; public Expr? Valor; public bool Const; }

public sealed partial class FnStmt : Stmt { public FnDecl Decl = null!; }

public sealed partial class ClaseStmt : Stmt { public ClaseDecl Decl = null!; }

public sealed partial class IfStmt : Stmt { public List<Expr> Conds = new(); public List<List<Stmt>> Bloques = new(); public List<Stmt>? Sino; }

public sealed partial class WhileStmt : Stmt { public Expr Cond = null!; public List<Stmt> Cuerpo = new(); }

public sealed partial class ForStmt : Stmt { public string V1 = ""; public string? V2; public Expr Iter = null!; public List<Stmt> Cuerpo = new(); }

public sealed partial class BreakStmt : Stmt { }

public sealed partial class ContinueStmt : Stmt { }

public sealed partial class ReturnStmt : Stmt { public Expr? E; }

public sealed partial class ThrowStmt : Stmt { public Expr E = null!; }

public sealed class CatchClause { public List<string> Tipos = new(); public string? Var; public List<Stmt> Cuerpo = new(); public int Linea; }

public sealed partial class TryStmt : Stmt { public List<Stmt> Cuerpo = new(); public List<CatchClause> Catches = new(); public List<Stmt>? Finally; }

public sealed partial class BloqueStmt : Stmt { public List<Stmt> Stmts = new(); }

public sealed partial class UseStmt : Stmt { public List<string> Ruta = new(); public List<string>? Nombres; public string? Alias; }

/// <summary>Programa ya analizado: sentencias + características usadas (para el desbloqueo).</summary>
public sealed class Programa
{
    public List<Stmt> Stmts = new();
    public string Archivo = "";
    public List<(string Id, int Linea, int Col)> Usos = new();
}
