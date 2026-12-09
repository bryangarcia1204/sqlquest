<?php
/**
 * seguro.php — Versión corregida y segura (Módulo 06).
 *
 * Corrige cada agujero de vulnerable.php:
 *   1. contraseñas con password_hash (bcrypt) + password_verify
 *   2. validación de entrada antes de tocar la base
 *   3. consultas SIEMPRE preparadas con marcadores :nombre
 *   4. mensajes genéricos de error; el detalle va al log del servidor
 *
 * Uso: php seguro.php
 */

declare(strict_types=1);

function crear_base(): PDO
{
    $ruta = __DIR__ . '/usuarios_seguro.db';
    if (is_file($ruta)) {
        unlink($ruta);
    }
    $pdo = new PDO('sqlite:' . $ruta, null, null, [
        PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        PDO::ATTR_EMULATE_PREPARES   => false,
    ]);
    $pdo->exec('CREATE TABLE usuarios (
        id INTEGER PRIMARY KEY,
        usuario TEXT UNIQUE,
        hash TEXT,
        es_admin INTEGER DEFAULT 0)');
    // Corrección 1: hash lento con sal (PASSWORD_DEFAULT = bcrypt en PHP 8)
    $datos = [['ana', 'password123', 0], ['luis', 'qwerty', 0], ['admin', 'admin', 1]];
    $sent = $pdo->prepare('INSERT INTO usuarios (usuario, hash, es_admin) VALUES (?, ?, ?)');
    foreach ($datos as [$usuario, $clave, $esAdmin]) {
        $sent->execute([$usuario, password_hash($clave, PASSWORD_DEFAULT), $esAdmin]);
    }
    return $pdo;
}

/** Corrección 2: rechaza por defecto lo que no cumpla el formato. */
function validar_entrada(string $usuario, string $clave): ?string
{
    if (strlen($usuario) < 1 || strlen($usuario) > 50) {
        return 'Usuario fuera del rango permitido';
    }
    if (strlen($clave) < 1 || strlen($clave) > 128) {
        return 'Clave fuera del rango permitido';
    }
    if (preg_match("/['\";\\-\\/*]/", $usuario) === 1) {
        // Con prepared statements sería inofensivo para el SQL, pero este
        // dato puede ir también a logs u otros destinos: se rechaza aquí.
        return 'Caracteres no permitidos en el usuario';
    }
    return null;
}

/** Autenticación SEGURA: validación + prepared statements + hash. */
function login_seguro(PDO $pdo, string $usuario, string $clave): array
{
    $error = validar_entrada($usuario, $clave);
    if ($error !== null) {
        return [null, $error];
    }

    // Corrección 3: el dato SIEMPRE va como parámetro, nunca dentro del SQL
    $sent = $pdo->prepare('SELECT id, usuario, hash, es_admin FROM usuarios WHERE usuario = :u');
    $sent->execute([':u' => $usuario]);
    $fila = $sent->fetch();

    if ($fila === false) {
        // Corrección 4: mismo mensaje que con clave errónea (no revela si
        // el usuario existe); el detalle real iría al log del servidor.
        return [null, 'Usuario o clave incorrectos'];
    }
    // Corrección 1: comparación contra el hash, nunca contra texto claro
    if (!password_verify($clave, $fila['hash'])) {
        return [null, 'Usuario o clave incorrectos'];
    }
    return [$fila, null];
}

/** Búsqueda segura: patrón validado y pasado como parámetro. */
function buscar_seguro(PDO $pdo, string $patron): array
{
    $patron = trim($patron);
    if (strlen($patron) < 1 || strlen($patron) > 50) {
        throw new InvalidArgumentException('Patrón fuera del rango permitido');
    }
    // El comodín % se concatena al PARÁMETRO, no al SQL
    $sent = $pdo->prepare('SELECT usuario FROM usuarios WHERE usuario LIKE :p LIMIT 20');
    $sent->execute([':p' => '%' . $patron . '%']);
    return $sent->fetchAll();
}

$pdo = crear_base();
echo "=== Laboratorio: login SEGURO (misma base local) ===\n";

echo "Prueba 1: login normal ana / password123\n";
[$fila, $error] = login_seguro($pdo, 'ana', 'password123');
echo '  -> ' . ($fila !== null ? 'ACEPTADO (id ' . $fila['id'] . ')' : "RECHAZADO: $error") . "\n";

echo "Prueba 2: mismo ataque \"' OR '1'='1' --\"\n";
[$fila, $error] = login_seguro($pdo, "' OR '1'='1' --", 'loquesea');
echo '  -> ' . ($fila !== null ? 'ACEPTADO' : "RECHAZADO: $error") . "\n";

echo "Prueba 3: búsqueda con patrón \"' OR 1=1 --\"\n";
try {
    $resultados = buscar_seguro($pdo, "' OR 1=1 --");
    echo '  -> resultados: ' . json_encode($resultados) . "\n";
} catch (InvalidArgumentException $e) {
    echo '  -> RECHAZADO por validación: ' . $e->getMessage() . "\n";
}
