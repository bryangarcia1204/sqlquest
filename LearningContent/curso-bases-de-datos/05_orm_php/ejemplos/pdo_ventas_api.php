<?php
/**
 * pdo_ventas_api.php — Mini API REST en JSON con PDO sobre SQLite.
 *
 * Endpoints (todos sobre /productos):
 *   GET    /productos          lista todos los productos
 *   GET    /productos/{id}     un producto concreto
 *   POST   /productos          crea (cuerpo JSON: nombre, categoria, precio, stock)
 *   PUT    /productos/{id}     actualiza (cuerpo JSON con los campos a cambiar)
 *   DELETE /productos/{id}     borra
 *
 * Cómo ejecutarla (necesita PHP 8 con pdo_sqlite):
 *   php -S localhost:8000 pdo_ventas_api.php
 *
 * Cómo probarla con curl desde otra terminal:
 *   curl http://localhost:8000/productos
 *   curl http://localhost:8000/productos/1
 *   curl -X POST http://localhost:8000/productos -H "Content-Type: application/json" \
 *        -d '{"nombre":"Webcam HD","categoria":"Electronica","precio":59.9,"stock":12}'
 *   curl -X PUT http://localhost:8000/productos/16 -H "Content-Type: application/json" \
 *        -d '{"precio":49.9,"stock":20}'
 *   curl -X DELETE http://localhost:8000/productos/16
 *
 * La base pdo_api.db se crea junto a este script y se carga desde
 * practica/datos/productos.csv la primera vez.
 */

declare(strict_types=1);

require_once __DIR__ . '/api_helpers.php';

const TABLA_VALIDA = 'productos';

function abrir_conexion(): PDO
{
    $pdo = new PDO('sqlite:' . __DIR__ . '/pdo_api.db', null, null, [
        PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        PDO::ATTR_EMULATE_PREPARES   => false,
    ]);
    $pdo->exec('PRAGMA foreign_keys = ON');
    return $pdo;
}

function preparar_base(PDO $pdo): void
{
    $pdo->exec('
        CREATE TABLE IF NOT EXISTS productos (
            id_producto INTEGER PRIMARY KEY,
            nombre      TEXT    NOT NULL,
            categoria   TEXT,
            precio      REAL    NOT NULL CHECK (precio >= 0),
            stock       INTEGER NOT NULL DEFAULT 0
        )
    ');
    if ((int) $pdo->query('SELECT COUNT(*) FROM productos')->fetchColumn() > 0) {
        return;
    }
    $rutaCsv = dirname(__DIR__, 2) . '/practica/datos/productos.csv';
    if (!is_file($rutaCsv)) {
        responder(500, ['error' => "No se encontro el CSV de datos: $rutaCsv"]);
    }
    $archivo = fopen($rutaCsv, 'r');
    fgetcsv($archivo, 0, ',');
    $insertar = $pdo->prepare(
        'INSERT INTO productos (id_producto, nombre, categoria, precio, stock)
         VALUES (:id, :nombre, :categoria, :precio, :stock)'
    );
    $pdo->beginTransaction();
    while (($f = fgetcsv($archivo, 0, ',')) !== false) {
        $insertar->execute([
            ':id'        => (int) $f[0],
            ':nombre'    => $f[1],
            ':categoria' => $f[2],
            ':precio'    => (float) $f[3],
            ':stock'     => (int) $f[4],
        ]);
    }
    $pdo->commit();
    fclose($archivo);
}

/** Valida el cuerpo JSON de POST/PUT y devuelve los campos limpios. */
function validar_cuerpo(array $datos, bool $paraCreacion): array
{
    $limpio = [];
    if (isset($datos['nombre'])) {
        $nombre = trim((string) $datos['nombre']);
        if ($nombre === '' || mb_strlen($nombre) > 150) {
            responder(422, ['error' => 'El campo nombre debe tener 1-150 caracteres']);
        }
        $limpio['nombre'] = $nombre;
    } elseif ($paraCreacion) {
        responder(422, ['error' => 'Falta el campo obligatorio: nombre']);
    }
    if (isset($datos['categoria'])) {
        $limpio['categoria'] = trim((string) $datos['categoria']);
    }
    if (isset($datos['precio'])) {
        if (!is_numeric($datos['precio']) || (float) $datos['precio'] < 0) {
            responder(422, ['error' => 'El campo precio debe ser un numero >= 0']);
        }
        $limpio['precio'] = round((float) $datos['precio'], 2);
    } elseif ($paraCreacion) {
        responder(422, ['error' => 'Falta el campo obligatorio: precio']);
    }
    if (isset($datos['stock'])) {
        if (!is_int($datos['stock']) || $datos['stock'] < 0) {
            responder(422, ['error' => 'El campo stock debe ser un entero >= 0']);
        }
        $limpio['stock'] = $datos['stock'];
    } elseif ($paraCreacion) {
        responder(422, ['error' => 'Falta el campo obligatorio: stock']);
    }
    return $limpio;
}

/** GET /productos y GET /productos/{id} */
function obtener(PDO $pdo, ?int $id): void
{
    if ($id === null) {
        // Filtro opcional ?categoria=xxx con consulta preparada
        $categoria = $_GET['categoria'] ?? null;
        if ($categoria !== null && $categoria !== '') {
            $sent = $pdo->prepare('SELECT * FROM productos WHERE categoria LIKE :c ORDER BY id_producto');
            $sent->execute([':c' => '%' . $categoria . '%']);
        } else {
            $sent = $pdo->query('SELECT * FROM productos ORDER BY id_producto');
        }
        responder(200, ['datos' => $sent->fetchAll()]);
    }
    $sent = $pdo->prepare('SELECT * FROM productos WHERE id_producto = :id');
    $sent->execute([':id' => $id]);
    $fila = $sent->fetch();
    if ($fila === false) {
        responder(404, ['error' => "No existe el producto $id"]);
    }
    responder(200, ['datos' => $fila]);
}

/** POST /productos */
function crear(PDO $pdo, array $datos): void
{
    $limpio = validar_cuerpo($datos, true);
    $sent = $pdo->prepare(
        'INSERT INTO productos (nombre, categoria, precio, stock)
         VALUES (:nombre, :categoria, :precio, :stock)'
    );
    $sent->execute([
        ':nombre'    => $limpio['nombre'],
        ':categoria' => $limpio['categoria'] ?? '',
        ':precio'    => $limpio['precio'],
        ':stock'     => $limpio['stock'],
    ]);
    $id = (int) $pdo->lastInsertId();
    responder(201, ['datos' => ['id_producto' => $id] + $limpio]);
}

/** PUT /productos/{id} */
function actualizar(PDO $pdo, int $id, array $datos): void
{
    $limpio = validar_cuerpo($datos, false);
    if ($limpio === []) {
        responder(422, ['error' => 'Envia al menos un campo para actualizar']);
    }
    $existe = $pdo->prepare('SELECT COUNT(*) FROM productos WHERE id_producto = :id');
    $existe->execute([':id' => $id]);
    if ((int) $existe->fetchColumn() === 0) {
        responder(404, ['error' => "No existe el producto $id"]);
    }
    // Los NOMBRES DE COLUMNA no vienen del usuario: salen del array $limpio,
    // que solo acepta las claves validadas arriba (lista blanca implícita).
    $asignaciones = [];
    $parametros = [':id' => $id];
    foreach ($limpio as $columna => $valor) {
        $asignaciones[] = "$columna = :$columna";
        $parametros[":$columna"] = $valor;
    }
    $sql = 'UPDATE productos SET ' . implode(', ', $asignaciones) . ' WHERE id_producto = :id';
    $pdo->prepare($sql)->execute($parametros);

    $sent = $pdo->prepare('SELECT * FROM productos WHERE id_producto = :id');
    $sent->execute([':id' => $id]);
    responder(200, ['datos' => $sent->fetch()]);
}

/** DELETE /productos/{id} */
function borrar(PDO $pdo, int $id): void
{
    $sent = $pdo->prepare('DELETE FROM productos WHERE id_producto = :id');
    $sent->execute([':id' => $id]);
    if ($sent->rowCount() === 0) {
        responder(404, ['error' => "No existe el producto $id"]);
    }
    responder(200, ['mensaje' => "Producto $id borrado"]);
}

/** Extrae el id de la ruta /productos/{id} o null. */
function id_de_ruta(string $ruta): ?int
{
    if (preg_match('#^/productos/(\d+)$#', $ruta, $coincidencias) === 1) {
        return (int) $coincidencias[1];
    }
    return null;
}

// ---------------------------- Punto de entrada ----------------------------
$pdo = abrir_conexion();
preparar_base($pdo);

$metodo = $_SERVER['REQUEST_METHOD'] ?? 'GET';
$ruta   = parse_url($_SERVER['REQUEST_URI'] ?? '/', PHP_URL_PATH);
$id     = id_de_ruta((string) $ruta);

// Solo aceptamos /productos o /productos/{id}
if ($ruta !== '/productos' && $id === null) {
    responder(404, ['error' => 'Ruta no encontrada. Usa /productos o /productos/{id}']);
}

$cuerpo = [];
if (in_array($metodo, ['POST', 'PUT'], true)) {
    $cuerpo = leer_cuerpo_json();
}

try {
    match ($metodo) {
        'GET'    => obtener($pdo, $id),
        'POST'   => $id === null ? crear($pdo, $cuerpo)
                                 : responder(405, ['error' => 'POST solo en /productos']),
        'PUT'    => $id !== null ? actualizar($pdo, $id, $cuerpo)
                                 : responder(405, ['error' => 'PUT requiere /productos/{id}']),
        'DELETE' => $id !== null ? borrar($pdo, $id)
                                 : responder(405, ['error' => 'DELETE requiere /productos/{id}']),
        default  => responder(405, ['error' => "Metodo $metodo no soportado"]),
    };
} catch (PDOException $e) {
    // Nunca mostramos el error crudo de la BD al cliente (ver módulo 06)
    responder(500, ['error' => 'Error interno de base de datos']);
}
