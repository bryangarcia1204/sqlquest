<?php
/**
 * Solución Tarea 6 — Transacción de transferencia de stock con PDO (Módulo 05).
 * Uso: php solucion_06.php
 */

declare(strict_types=1);

function abrir(): PDO
{
    return new PDO('sqlite:' . __DIR__ . '/sol06_stock.db', null, null, [
        PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        PDO::ATTR_EMULATE_PREPARES   => false,
    ]);
}

function preparar(PDO $pdo): void
{
    $pdo->exec('CREATE TABLE IF NOT EXISTS productos (
        id_producto INTEGER PRIMARY KEY, nombre TEXT NOT NULL,
        stock INTEGER NOT NULL DEFAULT 0 CHECK (stock >= 0))');
    if ((int) $pdo->query('SELECT COUNT(*) FROM productos')->fetchColumn() > 0) {
        return;
    }
    // Productos de ejemplo controlados (no del CSV, para fijar los números)
    $sent = $pdo->prepare('INSERT INTO productos (id_producto, nombre, stock) VALUES (:i, :n, :s)');
    $sent->execute([':i' => 1, ':n' => 'Almacen A', ':s' => 10]);
    $sent->execute([':i' => 2, ':n' => 'Almacen B', ':s' => 5]);
}

/** Mueve $cantidad unidades del producto A al producto B de forma atómica. */
function transferir(PDO $pdo, int $idOrigen, int $idDestino, int $cantidad): string
{
    if ($cantidad <= 0) {
        return 'La cantidad debe ser positiva.';
    }
    $pdo->beginTransaction();
    try {
        // 1. Leer el stock de origen BLOQUEANDO la fila (FOR UPDATE en MySQL/
        //    PostgreSQL; en SQLite la transacción ya impide escrituras paralelas)
        $sent = $pdo->prepare('SELECT nombre, stock FROM productos WHERE id_producto = :i');
        $sent->execute([':i' => $idOrigen]);
        $origen = $sent->fetch();
        if ($origen === false) {
            throw new RuntimeException("No existe el producto origen $idOrigen");
        }
        $sent->execute([':i' => $idDestino]);
        $destino = $sent->fetch();
        if ($destino === false) {
            throw new RuntimeException("No existe el producto destino $idDestino");
        }
        // 2. Comprobación de negocio
        if ((int) $origen['stock'] < $cantidad) {
            throw new RuntimeException(sprintf(
                'Stock insuficiente en %s: quedan %d y pides %d',
                $origen['nombre'], (int) $origen['stock'], $cantidad));
        }
        // 3. Escrituras: descuento y recargo
        $pdo->prepare('UPDATE productos SET stock = stock - :q WHERE id_producto = :i')
            ->execute([':q' => $cantidad, ':i' => $idOrigen]);
        $pdo->prepare('UPDATE productos SET stock = stock + :q WHERE id_producto = :i')
            ->execute([':q' => $cantidad, ':i' => $idDestino]);
        // 4. Todo bien: confirmar
        $pdo->commit();
        return sprintf('Transferencia OK: %d unidades de %s a %s.',
                       $cantidad, $origen['nombre'], $destino['nombre']);
    } catch (Throwable $e) {
        // Cualquier fallo deja la base EXACTAMENTE como estaba
        $pdo->rollBack();
        return 'TRANSFERENCIA RECHAZADA (rollback): ' . $e->getMessage();
    }
}

function mostrar_stock(PDO $pdo): void
{
    foreach ($pdo->query('SELECT * FROM productos ORDER BY id_producto') as $f) {
        printf("  [%d] %-10s stock=%d\n", $f['id_producto'], $f['nombre'], $f['stock']);
    }
}

$pdo = abrir();
preparar($pdo);

echo "=== Estado inicial ===\n";
mostrar_stock($pdo);

echo "\nCaso 1: transferencia válida (3 unidades de 1 a 2)\n";
echo '  ' . transferir($pdo, 1, 2, 3) . "\n";
mostrar_stock($pdo);

echo "\nCaso 2: transferencia imposible (100 unidades de 2 a 1)\n";
echo '  ' . transferir($pdo, 2, 1, 100) . "\n";
echo "  Estado tras el fallo (debe ser idéntico al anterior):\n";
mostrar_stock($pdo);
