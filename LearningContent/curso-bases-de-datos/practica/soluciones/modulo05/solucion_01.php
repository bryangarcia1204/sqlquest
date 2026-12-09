<?php
/**
 * Solución Tarea 1 — CRUD de clientes con PDO sobre SQLite (Módulo 05).
 * Uso: php solucion_01.php
 */

declare(strict_types=1);

function abrir(): PDO
{
    $pdo = new PDO('sqlite:' . __DIR__ . '/sol01_clientes.db', null, null, [
        PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        PDO::ATTR_EMULATE_PREPARES   => false,
    ]);
    $pdo->exec('PRAGMA foreign_keys = ON');
    return $pdo;
}

function preparar(PDO $pdo): void
{
    $pdo->exec('
        CREATE TABLE IF NOT EXISTS clientes (
            id_cliente INTEGER PRIMARY KEY,
            nombre     TEXT NOT NULL,
            email      TEXT NOT NULL UNIQUE,
            ciudad     TEXT,
            edad       INTEGER
        )
    ');
    if ((int) $pdo->query('SELECT COUNT(*) FROM clientes')->fetchColumn() > 0) {
        return;
    }
    $ruta = dirname(__DIR__, 3) . '/practica/datos/clientes.csv';
    if (!is_file($ruta)) {
        fwrite(STDERR, "No se encontro clientes.csv en $ruta\n");
        exit(1);
    }
    $archivo = fopen($ruta, 'r');
    fgetcsv($archivo, 0, ',');
    $sent = $pdo->prepare('INSERT INTO clientes (id_cliente, nombre, email, ciudad, edad)
                           VALUES (:id, :nombre, :email, :ciudad, :edad)');
    $pdo->beginTransaction();
    while (($f = fgetcsv($archivo, 0, ',')) !== false) {
        $sent->execute([
            ':id' => (int) $f[0], ':nombre' => $f[1], ':email' => $f[2],
            ':ciudad' => $f[3], ':edad' => (int) $f[5],
        ]);
    }
    $pdo->commit();
    fclose($archivo);
}

function leer(string $mensaje, bool $obligatorio = true): string
{
    do {
        echo $mensaje;
        $valor = trim((string) fgets(STDIN));
        if ($valor === '' && $obligatorio) {
            echo "  El valor no puede quedar vacío.\n";
        }
    } while ($valor === '' && $obligatorio);
    return $valor;
}

function crear(PDO $pdo): void
{
    $nombre  = leer('Nombre: ');
    $email   = leer('Email: ');
    $ciudad  = leer('Ciudad: ');
    $edad    = (int) leer('Edad: ');
    try {
        $pdo->prepare('INSERT INTO clientes (nombre, email, ciudad, edad)
                       VALUES (:n, :e, :c, :a)')
            ->execute([':n' => $nombre, ':e' => $email, ':c' => $ciudad, ':a' => $edad]);
        echo '  Creado con id ' . $pdo->lastInsertId() . ".\n";
    } catch (PDOException $e) {
        echo "  No se pudo crear (¿email duplicado?): " . $e->getMessage() . "\n";
    }
}

function listar(PDO $pdo): void
{
    foreach ($pdo->query('SELECT * FROM clientes ORDER BY id_cliente') as $f) {
        printf("  [%3d] %-18s %-28s %-16s %d\n", $f['id_cliente'], $f['nombre'],
               $f['email'], $f['ciudad'], $f['edad']);
    }
}

function buscar(PDO $pdo): void
{
    $ciudad = leer('Ciudad a buscar: ');
    $sent = $pdo->prepare('SELECT * FROM clientes WHERE ciudad = :c ORDER BY nombre');
    $sent->execute([':c' => $ciudad]);
    $filas = $sent->fetchAll();
    if ($filas === []) {
        echo "  Sin coincidencias.\n";
        return;
    }
    foreach ($filas as $f) {
        echo "  [{$f['id_cliente']}] {$f['nombre']} <{$f['email']}>\n";
    }
}

function actualizar(PDO $pdo): void
{
    $id = (int) leer('Id del cliente: ');
    $ciudad = leer('Nueva ciudad: ');
    $sent = $pdo->prepare('UPDATE clientes SET ciudad = :c WHERE id_cliente = :id');
    $sent->execute([':c' => $ciudad, ':id' => $id]);
    echo $sent->rowCount() > 0 ? "  Actualizado.\n" : "  No existía ese id.\n";
}

function borrar(PDO $pdo): void
{
    $id = (int) leer('Id del cliente a borrar: ');
    $confirmar = leer('  Escribe SI para confirmar: ');
    if (strtoupper($confirmar) !== 'SI') {
        echo "  Cancelado.\n";
        return;
    }
    $sent = $pdo->prepare('DELETE FROM clientes WHERE id_cliente = :id');
    $sent->execute([':id' => $id]);
    echo $sent->rowCount() > 0 ? "  Borrado.\n" : "  No existía ese id.\n";
}

$pdo = abrir();
preparar($pdo);
echo "=== CRUD de clientes con PDO ===\n";
while (true) {
    echo "\n1) Crear  2) Listar  3) Buscar  4) Actualizar  5) Borrar  0) Salir\n";
    switch (leer('Opción: ', false)) {
        case '1': crear($pdo); break;
        case '2': listar($pdo); break;
        case '3': buscar($pdo); break;
        case '4': actualizar($pdo); break;
        case '5': borrar($pdo); break;
        case '0': echo "Hasta luego.\n"; $pdo = null; exit(0);
        default:  echo "  Opción no válida.\n";
    }
}
