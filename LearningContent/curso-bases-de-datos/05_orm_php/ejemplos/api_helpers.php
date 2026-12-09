<?php
/**
 * api_helpers.php — Funciones comunes de la mini API REST (módulo 05).
 * Contiene la salida JSON y la lectura del cuerpo de la petición.
 */

declare(strict_types=1);

/** Envía la respuesta JSON con el código HTTP indicado y termina. */
function responder(int $codigo, array $datos): never
{
    http_response_code($codigo);
    header('Content-Type: application/json; charset=utf-8');
    echo json_encode($datos, JSON_UNESCAPED_UNICODE | JSON_PRETTY_PRINT);
    exit;
}

/** Lee y decodifica el cuerpo JSON de la petición; 400 si no es válido. */
function leer_cuerpo_json(): array
{
    $crudo = file_get_contents('php://input');
    if ($crudo === false || trim($crudo) === '') {
        responder(400, ['error' => 'Cuerpo de la petición vacío; se espera JSON']);
    }
    $datos = json_decode($crudo, true);
    if (!is_array($datos)) {
        responder(400, ['error' => 'JSON inválido: ' . json_last_error_msg()]);
    }
    return $datos;
}
