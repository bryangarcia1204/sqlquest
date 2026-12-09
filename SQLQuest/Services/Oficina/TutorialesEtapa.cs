// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Linq;
using SQLQuest.Models;

namespace SQLQuest.Services.Oficina;

/// <summary>Jefe o jefa del departamento de una etapa (quien da el tutorial de la primera misión).</summary>
public sealed record JefeEtapa(string Clave, string Nombre, string Cargo, string Departamento, IReadOnlyList<string> Presentacion);

/// <summary>Paso del tutorial: el control que se señala (por su x:Name; "" = centro de la pantalla), título y texto.</summary>
public sealed record PasoTutorial(string Objetivo, string Titulo, string Texto);

/// <summary>
/// Tutoriales de la primera misión de cada etapa: el jefe del departamento enseña la pantalla
/// («cómo jugar») y da consejos de principiante del lenguaje y del motor con su propia voz.
/// Etapas: sqlite (campaña clásica), banco (modo Banco), postgres, redis, mysql, scripting
/// y las sub-etapas scripting-3 (servidor SQL + .env) y scripting-4 (web Forja + Redis).
/// </summary>
public static class TutorialesEtapa
{
    private static readonly Lazy<MissionBank?> BancoPorDefecto = new(() =>
    {
        try { return MissionBank.Cargar(); } catch { return null; }
    });

    /// <summary>Clave del tutorial de la etapa (o sub-etapa) a la que pertenece la misión.</summary>
    public static string Clave(Mission m)
    {
        if (m.EsScripting) return m.Subetapa >= 4 ? "scripting-4" : m.Subetapa == 3 ? "scripting-3" : "scripting";
        if (m.Campana == "banco") return "banco";
        return m.EsDeEtapa ? m.Etapa : "sqlite";
    }

    /// <summary>
    /// Clave del tutorial si <paramref name="m"/> es la primera misión de su etapa (o de las sub-etapas 3 y 4
    /// de Scripting), en el mismo orden en que la carrera presenta las misiones; si no, null.
    /// </summary>
    public static string? ClaveSiPrimera(Mission m, MissionBank? banco = null)
    {
        banco ??= BancoPorDefecto.Value;
        if (banco is null) return null;
        var clave = Clave(m);
        Mission? primera = clave switch
        {
            "sqlite" => banco.DeModo(ModoJuego.Empresa).FirstOrDefault(),
            "banco" => banco.DeModo(ModoJuego.Banco).FirstOrDefault(x => !x.Aleatoria),
            "scripting" => banco.DeEtapa("scripting").FirstOrDefault(),
            "scripting-3" => banco.DeEtapa("scripting").FirstOrDefault(x => x.Subetapa == 3),
            "scripting-4" => banco.DeEtapa("scripting").FirstOrDefault(x => x.Subetapa >= 4),
            _ => banco.DeEtapa(m.Etapa).FirstOrDefault()
        };
        return primera is not null && primera.Id == m.Id && primera.Campana == m.Campana ? clave : null;
    }

    // =====================================================================
    //  Jefes de departamento
    // =====================================================================

    public static JefeEtapa Jefe(string clave) => clave switch
    {
        "postgres" => new(clave, "Marta", "DBA sénior", "equipo de Datos", new[]
        {
            "Hola, soy Marta, DBA sénior y jefa del equipo de Datos. A partir de hoy trabajas conmigo en el servidor PostgreSQL 16 al que estamos migrando el núcleo del banco.",
            "En SQLite la base era un archivo; aquí es un servidor con usuarios, esquemas y permisos. Un DBA abre sesión con psql, comprueba dónde está y deja constancia de lo que hace. Te enseño la pantalla y te doy mis trucos.",
        }),
        "redis" => new(clave, "la jefa de la cámara", "jefa de la cámara acorazada", "equipo de Plataforma", new[]
        {
            "Alto, identificación… ¡ah, eres tú! Soy la jefa de la cámara acorazada del equipo de Plataforma. Aquí abajo no hay archivadores: cada CLAVE de Redis es una caja de seguridad con su etiqueta de tipo.",
            "PostgreSQL guarda la verdad; Redis guarda la velocidad. Mis guardias solo abren las cajas que tú ordenes, así que primero te enseño la cámara y cómo se habla con ella.",
        }),
        "mysql" => new(clave, "el director de tecnología", "director de tecnología de PayLibre", "plataforma de pagos PayLibre", new[]
        {
            "Bienvenido a PayLibre, la fintech de pagos que acaba de comprar BANCOMAX. Soy el director de tecnología y desde hoy eres el DBA de nuestra plataforma MySQL 8.4.",
            "Nadie te va a dar un diagrama: en una adquisición real el inventario lo haces tú. Te enseño la pantalla y las costumbres de MySQL, que no son las de PostgreSQL.",
        }),
        "scripting" => new(clave, "el jefe de desarrollo", "jefe de desarrollo", "centro de desarrollo", new[]
        {
            "¡Bienvenido al centro de desarrollo de BANCOMAX! Soy el jefe de desarrollo. Aquí ya no escribes sentencias sueltas: escribes PROGRAMAS en Nexo que hablan con la base, con archivos y con la red.",
            "Cada rack de servidores es una TABLA y mis programadores repiten, una a una, las consultas que lance tu programa. Te enseño el IDE y las reglas de la casa.",
        }),
        "scripting-3" => new(clave, "el jefe de desarrollo", "jefe de desarrollo", "centro de desarrollo", new[]
        {
            "Se acabó el banco.db de prácticas. Desde esta sub-etapa tus programas hablan con un servidor de verdad: PostgreSQL o MySQL, el que tú elijas.",
            "Y las contraseñas ya no van escritas en el código: viven en un archivo .env. Te enseño cómo se trabaja así antes de que el equipo empiece a usar el ORM.",
        }),
        "scripting-4" => new(clave, "el jefe de desarrollo", "jefe de desarrollo", "centro de desarrollo", new[]
        {
            "Última sub-etapa: la web del banco. Vas a construir la API con Forja, nuestro framework, y a apoyarla en Redis para que aguante el tráfico.",
            "Ojo: una web pública recibe clientes… y atacantes. Te enseño cómo se organiza un proyecto Forja y cómo vigilar lo que llega.",
        }),
        "banco" => new(clave, "el director de la sucursal", "director de la sucursal", "sucursal BANCOMAX", new[]
        {
            "¡Bienvenido al modo Banco! Soy el director de la sucursal. Aquí montas programas SQL completos con bloques, sentencia a sentencia, y mis empleados los ejecutan en el back-office.",
        }),
        _ => new("sqlite", "el director de la sucursal", "director de la sucursal", "sucursal BANCOMAX", new[]
        {
            "¡Bienvenido a BANCOMAX! Soy el director de esta sucursal. Aquí atrás está el back-office: cada archivador es una TABLA del banco y cada ficha de papel es una FILA con los datos de un cliente, una cuenta o un movimiento.",
            "Mis empleados no saben lo que hacer hasta que tú se lo ordenas en SQL. Te enseño la pantalla y te doy los consejos que le doy a todos los novatos.",
        }),
    };

    // =====================================================================
    //  Pasos: pantalla de misión (SQLite, PostgreSQL, Redis, MySQL)
    // =====================================================================

    /// <summary>Tutorial de la pantalla de misión para la etapa <paramref name="clave"/>.</summary>
    public static List<PasoTutorial> PasosMision(string clave, bool guiado)
    {
        var p = new List<PasoTutorial>();
        var editor = guiado
            ? "En modo Estudiante completas los huecos de cada paso y pulsas «Ejecutar paso». "
            : "Escribe aquí y pulsa Ctrl+Enter (o F5). El editor es como el de un IDE: subraya con ~~~ los errores (rojo), avisos (amarillo) y consejos (azul) mientras escribes, y si ves texto gris difuminado, Tab lo completa. ";
        switch (clave)
        {
            case "postgres":
                p.Add(new("", "Marta · DBA sénior", "Bienvenido al equipo de Datos. Esto es un servidor PostgreSQL de verdad: aquí nadie te abre la sesión. Te enseño la pantalla en un minuto (→ o Enter para avanzar)."));
                p.Add(new("PanelTicket", "1 · El ticket", "Cada encargo llega como un ticket DBA-xxxx: historia y tarea paso a paso. En PostgreSQL te dirá en qué ESQUEMA trabajas (por ejemplo q201): un esquema es una carpeta de tablas dentro de la base."));
                p.Add(new("PanelTerminal", "2 · La terminal: psql", "Lo primero siempre: abrir sesión. Escribe el comando psql que viene en el ticket y la contraseña. Luego, metacomandos de psql: \\dt lista tablas, \\d tabla describe una tabla, \\dn los esquemas, \\du los roles, \\x vista expandida. \\? los enseña todos."));
                p.Add(new("PanelObjetivos", "3 · Objetivos", "Mis comprobaciones. Se ponen verdes solas cuando el servidor cumple lo pedido; no tienes que avisarme."));
                p.Add(new("PanelFichas", "4 · Tablas y datos", "Cuando abras sesión aparecerán aquí las tablas del esquema con sus columnas y valores reales. Arrástralos al editor o a la terminal en vez de escribirlos."));
                p.Add(new("PanelComandos", "5 · Comandos PostgreSQL", "Todos los comandos por archivadores: explorar la base, consultar, transacciones, permisos… Los de esta misión salen en morado. Tócalos y verás su guía a la derecha."));
                p.Add(new("PanelPestanas", "6 · El editor", editor + "En PostgreSQL los textos van entre comillas SIMPLES ('Madrid'); las dobles son para nombres de tablas y columnas."));
                p.Add(new("PanelOficina", "7 · La oficina", "Mis empleados ejecutan tu SQL delante de ti: sacan fichas de los archivadores, trituran lo que no pasa el WHERE y llevan el informe a la ventanilla. Si algo sale raro, mira primero aquí."));
                p.Add(new("", "Consejo de DBA: transacciones", "Antes de un UPDATE o DELETE serio: BEGIN; … comprueba con SELECT … y luego COMMIT; o ROLLBACK; si te has equivocado. En PostgreSQL un error dentro de la transacción la deja abortada: tendrás que hacer ROLLBACK."));
                p.Add(new("PanelAyuda", "8 · Ayuda", "Pregúntame con tus palabras («¿qué es search_path?»). Si te atascas, las pistas cuestan monedas; la solución cuesta más y resta XP."));
                p.Add(new("", "¡A la terminal!", "Conéctate, mira dónde estás (SELECT current_user, current_database();) y firma en la bitácora. Un buen DBA siempre sabe en qué servidor y en qué base está tecleando."));
                break;

            case "redis":
                p.Add(new("", "Jefa de la cámara acorazada", "Esto es la cámara: la caché Redis del banco. Te enseño la pantalla y las normas de seguridad (→ o Enter)."));
                p.Add(new("PanelTicket", "1 · El ticket", "Lee qué claves existen y qué te piden. En Redis las claves se nombran con dos puntos: entidad:id:atributo (cliente:1001:perfil). Respeta la convención o nadie encontrará nada."));
                p.Add(new("PanelTerminal", "2 · redis-cli", "Abre sesión con el comando del ticket (-n 1 elige la base lógica 1, la del laboratorio). PING debe responder PONG. Un comando por línea: COMANDO clave argumentos."));
                p.Add(new("PanelComandos", "3 · Comandos Redis", "Aquí tienes todos los comandos por grupos: strings, hashes, listas, sets, sorted sets… Arrástralos o tócalos para ver su guía. Los de la misión, en morado."));
                p.Add(new("PanelFichas", "4 · Claves y campos", "Cuando te conectes verás aquí las claves reales de la cámara con sus campos. El color de cada clave es su tipo, el mismo que su caja."));
                p.Add(new("PanelOficina", "5 · La cámara", "Cada caja de seguridad es una clave con su etiqueta de tipo. Mis guardias abren la caja, escriben o leen y llevan la respuesta a la ventanilla. Con EXPIRE la caja acaba en el horno de expiración."));
                p.Add(new("PanelPestanas", "6 · El editor", editor + "El linter conoce las claves: si usas HGET sobre una clave string te avisará del WRONGTYPE antes de ejecutar."));
                p.Add(new("", "Normas de la cámara", "1) Antes de tocar una clave, TYPE clave te dice qué es. 2) Nunca KEYS * en producción: bloquea el servidor; usa SCAN. 3) Lo temporal (sesiones, códigos) siempre con caducidad: SET … EX o EXPIRE, y compruébalo con TTL."));
                p.Add(new("PanelAyuda", "7 · Ayuda", "Pregunta lo que quieras («¿diferencia entre lista y set?»). Las pistas cuestan monedas."));
                p.Add(new("", "Turno abierto", "Conéctate, haz PING y escribe tu primera clave. Y recuerda: Redis guarda la velocidad, no la verdad; la verdad sigue en PostgreSQL."));
                break;

            case "mysql":
                p.Add(new("", "Director de tecnología · PayLibre", "Bienvenido a PayLibre. Te enseño la consola y las costumbres de MySQL en un minuto (→ o Enter)."));
                p.Add(new("PanelTicket", "1 · El ticket", "El encargo y la tarea. Aquí no hay diagrama de partida: el inventario del esquema es parte de tu trabajo."));
                p.Add(new("PanelTerminal", "2 · El cliente mysql", "Conéctate con el comando del ticket (-p te pedirá la contraseña). Luego: SHOW DATABASES; USE base; SHOW TABLES; DESCRIBE tabla; y SHOW CREATE TABLE tabla; para ver índices y claves foráneas. En MySQL todo termina en punto y coma."));
                p.Add(new("PanelFichas", "3 · Tablas y datos", "Al conectarte aparecen aquí las tablas de la base con sus columnas y valores. Arrástralos al editor."));
                p.Add(new("PanelComandos", "4 · Comandos MySQL", "Todos los comandos por archivadores, con los propios de MySQL: SHOW, DESCRIBE, AUTO_INCREMENT, ON DUPLICATE KEY UPDATE, usuarios 'nombre'@'host'… Tócalos para ver su guía."));
                p.Add(new("PanelPestanas", "5 · El editor", editor + "En MySQL los nombres raros van entre `comillas invertidas`, no entre comillas dobles."));
                p.Add(new("PanelOficina", "6 · La oficina", "Los empleados ejecutan tu SQL sentencia a sentencia. Igual que en el banco: lo que ves es lo que ha pasado de verdad en el servidor."));
                p.Add(new("", "Costumbres de MySQL", "1) Las tablas deben ser InnoDB (transacciones y claves foráneas). 2) Los ids con AUTO_INCREMENT. 3) Usuarios: 'nombre'@'host'; no trabajes como root salvo para administrar y da a cada aplicación solo los permisos que necesita (GRANT)."));
                p.Add(new("PanelAyuda", "7 · Ayuda y pistas", "Pregunta con tus palabras; las pistas cuestan monedas y la solución resta XP."));
                p.Add(new("", "¡Inventario!", "Entra al servidor, haz SHOW TABLES y describe cada tabla antes de tocar nada. Lo que no entiendas, pregúntalo."));
                break;

            default: // sqlite (campaña clásica)
                p.Add(new("", "El director de la sucursal", "Te enseño tu puesto en un minuto. Pulsa «Siguiente» (o → / Enter). Puedes volver a verlo con «❓ Cómo jugar»."));
                p.Add(new("PanelTicket", "1 · El ticket del encargo", "Aquí está la historia del cliente y TU TAREA paso a paso. Léelo antes de escribir nada: dice qué tablas existen y qué te piden."));
                p.Add(new("PanelObjetivos", "2 · Los objetivos", "Son las comprobaciones del supervisor. Se marcan en verde solos cuando la base cumple lo pedido. Cuando están todos, la misión termina."));
                p.Add(new("PanelFichas", "3 · Tablas y datos", "Las tablas, columnas y valores reales en fichas. Arrástralas al editor o a la terminal; tócalas para ver la tabla en el visor."));
                p.Add(new("PanelOficina", "4 · El back-office", "Cada archivador es una TABLA y cada ficha una FILA. Cuando ejecutas SQL, mis empleados lo hacen delante de ti: sacan fichas, trituran las que no pasan el WHERE, sellan los UPDATE y llevan el informe a la ventanilla."));
                p.Add(new("ControlesOficina", "5 · Controles de la oficina", "▶ reproducir, ⏸ pausa, ⏭ una sentencia cada vez, ⟲ repetir y la velocidad. «🎩 Director» repite mi explicación."));
                p.Add(new("PanelPestanas", guiado ? "6 · Los pasos guiados" : "6 · El editor de SQL", editor + "Las otras pestañas muestran el diagrama de las tablas, los datos y la clase de la misión."));
                p.Add(new("PanelTerminal", "7 · La terminal", "También puedes escribir SQL aquí, línea a línea. Los errores salen en rojo: léelos, dicen exactamente qué falla. Escribe «ayuda» para ver los comandos."));
                p.Add(new("", "Consejos de novato", "1) SELECT * FROM tabla; para mirar antes de tocar. 2) Los textos van entre comillas simples: 'Madrid'. 3) Cada sentencia termina en ;. 4) UPDATE y DELETE SIEMPRE con WHERE, o cambiarás todas las filas. 5) NULL se compara con IS NULL, nunca con = NULL."));
                p.Add(new("PanelAyuda", "8 · Ayuda interactiva", "¿Dudas? Pregunta con tus palabras («¿qué es un LEFT JOIN?») y te respondo con los apuntes del curso. Es gratis."));
                p.Add(new("BotonPista", "9 · Pistas y solución", "Si te atascas de verdad, compra una pista con monedas. La solución cuesta más y reduce tu XP: úsala para estudiar."));
                p.Add(new("", "¡A trabajar!", "Lee el ticket, escribe tu SQL, mira cómo lo ejecutan mis empleados y cumple los objetivos. Esc abre el menú de pausa."));
                break;
        }
        return p;
    }

    // =====================================================================
    //  Pasos: IDE de Nexo (Scripting)
    // =====================================================================

    /// <summary>Tutorial del IDE de Nexo para la sub-etapa indicada (scripting, scripting-3, scripting-4).</summary>
    public static List<PasoTutorial> PasosIde(string clave)
    {
        var p = new List<PasoTutorial>();
        switch (clave)
        {
            case "scripting-3":
                p.Add(new("", "Jefe de desarrollo · servidor de verdad", "Cambio importante: desde aquí tus programas se conectan a PostgreSQL o MySQL (lo eliges tú) y las credenciales viven en un archivo .env. Te lo enseño (→ o Enter)."));
                p.Add(new("PanelExplorador", "1 · El archivo .env", "En el proyecto verás un .env con líneas CLAVE=valor (por ejemplo DB_URL=postgres://usuario:clave@127.0.0.1:55432/base). Tu código lo lee en vez de llevar la contraseña escrita. Al lado tendrás .env.ejemplo (sin secretos) y .gitignore."));
                p.Add(new("", "Reglas del .env", "1) El .env NUNCA se sube al repositorio: va en .gitignore. 2) Lo que se comparte es .env.ejemplo, con los nombres pero sin los valores. 3) Jamás imprimas ni registres (log) una contraseña. 4) Si una clave se filtra, se ROTA: se cambia en el servidor y en el .env."));
                p.Add(new("BarraIde", "2 · Motor y base", "En la barra eliges el motor (PostgreSQL o MySQL) y tienes «♻ Restablecer BD» para devolver la base al estado inicial de la misión si un programa la deja mal."));
                p.Add(new("PanelEditor", "3 · Consultas seguras", "Con un servidor de verdad la inyección SQL es real: datos SIEMPRE con parámetros (? y una lista), nunca concatenando texto. El linter y el hover te recuerdan la firma de cada método de la conexión."));
                p.Add(new("PanelOficina", "4 · Los racks", "Mis programadores repiten en los racks cada consulta que tu programa lanzó contra el servidor, para que veas qué hace el ORM por debajo."));
                p.Add(new("PanelTerminalIde", "5 · SQL ejecutado y base de datos", "La pestaña SQL EJECUTADO enseña todo lo que llegó al servidor; BASE DE DATOS, cómo han quedado las tablas. Si algo no cuadra, empieza por ahí."));
                p.Add(new("", "A partir de ahora…", "El equipo crece y el banco es un objetivo. Cuando avances en esta sub-etapa pueden saltar incidentes de seguridad: lee los avisos, busca por dónde entran y parchea con lo que has aprendido."));
                break;

            case "scripting-4":
                p.Add(new("", "Jefe de desarrollo · la web del banco", "Ahora construyes la API pública con Forja y la apoyas en Redis. Te enseño la estructura (→ o Enter)."));
                p.Add(new("PanelExplorador", "1 · Estructura de un proyecto Forja", "config/db.nx (conexión), app/modelos (el ORM), app/controladores (qué responde cada ruta), app/middleware, rutas/web.nx (qué URL llama a qué controlador). Como en Laravel: cada cosa en su carpeta."));
                p.Add(new("PanelEditor", "2 · Controladores y rutas", "Ruta.get(\"/cuentas/{id}\", \"CuentaControlador@mostrar\") conecta la URL con un método que recibe (self, req, id) y devuelve respuesta.json(...) o respuesta.error(\"…\", 404). Pasa el ratón por cualquier método para ver su ayuda."));
                p.Add(new("PanelTerminalIde", "3 · El tráfico", "Al ejecutar (F5) se lanza tráfico simulado contra tu API. Aquí ves cada petición con su código de respuesta: 200 bien, 404 no existe, 4xx error del cliente, 500 fallo tuyo."));
                p.Add(new("", "Redis y el .env", "REDIS_URL vive en el .env, igual que DB_URL. Redis sirve para lo rápido y temporal: contadores, caché de respuestas, límite de peticiones por IP (middleware \"limite\")."));
                p.Add(new("BarraIde", "4 · Restablecer", "Si una prueba te deja la base mal, «♻ Restablecer BD» la devuelve al estado inicial."));
                p.Add(new("", "Bajo ataque", "Una web pública recibe atacantes: inyección SQL, fuerza bruta, peticiones masivas… Cuando salte un incidente, mira el tráfico, localiza la ruta atacada y parchéala: parámetros, lista blanca, escapar HTML, límite de peticiones."));
                break;

            default: // scripting (sub-etapa 1)
                p.Add(new("", "Jefe de desarrollo", "Esto es el IDE de Nexo, donde escribirás los programas del banco. Te enseño el puesto en un minuto (→ o Enter)."));
                p.Add(new("PanelMision", "1 · La misión", "Historia, tarea, objetivos y pistas. También tienes las pestañas CLASE (la lección), LENGUAJE (qué partes de Nexo tienes desbloqueadas) y AYUDA."));
                p.Add(new("PanelExplorador", "2 · El proyecto", "Los archivos de la misión. Ábrelos con un clic. Los archivos y la base de datos SOBREVIVEN al cerrar el juego: eso es la memoria persistente."));
                p.Add(new("PanelEditor", "3 · El editor", "Colorea cada variable según su TIPO, subraya con ~~~ los errores (rojo), avisos (amarillo) y consejos; Tab acepta el texto gris difuminado y al pasar el ratón por una función ves qué es y cómo se usa."));
                p.Add(new("", "Lo básico de Nexo", "let x: int = 5; declara una variable (const si no cambia). fn nombre(a: str) -> int { … } define funciones. use fs; o use db; importa módulos. Cada sentencia termina en ;. Las f-strings: f\"Hola {nombre}\"."));
                p.Add(new("BotonEjecutar", "4 · Ejecutar", "▶ Ejecutar (o F5) corre el programa. «Reiniciar BD» deja la base como al empezar antes de cada ejecución, y «♻ Restablecer BD» la repara si un programa la estropea."));
                p.Add(new("PanelOficina", "5 · El centro de desarrollo", "Mis programadores repiten en los racks cada consulta SQL que lanzó tu programa: ves qué hizo de verdad tu código."));
                p.Add(new("PanelTerminalIde", "6 · Terminal y problemas", "TERMINAL: lo que imprime tu programa. PROBLEMAS: errores con archivo y línea. SQL EJECUTADO y BASE DE DATOS: qué llegó a la base y cómo ha quedado."));
                p.Add(new("", "¡A programar!", "Lee la tarea, escribe poco a poco y ejecuta a menudo. Un error en rojo no es un fracaso: dice el archivo, la línea y qué falla."));
                break;
        }
        return p;
    }
}
