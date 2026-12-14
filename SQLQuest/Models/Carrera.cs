// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;

namespace SQLQuest.Models;

/// <summary>Definición de una etapa de la carrera.</summary>
public sealed record EtapaInfo(string Clave, string Nombre, string Icono, string Color, string Descripcion);

/// <summary>
/// Reglas de progresión de la carrera DBA:
/// SQLite → PostgreSQL → Redis → MySQL → Scripting (4 sub-etapas).
/// Hay dos tipos de XP que nunca se suman para desbloquear (ver <see cref="Recompensas"/>):
/// - XP de CAMPAÑA (pestaña Campaña y retos) abre ETAPAS: una etapa se abre al completar las misiones
///   principales de la anterior, al completar TODOS los retos de la anterior o al reunir la XP de campaña
///   necesaria (<see cref="XpParaEtapa"/>).
/// - XP de ENTRENAMIENTO (pestañas Estudiante y Empresarial) de un ámbito abre los RETOS (desafíos) de ese
///   ámbito (<see cref="UmbralRetos"/>). Ámbito = la etapa, o "scripting:N" para cada sub-etapa de Scripting.
/// - Modo debug (beta, en Entorno): todo abierto para probar.
/// - Campaña: tutoriales en orden, luego principales en orden.
/// - Estudiante y Empresarial: la misma secuencia; avanzar en cualquier pestaña abre la siguiente.
/// - Los retos no van en orden: se abren todos a la vez al llegar al umbral de su ámbito.
/// SQLite reparte sus misiones así: Campaña = principales del Banco plug-and-play, Estudiante/Empresarial =
/// misiones clásicas (huecos / consola libre) y Retos = los contratos aleatorios del Banco.
/// </summary>
public static class Carrera
{
    public static readonly IReadOnlyList<EtapaInfo> Etapas = new[]
    {
        new EtapaInfo("sqlite", "SQLite", "🗃", "#38BDF8",
            "Fundamentos: SQL, diseño, transacciones y la campaña Banco plug-and-play. Base de archivo local, sin servidor."),
        new EtapaInfo("postgres", "PostgreSQL", "🐘", "#60A5FA",
            "Servidor real en contenedor: psql, esquemas, JSONB, PL/pgSQL, RLS, particiones, backups con pg_dump y recuperación de caídas."),
        new EtapaInfo("redis", "Redis", "🟥", "#F87171",
            "Memoria compartida del banco: caché, sesiones, colas, rankings, límites de peticiones, locks y persistencia."),
        new EtapaInfo("mysql", "MySQL", "🐬", "#FBBF24",
            "La fintech adquirida: InnoDB, JSON, procedimientos, eventos, usuarios, mysqldump y recuperación."),
        new EtapaInfo("scripting", "Scripting · Nexo", "⌨", "#A78BFA",
            "Programación con bases de datos en el lenguaje Nexo: scripts, apps con Forja, ORM, Redis y la web de BANCOMAX en producción, con git, despliegues e incidentes."),
    };

    public static readonly string[] NombresSubetapa =
    {
        "",
        "1 · Scripts y memoria persistente",
        "2 · Apps de escritorio y framework Forja",
        "3 · ORM, web con Redis y el proyecto BANCOMAX",
        "4 · Ingeniero de software: la web en producción"
    };

    public static EtapaInfo Info(string clave) => Etapas.FirstOrDefault(e => e.Clave == clave) ?? Etapas[0];

    public static int Indice(string clave)
    {
        for (var i = 0; i < Etapas.Count; i++) if (Etapas[i].Clave == clave) return i;
        return 0;
    }

    /// <summary>¿Completó el jugador la etapa? (solo cuenta la campaña: el entrenamiento nunca abre etapas)</summary>
    public static bool EtapaCompletada(string clave, MissionBank banco, PlayerProfile perfil)
    {
        if (clave == "sqlite")
            return banco.CierresEtapaSqlite().Any(perfil.NivelesCompletados.Contains);
        var principales = banco.DeEtapa(clave).Where(m => !m.EsDesafio).ToList();
        return principales.Count > 0 && principales.All(m => perfil.NivelesCompletados.Contains(m.Id));
    }

    /// <summary>Retos (desafíos) de una etapa; en SQLite son los contratos aleatorios del Banco.</summary>
    public static List<Mission> Desafios(string clave, MissionBank banco) => clave == "sqlite"
        ? banco.BancoContratos()
        : banco.DeEtapa(clave).Where(m => m.EsDesafio).ToList();

    /// <summary>¿Completó TODOS los retos de la etapa (en Scripting, los de todas sus sub-etapas)?</summary>
    public static bool DesafiosCompletados(string clave, MissionBank banco, PlayerProfile perfil)
    {
        var retos = Desafios(clave, banco);
        return retos.Count > 0 && retos.All(m => perfil.NivelesCompletados.Contains(m.Id));
    }

    /// <summary>¿Está abierta la etapa?</summary>
    public static bool EtapaDesbloqueada(string clave, MissionBank banco, PlayerProfile perfil)
    {
        var i = Indice(clave);
        if (i == 0 || perfil.ModoDebug) return true;
        if (perfil.EtapasDesbloqueadasManual.Contains(clave)) return true;
        var anterior = Etapas[i - 1].Clave;
        if (EtapaCompletada(anterior, banco, perfil)) return true;
        // completar todos los retos de la etapa anterior también la abre, aunque falte XP de campaña
        if (DesafiosCompletados(anterior, banco, perfil)) return true;
        return perfil.XpCampana >= XpParaEtapa(clave, banco);
    }

    /// <summary>Porcentaje de la experiencia de las etapas anteriores que abre la siguiente.</summary>
    public const double FraccionXpEtapa = 0.6;

    /// <summary>
    /// XP de CAMPAÑA con la que se abre una etapa aunque no se haya terminado la anterior: el 60 % de la XP de las
    /// misiones de campaña de todas las etapas anteriores (redondeado a 100). Se recalcula con el contenido instalado.
    /// </summary>
    public static int XpParaEtapa(string clave, MissionBank banco)
    {
        var i = Indice(clave);
        if (i == 0) return 0;
        var total = 0;
        for (var k = 0; k < i; k++) total += XpPrincipales(Etapas[k].Clave, banco);
        return (int)(Math.Round(total * FraccionXpEtapa / 100.0) * 100);
    }

    /// <summary>XP de las misiones de campaña de una etapa (SQLite: las principales del Banco).</summary>
    private static int XpPrincipales(string clave, MissionBank banco) =>
        MisionesCampana(clave, banco).Sum(m => m.XpRecompensa);

    /// <summary>Texto para una etapa cerrada: qué falta para abrirla.</summary>
    public static string ComoSeAbre(string clave, MissionBank banco, PlayerProfile perfil)
    {
        var i = Indice(clave);
        if (i == 0) return "";
        var xp = XpParaEtapa(clave, banco);
        var anterior = Etapas[i - 1].Nombre;
        return $"🔒 Etapa bloqueada: completa la campaña de {anterior}, todos sus retos o reúne {xp} XP de campaña " +
               $"(tienes {perfil.XpCampana}, te faltan {Math.Max(0, xp - perfil.XpCampana)}). " +
               "La XP de entrenamiento (Estudiante y Empresarial) no abre etapas: abre los retos.";
    }

    /// <summary>
    /// Progreso de una etapa en el mapa: misiones de CAMPAÑA completadas / total (sin retos ni entrenamiento).
    /// En SQLite la campaña son las principales del Banco plug-and-play (22), no las clásicas.
    /// </summary>
    public static (int Hechas, int Total) Progreso(string clave, MissionBank banco, PlayerProfile perfil)
    {
        var lista = MisionesCampana(clave, banco);
        return (lista.Count(m => perfil.NivelesCompletados.Contains(m.Id)), lista.Count);
    }

    // ───────── pestañas: qué misiones hay en cada una ─────────

    /// <summary>Misiones de la pestaña Campaña (SQLite: principales del Banco; resto: tutoriales y principales).</summary>
    public static List<Mission> MisionesCampana(string clave, MissionBank banco) => clave == "sqlite"
        ? banco.BancoPrincipales()
        : banco.DeEtapa(clave).Where(m => !m.EsDesafio).ToList();

    /// <summary>Misiones de las pestañas Estudiante y Empresarial (SQLite: las clásicas; resto: las mismas de la campaña).</summary>
    public static List<Mission> MisionesEntrenamiento(string clave, MissionBank banco) => clave == "sqlite"
        ? banco.DeModo(ModoJuego.Guiado)
        : MisionesCampana(clave, banco);

    /// <summary>Misiones de una pestaña ("campana", "estudiante", "empresa", "desafios") de la pantalla de inicio.</summary>
    public static List<Mission> MisionesPestana(string clave, string pestana, MissionBank banco) =>
        Contextos.DePestana(pestana) switch
        {
            ContextoJuego.Desafio => Desafios(clave, banco),
            ContextoJuego.Estudiante or ContextoJuego.Empresa => MisionesEntrenamiento(clave, banco),
            _ => MisionesCampana(clave, banco)
        };

    // ───────── ámbitos de entrenamiento y umbral de los retos ─────────

    /// <summary>
    /// Ámbito de la XP de entrenamiento de una misión: "sqlite" (clásicas y Banco), la etapa ("postgres"…)
    /// o "scripting:N" en las sub-etapas de Scripting.
    /// </summary>
    public static string Ambito(Mission m)
    {
        if (m.EsDeRed) return "scripting:4";   // retos de red: viven en la sub-etapa 4
        if (!m.EsDeEtapa) return "sqlite";
        return m.EsScripting && m.Subetapa > 0 ? $"scripting:{m.Subetapa}" : m.Etapa;
    }

    /// <summary>Nombre legible de un ámbito: "PostgreSQL", "Scripting · sub-etapa 3"…</summary>
    public static string NombreAmbito(string ambito)
    {
        var partes = ambito.Split(':');
        var nombre = Info(partes[0]).Nombre;
        return partes.Length > 1 ? $"{nombre} · sub-etapa {partes[1]}" : nombre;
    }

    /// <summary>Misiones principales (sin tutoriales ni retos) que dan XP de entrenamiento en un ámbito.</summary>
    public static List<Mission> PrincipalesAmbito(string ambito, MissionBank banco)
    {
        var partes = ambito.Split(':');
        var etapa = partes[0];
        var sub = partes.Length > 1 && int.TryParse(partes[1], out var n) ? n : 0;
        return MisionesEntrenamiento(etapa, banco)
            .Where(m => m.TipoMision == "principal" && (sub == 0 || m.Subetapa == sub))
            .ToList();
    }

    /// <summary>Fracción de la XP de entrenamiento de un ámbito que abre sus retos.</summary>
    public const double FraccionRetos = 0.5;

    /// <summary>
    /// XP de entrenamiento que abre los retos de un ámbito: el 50 % de la suma de <c>xp_recompensa</c> de sus misiones
    /// principales (sin tutoriales ni retos), redondeado a 10. Es lo que da UNO de los dos modos de entrenamiento
    /// jugado entero, así que terminar más o menos la mitad de Estudiante o de Empresarial abre los retos
    /// (en Nexo, Estudiante da la mitad de XP: ahí hace falta terminarlo casi todo o combinar los dos modos).
    /// </summary>
    public static int UmbralRetos(string ambito, MissionBank banco)
    {
        var total = PrincipalesAmbito(ambito, banco).Sum(m => m.XpRecompensa);
        return (int)(Math.Round(total * FraccionRetos / 10.0, MidpointRounding.AwayFromZero) * 10);
    }

    /// <summary>¿Llegó el jugador al umbral de retos del ámbito?</summary>
    public static bool RetosAbiertos(string ambito, MissionBank banco, PlayerProfile perfil) =>
        perfil.XpEntrenamientoDe(ambito) >= UmbralRetos(ambito, banco);

    /// <summary>Texto para un reto cerrado: cuánta XP de entrenamiento falta.</summary>
    public static string ComoSeAbreReto(Mission m, MissionBank banco, PlayerProfile perfil)
    {
        var ambito = Ambito(m);
        var umbral = UmbralRetos(ambito, banco);
        var tienes = perfil.XpEntrenamientoDe(ambito);
        return $"🔒 Reto bloqueado: gana {umbral} XP de entrenamiento en {NombreAmbito(ambito)} (tienes {tienes}). " +
               "Juega Estudiante o Empresarial.";
    }

    // ───────── misiones ─────────

    /// <summary>¿Es un reto? (desafío de etapa o contrato aleatorio del Banco)</summary>
    public static bool EsReto(Mission m) => m.EsDesafio || (m.Campana == "banco" && m.Aleatoria);

    /// <summary>¿Completó la misión en ese contexto? (campaña y retos: NivelesCompletados; entrenamiento: su modo)</summary>
    public static bool Completada(Mission m, ContextoJuego contexto, PlayerProfile perfil) =>
        contexto.EsEntrenamiento() && !EsReto(m)
            ? perfil.CompletadaEnEntrenamiento(contexto, m.Id)
            : perfil.NivelesCompletados.Contains(m.Id);

    /// <summary>
    /// ¿Puede jugarse la misión desde esa pestaña?
    /// - Retos: etapa abierta y umbral de XP de entrenamiento de su ámbito alcanzado (no van en orden).
    /// - Campaña: en orden, contando solo lo completado en la campaña.
    /// - Estudiante / Empresarial: en orden, pero vale lo completado en cualquier pestaña (avanzar en la campaña
    ///   también abre el entrenamiento y al revés; el entrenamiento solo abre retos, no etapas).
    /// </summary>
    public static bool MisionDesbloqueada(Mission m, MissionBank banco, PlayerProfile perfil,
        ContextoJuego contexto = ContextoJuego.Campana)
    {
        if (perfil.ModoDebug) return true;
        if (m.EsDeRed) return RedRetos.MisionAbierta(m, banco, perfil);   // mapa de red: sus propias reglas
        var etapa = m.EsDeEtapa ? m.Etapa : "sqlite";
        if (!EtapaDesbloqueada(etapa, banco, perfil)) return false;
        if (EsReto(m))
            return perfil.NivelesCompletados.Contains(m.Id) || RetosAbiertos(Ambito(m), banco, perfil);

        if (!contexto.EsEntrenamiento())
        {
            if (perfil.NivelesCompletados.Contains(m.Id)) return true;
            var campana = MisionesCampana(etapa, banco);
            var i = campana.FindIndex(x => x.Id == m.Id);
            return i <= 0 || perfil.NivelesCompletados.Contains(campana[i - 1].Id);
        }

        if (perfil.CompletadaEnAlgunModo(m.Id)) return true;
        // perfiles antiguos: la campaña clásica guardaba hasta dónde había llegado
        if (m.Campana == "clasico" && m.Id <= perfil.NivelDesbloqueado) return true;
        var secuencia = MisionesEntrenamiento(etapa, banco);
        var idx = secuencia.FindIndex(x => x.Id == m.Id);
        return idx <= 0 || perfil.CompletadaEnAlgunModo(secuencia[idx - 1].Id);
    }

    /// <summary>Número de misiones de etapa completadas (para estadísticas).</summary>
    public static int MisionesDeEtapaCompletadas(MissionBank banco, PlayerProfile perfil) =>
        banco.Misiones.Count(m => m.EsDeEtapa && perfil.NivelesCompletados.Contains(m.Id));
}
