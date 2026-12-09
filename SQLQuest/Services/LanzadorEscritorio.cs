// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace SQLQuest.Services;

/// <summary>
/// Linux: los gestores de archivos no muestran iconos en los ejecutables. El paquete trae «SQLQuest.desktop»
/// (lanzador con el logo); al abrir el juego se ajustan sus rutas a la carpeta actual y se marca como de confianza,
/// y el ejecutable recibe el logo como icono. Solo toca archivos de la propia carpeta del juego: no instala nada.
/// </summary>
public static class LanzadorEscritorio
{
    public static void Ajustar()
    {
        if (!OperatingSystem.IsLinux()) return;
        _ = Task.Run(() =>
        {
            try
            {
                var dir = AppContext.BaseDirectory.TrimEnd('/');
                var exe = Path.Combine(dir, "SQLQuest");
                var logo = Path.Combine(dir, "logo.png");
                var lanzador = Path.Combine(dir, "SQLQuest.desktop");
                if (!File.Exists(lanzador) || !File.Exists(logo)) return;
                var contenido = string.Join('\n',
                    "[Desktop Entry]",
                    "Type=Application",
                    "Name=SQLQuest · Jugar",
                    "Comment=SQLQuest: Ascenso en BANCOMAX",
                    $"Exec=\"{ArgumentoExec(exe)}\"",
                    $"Path={ValorDesktop(dir)}",
                    $"Icon={ValorDesktop(logo)}",
                    "Terminal=false",
                    "Categories=Game;Education;",
                    "");
                if (File.ReadAllText(lanzador) != contenido) File.WriteAllText(lanzador, contenido);
                File.SetUnixFileMode(lanzador, File.GetUnixFileMode(lanzador) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
                Gio(lanzador, "metadata::trusted", "true");
                Gio(exe, "metadata::custom-icon", new Uri(logo).AbsoluteUri);
            }
            catch { /* es solo cosmético */ }
        });
    }

    /// <summary>Valor de cadena de un .desktop: la barra invertida se escribe doble.</summary>
    private static string ValorDesktop(string s) => s.Replace("\\", "\\\\");

    /// <summary>
    /// Argumento entre comillas de la clave Exec (especificación Desktop Entry): dentro de "…" se escapan
    /// " ` $ y \ con barra (que a su vez se dobla por ser un valor de cadena) y % se escribe %%.
    /// Antes una carpeta con «$», comillas o «%» dejaba el lanzador roto.
    /// </summary>
    private static string ArgumentoExec(string ruta)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in ruta)
            sb.Append(c switch
            {
                '"' or '`' or '$' => "\\\\" + c,  // archivo: \\" → argumento: \" → "
                '\\' => "\\\\\\\\",            // archivo: \\\\ → argumento: \\ → \
                '%' => "%%",
                _ => c.ToString(),
            });
        return sb.ToString();
    }

    private static void Gio(string archivo, string clave, string valor)
    {
        try
        {
            var psi = new ProcessStartInfo("gio") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (var a in new[] { "set", archivo, clave, valor }) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            p?.WaitForExit(3000);
        }
        catch { /* sin gio (KDE u otros): el lanzador .desktop ya muestra el logo */ }
    }
}
