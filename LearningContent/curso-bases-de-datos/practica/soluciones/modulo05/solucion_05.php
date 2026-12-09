<?php
/**
 * Solución Tarea 5 — Producto y relación completa con Eloquent (Módulo 05).
 * Requiere: composer require illuminate/database  (en esta carpeta)
 * Uso:      php solucion_05.php
 */

declare(strict_types=1);

$autocargador = __DIR__ . '/vendor/autoload.php';
if (!is_file($autocargador)) {
    fwrite(STDERR, "Falta vendor/autoload.php. Ejecuta primero:\n");
    fwrite(STDERR, "    composer require illuminate/database\n");
    exit(1);
}
require $autocargador;

use Illuminate\Database\Capsule\Manager as Capsule;
use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Schema\Blueprint;

$capsule = new Capsule;
$capsule->addConnection(['driver' => 'sqlite',
                         'database' => __DIR__ . '/sol05_tienda.db']);
$capsule->setAsGlobal();
$capsule->bootEloquent();

class Cliente extends Model
{
    protected $table = 'clientes';
    protected $primaryKey = 'id_cliente';
    public $timestamps = false;
    protected $fillable = ['nombre', 'email', 'ciudad', 'edad'];

    public function ventas()
    {
        return $this->hasMany(Venta::class, 'id_cliente', 'id_cliente');
    }
}

class Producto extends Model
{
    protected $table = 'productos';
    protected $primaryKey = 'id_producto';
    public $timestamps = false;
    protected $fillable = ['nombre', 'categoria', 'precio', 'stock'];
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

    public function producto()
    {
        return $this->belongsTo(Producto::class, 'id_producto', 'id_producto');
    }
}

function migrar(): void
{
    $schema = Capsule::schema();
    if (!$schema->hasTable('clientes')) {
        $schema->create('clientes', function (Blueprint $t) {
            $t->increments('id_cliente');
            $t->string('nombre');
            $t->string('email')->unique();
            $t->string('ciudad');
            $t->integer('edad');
        });
    }
    if (!$schema->hasTable('productos')) {
        $schema->create('productos', function (Blueprint $t) {
            $t->increments('id_producto');
            $t->string('nombre');
            $t->string('categoria');
            $t->float('precio');
            $t->integer('stock');
        });
    }
    if (!$schema->hasTable('ventas')) {
        $schema->create('ventas', function (Blueprint $t) {
            $t->increments('id_venta');
            $t->integer('id_cliente');
            $t->integer('id_producto');
            $t->integer('cantidad');
            $t->string('fecha');
            $t->float('total');
        });
    }
    if (Capsule::table('clientes')->count() > 0) {
        return;
    }
    $base = dirname(__DIR__, 3) . '/practica/datos/';
    foreach (['clientes' => 'clientes.csv', 'productos' => 'productos.csv',
              'ventas' => 'ventas.csv'] as $tabla => $archivoCsv) {
        $archivo = fopen($base . $archivoCsv, 'r');
        fgetcsv($archivo, 0, ',');
        while (($f = fgetcsv($archivo, 0, ',')) !== false) {
            switch ($tabla) {
                case 'clientes':
                    Capsule::table('clientes')->insert([
                        'id_cliente' => (int) $f[0], 'nombre' => $f[1], 'email' => $f[2],
                        'ciudad' => $f[3], 'edad' => (int) $f[5]]);
                    break;
                case 'productos':
                    Capsule::table('productos')->insert([
                        'id_producto' => (int) $f[0], 'nombre' => $f[1], 'categoria' => $f[2],
                        'precio' => (float) $f[3], 'stock' => (int) $f[4]]);
                    break;
                case 'ventas':
                    Capsule::table('ventas')->insert([
                        'id_venta' => (int) $f[0], 'id_cliente' => (int) $f[1],
                        'id_producto' => (int) $f[2], 'cantidad' => (int) $f[3],
                        'fecha' => $f[4], 'total' => (float) $f[5]]);
                    break;
            }
        }
        fclose($archivo);
    }
    echo "[migración] 20 clientes, 15 productos y 60 ventas cargados.\n";
}

migrar();

echo "=== Ventas del cliente 1 navegando relaciones (sin JOIN manual) ===\n";
$ana = Cliente::find(1);
$acumulado = 0.0;
foreach ($ana->ventas as $venta) {
    // $venta->producto y $venta->cliente salen de las relaciones belongsTo
    printf("  venta %3d: %2d x %-24s (%9.2f EUR) -> cliente %s\n",
           $venta->id_venta, $venta->cantidad, $venta->producto->nombre,
           $venta->total, $venta->cliente->nombre);
    $acumulado += (float) $venta->total;
}
printf("Gasto total de %s: %.2f EUR\n", $ana->nombre, $acumulado);

echo "\n=== Verificación con sum() (agregación en la base de datos) ===\n";
$totalBd = (float) Venta::where('id_cliente', 1)->sum('total');
printf("sum() de Eloquent: %.2f EUR (coincide: %s)\n",
       $totalBd, var_export(abs($totalBd - $acumulado) < 0.01, true));
