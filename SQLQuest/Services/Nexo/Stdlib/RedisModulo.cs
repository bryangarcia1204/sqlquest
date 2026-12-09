// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Globalization;
using SQLQuest.Services.Redis;

namespace SQLQuest.Services.Nexo;

/// <summary>Módulo <c>redis</c>: cliente Redis sobre el backend que da el anfitrión (por defecto, el emulador).</summary>
internal static class ModuloRedis
{
    public static NxModulo Crear(Interprete it)
    {
        var m = new NxModulo("redis");
        m.Fn("conectar", (it2, _, _) => Cliente(it2));
        return m;
    }

    /// <summary>Backend compartido por la ejecución (lo usan también los middlewares de Forja).</summary>
    public static IRedisBackend Backend(Interprete it)
    {
        if (it.Estado.TryGetValue("redis.backend", out var o)) return (IRedisBackend)o;
        IRedisBackend b;
        try { b = it.Host.Redis?.Invoke() ?? new RedisEmulador(); }
        catch (Exception e) { throw it.Error("ErrorConexion", "No se pudo conectar con Redis: " + e.Message); }
        it.Estado["redis.backend"] = b;
        it.Recursos.Add(b);
        return b;
    }

    public static object? Cmd(Interprete it, params string[] args)
    {
        it.Paso();
        try { return Backend(it).Ejecutar(args); }
        catch (RedisError e) { throw it.Error("ErrorDB", "Redis: " + e.Message); }
        catch (IOException e) { throw it.Error("ErrorConexion", "Redis no responde: " + e.Message); }
        catch (System.Net.Sockets.SocketException e) { throw it.Error("ErrorConexion", "Redis no responde: " + e.Message); }
    }

    public static object? ANexo(object? v) => v switch
    {
        List<object?> l => new NxLista(l.Select(ANexo)),
        int i => (long)i,
        _ => v,
    };

    private static NxInstancia Cliente(Interprete it)
    {
        if (it.Estado.TryGetValue("redis.cliente", out var o)) return (NxInstancia)o;
        Backend(it);
        var c = it.ClaseNativa("Redis", null, "Usa redis.conectar() para obtener un cliente.");
        string S(Interprete i, object? v) => v switch
        {
            string s => s,
            double d => d.ToString("R", CultureInfo.InvariantCulture),
            _ => i.ATexto(v),
        };
        void Def(string nombre, NativaFn f, params string[] alias)
        {
            c.Nativo(nombre, f);
            foreach (var al in alias) c.Nativo(al, f);
        }
        object? R(Interprete i, params string[] args) => ANexo(Cmd(i, args));

        Def("obtener", (i, _, a) => R(i, "GET", S(i, a.Any(0, "clave"))), "get");
        Def("poner", (i, _, a) =>
        {
            var args = new List<string> { "SET", S(i, a.Any(0, "clave")), S(i, a.Any(1, "valor")) };
            var ttl = a.Get(2, "ttl");
            if (ttl != null) { args.Add("EX"); args.Add(S(i, ttl)); }
            return Cmd(i, args.ToArray()) is string;
        }, "set");
        Def("borrar", (i, _, a) => R(i, new[] { "DEL" }.Concat(a.P.Select(x => S(i, x))).ToArray()), "del");
        Def("existe", (i, _, a) => Cmd(i, "EXISTS", S(i, a.Any(0, "clave"))) is long n && n > 0, "exists");
        Def("incr", (i, _, a) => a.Tiene(1, "cantidad") ? R(i, "INCRBY", S(i, a.Any(0, "clave")), S(i, a.Any(1, "cantidad"))) : R(i, "INCR", S(i, a.Any(0, "clave"))));
        Def("decr", (i, _, a) => a.Tiene(1, "cantidad") ? R(i, "DECRBY", S(i, a.Any(0, "clave")), S(i, a.Any(1, "cantidad"))) : R(i, "DECR", S(i, a.Any(0, "clave"))));
        Def("expirar", (i, _, a) => Cmd(i, "EXPIRE", S(i, a.Any(0, "clave")), S(i, a.Any(1, "segundos"))) is long n && n > 0, "expire");
        Def("ttl", (i, _, a) => R(i, "TTL", S(i, a.Any(0, "clave"))));
        Def("claves", (i, _, a) => R(i, "KEYS", a.StrOpt(0, "patron", "*")!), "keys");
        Def("hset", (i, _, a) =>
        {
            var k = S(i, a.Any(0, "clave"));
            if (a[1] is NxDict d)
                return R(i, new[] { "HSET", k }.Concat(d.Items.SelectMany(kv => new[] { S(i, kv.Key), S(i, kv.Value) })).ToArray());
            return R(i, "HSET", k, S(i, a.Any(1, "campo")), S(i, a.Any(2, "valor")));
        });
        Def("hget", (i, _, a) => R(i, "HGET", S(i, a.Any(0, "clave")), S(i, a.Any(1, "campo"))));
        Def("hdel", (i, _, a) => R(i, "HDEL", S(i, a.Any(0, "clave")), S(i, a.Any(1, "campo"))));
        Def("hincrby", (i, _, a) => R(i, "HINCRBY", S(i, a.Any(0, "clave")), S(i, a.Any(1, "campo")), S(i, a.Get(2, "cantidad", 1L))));
        Def("hgetall", (i, _, a) =>
        {
            var l = Cmd(i, "HGETALL", S(i, a.Any(0, "clave"))) as List<object?> ?? new();
            var d = new NxDict();
            for (int k = 0; k + 1 < l.Count; k += 2) d.Items[l[k]!] = ANexo(l[k + 1]);
            return d;
        });
        Def("lpush", (i, _, a) => R(i, new[] { "LPUSH", S(i, a.Any(0, "clave")) }.Concat(a.P.Skip(1).Select(x => S(i, x))).ToArray()));
        Def("rpush", (i, _, a) => R(i, new[] { "RPUSH", S(i, a.Any(0, "clave")) }.Concat(a.P.Skip(1).Select(x => S(i, x))).ToArray()));
        Def("lpop", (i, _, a) => R(i, "LPOP", S(i, a.Any(0, "clave"))));
        Def("rpop", (i, _, a) => R(i, "RPOP", S(i, a.Any(0, "clave"))));
        Def("llen", (i, _, a) => R(i, "LLEN", S(i, a.Any(0, "clave"))));
        Def("lrange", (i, _, a) => R(i, "LRANGE", S(i, a.Any(0, "clave")), S(i, a.Get(1, "inicio", 0L)), S(i, a.Get(2, "fin", -1L))));
        Def("sadd", (i, _, a) => R(i, new[] { "SADD", S(i, a.Any(0, "clave")) }.Concat(a.P.Skip(1).Select(x => S(i, x))).ToArray()));
        Def("srem", (i, _, a) => R(i, new[] { "SREM", S(i, a.Any(0, "clave")) }.Concat(a.P.Skip(1).Select(x => S(i, x))).ToArray()));
        Def("smembers", (i, _, a) => R(i, "SMEMBERS", S(i, a.Any(0, "clave"))));
        Def("sismember", (i, _, a) => Cmd(i, "SISMEMBER", S(i, a.Any(0, "clave")), S(i, a.Any(1, "miembro"))) is long n && n > 0);
        Def("zadd", (i, _, a) => R(i, "ZADD", S(i, a.Any(0, "clave")), S(i, a.Any(1, "puntos")), S(i, a.Any(2, "miembro"))));
        Def("zincrby", (i, _, a) => R(i, "ZINCRBY", S(i, a.Any(0, "clave")), S(i, a.Any(1, "cantidad")), S(i, a.Any(2, "miembro"))));
        Def("zscore", (i, _, a) => R(i, "ZSCORE", S(i, a.Any(0, "clave")), S(i, a.Any(1, "miembro"))));
        Def("zrange", (i, _, a) =>
        {
            var args = new List<string> { "ZRANGE", S(i, a.Any(0, "clave")), S(i, a.Get(1, "inicio", 0L)), S(i, a.Get(2, "fin", -1L)) };
            if (a.Bool(3, "con_puntos")) args.Add("WITHSCORES");
            return R(i, args.ToArray());
        });
        Def("zrevrange", (i, _, a) =>
        {
            var args = new List<string> { "ZREVRANGE", S(i, a.Any(0, "clave")), S(i, a.Get(1, "inicio", 0L)), S(i, a.Get(2, "fin", -1L)) };
            if (a.Bool(3, "con_puntos")) args.Add("WITHSCORES");
            return R(i, args.ToArray());
        });
        Def("vaciar", (i, _, _) => R(i, "FLUSHDB"), "flushdb");
        Def("comando", (i, _, a) =>
        {
            if (a.Count == 0) throw i.Error("ErrorValor", "comando(): indica el comando Redis, p. ej. comando(\"PING\").");
            return R(i, a.P.Select(x => S(i, x)).ToArray());
        });
        Def("__texto", (i, _, _) => "<Redis " + Backend(i).Descripcion + ">");
        var inst = it.Nuevo(c);
        it.Estado["redis.cliente"] = inst;
        return inst;
    }
}
