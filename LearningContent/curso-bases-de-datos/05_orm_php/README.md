# Módulo 05 — Bases de datos con PHP: PDO y Eloquent

## Recordatorio rápido de lo que ya sabes

En el módulo 04 aprendiste qué es un ORM: una capa que traduce entre tablas y clases, para dejar de mezclar cadenas SQL dentro del código de la lógica de negocio. Viste `DeclarativeBase`, `Mapped`, la `Session` con su CRUD completo, relaciones 1:N y N:M, y las agregaciones con `func`. Ahora hacemos el mismo recorrido en el otro gran ecosistema de la web: **PHP**.

PHP lleva más de dos décadas alimentando la web (WordPress, Wikipedia, Laravel, Symfony), y su manera de hablar con bases de datos gira hoy alrededor de dos piezas: **PDO**, la interfaz estándar de acceso a bases de datos, y **Eloquent**, el ORM de Laravel. Este módulo cubre las dos.

## El ecosistema PHP y PDO

**PDO** (*PHP Data Objects*) es una extensión incluida de serie en PHP (solo hay que activar el driver de cada motor). Su gran idea es una interfaz única para varios motores: el mismo código PHP funciona sobre SQLite, MySQL o PostgreSQL cambiando una sola cadena, el **DSN** (*Data Source Name*):

```php
// SQLite: el "servidor" es un archivo
$pdo = new PDO('sqlite:' . __DIR__ . '/tienda.db');

// MySQL: host, nombre de la base y credenciales
$pdo = new PDO('mysql:host=localhost;dbname=tienda;charset=utf8mb4', 'usuario', 'clave');

// PostgreSQL
$pdo = new PDO('pgsql:host=localhost;dbname=tienda', 'usuario', 'clave');
```

La configuración recomendada al abrir la conexión (la usaremos en todos los ejemplos):

```php
$pdo = new PDO('sqlite:' . $ruta, null, null, [
    PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION, // errores como excepciones
    PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,       // filas como arrays asociativos
    PDO::ATTR_EMULATE_PREPARES   => false,                  // preparados nativos del motor
]);
```

Tres detalles que marcan la diferencia:

1. `ERRMODE_EXCEPTION` evita el comportamiento silencioso clásico de PHP: sin él, un error de SQL pasa desapercibido y el programa sigue con datos a medias.
2. `FETCH_ASSOC` hace que cada fila llegue como `['nombre' => 'Ana', ...]` en vez de un array numerado.
3. `EMULATE_PREPARES => false` pide al motor consultas preparadas nativas, que son más seguras y rápidas.

### Prepared statements: por defecto y siempre

En PDO, las consultas con datos variables se preparan con marcadores `:nombre` y luego se ejecutan con los valores aparte:

```php
$sent = $pdo->prepare('SELECT id_cliente, nombre FROM clientes WHERE ciudad = :ciudad');
$sent->execute(['ciudad' => 'Lima']);
foreach ($sent->fetchAll() as $fila) {
    echo $fila['nombre'], "\n";
}
```

El driver se encarga de escapar y tipar los valores: es la defensa principal contra la inyección SQL, y el módulo 06 la estudiará a fondo. Para INSERT y UPDATE el patrón es el mismo (`prepare` + `execute`), y `$pdo->lastInsertId()` devuelve el id generado.

## Active Record vs Data Mapper

Existen dos grandes familias de ORMs, y PHP tiene representantes de ambas:

- **Active Record**: cada objeto de la clase `Cliente` "sabe" guardarse a sí mismo. La clase hereda de una base que trae `save()`, `delete()`, `find()`; una fila y un objeto son lo mismo. Es directo y rápido de escribir: `$cliente->ciudad = 'Quito'; $cliente->save();`. Ejemplos: **Eloquent** (Laravel) en PHP, y en otros lenguajes Ruby on Rails. El coste: los modelos quedan acoplados a la base de datos y a la librería.
- **Data Mapper**: los objetos de dominio son clases puras, sin saber nada de persistencia; otra capa aparte (el "mapeador") se encarga de cargarlos y guardarlos. Más código y más abstracción, pero mejor para dominios complejos y pruebas unitarias. Ejemplos: **Doctrine** en PHP y **SQLAlchemy** (que viste en el módulo 04) en Python.

Regla práctica: proyectos pequeños y medianos van bien con Active Record; dominios grandes con reglas de negocio intrincadas agradecen un Data Mapper.

## Eloquent standalone con illuminate/database

Eloquent es el ORM de Laravel, pero **no necesitas instalar Laravel entero**: el paquete `illuminate/database` se usa por sí solo con Composer, el gestor de dependencias de PHP:

```bash
composer require illuminate/database
```

Composer crea una carpeta `vendor/` con un autocargador que tus scripts incluyen con `require 'vendor/autoload.php';`. Después se configura la "cápsula" (el envoltorio que sustituye al service container de Laravel):

```php
require 'vendor/autoload.php';

use Illuminate\Database\Capsule\Manager as Capsule;

$capsule = new Capsule;
$capsule->addConnection([
    'driver'    => 'sqlite',
    'database'  => __DIR__ . '/tienda_eloquent.db',
    // MySQL seria: 'driver' => 'mysql', 'host' => 'localhost',
    //              'database' => 'tienda', 'username' => '...', 'password' => '...',
    //              'charset' => 'utf8mb4', 'collation' => 'utf8mb4_unicode_ci',
]);
$capsule->setAsGlobal();
$capsule->bootEloquent();
```

Con `bootEloquent()` puedes usar los modelos en cualquier script PHP, sin framework.

### Definir modelos y relaciones

```php
use Illuminate\Database\Eloquent\Model;

class Cliente extends Model
{
    protected $table = 'clientes';
    protected $primaryKey = 'id_cliente';
    public $timestamps = false; // no pedimos created_at/updated_at

    public function ventas()
    {
        return $this->hasMany(Venta::class, 'id_cliente', 'id_cliente');
    }
}

class Venta extends Model
{
    protected $table = 'ventas';
    protected $primaryKey = 'id_venta';
    public $timestamps = false;

    public function cliente()
    {
        return $this->belongsTo(Cliente::class, 'id_cliente', 'id_cliente');
    }
}
```

`hasMany` declara el lado 1 (un cliente tiene muchas ventas) y `belongsTo` el lado N (cada venta pertenece a un cliente). Con eso, `$cliente->ventas` y `$venta->cliente->nombre` funcionan sin escribir JOIN.

### CRUD con Eloquent

```php
// CREATE
$cliente = new Cliente;
$cliente->nombre = 'Ana Torres';
$cliente->email = 'ana@ejemplo.com';
$cliente->ciudad = 'Bogota';
$cliente->save();

// READ: por clave primaria, con condición, y con la relación cargada
$cliente = Cliente::find(5);
$limeos = Cliente::where('ciudad', 'Lima')->orderBy('nombre')->get();
$venta = Venta::with('cliente')->find(1);
echo $venta->cliente->nombre;

// UPDATE: recupera, modifica, guarda
$cliente = Cliente::find(5);
$cliente->ciudad = 'Quito';
$cliente->save();

// DELETE
Cliente::find(5)->delete();

// Agregaciones: query builder + funciones de agregado
$total = Venta::where('id_cliente', 5)->sum('total');
$porCiudad = Cliente::join('ventas', 'ventas.id_cliente', '=', 'clientes.id_cliente')
    ->selectRaw('clientes.ciudad, SUM(ventas.total) AS gastado')
    ->groupBy('clientes.ciudad')
    ->orderByRaw('gastado DESC')
    ->get();
```

Para crear tablas sin SQL manual, Eloquent trae el *schema builder* (lo usa `eloquent_crud.php` para montar la base de los CSV):

```php
Capsule::schema()->create('clientes', function ($tabla) {
    $tabla->increments('id_cliente');
    $tabla->string('nombre');
    $tabla->string('email')->unique();
    $tabla->string('ciudad');
});
```

## Doctrine DBAL, brevemente

**Doctrine** es la otra familia (Data Mapper). Su capa baja, **DBAL** (*Database Abstraction Layer*), es parecida a PDO pero con utilidades extra: parámetros tipados, un query builder fluido y soporte de esquemas. Su ORM completo (entidades + repositorios) es el estándar de Symfony. Instalación y pinta:

```bash
composer require doctrine/dbal
```

```php
use Doctrine\DBAL\DriverManager;

$conn = DriverManager::getConnection(['url' => 'sqlite:///tienda.db']);
$qb = $conn->createQueryBuilder();
$filas = $qb->select('nombre', 'ciudad')
    ->from('clientes')
    ->where('ciudad = :ciudad')
    ->setParameter('ciudad', 'Lima')
    ->executeQuery()
    ->fetchAllAssociative();
```

Si tu proyecto crece hacia Symfony, Doctrine será la opción natural; para scripts y API sueltas, PDO o Eloquent son más ligeras.

## Comparación: ORM en Python vs ORM en PHP

| Aspecto | SQLAlchemy (Python) | Eloquent (PHP) |
| --- | --- | --- |
| Estilo | Data Mapper (híbrido) | Active Record |
| Instalación | `pip install sqlalchemy` | `composer require illuminate/database` |
| Modelo | clase con `Mapped`/`mapped_column` | clase que extiende `Model` |
| Sesión/unidad de trabajo | `Session` explícita con commit | cada `save()` es su transacción |
| Relaciones | `relationship` + `ForeignKey` | `hasMany` / `belongsTo` |
| Consultas | `select()` + métodos encadenados | `Model::where(...)->get()` |
| Agregaciones | `func.sum`, `func.count` | `->sum()`, `selectRaw` + `groupBy` |
| Transacciones | explícitas en la sesión | `DB::transaction(fn)` o beginTransaction de PDO |
| Filosofía | control fino, usado también como core de otros ORMs | productividad, experiencia "sin fricción" |

Los dos generan SQL parametrizado y protegen frente a inyección; los dos permiten escapar al SQL crudo cuando hace falta (`text()` en SQLAlchemy, `DB::select()` o `selectRaw` en Eloquent). La elección depende del lenguaje del proyecto, no de la calidad del ORM: ambos son maduros.

## Los ejemplos de este módulo

En `ejemplos/` tienes tres programas (necesitan PHP 8 con la extensión pdo_sqlite activada; el intérprete no viene en este entorno, así que están revisados a mano):

- **`pdo_crud.php`**: CRUD completo de productos con PDO sobre SQLite y menú de consola. La primera ejecución crea `pdo_tienda.db` y carga los productos de `practica/datos/productos.csv`.
- **`eloquent_crud.php`**: Eloquent standalone con los modelos `Cliente` y `Venta` (relación `hasMany`/`belongsTo`), migración de los CSV y consultas de ejemplo. Requiere `composer require illuminate/database` en la carpeta `ejemplos/` (el script avisa si falta `vendor/autoload.php`).
- **`pdo_ventas_api.php`**: mini API REST en JSON (GET/POST/PUT/DELETE de productos) con PDO y prepared statements, lista para `php -S localhost:8000 pdo_ventas_api.php` y probar con `curl`.

En `tareas.md` hay 7 ejercicios con sus criterios, y las soluciones en `practica/soluciones/modulo05/`.

El módulo 06 aprovechará todo esto para el tema crítico: la inyección SQL, con versiones vulnerables y seguras de este mismo código PHP.
