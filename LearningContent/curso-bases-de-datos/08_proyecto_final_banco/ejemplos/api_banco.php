<?php
/**
 * api_banco.php — Mini-API REST segura para el proyecto BANCOMAX (Módulo 08).
 *
 * GET /cuentas.php?id_cliente=N  (aquí el script es el front controller)
 *   Devuelve JSON con las cuentas del cliente, el saldo total y sus
 *   préstamos morosos, si los tiene. Diseñada con las defensas del
 *   módulo 06: validación de entrada, prepared statements, errores
 *   genéricos y códigos HTTP correctos.
 *
 * Cómo ejecutarla (necesita PHP 8 con pdo_sqlite y banco.db en esta carpeta;
 * genérala antes con: python3 -I ../../practica/poblar_banco.py --sqlite banco.db):
 *   php -S localhost:8000 api_banco.php
 *
 * Cómo probarla con curl:
 *   curl 'http://localhost:8000/api_banco.php?id_cliente=5'
 *   curl 'http://localhost:8000/api_banco.php?id_cliente=abc'    -> 400
 *   curl 'http://localhost:8000/api_banco.php?id_cliente=999'    -> 404
 */

declare(strict_types=1);

function abrir_conexion(): PDO
{
    $ruta = __DIR__ . '/banco.db';
    if (!is_file($ruta)) {
        responder(500, ['error' => 'La base banco.db no existe. Genera con: '
            . 'python3 -I ../../practica/poblar_banco.py --sqlite banco.db']);
    }
    return new PDO('sqlite:' . $ruta, null, null, [
        PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        PDO::ATTR_EMULATE_PREPARES   => false,
    ]);
}

function responder(int $codigo, array $datos): never
{
    http_response_code($codigo);
    header('Content-Type: application/json; charset=utf-8');
    echo json_encode($datos, JSON_UNESCAPED_UNICODE | JSON_PRETTY_PRINT);
    exit;
}

/**
 * Validación del parámetro id_cliente (módulo 06, defensa 2):
 * lista blanca de formato: solo dígitos, razonable en tamaño.
 */
function id_cliente_seguro(?string $texto): int
{
    if ($texto === null || $texto === '') {
        responder(400, ['error' => 'Falta el parámetro id_cliente']);
    }
    if (preg_match('/^\d+$/', $texto) !== 1 || (int) $texto > 1000000) {
        responder(400, ['error' => 'El parámetro id_cliente debe ser un entero positivo']);
    }
    return (int) $texto;
}

$pdo = null;
try {
    $pdo = abrir_conexion();
    $idCliente = id_cliente_seguro($_GET['id_cliente'] ?? null);

    // ¿Existe el cliente? Consulta SIEMPRE preparada (módulo 06, defensa 1)
    $sent = $pdo->prepare(
        'SELECT id_cliente, nombre, dni, score_crediticio
         FROM clientes_banco WHERE id_cliente = :id');
    $sent->execute([':id' => $idCliente]);
    $cliente = $sent->fetch();
    if ($cliente === false) {
        responder(404, ['error' => "No existe el cliente $idCliente"]);
    }

    // Cuentas del cliente
    $sent = $pdo->prepare(
        'SELECT c.id_cuenta, c.tipo, c.moneda, c.saldo, c.estado, s.nombre AS sucursal
         FROM cuentas c
         JOIN sucursales s ON s.id_sucursal = c.id_sucursal
         WHERE c.id_cliente = :id
         ORDER BY c.id_cuenta');
    $sent->execute([':id' => $idCliente]);
    $cuentas = $sent->fetchAll();

    // Saldo total calculado por la base de datos
    $sent = $pdo->prepare(
        'SELECT ROUND(COALESCE(SUM(saldo), 0), 2) AS total
         FROM cuentas WHERE id_cliente = :id AND estado = :estado');
    $sent->execute([':id' => $idCliente, ':estado' => 'activa']);
    $total = (float) ($sent->fetch()['total'] ?? 0);

    // Préstamos morosos del cliente (informe del reto 11 en miniatura)
    $sent = $pdo->prepare(
        'SELECT id_prestamo, monto, pagado, ROUND(monto - pagado, 2) AS pendiente
         FROM prestamos WHERE id_cliente = :id AND estado = :estado');
    $sent->execute([':id' => $idCliente, ':estado' => 'moroso']);
    $morosos = $sent->fetchAll();

    responder(200, [
        'cliente'       => $cliente,
        'cuentas'       => $cuentas,
        'saldo_total'   => $total,
        'morosos'       => $morosos,
    ]);
} catch (PDOException $e) {
    // Defensa 6 del módulo 06: el detalle del motor solo va al log del
    // servidor; al cliente, un 500 genérico.
    error_log('Error BD en api_banco.php: ' . $e->getMessage());
    responder(500, ['error' => 'Error interno de base de datos']);
}
