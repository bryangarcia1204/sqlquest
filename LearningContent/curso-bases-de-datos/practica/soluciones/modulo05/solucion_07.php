<?php
/**
 * Solución Tarea 7 — Doctrine DBAL vs PDO sobre SQLite (Módulo 05).
 * Requiere: composer require doctrine/dbal   (en esta carpeta)
 * Uso:      php solucion_07.php "Electronica"
 */

declare(strict_types=1);

$autocargador = __DIR__ . '/vendor/autoload.php';
if (!is_file($autocargador)) {
    fwrite(STDERR, "Falta vendor/autoload.php. Ejecuta primero:\n");
    fwrite(STDERR, "    composer require doctrine/dbal\n");
    exit(1);
}
require $autocargador;

use Doctrine\DBAL\DriverManager;

$categoria = $argv[1] ?? 'Electronica';

function preparar_base(string $ruta): void
{
    if (is_file($ruta)) {
        return;
    }
    $pdo = new PDO('sqlite:' . $ruta, null, null, [
        PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
    ]);
    $pdo->exec('CREATE TABLE productos (
        id_producto INTEGER PRIMARY KEY, nombre TEXT NOT NULL,
        categoria TEXT, precio REAL NOT NULL, stock INTEGER NOT NULL DEFAULT 0)');
    $rutaCsv = dirname(__DIR__, 3) . '/practica/datos/productos.csv';
    $archivo = fopen($rutaCsv, 'r');
    fgetcsv($archivo, 0, ',');
    $sent = $pdo->prepare('INSERT INTO productos (id_producto, nombre, categoria, precio, stock)
                           VALUES (:id, :n, :c, :p, :s)');
    $pdo->beginTransaction();
    while (($f = fgetcsv($archivo, 0, ',')) !== false) {
        $sent->execute([':id' => (int) $f[0], ':n' => $f[1], ':c' => $f[2],
                        ':p' => (float) $f[3], ':s' => (int) $f[4]]);
    }
    $pdo->commit();
    fclose($archivo);
}

$rutaBase = __DIR__ . '/sol07_productos.db';
preparar_base($rutaBase);

// ------------------------- Versión con Doctrine DBAL -------------------------
$connexion = DriverManager::getConnection(['url' => 'sqlite:///' . $rutaBase]);
$qb = $connexion->createQueryBuilder();
$filasDbal = $qb
    ->select('nombre', 'categoria', 'precio')
    ->from('productos')
    ->where('categoria = :cat')
    ->setParameter('cat', $categoria)   // valor SIEMPRE como parámetro, nunca interpolado
    ->orderBy('precio', 'DESC')
    ->executeQuery()
    ->fetchAllAssociative();

echo "=== Doctrine DBAL: '$categoria' por precio descendente ===\n";
foreach ($filasDbal as $f) {
    printf("  %-24s %-12s %9.2f EUR\n", $f['nombre'], $f['categoria'], (float) $f['precio']);
}
printf("  (%d filas)\n", count($filasDbal));

// ------------------------------ Versión con PDO ------------------------------
$pdo = new PDO('sqlite:' . $rutaBase, null, null, [
    PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION,
    PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
    PDO::ATTR_EMULATE_PREPARES   => false,
]);
$sent = $pdo->prepare('SELECT nombre, categoria, precio FROM productos
                       WHERE categoria = :cat ORDER BY precio DESC');
$sent->execute([':cat' => $categoria]);
$filasPdo = $sent->fetchAll();

echo "\n=== PDO: misma consulta ===\n";
foreach ($filasPdo as $f) {
    printf("  %-24s %-12s %9.2f EUR\n", $f['nombre'], $f['categoria'], (float) $f['precio']);
}
printf("  (%d filas)\n", count($filasPdo));

echo "\n¿Ambas versiones devuelven lo mismo? "
    . var_export($filasDbal == $filasPdo, true) . "\n";
