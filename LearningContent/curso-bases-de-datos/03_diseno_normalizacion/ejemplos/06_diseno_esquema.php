<?php
// =====================================================================
// 06_diseno_esquema.php — Módulo 03: mini-esquema normalizado (N:M)
//
// Crea en SQLite un esquema normalizado autores - libros - editoriales:
//   * un libro pertenece a UNA editorial        (relación 1:N)
//   * un libro tiene VARIOS autores y un autor
//     escribe VARIOS libros                     (relación N:M resuelta
//                                                con la tabla de unión
//                                                libros_autores)
// y consulta el N:M con un JOIN de tres tablas. Además demuestra que la
// restricción UNIQUE de la tabla de unión impide repetir un autor en el
// mismo libro.
//
// COMO EJECUTARLO (PHP 8 con pdo_sqlite, incluido de serie):
//
//   1) Modo consola:    php ejemplos/06_diseno_esquema.php
//   2) Modo web:        php -S localhost:8000   (desde la raíz del curso)
//      y abrir:         http://localhost:8000/03_diseno_normalizacion/ejemplos/06_diseno_esquema.php
//
// La base de datos de esta demo es practica/biblioteca.db (no toca tienda.db).
// =====================================================================

declare(strict_types=1);

$rutaDb = __DIR__ . DIRECTORY_SEPARATOR . '..' . DIRECTORY_SEPARATOR
        . '..' . DIRECTORY_SEPARATOR . 'practica' . DIRECTORY_SEPARATOR
        . 'biblioteca.db';

$esConsola = (PHP_SAPI === 'cli');
$salto = $esConsola ? "\n" : "<br>\n";
if (!$esConsola) {
    header('Content-Type: text/plain; charset=utf-8');
}

try {
    $pdo = new PDO('sqlite:' . $rutaDb, null, null, [
        PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
    ]);
} catch (PDOException $e) {
    echo "No se pudo abrir la base de datos: " . $e->getMessage() . $salto;
    exit(1);
}

// Importante: en SQLite la comprobacion de claves foraneas esta DESACTIVADA
// por defecto en cada conexion; se activa con este PRAGMA. MySQL y PostgreSQL
// la comprueban siempre.
$pdo->exec('PRAGMA foreign_keys = ON');

// ---------- Esquema normalizado ----------
// Reglas aplicadas: PK sustituta en cada tabla, UNIQUE en el nombre de
// editorial y en el ISBN, y la tabla de unión cuya PK compuesta
// (id_libro, id_autor) impide el par repetido.
$pdo->exec('CREATE TABLE IF NOT EXISTS editoriales (
    id_editorial INTEGER PRIMARY KEY,
    nombre       TEXT NOT NULL UNIQUE,
    ciudad       TEXT
)');
$pdo->exec('CREATE TABLE IF NOT EXISTS autores (
    id_autor INTEGER PRIMARY KEY,
    nombre   TEXT NOT NULL UNIQUE
)');
$pdo->exec('CREATE TABLE IF NOT EXISTS libros (
    id_libro     INTEGER PRIMARY KEY,
    titulo       TEXT NOT NULL,
    isbn         TEXT NOT NULL UNIQUE,
    anio         INTEGER,
    id_editorial INTEGER NOT NULL REFERENCES editoriales(id_editorial)
)');
$pdo->exec('CREATE TABLE IF NOT EXISTS libros_autores (
    id_libro INTEGER NOT NULL REFERENCES libros(id_libro),
    id_autor INTEGER NOT NULL REFERENCES autores(id_autor),
    PRIMARY KEY (id_libro, id_autor)
)');

// ---------- Datos de ejemplo (insertar solo si la base está vacía) ----------
$hayDatos = (int) $pdo->query('SELECT COUNT(*) FROM libros')->fetchColumn();
if ($hayDatos === 0) {
    $pdo->beginTransaction();
    try {
        $pdo->exec("INSERT INTO editoriales (nombre, ciudad) VALUES
            ('Editorial Norte', 'Madrid'),
            ('Ediciones Sur',   'Bogota')");

        $pdo->exec("INSERT INTO autores (nombre) VALUES
            ('Gabriel Soto'),
            ('Lucia Pared'),
            ('Andres Silva')");

        $pdo->exec("INSERT INTO libros (titulo, isbn, anio, id_editorial) VALUES
            ('Claves de SQL',      '978-1-001', 2023, 1),
            ('Bases para todos',   '978-1-002', 2024, 1),
            ('Historia del dato',  '978-2-001', 2022, 2)");

        // Relación N:M: dos autores (Gabriel Soto y Lucia Pared) escriben
        // 'Claves de SQL' juntos; Andres Silva (3) escribe 'Bases para todos'.
        $pdo->exec("INSERT INTO libros_autores (id_libro, id_autor) VALUES
            (1, 1),
            (1, 2),
            (2, 3),
            (3, 1)");
        $pdo->commit();
    } catch (Throwable $e) {
        if ($pdo->inTransaction()) {
            $pdo->rollBack();
        }
        echo "Error cargando datos: " . $e->getMessage() . $salto;
        exit(1);
    }
}

/** Consulta de utilidad: ejecuta un SELECT fijo y muestra la tabla. */
function mostrarTabla(PDO $pdo, string $titulo, string $sql, string $salto): void
{
    echo $salto . "---- {$titulo} ----" . $salto;
    $filas = $pdo->query($sql)->fetchAll();
    if ($filas === []) {
        echo "(sin resultados)" . $salto;
        return;
    }
    echo implode(' | ', array_keys($filas[0])) . $salto;
    foreach ($filas as $fila) {
        echo implode(' | ', array_map(
            static fn ($v) => ($v === null) ? 'NULL' : (string) $v,
            $fila
        )) . $salto;
    }
    echo '(' . count($filas) . ' filas)' . $salto;
}

echo "==== MÓDULO 03: ESQUEMA NORMALIZADO autores-libros-editoriales ====" . $salto;

// 1:N : cada libro con su editorial (FK libros.id_editorial)
mostrarTabla($pdo, 'Relacion 1:N - libros con su editorial',
    'SELECT l.titulo, e.nombre AS editorial, l.anio
     FROM libros l
     JOIN editoriales e ON e.id_editorial = l.id_editorial
     ORDER BY l.titulo', $salto);

// N:M : autores por libro, cruzando la tabla de unión (JOIN de 3 tablas)
mostrarTabla($pdo, 'Relacion N:M - libros con sus autores (tabla de union)',
    'SELECT l.titulo, a.nombre AS autor
     FROM libros l
     JOIN libros_autores la ON la.id_libro = l.id_libro
     JOIN autores a         ON a.id_autor  = la.id_autor
     ORDER BY l.titulo, a.nombre', $salto);

// Inverso del N:M: los libros de un autor dado (consulta preparada)
$idAutor = 1; // en una app real: (int) ($_GET['autor'] ?? 0)
$sent = $pdo->prepare(
    'SELECT a.nombre AS autor, l.titulo
     FROM autores a
     JOIN libros_autores la ON la.id_autor = a.id_autor
     JOIN libros l          ON l.id_libro  = la.id_libro
     WHERE a.id_autor = :id
     ORDER BY l.titulo'
);
$sent->bindValue(':id', $idAutor, PDO::PARAM_INT);
$sent->execute();
echo $salto . "---- Libros del autor #{$idAutor} (consulta preparada) ----" . $salto;
foreach ($sent->fetchAll() as $f) {
    echo "{$f['autor']} escribio: {$f['titulo']}" . $salto;
}

// La PK compuesta protege el N:M: repetir el par (libro, autor) debe fallar.
echo $salto . "---- La PK compuesta impide repetir un autor en el mismo libro ----" . $salto;
try {
    $pdo->exec("INSERT INTO libros_autores (id_libro, id_autor) VALUES (1, 1)");
    echo "ERROR: el INSERT repetido NO fue rechazado (no debia pasar)." . $salto;
} catch (PDOException $e) {
    echo "Rechazado correctamente: " . $e->getMessage() . $salto;
}

// La FK impide apuntar a una editorial inexistente.
echo $salto . "---- La FK impide un libro sin editorial real ----" . $salto;
try {
    $pdo->exec("INSERT INTO libros (titulo, isbn, anio, id_editorial)
                VALUES ('Libro fantasma', '978-9-999', 2025, 99)");
    echo "ERROR: el INSERT con editorial 99 NO fue rechazado (no debia pasar)." . $salto;
} catch (PDOException $e) {
    echo "Rechazado correctamente: " . $e->getMessage() . $salto;
}

echo $salto . "Esquema: editoriales (1) --< libros (N) --< libros_autores >-- (N) autores" . $salto;
$pdo = null;
