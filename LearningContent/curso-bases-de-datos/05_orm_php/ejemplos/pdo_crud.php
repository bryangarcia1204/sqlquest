<?php
/**
 * pdo_crud.php — CRUD de productos con PDO sobre SQLite (menú de consola).
 *
 * La primera ejecución crea pdo_tienda.db junto a este script y carga los
 * productos desde practica/datos/productos.csv (ruta absoluta derivada de
 * __DIR__, para que funcione desde cualquier carpeta actual).
 *
 * Requisitos: PHP 8 con la extensión pdo_sqlite (incluida por defecto).
 * Uso:        php pdo_crud.php
 */

declare(strict_types=1);

const OPCIONES = [
    '1' => 'Crear producto',
    '2' => 'Listar productos',
    '3' => 'Buscar por categoría',
    '4' => 'Actualizar producto',
    '5' => 'Borrar producto',
    '0' => 'Salir',
];

/** Abre la conexión PDO con la configuración recomendada. */
function abrir_conexion(): PDO
{
    $base = __DIR__ . '/pdo_tienda.db';
    $pdo = new PDO('sqlite:' . $base, null, null, [
        PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        PDO::ATTR_EMULATE_PREPARES   => false,
    ]);
    // Claves foráneas activadas por sesión en SQLite
    $pdo->exec('PRAGMA foreign_keys = ON');
    return $pdo;
}

/** Crea las tablas y, si la tabla de productos está vacía, carga el CSV. */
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

    $hayDatos = (int) $pdo->query('SELECT COUNT(*) FROM productos')->fetchColumn();
    if ($hayDatos > 0) {
        return;
    }

    // practica/datos/productos.csv, calculado desde __DIR__:
    // ejemplos/ -> 05_orm_php/ -> curso-bases-de-datos/ -> practica/datos
    $rutaCsv = dirname(__DIR__, 2) . '/practica/datos/productos.csv';
    if (!is_file($rutaCsv)) {
        fwrite(STDERR, "No se encontro el CSV de productos en: $rutaCsv\n");
        exit(1);
    }
    $archivo = fopen($rutaCsv, 'r');
    if ($archivo === false) {
        fwrite(STDERR, "No se pudo abrir el CSV de productos.\n");
        exit(1);
    }
    $cabecera = fgetcsv($archivo, 0, ','); // saltamos la fila de cabecera
    if ($cabecera === false) {
        fwrite(STDERR, "El CSV de productos esta vacio.\n");
        exit(1);
    }
    $insertar = $pdo->prepare(
        'INSERT INTO productos (id_producto, nombre, categoria, precio, stock)
         VALUES (:id, :nombre, :categoria, :precio, :stock)'
    );
    $pdo->beginTransaction();
    while (($fila = fgetcsv($archivo, 0, ',')) !== false) {
        $insertar->execute([
            ':id'        => (int) $fila[0],
            ':nombre'    => $fila[1],
            ':categoria' => $fila[2],
            ':precio'    => (float) $fila[3],
            ':stock'     => (int) $fila[4],
        ]);
    }
    $pdo->commit();
    fclose($archivo);
    echo "[migración] Productos cargados desde: $rutaCsv\n";
}

/** Lee una línea del teclado (con aviso si está vacía y es obligatoria). */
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

/** Lee un entero, repitiendo hasta recibir uno válido. */
function leer_entero(string $mensaje, int $minimo = PHP_INT_MIN, int $maximo = PHP_INT_MAX): int
{
    while (true) {
        $texto = leer($mensaje);
        if (ctype_digit($texto) || preg_match('/^-?\d+$/', $texto) === 1) {
            $valor = (int) $texto;
            if ($valor >= $minimo && $valor <= $maximo) {
                return $valor;
            }
            echo "  Debe estar entre $minimo y $maximo.\n";
        } else {
            echo "  Debes escribir un número entero.\n";
        }
    }
}

/** Lee un número decimal positivo (precio). */
function leer_precio(string $mensaje): float
{
    while (true) {
        $texto = leer($mensaje);
        if (is_numeric($texto) && (float) $texto >= 0) {
            return round((float) $texto, 2);
        }
        echo "  Debes escribir un número >= 0 (por ejemplo 12.50).\n";
    }
}

function accion_crear(PDO $pdo): void
{
    $nombre    = leer('Nombre del producto: ');
    $categoria = leer('Categoría: ');
    $precio    = leer_precio('Precio (>= 0): ');
    $stock     = leer_entero('Stock (>= 0): ', 0);

    $sent = $pdo->prepare(
        'INSERT INTO productos (nombre, categoria, precio, stock)
         VALUES (:nombre, :categoria, :precio, :stock)'
    );
    $sent->execute([
        ':nombre'    => $nombre,
        ':categoria' => $categoria,
        ':precio'    => $precio,
        ':stock'     => $stock,
    ]);
    echo '  Producto creado con id ' . $pdo->lastInsertId() . ".\n";
}

function accion_listar(PDO $pdo): void
{
    $filas = $pdo->query('SELECT * FROM productos ORDER BY id_producto')->fetchAll();
    if ($filas === []) {
        echo "  No hay productos.\n";
        return;
    }
    printf("  %4s  %-24s %-12s %10s  %6s\n", 'id', 'nombre', 'categoría', 'precio', 'stock');
    foreach ($filas as $f) {
        printf(
            "  %4d  %-24s %-12s %10.2f  %6d\n",
            (int) $f['id_producto'],
            (string) $f['nombre'],
            (string) $f['categoria'],
            (float) $f['precio'],
            (int) $f['stock']
        );
    }
}

function accion_buscar(PDO $pdo): void
{
    $patron = leer('Texto a buscar en la categoría: ');
    $sent = $pdo->prepare(
        'SELECT * FROM productos WHERE categoria LIKE :patron ORDER BY nombre'
    );
    // El comodín % va en el PARÁMETRO, nunca concatenado al SQL
    $sent->execute([':patron' => '%' . $patron . '%']);
    $filas = $sent->fetchAll();
    if ($filas === []) {
        echo "  Sin coincidencias.\n";
        return;
    }
    foreach ($filas as $f) {
        printf(
            "  [%4d] %-24s %-12s %8.2f EUR (%d uds)\n",
            (int) $f['id_producto'],
            (string) $f['nombre'],
            (string) $f['categoria'],
            (float) $f['precio'],
            (int) $f['stock']
        );
    }
}

/** Devuelve el producto por id o null, avisando al usuario. */
function pedir_producto(PDO $pdo): ?array
{
    $id = leer_entero('Id del producto: ', 1);
    $sent = $pdo->prepare('SELECT * FROM productos WHERE id_producto = :id');
    $sent->execute([':id' => $id]);
    $fila = $sent->fetch();
    if ($fila === false) {
        echo "  No existe un producto con id $id.\n";
        return null;
    }
    return $fila;
}

function accion_actualizar(PDO $pdo): void
{
    $fila = pedir_producto($pdo);
    if ($fila === null) {
        return;
    }
    echo "  Editando '{$fila['nombre']}' (precio {$fila['precio']}, stock {$fila['stock']}).\n";
    echo "  Deja el campo vacío para conservar el valor actual.\n";

    $nombre    = leer('  Nuevo nombre: ', false);
    $categoria = leer('  Nueva categoría: ', false);
    $nuevoPrecio = null;
    $textoPrecio = leer('  Nuevo precio: ', false);
    if ($textoPrecio !== '') {
        if (!is_numeric($textoPrecio) || (float) $textoPrecio < 0) {
            echo "  Precio inválido; se conserva el anterior.\n";
        } else {
            $nuevoPrecio = round((float) $textoPrecio, 2);
        }
    }
    $nuevoStock = null;
    $textoStock = leer('  Nuevo stock: ', false);
    if ($textoStock !== '') {
        if (preg_match('/^\d+$/', $textoStock) !== 1) {
            echo "  Stock inválido; se conserva el anterior.\n";
        } else {
            $nuevoStock = (int) $textoStock;
        }
    }

    $sent = $pdo->prepare(
        'UPDATE productos
         SET nombre = :nombre, categoria = :categoria, precio = :precio, stock = :stock
         WHERE id_producto = :id'
    );
    $sent->execute([
        ':nombre'    => $nombre !== '' ? $nombre : $fila['nombre'],
        ':categoria' => $categoria !== '' ? $categoria : $fila['categoria'],
        ':precio'    => $nuevoPrecio ?? (float) $fila['precio'],
        ':stock'     => $nuevoStock ?? (int) $fila['stock'],
        ':id'        => (int) $fila['id_producto'],
    ]);
    echo "  Producto actualizado.\n";
}

function accion_borrar(PDO $pdo): void
{
    $fila = pedir_producto($pdo);
    if ($fila === null) {
        return;
    }
    $confirmar = leer("  Se borrará '{$fila['nombre']}'. Escribe SI para confirmar: ");
    if (strtoupper($confirmar) !== 'SI') {
        echo "  Cancelado.\n";
        return;
    }
    $sent = $pdo->prepare('DELETE FROM productos WHERE id_producto = :id');
    $sent->execute([':id' => (int) $fila['id_producto']]);
    echo "  Producto borrado.\n";
}

/** Punto de entrada: conexión, preparación y bucle del menú. */
function main(): void
{
    try {
        $pdo = abrir_conexion();
        preparar_base($pdo);
    } catch (PDOException $e) {
        fwrite(STDERR, 'Error de conexión: ' . $e->getMessage() . "\n");
        exit(1);
    }

    echo "=== CRUD de productos con PDO (pdo_tienda.db) ===\n";
    while (true) {
        echo "\n1) Crear  2) Listar  3) Buscar  4) Actualizar  5) Borrar  0) Salir\n";
        $opcion = leer('Opción: ', false);
        if ($opcion === '0') {
            echo "Hasta luego.\n";
            return;
        }
        try {
            match ($opcion) {
                '1' => accion_crear($pdo),
                '2' => accion_listar($pdo),
                '3' => accion_buscar($pdo),
                '4' => accion_actualizar($pdo),
                '5' => accion_borrar($pdo),
                default => print("Opción no válida; elige un número del menú.\n"),
            };
        } catch (PDOException $e) {
            echo '  Error de base de datos: ' . $e->getMessage() . "\n";
        }
    }
}

main();
