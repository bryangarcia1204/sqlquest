// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.IO;
using System.Text;

namespace SQLQuest.Services;

/// <summary>
/// Escritura de archivos que no se pueden perder a medias (perfil, marcas de servidor…).
///
/// Siempre se reescriben LOS MISMOS archivos, nunca se acumulan copias:
///   · <c>ruta.tmp</c>  — se escribe y se vuelca a disco; si se corta aquí, el original sigue intacto.
///   · <c>ruta</c>      — el tmp lo sustituye de golpe (rename atómico).
///   · <c>ruta.bak</c>  — una única copia del guardado anterior, que se sobrescribe en cada guardado.
/// </summary>
public static class ArchivoSeguro
{
    private static readonly object Cerrojo = new();

    public static string RutaBak(string ruta) => ruta + ".bak";

    /// <summary>Escribe <paramref name="contenido"/> en <paramref name="ruta"/> de forma atómica.
    /// Con <paramref name="conCopia"/>, la versión anterior queda en <c>ruta.bak</c> (una sola copia).</summary>
    public static void Escribir(string ruta, string contenido, bool conCopia = true)
    {
        lock (Cerrojo)
        {
            var tmp = ruta + ".tmp";
            var bytes = new UTF8Encoding(false).GetBytes(contenido);
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(flushToDisk: true);
            }

            if (File.Exists(ruta))
            {
                if (conCopia)
                {
                    // Replace: ruta → ruta.bak y tmp → ruta en una sola operación del sistema.
                    try { File.Replace(tmp, ruta, RutaBak(ruta), ignoreMetadataErrors: true); return; }
                    catch (PlatformNotSupportedException) { File.Copy(ruta, RutaBak(ruta), overwrite: true); }
                    catch (IOException) { File.Copy(ruta, RutaBak(ruta), overwrite: true); }
                }
            }
            File.Move(tmp, ruta, overwrite: true);
        }
    }

    /// <summary>
    /// Lee <paramref name="ruta"/> y la valida con <paramref name="valido"/>; si falta o está dañada, prueba con
    /// <c>ruta.bak</c>. Si el principal estaba dañado se aparta a <c>ruta.danado</c> (un único archivo, se sobrescribe)
    /// para no perderlo al guardar encima. Devuelve null si no hay nada aprovechable.
    /// </summary>
    public static T? Leer<T>(string ruta, Func<string, T?> valido, out bool recuperadoDeCopia) where T : class
    {
        recuperadoDeCopia = false;
        lock (Cerrojo)
        {
            bool principalDanado = false;
            if (File.Exists(ruta))
            {
                try
                {
                    var r = valido(File.ReadAllText(ruta));
                    if (r is not null) return r;
                }
                catch { }
                principalDanado = true;
            }

            var bak = RutaBak(ruta);
            if (File.Exists(bak))
            {
                try
                {
                    var r = valido(File.ReadAllText(bak));
                    if (r is not null)
                    {
                        if (principalDanado) try { File.Copy(ruta, ruta + ".danado", overwrite: true); } catch { }
                        // El principal vuelve a ser la copia buena. Si no, el siguiente Escribir movería el archivo
                        // dañado a .bak (pisando la única copia buena) y otro fallo después ya no tendría arreglo.
                        try { File.Copy(bak, ruta, overwrite: true); } catch { }
                        recuperadoDeCopia = true;
                        return r;
                    }
                }
                catch { }
            }

            if (principalDanado) try { File.Copy(ruta, ruta + ".danado", overwrite: true); } catch { }
            return null;
        }
    }
}
