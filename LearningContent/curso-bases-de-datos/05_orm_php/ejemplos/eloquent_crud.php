<?php
/**
 * eloquent_crud.php — Eloquent standalone (illuminate/database) sobre SQLite.
 *
 * Modelos Cliente y Venta con relación hasMany/belongsTo, creación del
 * esquema con el schema builder y carga de los CSV de practica/datos/
 * la primera vez. Después ejecuta consultas de ejemplo.
 *
 * INSTALACIÓN (una vez, en esta carpeta ejemplos/):
 *   composer require illuminate/database
 *   (genera vendor/autoload.php; si no existe, el script avisa y termina)
 *
 * Uso:  php eloquent_crud.php
 */

declare(strict_types=1);

$autocargador = __DIR__ . '/vendor/autoload.php';
if (!is_file($autocargador)) {
    fwrite(STDERR, "Falta vendor/autoload.php. Instala Eloquent standalone con:\n");
    fwrite(STDERR, "    composer require illuminate/database\n");
    exit(1);
}
require $autocargador;

use Illuminate\Database\Capsule\Manager as Capsule;
use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Schema\Blueprint;

// ---------------------------------------------------------------------------
// 1) Conexión (cápsula) sobre SQLite; para MySQL solo cambia la conexión
// ---------------------------------------------------------------------------
$capsule = new Capsule;
$capsule->addConnection([
    'driver'   => 'sqlite',
    'database' => __DIR__ . '/tienda_eloquent.db',
    'prefix'   => '',
    // Ejemplo equivalente en MySQL:
    // 'driver'    => 'mysql',
    // 'host'      => 'localhost',
    // 'database'  => 'tienda',
    // 'username'  => 'usuario',
    // 'password'  => 'clave',
    // 'charset'   => 'utf8mb4',
    // 'collation' => 'utf8mb4_unicode_ci',
]);
$capsule->setAsGlobal();
$capsule->bootEloquent();

// ---------------------------------------------------------------------------
// 2) Modelos (Active Record): cada clase mapea una tabla
// ---------------------------------------------------------------------------
class Cliente extends Model
{
    protected $table = 'clientes';
    protected $primaryKey = 'id_cliente';
    public $timestamps = false;           // no exigimos created_at / updated_at
    protected $fillable = ['nombre', 'email', 'ciudad', 'edad'];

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
    protected $fillable = ['id_cliente', 'id_producto', 'cantidad', 'fecha', 'total'];

    public function cliente()
    {
        return $this->belongsTo(Cliente::class, 'id_cliente', 'id_cliente');
    }
}

// ---------------------------------------------------------------------------
// 3) Migración: crea las tablas y copia los CSV la primera vez
// ---------------------------------------------------------------------------
function migrar(): void
{
    $schema = Capsule::schema();
    if (!$schema->hasTable('clientes')) {
        $schema->create('clientes', function (Blueprint $tabla) {
            $tabla->increments('id_cliente');
            $tabla->string('nombre');
            $tabla->string('email')->unique();
            $tabla->string('ciudad');
            $tabla->integer('edad');
        });
    }
    if (!$schema->hasTable('ventas')) {
        $schema->create('ventas', function (Blueprint $tabla) {
            $tabla->increments('id_venta');
            $tabla->integer('id_cliente');
            $tabla->integer('id_producto');
            $tabla->integer('cantidad');
            $tabla->string('fecha');
            $tabla->float('total');
        });
    }

    if (Cliente::count() > 0) {
        return; // ya migrado
    }

    $rutaClientes = dirname(__DIR__, 2) . '/practica/datos/clientes.csv';
    $rutaVentas   = dirname(__DIR__, 2) . '/practica/datos/ventas.csv';
    foreach ([$rutaClientes, $rutaVentas] as $ruta) {
        if (!is_file($ruta)) {
            fwrite(STDERR, "No se encontro el CSV: $ruta\n");
            exit(1);
        }
    }

    $archivo = fopen($rutaClientes, 'r');
    fgetcsv($archivo, 0, ','); // cabecera
    while (($f = fgetcsv($archivo, 0, ',')) !== false) {
        Cliente::create([
            'id_cliente' => (int) $f[0],
            'nombre'     => $f[1],
            'email'      => $f[2],
            'ciudad'     => $f[3],
            'edad'       => (int) $f[5],
        ]);
    }
    fclose($archivo);

    $archivo = fopen($rutaVentas, 'r');
    fgetcsv($archivo, 0, ',');
    while (($f = fgetcsv($archivo, 0, ',')) !== false) {
        Venta::create([
            'id_venta'    => (int) $f[0],
            'id_cliente'  => (int) $f[1],
            'id_producto' => (int) $f[2],
            'cantidad'    => (int) $f[3],
            'fecha'       => $f[4],
            'total'       => (float) $f[5],
        ]);
    }
    fclose($archivo);
    echo "[migración] 20 clientes y 60 ventas cargados desde los CSV.\n";
}

// ---------------------------------------------------------------------------
// 4) Consultas de ejemplo (CRUD + relaciones + agregaciones)
// ---------------------------------------------------------------------------
function ejemplos(): void
{
    echo "\n=== 1) CRUD básico ===\n";
    $nuevo = Cliente::create([
        'nombre' => 'Prueba Eloquent', 'email' => 'prueba.eloquent@demo.test',
        'ciudad' => 'Madrid', 'edad' => 35,
    ]);
    echo "CREATE -> id {$nuevo->id_cliente}: {$nuevo->nombre}\n";

    $cliente = Cliente::find($nuevo->id_cliente);
    $cliente->ciudad = 'Quito';
    $cliente->save();
    echo 'UPDATE -> ' . Cliente::find($nuevo->id_cliente)->ciudad . "\n";

    $lima = Cliente::where('ciudad', 'Lima')->orderBy('nombre')->limit(3)->get(['nombre', 'email']);
    echo "SELECT ciudad=Lima:\n";
    foreach ($lima as $c) {
        echo "  - {$c->nombre} <{$c->email}>\n";
    }

    echo 'DELETE -> ' . var_export((bool) $nuevo->delete(), true) . "\n";

    echo "\n=== 2) Relación hasMany / belongsTo (sin JOIN manual) ===\n";
    $ana = Cliente::find(1);
    echo "Ventas de {$ana->nombre}:\n";
    foreach ($ana->ventas as $venta) {
        printf("  venta %d: %d uds, %.2f EUR\n", $venta->id_venta, $venta->cantidad, $venta->total);
    }
    $venta = Venta::with('cliente')->find(1);
    echo "La venta 1 pertenece a: {$venta->cliente->nombre}\n";

    echo "\n=== 3) Agregaciones ===\n";
    $total = Venta::where('id_cliente', 1)->sum('total');
    printf("Total de compras del cliente 1: %.2f EUR\n", (float) $total);

    $porCiudad = Capsule::table('clientes')
        ->join('ventas', 'ventas.id_cliente', '=', 'clientes.id_cliente')
        ->selectRaw('clientes.ciudad, COUNT(*) AS n_ventas, SUM(ventas.total) AS gastado')
        ->groupBy('clientes.ciudad')
        ->orderByRaw('gastado DESC')
        ->limit(5)
        ->get();
    echo "Top 5 ciudades por gasto:\n";
    foreach ($porCiudad as $fila) {
        printf("  %-16s %3d ventas  %10.2f EUR\n", $fila->ciudad, $fila->n_ventas, $fila->gastado);
    }
}

migrar();
ejemplos();
echo "\nListo. Base usada: " . __DIR__ . "/tienda_eloquent.db\n";
