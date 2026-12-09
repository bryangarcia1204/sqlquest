<?php
// =====================================================================
// 04_transaccion_transferencia.php — Módulo 02: transacciones con PDO
//
// Crea (si no existe) una base SQLite con una tabla `cuentas` de dos
// filas y realiza TRANSFERENCIAS entre las cuentas dentro de una
// transacción: BEGIN -> UPDATE origen -> UPDATE destino -> COMMIT,
// o bien ROLLBACK si algo falla (saldo insuficiente, cuenta inexistente).
//
// COMO EJECUTARLO (PHP 8 con pdo_sqlite, incluido de serie):
//
//   1) Modo consola (recomendado para este script):
//        php ejemplos/04_transaccion_transferencia.php
//
//   2) Modo web: arranca el servidor integrado desde la raíz del curso
//        php -S localhost:8000
//      y abre:
//        http://localhost:8000/02_sql_intermedio/ejemplos/04_transaccion_transferencia.php
//
// La base de datos de esta demo es practica/banco_demo.db (no toca tienda.db).
// =====================================================================

declare(strict_types=1);

$rutaDb = __DIR__ . DIRECTORY_SEPARATOR . '..' . DIRECTORY_SEPARATOR
        . '..' . DIRECTORY_SEPARATOR . 'practica' . DIRECTORY_SEPARATOR
        . 'banco_demo.db';

$esConsola = (PHP_SAPI === 'cli');
$salto = $esConsola ? "\n" : "<br>\n";
if (!$esConsola) {
    header('Content-Type: text/plain; charset=utf-8');
}

// ---------- Conexión ----------
try {
    $pdo = new PDO('sqlite:' . $rutaDb, null, null, [
        PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
    ]);
} catch (PDOException $e) {
    echo "No se pudo abrir la base de datos: " . $e->getMessage() . $salto;
    exit(1);
}

/** Muestra los saldos actuales de las dos cuentas. */
function mostrarSaldos(PDO $pdo, string $salto): void
{
    $filas = $pdo->query(
        'SELECT id_cuenta, titular, ROUND(saldo, 2) AS saldo '
        . 'FROM cuentas ORDER BY id_cuenta'
    )->fetchAll();
    foreach ($filas as $f) {
        echo "  cuenta #{$f['id_cuenta']} {$f['titular']}: {$f['saldo']}{$salto}";
    }
}

/** Transfiere $monto de una cuenta a otra dentro de una transacción.
 *  Devuelve un mensaje con el resultado (éxito o fallo con ROLLBACK). */
function transferir(PDO $pdo, int $origen, int $destino, float $monto, string $salto): string
{
    if ($monto <= 0) {
        return "FALLO: el monto debe ser positivo (no se abrio transaccion).";
    }
    if ($origen === $destino) {
        return "FALLO: origen y destino no pueden ser la misma cuenta.";
    }
    try {
        $pdo->beginTransaction();                       // BEGIN

        $sent = $pdo->prepare('SELECT saldo FROM cuentas WHERE id_cuenta = ?');
        $sent->bindValue(1, $origen, PDO::PARAM_INT);
        $sent->execute();
        $fila = $sent->fetch();
        if ($fila === false) {
            throw new RuntimeException("la cuenta origen #{$origen} no existe");
        }
        $saldoOrigen = (float) $fila['saldo'];
        if ($saldoOrigen < $monto) {
            throw new RuntimeException(
                "saldo insuficiente en #{$origen} (tiene {$saldoOrigen}, pide {$monto})"
            );
        }

        $sent->bindValue(1, $destino, PDO::PARAM_INT);
        $sent->execute();
        if ($sent->fetch() === false) {
            throw new RuntimeException("la cuenta destino #{$destino} no existe");
        }

        // Dos UPDATE que DEBEN ocurrir juntos o no ocurrir ninguno:
        $upd = $pdo->prepare('UPDATE cuentas SET saldo = saldo - ? WHERE id_cuenta = ?');
        $upd->bindValue(1, $monto);
        $upd->bindValue(2, $origen, PDO::PARAM_INT);
        $upd->execute();

        $upd->bindValue(1, $monto);
        $upd->bindValue(2, $destino, PDO::PARAM_INT);
        $upd->execute();

        $pdo->commit();                                  // COMMIT
        return "OK: se transfirieron {$monto} de #{$origen} a #{$destino}.";
    } catch (Throwable $e) {
        if ($pdo->inTransaction()) {
            $pdo->rollBack();                            // ROLLBACK: todo o nada
        }
        return "FALLO: {$e->getMessage()} (se hizo ROLLBACK: los saldos quedan intactos)";
    }
}

// ---------- Preparación: tabla y datos iniciales ----------
try {
    $pdo->beginTransaction();
    $pdo->exec(
        'CREATE TABLE IF NOT EXISTS cuentas (' .
        ' id_cuenta INTEGER PRIMARY KEY,' .
        ' titular   TEXT NOT NULL,' .
        ' saldo     NUMERIC NOT NULL DEFAULT 0 CHECK (saldo >= 0))'
    );
    $hayCuentas = (int) $pdo->query('SELECT COUNT(*) FROM cuentas')->fetchColumn();
    if ($hayCuentas === 0) {
        $pdo->exec("INSERT INTO cuentas (titular, saldo) VALUES ('Ana Torres', 1000.00)");
        $pdo->exec("INSERT INTO cuentas (titular, saldo) VALUES ('Luis Gomez', 250.00)");
        echo "Tabla 'cuentas' creada con 2 cuentas de ejemplo.{$salto}";
    }
    $pdo->commit();
} catch (Throwable $e) {
    if ($pdo->inTransaction()) {
        $pdo->rollBack();
    }
    echo "Error preparando la tabla: " . $e->getMessage() . $salto;
    exit(1);
}

// ---------- Demostración ----------
echo "==== TRANSFERENCIAS CON TRANSACCION (PDO + SQLite) ===={$salto}";
echo "Saldos iniciales:{$salto}";
mostrarSaldos($pdo, $salto);

echo $salto . "1) Transferencia VALIDA de 150 (Ana -> Luis):{$salto}";
echo "   " . transferir($pdo, 1, 2, 150.0, $salto) . $salto;
mostrarSaldos($pdo, $salto);

echo $salto . "2) Transferencia INVALIDA de 5000 (Luis -> Ana, saldo insuficiente):{$salto}";
echo "   " . transferir($pdo, 2, 1, 5000.0, $salto) . $salto;
echo "   Observa: el primer UPDATE no llego a ejecutarse, pero si otro error";
echo "{$salto}   sucediera a mitad de camino, el ROLLBACK dejaria TODO como estaba.{$salto}";
mostrarSaldos($pdo, $salto);

echo $salto . "3) Transferencia VALIDA de 50 (Luis -> Ana):{$salto}";
echo "   " . transferir($pdo, 2, 1, 50.0, $salto) . $salto;

echo $salto . "4) Cuenta inexistente (destino 99):{$salto}";
echo "   " . transferir($pdo, 1, 99, 10.0, $salto) . $salto;

echo $salto . "Saldos finales:{$salto}";
mostrarSaldos($pdo, $salto);
echo $salto . "Regla de oro: dentro de beginTransaction()/commit() van TODOS los";
echo "{$salto}pasos de una operacion; en el bloque de error, rollBack() y mensaje.{$salto}";

$pdo = null; // cierra la conexión
