<?php
/**
 * Solución Tarea 2 — Validación de datos en la API (Módulo 05).
 *
 * Añade sobre pdo_ventas_api.php estos casos y sus códigos HTTP:
 *   - nombre > 150 caracteres            -> 422
 *   - precio negativo o no numérico      -> 422
 *   - stock decimal                      -> 422
 *   - JSON mal formado                   -> 400
 *   - error interno de la base           -> 500 genérico (sin detalle crudo)
 *
 * Se centra en la función validar_cuerpo(): la estructura del servidor es
 * la misma de pdo_ventas_api.php (php -S localhost:8000 solucion_02.php),
 * y se prueba con curl:
 *   curl -X POST http://localhost:8000/productos -H "Content-Type: application/json" \
 *        -d '{"nombre":"", "precio":-5, "stock":2.5}'
 */

declare(strict_types=1);

function responder(int $codigo, array $datos): never
{
    http_response_code($codigo);
    header('Content-Type: application/json; charset=utf-8');
    echo json_encode($datos, JSON_UNESCAPED_UNICODE | JSON_PRETTY_PRINT);
    exit;
}

function abrir(): PDO
{
    return new PDO('sqlite:' . __DIR__ . '/sol02_api.db', null, null, [
        PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        PDO::ATTR_EMULATE_PREPARES   => false,
    ]);
}

function preparar(PDO $pdo): void
{
    $pdo->exec('CREATE TABLE IF NOT EXISTS productos (
        id_producto INTEGER PRIMARY KEY,
        nombre      TEXT    NOT NULL,
        categoria   TEXT,
        precio      REAL    NOT NULL CHECK (precio >= 0),
        stock       INTEGER NOT NULL DEFAULT 0)');
    if ((int) $pdo->query('SELECT COUNT(*) FROM productos')->fetchColumn() > 0) {
        return;
    }
    $ruta = dirname(__DIR__, 3) . '/practica/datos/productos.csv';
    $archivo = fopen($ruta, 'r');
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

/**
 * Valida y limpia el cuerpo. Cada regla fallida corta la petición con 422
 * y un mensaje concreto; el usuario nunca ve el error crudo del motor.
 */
function validar_cuerpo(array $datos): array
{
    $errores = [];

    $nombre = trim((string) ($datos['nombre'] ?? ''));
    if ($nombre === '') {
        $errores[] = 'nombre es obligatorio';
    } elseif (mb_strlen($nombre) > 150) {
        $errores[] = 'nombre no puede superar 150 caracteres';
    }

    if (!isset($datos['precio']) || !is_numeric($datos['precio'])) {
        $errores[] = 'precio debe ser numérico';
    } elseif ((float) $datos['precio'] < 0) {
        $errores[] = 'precio debe ser >= 0';
    }

    if (!isset($datos['stock'])) {
        $errores[] = 'stock es obligatorio';
    } elseif (!is_int($datos['stock'])) {
        $errores[] = 'stock debe ser un entero (2.5 no vale)'; // caso 422 pedido
    } elseif ($datos['stock'] < 0) {
        $errores[] = 'stock debe ser >= 0';
    }

    if ($errores !== []) {
        responder(422, ['errores' => $errores]);
    }

    return [
        'nombre'    => $nombre,
        'categoria' => trim((string) ($datos['categoria'] ?? '')),
        'precio'    => round((float) $datos['precio'], 2),
        'stock'     => $datos['stock'],
    ];
}

/** Lectura tolerante del cuerpo JSON: 400 si no se puede decodificar. */
function leer_cuerpo(): array
{
    $crudo = file_get_contents('php://input');
    if ($crudo === false || trim($crudo) === '') {
        responder(400, ['error' => 'Cuerpo vacío; se espera JSON']);
    }
    $datos = json_decode($crudo, true);
    if (!is_array($datos)) {
        responder(400, ['error' => 'JSON mal formado: ' . json_last_error_msg()]);
    }
    return $datos;
}

$pdo = abrir();
preparar($pdo);

$metodo = $_SERVER['REQUEST_METHOD'] ?? 'GET';
if ($metodo !== 'POST') {
    responder(405, ['error' => 'Esta solución solo implementa POST /productos']);
}

try {
    $limpio = validar_cuerpo(leer_cuerpo());
    $pdo->prepare('INSERT INTO productos (nombre, categoria, precio, stock)
                   VALUES (:n, :c, :p, :s)')
        ->execute([':n' => $limpio['nombre'], ':c' => $limpio['categoria'],
                   ':p' => $limpio['precio'], ':s' => $limpio['stock']]);
    responder(201, ['datos' => ['id_producto' => (int) $pdo->lastInsertId()] + $limpio]);
} catch (PDOException $e) {
    // 500 genérico: el detalle del motor se registra en el servidor, no viaja al cliente
    error_log($e->getMessage());
    responder(500, ['error' => 'Error interno de base de datos']);
}
