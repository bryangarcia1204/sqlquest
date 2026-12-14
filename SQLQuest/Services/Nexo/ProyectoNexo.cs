// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using SQLQuest.Models;
using SQLQuest.Services.Sandbox;

namespace SQLQuest.Services.Nexo;

/// <summary>
/// Prepara el proyecto de una misión de Scripting según el motor:
/// sub-etapas 1-2 → SQLite (banco.db); desde la sub-etapa 3 → PostgreSQL o MySQL (a elección del jugador),
/// con una base propia por misión en los contenedores del juego y la URL guardada en <c>.env</c>.
/// Desde la sub-etapa 4 el .env trae también REDIS_URL (Redis real del juego).
/// Lo usan el IDE y el verificador, así que lo que se juega es lo que se comprueba.
/// </summary>
public static class ProyectoNexo
{
    public const string Sqlite = "sqlite";
    public const string Postgres = "postgres";
    public const string MySql = "mysql";

    /// <summary>Motor de la base de la misión: "sqlite" o el preferido del jugador (postgres por defecto) desde la sub-etapa 3.</summary>
    public static string Motor(Mission m, string? preferido) =>
        m.EsScripting && m.Subetapa >= 3 && !EsTopologia(m) && m.MotorNexo != Sqlite ? (preferido == MySql ? MySql : Postgres) : Sqlite;

    /// <summary>Misiones de réplicas / failover / reporting: simulan varios servidores con archivos SQLite separados.</summary>
    public static bool EsTopologia(Mission m) => m.Conexiones.Count > 0;

    public static bool UsaServidor(Mission m, string? preferido) => Motor(m, preferido) != Sqlite;
    /// <summary>Redis real (REDIS_URL en el .env): sub-etapa 4, o la misión que presenta Redis y las que lo usan en su código.</summary>
    public static bool UsaRedisReal(Mission m) => m.EsScripting && (m.Subetapa >= 4 || m.Desbloquea.Contains("redis")
        || m.Archivos.Values.Concat(m.SolucionArchivos.Values).Any(v => v.Contains("redis.conectar", StringComparison.Ordinal)));

    public static string NombreBd(Mission m) => $"nexo_m{m.Id}";

    /// <summary>URL de conexión (la que va en DB_URL del .env): siempre con el usuario sin privilegios de Nexo.</summary>
    public static string Url(Mission m, string motor) => motor switch
    {
        Postgres => $"postgres://{SandboxManager.UsuarioNexo}:{SandboxManager.Clave}@{SandboxManager.Host}:{SandboxManager.Postgres.PuertoHost}/{NombreBd(m)}",
        MySql => $"mysql://{SandboxManager.UsuarioNexo}:{SandboxManager.Clave}@{SandboxManager.Host}:{SandboxManager.MySql.PuertoHost}/{NombreBd(m)}",
        _ => "sqlite://banco.db"
    };

    /// <summary>
    /// Proyectos guardados por la 6.4.0 y anteriores: su .env (y el código de las misiones que
    /// empiezan con el secreto escrito a mano) llevan la URL del administrador, que Nexo ya no admite.
    /// Se cambia por la del usuario de Nexo. Devuelve cuántos archivos se tocaron.
    /// </summary>
    public static int MigrarUrlsAntiguas(string raiz)
    {
        if (!Directory.Exists(raiz)) return 0;
        var nuevo = $"{SandboxManager.UsuarioNexo}:{SandboxManager.Clave}@";
        const string vieja = CredencialesServidores.ClaveHeredada;   // la 6.4 y anteriores solo conocían esta
        var antiguas = new[]
        {
            ($"postgres://{SandboxManager.Usuario}:{vieja}@", $"postgres://{nuevo}"),
            ($"postgresql://{SandboxManager.Usuario}:{vieja}@", $"postgresql://{nuevo}"),
            ($"mysql://root:{vieja}@", $"mysql://{nuevo}"),
        };
        var tocados = 0;
        foreach (var ruta in Directory.EnumerateFiles(raiz, "*", SearchOption.AllDirectories))
        {
            var nombre = Path.GetFileName(ruta);
            if (!(nombre.StartsWith(".env") || nombre.EndsWith(".nx"))) continue;
            try
            {
                if (new FileInfo(ruta).Length > 1_000_000) continue;
                var texto = File.ReadAllText(ruta);
                var cambiado = texto;
                foreach (var (viejo, bueno) in antiguas) cambiado = cambiado.Replace(viejo, bueno);
                if (cambiado == texto) continue;
                File.WriteAllText(ruta, cambiado);
                tocados++;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return tocados;
    }

    public static string UrlRedis =>$"redis://{SandboxManager.Host}:{SandboxManager.Redis.PuertoHost}/2";

    // =====================================================================
    //  Archivos
    // =====================================================================

    /// <summary>Archivos del proyecto (iniciales o de la solución) ya adaptados al motor, con .env, .env.ejemplo y .gitignore.</summary>
    public static Dictionary<string, string> Archivos(Mission m, string motor, bool solucion)
    {
        var d = new Dictionary<string, string>(m.Archivos);
        if (m.ArchivosPorMotor.TryGetValue(motor, out var am)) foreach (var (k, v) in am) d[k] = v;
        if (solucion)
        {
            foreach (var (k, v) in m.SolucionArchivos) d[k] = v;
            if (m.SolucionArchivosPorMotor.TryGetValue(motor, out var sm)) foreach (var (k, v) in sm) d[k] = v;
        }
        // {{DB_URL}} / {{REDIS_URL}}: misiones que, a propósito, empiezan con el secreto escrito en el código
        foreach (var k in d.Keys.ToList())
            if (d[k].Contains("{{"))
                d[k] = d[k].Replace("{{DB_URL}}", Url(m, motor)).Replace("{{REDIS_URL}}", UrlRedis);
        if (motor == Sqlite && m.Subetapa < 3) return d;

        // sqlite://banco.db → la URL del .env
        foreach (var k in d.Keys.Where(k => k.EndsWith(".nx")).ToList())
            d[k] = UsarEntorno(d[k]);

        if (!d.ContainsKey(".env")) d[".env"] = Env(m, motor, true);
        if (!d.ContainsKey(".env.ejemplo")) d[".env.ejemplo"] = Env(m, motor, false);
        if (!d.ContainsKey(".gitignore")) d[".gitignore"] = "# Nunca subas secretos al repositorio\n.env\n*.db\nbackups/\nlogs/\n";
        return d;
    }

    /// <summary>Contenido del .env (con valores reales) o del .env.ejemplo (sin secretos, para el repositorio).</summary>
    public static string Env(Mission m, string motor, bool real)
    {
        var sb = new StringBuilder();
        sb.AppendLine(real
            ? "# .env · configuración y SECRETOS de este proyecto. No lo subas nunca al repositorio (.gitignore lo excluye)."
            : "# .env.ejemplo · copia este archivo a .env y pon los valores reales. Este sí se sube al repositorio: sin secretos.");
        sb.AppendLine($"APP_ENTORNO={(real ? "desarrollo" : "desarrollo")}");
        sb.AppendLine($"DB_MOTOR={motor}");
        sb.AppendLine($"DB_URL={(real ? Url(m, motor) : motor switch { Postgres => "postgres://usuario:CAMBIAME@127.0.0.1:5432/base", MySql => "mysql://usuario:CAMBIAME@127.0.0.1:3306/base", _ => "sqlite://banco.db" })}");
        if (UsaRedisReal(m)) sb.AppendLine($"REDIS_URL={(real ? UrlRedis : "redis://127.0.0.1:6379/0")}");
        sb.AppendLine($"APP_CLAVE_SECRETA={(real ? "bx_" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("bancomax-" + m.Id)))[..24].ToLowerInvariant() : "pon-aqui-una-clave-larga-y-aleatoria")}");
        return sb.ToString();
    }

    private static readonly Regex LiteralSqlite = new("\"sqlite://banco\\.db\"", RegexOptions.Compiled);
    private static readonly Regex RedisConectar = new(@"redis\.conectar\(\s*\)", RegexOptions.Compiled);

    /// <summary>Sustituye la URL fija por entorno.requerir("DB_URL") y añade «use entorno;» si hace falta.</summary>
    public static string UsarEntorno(string codigo)
    {
        var nuevo = LiteralSqlite.Replace(codigo, "entorno.requerir(\"DB_URL\")");
        nuevo = RedisConectar.Replace(nuevo, "redis.conectar(entorno.obtener(\"REDIS_URL\"))");
        if (nuevo == codigo || Regex.IsMatch(nuevo, @"^\s*use\s+entorno\s*;", RegexOptions.Multiline)) return nuevo;
        // «use entorno;» junto a los demás use (o al principio)
        var lineas = nuevo.Split('\n').ToList();
        var ultimoUse = lineas.FindLastIndex(l => l.TrimStart().StartsWith("use "));
        var donde = ultimoUse >= 0 ? ultimoUse + 1 : lineas.TakeWhile(l => l.TrimStart().StartsWith("//") || l.TrimStart().StartsWith('#')).Count();
        lineas.Insert(donde, "use entorno;");
        return string.Join('\n', lineas);
    }

    /// <summary>Permisos de la misión con «entorno» añadido cuando el proyecto usa .env.</summary>
    public static HashSet<string>? Permitidos(Mission m, string motor)
    {
        if (m.Permitidos.Count == 0) return null;
        var h = new HashSet<string>(m.Permitidos, StringComparer.OrdinalIgnoreCase);
        if (m.Subetapa >= 3) h.Add("entorno");
        return h;
    }

    // =====================================================================
    //  Base de datos de la misión
    // =====================================================================

    /// <summary>
    /// Deja la base de la misión en su estado inicial: SQLite → recrea banco.db; PostgreSQL/MySQL → borra y crea
    /// la base nexo_m{id} en el contenedor y ejecuta el setup traducido al dialecto.
    /// </summary>
    public static void PrepararBd(Mission m, string motor, string raiz)
    {
        if (motor == Sqlite)
        {
            var ruta = Path.Combine(raiz, "banco.db");
            try { if (File.Exists(ruta)) File.Delete(ruta); } catch { /* se recrea encima */ }
            if (string.IsNullOrWhiteSpace(m.SetupSql)) return;
            using var motorSqlite = new MotorSql(ruta);
            motorSqlite.EjecutarSetup(m.SetupSql);
            return;
        }
        var nombre = NombreBd(m);
        // DROP ... WITH (FORCE) mata las conexiones abiertas: que nadie reutilice una muerta del pool
        try { Npgsql.NpgsqlConnection.ClearAllPools(); } catch { }
        try { MySqlConnector.MySqlConnection.ClearAllPools(); } catch { }
        if (motor == Postgres)
        {
            using (var admin = new MotorPostgres(SandboxManager.ConexionPostgres() ?? throw new InvalidOperationException("PostgreSQL no está disponible: arranca los contenedores en Entorno.")))
            {
                admin.EjecutarSetup($"DROP DATABASE IF EXISTS {nombre} WITH (FORCE)");
                admin.EjecutarSetup($"CREATE DATABASE {nombre}");
            }
            Npgsql.NpgsqlConnection.ClearAllPools();
            using var bd = new MotorPostgres(SandboxManager.ConexionPostgres(baseDatos: nombre)!);
            // 0/1 en columnas BOOLEAN (como en SQLite): se admite el entero en esta base de práctica
            bd.EjecutarSetup("UPDATE pg_cast SET castcontext = 'i' WHERE castsource = 'int4'::regtype AND casttarget = 'bool'::regtype");
            // ROUND(x, 2) sobre DOUBLE PRECISION (en PostgreSQL solo existe para NUMERIC)
            bd.EjecutarSetup("CREATE OR REPLACE FUNCTION round(double precision, integer) RETURNS numeric AS 'SELECT round($1::numeric, $2)' LANGUAGE sql IMMUTABLE");
            if (!string.IsNullOrWhiteSpace(m.SetupSql))
            {
                bd.EjecutarSetup(TraductorSql.Traducir(m.SetupSql, Postgres));
                bd.EjecutarSetup(@"DO $$ DECLARE r record; BEGIN
                    FOR r IN SELECT c.table_name, c.column_name, pg_get_serial_sequence(quote_ident(c.table_name), c.column_name) AS s
                             FROM information_schema.columns c WHERE c.table_schema = 'public' AND c.column_default LIKE 'nextval%' LOOP
                        EXECUTE format('SELECT setval(%L, COALESCE((SELECT MAX(%I) FROM %I), 0) + 1, false)', r.s, r.column_name, r.table_name);
                    END LOOP; END $$");
            }
            EntregarANexoPostgres(bd, nombre);
        }
        else
        {
            using (var admin = new MotorMySql(SandboxManager.ConexionMySql() ?? throw new InvalidOperationException("MySQL no está disponible: arranca los contenedores en Entorno.")))
            {
                admin.EjecutarSetup($"DROP DATABASE IF EXISTS {nombre}");
                admin.EjecutarSetup($"CREATE DATABASE {nombre} CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci");
                EntregarANexoMySql(admin, nombre);
            }
            if (string.IsNullOrWhiteSpace(m.SetupSql)) return;
            using var bd = new MotorMySql(SandboxManager.ConexionMySql(baseDatos: nombre)!);
            bd.EjecutarSetup(TraductorSql.Traducir(m.SetupSql, MySql));
        }
    }

    /// <summary>
    /// PostgreSQL: crea (si falta) el rol sin privilegios de Nexo y le traspasa todo lo que hay en la base
    /// (esquemas, tablas, vistas, secuencias, funciones y tipos), para que el programa del jugador pueda usar y
    /// alterar lo que creó el setup sin ser superusuario. La base en sí sigue siendo del administrador: un
    /// script no puede borrarla ni tocar las de otras misiones. Es idempotente: también migra las bases nexo_m*
    /// creadas por versiones anteriores, que eran del superusuario. <paramref name="bd"/> debe estar conectado
    /// a <paramref name="nombre"/> como administrador.
    /// </summary>
    private static void EntregarANexoPostgres(IMotorSql bd, string nombre)
    {
        const string u = SandboxManager.UsuarioNexo;
        bd.EjecutarSetup($$"""
            DO $rol$ BEGIN
              IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = '{{u}}') THEN
                CREATE ROLE {{u}} LOGIN PASSWORD '{{SandboxManager.Clave}}'
                  NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
              END IF;
            EXCEPTION WHEN duplicate_object THEN NULL;   -- otra ventana lo creó a la vez
            END $rol$
            """);
        // si ya existía (servidor de otra instalación) se queda con la contraseña de esta, la que lleva DB_URL
        bd.EjecutarSetup($"ALTER ROLE {u} PASSWORD '{SandboxManager.Clave}'");
        bd.EjecutarSetup($"GRANT CONNECT, CREATE, TEMPORARY ON DATABASE {nombre} TO {u}");
        bd.EjecutarSetup($$"""
            DO $trasp$ DECLARE r record; BEGIN
              FOR r IN SELECT n.nspname FROM pg_namespace n
                       WHERE n.nspname <> 'information_schema' AND n.nspname NOT LIKE 'pg\_%' LOOP
                EXECUTE format('ALTER SCHEMA %I OWNER TO {{u}}', r.nspname);
              END LOOP;
              -- tablas y vistas (sus secuencias SERIAL/IDENTITY, índices y triggers las siguen solas)
              FOR r IN SELECT c.oid::regclass AS o, c.relkind FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                       WHERE n.nspname <> 'information_schema' AND n.nspname NOT LIKE 'pg\_%'
                         AND c.relkind IN ('r', 'p', 'v', 'm', 'f') LOOP
                EXECUTE format(CASE r.relkind WHEN 'v' THEN 'ALTER VIEW %s OWNER TO {{u}}'
                                              WHEN 'm' THEN 'ALTER MATERIALIZED VIEW %s OWNER TO {{u}}'
                                              WHEN 'f' THEN 'ALTER FOREIGN TABLE %s OWNER TO {{u}}'
                                              ELSE 'ALTER TABLE %s OWNER TO {{u}}' END, r.o);
              END LOOP;
              -- secuencias sueltas (las de una columna ya cambiaron con su tabla y no admiten ALTER propio)
              FOR r IN SELECT c.oid::regclass AS o FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                       WHERE n.nspname <> 'information_schema' AND n.nspname NOT LIKE 'pg\_%' AND c.relkind = 'S'
                         AND NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid = 'pg_class'::regclass
                                         AND d.objid = c.oid AND d.deptype IN ('a', 'i')) LOOP
                EXECUTE format('ALTER SEQUENCE %s OWNER TO {{u}}', r.o);
              END LOOP;
              -- funciones (también la round(double, int) del juego): ninguna queda como SECURITY DEFINER de superusuario
              FOR r IN SELECT p.oid::regprocedure AS o FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
                       WHERE n.nspname <> 'information_schema' AND n.nspname NOT LIKE 'pg\_%' LOOP
                EXECUTE format('ALTER ROUTINE %s OWNER TO {{u}}', r.o);
              END LOOP;
              -- enums, dominios, rangos y tipos compuestos sueltos
              FOR r IN SELECT t.oid::regtype AS o FROM pg_type t JOIN pg_namespace n ON n.oid = t.typnamespace
                       WHERE n.nspname <> 'information_schema' AND n.nspname NOT LIKE 'pg\_%'
                         AND (t.typtype IN ('e', 'd', 'r')
                              OR (t.typtype = 'c' AND EXISTS (SELECT 1 FROM pg_class c WHERE c.oid = t.typrelid AND c.relkind = 'c'))) LOOP
                EXECUTE format('ALTER TYPE %s OWNER TO {{u}}', r.o);
              END LOOP;
            END $trasp$
            """);
    }

    /// <summary>MySQL: usuario sin privilegios globales (ni FILE ni SUPER) con permiso completo solo sobre esta base.</summary>
    private static void EntregarANexoMySql(IMotorSql admin, string nombre)
    {
        const string u = SandboxManager.UsuarioNexo;
        admin.EjecutarSetup($"CREATE USER IF NOT EXISTS '{u}'@'%' IDENTIFIED BY '{SandboxManager.Clave}'");
        admin.EjecutarSetup($"ALTER USER '{u}'@'%' IDENTIFIED BY '{SandboxManager.Clave}'"); // por si ya existía con otra
        admin.EjecutarSetup($"GRANT ALL PRIVILEGES ON `{nombre}`.* TO '{u}'@'%'");
    }

    /// <summary>
    /// Laboratorio: crea la base del proyecto en el servidor solo si todavía no existe (nunca la borra),
    /// para que lo que el jugador guardó siga ahí al volver o al cambiar de motor.
    /// </summary>
    public static void AsegurarBd(Mission m, string motor, string raiz)
    {
        if (motor == Sqlite) return;   // banco.db se crea al conectar
        var nombre = NombreBd(m);
        bool existe;
        if (motor == Postgres)
        {
            using (var admin = new MotorPostgres(SandboxManager.ConexionPostgres() ?? throw new InvalidOperationException("PostgreSQL no está disponible: arranca los contenedores en Entorno.")))
                existe = admin.Consultar($"SELECT 1 FROM pg_database WHERE datname = '{nombre}'") is { Filas.Count: > 0 };
            // base de una versión anterior (del superusuario): se entrega al usuario de Nexo sin tocar los datos
            if (existe)
            {
                using var bd = new MotorPostgres(SandboxManager.ConexionPostgres(baseDatos: nombre)!);
                EntregarANexoPostgres(bd, nombre);
            }
        }
        else
        {
            using var admin = new MotorMySql(SandboxManager.ConexionMySql() ?? throw new InvalidOperationException("MySQL no está disponible: arranca los contenedores en Entorno."));
            existe = admin.Consultar($"SHOW DATABASES LIKE '{nombre}'") is { Filas.Count: > 0 };
            if (existe) EntregarANexoMySql(admin, nombre);
        }
        if (!existe) PrepararBd(m, motor, raiz);
    }

    /// <summary>Borra la base del proyecto en el servidor (laboratorio: empezar de cero).</summary>
    public static void BorrarBd(Mission m, string motor)
    {
        var nombre = NombreBd(m);
        try { Npgsql.NpgsqlConnection.ClearAllPools(); } catch { }
        try { MySqlConnector.MySqlConnection.ClearAllPools(); } catch { }
        if (motor == Postgres && SandboxManager.ConexionPostgres() is { } cp)
        {
            using var admin = new MotorPostgres(cp);
            admin.EjecutarSetup($"DROP DATABASE IF EXISTS {nombre} WITH (FORCE)");
        }
        else if (motor == MySql && SandboxManager.ConexionMySql() is { } cm)
        {
            using var admin = new MotorMySql(cm);
            admin.EjecutarSetup($"DROP DATABASE IF EXISTS {nombre}");
        }
    }

    /// <summary>Abre la base de la misión (para comprobar objetivos, el explorador y la oficina). null si no existe.</summary>
    public static IMotorSql? AbrirBd(Mission m, string motor, string raiz)
    {
        try
        {
            return motor switch
            {
                Postgres => new MotorPostgres(SandboxManager.ConexionPostgres(baseDatos: NombreBd(m))!),
                MySql => new MotorMySql(SandboxManager.ConexionMySql(baseDatos: NombreBd(m))!),
                _ => File.Exists(Path.Combine(raiz, "banco.db")) ? new MotorSql(Path.Combine(raiz, "banco.db"), true) : null
            };
        }
        catch { return null; }
    }

    /// <summary>CheckSql del objetivo para el motor (el alternativo escrito a mano o el traducido).</summary>
    public static string CheckSql(MissionObjective o, string motor) => motor switch
    {
        Postgres when o.CheckSqlPostgres.Length > 0 => o.CheckSqlPostgres,
        MySql when o.CheckSqlMysql.Length > 0 => o.CheckSqlMysql,
        Sqlite => o.CheckSql,
        _ => TraductorSql.Traducir(o.CheckSql, motor)
    };

    /// <summary>Objetivos que aplican a este motor.</summary>
    public static bool Aplica(MissionObjective o, string motor) => o.SoloMotor.Length == 0 || o.SoloMotor == motor;

    /// <summary>Compara resultados aceptando las formas de cada motor (true/t/1, 5.0/5, fechas…).</summary>
    public static bool Coincide(ResultadoConsulta? r, List<List<string>> esperadas, bool ordenExacto)
    {
        if (MotorSql.Coincide(r, esperadas, ordenExacto)) return true;
        if (r is null) return false;
        static string N(string? v)
        {
            if (v is null) return "";
            var t = v.Trim();
            if (t.Equals("true", StringComparison.OrdinalIgnoreCase) || t == "t") return "1";
            if (t.Equals("false", StringComparison.OrdinalIgnoreCase) || t == "f") return "0";
            if (decimal.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d))
                return d.ToString("0.############", System.Globalization.CultureInfo.InvariantCulture);
            return t;
        }
        var obt = r.Filas.Select(f => f.Select(N).ToList()).ToList();
        var esp = esperadas.Select(f => f.Select(N).ToList()).ToList();
        if (obt.Count != esp.Count) return false;
        if (!ordenExacto)
        {
            obt = obt.OrderBy(f => string.Join("\u0001", f), StringComparer.Ordinal).ToList();
            esp = esp.OrderBy(f => string.Join("\u0001", f), StringComparer.Ordinal).ToList();
        }
        for (var i = 0; i < obt.Count; i++)
            if (!obt[i].SequenceEqual(esp[i])) return false;
        return true;
    }
}

/// <summary>
/// Traduce el SQL de preparación/comprobación escrito para SQLite a PostgreSQL o MySQL (lo justo para las misiones:
/// claves autoincrementales, tipos, booleanos, fechas, INSERT OR IGNORE, comillas…).
/// </summary>
public static class TraductorSql
{
    private static readonly RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.Compiled;

    /// <summary>Lo mismo para el SQL que lanza el programa Nexo del jugador (sin cambios de sesión).</summary>
    public static string TraducirEjecucion(string sql, Dialecto d) =>
        d == Dialecto.Sqlite ? sql : Traducir(sql, d == Dialecto.Mysql ? ProyectoNexo.MySql : ProyectoNexo.Postgres, true);

    private static readonly Regex CrearTabla = new(@"(CREATE\s+TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?[`""]?\w+[`""]?\s*)\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>MySQL: «col TIPO … REFERENCES t(c) [ON …]» → columna sin REFERENCES + «FOREIGN KEY (col) REFERENCES t(c) [ON …]».</summary>
    private static string ForaneasEnLinea(string sql)
    {
        var sb = new StringBuilder();
        var pos = 0;
        foreach (Match m in CrearTabla.Matches(sql))
        {
            if (m.Index < pos) continue;
            var abre = m.Index + m.Length - 1;
            // cierre del paréntesis del cuerpo (respetando comillas y paréntesis anidados)
            int prof = 0, i = abre, cierre = -1; char? q = null;
            for (; i < sql.Length; i++)
            {
                var c = sql[i];
                if (q is not null) { if (c == q) q = null; continue; }
                if (c is '\'' or '"' or '`') { q = c; continue; }
                if (c == '(') prof++;
                else if (c == ')' && --prof == 0) { cierre = i; break; }
            }
            if (cierre < 0) break;
            var cuerpo = sql[(abre + 1)..cierre];
            // trocear por comas de primer nivel
            var partes = new List<string>(); var ini = 0; prof = 0; q = null;
            for (var j = 0; j < cuerpo.Length; j++)
            {
                var c = cuerpo[j];
                if (q is not null) { if (c == q) q = null; continue; }
                if (c is '\'' or '"' or '`') { q = c; continue; }
                if (c == '(') prof++; else if (c == ')') prof--;
                else if (c == ',' && prof == 0) { partes.Add(cuerpo[ini..j]); ini = j + 1; }
            }
            partes.Add(cuerpo[ini..]);
            var fks = new List<string>();
            for (var k = 0; k < partes.Count; k++)
            {
                var pz = partes[k];
                if (Regex.IsMatch(pz, @"^\s*(FOREIGN|CONSTRAINT|PRIMARY|UNIQUE|CHECK|KEY|INDEX)\b", RegexOptions.IgnoreCase)) continue;
                var r = Regex.Match(pz, @"^(\s*[`""]?(\w+)[`""]?\s.*?)\s+REFERENCES\s+([`""]?\w+[`""]?)\s*(\([^)]*\))?(.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (!r.Success) continue;
                partes[k] = r.Groups[1].Value;
                var acciones = Regex.Match(r.Groups[5].Value, @"(ON\s+(DELETE|UPDATE)\s+(CASCADE|RESTRICT|SET\s+NULL|SET\s+DEFAULT|NO\s+ACTION)\s*)+", RegexOptions.IgnoreCase).Value;
                var resto = acciones.Length > 0 ? r.Groups[5].Value.Replace(acciones, " ") : r.Groups[5].Value;
                partes[k] += resto.TrimEnd();
                fks.Add($" FOREIGN KEY ({r.Groups[2].Value}) REFERENCES {r.Groups[3].Value}{(r.Groups[4].Success && r.Groups[4].Length > 0 ? r.Groups[4].Value : "(id)")} {acciones}".TrimEnd());
            }
            sb.Append(sql, pos, abre + 1 - pos);
            sb.Append(string.Join(",", partes.Concat(fks)));
            pos = cierre;
        }
        sb.Append(sql, pos, sql.Length - pos);
        return sb.ToString();
    }

    public static string Traducir(string sql, string motor, bool enEjecucion = false)
    {
        if (string.IsNullOrWhiteSpace(sql) || motor == ProyectoNexo.Sqlite) return sql;
        var pg = motor == ProyectoNexo.Postgres;
        var s = sql;
        // 1) funciones que llevan textos como argumento: se traducen antes de proteger los literales
        // fechas: datetime('2025-04-01', '+' || i || ' hours')
        s = Regex.Replace(s, @"datetime\(\s*'([^']+)'\s*,\s*'\+'\s*\|\|\s*(\w+)\s*\|\|\s*'\s*(hour|day|minute|second)s?'\s*\)", m => pg
            ? $"to_char(TIMESTAMP '{m.Groups[1].Value}' + {m.Groups[2].Value} * INTERVAL '1 {m.Groups[3].Value}', 'YYYY-MM-DD HH24:MI:SS')"
            : $"DATE_FORMAT(DATE_ADD('{m.Groups[1].Value}', INTERVAL {m.Groups[2].Value} {m.Groups[3].Value.ToUpperInvariant()}), '%Y-%m-%d %H:%i:%s')", O);
        // fechas
        s = Regex.Replace(s, @"datetime\(\s*'now'\s*\)", "CURRENT_TIMESTAMP", O);
        s = Regex.Replace(s, @"date\(\s*'now'\s*\)", "CURRENT_DATE", O);
        if (pg) s = Regex.Replace(s, @"\bGROUP_CONCAT\s*\(\s*([^,()]+?)\s*,\s*('[^']*')\s*\)", "STRING_AGG(($1)::text, $2)", O);
        if (pg) s = Regex.Replace(s, @"\bGROUP_CONCAT\s*\(\s*([^,()]+?)\s*\)", "STRING_AGG(($1)::text, ',')", O);
        // 2) el resto de reglas no debe tocar los textos entre comillas: 'Cuenta REAL' no es un tipo de columna
        var literales = new List<string>();
        s = Regex.Replace(s, @"'(?:[^']|'')*'", m => { literales.Add(m.Value); return "\u0001" + (literales.Count - 1) + "\u0001"; });
        // fuera los PRAGMA de SQLite
        s = Regex.Replace(s, @"PRAGMA[^;]*;", "", O);
        // claves autoincrementales
        s = Regex.Replace(s, @"\bINTEGER\s+PRIMARY\s+KEY\s+AUTOINCREMENT\b", pg ? "SERIAL PRIMARY KEY" : "INT AUTO_INCREMENT PRIMARY KEY", O);
        s = Regex.Replace(s, @"\bINTEGER\s+PRIMARY\s+KEY\b", pg ? "SERIAL PRIMARY KEY" : "INT AUTO_INCREMENT PRIMARY KEY", O);
        s = Regex.Replace(s, @"\bAUTOINCREMENT\b", pg ? "" : "AUTO_INCREMENT", O);
        // tipos
        s = Regex.Replace(s, @"\bREAL\b", pg ? "DOUBLE PRECISION" : "DOUBLE", O);
        s = Regex.Replace(s, @"\bBLOB\b", pg ? "BYTEA" : "LONGBLOB", O);
        s = Regex.Replace(s, @"\bDATETIME\b(?!\s*\()", pg ? "TIMESTAMP" : "DATETIME", O);
        s = Regex.Replace(s, @"\bTEXT(\s+(?:NOT\s+NULL\s+)?DEFAULT\s+)(?:\(\s*CURRENT_TIMESTAMP\s*\)|CURRENT_TIMESTAMP)", "TIMESTAMP$1CURRENT_TIMESTAMP", O);
        // booleanos por defecto
        if (pg)
        {
            s = Regex.Replace(s, @"(\bBOOLEAN\b[^,()]*?\bDEFAULT\s+)0\b", "$1FALSE", O);
            s = Regex.Replace(s, @"(\bBOOLEAN\b[^,()]*?\bDEFAULT\s+)1\b", "$1TRUE", O);
        }
        // INSERT OR IGNORE / REPLACE
        if (pg)
        {
            s = Regex.Replace(s, @"INSERT\s+OR\s+IGNORE\s+INTO\s+([^;]+?)(;|$)", "INSERT INTO $1 ON CONFLICT DO NOTHING$2", O | RegexOptions.Singleline);
        }
        else
        {
            s = Regex.Replace(s, @"INSERT\s+OR\s+IGNORE\s+INTO", "INSERT IGNORE INTO", O);
            // WITH … INSERT INTO t (…) SELECT  →  INSERT INTO t (…) WITH … SELECT (MySQL solo admite esta forma)
            s = Regex.Replace(s, @"(WITH\s+(?:RECURSIVE\s+)?[^;]*?\))\s*(INSERT\s+INTO\s+[`""]?\w+[`""]?\s*\([^)]*\))\s*(?=SELECT\b)", "$2 $1 ", O | RegexOptions.Singleline);
            // ON CONFLICT (col) DO UPDATE SET x = excluded.x  →  ON DUPLICATE KEY UPDATE x = VALUES(x)
            s = Regex.Replace(s, @"ON\s+CONFLICT\s*(\([^)]*\))?\s*DO\s+UPDATE\s+SET", "ON DUPLICATE KEY UPDATE", O);
            s = Regex.Replace(s, @"\bexcluded\.(\w+)", "VALUES($1)", O);
            // INSERT … ON CONFLICT DO NOTHING  →  INSERT IGNORE …
            s = Regex.Replace(s, @"INSERT\s+INTO([^;]*?)\s+ON\s+CONFLICT\s*(\([^)]*\))?\s*DO\s+NOTHING", "INSERT IGNORE INTO$1", O | RegexOptions.Singleline);
            s = Regex.Replace(s, @"INSERT\s+OR\s+REPLACE\s+INTO", "REPLACE INTO", O);
        }
        // funciones
        s = Regex.Replace(s, @"\bIFNULL\s*\(", "COALESCE(", O);
        if (!pg)
        {
            // MySQL: TEXT no puede ser UNIQUE/PRIMARY KEY ni tener índice sin longitud → VARCHAR(255) salvo textos largos
            s = Regex.Replace(s, @"\b(CREATE|ALTER)\s+TABLE\b[^;]*", ddl => Regex.Replace(ddl.Value, @"(\b[a-z_][a-z0-9_]*\s+)TEXT\b", m =>
            {
                var col = m.Groups[1].Value.Trim().ToLowerInvariant();
                if (col is "add" or "column" or "modify") return m.Value;
                var largo = Regex.IsMatch(col, "json|datos|contenido|detalle|cuerpo|payload|descripcion|texto|mensaje|nota|log|sql|html|plantilla");
                return m.Groups[1].Value + (largo ? "TEXT" : "VARCHAR(255)");
            }, O), O);
            // MySQL ignora «col INT REFERENCES t(id)» en línea: se pasa a FOREIGN KEY de tabla, que sí se respeta
            s = ForaneasEnLinea(s);
            // "identificador" → `identificador` (sin ANSI_QUOTES las comillas dobles son texto)
            s = Regex.Replace(s, "\"([A-Za-z_][A-Za-z0-9_]*)\"(?=\\s*(\\(|,|\\.|\\)|\\s+(INTEGER|INT|TEXT|VARCHAR|REAL|DOUBLE|NUMERIC|BOOLEAN)))", "`$1`");
            // || de concatenación → CONCAT no es trivial; en MySQL activamos PIPES_AS_CONCAT para esta sesión
            if (!enEjecucion && s.Contains("||")) s = "SET SESSION sql_mode = CONCAT(@@sql_mode, ',PIPES_AS_CONCAT');\n" + s;
        }
        return Regex.Replace(s, "\u0001(\\d+)\u0001", m => literales[int.Parse(m.Groups[1].Value)]);
    }
}
