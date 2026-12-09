// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Globalization;
using System.Text;

namespace SQLQuest.Services.Nexo;

/// <summary>Tipos de token del lenguaje Nexo.</summary>
public enum TT
{
    Fin, Ident, Entero, Real, Cadena, FCadena,
    KwUse, KwLet, KwConst, KwFn, KwReturn, KwIf, KwElif, KwElse, KwWhile, KwFor, KwIn, KwBreak, KwContinue,
    KwClass, KwInterface, KwExtends, KwImplements, KwPub, KwPriv, KwStatic, KwNew, KwSuper,
    KwTry, KwCatch, KwFinally, KwThrow, KwMatch, KwTrue, KwFalse, KwNull, KwAnd, KwOr, KwNot, KwAs, KwDiv,
    ParIzq, ParDer, LlaveIzq, LlaveDer, CorIzq, CorDer, Coma, Punto, PuntoComa, DosPuntos, Flecha, FlechaGorda,
    Mas, Menos, Por, Entre, Porciento, Potencia,
    Asig, Igual, Distinto, Menor, MenorIg, Mayor, MayorIg,
    MasAsig, MenosAsig, PorAsig, EntreAsig, PorcientoAsig, CoalAsig,
    YY, OO, Exclam, Interrog, Coalesce, PuntoSeguro, Rango, RangoIncl, Barra, TresPuntos,
}

/// <summary>Un token con su posición (línea y columna empiezan en 1).</summary>
public sealed class Token
{
    public TT Tipo;
    public string Texto = "";
    public object? Valor;
    public int Linea, Col;
    public override string ToString() => Lexer.Describir(this);
}

/// <summary>Error de sintaxis (o de desbloqueo) detectado antes de ejecutar.</summary>
public sealed class NexoSintaxisError : Exception
{
    public int Linea { get; }
    public int Columna { get; }
    public string Archivo { get; }
    public string Mensaje { get; }
    public NexoSintaxisError(string mensaje, int linea, int col, string archivo) : base(mensaje)
    {
        Mensaje = mensaje; Linea = linea; Columna = col; Archivo = archivo;
    }
}

/// <summary>Analizador léxico: convierte el texto fuente en tokens.</summary>
public sealed class Lexer
{
    private static readonly Dictionary<string, TT> Palabras = new()
    {
        ["use"] = TT.KwUse, ["let"] = TT.KwLet, ["const"] = TT.KwConst, ["fn"] = TT.KwFn, ["return"] = TT.KwReturn,
        ["if"] = TT.KwIf, ["elif"] = TT.KwElif, ["else"] = TT.KwElse, ["while"] = TT.KwWhile, ["for"] = TT.KwFor,
        ["in"] = TT.KwIn, ["break"] = TT.KwBreak, ["continue"] = TT.KwContinue, ["class"] = TT.KwClass,
        ["interface"] = TT.KwInterface, ["extends"] = TT.KwExtends, ["implements"] = TT.KwImplements,
        ["pub"] = TT.KwPub, ["priv"] = TT.KwPriv, ["static"] = TT.KwStatic, ["new"] = TT.KwNew, ["super"] = TT.KwSuper,
        ["try"] = TT.KwTry, ["catch"] = TT.KwCatch, ["finally"] = TT.KwFinally, ["throw"] = TT.KwThrow,
        ["match"] = TT.KwMatch, ["true"] = TT.KwTrue, ["false"] = TT.KwFalse, ["null"] = TT.KwNull,
        ["and"] = TT.KwAnd, ["or"] = TT.KwOr, ["not"] = TT.KwNot, ["as"] = TT.KwAs, ["div"] = TT.KwDiv,
    };

    /// <summary>Palabras reservadas del lenguaje (para resaltado de sintaxis).</summary>
    public static IReadOnlyCollection<string> PalabrasReservadas => Palabras.Keys;

    private readonly string _src;
    private readonly string _archivo;
    private int _i;
    private int _linea;
    private int _col;

    public Lexer(string src, string archivo, int lineaInicial = 1, int colInicial = 1)
    {
        _src = src; _archivo = archivo; _linea = lineaInicial; _col = colInicial;
    }

    private char Act => _i < _src.Length ? _src[_i] : '\0';
    private char Sig(int n = 1) => _i + n < _src.Length ? _src[_i + n] : '\0';

    private void Avanzar()
    {
        if (_i >= _src.Length) return;
        if (_src[_i] == '\n') { _linea++; _col = 1; } else _col++;
        _i++;
    }

    private NexoSintaxisError Err(string msg, int l, int c) => new(msg, l, c, _archivo);

    public List<Token> Tokenizar()
    {
        var lista = new List<Token>();
        while (true)
        {
            SaltarEspacios();
            int l = _linea, c = _col;
            if (_i >= _src.Length) { lista.Add(new Token { Tipo = TT.Fin, Linea = l, Col = c }); break; }
            char ch = Act;
            if (char.IsDigit(ch)) { lista.Add(Numero(l, c)); continue; }
            if ((ch == 'f' || ch == 'F') && (Sig() == '"' || Sig() == '\''))
            {
                Avanzar();
                lista.Add(Cadena(l, c, true));
                continue;
            }
            if (char.IsLetter(ch) || ch == '_')
            {
                int ini = _i;
                while (char.IsLetterOrDigit(Act) || Act == '_') Avanzar();
                var txt = _src[ini.._i];
                lista.Add(new Token { Tipo = Palabras.TryGetValue(txt, out var kw) ? kw : TT.Ident, Texto = txt, Linea = l, Col = c });
                continue;
            }
            if (ch == '"' || ch == '\'') { lista.Add(Cadena(l, c, false)); continue; }
            lista.Add(Simbolo(l, c));
        }
        return lista;
    }

    private void SaltarEspacios()
    {
        while (_i < _src.Length)
        {
            char ch = Act;
            if (ch == ' ' || ch == '\t' || ch == '\r' || ch == '\n' || ch == '﻿') { Avanzar(); continue; }
            if (ch == '#' || (ch == '/' && Sig() == '/'))
            {
                while (_i < _src.Length && Act != '\n') Avanzar();
                continue;
            }
            if (ch == '/' && Sig() == '*')
            {
                int l = _linea, c = _col;
                Avanzar(); Avanzar();
                while (!(Act == '*' && Sig() == '/'))
                {
                    if (_i >= _src.Length) throw Err("Comentario /* sin cerrar: falta «*/».", l, c);
                    Avanzar();
                }
                Avanzar(); Avanzar();
                continue;
            }
            break;
        }
    }

    private Token Numero(int l, int c)
    {
        var sb = new StringBuilder();
        bool real = false;
        while (char.IsDigit(Act) || Act == '_') { if (Act != '_') sb.Append(Act); Avanzar(); }
        if (Act == '.' && char.IsDigit(Sig()))
        {
            real = true; sb.Append('.'); Avanzar();
            while (char.IsDigit(Act) || Act == '_') { if (Act != '_') sb.Append(Act); Avanzar(); }
        }
        if ((Act == 'e' || Act == 'E') && (char.IsDigit(Sig()) || ((Sig() == '-' || Sig() == '+') && char.IsDigit(Sig(2)))))
        {
            real = true; sb.Append('e'); Avanzar();
            if (Act == '-' || Act == '+') { sb.Append(Act); Avanzar(); }
            while (char.IsDigit(Act)) { sb.Append(Act); Avanzar(); }
        }
        if (char.IsLetter(Act) || Act == '_') throw Err($"Número mal formado: «{sb}{Act}».", l, c);
        var txt = sb.ToString();
        if (real)
            return new Token { Tipo = TT.Real, Texto = txt, Valor = double.Parse(txt, CultureInfo.InvariantCulture), Linea = l, Col = c };
        if (!long.TryParse(txt, NumberStyles.None, CultureInfo.InvariantCulture, out var v))
            throw Err($"El entero «{txt}» es demasiado grande (máximo 9223372036854775807).", l, c);
        return new Token { Tipo = TT.Entero, Texto = txt, Valor = v, Linea = l, Col = c };
    }

    private Token Cadena(int l, int c, bool esF)
    {
        char q = Act;
        bool triple = Sig() == q && Sig(2) == q;
        Avanzar();
        if (triple) { Avanzar(); Avanzar(); }
        int lc = _linea, cc = _col;
        var sb = new StringBuilder();
        int prof = 0; // profundidad de llaves dentro de f-strings
        while (true)
        {
            if (_i >= _src.Length) throw Err("Cadena sin cerrar: falta la comilla final.", l, c);
            char ch = Act;
            if (!triple && ch == '\n') throw Err("Cadena sin cerrar antes del fin de línea (usa \"\"\" para textos de varias líneas).", l, c);
            if (prof == 0 && ch == q && (!triple || (Sig() == q && Sig(2) == q)))
            {
                Avanzar();
                if (triple) { Avanzar(); Avanzar(); }
                break;
            }
            if (ch == '\\')
            {
                if (esF) { sb.Append(ch); Avanzar(); sb.Append(Act); Avanzar(); continue; }
                Avanzar();
                sb.Append(Escape(l, c));
                continue;
            }
            if (esF)
            {
                if (ch == '{' && Sig() == '{' && prof == 0) { sb.Append("{{"); Avanzar(); Avanzar(); continue; }
                if (ch == '{') prof++;
                else if (ch == '}' && prof > 0) prof--;
                else if (prof > 0 && (ch == '"' || ch == '\''))
                {
                    // cadena anidada dentro de una expresión de la f-string
                    char q2 = ch; sb.Append(ch); Avanzar();
                    while (_i < _src.Length && Act != q2 && Act != '\n') { if (Act == '\\') { sb.Append(Act); Avanzar(); } sb.Append(Act); Avanzar(); }
                    if (Act != q2) throw Err("Cadena sin cerrar dentro de la f-string.", l, c);
                    sb.Append(Act); Avanzar();
                    continue;
                }
            }
            sb.Append(ch);
            Avanzar();
        }
        return new Token { Tipo = esF ? TT.FCadena : TT.Cadena, Texto = sb.ToString(), Valor = new[] { lc, cc }, Linea = l, Col = c };
    }

    private string Escape(int l, int c)
    {
        char e = Act;
        Avanzar();
        switch (e)
        {
            case 'n': return "\n";
            case 't': return "\t";
            case 'r': return "\r";
            case '0': return "\0";
            case '\\': return "\\";
            case '"': return "\"";
            case '\'': return "'";
            case '{': return "{";
            case '}': return "}";
            case 'u':
                {
                    var hex = new StringBuilder();
                    for (int k = 0; k < 4 && Uri.IsHexDigit(Act); k++) { hex.Append(Act); Avanzar(); }
                    if (hex.Length != 4) throw Err("Escape \\u mal formado: se esperaban 4 dígitos hexadecimales.", l, c);
                    return ((char)Convert.ToInt32(hex.ToString(), 16)).ToString();
                }
            default: return "\\" + e;
        }
    }

    /// <summary>Procesa los escapes de un texto literal (usado en las partes fijas de las f-strings).</summary>
    public static string Desescapar(string s)
    {
        if (s.IndexOf('\\') < 0) return s;
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != '\\' || i + 1 >= s.Length) { sb.Append(s[i]); continue; }
            char e = s[++i];
            switch (e)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 'r': sb.Append('\r'); break;
                case '0': sb.Append('\0'); break;
                case '\\': sb.Append('\\'); break;
                case '"': sb.Append('"'); break;
                case '\'': sb.Append('\''); break;
                case '{': sb.Append('{'); break;
                case '}': sb.Append('}'); break;
                case 'u' when i + 4 < s.Length && s.Substring(i + 1, 4).All(Uri.IsHexDigit):
                    sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; break;
                default: sb.Append('\\').Append(e); break;
            }
        }
        return sb.ToString();
    }

    private Token Simbolo(int l, int c)
    {
        char ch = Act, s1 = Sig(), s2 = Sig(2);
        TT t; int n = 1;
        switch (ch)
        {
            case '(': t = TT.ParIzq; break;
            case ')': t = TT.ParDer; break;
            case '{': t = TT.LlaveIzq; break;
            case '}': t = TT.LlaveDer; break;
            case '[': t = TT.CorIzq; break;
            case ']': t = TT.CorDer; break;
            case ',': t = TT.Coma; break;
            case ';': t = TT.PuntoComa; break;
            case ':': t = TT.DosPuntos; break;
            case '.':
                if (s1 == '.' && s2 == '.') { t = TT.TresPuntos; n = 3; }
                else if (s1 == '.' && s2 == '=') { t = TT.RangoIncl; n = 3; }
                else if (s1 == '.') { t = TT.Rango; n = 2; }
                else t = TT.Punto;
                break;
            case '+': if (s1 == '=') { t = TT.MasAsig; n = 2; } else t = TT.Mas; break;
            case '-':
                if (s1 == '=') { t = TT.MenosAsig; n = 2; }
                else if (s1 == '>') { t = TT.Flecha; n = 2; }
                else t = TT.Menos;
                break;
            case '*':
                if (s1 == '*') { t = TT.Potencia; n = 2; }
                else if (s1 == '=') { t = TT.PorAsig; n = 2; }
                else t = TT.Por;
                break;
            case '/': if (s1 == '=') { t = TT.EntreAsig; n = 2; } else t = TT.Entre; break;
            case '%': if (s1 == '=') { t = TT.PorcientoAsig; n = 2; } else t = TT.Porciento; break;
            case '=':
                if (s1 == '=') { t = TT.Igual; n = 2; }
                else if (s1 == '>') { t = TT.FlechaGorda; n = 2; }
                else t = TT.Asig;
                break;
            case '!': if (s1 == '=') { t = TT.Distinto; n = 2; } else t = TT.Exclam; break;
            case '<': if (s1 == '=') { t = TT.MenorIg; n = 2; } else t = TT.Menor; break;
            case '>': if (s1 == '=') { t = TT.MayorIg; n = 2; } else t = TT.Mayor; break;
            case '&': if (s1 == '&') { t = TT.YY; n = 2; } else throw Err("Símbolo «&» no válido (¿quisiste decir «&&» o «and»?).", l, c); break;
            case '|': if (s1 == '|') { t = TT.OO; n = 2; } else t = TT.Barra; break;
            case '?':
                if (s1 == '?' && s2 == '=') { t = TT.CoalAsig; n = 3; }
                else if (s1 == '?') { t = TT.Coalesce; n = 2; }
                else if (s1 == '.') { t = TT.PuntoSeguro; n = 2; }
                else t = TT.Interrog;
                break;
            default:
                throw Err($"Carácter inesperado «{ch}».", l, c);
        }
        var txt = _src.Substring(_i, n);
        for (int k = 0; k < n; k++) Avanzar();
        return new Token { Tipo = t, Texto = txt, Linea = l, Col = c };
    }

    /// <summary>Descripción legible de un token para mensajes de error.</summary>
    public static string Describir(Token t) => t.Tipo switch
    {
        TT.Fin => "el fin del archivo",
        TT.Ident => $"«{t.Texto}»",
        TT.Entero or TT.Real => $"el número {t.Texto}",
        TT.Cadena or TT.FCadena => "un texto",
        _ => $"«{t.Texto}»",
    };

    /// <summary>Representación de un tipo de token esperado.</summary>
    public static string Simbolo(TT t) => t switch
    {
        TT.ParIzq => "«(»", TT.ParDer => "«)»", TT.LlaveIzq => "«{»", TT.LlaveDer => "«}»",
        TT.CorIzq => "«[»", TT.CorDer => "«]»", TT.Coma => "«,»", TT.PuntoComa => "«;»", TT.DosPuntos => "«:»",
        TT.Punto => "«.»", TT.Flecha => "«->»", TT.FlechaGorda => "«=>»", TT.Asig => "«=»", TT.Ident => "un nombre",
        TT.KwIn => "«in»", TT.KwElse => "«else»", TT.KwFn => "«fn»", TT.KwAs => "«as»",
        _ => t.ToString(),
    };
}
