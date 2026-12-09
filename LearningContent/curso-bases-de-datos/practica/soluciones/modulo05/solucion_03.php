<?php
/**
 * Solución Tarea 3 — Ventas por cliente con PDO (Módulo 05).
 * Uso: php solucion_03.php 5       (id de cliente como argumento)
 */

declare(strict_types=1);

function responder_salida(string $mensaje, int $codigo = 1): never
{
    fwrite(STDERR, $mensaje . "\n");
    exit($codigo);
}

function abrir(): PDO
{
    return new PDO('sqlite:' . __DIR__ . '/sol03_tienda.db', null, null, [
        PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        PDO::ATTR_EMULATE_PREPARES   => false,
    ]);
}

function preparar(PDO $pdo): void
{
    $pdo->exec('CREATE TABLE IF NOT EXISTS clientes (
        id_cliente INTEGER PRIMARY KEY, nombre TEXT, email TEXT UNIQUE, ciudad TEXT, edad INTEGER)');
    $pdo->exec('CREATE TABLE IF NOT EXISTS ventas (
        id_venta INTEGER PRIMARY KEY, id_cliente INTEGER, id_producto INTEGER,
        cantidad INTEGER, fecha TEXT, total REAL)');
    if ((int) $pdo->query('SELECT COUNT(*) FROM clientes')->fetchColumn() > 0) {
        return;
    }
    $rutaClientes = dirname(__DIR__, 3) . '/practica/datos/clientes.csv';
    $rutaVentas   = dirname(__DIR__, 3) . '/practica/datos/ventas.csv';
    $sent = $pdo->prepare('INSERT INTO clientes (id_cliente, nombre, email, ciudad, edad)
                           VALUES (:id, :n, :e, :c, :a)');
    $archivo = fopen($rutaClientes, 'r');
    fgetcsv($archivo, 0, ',');
    $pdo->beginTransaction();
    while (($f = fgetcsv($archivo, 0, ',')) !== false) {
        $sent->execute([':id' => (int) $f[0], ':n' => $f[1], ':e' => $f[2],
                        ':c' => $f[3], ':a' => (int) $f[5]]);
    }
    fclose($archivo);
    $sent = $pdo->prepare('INSERT INTO ventas (id_venta, id_cliente, id_producto, cantidad, fecha, total)
                           VALUES (:id, :c, :p, :q, :f, :t)');
    $archivo = fopen($rutaVentas, 'r');
    fgetcsv($archivo, 0, ',');
    while (($f = fgetcsv($archivo, 0, ',')) !== false) {
        $sent->execute([':id' => (int) $f[0], ':c' => (int) $f[1], ':p' => (int) $f[2],
                        ':q' => (int) $f[3], ':f' => $f[4], ':t' => (float) $f[5]]);
    }
    fclose($archivo);
    $pdo->commit();
}

// --- Validación del argumento ---
if ($argc < 2) {
    responder_salida("Uso: php solucion_03.php <id_cliente>\nEjemplo: php solucion_03.php 5");
}
if (preg_match('/^\d+$/', $argv[1]) !== 1) {
    responder_salida("El id de cliente debe ser un número entero positivo.");
}
$idCliente = (int) $argv[1];

$pdo = abrir();
preparar($pdo);

// ¿Existe el cliente?
$sent = $pdo->prepare('SELECT nombre, ciudad FROM clientes WHERE id_cliente = :id');
$sent->execute([':id' => $idCliente]);
$cliente = $sent->fetch();
if ($cliente === false) {
    responder_salida("No existe un cliente con id $idCliente.");
}

// Ventas con JOIN y total acumulado calculado por la base de datos
$sent = $pdo->prepare(
    'SELECT v.id_venta, v.cantidad, v.fecha, v.total
     FROM ventas v
     WHERE v.id_cliente = :id
     ORDER BY v.id_venta'
);
$sent->execute([':id' => $idCliente]);
$ventas = $sent->fetchAll();

echo "Ventas de {$cliente['nombre']} ({$cliente['ciudad']}):\n";
if ($ventas === []) {
    echo "  (sin ventas registradas)\n";
    exit(0);
}
$acumulado = 0.0;
foreach ($ventas as $v) {
    printf("  venta %3d | %2d uds | %s | %9.2f EUR\n",
           (int) $v['id_venta'], (int) $v['cantidad'], $v['fecha'], (float) $v['total']);
    $acumulado += (float) $v['total'];
}
printf("TOTAL ACUMULADO: %.2f EUR\n", $acumulado);
exit(0);
