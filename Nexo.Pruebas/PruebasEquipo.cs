// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Models;
using SQLQuest.Services.Nexo;
using SQLQuest.Services.Nexo.Equipo;

namespace NexoPruebas;

public static partial class Pruebas
{
    /// <summary>App Forja mínima con repositorio: portada, /salud y un .env con secretos que no se sube.</summary>
    private static string ProyectoEquipo()
    {
        var raiz = Temp();
        Escribir(raiz, ".gitignore", "# secretos y datos fuera del repositorio\n.env\n*.db\nlogs/\n");
        Escribir(raiz, ".env", "APP_ENTORNO=desarrollo\nAPP_CLAVE_SECRETA=bx_clave_filtrada\n");
        Escribir(raiz, "config/db.nx", "const CONEXION = \"sqlite://banco.db\";\n");
        Escribir(raiz, "rutas/web.nx", "Ruta.get(\"/\", fn(req) => respuesta.texto(\"Portada v1\"));\nRuta.get(\"/salud\", fn(req) => respuesta.json({\"ok\": true}));\n");
        Escribir(raiz, "app/ayuda.nx", "fn saludo() { return \"hola\"; }\n");
        Escribir(raiz, "logs/hoy.log", "ruido");
        return raiz;
    }

    private static Mission MisionEquipo(params CommitCompanero[] remotos) => new()
    {
        Id = 9001,
        Etapa = "scripting",
        Titulo = "Pruebas de equipo",
        Repositorio = new RepositorioMision { Remotos = remotos.ToList(), AutorInicial = "Irene Vidal" },
        Produccion = new ProduccionMision { Desplegada = true }
    };

    private static EntornoEquipo Entorno(string raiz, Mission m) =>
        new(raiz, m, (r, ct) => new NexoHost { RaizSandbox = r, Cancelacion = ct }, "Jugadora");

    private static string Texto(List<LineaConsola> l) => string.Join("\n", l.Select(x => x.Texto));

    private static string Prod(EntornoEquipo e, string ruta, string ip = "88.1.2.3") =>
        e.Produccion.Atender(SolicitudHttp.Crear("GET", ruta, null, ip)) is var r ? $"{r.Estado} {r.Cuerpo}" : "";

    private static bool Obj(EntornoEquipo e, MissionObjective o) => e.Evaluar(o, out _);

    private static void EquipoPruebas()
    {
        Seccion("Trabajo en equipo: git simulado, producción, despliegues y servidor");
        if (!Activa("git") && !Activa("produccion") && !Activa("equipo")) return;

        // ── utilidades ──
        Check("equipo: palabras con comillas", Entorno(Temp(), new Mission()) is var _ &&
            EntornoEquipo.Palabras("git commit -m \"Arreglo la portada\" -a").SequenceEqual(new[] { "git", "commit", "-m", "Arreglo la portada", "-a" }));
        Check("equipo: reconoce sus órdenes", EntornoEquipo.EsOrden("git status") && EntornoEquipo.EsOrden("forja desplegar") && EntornoEquipo.EsOrden("forja rollback")
            && EntornoEquipo.EsOrden("firewall bloquear 1.2.3.4") && !EntornoEquipo.EsOrden("forja migrar") && !EntornoEquipo.EsOrden("GET /"));
        var diff = Texto(Diferencias.Unificado("a.txt", "uno\ndos\ntres\n", "uno\nDOS\ntres\ncuatro\n"));
        Check("git: diff unificado", diff.Contains("-dos") && diff.Contains("+DOS") && diff.Contains("+cuatro") && diff.Contains("@@ -1,3 +1,4 @@"), diff);

        // ── preparación de la misión ──
        var raiz = ProyectoEquipo();
        var pablo = new CommitCompanero
        {
            Autor = "Pablo Ríos",
            Mensaje = "Portada con el nombre del banco",
            Cambios = { new CambioArchivo { Archivo = "rutas/web.nx", Buscar = "Portada v1", Reemplazar = "Portada BANCOMAX" } }
        };
        var m = MisionEquipo(pablo);
        var e = Entorno(raiz, m);
        e.Preparar();
        var repo = e.Repo!;
        Check("git: la misión crea el repositorio con el commit inicial etiquetado", repo.HeadCommit?.Autor == "Irene Vidal" && repo.Datos.Etiquetas.ContainsKey("referencia"));
        Check("git: .gitignore deja fuera .env, *.db y logs/", !repo.ArbolHead.ContainsKey(".env") && !repo.ArbolHead.ContainsKey("logs/hoy.log") && repo.ArbolHead.ContainsKey("rutas/web.nx"),
            string.Join(", ", repo.ArbolHead.Keys));
        Check("git: el compañero espera en el remoto", repo.Pendientes == 1 && Texto(e.Ejecutar("git fetch")).Contains("Pablo Ríos"));
        Check("produccion: la versión inicial ya está en línea", e.Produccion.EnLinea && Prod(e, "/").Contains("Portada v1"), Texto(e.Produccion.Informe()));
        Check("git: status limpio al empezar", Texto(e.Ejecutar("git status")).Contains("limpio"));
        Check("produccion: no despliega .env ni la base de desarrollo como código", !e.Produccion.Estado.Archivos.Contains(".env"));

        // ── cambios, diff, add y commit ──
        Escribir(raiz, "rutas/web.nx", "Ruta.get(\"/\", fn(req) => respuesta.texto(\"Portada v3\"));\nRuta.get(\"/salud\", fn(req) => respuesta.json({\"ok\": true}));\n");
        Escribir(raiz, "vistas/nueva.html", "<p>nueva</p>");
        var st = Texto(e.Ejecutar("git status"));
        Check("git: status ve modificado y sin seguimiento", st.Contains("modificado: rutas/web.nx") && st.Contains("vistas/nueva.html"), st);
        var d = Texto(e.Ejecutar("git diff"));
        Check("git: diff del árbol de trabajo", d.Contains("-Ruta.get(\"/\", fn(req) => respuesta.texto(\"Portada v1\"));") && d.Contains("+Ruta.get(\"/\", fn(req) => respuesta.texto(\"Portada v3\"));"), d);
        var limpio = new MissionObjective { Tipo = "git", Limpio = true };
        Check("objetivo git: limpio falla con cambios sin commit", !Obj(e, limpio));
        Check("git: commit sin add no confirma nada", Texto(e.Ejecutar("git commit -m \"nada\"")).Contains("Nada que confirmar"));
        Check("git: add de un archivo en .gitignore avisa", Texto(e.Ejecutar("git add .env")).Contains(".gitignore"));
        e.Ejecutar("git add .");
        Check("git: add . prepara pero no mete .env", repo.Datos.Indice.ContainsKey("vistas/nueva.html") && !repo.Datos.Indice.ContainsKey(".env"));
        var c1 = Texto(e.Ejecutar("git commit -m \"Portada v3 y vista nueva\""));
        Check("git: commit confirma con su id", c1.Contains("[main ") && c1.Contains("2 archivo(s)"), c1);
        Check("objetivo git: limpio y un commit tuyo", Obj(e, limpio) && Obj(e, new MissionObjective { Tipo = "git", CommitsMinimos = 1, MensajeContiene = "portada" }));
        Check("objetivo git: subido falla sin push", !Obj(e, new MissionObjective { Tipo = "git", Subido = true }));

        // ── despliegue sin push, push rechazado, pull con conflicto ──
        var dep0 = Texto(e.Ejecutar("forja desplegar"));
        Check("produccion: sin push despliega origin y avisa", dep0.Contains("sin subir") && Prod(e, "/").Contains("Portada v1"), dep0);
        var push0 = Texto(e.Ejecutar("git push"));
        Check("git: push rechazado si el remoto tiene commits ajenos", push0.Contains("rechazado") && push0.Contains("git pull"), push0);
        var pull0 = Texto(e.Ejecutar("git pull"));
        Check("git: pull con conflicto explica qué esperaba el compañero", pull0.Contains("CONFLICTO en rutas/web.nx") && pull0.Contains("Portada BANCOMAX") && repo.Pendientes == 1, pull0);
        var pull1 = Texto(e.Ejecutar("git pull --saltar"));
        Check("git: pull --saltar descarta el commit del compañero", repo.Pendientes == 0 && pull1.Contains("a mano"), pull1);
        Check("git: push sube tus commits", Texto(e.Ejecutar("git push")).Contains("Subido") && Obj(e, new MissionObjective { Tipo = "git", Subido = true, SinPendientes = true }));

        // ── despliegue bueno, despliegue que tumba producción y rollback ──
        var dep1 = Texto(e.Ejecutar("forja desplegar"));
        Check("produccion: desplegar pone tu versión en línea", dep1.Contains("en línea") && Prod(e, "/").Contains("Portada v3"), dep1);
        var ultimo = new MissionObjective { Tipo = "despliegue", DesplegadoUltimo = true, Peticion = new PeticionSimulada { Ruta = "/" }, FilasEsperadas = { new() { "Portada v3" } } };
        Check("objetivo despliegue: producción ejecuta tu último commit", Obj(e, ultimo));
        Escribir(raiz, "rutas/web.nx", "Ruta.get(\"/\", fn(req) => respuesta.texto(\"rota\")\nRuta.get(\"/salud\"\n");
        e.Ejecutar("git commit -am \"Cambio rápido sin probar\"");
        e.Ejecutar("git push");
        var dep2 = Texto(e.Ejecutar("forja desplegar"));
        Check("produccion: un commit roto tumba el servicio", dep2.Contains("CAÍDA") && !e.Produccion.EnLinea && Prod(e, "/").StartsWith("503"), dep2);
        var usuario = e.Produccion.TraficoUsuario();
        Check("produccion: con el servicio caído los usuarios reciben 503 y cuentan como afectados", usuario?.Resp.Estado == 503 && e.Produccion.Estado.UsuariosAfectados >= 1);
        Check("objetivo despliegue: falla con producción caída", !Obj(e, ultimo));
        var rb = Texto(e.Ejecutar("forja rollback"));
        Check("produccion: forja rollback vuelve a la versión anterior", e.Produccion.EnLinea && Prod(e, "/").Contains("Portada v3") && rb.Contains("Rollback"), rb);
        Check("produccion: el tiempo de caída se acumula", e.Produccion.SegundosCaida >= 0 && Texto(e.Ejecutar("servidor estado")).Contains("EN LÍNEA"));

        // ── revert y reset ──
        var rv = Texto(e.Ejecutar("git revert HEAD"));
        Check("git: revert deshace el último commit con otro commit", rv.Contains("Revert") && File.ReadAllText(Path.Combine(raiz, "rutas/web.nx")).Contains("Portada v3"), rv);
        Check("git: revert deja los archivos cambiados (el IDE recarga)", e.ArchivosCambiados);
        e.Ejecutar("git push");
        var log = Texto(e.Ejecutar("git log --oneline"));
        Check("git: log con HEAD, origin y producción", log.Contains("HEAD -> main") && log.Contains("origin/main") && log.Contains("producción") && log.Contains("tag: referencia"), log);
        var rs = Texto(e.Ejecutar("git reset --hard HEAD~1"));
        Check("git: reset --hard vuelve a una versión anterior", rs.Contains("HEAD está ahora") && File.ReadAllText(Path.Combine(raiz, "rutas/web.nx")).Contains("rota"), rs);
        Check("git: push tras quitar commits subidos se rechaza", Texto(e.Ejecutar("git push")).Contains("no es avance rápido"));
        Check("git: push --force lo fuerza", Texto(e.Ejecutar("git push --force")).Contains("forzado"));
        e.Ejecutar("git reset --hard origin");

        // ── secretos en el repositorio ──
        Check("git: add -f mete .env (el error típico)", Texto(e.Ejecutar("git add -f .env")).Contains("preparado") && repo.Datos.Indice.ContainsKey(".env"));
        var cEnv = Texto(e.Ejecutar("git commit -m \"Config\""));
        Check("git: commit con .env avisa del secreto", cEnv.Contains("⚠"), cEnv);
        var fueraHead = new MissionObjective { Tipo = "git", NoEnHead = { ".env" } };
        var fueraHist = new MissionObjective { Tipo = "git", NoEnHistorial = { ".env" } };
        Check("objetivo git: .env en el último commit", !Obj(e, fueraHead));
        e.Ejecutar("git rm --cached .env");
        e.Ejecutar("git commit -m \"Saco .env del repositorio\"");
        Check("git: rm --cached lo saca sin borrarlo del disco", Obj(e, fueraHead) && File.Exists(Path.Combine(raiz, ".env")));
        Check("objetivo git: pero sigue en la historia", !Obj(e, fueraHist));

        // ── firewall, secretos, reinicio ──
        Check("firewall: bloquea una IP", Texto(e.Ejecutar("firewall bloquear 203.0.113.66")).Contains("bloqueada") && Prod(e, "/", "203.0.113.66").StartsWith("403") && Prod(e, "/").StartsWith("200"));
        Check("objetivo servidor: ip bloqueada", Obj(e, new MissionObjective { Tipo = "servidor", IpBloqueada = { "203.0.113.66" } }));
        Check("firewall: no te deja bloquearte a ti", Texto(e.Ejecutar("firewall bloquear 127.0.0.1")).Contains("No te bloquees"));
        var rotar = new MissionObjective { Tipo = "servidor", SecretoRotado = { "APP_CLAVE_SECRETA" } };
        e.Ejecutar("secretos rotar APP_CLAVE_SECRETA");
        Check("secretos: rotar cambia producción y tu .env, pero falta reiniciar", !Obj(e, rotar) && !File.ReadAllText(Path.Combine(raiz, ".env")).Contains("bx_clave_filtrada"));
        e.Ejecutar("servidor reiniciar");
        Check("objetivo servidor: secreto rotado tras reiniciar", Obj(e, rotar));
        var secretos = Texto(e.Ejecutar("secretos lista"));
        Check("secretos: la lista no enseña el valor entero", !secretos.Contains(e.Produccion.Estado.Config["APP_CLAVE_SECRETA"]) && secretos.Contains("(rotado)"), secretos);
        Check("objetivo consola: «servidor estado» dice EN LÍNEA",
            Obj(e, new MissionObjective { Tipo = "consola", CheckSql = "servidor estado", FilasEsperadas = { new() { "EN LÍNEA" } } }));
        Check("servidor: logs con las peticiones y el firewall", Texto(e.Ejecutar("servidor logs -n 80")).Contains("firewall bloquea 203.0.113.66"));
        Check("servidor: config cambia el .env de producción", Texto(e.Ejecutar("servidor config MODO_MANTENIMIENTO=1")).Contains("reiniciar") && e.Produccion.Estado.Config["MODO_MANTENIMIENTO"] == "1");
        Check("cache: sin REDIS_URL no hay caché", Texto(e.Ejecutar("cache limpiar")).Contains("no usa Redis"));
        e.Dispose();

        // ── pull sin conflicto, cambios locales y vuelta a la referencia ──
        var raiz2 = ProyectoEquipo();
        var marta = new CommitCompanero
        {
            Autor = "Marta Gil",
            Mensaje = "Saludo más amable",
            Cambios = { new CambioArchivo { Archivo = "app/ayuda.nx", Buscar = "\"hola\"", Reemplazar = "\"¡hola!\"" }, new CambioArchivo { Archivo = "docs/notas.md", Contenido = "# Notas\n" } }
        };
        var e2 = Entorno(raiz2, MisionEquipo(marta));
        e2.Preparar();
        Escribir(raiz2, "app/ayuda.nx", "fn saludo() { return \"hola local\"; }\n");
        var sucio = Texto(e2.Ejecutar("git pull"));
        Check("git: pull se niega a pisar cambios sin commit", sucio.Contains("se perderían") && e2.Repo!.Pendientes == 1, sucio);
        e2.Ejecutar("git restore app/ayuda.nx");
        var bien = Texto(e2.Ejecutar("git pull"));
        Check("git: pull aplica el commit del compañero en tus archivos", bien.Contains("Marta Gil") && File.ReadAllText(Path.Combine(raiz2, "app/ayuda.nx")).Contains("¡hola!")
            && File.Exists(Path.Combine(raiz2, "docs/notas.md")) && e2.ArchivosCambiados, bien);
        e2.Dispose();

        var raiz3 = ProyectoEquipo();
        var e3 = Entorno(raiz3, MisionEquipo(marta));
        e3.Preparar();
        Escribir(raiz3, "app/ayuda.nx", "fn saludo() { return \"otra cosa\"; }\n");
        e3.Ejecutar("git commit -am \"Mi saludo\"");
        var refe = Texto(e3.Ejecutar("git pull --referencia"));
        Check("git: pull --referencia vuelve a la referencia y aplica el commit", refe.Contains("referencia") && File.ReadAllText(Path.Combine(raiz3, "app/ayuda.nx")).Contains("¡hola!"), refe);
        e3.Dispose();

        // ── caída inicial y reinicio ──
        var raiz4 = ProyectoEquipo();
        var m4 = MisionEquipo();
        m4.Produccion!.Caida = "el proceso no responde (memoria agotada)";
        var e4 = Entorno(raiz4, m4);
        e4.Preparar();
        Check("produccion: la misión puede empezar con el servicio caído", !e4.Produccion.EnLinea && Prod(e4, "/").StartsWith("503"));
        Check("produccion: servidor reiniciar lo levanta si el código está bien", Texto(e4.Ejecutar("servidor reiniciar")).Contains("en línea") && e4.Produccion.EnLinea);
        e4.Dispose();

        // ── proyecto compartido de la campaña: la segunda misión sigue la historia de la primera ──
        var raiz6 = ProyectoEquipo();
        var mA = MisionEquipo();
        mA.Proyecto = "web-bancomax";
        var eA = Entorno(raiz6, mA);
        eA.Preparar();
        Escribir(raiz6, "app/ayuda.nx", "fn saludo() { return \"hola desde la misión A\"; }\n");
        eA.Ejecutar("git commit -am \"Mi trabajo de la misión A\"");
        eA.Ejecutar("git push");
        eA.Dispose();
        var mB = MisionEquipo(new CommitCompanero { Autor = "Marta Gil", Mensaje = "Notas del sprint", Cambios = { new CambioArchivo { Archivo = "docs/sprint.md", Contenido = "# Sprint\n" } } });
        mB.Id = 9002;
        mB.Proyecto = "web-bancomax";
        mB.Repositorio!.Aplicados.Add(new CommitCompanero { Autor = "Pablo Ríos", Mensaje = "Portada nueva", Cambios = { new CambioArchivo { Archivo = "rutas/web.nx", Buscar = "Portada v1", Reemplazar = "Portada v2 (rota" } } });
        mB.Produccion!.Caida = "la base no responde";
        var eB = Entorno(raiz6, mB);
        var avisoB = Texto(eB.Preparar());
        var logB = Texto(eB.Ejecutar("git log --oneline"));
        Check("proyecto compartido: la segunda misión conserva tu historia", logB.Contains("Mi trabajo de la misión A") && logB.Contains("Portada nueva"), logB);
        Check("proyecto compartido: el commit ya hecho del compañero está en tu carpeta", File.ReadAllText(Path.Combine(raiz6, "rutas/web.nx")).Contains("Portada v2 (rota"));
        Check("proyecto compartido: los commits del remoto se anuncian", eB.Repo!.Pendientes == 1 && avisoB.Contains("git pull"), avisoB);
        Check("proyecto compartido: la caída de la misión se aplica a producción", !eB.Produccion.EnLinea);
        eB.Dispose();
        var eB2 = Entorno(raiz6, mB);
        eB2.Preparar();
        Check("proyecto compartido: reabrir la misión no duplica nada", eB2.Repo!.Pendientes == 1 && Texto(eB2.Ejecutar("git log --oneline")).Split('\n').Count(l => l.Contains("Portada nueva")) == 1);
        eB2.Dispose();

        // ── fusión de tres vías ──
        Check("fusión: cambios en sitios distintos se juntan",
            Diferencias.Fusionar("a\nb\nc\nd\n", "A\nb\nc\nd\n", "a\nb\nc\nD\ne\n") == "A\nb\nc\nD\ne\n");
        Check("fusión: el mismo cambio en los dos lados no choca", Diferencias.Fusionar("a\nb\n", "a\nX\n", "a\nX\n") == "a\nX\n");
        Check("fusión: la misma línea cambiada distinto es conflicto", Diferencias.Fusionar("a\nb\n", "a\nX\n", "a\nY\n") is null);
        Check("fusión: añadir al final en los dos lados choca", Diferencias.Fusionar("a\n", "a\nX\n", "a\nY\n") is null);

        // ── cambio de ticket en el proyecto compartido: fusión con tu trabajo ──
        var raiz7 = ProyectoEquipo();
        var rutas1 = "Ruta.get(\"/\", fn(req) => respuesta.texto(\"Portada v1\"));\nRuta.get(\"/salud\", fn(req) => respuesta.json({\"ok\": true}));\n";
        Escribir(raiz7, "vistas/vieja.html", "<p>vieja</p>\n");
        Escribir(raiz7, "docs/leeme.md", "# Léeme\nversión 1\n");
        var mT1 = MisionEquipo();
        mT1.Proyecto = "web";
        var eT1 = Entorno(raiz7, mT1);
        eT1.Preparar();
        // el jugador: cambia la ayuda (el ticket 2 no la toca), la cabecera de las rutas (el 2 añade al final) y el léeme (choca)
        Escribir(raiz7, "app/ayuda.nx", "fn saludo() { return \"hola mío\"; }\n");
        eT1.Ejecutar("git commit -am \"Mi saludo\"");
        Escribir(raiz7, "rutas/web.nx", "// rutas de la web\n" + rutas1);
        Escribir(raiz7, "docs/leeme.md", "# Léeme\nversión del jugador\n");
        Escribir(raiz7, "notas_mias.txt", "apuntes\n");
        eT1.Dispose();
        var mT2 = MisionEquipo();
        mT2.Id = 9003;
        mT2.Proyecto = "web";
        mT2.Tickets.Add(new TicketMision { Codigo = "WEB-2", Asunto = "x" });
        var eT2 = Entorno(raiz7, mT2);
        eT2.ArchivosMision = new Dictionary<string, string>
        {
            [".gitignore"] = File.ReadAllText(Path.Combine(raiz7, ".gitignore")),
            [".env"] = "APP_ENTORNO=desarrollo\nAPP_CLAVE_SECRETA=bx_ticket2\n",
            ["config/db.nx"] = "const CONEXION = \"sqlite://banco.db\";\n",
            ["rutas/web.nx"] = rutas1 + "Ruta.get(\"/nueva\", fn(req) => respuesta.texto(\"nueva\"));\n",
            ["app/ayuda.nx"] = "fn saludo() { return \"hola\"; }\n",
            ["vistas/nueva.html"] = "<p>nueva</p>\n",
            ["docs/leeme.md"] = "# Léeme\nversión 2\n",
        };
        Check("ticket nuevo: el IDE sabe que cambia de ticket", eT2.CambiaDeTicket);
        var sinc = Texto(eT2.Preparar());
        string Leer7(string r) => File.Exists(Path.Combine(raiz7, r)) ? File.ReadAllText(Path.Combine(raiz7, r)) : "(no existe)";
        Check("ticket nuevo: lo que el ticket no cambia sigue como lo dejaste", Leer7("app/ayuda.nx").Contains("hola mío"), sinc);
        Check("ticket nuevo: se fusiona tu cambio con el del ticket", Leer7("rutas/web.nx").StartsWith("// rutas de la web") && Leer7("rutas/web.nx").Contains("/nueva"), Leer7("rutas/web.nx"));
        Check("ticket nuevo: si chocáis manda el ticket y se avisa", Leer7("docs/leeme.md").Contains("versión 2") && sinc.Contains("docs/leeme.md"), sinc);
        Check("ticket nuevo: llegan los archivos nuevos y se van los que el ticket quita", Leer7("vistas/nueva.html").Contains("nueva") && !File.Exists(Path.Combine(raiz7, "vistas/vieja.html")));
        Check("ticket nuevo: tus archivos propios siguen ahí", Leer7("notas_mias.txt") == "apuntes\n");
        Check("ticket nuevo: el .env es el del ticket", Leer7(".env").Contains("bx_ticket2"));
        var logT = Texto(eT2.Ejecutar("git log --oneline"));
        Check("ticket nuevo: tu trabajo sin confirmar queda en un commit y el ticket en otro", logT.Contains("Trabajo sin confirmar") && logT.Contains("Preparo el entorno del ticket WEB-2")
            && logT.Contains("tag: referencia"), logT);
        Check("ticket nuevo: la versión del jugador sigue en la historia", eT2.Repo!.Cadena().Any(c => c.Arbol.TryGetValue("docs/leeme.md", out var h) && eT2.Repo.LeerTexto(h)!.Contains("del jugador")));
        Check("ticket nuevo: producción pasa a la versión del ticket", eT2.Produccion.EnLinea && Prod(eT2, "/nueva").Contains("nueva"), Texto(eT2.Produccion.Informe()));
        Check("ticket nuevo: status limpio y nada sin subir", Texto(eT2.Ejecutar("git status")).Contains("limpio") && eT2.Repo.SinSubir == 0);
        Check("ticket nuevo: ningún commit cuenta como tuyo en el ticket", !Obj(eT2, new MissionObjective { Tipo = "git", CommitsMinimos = 1 }));
        eT2.Dispose();

        // ── .gitignore ──
        var raiz5 = Temp();
        Escribir(raiz5, ".gitignore", "*.db\nlogs/\n/secreto.txt\n!importante.db\nbuild/**/tmp\n");
        var r5 = RepositorioGit.Iniciar(raiz5);
        Check("gitignore: *.db en cualquier carpeta", r5.Ignorado("data/x.db") && r5.Ignorado("banco.db"));
        Check("gitignore: carpeta logs/", r5.Ignorado("logs/a.log") && r5.Ignorado("app/logs/b.log") && !r5.Ignorado("logs.txt"));
        Check("gitignore: anclado a la raíz", r5.Ignorado("secreto.txt") && !r5.Ignorado("app/secreto.txt"));
        Check("gitignore: negación con !", !r5.Ignorado("importante.db"));
        Check("gitignore: ** y la carpeta del historial", r5.Ignorado("build/a/b/tmp") && r5.Ignorado(".historial/repo.json"));
    }
}
