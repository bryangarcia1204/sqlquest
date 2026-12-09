<?php
// =====================================================================
// 02_consultas_basicas.php — Módulo 01: consultas básicas con PHP 8 + PDO
//
// Hace las mismas consultas básicas que el módulo 01 en teoría
// (SELECT, WHERE, ORDER BY, LIMIT) sobre la base de datos tienda.db
// que crea ejemplos/01_crear_tienda.py.
//
// COMO EJECUTARLO (necesitas PHP 8 con la extensión pdo_sqlite, que
// viene incluida de serie en PHP; NO hay que instalar ningún motor):
//
//   1) Modo consola (lo más sencillo):
//        php ejemplos/02_consultas_basicas.php
//
//   2) Modo web con el servidor integrado de PHP:
//        php -S localhost:8000        (arranca desde la raíz del curso)
//      y abre en el navegador:
//        http://localhost:8000/01_fundamentos_sql/ejemplos/02_consultas_basicas.php
//
// Primero ejecuta 01_crear_tienda.py una vez para que exista tienda.db.
// =====================================================================

declare(strict_types=1);

// La base de datos vive en ../practica/ respecto a este archivo.
$rutaDb = __DIR__ . DIRECTORY_SEPARATOR . '..' . DIRECTORY_SEPARATOR
        . '..' . DIRECTORY_SEPARATOR . 'practica' . DIRECTORY_SEPARATOR
        . 'tienda.db';

$esConsola = (PHP_SAPI === 'cli');
$salto = $esConsola ? "\n" : "<br>\n";

// En modo web enviamos cabecera de texto para verla en el navegador.
if (!$esConsola) {
    header('Content-Type: text/plain; charset=utf-8');
}

if (!file_exists($rutaDb)) {
    echo "No se encontro la base de datos: {$rutaDb}{$salto}";
    echo "Ejecuta primero: python3 ejemplos/01_crear_tienda.py{$salto}";
    exit(1);
}

// ---- Conexión con PDO. SQLite no pide usuario ni contraseña.
try {
    $pdo = new PDO('sqlite:' . $rutaDb, null, null, [
        PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION, // errores como excepciones
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,       // filas como arreglos asociativos
    ]);
} catch (PDOException $e) {
    echo "No se pudo conectar a la base de datos: " . $e->getMessage() . $salto;
    exit(1);
}

/** Ejecuta una consulta fija (sin datos del usuario) y muestra la tabla. */
function mostrarConsulta(PDO $pdo, string $titulo, string $sql): void
{
    global $salto;
    echo $salto . "---- {$titulo} ----" . $salto;
    try {
        $filas = $pdo->query($sql)->fetchAll();
    } catch (PDOException $e) {
        echo "ERROR en la consulta: " . $e->getMessage() . $salto;
        return;
    }
    if ($filas === []) {
        echo "(sin resultados)" . $salto;
        return;
    }
    // Cabecera con los nombres de las columnas
    echo implode(' | ', array_keys($filas[0])) . $salto;
    echo str_repeat('-', 60) . $salto;
    foreach ($filas as $fila) {
        echo implode(' | ', array_map(
            static fn ($v) => ($v === null) ? 'NULL' : (string) $v,
            $fila
        )) . $salto;
    }
    echo '(' . count($filas) . ' filas)' . $salto;
}

echo "==== MÓDULO 01: CONSULTAS BÁSICAS CON PHP + PDO ====" . $salto;
echo "Base de datos: {$rutaDb}" . $salto;

// 1) SELECT de todas las columnas: los primeros 5 clientes
mostrarConsulta($pdo, 'Primeros 5 clientes (SELECT + LIMIT)',
    'SELECT id_cliente, nombre, ciudad, edad FROM clientes ORDER BY id_cliente LIMIT 5');

// 2) WHERE con comparación: productos que cuestan más de 500
mostrarConsulta($pdo, 'Productos con precio > 500 (WHERE)',
    'SELECT nombre, precio FROM productos WHERE precio > 500 ORDER BY precio DESC');

// 3) WHERE con LIKE: clientes cuyo email es de inbox.org
mostrarConsulta($pdo, "Clientes con email en inbox.org (LIKE)",
    "SELECT nombre, email FROM clientes WHERE email LIKE '%inbox.org' ORDER BY nombre");

// 4) AND + BETWEEN: clientes entre 25 y 35 anios
mostrarConsulta($pdo, 'Clientes de 25 a 35 anios (BETWEEN + AND)',
    'SELECT nombre, edad, ciudad FROM clientes WHERE edad BETWEEN 25 AND 35 ORDER BY edad');

// 5) ORDER BY + LIMIT: los 3 productos con menos stock
mostrarConsulta($pdo, '3 productos con menos stock (ORDER BY + LIMIT)',
    'SELECT nombre, stock FROM productos ORDER BY stock ASC LIMIT 3');

// 6) COUNT: cuantas filas hay en cada tabla
mostrarConsulta($pdo, 'Conteo de filas por tabla (COUNT)',
    "SELECT 'clientes' AS tabla, COUNT(*) AS filas FROM clientes
     UNION ALL SELECT 'productos', COUNT(*) FROM productos
     UNION ALL SELECT 'ventas', COUNT(*) FROM ventas");

// ---- Ejemplo adicional con datos del usuario: prepara SIEMPRE la sentencia.
// Si un id llegara de un formulario (por ejemplo $_GET['id']), NUNCA lo
// concatenes en el SQL: usa un marcador :id y bindParam, asi evitas la
// inyeccion SQL (tema del módulo 06).
$idCliente = 2; // en una app real: (int) ($_GET['id'] ?? 0)
$sentencia = $pdo->prepare(
    'SELECT v.id_venta, p.nombre AS producto, v.cantidad, v.total
     FROM ventas v JOIN productos p ON p.id_producto = v.id_producto
     WHERE v.id_cliente = :id
     ORDER BY v.fecha'
);
$sentencia->bindValue(':id', $idCliente, PDO::PARAM_INT);
$sentencia->execute();
$ventas = $sentencia->fetchAll();

echo $salto . "---- Ventas del cliente {$idCliente} (consulta preparada) ----" . $salto;
foreach ($ventas as $v) {
    echo "#{$v['id_venta']}  {$v['producto']}  x{$v['cantidad']}  = {$v['total']}" . $salto;
}
echo '(' . count($ventas) . ' filas)' . $salto;

echo $salto . "Listo. Cierra la conexión implicitamente al terminar el script," . $salto;
echo "o hazlo de forma explicita: \$pdo = null;" . $salto;
$pdo = null;
