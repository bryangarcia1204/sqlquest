// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Models;

namespace NexoPruebas;

/// <summary>
/// Pruebas de la progresión con dos XP: campaña (abre etapas) y entrenamiento por ámbito (abre retos).
/// Solo usan perfiles en memoria (new PlayerProfile / DesdeJson): nunca se llama a Cargar ni a Guardar.
/// </summary>
public static partial class Pruebas
{
    private static void Progresion()
    {
        var banco = MissionBank.Cargar();

        Seccion("Progresión: XP de campaña y XP de entrenamiento");
        var perfil = new PlayerProfile();
        var pg = banco.DeEtapa("postgres");
        var m = pg.First(x => x.TipoMision == "principal");
        var r1 = Recompensas.Aplicar(perfil, m, m.XpRecompensa, 1, ContextoJuego.Campana);
        Check("campaña: la XP va a XpCampana y la misión a NivelesCompletados",
            r1.PrimeraVez && perfil.XpCampana == m.XpRecompensa && perfil.XpEntrenamientoDe("postgres") == 0
            && perfil.NivelesCompletados.Contains(m.Id) && !r1.EsEntrenamiento);
        var r2 = Recompensas.Aplicar(perfil, m, m.XpRecompensa, 1, ContextoJuego.Estudiante);
        Check("Estudiante premia aparte la primera vez (XP de entrenamiento del ámbito)",
            r2.PrimeraVez && r2.Xp == m.XpRecompensa && perfil.XpEntrenamientoDe("postgres") == m.XpRecompensa
            && perfil.XpCampana == m.XpRecompensa && r2.Ambito == "postgres",
            $"campaña {perfil.XpCampana}, entrenamiento {perfil.XpEntrenamientoDe("postgres")}");
        var r3 = Recompensas.Aplicar(perfil, m, m.XpRecompensa, 1, ContextoJuego.Empresa);
        Check("Empresarial también premia su primera vez",
            r3.PrimeraVez && perfil.XpEntrenamientoDe("postgres") == 2 * m.XpRecompensa
            && perfil.CompletadasEntrenamiento.Contains($"estudiante:{m.Id}") && perfil.CompletadasEntrenamiento.Contains($"empresa:{m.Id}"));
        Check("XpTotal suma las dos (solo para el rango)", perfil.XpTotal == 3 * m.XpRecompensa);
        Check("los objetivos de la misión se cuentan una sola vez", perfil.ObjetivosCompletados == m.Objetivos.Count);
        var monedas = perfil.Monedas;
        var r4 = Recompensas.Aplicar(perfil, m, m.XpRecompensa, 1, ContextoJuego.Estudiante);
        var r5 = Recompensas.Aplicar(perfil, m, m.XpRecompensa, 1, ContextoJuego.Campana);
        Check("repetir en un modo ya premiado: 0 XP y solo monedas de repaso",
            !r4.PrimeraVez && r4.Xp == 0 && !r5.PrimeraVez && r5.Xp == 0
            && perfil.Monedas == monedas + 2 * Recompensas.MonedasRepeticion && perfil.XpTotal == 3 * m.XpRecompensa);
        Check("texto de la XP según su tipo",
            r1.TextoXp == $"+{m.XpRecompensa} XP de campaña" && r2.TextoXp == $"+{m.XpRecompensa} XP de entrenamiento (PostgreSQL)",
            r1.TextoXp + " | " + r2.TextoXp);
        var nexo = banco.DeEtapa("scripting").First(x => x.Subetapa == 3 && x.TipoMision == "principal");
        var rn = Recompensas.Aplicar(perfil, nexo, nexo.XpRecompensa / 2, 1, ContextoJuego.Estudiante);
        Check("Nexo Estudiante: media XP en el ámbito de su sub-etapa",
            rn.Ambito == "scripting:3" && perfil.XpEntrenamientoDe("scripting:3") == nexo.XpRecompensa / 2);

        Seccion("Progresión: el entrenamiento nunca abre etapas ni la campaña abre retos");
        var entrena = new PlayerProfile();
        foreach (var c in banco.DeModo(ModoJuego.Guiado))
        {
            Recompensas.Aplicar(entrena, c, c.XpRecompensa, 1, ContextoJuego.Estudiante);
            Recompensas.Aplicar(entrena, c, c.XpRecompensa, 1, ContextoJuego.Empresa);
        }
        entrena.XpEntrenamiento["sqlite"] = 1_000_000;
        Check("todas las clásicas (jefe 8 incluido) en entrenamiento no abren PostgreSQL",
            !Carrera.EtapaDesbloqueada("postgres", banco, entrena) && entrena.XpCampana == 0 && entrena.NivelesCompletados.Count == 0);
        var contrato = banco.BancoContratos()[0];
        Check("…pero sí abren los contratos (retos) de SQLite", Carrera.MisionDesbloqueada(contrato, banco, entrena, ContextoJuego.Desafio));
        var campana = new PlayerProfile { XpCampana = 1_000_000 };
        var retoPg = pg.First(x => x.EsDesafio);
        Check("mucha XP de campaña abre PostgreSQL", Carrera.EtapaDesbloqueada("postgres", banco, campana));
        Check("la XP de campaña no abre los retos de PostgreSQL", !Carrera.MisionDesbloqueada(retoPg, banco, campana, ContextoJuego.Desafio));
        Check("ni los contratos de SQLite", !Carrera.MisionDesbloqueada(contrato, banco, campana, ContextoJuego.Desafio));

        Seccion("Progresión: umbral de los retos por ámbito");
        var umbralPg = Carrera.UmbralRetos("postgres", banco);
        var sumaPg = pg.Where(x => x.TipoMision == "principal").Sum(x => x.XpRecompensa);
        Check($"umbral PostgreSQL = 50 % de sus principales redondeado a 10 ({umbralPg})",
            umbralPg > 0 && umbralPg % 10 == 0 && Math.Abs(umbralPg - sumaPg / 2.0) <= 5);
        var abierto = new PlayerProfile { XpCampana = 1_000_000 };
        abierto.XpEntrenamiento["postgres"] = umbralPg - 1;
        Check("un punto por debajo del umbral: reto cerrado", !Carrera.MisionDesbloqueada(retoPg, banco, abierto, ContextoJuego.Desafio));
        Check("el texto del reto cerrado dice cuánto falta",
            Carrera.ComoSeAbreReto(retoPg, banco, abierto).Contains($"gana {umbralPg} XP de entrenamiento en PostgreSQL"),
            Carrera.ComoSeAbreReto(retoPg, banco, abierto));
        abierto.XpEntrenamiento["postgres"] = umbralPg;
        Check("en el umbral: todos los retos de PostgreSQL abiertos y sin orden",
            pg.Where(x => x.EsDesafio).All(x => Carrera.MisionDesbloqueada(x, banco, abierto, ContextoJuego.Desafio)));
        var cerrada = new PlayerProfile();
        cerrada.XpEntrenamiento["postgres"] = 1_000_000;
        Check("con la etapa cerrada, el reto sigue cerrado aunque sobre XP de entrenamiento",
            !Carrera.MisionDesbloqueada(retoPg, banco, cerrada, ContextoJuego.Desafio));
        var script = new PlayerProfile();
        script.EtapasDesbloqueadasManual.Add("scripting");
        var reto1 = banco.DeEtapa("scripting").First(x => x.EsDesafio && x.Subetapa == 1);
        var reto2 = banco.DeEtapa("scripting").First(x => x.EsDesafio && x.Subetapa == 2);
        Check("ámbitos de Scripting por sub-etapa", Carrera.Ambito(reto1) == "scripting:1" && Carrera.Ambito(reto2) == "scripting:2"
            && Carrera.Ambito(contrato) == "sqlite" && Carrera.Ambito(banco.DeModo(ModoJuego.Guiado)[0]) == "sqlite");
        script.XpEntrenamiento["scripting:1"] = Carrera.UmbralRetos("scripting:1", banco);
        Check("Scripting: la XP de la sub-etapa 1 abre sus retos…", Carrera.MisionDesbloqueada(reto1, banco, script, ContextoJuego.Desafio));
        Check("…pero no los de la sub-etapa 2", !Carrera.MisionDesbloqueada(reto2, banco, script, ContextoJuego.Desafio));
        Check("cada sub-etapa tiene su umbral", Carrera.UmbralRetos("scripting:1", banco) != Carrera.UmbralRetos("scripting:4", banco)
            && Carrera.UmbralRetos("scripting:1", banco) > 0);

        Seccion("Progresión: los retos dan XP de campaña y completarlos todos abre la etapa siguiente");
        var retos = new PlayerProfile();
        Check("Redis cerrado al principio", !Carrera.EtapaDesbloqueada("redis", banco, retos));
        var rr = Recompensas.Aplicar(retos, retoPg, retoPg.XpRecompensa, 1, ContextoJuego.Estudiante);
        Check("un reto cuenta como campaña aunque se abra desde otra pestaña",
            rr.Contexto == ContextoJuego.Desafio && !rr.EsEntrenamiento && retos.NivelesCompletados.Contains(retoPg.Id)
            && retos.XpEntrenamientoDe("postgres") == 0);
        foreach (var d in pg.Where(x => x.EsDesafio)) Recompensas.Aplicar(retos, d, d.XpRecompensa, 1, ContextoJuego.Desafio);
        Check("todos los retos de PostgreSQL abren Redis sin la XP de campaña necesaria",
            Carrera.EtapaDesbloqueada("redis", banco, retos) && retos.XpCampana < Carrera.XpParaEtapa("redis", banco)
            && !Carrera.EtapaCompletada("postgres", banco, retos),
            $"XP campaña {retos.XpCampana} / {Carrera.XpParaEtapa("redis", banco)}");
        var contratos = new PlayerProfile();
        foreach (var c in banco.BancoContratos()) Recompensas.Aplicar(contratos, c, c.XpRecompensa, 1, ContextoJuego.Desafio);
        Check("los 12 contratos de SQLite abren PostgreSQL",
            Carrera.EtapaDesbloqueada("postgres", banco, contratos) && contratos.XpCampana < Carrera.XpParaEtapa("postgres", banco));

        Seccion("Progresión: migración de perfiles antiguos");
        const string viejo = """
            {"XpTotal": 817, "Monedas": 140, "NivelDesbloqueado": 9,
             "NivelesCompletados": [1, 2, 3, 4, 5, 6, 7, 8, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114],
             "EtapasDesbloqueadasManual": []}
            """;
        var antiguo = PlayerProfile.DesdeJson(viejo)!;
        Check("un perfil.json sin VersionProgreso se lee como versión 0", antiguo.VersionProgreso == 0);
        var migro = antiguo.Migrar();
        Check("migrar: toda la XP antigua pasa a campaña",
            migro && antiguo.XpCampana == 817 && antiguo.XpTotal == 817 && antiguo.XpEntrenamientoTotal == 0
            && antiguo.VersionProgreso == PlayerProfile.VersionActual);
        Check("migrar: las completadas se conservan como campaña y PostgreSQL sigue abierto",
            antiguo.NivelesCompletados.Count == 22 && Carrera.EtapaDesbloqueada("postgres", banco, antiguo));
        Check("migrar dos veces no cambia nada", !antiguo.Migrar() && antiguo.XpCampana == 817);
        // con la regla antigua 1800 XP abrían PostgreSQL; tras migrar debe seguir abierto
        var soloXp = PlayerProfile.DesdeJson("""{"XpTotal": 1800, "NivelesCompletados": []}""")!;
        soloXp.Migrar();
        Check("una etapa abierta solo por XP sigue abierta tras migrar", Carrera.EtapaDesbloqueada("postgres", banco, soloXp));
        var nuevo = new PlayerProfile();
        Check("un perfil nuevo nace en la versión actual y no se migra", nuevo.VersionProgreso == PlayerProfile.VersionActual && !nuevo.Migrar());
        var actual = PlayerProfile.DesdeJson("""{"VersionProgreso": 2, "XpTotal": 300, "XpCampana": 50, "XpEntrenamiento": {"sqlite": 250}}""")!;
        Check("un perfil ya migrado no se toca", !actual.Migrar() && actual.XpCampana == 50 && actual.XpEntrenamientoDe("sqlite") == 250);
        var ida = PlayerProfile.DesdeJson(System.Text.Json.JsonSerializer.Serialize(nuevo))!;
        Check("guardar y leer un perfil nuevo conserva la versión", ida.VersionProgreso == PlayerProfile.VersionActual);

        Seccion("Progresión: pestañas de la etapa SQLite");
        var tCamp = Carrera.MisionesPestana("sqlite", "campana", banco);
        var tEst = Carrera.MisionesPestana("sqlite", "estudiante", banco);
        var tEmp = Carrera.MisionesPestana("sqlite", "empresa", banco);
        var tRet = Carrera.MisionesPestana("sqlite", "desafios", banco);
        Check("Campaña = 22 principales del Banco", tCamp.Count == 22 && tCamp.All(x => x.Campana == "banco" && !x.Aleatoria));
        Check("Estudiante y Empresarial = las 14 clásicas",
            tEst.Count == 14 && tEst.All(x => x.Campana == "clasico") && tEmp.Select(x => x.Id).SequenceEqual(tEst.Select(x => x.Id)));
        Check("Retos = los 12 contratos aleatorios", tRet.Count == 12 && tRet.All(x => x.Campana == "banco" && x.Aleatoria));
        Check("pantalla de cada pestaña: Banco / huecos / consola / Banco",
            ContextoJuego.Campana.Modo(tCamp[0]) == ModoJuego.Banco && ContextoJuego.Estudiante.Modo(tEst[0]) == ModoJuego.Guiado
            && ContextoJuego.Empresa.Modo(tEmp[0]) == ModoJuego.Empresa && ContextoJuego.Desafio.Modo(tRet[0]) == ModoJuego.Banco);
        Check("progreso de SQLite en el mapa: 0/22 (campaña del Banco)", Carrera.Progreso("sqlite", banco, new PlayerProfile()) == (0, 22));
        Check("otras etapas: campaña sin retos y pestaña de retos",
            Carrera.MisionesPestana("postgres", "campana", banco).Count == pg.Count(x => !x.EsDesafio)
            && Carrera.MisionesPestana("postgres", "desafios", banco).Count == pg.Count(x => x.EsDesafio));
        var fresco = new PlayerProfile();
        Check("Estudiante: la primera clásica abierta y la segunda cerrada",
            Carrera.MisionDesbloqueada(tEst[0], banco, fresco, ContextoJuego.Estudiante) && !Carrera.MisionDesbloqueada(tEst[1], banco, fresco, ContextoJuego.Estudiante));
        Recompensas.Aplicar(fresco, tEst[0], tEst[0].XpRecompensa, 1, ContextoJuego.Empresa);
        Check("terminar la 1 en Empresarial abre la 2 en Estudiante, no la campaña del Banco",
            Carrera.MisionDesbloqueada(tEst[1], banco, fresco, ContextoJuego.Estudiante)
            && !Carrera.MisionDesbloqueada(tCamp[1], banco, fresco, ContextoJuego.Campana)
            && Carrera.Completada(tEst[0], ContextoJuego.Empresa, fresco) && !Carrera.Completada(tEst[0], ContextoJuego.Estudiante, fresco));
        Check("contexto deducido para sesiones antiguas",
            Contextos.Inferir(tEst[0], ModoJuego.Guiado) == ContextoJuego.Estudiante && Contextos.Inferir(tRet[0], ModoJuego.Banco) == ContextoJuego.Desafio
            && Contextos.Inferir(tCamp[0], ModoJuego.Banco) == ContextoJuego.Campana && Contextos.Inferir(retoPg, ModoJuego.Empresa) == ContextoJuego.Desafio);
    }
}
