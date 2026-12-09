# 08 · Scripting: el lenguaje Nexo y el centro de desarrollo

En la última etapa dejas la terminal de SQL y **programas**: scripts, aplicaciones y la web del banco, en
**Nexo**, un lenguaje propio del juego parecido a Python/JavaScript. Tu código habla con las bases de datos y la
oficina del **centro de desarrollo** repite cada sentencia SQL que lanzó tu programa. Te guía el **jefe de
desarrollo**.

Referencia completa del lenguaje: [`SQLQuest/Services/Nexo/REFERENCIA.md`](../SQLQuest/Services/Nexo/REFERENCIA.md)
(en el IDE, pestaña **LENGUAJE**).

## El IDE

```
┌ EXPLORADOR ──────┬ CENTRO DE DESARROLLO (oficina, plegable) ─┬ MISIÓN · CLASE · LENGUAJE · AYUDA ┐
│ main.nx          │ pestañas de archivos                       │ historia, tarea, objetivos         │
│ app/…  rutas/…   │ EDITOR (linter, Tab, colores por tipo)     │                                    │
│ ♻ Restaurar      │ TERMINAL · PROBLEMAS · SQL EJECUTADO ·     │                                    │
│   proyecto       │ BASE DE DATOS · TRÁFICO HTTP               │                                    │
└──────────────────┴────────────────────────────────────────────┴────────────────────────────────────┘
```

- **▶ Ejecutar (F5)** corre el archivo de entrada (`main.nx`) o, en las misiones web, arranca tu app y le lanza
  el **tráfico simulado** (pestaña TRÁFICO HTTP: cada petición con su respuesta).
- **■ Detener** corta un programa colgado (los bucles infinitos se paran solos con `ErrorLimite`).
- **💾** / `Ctrl+S` guarda. **♻ Restaurar proyecto** devuelve los archivos al estado inicial de la misión.
- **Reiniciar BD** (casilla): si está marcada, la base se recrea antes de cada ejecución.
- **♻ Restablecer BD**: recrea la base de datos de la misión a su estado inicial cuando una ejecución mala ha
  borrado o estropeado datos (un `DELETE` sin `WHERE`, una importación a medias…). Funciona igual con el archivo
  SQLite que con la base de PostgreSQL/MySQL de la misión. Tu código no se toca.
- **SQL EJECUTADO** lista cada consulta que lanzó tu programa con sus parámetros; **BASE DE DATOS** muestra las tablas.
- **PROBLEMAS** recoge los errores del analizador con archivo, línea y columna.

## Lo básico del lenguaje

```nexo
use db;                                   // importar un módulo
const IVA: float = 0.21;                  // constante con tipo
let saldo = 1200;                         // variable (tipo deducido: int)
fn interes(s: float) -> float { return s * 0.05; }
for c in clientes { print(f"{c['nombre']}: {c['saldo']:.2f}"); }
try { … } catch ErrorConexion as e { log.aviso(e.mensaje); }
class Cuenta { fn __init(self, saldo) { self.saldo = saldo; } }
let tipo = "VIP" if saldo > 10000 else "normal";               // ternario (x if cond else y)
let negativos = [c for c in cuentas if c["saldo"] < 0];      // lista por comprensión
let nombres = {c["id"]: c["nombre"] for c in clientes};      // diccionario por comprensión
```

Módulos de la biblioteca: `fs`, `json`, `csv`, `tiempo`, `mates`, `log`, `seguridad`, `db`, `redis`, `orm`,
`forja`, `http`, `entorno` (lee el `.env`) (algunos se **desbloquean** al avanzar; si usas uno bloqueado el editor te lo dice).

## Hablar con la base de datos

```nexo
use db;
let c = db.conectar("sqlite://banco.db");          // o postgres://…, mysql://…
let ricos = c.consultar("SELECT nombre FROM clientes WHERE saldo > ?", [1000]);   // SIEMPRE con parámetros
c.transaccion(fn() {
    c.ejecutar("UPDATE cuentas SET saldo = saldo - ? WHERE id = ?", [100, 1]);
    c.ejecutar("UPDATE cuentas SET saldo = saldo + ? WHERE id = ?", [100, 2]);
});
```

- **Nunca** construyas SQL sumando textos con datos del usuario: eso es **inyección SQL**. Usa `?` con una lista o
  `:nombre` con un diccionario.
- Desde la **sub-etapa 3** la URL de la base no se escribe en el código: sale del archivo `.env`
  (`entorno.requerir("DB_URL")`) y apunta a **PostgreSQL o MySQL**, el que elijas. Ver
  [09 · Seguridad, .env e incidentes](09-seguridad-env-incidentes.md).

## El framework Forja (estilo Laravel)

Un proyecto Forja tiene esta estructura:

```
config/db.nx               la conexión (const CONEXION = …)
app/modelos/*.nx           modelos del ORM (class Cliente extends Modelo)
app/controladores/*.nx     controladores (fn mostrar(self, req, id))
app/middleware/*.nx        middlewares (fn manejar(self, req, siguiente))
app/comandos/*.nx          comandos de consola (static firma = "clientes:informe")
rutas/web.nx               Ruta.get("/clientes/{id}", "ClienteControlador@mostrar")
migraciones/*.nx           cambios del esquema, en orden
semillas/*.nx              datos iniciales
```

En los archivos de una app ya tienes `Ruta`, `respuesta`, `Comando`, `Controlador`, `Modelo` y `Campo` sin
importarlos. Las respuestas: `respuesta.json(datos, 201)`, `respuesta.error("No existe", 404)`… Middlewares
integrados: `"limite"` (máximo de peticiones por IP, responde 429) y `"cache"`.

## El ORM

```nexo
class Cliente extends Modelo {
    static tabla = "clientes";
    static campos = { "nombre": Campo.texto(nulo=false), "email": Campo.texto(unico=true) };
    fn cuentas(self) { return self.tiene_muchos(Cuenta, "cliente_id"); }
}
let ana = Cliente.crear({"nombre": "Ana", "email": "ana@x.com"});
Cuenta.donde("saldo > ?", [100]).ordenar("saldo", "DESC").limite(5).obtener();
```

Cuidado con el **problema N+1** (una consulta por cada fila de una lista): la oficina lo deja a la vista cuando
ves a los programadores ir y venir 31 veces al rack.

## El editor de Nexo

- **Colores por tipo**: int verde, float verde agua, str naranja, bool azul, list violeta, dict amarillo; funciones,
  clases y módulos con su color; las constantes en negrita.
- **Linter**: errores de sintaxis, variables no declaradas o sin usar, constantes reasignadas, tipo anotado que no
  coincide (`let total: str = 5`) y características aún bloqueadas.
- **Importaciones**: resuelve los `use` como el intérprete (`use app.modelos.Cuenta;` → `app/modelos/Cuenta.nx`).
  Avisa si el archivo no existe o si el módulo no define el nombre que importas. Conoce la herencia
  (`Cuenta.buscar` muestra la ayuda de `Modelo.buscar`).
- **Tarjeta al pasar el ratón**: firma, qué hace, qué devuelve y ejemplo de funciones, métodos, módulos y de tus
  propias funciones (pon un comentario `//` encima y saldrá en la tarjeta).
- **Tab** acepta la sugerencia gris, también después del punto (`partes.fil` → `filtrar`).

## Errores típicos

| Error | Qué significa | Qué hacer |
|---|---|---|
| `ErrorNombre` | Variable o módulo no definido | Declárala con `let` o impórtala con `use` (el linter ya lo subraya) |
| `ErrorTipo` | Tipo equivocado | Mira la tarjeta del ratón: dice qué tipo espera |
| `ErrorClave` | La clave no está en el diccionario | `d.obtener("k", defecto)` |
| `ErrorDB` / `ErrorIntegridad` | El SQL falló o violó una restricción | Lee el mensaje; mira SQL EJECUTADO |
| `ErrorConexion` | El servidor no responde | Revisa `.env`; en las misiones de failover, usa la réplica |
| `ErrorSeguridad` | Ruta fuera de la carpeta o valor no permitido | Rutas relativas sin `..`; lista blanca |
| `ErrorLimite` | Bucle infinito | Revisa la condición de salida del `while` |
