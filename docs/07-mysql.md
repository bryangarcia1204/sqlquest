# 07 · MySQL: PayLibre, la fintech

BANCOMAX ha comprado **PayLibre**, una fintech que funciona sobre MySQL. Es otro servidor relacional, con sus
propias costumbres: motores de almacenamiento (InnoDB), `AUTO_INCREMENT`, backticks para los nombres, `utf8mb4`,
usuarios `'nombre'@'host'` y `mysqldump`. Lo juegas en el contenedor `sqlquest-mysql`.

## Consejos para empezar

- Conéctate: `mysql -h 127.0.0.1 -P 53306 -u root -p sqlquest_lab` (con la contraseña que elegiste al instalar). Ojo: el puerto va
  con **`-P` mayúscula**; `-p` minúscula pide la contraseña.
- Explora: `SHOW DATABASES;`, `USE base;`, `SHOW TABLES;`, `DESCRIBE tabla;`, `SHOW CREATE TABLE tabla;`.
- **Siempre InnoDB**: es el único motor con transacciones y claves foráneas. Con MyISAM un `ROLLBACK` no deshace nada.
- **Siempre `utf8mb4`**: el `utf8` antiguo de MySQL no guarda emojis.
- Activa el **modo estricto** (`sql_mode`): sin él MySQL trunca datos en silencio.
- Los nombres raros van entre **backticks**: `` `orden` ``.

## Comandos que importan

```sql
CREATE TABLE cuentas (id INT AUTO_INCREMENT PRIMARY KEY, saldo DECIMAL(12,2) NOT NULL) ENGINE=InnoDB;
INSERT INTO saldos (cuenta, total) VALUES (1, 50) ON DUPLICATE KEY UPDATE total = VALUES(total);
SELECT extra->>'$.pais' FROM clientes;                          -- JSON
CREATE INDEX idx_mov ON movimientos (cuenta_id, fecha);          -- índice compuesto
START TRANSACTION; … COMMIT;   SELECT … FOR UPDATE SKIP LOCKED;
CREATE USER 'analista'@'localhost' IDENTIFIED BY '…';  GRANT SELECT ON base.* TO 'analista'@'localhost';
DELIMITER //  CREATE PROCEDURE transferir(…) BEGIN … END //  DELIMITER ;
CREATE EVENT limpiar ON SCHEDULE EVERY 1 DAY DO DELETE FROM sesiones WHERE caduca < NOW();
```

En la terminal tienes `mysqldump` para las copias de seguridad.

## Lo que recorre la etapa

Tipos y `AUTO_INCREMENT`, collations y emojis, InnoDB frente a MyISAM, claves foráneas `CASCADE/RESTRICT`, upserts,
columnas JSON y columnas generadas, índices compuestos, de prefijo, únicos e invisibles, `FULLTEXT`, vistas,
procedimientos y funciones almacenadas, triggers, el *Event Scheduler*, usuarios y roles, aislamiento y
`SAVEPOINT`, `FOR UPDATE` y `SKIP LOCKED`, ventanas y CTE recursivas, particionado, `sql_mode`, `mysqldump`,
restauraciones, recuperación de InnoDB tras una caída y recuperación a un punto en el tiempo con el binlog.

## Errores típicos

| Error | Causa | Arreglo |
|---|---|---|
| `Access denied` | Usuario, host o contraseña | Revisa `-u`, `-p` y el `'usuario'@'host'` |
| No conecta al puerto | `-p 53306` en minúscula | `-P 53306` |
| `ROLLBACK` no deshace | Tabla MyISAM | `ALTER TABLE … ENGINE=InnoDB` |
| Emojis como `????` | Charset `utf8` | `utf8mb4` |
| Procedimiento cortado a la mitad | El `;` interno termina la sentencia | `DELIMITER //` antes del `CREATE PROCEDURE` |

## En la oficina

Las tablas de PayLibre son archivadores del back-office, igual que en PostgreSQL: los empleados mueven las
fichas reales del servidor MySQL y el visor enseña qué le pasa a cada fila.
