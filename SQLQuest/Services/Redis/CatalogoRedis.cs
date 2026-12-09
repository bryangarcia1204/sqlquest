// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;

namespace SQLQuest.Services.Redis;

/// <summary>
/// Un comando de Redis explicado para el jugador.
/// <see cref="TipoClave"/>: tipo de dato sobre el que trabaja ("" = cualquiera / ninguno).
/// <see cref="MinArgs"/>/<see cref="MaxArgs"/>: argumentos sin contar el nombre del comando (-1 = sin límite).
/// </summary>
public sealed record ComandoRedis(
    string Nombre, string Grupo, string Sintaxis, string Descripcion, string Ejemplo,
    string TipoClave, int MinArgs, int MaxArgs, bool Escribe, string Cuidado = "")
{
    /// <summary>Cuántos argumentos iniciales son nombres de clave (para colorear y comprobar tipos).</summary>
    public int ClavesIniciales => Nombre switch
    {
        "MGET" or "DEL" or "UNLINK" or "EXISTS" or "TOUCH" or "SINTER" or "SUNION" or "SDIFF" or "WATCH" => -1,
        "MSET" or "MSETNX" => -2,
        "RENAME" or "RENAMENX" or "LMOVE" or "RPOPLPUSH" or "SMOVE" or "COPY" => 2,
        "KEYS" or "SCAN" or "DBSIZE" or "FLUSHDB" or "FLUSHALL" or "PING" or "ECHO" or "INFO" or "MULTI" or "EXEC" or "DISCARD" or "UNWATCH"
            or "SELECT" or "TIME" or "SAVE" or "BGSAVE" or "LASTSAVE" or "PUBLISH" or "CONFIG" or "CLIENT" or "XREAD" or "RANDOMKEY" or "BGREWRITEAOF" => 0,
        _ => 1
    };
}

/// <summary>Catálogo de comandos que enseña el juego (los que entiende el emulador y Redis real).</summary>
public static class CatalogoRedis
{
    public static readonly IReadOnlyList<string> Grupos = new[]
    {
        "Claves", "Caducidad", "Strings", "Hashes", "Listas", "Sets", "Sorted sets", "Streams", "Transacciones", "Servidor"
    };

    public static readonly IReadOnlyList<ComandoRedis> Todos = new List<ComandoRedis>
    {
        // ---------------- claves ----------------
        new("KEYS", "Claves", "KEYS patrón", "Lista las claves que encajan con un patrón (* cualquier cosa, ? un carácter).", "KEYS cliente:*", "", 1, 1, false,
            "En producción bloquea el servidor con millones de claves: usa SCAN."),
        new("SCAN", "Claves", "SCAN cursor [MATCH patrón] [COUNT n] [TYPE tipo]", "Recorre las claves poco a poco con un cursor, sin bloquear el servidor. Termina cuando el cursor vuelve a 0.", "SCAN 0 MATCH sesion:* COUNT 100", "", 1, 7, false),
        new("EXISTS", "Claves", "EXISTS clave [clave …]", "Cuenta cuántas de las claves existen (1 = existe, 0 = no).", "EXISTS cliente:1001", "", 1, -1, false),
        new("TYPE", "Claves", "TYPE clave", "Dice qué tipo de dato guarda la clave: string, hash, list, set, zset o stream.", "TYPE cliente:1001:perfil", "", 1, 1, false),
        new("DEL", "Claves", "DEL clave [clave …]", "Borra claves enteras (con todo su contenido). Devuelve cuántas borró.", "DEL sesion:abc123", "", 1, -1, true),
        new("UNLINK", "Claves", "UNLINK clave [clave …]", "Como DEL pero libera la memoria en segundo plano: no frena al servidor con claves enormes.", "UNLINK cache:informe", "", 1, -1, true),
        new("RENAME", "Claves", "RENAME clave nueva", "Cambia el nombre de una clave (si la nueva existe, la sobrescribe).", "RENAME cola:tmp cola:pagos", "", 2, 2, true),
        new("RENAMENX", "Claves", "RENAMENX clave nueva", "Renombra solo si el nombre nuevo no existe todavía.", "RENAMENX cola:tmp cola:pagos", "", 2, 2, true),
        new("COPY", "Claves", "COPY origen destino [REPLACE]", "Copia una clave con su valor a otra.", "COPY plantilla:email cola:email", "", 2, 4, true),
        new("DBSIZE", "Claves", "DBSIZE", "Número de claves de la base lógica actual.", "DBSIZE", "", 0, 0, false),
        new("RANDOMKEY", "Claves", "RANDOMKEY", "Devuelve una clave al azar.", "RANDOMKEY", "", 0, 0, false),
        new("OBJECT", "Claves", "OBJECT ENCODING|IDLETIME|FREQ clave", "Información interna de cómo Redis guarda la clave.", "OBJECT ENCODING ranking:puntos", "", 2, 2, false),

        // ---------------- caducidad ----------------
        new("EXPIRE", "Caducidad", "EXPIRE clave segundos [NX|XX|GT|LT]", "Pone un temporizador a la clave: al llegar a 0 se borra sola. Ideal para sesiones y cachés.", "EXPIRE sesion:abc123 1800", "", 2, 3, true),
        new("PEXPIRE", "Caducidad", "PEXPIRE clave milisegundos", "Como EXPIRE pero en milisegundos.", "PEXPIRE bloqueo:pago:7 5000", "", 2, 3, true),
        new("EXPIREAT", "Caducidad", "EXPIREAT clave timestamp", "Caduca en un instante concreto (segundos desde 1970).", "EXPIREAT promo:verano 1767225600", "", 2, 3, true),
        new("TTL", "Caducidad", "TTL clave", "Segundos que le quedan a la clave. -1 = no caduca, -2 = no existe.", "TTL sesion:abc123", "", 1, 1, false),
        new("PTTL", "Caducidad", "PTTL clave", "Como TTL pero en milisegundos.", "PTTL bloqueo:pago:7", "", 1, 1, false),
        new("PERSIST", "Caducidad", "PERSIST clave", "Quita el temporizador: la clave ya no caduca.", "PERSIST sesion:abc123", "", 1, 1, true),

        // ---------------- strings ----------------
        new("SET", "Strings", "SET clave valor [EX seg|PX ms] [NX|XX] [GET] [KEEPTTL]", "Guarda un texto o número en la clave. NX = solo si no existe (perfecto para bloqueos), EX = con caducidad.", "SET sesion:abc123 cliente:1001 EX 1800", "string", 2, 8, true,
            "SET sobre una clave con caducidad la borra salvo que uses KEEPTTL."),
        new("GET", "Strings", "GET clave", "Lee el valor de una clave string. (nil) si no existe.", "GET sesion:abc123", "string", 1, 1, false),
        new("MSET", "Strings", "MSET clave valor [clave valor …]", "Guarda varias claves de una vez (operación atómica).", "MSET tasa:eur 1 tasa:usd 1.08", "string", 2, -1, true),
        new("MGET", "Strings", "MGET clave [clave …]", "Lee varias claves de una vez; las que no existen salen como (nil).", "MGET tasa:eur tasa:usd", "string", 1, -1, false),
        new("SETNX", "Strings", "SETNX clave valor", "Guarda solo si la clave no existe (versión antigua de SET … NX).", "SETNX bloqueo:cierre on", "string", 2, 2, true),
        new("SETEX", "Strings", "SETEX clave segundos valor", "Guarda con caducidad en un solo paso.", "SETEX otp:1001 300 482913", "string", 3, 3, true),
        new("GETDEL", "Strings", "GETDEL clave", "Lee el valor y borra la clave (útil para códigos de un solo uso).", "GETDEL otp:1001", "string", 1, 1, true),
        new("INCR", "Strings", "INCR clave", "Suma 1 al número de la clave de forma atómica (si no existe empieza en 0).", "INCR visitas:2026-12-07", "string", 1, 1, true),
        new("INCRBY", "Strings", "INCRBY clave n", "Suma n (entero) de forma atómica.", "INCRBY puntos:1001 250", "string", 2, 2, true),
        new("INCRBYFLOAT", "Strings", "INCRBYFLOAT clave n", "Suma un decimal de forma atómica.", "INCRBYFLOAT saldo:cache 12.50", "string", 2, 2, true),
        new("DECR", "Strings", "DECR clave", "Resta 1 de forma atómica.", "DECR plazas:evento", "string", 1, 1, true),
        new("DECRBY", "Strings", "DECRBY clave n", "Resta n de forma atómica.", "DECRBY stock:tarjetas 5", "string", 2, 2, true),
        new("APPEND", "Strings", "APPEND clave texto", "Añade texto al final del valor.", "APPEND log:hoy \"login ok;\"", "string", 2, 2, true),
        new("STRLEN", "Strings", "STRLEN clave", "Longitud del texto guardado.", "STRLEN sesion:abc123", "string", 1, 1, false),
        new("GETRANGE", "Strings", "GETRANGE clave inicio fin", "Trozo del texto (posiciones desde 0, -1 = último).", "GETRANGE iban:1001 0 3", "string", 3, 3, false),

        // ---------------- hashes ----------------
        new("HSET", "Hashes", "HSET clave campo valor [campo valor …]", "Guarda uno o varios campos de un objeto (como una fila: nombre, segmento, puntos…). Devuelve cuántos campos son nuevos.", "HSET cliente:1001:perfil nombre Ana segmento premium", "hash", 3, -1, true),
        new("HGET", "Hashes", "HGET clave campo", "Lee un campo del hash.", "HGET cliente:1001:perfil segmento", "hash", 2, 2, false),
        new("HMGET", "Hashes", "HMGET clave campo [campo …]", "Lee varios campos a la vez.", "HMGET cliente:1001:perfil nombre segmento puntos", "hash", 2, -1, false),
        new("HGETALL", "Hashes", "HGETALL clave", "Todos los campos y valores del hash.", "HGETALL cliente:1001:perfil", "hash", 1, 1, false, "Con hashes enormes es lento: usa HMGET o HSCAN."),
        new("HDEL", "Hashes", "HDEL clave campo [campo …]", "Borra campos del hash (no la clave entera).", "HDEL cliente:1001:perfil fax", "hash", 2, -1, true),
        new("HEXISTS", "Hashes", "HEXISTS clave campo", "1 si el campo existe en el hash.", "HEXISTS cliente:1001:perfil telefono", "hash", 2, 2, false),
        new("HLEN", "Hashes", "HLEN clave", "Número de campos del hash.", "HLEN cliente:1001:perfil", "hash", 1, 1, false),
        new("HKEYS", "Hashes", "HKEYS clave", "Solo los nombres de los campos.", "HKEYS cliente:1001:perfil", "hash", 1, 1, false),
        new("HVALS", "Hashes", "HVALS clave", "Solo los valores.", "HVALS cliente:1001:perfil", "hash", 1, 1, false),
        new("HINCRBY", "Hashes", "HINCRBY clave campo n", "Suma n a un campo numérico de forma atómica.", "HINCRBY cliente:1001:perfil puntos 250", "hash", 3, 3, true),
        new("HSETNX", "Hashes", "HSETNX clave campo valor", "Guarda el campo solo si no existía.", "HSETNX cliente:1001:perfil alta 2026-12-07", "hash", 3, 3, true),
        new("HSCAN", "Hashes", "HSCAN clave cursor [MATCH patrón] [COUNT n]", "Recorre un hash grande poco a poco.", "HSCAN cliente:1001:perfil 0", "hash", 2, 6, false),

        // ---------------- listas ----------------
        new("LPUSH", "Listas", "LPUSH clave valor [valor …]", "Mete elementos por la IZQUIERDA (principio) de la lista.", "LPUSH cola:notificaciones alerta:1003", "list", 2, -1, true),
        new("RPUSH", "Listas", "RPUSH clave valor [valor …]", "Mete elementos por la DERECHA (final) de la lista.", "RPUSH historial:1001 login", "list", 2, -1, true),
        new("LPOP", "Listas", "LPOP clave [n]", "Saca (y devuelve) elementos por la izquierda.", "LPOP cola:notificaciones", "list", 1, 2, true),
        new("RPOP", "Listas", "RPOP clave [n]", "Saca elementos por la derecha. LPUSH + RPOP = cola FIFO.", "RPOP cola:notificaciones", "list", 1, 2, true),
        new("LRANGE", "Listas", "LRANGE clave inicio fin", "Lee un tramo de la lista (0 -1 = toda).", "LRANGE cola:notificaciones 0 -1", "list", 3, 3, false),
        new("LLEN", "Listas", "LLEN clave", "Longitud de la lista.", "LLEN cola:notificaciones", "list", 1, 1, false),
        new("LINDEX", "Listas", "LINDEX clave posición", "Elemento en una posición (0 = primero, -1 = último).", "LINDEX historial:1001 -1", "list", 2, 2, false),
        new("LSET", "Listas", "LSET clave posición valor", "Cambia el elemento de una posición.", "LSET historial:1001 0 login-2fa", "list", 3, 3, true),
        new("LREM", "Listas", "LREM clave cuántos valor", "Borra apariciones de un valor (0 = todas).", "LREM cola:pagos:procesando 1 pago:7001", "list", 3, 3, true),
        new("LTRIM", "Listas", "LTRIM clave inicio fin", "Recorta la lista dejando solo ese tramo (p. ej. los últimos 100).", "LTRIM historial:1001 0 99", "list", 3, 3, true),
        new("LMOVE", "Listas", "LMOVE origen destino LEFT|RIGHT LEFT|RIGHT", "Mueve un elemento de una lista a otra de forma atómica: la base de una cola fiable.", "LMOVE cola:pagos:pendientes cola:pagos:procesando RIGHT LEFT", "list", 4, 4, true),
        new("RPOPLPUSH", "Listas", "RPOPLPUSH origen destino", "Versión antigua de LMOVE … RIGHT LEFT.", "RPOPLPUSH cola:pendientes cola:procesando", "list", 2, 2, true),
        new("LPOS", "Listas", "LPOS clave valor", "Posición del primer elemento igual al valor.", "LPOS cola:pagos:pendientes pago:7001", "list", 2, 6, false),

        // ---------------- sets ----------------
        new("SADD", "Sets", "SADD clave miembro [miembro …]", "Añade miembros a un conjunto (sin repetidos, sin orden). Devuelve cuántos eran nuevos.", "SADD visitantes:hoy cliente:1001", "set", 2, -1, true),
        new("SREM", "Sets", "SREM clave miembro [miembro …]", "Quita miembros del conjunto.", "SREM etiquetas:1001 moroso", "set", 2, -1, true),
        new("SMEMBERS", "Sets", "SMEMBERS clave", "Todos los miembros (en orden cualquiera).", "SMEMBERS etiquetas:1001", "set", 1, 1, false),
        new("SISMEMBER", "Sets", "SISMEMBER clave miembro", "1 si el miembro está en el conjunto.", "SISMEMBER lista:negra 10.0.0.7", "set", 2, 2, false),
        new("SCARD", "Sets", "SCARD clave", "Cuántos miembros tiene.", "SCARD visitantes:hoy", "set", 1, 1, false),
        new("SINTER", "Sets", "SINTER clave [clave …]", "Miembros que están en TODOS los conjuntos (intersección).", "SINTER clientes:premium clientes:madrid", "set", 1, -1, false),
        new("SUNION", "Sets", "SUNION clave [clave …]", "Miembros que están en alguno (unión).", "SUNION visitantes:lunes visitantes:martes", "set", 1, -1, false),
        new("SDIFF", "Sets", "SDIFF clave [clave …]", "Miembros del primero que no están en los demás.", "SDIFF clientes:todos clientes:con_app", "set", 1, -1, false),
        new("SPOP", "Sets", "SPOP clave [n]", "Saca miembros al azar.", "SPOP sorteo:participantes", "set", 1, 2, true),
        new("SRANDMEMBER", "Sets", "SRANDMEMBER clave [n]", "Muestra miembros al azar sin sacarlos.", "SRANDMEMBER sorteo:participantes 3", "set", 1, 2, false),

        // ---------------- sorted sets ----------------
        new("ZADD", "Sorted sets", "ZADD clave [NX|XX] [GT|LT] [CH] [INCR] puntuación miembro [puntuación miembro …]", "Añade miembros con una puntuación: el conjunto queda ordenado por ella (rankings, prioridades).", "ZADD ranking:ahorro 5200 cliente:1001", "zset", 3, -1, true),
        new("ZRANGE", "Sorted sets", "ZRANGE clave inicio fin [REV] [WITHSCORES]", "Miembros por posición, de menor a mayor puntuación (REV = al revés).", "ZRANGE ranking:ahorro 0 2 REV WITHSCORES", "zset", 3, 7, false),
        new("ZREVRANGE", "Sorted sets", "ZREVRANGE clave inicio fin [WITHSCORES]", "Miembros de mayor a menor puntuación (el top).", "ZREVRANGE ranking:ahorro 0 9 WITHSCORES", "zset", 3, 4, false),
        new("ZRANGEBYSCORE", "Sorted sets", "ZRANGEBYSCORE clave mín máx [WITHSCORES] [LIMIT off n]", "Miembros con puntuación entre mín y máx (-inf/+inf, '(' = sin incluir).", "ZRANGEBYSCORE riesgo:clientes 70 +inf", "zset", 3, 7, false),
        new("ZSCORE", "Sorted sets", "ZSCORE clave miembro", "Puntuación de un miembro.", "ZSCORE ranking:ahorro cliente:1001", "zset", 2, 2, false),
        new("ZRANK", "Sorted sets", "ZRANK clave miembro", "Posición del miembro (0 = menor puntuación).", "ZRANK ranking:ahorro cliente:1001", "zset", 2, 3, false),
        new("ZREVRANK", "Sorted sets", "ZREVRANK clave miembro", "Posición contando desde la mayor puntuación (0 = primero del ranking).", "ZREVRANK ranking:ahorro cliente:1001", "zset", 2, 3, false),
        new("ZINCRBY", "Sorted sets", "ZINCRBY clave n miembro", "Suma n a la puntuación de un miembro.", "ZINCRBY ranking:ahorro 300 cliente:1001", "zset", 3, 3, true),
        new("ZREM", "Sorted sets", "ZREM clave miembro [miembro …]", "Quita miembros del ranking.", "ZREM ranking:ahorro cliente:1099", "zset", 2, -1, true),
        new("ZCARD", "Sorted sets", "ZCARD clave", "Número de miembros.", "ZCARD ranking:ahorro", "zset", 1, 1, false),
        new("ZCOUNT", "Sorted sets", "ZCOUNT clave mín máx", "Cuántos miembros tienen la puntuación entre mín y máx.", "ZCOUNT riesgo:clientes 70 100", "zset", 3, 3, false),

        // ---------------- streams ----------------
        new("XADD", "Streams", "XADD clave [MAXLEN n] *|id campo valor [campo valor …]", "Añade un evento al final del registro (stream). * = id automático con la hora.", "XADD movimientos * cuenta 101 importe -50", "stream", 4, -1, true),
        new("XRANGE", "Streams", "XRANGE clave inicio fin [COUNT n]", "Lee eventos entre dos ids (- = el primero, + = el último).", "XRANGE movimientos - + COUNT 10", "stream", 3, 5, false),
        new("XREVRANGE", "Streams", "XREVRANGE clave fin inicio [COUNT n]", "Igual que XRANGE pero del más reciente al más antiguo.", "XREVRANGE movimientos + - COUNT 5", "stream", 3, 5, false),
        new("XLEN", "Streams", "XLEN clave", "Número de eventos del stream.", "XLEN movimientos", "stream", 1, 1, false),
        new("XREAD", "Streams", "XREAD [COUNT n] STREAMS clave id", "Lee eventos posteriores a un id (para procesarlos en orden).", "XREAD COUNT 10 STREAMS movimientos 0", "stream", 3, -1, false),

        // ---------------- transacciones ----------------
        new("MULTI", "Transacciones", "MULTI", "Empieza un lote: los comandos siguientes se ponen en cola (QUEUED).", "MULTI", "", 0, 0, false),
        new("EXEC", "Transacciones", "EXEC", "Ejecuta todo el lote de golpe, sin que nadie se cuele en medio.", "EXEC", "", 0, 0, true),
        new("DISCARD", "Transacciones", "DISCARD", "Descarta el lote en cola.", "DISCARD", "", 0, 0, false),
        new("WATCH", "Transacciones", "WATCH clave [clave …]", "Vigila claves: si alguien las cambia antes de EXEC, el lote se cancela (bloqueo optimista).", "WATCH saldo:101", "", 1, -1, false),
        new("UNWATCH", "Transacciones", "UNWATCH", "Deja de vigilar las claves.", "UNWATCH", "", 0, 0, false),

        // ---------------- servidor ----------------
        new("PING", "Servidor", "PING [mensaje]", "Comprueba que el servidor responde (PONG).", "PING", "", 0, 1, false),
        new("ECHO", "Servidor", "ECHO mensaje", "Devuelve el mensaje.", "ECHO hola", "", 1, 1, false),
        new("SELECT", "Servidor", "SELECT número", "Cambia de base lógica (0-15). El juego usa la 1 para las misiones.", "SELECT 1", "", 1, 1, false),
        new("INFO", "Servidor", "INFO [sección]", "Estadísticas del servidor (memory, persistence, keyspace…).", "INFO keyspace", "", 0, 1, false),
        new("FLUSHDB", "Servidor", "FLUSHDB", "Borra TODAS las claves de la base lógica actual.", "FLUSHDB", "", 0, 1, true, "No tiene vuelta atrás. En producción suele estar deshabilitado."),
        new("TIME", "Servidor", "TIME", "Hora del servidor.", "TIME", "", 0, 0, false),
        new("SAVE", "Servidor", "SAVE", "Guarda una copia RDB en disco (bloquea mientras tanto).", "SAVE", "", 0, 0, false),
        new("BGSAVE", "Servidor", "BGSAVE", "Guarda la copia RDB en segundo plano.", "BGSAVE", "", 0, 1, false),
        new("CONFIG", "Servidor", "CONFIG GET|SET parámetro [valor]", "Lee o cambia la configuración (maxmemory, appendonly…).", "CONFIG GET maxmemory-policy", "", 2, 3, false),
        new("PUBLISH", "Servidor", "PUBLISH canal mensaje", "Envía un mensaje a quien esté suscrito al canal.", "PUBLISH alertas \"fraude:1003\"", "", 2, 2, false),
    };

    private static readonly Dictionary<string, ComandoRedis> PorNombre =
        Todos.GroupBy(c => c.Nombre).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    public static ComandoRedis? Buscar(string nombre) => PorNombre.TryGetValue(nombre, out var c) ? c : null;

    /// <summary>Palabras de opción que no son claves ni valores (para colorearlas).</summary>
    public static readonly HashSet<string> Opciones = new(StringComparer.OrdinalIgnoreCase)
    {
        "EX","PX","EXAT","PXAT","NX","XX","GT","LT","CH","INCR","GET","KEEPTTL","WITHSCORES","LIMIT","REV","BYSCORE","BYLEX","MATCH","COUNT","TYPE",
        "LEFT","RIGHT","MAXLEN","NOMKSTREAM","STREAMS","BLOCK","REPLACE","ENCODING","IDLETIME","FREQ","-inf","+inf","ASYNC","SYNC"
    };
}

/// <summary>Ficha de comando para el panel «COMANDOS REDIS» (se arrastra al editor; al tocarla se abre su guía).</summary>
public sealed class FichaComando
{
    public required ComandoRedis Comando { get; init; }
    /// <summary>El comando aparece en el ticket o en la solución de la misión: se resalta.</summary>
    public bool Relevante { get; init; }
    public string Etiqueta => Comando.Nombre;
    public string Tip => $"{Comando.Sintaxis}\n{Comando.Descripcion}";
}

public sealed record GrupoComandos(string Grupo, string Color, List<FichaComando> Comandos)
{
    public string Titulo => $"{Grupo.ToUpperInvariant()} · {Comandos.Count}";
    public bool TieneRelevantes => Comandos.Any(c => c.Relevante);
}

public static class PanelComandos
{
    public static string ColorGrupo(string g) => g switch
    {
        "Strings" => "#22D3EE", "Hashes" => "#A78BFA", "Listas" => "#34D399", "Sets" => "#FBBF24", "Sorted sets" => "#F472B6",
        "Streams" => "#60A5FA", "Caducidad" => "#FB923C", "Transacciones" => "#F87171", "Servidor" => "#94A3B8", _ => "#E2E8F0"
    };

    /// <summary>Grupos de comandos; los que usa la misión van primero y resaltados.</summary>
    public static List<GrupoComandos> Crear(string textoMision)
    {
        var palabras = new HashSet<string>(
            System.Text.RegularExpressions.Regex.Matches(textoMision ?? "", "[A-Za-z]+").Select(m => m.Value.ToUpperInvariant()));
        // solo cuentan como "de la misión" si aparecen en MAYÚSCULAS en el texto (SET, TYPE…), no la palabra «set» en una frase
        var mayus = new HashSet<string>(System.Text.RegularExpressions.Regex.Matches(textoMision ?? "", "\\b[A-Z]{3,}\\b").Select(m => m.Value));
        return CatalogoRedis.Grupos
            .Select(g => new GrupoComandos(g, ColorGrupo(g), CatalogoRedis.Todos.Where(c => c.Grupo == g)
                .Select(c => new FichaComando { Comando = c, Relevante = mayus.Contains(c.Nombre) && palabras.Contains(c.Nombre) })
                .OrderByDescending(f => f.Relevante).ToList()))
            .Where(g => g.Comandos.Count > 0)
            .OrderByDescending(g => g.TieneRelevantes)
            .ToList();
    }
}
