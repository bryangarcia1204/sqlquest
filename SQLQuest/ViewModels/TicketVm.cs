// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using Avalonia.Media;
using SQLQuest.Models;

namespace SQLQuest.ViewModels;

/// <summary>Un ticket de la bandeja de la misión: quién lo pide, prioridad y cuenta atrás del plazo.</summary>
public sealed class TicketVm : ViewModelBase
{
    private readonly TicketMision _t;
    private readonly DateTime _abierto;
    private bool _cerrado;

    public TicketVm(TicketMision t, DateTime abierto)
    {
        _t = t;
        _abierto = abierto;
    }

    public static string IconoRol(string rol) => rol.ToLowerInvariant() switch
    {
        "gerente" or "direccion" => "👔",
        "marketing" => "📣",
        "seguridad" => "🛡",
        "soporte" => "🎧",
        "auditoria" => "📋",
        "sistemas" => "🖥",
        _ => "💻"
    };

    public static string NombreRol(string rol) => rol.ToLowerInvariant() switch
    {
        "gerente" or "direccion" => "gerencia",
        "marketing" => "marketing",
        "seguridad" => "seguridad",
        "soporte" => "atención al cliente",
        "auditoria" => "auditoría",
        "sistemas" => "sistemas",
        _ => "desarrollo"
    };

    public string Cabecera => $"{IconoRol(_t.Rol)} {(_t.Codigo.Length > 0 ? _t.Codigo + " · " : "")}{_t.Asunto}";
    public string DeTexto => $"De: {_t.De} ({NombreRol(_t.Rol)})";
    public string Texto => _t.Texto;
    public string PrioridadTexto => _t.Prioridad.ToLowerInvariant() switch
    {
        "critica" or "crítica" => "CRÍTICA",
        "alta" => "ALTA",
        "baja" => "BAJA",
        _ => "MEDIA"
    };
    public IBrush ColorPrioridad => new SolidColorBrush(Color.Parse(_t.Prioridad.ToLowerInvariant() switch
    {
        "critica" or "crítica" => "#F43F5E",
        "alta" => "#FB923C",
        "baja" => "#64748B",
        _ => "#FBBF24"
    }));

    public bool TienePlazo => _t.PlazoMin > 0;
    public TimeSpan Restante => _abierto.AddMinutes(_t.PlazoMin) - DateTime.Now;
    /// <summary>Plazo cumplido (o sin plazo).</summary>
    public bool EnPlazo => !TienePlazo || Restante > TimeSpan.Zero;

    public string PlazoTexto => !TienePlazo ? "" : _cerrado ? (_enPlazoAlCerrar ? "✔ cerrado dentro de plazo (+10 % XP)" : "✔ cerrado (fuera de plazo)")
        : Restante > TimeSpan.Zero ? $"⏱ vence en {(int)Restante.TotalMinutes:00}:{Restante.Seconds:00}" : $"⏰ VENCIDO hace {(int)(-Restante).TotalMinutes} min";
    public IBrush ColorPlazo => new SolidColorBrush(Color.Parse(_cerrado ? "#34D399" : Restante > TimeSpan.FromMinutes(3) ? "#94A3B8" : Restante > TimeSpan.Zero ? "#FBBF24" : "#F43F5E"));

    private bool _enPlazoAlCerrar;

    /// <summary>La misión se completó: se congela el plazo.</summary>
    public void Cerrar()
    {
        if (_cerrado) return;
        _enPlazoAlCerrar = EnPlazo;
        _cerrado = true;
        Refrescar();
    }

    public void Refrescar()
    {
        OnPropertyChanged(nameof(PlazoTexto));
        OnPropertyChanged(nameof(ColorPlazo));
    }
}
