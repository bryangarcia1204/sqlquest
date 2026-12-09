// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using SQLQuest.Services.Audio;

namespace SQLQuest.ViewModels;

/// <summary>
/// Mando de audio de la ventana principal: activar/silenciar música y efectos,
/// volúmenes y saltar de canción. Las preferencias se guardan en el perfil.
/// </summary>
public class ControlAudioViewModel : ViewModelBase
{
    public ControlAudioViewModel()
    {
        AlternarMusicaCommand = new RelayCommand(() => { AlternarMusica(); });
        AlternarEfectosCommand = new RelayCommand(() => { AlternarEfectos(); });
        SiguienteCommand = new RelayCommand(Sonido.SiguienteCancion, () => Sonido.MusicaActiva);
        Sonido.Cambio += Refrescar;
    }

    public RelayCommand AlternarMusicaCommand { get; }
    public RelayCommand AlternarEfectosCommand { get; }
    public RelayCommand SiguienteCommand { get; }

    public bool Disponible => Sonido.Disponible;

    public bool MusicaActiva => Sonido.MusicaActiva;
    public bool EfectosActivos => Sonido.EfectosActivos;

    public string IconoMusica => Sonido.MusicaActiva ? "🎵" : "🔕";
    public string IconoEfectos => !Sonido.EfectosActivos ? "🔇" : Sonido.VolumenEfectos < 0.4 ? "🔉" : "🔊";
    public double OpacidadMusica => Sonido.MusicaActiva ? 1 : 0.45;

    public string AyudaMusica => Sonido.MusicaActiva ? "Silenciar la música (Ctrl+M)" : "Activar la música (Ctrl+M)";
    public string AyudaEfectos => Sonido.EfectosActivos ? "Silenciar los efectos (Ctrl+Shift+M)" : "Activar los efectos (Ctrl+Shift+M)";

    /// <summary>0–100 para el deslizador.</summary>
    public double VolumenMusica
    {
        get => Math.Round(Sonido.VolumenMusica * 100);
        set
        {
            Sonido.VolumenMusica = value / 100;
            if (value > 0 && !Sonido.MusicaActiva) Sonido.MusicaActiva = true; // subir el volumen reactiva
            Refrescar();
        }
    }

    public double VolumenEfectos
    {
        get => Math.Round(Sonido.VolumenEfectos * 100);
        set
        {
            Sonido.VolumenEfectos = value / 100;
            if (value > 0 && !Sonido.EfectosActivos) Sonido.EfectosActivos = true;
            Refrescar();
        }
    }

    public string TextoMusica => $"{VolumenMusica:0}%";
    public string TextoEfectos => $"{VolumenEfectos:0}%";

    public string TextoPista => Sonido.TotalPistas == 0
        ? "Sin banda sonora instalada"
        : $"Midnight Smoke · Noir Jazz — pista {Sonido.PistaActual} de {Sonido.TotalPistas}";

    /// <summary>Alterna la música y devuelve el texto para avisar al jugador.</summary>
    public string AlternarMusica()
    {
        Sonido.MusicaActiva = !Sonido.MusicaActiva;
        Refrescar();
        return Sonido.MusicaActiva ? "🎵 Música activada" : "🎵 Música en silencio (Ctrl+M para volver)";
    }

    public string AlternarEfectos()
    {
        Sonido.EfectosActivos = !Sonido.EfectosActivos;
        Refrescar();
        if (Sonido.EfectosActivos) Sonido.Reproducir(Efecto.Notificacion); // confirma de oído que vuelven
        return Sonido.EfectosActivos ? "🔊 Efectos de sonido activados" : "🔇 Efectos de sonido en silencio (Ctrl+Shift+M)";
    }

    private void Refrescar()
    {
        foreach (var p in new[]
                 {
                     nameof(Disponible), nameof(MusicaActiva), nameof(EfectosActivos), nameof(IconoMusica), nameof(IconoEfectos),
                     nameof(OpacidadMusica), nameof(AyudaMusica), nameof(AyudaEfectos), nameof(VolumenMusica), nameof(VolumenEfectos),
                     nameof(TextoMusica), nameof(TextoEfectos), nameof(TextoPista),
                 })
            OnPropertyChanged(p);
        SiguienteCommand.RaiseCanExecuteChanged();
    }
}
