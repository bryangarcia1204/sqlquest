// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SQLQuest.Models;

namespace SQLQuest.Services.Oficina;

/// <summary>
/// Lo que explica el director de la sucursal BANCOMAX al empezar cada misión: el encargo,
/// la lección del día (sacada de la clase de la misión) y cómo verá el jugador trabajar a la oficina.
/// </summary>
public static class DirectorSucursal
{
    public static List<string> Discurso(Mission m, bool conexionManual, string comandoConexion, bool primeraVez)
    {
        var frases = new List<string>();
        // primera misión de una etapa (o de las sub-etapas 3 y 4 de Scripting): se presenta el jefe del departamento
        // y, al terminar de hablar, la pantalla abre su tutorial (TutorialesEtapa)
        var primeraDeEtapa = TutorialesEtapa.ClaveSiPrimera(m);
        if (primeraDeEtapa is not null)
        {
            frases.AddRange(TutorialesEtapa.Jefe(primeraDeEtapa).Presentacion);
            frases.Add("Cuando termine de hablar te enseño la pantalla paso a paso. Puedes volver a verlo cuando quieras.");
        }
        else if (primeraVez && m.Etapa == "redis")
        {
            frases.Add("Alto, identificación… ¡ah, eres tú! Soy la jefa de la cámara acorazada de BANCOMAX. Aquí abajo no hay archivadores: cada CLAVE de Redis es una caja de seguridad con su etiqueta de tipo, y mis guardias solo abren las cajas que tú ordenes.");
            frases.Add("A la izquierda tienes el apartado «⌨ COMANDOS REDIS» con todos los comandos por grupos: arrástralos al editor o tócalos y verás su guía a la derecha. El editor te avisa con una línea ondulada si te equivocas, y Tab completa lo que estés escribiendo.");
        }
        else if (primeraVez && m.EsScripting)
        {
            frases.Add("¡Bienvenido al centro de desarrollo de BANCOMAX! Soy el jefe de desarrollo. Cada rack de servidores es una TABLA de banco.db y mis programadores ejecutan, una a una, las consultas que lance tu programa Nexo.");
            frases.Add("El editor es como el de un IDE de verdad: colorea cada variable según su tipo, subraya con ~~~ los errores (rojo), avisos (amarillo) y sugerencias, y si ves texto gris difuminado pulsa Tab para aceptarlo.");
        }
        else if (primeraVez)
        {
            frases.Add("¡Bienvenido a BANCOMAX! Soy el director de esta sucursal. Aquí atrás está el back-office: cada archivador es una TABLA del banco y cada ficha de papel es una FILA con los datos de un cliente, una cuenta o un movimiento.");
            frases.Add("Mis empleados no saben lo que hacer hasta que tú se lo ordenas en SQL. Escribe en el editor (Ctrl+Enter) o directamente en la terminal y verás cómo van a los archivadores, filtran fichas, destruyen las que sobran y llevan el informe a la ventanilla.");
        }

        if (m.Etapa == "redis")
            frases.Add("Hoy trabajamos en la cámara acorazada: la caché Redis del banco. Cada CLAVE es una caja con su etiqueta de color según el tipo (string, hash, list, set, zset o stream) y sus elementos son las fichas de dentro.");
        else if (m.EsScripting)
            frases.Add("Hoy eres programador del banco. Tu programa Nexo habla con la base banco.db: cuando lo ejecutes (F5), mis programadores repetirán en el centro de desarrollo cada sentencia SQL que haya lanzado tu código, para que veas qué hace de verdad.");

        frases.Add($"Misión de hoy: «{m.Titulo}».");
        foreach (var trozo in Trozos(Limpiar(m.Historia), 230).Take(2)) frases.Add(trozo);

        var leccion = Leccion(m);
        if (leccion.Length > 0) frases.Add("La lección de hoy: " + leccion);
        if (m.Conceptos.Count > 0) frases.Add("Vas a practicar: " + string.Join(", ", m.Conceptos.Take(5)) + ". Si te atascas, la pestaña «Clase» y la ayuda de la derecha lo explican con ejemplos.");

        var consejo = m.Etapa == "redis"
            ? ComoLoVerasRedis(m.Solucion + " " + string.Join(" ", m.SolucionConsola))
            : ComoLoVeras(m.Solucion + " " + string.Join(" ", m.SolucionConsola));
        if (consejo.Length > 0) frases.Add(consejo);

        if (conexionManual)
            frases.Add($"Hoy no te doy la sesión abierta: en un banco de verdad el DBA se conecta él mismo. Escribe en la terminal  {comandoConexion}  y después ya podrás trabajar.");

        frases.Add(m.Objetivos.Count == 1
            ? "Tienes un objetivo en el panel de objetivos de la izquierda; el ticket con la historia está a la derecha. Se marca solo cuando lo cumples. ¡A trabajar!"
            : $"Tienes {m.Objetivos.Count} objetivos en el panel de la izquierda; el ticket con la historia está a la derecha. Se marcan solos cuando los cumples. ¡A trabajar!");
        return frases;
    }

    /// <summary>Cómo se verá la sentencia principal de la misión en la oficina.</summary>
    private static string ComoLoVeras(string solucion)
    {
        var s = solucion.ToUpperInvariant();
        var partes = new List<string>();
        if (Regex.IsMatch(s, @"\bCREATE\s+TABLE\b")) partes.Add("con CREATE TABLE llega un archivador nuevo a la planta");
        if (Regex.IsMatch(s, @"\bINSERT\b")) partes.Add("con INSERT entran fichas nuevas por la mensajería y se archivan");
        if (Regex.IsMatch(s, @"\bUPDATE\b")) partes.Add("con UPDATE un empleado saca las fichas, las corrige con el sello en la mesa y las devuelve");
        if (Regex.IsMatch(s, @"\bDELETE\b")) partes.Add("con DELETE las fichas acaban en la trituradora: ¡cuidado con olvidar el WHERE!");
        if (Regex.IsMatch(s, @"\bJOIN\b")) partes.Add("con JOIN varios empleados traen fichas de distintos archivadores y las emparejan en la mesa");
        if (Regex.IsMatch(s, @"\bWHERE\b") && !Regex.IsMatch(s, @"\bDELETE\b")) partes.Add("el WHERE decide qué fichas siguen y cuáles van a la trituradora");
        if (Regex.IsMatch(s, @"\bGROUP\s+BY\b|\bCOUNT\s*\(|\bSUM\s*\(")) partes.Add("con GROUP BY y COUNT/SUM los empleados agrupan fichas y las resumen");
        if (Regex.IsMatch(s, @"\bSELECT\b")) partes.Add("el resultado de cada SELECT llega a la ventanilla de informes");
        if (Regex.IsMatch(s, @"\b(BEGIN|COMMIT|ROLLBACK)\b")) partes.Add("BEGIN, COMMIT y ROLLBACK protegen el dinero: o se hace todo o no se hace nada");
        if (partes.Count == 0) return "";
        var texto = string.Join("; ", partes.Take(3));
        return "Fíjate en la oficina: " + char.ToLowerInvariant(texto[0]) + texto[1..] + ".";
    }

    /// <summary>Cómo se verán los comandos Redis de la misión en la cámara de cajas de seguridad.</summary>
    private static string ComoLoVerasRedis(string solucion)
    {
        var s = " " + solucion.ToUpperInvariant() + " ";
        bool Tiene(params string[] cmds) => cmds.Any(c => Regex.IsMatch(s, $@"(^|[\s;]){c}\s"));
        var partes = new List<string>();
        if (Tiene("SET", "MSET", "INCR", "INCRBY", "DECR", "APPEND")) partes.Add("con SET o INCR un guardia escribe la ficha de una caja string (si la caja no existe, aparece una nueva)");
        if (Tiene("GET", "MGET", "HGET", "HGETALL", "LRANGE", "SMEMBERS", "ZRANGE", "ZREVRANGE")) partes.Add("con GET, HGET, LRANGE o ZRANGE los guardias abren la caja y llevan la respuesta a la ventanilla de entrega");
        if (Tiene("HSET", "HINCRBY", "HDEL")) partes.Add("un hash es una caja con fichas campo → valor: HSET las escribe y las sella si ya existían");
        if (Tiene("LPUSH", "RPUSH", "LPOP", "RPOP")) partes.Add("en una list las fichas entran y salen por los extremos con PUSH y POP");
        if (Tiene("SADD", "SREM", "SISMEMBER")) partes.Add("un set no admite fichas repetidas: SADD de un miembro que ya está no cambia nada");
        if (Tiene("ZADD", "ZINCRBY")) partes.Add("un zset ordena sus fichas por puntuación: es el ranking del banco");
        if (Tiene("DEL", "UNLINK")) partes.Add("con DEL la caja entera acaba en el horno de expiración");
        if (Tiene("EXPIRE", "SETEX", "PEXPIRE")) partes.Add("EXPIRE pone un reloj de arena a la caja: cuando llega a cero, va sola al horno de expiración");
        if (Tiene("MULTI", "EXEC")) partes.Add("entre MULTI y EXEC los comandos esperan en cola y se ejecutan todos juntos");
        if (partes.Count == 0) return "";
        var texto = string.Join("; ", partes.Take(3));
        return "Fíjate en la cámara: " + char.ToLowerInvariant(texto[0]) + texto[1..] + ".";
    }

    /// <summary>Primer párrafo explicativo de la clase de la misión (sin títulos, tablas ni código).</summary>
    private static string Leccion(Mission m)
    {
        var contenido = m.Clase?.Contenido;
        if (string.IsNullOrWhiteSpace(contenido))
        {
            try { contenido = BaseConocimiento.ClasePorDefecto(m).Contenido; }
            catch { contenido = ""; }
        }
        if (string.IsNullOrWhiteSpace(contenido)) return "";
        var enCodigo = false;
        var parrafo = new List<string>();
        foreach (var bruta in contenido.Replace("\r", "").Split('\n'))
        {
            var l = bruta.Trim();
            if (l.StartsWith("```")) { enCodigo = !enCodigo; if (parrafo.Count > 0) break; continue; }
            if (enCodigo) continue;
            if (l.Length == 0) { if (parrafo.Count > 0) break; continue; }
            if (l.StartsWith('#') || l.StartsWith('|') || l.StartsWith('>') || l.StartsWith("---")) { if (parrafo.Count > 0) break; continue; }
            parrafo.Add(l.TrimStart('-', '*', ' '));
        }
        var texto = Limpiar(string.Join(" ", parrafo));
        return Trozos(texto, 260).FirstOrDefault() ?? "";
    }

    private static string Limpiar(string t) =>
        Regex.Replace(t.Replace("**", "").Replace("`", "«", StringComparison.Ordinal).Replace("«", "", StringComparison.Ordinal), @"\s+", " ").Trim();

    /// <summary>Corta el texto en frases completas de como mucho <paramref name="max"/> caracteres.</summary>
    private static IEnumerable<string> Trozos(string texto, int max)
    {
        if (string.IsNullOrWhiteSpace(texto)) yield break;
        var frases = Regex.Split(texto, @"(?<=[\.\!\?…])\s+");
        var actual = "";
        foreach (var f in frases)
        {
            if (actual.Length > 0 && actual.Length + f.Length + 1 > max)
            {
                yield return actual;
                actual = "";
            }
            actual = actual.Length == 0 ? f : actual + " " + f;
            if (actual.Length > max * 1.4)
            {
                yield return actual[..(max - 1)] + "…";
                actual = "";
            }
        }
        if (actual.Length > 0) yield return actual;
    }
}
