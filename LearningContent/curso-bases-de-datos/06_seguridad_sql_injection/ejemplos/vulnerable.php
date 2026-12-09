<?php
/**
 * vulnerable.php — Versión INSEGURA didáctica (Módulo 06).
 *
 * ATENCIÓN: código deliberadamente vulnerable, SOLO para el laboratorio del
 * módulo 06 sobre una base SQLite local (usuarios_vulnerable.db) que este
 * mismo script crea. Cada agujero está marcado con el comentario "AGUJERO".
 * La versión corregida es seguro.php.
 *
 * Uso: php vulnerable.php
 */

declare(strict_types=1);

function crear_base(): PDO
{
    $ruta = __DIR__ . '/usuarios_vulnerable.db';
    if (is_file($ruta)) {
        unlink($ruta); // laboratorio: se recrea en cada ejecución
    }
    $pdo = new PDO('sqlite:' . $ruta, null, null, [
        PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
    ]);
    $pdo->exec('CREATE TABLE usuarios (
        id INTEGER PRIMARY KEY,
        usuario TEXT UNIQUE,
        clave TEXT,
        es_admin INTEGER DEFAULT 0)');
    // AGUJERO 1: contraseñas en texto claro en la base
    $datos = [['ana', 'password123', 0], ['luis', 'qwerty', 0], ['admin', 'admin', 1]];
    $sent = $pdo->prepare('INSERT INTO usuarios (usuario, clave, es_admin) VALUES (?, ?, ?)');
    foreach ($datos as $f) {
        $sent->execute($f);
    }
    return $pdo;
}

/**
 * Autenticación VULNERABLE por interpolación de variables en el SQL.
 */
function login_vulnerable(PDO $pdo, string $usuario, string $clave): ?array
{
    // AGUJERO 2 (el principal): los datos viajan DENTRO del SQL. Una comilla
    // en $usuario cierra el literal y lo que sigue se interpreta como código:
    //   usuario = "' OR '1'='1' --"
    // produce: WHERE usuario = '' OR '1'='1' --' AND clave = '...'
    // y la consulta devuelve filas sin clave correcta.
    $sql = "SELECT id, usuario, es_admin FROM usuarios
            WHERE usuario = '$usuario' AND clave = '$clave'";

    // AGUJERO 3: query() sin preparar no aplica ningún escapado; PDO con
    // ATTR_EMULATE_PREPARES=false y prepare() sería lo correcto.
    try {
        $fila = $pdo->query($sql)->fetch();
    } catch (PDOException $e) {
        // AGUJERO 4: mostrar el error crudo del motor al "usuario" es un
        // regalo para el atacante (reconocimiento). Aquí se muestra a propósito.
        echo "  [error crudo expuesto] " . $e->getMessage() . "\n";
        return null;
    }
    // AGUJERO 5: con cualquier fila se da por autenticado, aunque la clave
    // no coincida (payload ' OR '1'='1).
    return $fila === false ? null : $fila;
}

/** Búsqueda VULNERABLE: patrón sin escapar dentro del SQL. */
function buscar_vulnerable(PDO $pdo, string $patron): array
{
    // AGUJERO 6: además de la inyección, el usuario controla los comodines %.
    $sql = "SELECT usuario, clave FROM usuarios WHERE usuario LIKE '%$patron%'";
    return $pdo->query($sql)->fetchAll();
}

$pdo = crear_base();
echo "=== Laboratorio: login VULNERABLE (solo base SQLite local) ===\n";

echo "Prueba 1: login normal ana / password123\n";
$fila = login_vulnerable($pdo, 'ana', 'password123');
echo '  -> ' . ($fila !== null ? 'ACEPTADO (id ' . $fila['id'] . ')' : 'RECHAZADO') . "\n";

echo "Prueba 2: ataque con usuario = \"' OR '1'='1' --\" y clave al azar\n";
$fila = login_vulnerable($pdo, "' OR '1'='1' --", 'no-se-la-clave');
echo '  -> ' . ($fila !== null ? 'ACEPTADO (¡VULNERABILIDAD! usuario ' . $fila['usuario'] . ')' : 'RECHAZADO') . "\n";

echo "Prueba 3: búsqueda con patrón \"%' OR '1'='1\"\n";
foreach (buscar_vulnerable($pdo, "%' OR '1'='1") as $f) {
    echo "  fila filtrada: {$f['usuario']} / {$f['clave']}  <-- volcado de datos\n";
}
