// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Globalization;
using System.Text;

namespace SQLQuest.Services.Nexo;

/// <summary>Funciones globales y clases de error predefinidas.</summary>
internal static class Builtins
{
    /// <summary>Jerarquía de errores predefinidos: (nombre, padre).</summary>
    public static readonly (string Nombre, string? Padre, string Descripcion)[] Errores =
    {
        ("Error", null, "Error genérico, base de todos los demás."),
        ("ErrorValor", "Error", "Valor no válido (por ejemplo, división entre cero o conversión imposible)."),
        ("ErrorTipo", "Error", "Tipo de dato incorrecto."),
        ("ErrorNombre", "Error", "Variable, módulo o nombre no definido."),
        ("ErrorAtributo", "Error", "El objeto no tiene ese atributo o método."),
        ("ErrorAcceso", "Error", "Acceso a un miembro privado (priv) desde fuera de su clase."),
        ("ErrorIndice", "Error", "Índice fuera de rango en una lista o texto."),
        ("ErrorClave", "Error", "La clave no existe en el diccionario."),
        ("ErrorAsercion", "Error", "Falló un assert()."),
        ("ErrorRecursion", "Error", "Demasiadas llamadas anidadas (recursión infinita)."),
        ("ErrorDB", "Error", "Error de la base de datos (SQL incorrecto, tabla inexistente...)."),
        ("ErrorConexion", "ErrorDB", "No se pudo conectar con el servidor de base de datos."),
        ("ErrorIntegridad", "ErrorDB", "Se violó una restricción (UNIQUE, NOT NULL, FOREIGN KEY, CHECK)."),
        ("ErrorSeguridad", "Error", "Operación bloqueada por seguridad (rutas fuera del sandbox, valores no permitidos...)."),
        ("ErrorHttp", "Error", "Error HTTP con código de estado (404, 403...)."),
        ("ErrorArchivo", "Error", "Archivo inexistente o no legible."),
    };

    public static void Registrar(Interprete it)
    {
        var g = it.Globales;
        // ── clases de error ──
        foreach (var (nombre, padre, _) in Errores)
        {
            var c = it.ClaseNativa(nombre, padre == null ? null : it.ClasesError[padre]);
            if (padre == null)
            {
                c.Nativo("__init", (it2, self, a) =>
                {
                    var inst = (NxInstancia)self!;
                    inst["mensaje"] = a.Count > 0 || a.Tiene(0, "mensaje") ? it2.ATexto(a.Get(0, "mensaje")) : inst.Clase.Nombre;
                    inst["linea"] = (long)it2.Actual.Linea;
                    return null;
                });
                c.CamposInstancia.Add(new CampoInfo { Nombre = "mensaje", ValorNativo = "", Duenio = c });
                c.CamposInstancia.Add(new CampoInfo { Nombre = "linea", ValorNativo = 0L, Duenio = c });
            }
            if (nombre == "ErrorHttp")
            {
                c.CamposInstancia.Add(new CampoInfo { Nombre = "estado", ValorNativo = 500L, Duenio = c });
                c.Nativo("__init", (it2, self, a) =>
                {
                    var inst = (NxInstancia)self!;
                    inst["mensaje"] = it2.ATexto(a.Get(0, "mensaje", "Error HTTP"));
                    inst["estado"] = a.IntOpt(1, "estado", 500);
                    inst["linea"] = (long)it2.Actual.Linea;
                    return null;
                });
            }
            it.ClasesError[nombre] = c;
            g.Definir(nombre, c);
        }

        void F(string n, NativaFn fn) => g.Definir(n, new NxNativa(n, fn));

        F("print", (it2, _, a) =>
        {
            var sep = a.K != null && a.K.TryGetValue("sep", out var s) ? it2.ATexto(s) : " ";
            var fin = a.K != null && a.K.TryGetValue("fin", out var f) ? it2.ATexto(f) : "\n";
            var sb = new StringBuilder();
            for (int i = 0; i < a.Count; i++)
            {
                if (i > 0) sb.Append(sep);
                sb.Append(it2.ATexto(a[i]));
            }
            sb.Append(fin);
            it2.Escribir(sb.ToString());
            return null;
        });
        F("input", (it2, _, a) =>
        {
            if (a.Count > 0) it2.Escribir(it2.ATexto(a[0]));
            var v = it2.Host.Entrada.Count > 0 ? it2.Host.Entrada.Dequeue() : "";
            it2.Escribir(v + "\n");
            return v;
        });
        F("len", (it2, _, a) => a.Any(0, "x") switch
        {
            string s => (long)s.Length,
            NxLista l => (long)l.Items.Count,
            NxDict d => (long)d.Items.Count,
            NxRango r => r.Longitud,
            var v => throw it2.Error("ErrorTipo", $"len() no funciona con {Interprete.TipoDe(v)}."),
        });
        F("str", (it2, _, a) => a.Count == 0 ? "" : it2.ATexto(a[0]));
        F("int", (it2, _, a) => AEntero(it2, a.Count == 0 ? 0L : a[0]));
        F("float", (it2, _, a) => AReal(it2, a.Count == 0 ? 0.0 : a[0]));
        F("bool", (_, _, a) => Ops.Verdad(a[0]));
        F("tipo", (_, _, a) => Interprete.TipoDe(a[0]));
        F("rango", (it2, _, a) =>
        {
            long ini = 0, fin, paso = 1;
            if (a.Count == 1) fin = a.Int(0, "fin");
            else { ini = a.Int(0, "inicio"); fin = a.Int(1, "fin"); paso = a.IntOpt(2, "paso", 1); }
            if (paso == 0) throw it2.Error("ErrorValor", "rango(): el paso no puede ser 0.");
            return new NxRango { Inicio = ini, Fin = fin, Paso = paso };
        });
        F("assert", (it2, _, a) =>
        {
            if (!Ops.Verdad(a[0]))
                throw it2.Error("ErrorAsercion", a.Count > 1 ? it2.ATexto(a[1]) : "La aserción falló.");
            return null;
        });
        F("lista", (it2, _, a) => a.Count == 0 ? new NxLista() : new NxLista(it2.IterarNativo(a[0])));
        F("es_instancia", (_, _, a) => a[0] is NxInstancia i && a[1] is NxClase c && i.Clase.EsSubclaseDe(c));
        F("min", (it2, _, a) => Extremo(it2, a, -1));
        F("max", (it2, _, a) => Extremo(it2, a, 1));
        F("abs", (it2, _, a) => a.Any(0, "x") switch
        {
            long l => (object)Math.Abs(l),
            double d => Math.Abs(d),
            var v => throw it2.Error("ErrorTipo", $"abs() necesita un número, no {Interprete.TipoDe(v)}."),
        });
        F("suma", (it2, _, a) =>
        {
            object? total = 0L;
            foreach (var x in it2.IterarNativo(a.Any(0, "lista"), materializa: false)) total = Ops.Sumar(it2, total, x);
            return total;
        });
        F("redondear", (it2, _, a) => Redondear(it2, a));
    }

    public static object? Redondear(Interprete it, Args a)
    {
        var n = a.Num(0, "numero");
        var dec = a.IntOpt(1, "decimales", 0);
        var r = Math.Round(n, (int)Math.Clamp(dec, 0, 15), MidpointRounding.AwayFromZero);
        return a.Tiene(1, "decimales") ? r : (object)(long)r;
    }

    private static object? Extremo(Interprete it, Args a, int signo)
    {
        IEnumerable<object?> items = a.Count == 1 && a[0] is NxLista or NxRango ? it.IterarNativo(a[0], materializa: false) : a.P;
        object? mejor = null; bool hay = false;
        foreach (var x in items)
        {
            if (!hay || Ops.Comparar(it, x, mejor) * signo > 0) { mejor = x; hay = true; }
        }
        if (!hay) throw it.Error("ErrorValor", (signo > 0 ? "max" : "min") + "() de una lista vacía.");
        return mejor;
    }

    public static long AEntero(Interprete it, object? v)
    {
        switch (v)
        {
            case long l: return l;
            case double d:
                if (double.IsNaN(d) || double.IsInfinity(d) || Math.Abs(d) > 9.2e18) throw it.Error("ErrorValor", $"No se puede convertir {Ops.FormatoReal(d)} a int.");
                return (long)Math.Truncate(d);
            case bool b: return b ? 1 : 0;
            case string s:
                var t = s.Trim().Replace("_", "");
                if (long.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var r)) return r;
                throw it.Error("ErrorValor", $"No se puede convertir el texto {Ops.Comillas(s)} a int.");
        }
        throw it.Error("ErrorTipo", $"No se puede convertir {Interprete.TipoDe(v)} a int.");
    }

    public static double AReal(Interprete it, object? v)
    {
        switch (v)
        {
            case long l: return l;
            case double d: return d;
            case bool b: return b ? 1 : 0;
            case string s:
                if (double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var r)) return r;
                throw it.Error("ErrorValor", $"No se puede convertir el texto {Ops.Comillas(s)} a float (usa punto decimal: 3.14).");
        }
        throw it.Error("ErrorTipo", $"No se puede convertir {Interprete.TipoDe(v)} a float.");
    }
}
