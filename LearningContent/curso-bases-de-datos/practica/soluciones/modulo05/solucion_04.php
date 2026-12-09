<?php
/**
 * Solución Tarea 4 — Reporte por ciudad con Eloquent (Módulo 05).
 * Requiere: composer require illuminate/database  (en esta carpeta)
 * Uso:      php solucion_04.php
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

$capsule = new Capsule;
$capsule->addConnection(['driver' => 'sqlite',
                         'database' => __DIR__ . '/sol04_tienda.db']);
$capsule->setAsGlobal();
$capsule->bootEloquent();

$schema = Capsule::schema();
if (!$schema->hasTable('clientes')) {
    $schema->create('clientes', function ($t) {
        $t->increments('id_cliente');
        $t->string('nombre');
        $t->string('email')->unique();
        $t->string('ciudad');
        $t->integer('edad');
    });
}
if (!$schema->hasTable('ventas')) {
    $schema->create('ventas', function ($t) {
        $t->increments('id_venta');
        $t->integer('id_cliente');
        $t->integer('id_producto');
        $t->integer('cantidad');
        $t->string('fecha');
        $t->float('total');
    });
}

if (Capsule::table('clientes')->count() === 0) {
    $rutaClientes = dirname(__DIR__, 3) . '/practica/datos/clientes.csv';
    $rutaVentas   = dirname(__DIR__, 3) . '/practica/datos/ventas.csv';
    $archivo = fopen($rutaClientes, 'r');
    fgetcsv($archivo, 0, ',');
    while (($f = fgetcsv($archivo, 0, ',')) !== false) {
        Capsule::table('clientes')->insert([
            'id_cliente' => (int) $f[0], 'nombre' => $f[1], 'email' => $f[2],
            'ciudad' => $f[3], 'edad' => (int) $f[5],
        ]);
    }
    fclose($archivo);
    $archivo = fopen($rutaVentas, 'r');
    fgetcsv($archivo, 0, ',');
    while (($f = fgetcsv($archivo, 0, ',')) !== false) {
        Capsule::table('ventas')->insert([
            'id_venta' => (int) $f[0], 'id_cliente' => (int) $f[1],
            'id_producto' => (int) $f[2], 'cantidad' => (int) $f[3],
            'fecha' => $f[4], 'total' => (float) $f[5],
        ]);
    }
    fclose($archivo);
    echo "[migración] Datos cargados desde los CSV.\n";
}

// Número de clientes por ciudad (solo clientes)
$clientesPorCiudad = Capsule::table('clientes')
    ->selectRaw('ciudad, COUNT(*) AS n_clientes')
    ->groupBy('ciudad')
    ->pluck('n_clientes', 'ciudad');

// Ventas y gasto por ciudad (JOIN + GROUP BY + SUM en la base de datos)
$filas = Capsule::table('clientes')
    ->join('ventas', 'ventas.id_cliente', '=', 'clientes.id_cliente')
    ->selectRaw('clientes.ciudad AS ciudad, COUNT(*) AS n_ventas, SUM(ventas.total) AS gastado')
    ->groupBy('clientes.ciudad')
    ->orderByRaw('SUM(ventas.total) DESC')
    ->get();

printf("%-18s %10s %10s %14s\n", 'CIUDAD', 'CLIENTES', 'VENTAS', 'GASTO EUR');
echo str_repeat('-', 56) . "\n";
foreach ($filas as $fila) {
    $nClientes = $clientesPorCiudad[$fila->ciudad] ?? 0;
    printf("%-18s %10d %10d %14.2f\n",
           $fila->ciudad, (int) $nClientes, (int) $fila->n_ventas, (float) $fila->gastado);
}
