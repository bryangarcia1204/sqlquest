// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using SQLQuest.Models;
using SQLQuest.Services;

namespace NexoPruebas;

/// <summary>Pruebas de los cambios de arquitectura (datos en vez de ids fijos, copia SQLite como servicio).</summary>
public static partial class Pruebas
{
    private static void Arquitectura()
    {
        Seccion("Campaña SQLite calculada desde los datos");
        var banco = MissionBank.Cargar();
        Check("se cargan las 48 misiones clásicas/Banco + etapas", banco.TotalMisiones > 200 && banco.Avisos.Count == 0, string.Join("\n", banco.Avisos));
        var principales = banco.BancoPrincipales();
        var contratos = banco.BancoContratos();
        Check($"Banco: {principales.Count} principales y {contratos.Count} contratos", principales.Count == 22 && contratos.Count == 12);
        Check("etiqueta de la primera misión del Banco", banco.EtiquetaSqlite(principales[0]) == "MISIÓN 1/22");
        Check("el jefe final del Banco se reconoce por el dato, no por el id", banco.EtiquetaSqlite(principales.Last(m => m.EsJefeFinal)) == "JEFE FINAL");
        Check("etiqueta del último contrato", banco.EtiquetaSqlite(contratos[^1]) == "CONTRATO ALEATORIO 12/12");
        Check("la clásica acaba en la 14", banco.UltimaClasica == 14);
        var cierres = banco.CierresEtapaSqlite();
        Check("cierres de SQLite: jefe clásico 8, última del Banco en SQLite 114 y jefe del Banco 122",
            cierres.SetEquals(new[] { 8, 114, 122 }), string.Join(",", cierres));
        var perfil = new PlayerProfile();
        Check("PostgreSQL cerrado al empezar", !Carrera.EtapaDesbloqueada("postgres", banco, perfil));
        perfil.NivelesCompletados.Add(114);
        Check("terminar la última misión SQLite del Banco abre PostgreSQL", Carrera.EtapaDesbloqueada("postgres", banco, perfil));
        Check("el último contrato tiene el catálogo completo (dato catalogo_completo)", contratos[^1].CatalogoCompleto && !contratos[0].CatalogoCompleto);

        Seccion("Copia de seguridad SQLite (servicio)");
        using var motor = new MotorSql();
        motor.EjecutarSetup("CREATE TABLE c (id INTEGER PRIMARY KEY, cp TEXT, nota TEXT, saldo REAL, foto BLOB);" +
                            "INSERT INTO c VALUES (1, '00123', 'NULL', 10.5, X'CAFE'), (2, 'O''Brien', NULL, -3, NULL);" +
                            "CREATE INDEX ix_cp ON c(cp); CREATE VIEW v AS SELECT cp FROM c;");
        var copia = CopiaSeguridadSqlite.Volcar(motor, new DateTime(2026, 12, 8));
        Check("el volcado cuenta tablas y filas", copia is { Tablas: 1, Filas: 2 }, copia?.Sql ?? "null");
        using var restaurada = new MotorSql();
        restaurada.EjecutarSetup(copia!.Sql);
        var r = restaurada.Consultar("SELECT cp, typeof(cp), nota IS NULL, hex(foto), saldo FROM c ORDER BY id");
        Check("restaurar: '00123' sigue siendo texto", r!.Filas[0][0] == "00123" && r.Filas[0][1] == "text", string.Join(" | ", r.Filas.Select(f => string.Join(",", f))));
        Check("restaurar: el texto 'NULL' no se vuelve NULL", r.Filas[0][2] == "0");
        Check("restaurar: BLOB y comillas intactos", r.Filas[0][3] == "CAFE" && restaurada.Consultar("SELECT cp FROM c WHERE id = 2")!.Filas[0][0] == "O'Brien");
        Check("restaurar: índice y vista incluidos", restaurada.Consultar("SELECT count(*) FROM sqlite_master WHERE name IN ('ix_cp', 'v')")!.Filas[0][0] == "2");
        var dir = Temp();
        File.WriteAllText(Path.Combine(dir, "backup_bancomax_20261201_101010.sql"), "viejo");
        CopiaSeguridadSqlite.Guardar(copia.Sql, dir);
        CopiaSeguridadSqlite.Guardar(copia.Sql, dir);
        var archivos = Directory.GetFiles(dir).Select(Path.GetFileName).ToArray();
        Check("un único archivo de copia, reescrito (y se borran los antiguos con fecha)",
            archivos.Length == 1 && archivos[0] == "backup_bancomax.sql", string.Join(", ", archivos));
    }
}
