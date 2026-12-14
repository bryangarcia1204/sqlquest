// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Models;
using SQLQuest.Services.Nexo;
using SQLQuest.Services.Nexo.Equipo;

namespace NexoPruebas;

/// <summary>Eventos en vivo: bots atacantes y caídas contra la producción simulada, y cómo se resuelven.</summary>
public static partial class Pruebas
{
    private static void EventosPruebas()
    {
        Seccion("Eventos en vivo: ataques y caídas en producción");
        if (!Activa("eventos") && !Activa("equipo")) return;

        var cat = GestorEventos.Catalogo;
        Check("eventos: catálogo con ids únicos, amenaza y dificultad de 1 a 5",
            cat.Count >= 7 && cat.Select(t => t.Id).Distinct().Count() == cat.Count && cat.All(t => t.Dificultad is >= 1 and <= 5 && t.Pasos.Count > 0)
            && cat.Select(t => t.Nivel).Distinct().Count() == 4, string.Join(", ", cat.Select(t => t.Id)));
        Check("eventos: hay ataques y caídas, y alguno se arregla con código", cat.Any(t => t.EsAtaque) && cat.Any(t => !t.EsAtaque) && cat.Any(t => t.PideCodigo));

        // ── cuándo pueden saltar ──
        var m = MisionEquipo();
        Check("eventos: misión con producción → sí", Entorno(Temp(), m).Eventos.Permitidos);
        Check("eventos: tutorial → no", !Entorno(Temp(), new Mission { TipoMision = "tutorial", Produccion = new ProduccionMision() }).Eventos.Permitidos);
        Check("eventos: misión que ya es un incidente → no", !Entorno(Temp(), new Mission { Produccion = new ProduccionMision(), Incidente = new IncidenteMision() }).Eventos.Permitidos);
        Check("eventos: sin producción → no", !Entorno(Temp(), new Mission()).Eventos.Permitidos);

        var raiz = ProyectoEquipo();
        var e = Entorno(raiz, m);
        e.Preparar();
        var ev = e.Eventos;
        Check("eventos: ninguno salta en el primer minuto de la misión", Enumerable.Range(0, 50).All(_ => ev.Tic().Count == 0) && ev.Activo is null);
        Check("eventos: simulacro sin argumentos lista los tipos", Texto(e.Ejecutar("simulacro")).Contains("botnet") && EntornoEquipo.EsOrden("simulacro disco") && EntornoEquipo.EsOrden("eventos"));
        Check("eventos: un simulacro que no existe se explica", Texto(e.Ejecutar("simulacro meteorito")).Contains("No hay ningún simulacro"));
        Check("eventos: sin POST /login no hay fuerza bruta", Texto(e.Ejecutar("simulacro fuerza-bruta")).Contains("no tiene sentido") && ev.Activo is null);

        // ── escáner: bloquear la IP ──
        Check("escaner: arranca", Texto(e.Ejecutar("simulacro escaner")).Contains("Simulacro en marcha") && ev.Activo is { Tipo.Id: "escaner" });
        var escaner = ev.Activo!;
        var lineas = ev.Tic();
        Check("escaner: el bot pide rutas típicas a producción y queda en los registros",
            lineas.Count == 1 && lineas[0].Contains(escaner.Ip) && Texto(e.Produccion.Logs(5)).Contains(escaner.Ip), string.Join(" | ", lineas));
        Check("escaner: no se puede lanzar otro mientras tanto", Texto(e.Ejecutar("simulacro proceso")).Contains("Ya hay un evento"));
        Check("escaner: eventos enseña los pasos pendientes", Texto(e.Ejecutar("eventos")).Contains("○ Localiza la IP del atacante"));
        Check("escaner: eventos pista da la IP en la segunda pista", ev.Pista() is { } p1 && ev.Pista() is { } p2 && !p1.Contains(escaner.Ip) && p2.Contains(escaner.Ip));
        e.Ejecutar($"firewall bloquear {escaner.Ip}");
        Check("escaner: bloquear la IP lo resuelve (y un simulacro no cuesta reputación)",
            ev.Activo is null && escaner.Resuelto && !escaner.Abandonado && escaner.Perdida == 0 && escaner.Premio == 0);

        // ── proceso colgado: reiniciar ──
        e.Ejecutar("simulacro proceso");
        var proceso = ev.Activo!;
        Check("proceso: producción se cae", !e.Produccion.EnLinea && Prod(e, "/").StartsWith("503"));
        e.Ejecutar("servidor reiniciar");
        Check("proceso: servidor reiniciar lo devuelve", ev.Activo is null && proceso.Resuelto && e.Produccion.EnLinea);

        // ── disco lleno: rotar registros y reiniciar ──
        e.Ejecutar("simulacro disco");
        var disco = ev.Activo!;
        Check("disco: producción caída y servidor disco al 100 %", !e.Produccion.EnLinea && Texto(e.Ejecutar("servidor disco")).Contains("100 %"));
        var reinicio = Texto(e.Ejecutar("servidor reiniciar"));
        Check("disco: reiniciar sin liberar espacio no basta", !e.Produccion.EnLinea && reinicio.Contains("disco") && ev.Activo == disco && !disco.Hechos[0], reinicio);
        e.Ejecutar("servidor logs rotar");
        Check("disco: rotar los registros cumple el primer paso", disco.Hechos[0] && !disco.Hechos[1] && ev.Activo == disco);
        e.Ejecutar("servidor reiniciar");
        Check("disco: y reiniciar lo resuelve", ev.Activo is null && disco.Resuelto && e.Produccion.EnLinea);

        // ── avalancha: si no se corta, tumba el servidor ──
        e.Ejecutar("simulacro avalancha");
        var aval = ev.Activo!;
        for (var i = 0; i < 36; i++) ev.Tic();
        Check("avalancha: sin cortar al bot, el servidor se satura y se cae", !e.Produccion.EnLinea && e.Produccion.Estado.Motivo.Contains("saturado"), e.Produccion.Estado.Motivo);
        e.Ejecutar($"firewall bloquear {aval.Ip}");
        Check("avalancha: bloquear no basta si ya se cayó", ev.Activo == aval && aval.Hechos[0] && !aval.Hechos[1]);
        e.Ejecutar("servidor reiniciar");
        Check("avalancha: bloquear + reiniciar lo resuelve", ev.Activo is null && aval.Resuelto);

        // ── credenciales filtradas: rotar, aplicar y bloquear ──
        e.Ejecutar("simulacro credenciales");
        var cred = ev.Activo!;
        Check("credenciales: elige APP_CLAVE_SECRETA", cred.Clave == "APP_CLAVE_SECRETA" && cred.ValorInicial.Length > 0);
        e.Ejecutar("secretos rotar APP_CLAVE_SECRETA");
        Check("credenciales: rotar sin reiniciar deja el paso 2 pendiente", cred.Hechos[0] && !cred.Hechos[1] && ev.Activo == cred);
        e.Ejecutar("servidor reiniciar");
        e.Ejecutar($"firewall bloquear {cred.Ip}");
        Check("credenciales: rotar + reiniciar + bloquear lo resuelve", ev.Activo is null && cred.Resuelto);

        // ── dejar pasar: cuesta reputación (si no es simulacro) ──
        var real = ev.Lanzar(GestorEventos.Tipo("escaner")!, simulacro: false)!;
        Check("eventos: un evento de verdad cuesta reputación si se deja pasar", ev.DejarPasar() == real && real.Abandonado && real.Perdida == 6 && real.Premio == 0);
        var rapido = ev.Lanzar(GestorEventos.Tipo("proceso")!, simulacro: false)!;
        e.Ejecutar("servidor reiniciar");
        Check("eventos: resolver rápido no cuesta reputación y da monedas", rapido.Resuelto && rapido.Perdida == 0 && rapido.Premio == 10 + 10);

        // ── botnet: el firewall no sirve; hay que desplegar un límite de intentos ──
        var raiz2 = ProyectoEquipo();
        Escribir(raiz2, "rutas/web.nx", "Ruta.get(\"/\", fn(req) => respuesta.texto(\"Portada\"));\nRuta.get(\"/salud\", fn(req) => respuesta.json({\"ok\": true}));\n" +
            "Ruta.post(\"/login\", fn(req) => respuesta.error(\"Usuario o contraseña incorrectos\", 401));\n");
        var e2 = Entorno(raiz2, MisionEquipo());
        e2.Preparar();
        Check("botnet: con POST /login sin límite es aplicable", e2.Produccion.TieneRuta("POST", "/login") && GestorEventos.Tipo("botnet")!.Aplicable(e2));
        e2.Ejecutar("simulacro botnet");
        var botnet = e2.Eventos.Activo!;
        var l2 = e2.Eventos.Tic();
        Check("botnet: los intentos llegan desde IPs distintas a la del aviso", botnet.Tipo.Id == "botnet" && l2.Count == 1 && !l2[0].Contains(botnet.Ip), string.Join(" | ", l2));
        e2.Ejecutar($"firewall bloquear {botnet.Ip}");
        Check("botnet: bloquear una IP no lo resuelve", e2.Eventos.Activo == botnet && !botnet.Hechos[0]);
        Escribir(raiz2, "rutas/web.nx", File.ReadAllText(Path.Combine(raiz2, "rutas/web.nx"))
            .Replace("respuesta.error(\"Usuario o contraseña incorrectos\", 401));", "respuesta.error(\"Usuario o contraseña incorrectos\", 401)).middleware(\"limite\", 5, 60);"));
        e2.Ejecutar("git add .");
        e2.Ejecutar("git commit -m \"Límite de intentos en el login\"");
        Check("botnet: sin desplegar, sigue activo", e2.Eventos.Activo == botnet);
        e2.Ejecutar("git push");
        var despliegue = Texto(e2.Ejecutar("forja desplegar"));
        Check("botnet: desplegar el límite (429 al sexto intento) lo resuelve", e2.Eventos.Activo is null && botnet.Resuelto, despliegue);
        Check("botnet: con el límite ya puesto deja de ser aplicable", !GestorEventos.Tipo("botnet")!.Aplicable(e2));
        e.Dispose();
        e2.Dispose();
    }
}
