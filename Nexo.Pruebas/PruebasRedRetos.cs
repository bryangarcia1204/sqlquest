// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Models;

namespace NexoPruebas;

/// <summary>Mapa de red de retos (sub-etapa 4): estructura de los servidores y reglas de conexión. Perfiles en memoria.</summary>
public static partial class Pruebas
{
    private static void RedRetosPruebas()
    {
        var banco = MissionBank.Cargar();
        Seccion("Mapa de red de retos");
        var servidores = RedRetos.Servidores;
        var primero = servidores.Where(s => s.Padre is null).ToList();
        Check("15 servidores: 5 alrededor de tu PC y 2 colgando de cada uno",
            servidores.Count == 15 && primero.Count == 5 && primero.All(p => servidores.Count(s => s.Padre == p.Id) == 2),
            $"{servidores.Count} servidores, {primero.Count} en el primer anillo");
        var red = banco.Misiones.Where(m => m.EsDeRed).ToList();
        Check("150 misiones de red, ~10 por servidor y todas cargadas", red.Count == 150
            && servidores.All(s => s.Misiones.Count == 10 && RedRetos.MisionesDe(s, banco).Count == 10), $"{red.Count} misiones");
        Check("cada misión apunta a su servidor y lleva su propio proyecto",
            servidores.All(s => RedRetos.MisionesDe(s, banco).All(m => m.ServidorRed == s.Id && m.Proyecto == "red-" + s.Id && m.Campana == "red")));
        Check("la dificultad crece dentro de cada servidor (★ al principio, ★★★★★ en el desafío)",
            servidores.All(s => RedRetos.MisionesDe(s, banco) is var ms && ms[0].Dificultad <= ms[^1].Dificultad && ms[^1].Dificultad == 5 && ms[^1].EsDesafio));
        Check("los retos de red no se mezclan con la campaña de Scripting", banco.DeEtapa("scripting").All(m => !m.EsDeRed));
        Check("su XP cuenta en la sub-etapa 4", Carrera.Ambito(red[0]) == "scripting:4");
        Check("ninguna misión de red se ha descartado al cargar", !banco.Avisos.Any(a => a.Contains("70") || a.Contains("red-")), string.Join(" | ", banco.Avisos));

        var nuevo = new PlayerProfile();
        Check("perfil nuevo: el mapa no se ve y nada está conectado",
            !RedRetos.Visible(banco, nuevo) && servidores.All(s => !RedRetos.Conectado(s, banco, nuevo)) && !Carrera.MisionDesbloqueada(red[0], banco, nuevo));

        // perfil que ya ha jugado la sub-etapa 4
        var s4 = banco.DeEtapa("scripting").First(m => m.Subetapa == 4 && !m.EsDesafio);
        var perfil = new PlayerProfile();
        perfil.NivelesCompletados.Add(s4.Id);
        var lumen = RedRetos.Servidor("lumen")!;
        var anfora = RedRetos.Servidor("anfora")!;
        var ml = RedRetos.MisionesDe(lumen, banco);
        Check("en la sub-etapa 4 aparece el mapa con el primer anillo conectado y el segundo en rojo",
            RedRetos.Visible(banco, perfil) && primero.All(s => RedRetos.Conectado(s, banco, perfil)) && !RedRetos.Conectado(anfora, banco, perfil));
        Check("dentro de un servidor se abre la primera misión y las demás van en orden",
            Carrera.MisionDesbloqueada(ml[0], banco, perfil) && !Carrera.MisionDesbloqueada(ml[1], banco, perfil));
        perfil.NivelesCompletados.Add(ml[0].Id);
        Check("completar una abre la siguiente", Carrera.MisionDesbloqueada(ml[1], banco, perfil) && !Carrera.MisionDesbloqueada(ml[2], banco, perfil));
        foreach (var m in ml.Take(RedRetos.ParaAbrirHijos - 1)) perfil.NivelesCompletados.Add(m.Id);
        Check($"con {RedRetos.ParaAbrirHijos - 1} misiones el enlace hijo sigue rojo", !RedRetos.Conectado(anfora, banco, perfil));
        perfil.NivelesCompletados.Add(ml[RedRetos.ParaAbrirHijos - 1].Id);
        Check($"con {RedRetos.ParaAbrirHijos} misiones del padre se conectan sus dos hijos (y solo los suyos)",
            RedRetos.Conectado(anfora, banco, perfil) && RedRetos.Conectado(RedRetos.Servidor("prisma")!, banco, perfil)
            && !RedRetos.Conectado(RedRetos.Servidor("rumbo")!, banco, perfil));
        Check("la primera misión del hijo ya se puede jugar", Carrera.MisionDesbloqueada(RedRetos.MisionesDe(anfora, banco)[0], banco, perfil));
    }
}
