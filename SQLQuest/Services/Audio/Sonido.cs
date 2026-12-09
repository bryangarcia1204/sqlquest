// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.IO;
using Avalonia.Threading;
using SQLQuest.Models;

namespace SQLQuest.Services.Audio;

/// <summary>
/// Punto único de acceso al audio del juego. Las pantallas solo dicen QUÉ pasó
/// (<c>Sonido.Reproducir(Efecto.Objetivo)</c>); la mezcla, los volúmenes y la música
/// los gestiona el motor. Si el audio no está disponible, todas las llamadas son inocuas.
/// </summary>
public static class Sonido
{
    private static MotorAudio? _motor;
    private static PlayerProfile? _perfil;
    private static DispatcherTimer? _guardado;
    private static DateTime _ultimo = DateTime.MinValue;

    /// <summary>Cambió algo visible (canción, disponibilidad). Se notifica en el hilo de la interfaz.</summary>
    public static event Action? Cambio;

    public static bool Disponible => _motor?.Funcionando == true;
    public static int PistaActual => _motor?.PistaActual ?? 0;
    public static int TotalPistas => _motor?.TotalPistas ?? 0;

    public static void Iniciar(PlayerProfile perfil)
    {
        if (_motor is not null) return;
        _perfil = perfil;
        try
        {
            _motor = new MotorAudio(Path.Combine(AppContext.BaseDirectory, "Musica"));
            _motor.Cambio += () => Dispatcher.UIThread.Post(() => Cambio?.Invoke());
            Aplicar();
        }
        catch (Exception ex)
        {
            Program.RegistrarError("audio: no se pudo iniciar", ex);
            _motor = null;
        }
    }

    public static void Cerrar()
    {
        GuardarYa();
        _motor?.Dispose();
        _motor = null;
    }

    public static void Reproducir(Efecto efecto)
    {
        _ultimo = DateTime.UtcNow;
        _motor?.Reproducir(efecto);
    }

    /// <summary>Reproduce el efecto pasado un instante (p. ej. el ascenso de rango tras la fanfarria).</summary>
    public static void ReproducirTras(Efecto efecto, TimeSpan retraso) =>
        DispatcherTimer.RunOnce(() => Reproducir(efecto), retraso);

    /// <summary>¿Ha sonado algún efecto hace menos de <paramref name="margen"/>? Evita apilar avisos genéricos sobre uno concreto.</summary>
    public static bool SonoHace(TimeSpan margen) => DateTime.UtcNow - _ultimo < margen;

    /// <summary>Sonido de veredicto tras ejecutar código: error, objetivo nuevo o ejecución sin novedades.</summary>
    public static void Veredicto(bool huboError, bool objetivosNuevos)
    {
        if (huboError) Reproducir(Efecto.Error);
        else if (objetivosNuevos) Reproducir(Efecto.Objetivo);
        else Reproducir(Efecto.ConsultaOk);
    }

    public static void Contexto(ContextoMusical c) => _motor?.Contexto(c);
    public static void VentanaVisible(bool visible) => _motor?.VentanaVisible(visible);
    public static void SiguienteCancion() => _motor?.SiguientePista();

    // ------------------------------------------------------------------ preferencias (perfil del jugador)

    public static bool MusicaActiva
    {
        get => _perfil?.MusicaActiva ?? true;
        set { if (_perfil is null) return; _perfil.MusicaActiva = value; Aplicar(); GuardarLuego(); }
    }

    public static bool EfectosActivos
    {
        get => _perfil?.EfectosActivos ?? true;
        set { if (_perfil is null) return; _perfil.EfectosActivos = value; Aplicar(); GuardarLuego(); }
    }

    /// <summary>Volumen de la música, 0–1.</summary>
    public static double VolumenMusica
    {
        get => _perfil?.VolumenMusica ?? 0.45;
        set { if (_perfil is null) return; _perfil.VolumenMusica = Math.Clamp(value, 0, 1); Aplicar(); GuardarLuego(); }
    }

    /// <summary>Volumen de los efectos, 0–1.</summary>
    public static double VolumenEfectos
    {
        get => _perfil?.VolumenEfectos ?? 0.7;
        set { if (_perfil is null) return; _perfil.VolumenEfectos = Math.Clamp(value, 0, 1); Aplicar(); GuardarLuego(); }
    }

    private static void Aplicar() =>
        _motor?.Ajustar((float)VolumenMusica, (float)VolumenEfectos, MusicaActiva, EfectosActivos);

    /// <summary>Mover un deslizador cambia el valor decenas de veces: se guarda una sola vez al soltar.</summary>
    private static void GuardarLuego()
    {
        _guardado ??= new DispatcherTimer(TimeSpan.FromMilliseconds(800), DispatcherPriority.Background, (_, _) => GuardarYa());
        _guardado.Stop();
        _guardado.Start();
    }

    private static void GuardarYa()
    {
        if (_guardado is null || !_guardado.IsEnabled) return;
        _guardado.Stop();
        _perfil?.Guardar();
    }
}
