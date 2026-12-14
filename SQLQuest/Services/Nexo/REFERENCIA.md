# Referencia del lenguaje Nexo

Nexo es el lenguaje de programación de SQLQuest. Mezcla ideas de PHP y Python: tipado dinámico con
anotaciones de tipo opcionales (comprobadas al ejecutar), orientación a objetos completa y una biblioteca
pensada para trabajar con bases de datos como en una aplicación real.

Los archivos usan la extensión `.nx`.

---

## 1. Lo básico

```nexo
// comentario de una línea
# también es un comentario
/* comentario
   de varias líneas */

print("Hola, mundo");
```

- **Cada sentencia termina en `;`** (como en PHP, C o Java). Si falta, el error te dirá la línea.
- Los bloques van entre llaves `{ }`.
- Las mayúsculas importan: `nombre` y `Nombre` son distintos.

### Variables y constantes

```nexo
let nombre = "Ana";           // variable (su tipo puede cambiar)
let edad: int = 30;           // con tipo: solo admitirá enteros
let saldo: float = 0;         // un int se convierte a float automáticamente → 0.0
let apodo: str? = null;       // «?» permite null
const LIMITE = 1000;          // constante: no se puede reasignar
```

Para cambiar una variable ya declarada se escribe sin `let`: `edad = 31;`.
Usar una variable sin declararla antes con `let` es un error (`ErrorNombre`).

### Tipos

| Tipo    | Ejemplos                        | Notas |
|---------|---------------------------------|-------|
| `int`   | `42`, `-7`, `1_000_000`         | Enteros de 64 bits |
| `float` | `3.14`, `2.0`, `1e3`            | Decimales (doble precisión) |
| `str`   | `"hola"`, `'hola'`, `"""varias líneas"""` | Texto |
| `bool`  | `true`, `false`                 | |
| `null`  | `null`                          | Ausencia de valor |
| `list`  | `[1, 2, 3]`                     | Lista ordenada |
| `dict`  | `{"clave": "valor"}`            | Diccionario clave → valor |
| `fn`    | `fn(x) => x * 2`                | Funciones |

En las anotaciones también puedes usar `any` (cualquier cosa), `num` (int o float), `void` (no devuelve nada),
`rango`, el nombre de una clase (`Cuenta`) y tipos genéricos informativos como `list[int]` (solo se comprueba `list`).

Las clases internas de la biblioteca también son tipos, sin importarlas: `Conexion` (lo que devuelve
`db.conectar`), `Sentencia` (`c.preparar`), `Consulta` (`Modelo.donde`), `Redis`, `Solicitud`, `Respuesta`,
`Esquema`, `Modelo`, `Campo`, `Comando`, `Controlador` y `Ruta`:

```nexo
use db;
fn contar(c: Conexion) -> int { return c.valor("SELECT COUNT(*) FROM clientes"); }
let c: Conexion = db.conectar("sqlite://banco.db");
```

El editor comprueba los tipos anotados mientras escribes (valores iniciales, asignaciones, argumentos, `return` y
campos de clase) y avisa de lo mismo que daría `ErrorTipo` al ejecutar.

### Operadores

| Operador | Significado |
|----------|-------------|
| `+ - * /` | Suma, resta, multiplicación, división (`/` siempre da float: `7 / 2` → `3.5`) |
| `div` | División entera: `7 div 2` → `3` |
| `%` | Resto: `7 % 3` → `1` |
| `**` | Potencia: `2 ** 10` → `1024` |
| `== != < <= > >=` | Comparación |
| `and` / `&&`, `or` / `||`, `not` / `!` | Lógicos |
| `in`, `not in` | Pertenencia: `3 in lista`, `"a" in "casa"`, `"k" in dic` |
| `??` | Valor por defecto si es null: `nombre ?? "anónimo"` |
| `?.` | Navegación segura: `cliente?.nombre` da null si `cliente` es null |
| `x if cond else y` | Condicional en una expresión (ternario): `"VIP" if saldo > 10000 else "normal"` |
| `[e for x in lista if cond]` | Lista por comprensión: `[c for c in cuentas if c["saldo"] < 0]` |
| `{k: v for k, v in dic if cond}` | Diccionario por comprensión: `{k: v * 1.21 for k, v in precios}` |
| `a..b`, `a..=b` | Rangos: `0..5` es 0,1,2,3,4; `0..=5` incluye el 5 |
| `= += -= *= /= %= ??=` | Asignación |

### Comprensiones (como en Python)

```nexo
let items = [true, false, true];
let verdaderos = [item for item in items if item == true];   // [true, true]
let impares_x2 = [n * 2 for n in 0..10 if n % 2 == 1];      // [2, 6, 10, 14, 18]
let morosos = [c["nombre"] for c in clientes if c["saldo"] < 0];
let por_id = {c["id"]: c["nombre"] for c in clientes};       // diccionario id → nombre
let con_indice = [f"{i}: {x}" for i, x in ["a", "b"]];       // dos variables: índice y valor
```

El `if` del final es opcional y filtra; la variable del bucle solo existe dentro de los corchetes.

> Nota: `//` es un comentario, por eso la división entera es `div` (o `mates.entera(a, b)`).

Concatenar un texto con cualquier valor lo convierte en texto: `"Saldo: " + 10` → `"Saldo: 10"`.

**Valores «falsos»**: `false`, `null`, `0`, `0.0`, `""`, `[]` y `{}`. Todo lo demás es verdadero.

### Textos y f-strings

```nexo
let n = "Ana";
let s = 1234.5;
print(f"Hola {n}, tu saldo es {s:.2f}");      // Hola Ana, tu saldo es 1234.50
print(f"{n:>8}|{n:<8}|{s:,.2f}");             // alineación y separador de miles
print(f"{{llaves literales}}");
let sql = """
    SELECT *
    FROM clientes
""";
```

Formatos dentro de `{expr:formato}`: `.2f` (decimales), `>10` / `<10` / `^10` (alinear a un ancho),
`05` (rellenar con ceros), `,` (miles), `%` (porcentaje).

Escapes: `\n` (salto de línea), `\t` (tabulador), `\"`, `\'`, `\\`, `\uXXXX`.

---

## 2. Control de flujo

```nexo
if saldo > 1000 and activo {
    print("cliente VIP");
} elif saldo > 0 {            // también vale «else if»
    print("cliente normal");
} else {
    print("en números rojos");
}

while intentos < 3 { intentos += 1; }

for x in [1, 2, 3] { print(x); }
for i in 0..10 { print(i); }              // 0 a 9
for i, x in ["a", "b"] { print(i, x); }   // índice y valor
for clave, valor in {"a": 1} { print(clave, valor); }
for c in "hola" { print(c); }             // letra a letra

break;      // sale del bucle
continue;   // pasa a la siguiente vuelta
```

### match

```nexo
let texto = match codigo {
    200 => "OK",
    301 | 302 => "Redirección",
    400..500 => "Error del cliente",     // un rango
    _ => "Otro",                          // cualquier otro valor
};

match true {                              // truco: condiciones en cada brazo
    saldo > 1000 => print("alto"),
    saldo > 100 => { print("medio"); }
    _ => print("bajo"),
}
```

Los brazos se separan con comas; un brazo puede ser una expresión o un bloque `{ }`. Si un patrón es una clase,
comprueba si el valor es un objeto de esa clase.

---

## 3. Funciones

```nexo
fn saludar(nombre: str = "mundo", signo = "!") -> str {
    return f"Hola {nombre}{signo}";
}
saludar();                          // Hola mundo!
saludar("Ana");                     // Hola Ana!
saludar(signo="?", nombre="Eva");   // argumentos con nombre

fn sumar(...numeros) { return suma(numeros); }   // cantidad variable de argumentos
sumar(1, 2, 3);

let doble = fn(x) => x * 2;         // función anónima (lambda)
let triple = fn(x) { return x * 3; };

fn contador() {                     // closure: recuerda sus variables
    let n = 0;
    return fn() { n += 1; return n; };
}
```

Las funciones de nivel superior se pueden llamar antes de su definición.

---

## 4. Clases y objetos

```nexo
class Cuenta {
    pub saldo: float = 0;          // campo público (pub es opcional)
    priv pin: str = "0000";        // privado: solo accesible desde los métodos de la clase
    static total = 0;              // campo de la clase, compartido
    const BANCO = "Nexo";          // constante de clase

    fn __init(self, saldo: float) {            // constructor
        self.saldo = saldo;
        Cuenta.total += 1;
    }

    fn depositar(self, monto: float) -> void {
        if monto <= 0 { throw ErrorValor("monto inválido"); }
        self.saldo += monto;
    }

    static fn crear() { return Cuenta(0); }     // método estático

    fn __texto(self) { return f"Cuenta({self.saldo})"; }   // cómo se imprime
}

let c = Cuenta(100);        // estilo Python
let d = new Cuenta(50);     // estilo PHP, equivalente
c.depositar(25);
print(c);                   // Cuenta(125.0)
print(Cuenta.total);        // 2
```

- Los métodos de instancia reciben `self` como **primer parámetro**.
- Los campos con tipo se comprueban al asignar: `c.saldo = "mucho";` → `ErrorTipo`.
- Puedes añadir atributos nuevos a un objeto en cualquier momento (`c.alias = "x";`).

### Herencia e interfaces

```nexo
interface Repositorio {
    fn buscar(self, id);
    fn guardar(self, objeto);
}

class Ahorro extends Cuenta {
    fn depositar(self, monto) {
        super.depositar(monto * 1.01);       // llama al método del padre
    }
}

class RepoMemoria implements Repositorio {
    datos: dict = {};
    fn buscar(self, id) { return self.datos.obtener(id); }
    fn guardar(self, obj) { self.datos[obj.id] = obj; }
}
```

Si una clase dice `implements X` pero le falta un método (o tiene distinto número de parámetros),
se produce un `ErrorTipo` al definirla. `es_instancia(obj, Clase)` funciona también con interfaces.

---

## 5. Errores (excepciones)

```nexo
try {
    cuenta.depositar(-5);
} catch ErrorValor as e {
    print("Valor incorrecto:", e.mensaje);
} catch ErrorDB | ErrorConexion as e {
    print("Problema con la base de datos:", e.mensaje);
} catch e {                              // cualquier otro error
    print(tipo(e), e.mensaje, e.linea);
} finally {
    print("esto se ejecuta siempre");
}

class SaldoInsuficiente extends Error {
    fn __init(self, falta) {
        super.__init(f"faltan {falta} €");
        self.falta = falta;
    }
}
throw SaldoInsuficiente(30);
```

Todos los errores tienen `mensaje` y `linea`. Errores predefinidos:

| Error | Cuándo ocurre |
|-------|---------------|
| `Error` | Base de todos los errores |
| `ErrorValor` | Valor no válido (división entre cero, conversión imposible...) |
| `ErrorTipo` | Tipo incorrecto (anotaciones, operaciones entre tipos incompatibles) |
| `ErrorNombre` | Variable, módulo o nombre no definido |
| `ErrorAtributo` | El objeto no tiene ese atributo o método (o es null) |
| `ErrorAcceso` | Uso de un miembro `priv` desde fuera de su clase |
| `ErrorIndice` | Índice fuera de rango |
| `ErrorClave` | Clave inexistente en un diccionario |
| `ErrorAsercion` | Falló un `assert` |
| `ErrorRecursion` | Demasiadas llamadas anidadas |
| `ErrorDB` | Error de la base de datos (SQL incorrecto, tabla inexistente...) |
| `ErrorConexion` (es un `ErrorDB`) | No se pudo conectar / servidor caído |
| `ErrorIntegridad` (es un `ErrorDB`) | Violación de UNIQUE, NOT NULL, FOREIGN KEY o CHECK |
| `ErrorSeguridad` | Operación bloqueada (rutas fuera de la carpeta, valores no permitidos...) |
| `ErrorHttp` | Error HTTP: `ErrorHttp("No encontrado", 404)` tiene `estado` |
| `ErrorArchivo` | Archivo inexistente |

Los errores de la base de datos incluyen además `e.sql` con la consulta que falló.
`ErrorLimite` (bucle infinito) no se puede capturar.

---

## 6. Funciones incorporadas

| Función | Ejemplo | Resultado |
|---------|---------|-----------|
| `print(a, b, ..., sep=" ", fin="\n")` | `print("x", 1)` | escribe `x 1` |
| `input(mensaje)` | `let n = input("Nombre: ");` | texto introducido |
| `len(x)` | `len([1, 2])` | `2` |
| `str(x)`, `int(x)`, `float(x)`, `bool(x)` | `int("42")` | `42` |
| `tipo(x)` | `tipo(3.5)` | `"float"` (o el nombre de la clase) |
| `rango(a, b, paso)` | `rango(0, 10, 2)` | 0, 2, 4, 6, 8 |
| `lista(x)` | `lista(0..3)` | `[0, 1, 2]` |
| `min(...)`, `max(...)` | `max([3, 9, 2])` | `9` |
| `abs(x)`, `suma(lista)`, `redondear(x, dec)` | `redondear(2.567, 2)` | `2.57` |
| `es_instancia(obj, Clase)` | `es_instancia(c, Cuenta)` | `true` |
| `assert(cond, mensaje)` | `assert(saldo >= 0, "saldo negativo")` | lanza `ErrorAsercion` si es falso |

### Métodos de texto (`str`)

`mayus()`, `minus()`, `capitalizar()`, `recortar()`, `dividir(sep)`, `reemplazar(a, b)`, `contiene(s)`,
`empieza(s)`, `termina(s)`, `indice(s)` (-1 si no está), `longitud()`, `repetir(n)`, `invertir()`,
`es_numero()`, `rellenar(ancho, caracter, izquierda=false)`, `caracteres()`, `formato(...)`.

```nexo
"{} tiene {} años".formato("Ana", 30);          // Ana tiene 30 años
"{nombre}: {saldo:.2f}".formato(nombre="Ana", saldo=3.5);
"a,b,c".dividir(",");                           // ["a", "b", "c"]
texto[0]; texto[-1]; texto[1:4];                // índices y rebanadas
```

### Métodos de lista (`list`)

`agregar(x)` / `push(x)`, `quitar(x)` (por valor), `sacar(i=-1)` (por posición, devuelve el elemento),
`insertar(i, x)`, `contiene(x)`, `indice(x)`, `ordenar(clave=fn, inverso=false)`, `mapear(fn)`, `filtrar(fn)`,
`reducir(fn, inicial)`, `unir(sep)`, `longitud()`, `invertir()`, `copiar()`, `primero()`, `ultimo()`,
`extender(otra)`, `vaciar()`, `contar(x)`, `todos(fn)`, `alguno(fn)`, `buscar(fn)`, `sumar()`.

```nexo
let l = [3, 1, 2];
l.ordenar();                                  // [1, 2, 3]
l.mapear(fn(x) => x * 10);                    // [10, 20, 30]
l.filtrar(fn(x) => x > 1);                    // [2, 3]
l.reducir(fn(acc, x) => acc + x, 0);          // 6
personas.ordenar(fn(p) => p["edad"], inverso=true);
l[1:3]; l[-1]; [1, 2] + [3]; [0] * 3;
```

### Métodos de diccionario (`dict`)

`claves()`, `valores()`, `items()` (lista de pares `[clave, valor]`), `tiene(k)`, `obtener(k, defecto)`,
`quitar(k)`, `poner(k, v)`, `longitud()`, `copiar()`, `fusionar(otro)`, `vaciar()`.

```nexo
let d = {"nombre": "Ana", "edad": 30};
d["ciudad"] = "Madrid";
d["nombre"];                    // "Ana"
d.obtener("pais", "España");    // "España" (si no existe)
```

---

## 7. Módulos e importaciones

```nexo
use db;                          // módulo de la biblioteca estándar
use orm.{Modelo, Campo};         // importar nombres concretos
use forja.Ruta;
use app.modelos.Cliente;         // archivo del proyecto: app/modelos/Cliente.nx
use app.util.{formatear, IVA};   // nombres definidos en app/util.nx
use app.util as u;               // con alias
```

La ruta de un archivo del proyecto se escribe con puntos: `app.modelos.Cliente` → `app/modelos/Cliente.nx`.
Si el archivo define algo con el mismo nombre (la clase `Cliente`), se importa eso; si no, el módulo entero.

---

## 8. Biblioteca estándar

> Algunas partes del lenguaje y módulos se **desbloquean** al avanzar en el juego. Si usas algo bloqueado
> verás: *Aún no has desbloqueado «class». Completa más misiones para usarlo.*

### `fs` — archivos (memoria persistente)

Las variables desaparecen al terminar el programa; los archivos y las bases de datos **persisten**.
Todas las rutas son relativas a la carpeta de la misión (no se permite `..` ni rutas absolutas → `ErrorSeguridad`).

```nexo
use fs;
fs.escribir("notas/hoy.txt", "Hola");       // crea carpetas si hace falta
fs.agregar("notas/hoy.txt", "\nOtra línea");
print(fs.leer("notas/hoy.txt"));
fs.lineas("notas/hoy.txt");                 // lista de líneas
fs.existe("notas/hoy.txt");                 // true
fs.listar("notas");                         // ["hoy.txt"]  (las carpetas acaban en "/")
fs.crear_carpeta("copias");
fs.borrar("notas/hoy.txt");
```

### `json`

```nexo
use json;
let texto = json.codificar({"id": 1, "tags": ["a", "b"]});       // {"id":1,"tags":["a","b"]}
let bonito = json.codificar(datos, 2);                            // con sangría
let datos = json.decodificar("{\"id\": 1}");
```

Los objetos se convierten en su diccionario de atributos públicos (los modelos del ORM, en sus columnas).

### `csv`

```nexo
use csv;
let filas = csv.leer("clientes.csv");                   // lista de dicts usando la cabecera
let filas2 = csv.leer("datos.csv", separador=";", convertir=true);   // convertir: números como números
csv.escribir("salida.csv", [{"id": 1, "nombre": "Ana"}]);
csv.desde_texto("a,b\n1,2");
```

### `tiempo`

```nexo
use tiempo;
tiempo.ahora();           // "2025-03-01T10:30:00"
tiempo.hoy();             // "2025-03-01"
tiempo.marca();           // milisegundos desde 1970 (para medir duraciones)
tiempo.formatear(tiempo.marca(), "dd/MM/yyyy HH:mm");
tiempo.dormir(10);        // pausa (máximo 50 ms en el juego)
```

### `mates`

```nexo
use mates;
mates.redondear(3.14159, 2);   // 3.14
mates.raiz(16);                // 4.0
mates.potencia(2, 8);          // 256
mates.piso(2.7); mates.techo(2.1);   // 2, 3
mates.abs(-5); mates.max(1, 9, 3); mates.min([4, 2]);
mates.entera(7, 2);            // 3
mates.aleatorio(1, 6);         // entero entre 1 y 6 (ambos incluidos)
mates.aleatorio();             // decimal entre 0 y 1
mates.elegir(["a", "b"]);
mates.PI; mates.E;
```

### `log`

```nexo
use log;
log.info("Servidor iniciado");     // [INFO] Servidor iniciado
log.aviso("Disco casi lleno");     // [AVISO] ...
log.error("No se pudo conectar");  // [ERROR] ...
log.depurar("x =", x);             // [DEPURAR] ...
```

### `seguridad`

```nexo
use seguridad;
let h = seguridad.hash("clave123");          // PBKDF2 con sal → "pbkdf2_sha256$..."
seguridad.verificar("clave123", h);          // true
seguridad.sha256("texto");                   // hash rápido (NO para contraseñas)
seguridad.token();                           // token aleatorio
seguridad.escapar_html("<script>");          // &lt;script&gt;
seguridad.es_entero("42");                   // true
seguridad.es_email("a@b.com");               // true
let col = seguridad.lista_blanca(orden, ["nombre", "saldo"]);   // ErrorSeguridad si no está
let col2 = seguridad.lista_blanca(orden, ["nombre"], "nombre");  // o valor por defecto
```

### `db` — bases de datos SQL

```nexo
use db;
let c = db.conectar("sqlite://banco.db");                          // archivo en la carpeta de la misión
let m = db.conectar("sqlite://:memory:");                          // base en memoria
let pg = db.conectar("postgres://usuario:clave@127.0.0.1:5432/banco");
let my = db.conectar("mysql://usuario:clave@127.0.0.1:3306/banco");
let p = db.principal();                // conexión que prepara la misión
let r = db.nombrada("replica");        // conexión con nombre (varias bases)
print(c.motor);                        // "sqlite", "postgres" o "mysql"
```

Métodos de una conexión:

| Método | Devuelve |
|--------|----------|
| `consultar(sql, params?)` | lista de filas (cada fila es un dict columna → valor) |
| `uno(sql, params?)` | la primera fila (dict) o `null` |
| `valor(sql, params?)` | el primer valor de la primera fila |
| `ejecutar(sql, params?)` | número de filas afectadas (INSERT/UPDATE/DELETE/CREATE...) |
| `insertar_id()` | id generado por el último INSERT |
| `transaccion(fn)` | ejecuta `fn` dentro de BEGIN/COMMIT; si hay error hace ROLLBACK y relanza |
| `iniciar()`, `confirmar()`, `revertir()` | control manual de transacciones |
| `en_transaccion()` | true si hay una transacción abierta |
| `preparar(sql)` | sentencia preparada con `ejecutar(params)`, `consultar(params)`, `uno(params)`, `valor(params)` |
| `tablas()` | lista de tablas |
| `cerrar()` | cierra la conexión |

**Parámetros** (la forma segura de meter datos en SQL):

```nexo
c.consultar("SELECT * FROM clientes WHERE saldo > ? AND ciudad = ?", [100, "Madrid"]);
c.ejecutar("INSERT INTO clientes (nombre, email) VALUES (:nombre, :email)", {"nombre": "Ana", "email": "a@x.com"});
```

- `?` con una **lista** de valores (en orden), o `:nombre` con un **diccionario**.
- Nexo los traduce al formato de cada motor (SQLite, PostgreSQL o MySQL).
- ⚠️ **Inyección SQL**: construir la consulta concatenando texto (`"... WHERE nombre = '" + entrada + "'"`)
  funciona, pero permite que un atacante cambie la consulta. Usa siempre parámetros.

```nexo
c.transaccion(fn() {
    c.ejecutar("UPDATE cuentas SET saldo = saldo - ? WHERE id = ?", [100, 1]);
    c.ejecutar("UPDATE cuentas SET saldo = saldo + ? WHERE id = ?", [100, 2]);
});   // o se hacen las dos, o ninguna
```

Todo el SQL que ejecuta tu programa se muestra en el panel «SQL ejecutado» del juego.

**Varias bases / failover**: si un servidor está caído, conectar lanza `ErrorConexion`:

```nexo
let c = null;
try { c = db.principal(); }
catch ErrorConexion { log.aviso("principal caída, usando réplica"); c = db.nombrada("replica"); }
```

### `redis` — caché y estructuras en memoria

```nexo
use redis;
let r = redis.conectar();
r.poner("clave", "valor");             // SET   (también r.set)
r.poner("sesion:1", "Ana", 60);        // SET con caducidad de 60 s
r.obtener("clave");                    // GET   (también r.get) → siempre devuelve texto o null
r.existe("clave"); r.borrar("clave"); r.expirar("clave", 30); r.ttl("clave");
r.incr("visitas"); r.incr("visitas", 5); r.decr("stock");
r.hset("usuario:1", {"nombre": "Ana", "edad": 30}); r.hget("usuario:1", "nombre"); r.hgetall("usuario:1");
r.lpush("cola", "a"); r.rpush("cola", "b"); r.lrange("cola", 0, -1); r.lpop("cola"); r.llen("cola");
r.sadd("tags", "sql", "nosql"); r.smembers("tags"); r.sismember("tags", "sql");
r.zadd("ranking", 100, "ana"); r.zrevrange("ranking", 0, 2); r.zrange("ranking", 0, -1, con_puntos=true);
r.claves("sesion:*"); r.vaciar();
r.comando("SET", "x", "1", "NX");      // cualquier comando Redis
```

Redis guarda textos: `r.obtener("visitas")` devuelve `"6"`; usa `int(...)` para operar.

### `orm` — Active Record

Un ORM convierte tablas en clases y filas en objetos, y escribe el SQL por ti.

```nexo
use db;
use orm.{Modelo, Campo};
use orm;

class Cliente extends Modelo {
    static tabla = "clientes";
    static campos = {
        "id": Campo.entero(pk=true),                 // si no hay pk, se añade «id» automáticamente
        "nombre": Campo.texto(nulo=false),
        "email": Campo.texto(unico=true),
        "vip": Campo.booleano(defecto=false),
    };
    fn cuentas(self) { return self.tiene_muchos(Cuenta, "cliente_id"); }
}

class Cuenta extends Modelo {
    static tabla = "cuentas";
    static campos = {
        "cliente_id": Campo.foranea("clientes"),
        "saldo": Campo.decimal(defecto=0),
    };
    fn cliente(self) { return self.pertenece_a(Cliente, "cliente_id"); }
}

orm.usar(db.conectar("sqlite://banco.db"));
orm.migrar([Cliente, Cuenta]);                 // CREATE TABLE IF NOT EXISTS ...

let ana = Cliente.crear({"nombre": "Ana", "email": "ana@x.com"});    // INSERT
let luis = Cliente.crear(nombre="Luis", email="luis@x.com");         // también con argumentos con nombre
print(ana.id);

let x = Cliente.buscar(1);           // SELECT ... WHERE id = ?   (null si no existe)
x.nombre = "Ana B";
x.guardar();                          // UPDATE
x.borrar();                           // DELETE

Cliente.todos();
Cuenta.donde("saldo > ?", [100]).ordenar("saldo", "DESC").limite(5).obtener();
Cuenta.donde({"cliente_id": 1}).contar();
Cliente.donde("nombre LIKE ?", ["A%"]).primero();
Cuenta.donde("saldo < ?", [0]).actualizar({"bloqueada": true});
Cuenta.donde("saldo = 0").borrar();
print(Cuenta.donde("saldo > ?", [100]).sql());      // muestra el SQL sin ejecutarlo

print(orm.sql_generado());            // lista con todo el SQL que ha generado el ORM
orm.transaccion(fn() { ... });
```

Tipos de campo: `Campo.entero()`, `Campo.texto()`, `Campo.decimal()` (o `real`), `Campo.booleano()`,
`Campo.fecha()`, `Campo.foranea("tabla")`. Opciones: `pk`, `nulo` (por defecto `true`), `unico`, `defecto`, `ref`.

Métodos de clase: `crear(datos)`, `buscar(id)`, `buscar_o_fallar(id)` (lanza `ErrorHttp` 404), `todos()`,
`donde(...)`, `ordenar(...)`, `limite(n)`, `primero()`, `contar()`, `consulta()`.
Métodos de objeto: `guardar()`, `borrar()`, `refrescar()`, `a_dict()`, `tiene_muchos(Clase, fk)`,
`tiene_uno(Clase, fk)`, `pertenece_a(Clase, fk)`.
Consulta encadenable: `donde`, `ordenar`, `limite`, `desplazar`, `obtener`/`todos`, `primero`, `contar`,
`existe`, `actualizar(datos)`, `borrar()`, `sql()`.

El ORM convierte los valores al tipo de cada columna (por ejemplo, el texto `"150.5"` de un CSV a decimal)
y valida los nombres de columnas en `ordenar(...)` para evitar inyecciones.

**Repoblar una base desde archivos (seeder)**:

```nexo
use csv;
for fila in csv.leer("datos/clientes.csv") { Cliente.crear(fila); }
```

### `forja` — framework web y de consola

Forja es un framework inspirado en Laravel. Un proyecto Forja tiene esta estructura:

```
config/db.nx               const CONEXION = "sqlite://banco.db";
app/modelos/*.nx           modelos del ORM
app/controladores/*.nx     controladores
app/middleware/*.nx        middlewares propios
app/comandos/*.nx          comandos de consola
rutas/web.nx               rutas
vistas/*.html              plantillas HTML (respuesta.vista)
publico/                   archivos estáticos: css, js, imágenes (se sirven tal cual)
migraciones/*.nx           cambios del esquema, en orden de nombre
semillas/*.nx              datos iniciales
```

En los archivos de una app Forja ya están disponibles `Ruta`, `respuesta`, `Comando`, `Modelo` y `Campo`.

**Rutas** (`rutas/web.nx`):

```nexo
Ruta.get("/clientes", "ClienteControlador@indice").middleware("cache", 30);
Ruta.get("/clientes/{id}", "ClienteControlador@mostrar");
Ruta.post("/clientes", "ClienteControlador@crear").middleware("SoloAdmin");
Ruta.put("/clientes/{id}", "ClienteControlador@actualizar");
Ruta.delete("/clientes/{id}", "ClienteControlador@borrar");
Ruta.get("/hola", fn(req) => respuesta.texto("¡Hola!"));
Ruta.middleware("limite", 60, 60);      // middleware global: 60 solicitudes por minuto e IP
```

**Controladores** (`app/controladores/ClienteControlador.nx`):

```nexo
use app.modelos.Cliente;

class ClienteControlador {
    fn indice(self, req) {
        return respuesta.json(Cliente.todos());
    }
    fn mostrar(self, req, id) {                 // los parámetros de la ruta llegan después de req
        return respuesta.json(Cliente.buscar_o_fallar(id));
    }
    fn crear(self, req) {
        let c = Cliente.crear({"nombre": req.entrada("nombre"), "email": req.entrada("email")});
        return respuesta.json(c, 201);
    }
}
```

La solicitud `req` tiene: `req.metodo`, `req.ruta`, `req.ip`, `req.query`, `req.cuerpo`, `req.cabeceras`,
`req.param("id")`, `req.entrada("campo", defecto)` (cuerpo o query), `req.tiene("campo")`, `req.todo()`,
`req.cabecera("Authorization")`.

Respuestas: `respuesta.json(datos, estado=200)`, `respuesta.texto(txt, estado=200)`, `respuesta.html(html)`,
`respuesta.vista("carpeta/plantilla", {datos}, estado=200)` (ver **Plantillas**), `respuesta.error(mensaje, estado=400)`,
`respuesta.vacia(204)`, `respuesta.redirigir(url)`.
Una respuesta tiene `estado`, `cuerpo`, `tipo` y `cabeceras` (dict). Si el controlador devuelve un dict, lista
u objeto, se envía como JSON; un texto se envía como texto. Lanzar `ErrorHttp("mensaje", 404)` responde con
ese código; cualquier otro error no capturado responde 500.

**Middlewares**: una clase con `fn manejar(self, req, siguiente)`:

```nexo
class SoloAdmin {
    fn manejar(self, req, siguiente) {
        if req.cabecera("X-Rol") != "admin" { return respuesta.error("Prohibido", 403); }
        let r = siguiente(req);           // continúa hacia el controlador
        r.cabeceras["X-Admin"] = "si";
        return r;
    }
}
```

Integrados: `"limite"` (máximo N solicitudes por IP cada S segundos usando Redis → responde 429) y
`"cache"` (guarda en Redis las respuestas GET durante N segundos; cabecera `X-Cache: HIT/MISS`).

**Migraciones** (`migraciones/2024_01_01_crear_clientes.nx`):

```nexo
class CrearClientes {
    fn subir(self, esquema) {
        esquema.crear("clientes", fn(t) {
            t.id();
            t.texto("nombre");
            t.texto("email").unico().nulo();
            t.decimal("saldo").defecto(0);
            t.booleano("activo").defecto(true);
            t.foranea("sucursal_id", "sucursales");
            t.marcas_tiempo();               // creado_en, actualizado_en
        });
    }
}
```

La `t` es un `Plano` (la tabla que estás definiendo): `t.id(nombre="id")`, `t.entero(n)`, `t.texto(n)`, `t.decimal(n)`,
`t.booleano(n)`, `t.fecha(n)`, `t.foranea(n, tabla)` y `t.marcas_tiempo()`. Cada uno (menos `marcas_tiempo`) devuelve la
`Columna` creada, que se encadena con `.nulo()`, `.unico()` y `.defecto(valor)`.
Las columnas son NOT NULL salvo que uses `.nulo()`. También: `esquema.eliminar("tabla")`, `esquema.existe("tabla")`,
`esquema.sql("ALTER TABLE ...")`. Las migraciones aplicadas se guardan en la tabla `migraciones`.

**Semillas** (`semillas/clientes.nx`):

```nexo
use csv;
use app.modelos.Cliente;
fn ejecutar() {
    for fila in csv.leer("datos/clientes.csv") { Cliente.crear(fila); }
}
```

**Comandos de consola** (`app/comandos/Informe.nx`), como los de Artisan:

```nexo
use app.modelos.Cliente;
class InformeClientes extends Comando {
    static firma = "clientes:informe";
    fn manejar(self, args) {
        self.info(f"Hay {Cliente.contar()} clientes");
        self.tabla(["id", "nombre"], Cliente.todos());
    }
}
```

Métodos de `Comando`: `linea(texto)`, `info(texto)`, `error(texto)`, `tabla(cabeceras, filas)`.

#### Plantillas (`vistas/*.html`)

`respuesta.vista("clientes/indice", {"clientes": Cliente.todos(), "titulo": "Clientes"})` pinta
`vistas/clientes/indice.html` con esos datos y responde HTML. El nombre va sin `vistas/` y sin `.html`; las plantillas
solo se buscan dentro de `vistas/` (con `..` → `ErrorSeguridad`).

```html
{% extiende "base.html" %}
{% bloque contenido %}
<h1>{{ titulo }}</h1>
<table>
  {% for c in clientes %}
  <tr class="{{ 'moroso' if c.saldo < 0 else '' }}">
    <td>{{ bucle.indice }}</td>
    <td>{{ c.nombre | titulo }}</td>
    <td>{{ c.saldo | moneda }}</td>
  </tr>
  {% else %}
  <tr><td>Sin clientes</td></tr>
  {% fin %}
</table>
{% incluye "parciales/pie.html" %}
{% fin %}
```

| Sintaxis | Qué hace |
|---|---|
| `{{ expr }}` | Pinta el valor **escapado** para HTML (`<` → `&lt;`…): un `<script>` en los datos se ve como texto y no se ejecuta. `null` no pinta nada. |
| `{{ expr \| crudo }}` | Pinta **sin escapar**. Solo para HTML de confianza: con datos de clientes o formularios abre la puerta al **XSS**. |
| `{% if c %}…{% elif c %}…{% else %}…{% fin %}` | Condiciones (expresiones de Nexo). |
| `{% for x in lista %}…{% else %}…{% fin %}` | Bucle; el `else` se pinta si la lista está vacía. Dentro: `bucle.indice` (1, 2…), `bucle.indice0`, `bucle.primero`, `bucle.ultimo`, `bucle.largo`. Con un dict: `{% for clave, valor in d %}`. |
| `{% let total = a + b %}` | Guarda un valor para el resto de la plantilla. |
| `{% extiende "base.html" %}` | Hereda de otra plantilla. Tiene que ser lo primero; después solo cuentan los `{% bloque %}`. |
| `{% bloque nombre %}…{% fin %}` | Hueco con nombre: la hija lo rellena; si no, queda el contenido por defecto. |
| `{% incluye "parciales/menu.html" %}` | Pinta otra plantilla aquí, con los mismos datos. |
| `{# comentario #}` | No sale en el HTML. |

Las expresiones son de Nexo (`len(l)`, `x if c else y`, comprensiones…) y solo ven los datos que pasas a la vista.
Dentro de una plantilla, `fila.nombre` también lee la clave de un diccionario (las filas de `db` lo son); en el código
Nexo sigue siendo `fila["nombre"]`. Una etiqueta `{% %}` sola en su línea no deja una línea en blanco en el HTML.

Filtros (se encadenan: `{{ nombre | recortar | mayus }}`):

| Filtro | Ejemplo |
|---|---|
| `mayus`, `minus`, `capital`, `titulo`, `recortar` | `{{ "ana pérez" \| titulo }}` → `Ana Pérez` |
| `moneda(simbolo="€", decimales=2)` | `{{ 1234.5 \| moneda }}` → `1.234,50 €` |
| `numero(decimales=0)`, `redondear(decimales=0)` | `{{ 1234567 \| numero }}` → `1.234.567` |
| `fecha(formato="corta")` | `"2026-12-14"` → `14/12/2026`; `"larga"` → `14 de diciembre de 2026`; `"hora"`; o un patrón `"dd/MM/yyyy HH:mm"` |
| `largo`, `primero`, `ultimo`, `unir(sep=", ")` | `{{ etiquetas \| unir(" · ") }}` |
| `defecto(valor)` | `{{ telefono \| defecto("—") }}` (si es `null` o `""`) |
| `truncar(largo=50, final="…")` | `{{ descripcion \| truncar(80) }}` |
| `json` | `<script>const datos = {{ datos \| json }};</script>` (seguro dentro de `<script>`) |
| `url` | `<a href="/buscar?q={{ q \| url }}">` |
| `saltos` | escapa y convierte los saltos de línea en `<br>` |
| `escapar`, `crudo` | escapar ya, o no escapar nada |

Los errores señalan la plantilla y su línea (`ErrorNombre en vistas/clientes/indice.html, línea 7: La variable
«cliente» no está definida…`); en la web, una petición del navegador que falla muestra una página de error de desarrollo
con el archivo y la línea.

#### Archivos estáticos (`publico/`)

Todo lo que hay en `publico/` se sirve tal cual en la raíz de la web, con su tipo (MIME): `publico/css/app.css` →
`GET /css/app.css`, `publico/img/logo.png` → `GET /img/logo.png`. Se sirven antes que las rutas, y si ninguna ruta
atiende `/`, se sirve `publico/index.html`. **Nunca** se sirve nada fuera de `publico/`, ni archivos ocultos (`.env`,
`.git`), bases de datos (`.db`, `.sqlite`), código (`.nx`) ni carpetas `config`: responden 404 como si no existieran.

#### El servidor web y la consola de peticiones

En las misiones web (y en el laboratorio), **🌐 Web** arranca tu app en un servidor HTTP de verdad, solo en tu
equipo (`http://127.0.0.1:<puerto libre>/`), y abre la página en tu navegador. Cada cambio que guardes se ve al recargar
la página, y el servidor se para al salir de la misión. Si algo falla, el navegador muestra el error con su archivo y su
línea, y la terminal también.

La **consola `forja>`** de la terminal habla con esa misma app (↑/↓ = historial):

```
GET /clientes?pagina=2
POST /clientes {"nombre": "Ana", "email": "ana@bancomax.es"} -H "X-Rol: admin"
DELETE /clientes/3 -H "Authorization: Bearer abc123"
curl -X POST /login -d "usuario=ana&clave=1234"
curl /api/saldo -H 'X-Rol: admin' --ip 10.0.0.66        (--ip simula otro cliente)
forja migrar · forja sembrar · forja rutas · forja comandos · forja clientes:informe
web · ayuda
```

Enseña el estado, las cabeceras, el cuerpo (el JSON con sangría), el tiempo y cuántas consultas SQL hizo la petición.

### `http`

Contiene las clases `Solicitud` y `Respuesta` y el ayudante `respuesta` que usa Forja:
`use http.{Respuesta, respuesta};`.

---

## 9. Palabras reservadas

`use let const fn return if elif else while for in break continue class interface extends implements
pub priv static new super try catch finally throw match true false null and or not as div`

## 10. Límites del entorno de juego

- Un programa puede dar un número máximo de pasos: un bucle infinito se detiene con `ErrorLimite`.
- Profundidad máxima de llamadas (recursión) → `ErrorRecursion`.
- La salida y el tamaño de textos/listas están limitados.
- Los archivos y las bases SQLite solo pueden estar dentro de la carpeta de la misión; PostgreSQL y MySQL
  solo en la propia máquina (127.0.0.1 / localhost).
