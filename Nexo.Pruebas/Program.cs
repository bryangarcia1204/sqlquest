// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Text;
using NexoPruebas;
using SQLQuest.Services.Nexo;
using NexoApi = SQLQuest.Services.Nexo.Nexo;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length >= 2 && args[0] == "run")
{
    var dir = Path.GetFullPath(args[1]);
    var entrada = args.Length >= 3 ? args[2] : "main.nx";
    var host = new NexoHost { RaizSandbox = dir };
    var res = NexoApi.EjecutarProyecto(dir, entrada, host);
    Console.Write(res.Salida);
    foreach (var e in res.Errores) Console.Error.WriteLine(e.Descripcion);
    if (res.SqlEjecutado.Count > 0)
    {
        Console.WriteLine("\n── SQL ejecutado ──");
        foreach (var s in res.SqlEjecutado) Console.WriteLine(s);
    }
    Console.WriteLine($"\n({res.Duracion.TotalMilliseconds:0} ms)");
    return res.Exito ? 0 : 1;
}

if (args.Length >= 1 && args[0] == "test")
    return Pruebas.Ejecutar(args.Skip(1).FirstOrDefault());

Console.WriteLine("Uso: dotnet run --project Nexo.Pruebas -- run <carpeta> [archivo.nx]");
Console.WriteLine("     dotnet run --project Nexo.Pruebas -- test [filtro]");
return 2;
