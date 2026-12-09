// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Collections.Generic;

namespace SQLQuest.Models;

/// <summary>Grafo del esquema de una base de datos: tablas (nodos) y claves foráneas (aristas).</summary>
public class SchemaGraph
{
    public List<SchemaTable> Tablas { get; set; } = new();
    public List<SchemaRelacion> Relaciones { get; set; } = new();

    public static SchemaGraph Vacio => new();
}

/// <summary>Una tabla, vista o clave de Redis representada como nodo del esquema.</summary>
public class SchemaTable
{
    public string Nombre { get; set; } = "";
    /// <summary>"tabla", "vista", "redis:hash", "redis:string"... (texto libre).</summary>
    public string Tipo { get; set; } = "tabla";
    /// <summary>Número de filas (o elementos); -1 si no se pudo contar.</summary>
    public long Filas { get; set; }
    public List<SchemaColumna> Columnas { get; set; } = new();
    /// <summary>Hasta 5 filas de ejemplo, alineadas con <see cref="Columnas"/>.</summary>
    public List<string[]> Muestra { get; set; } = new();
    /// <summary>Tabla planificada en el editor que todavía no existe en la base.</summary>
    public bool EnConstruccion { get; set; }

    public override string ToString() => $"{Nombre} ({Tipo}, {Columnas.Count} col.)";
}

/// <summary>Columna (o campo) de un nodo del esquema.</summary>
public class SchemaColumna
{
    public string Nombre { get; set; } = "";
    public string Tipo { get; set; } = "";
    public bool EsPk { get; set; }
    public bool EsFk { get; set; }
    public bool NoNulo { get; set; }
    public bool Unica { get; set; }
    public string? Defecto { get; set; }

    public override string ToString() => $"{Nombre} {Tipo}";
}

/// <summary>Clave foránea: TablaOrigen.ColumnaOrigen → TablaDestino.ColumnaDestino.</summary>
public class SchemaRelacion
{
    public string TablaOrigen { get; set; } = "";
    public string ColumnaOrigen { get; set; } = "";
    public string TablaDestino { get; set; } = "";
    public string ColumnaDestino { get; set; } = "";

    public override string ToString() => $"{TablaOrigen}.{ColumnaOrigen} → {TablaDestino}.{ColumnaDestino}";
}
