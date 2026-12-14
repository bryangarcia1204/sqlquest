// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using SQLQuest.ViewModels;

namespace SQLQuest.Services;

/// <summary>Autoría del juego: un único sitio para el copyright y el enlace al creador.</summary>
public static class Creditos
{
    public const string Estudio = "Florat Estudios";
    public const string Autor = "Brayan Garcias";
    public const string Portafolio = "https://byg-dev.vercel.app/";
    public const string PortafolioCorto = "byg-dev.vercel.app";
    public const string Licencia = "PolyForm Noncommercial 1.0.0";

    public static string Version =>
        typeof(Creditos).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "";

    /// <summary>«© 2026 Florat Estudios · Brayan Garcias»</summary>
    public static string Copyright => $"© 2026 {Estudio} · {Autor}";
    public static string LineaCompleta => $"SQLQuest {Version} · {Copyright} · uso no comercial";

    /// <summary>
    /// Ruta para mostrar en pantalla: la carpeta personal se abrevia como «~» (no enseña el nombre de usuario
    /// en capturas o directos). Solo es visual: el juego sigue usando la ruta completa.
    /// </summary>
    public static string RutaVisible(string? ruta)
    {
        if (string.IsNullOrEmpty(ruta)) return "";
        var casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('/', '\\');
        var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME")?.TrimEnd('/');
        if (!string.IsNullOrEmpty(config) && ruta.StartsWith(config + "/", StringComparison.Ordinal))
            return "~/.config" + ruta[config.Length..];
        return casa.Length > 1 && ruta.StartsWith(casa, StringComparison.OrdinalIgnoreCase) ? "~" + ruta[casa.Length..] : ruta;
    }

    /// <summary>Abre el portafolio del creador en el navegador del sistema.</summary>
    public static RelayCommand AbrirPortafolioCommand { get; } = new(() => AbrirEnlace(Portafolio));

    public static void AbrirEnlace(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return;
        Lanzar(uri);
    }

    /// <summary>
    /// Abre en el navegador del sistema una página del servidor local del juego (http://127.0.0.1:puerto). Solo admite
    /// direcciones de este equipo. false si no es local o no hay navegador que la abra.
    /// </summary>
    public static bool AbrirLocal(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || !uri.IsLoopback) return false;
        return Lanzar(uri);
    }

    private static bool Lanzar(Uri uri)
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })?.Dispose();
            else
            {
                var psi = new ProcessStartInfo(RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "open" : "xdg-open") { UseShellExecute = false };
                psi.ArgumentList.Add(uri.AbsoluteUri);
                Process.Start(psi)?.Dispose();
            }
            return true;
        }
        catch { return false; /* sin navegador del sistema */ }
    }
}
