// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using SQLQuest.Services;
using SQLQuest.Services.Audio;
using SQLQuest.Services.Nexo.Equipo;

namespace SQLQuest.ViewModels;

/// <summary>Un paso del evento en vivo en el panel de alarma.</summary>
public sealed class PasoEventoVm
{
    public PasoEventoVm(string texto, bool hecho)
    {
        Texto = texto;
        Icono = hecho ? "✔" : "○";
        Color = new SolidColorBrush(Avalonia.Media.Color.Parse(hecho ? "#86EFAC" : "#FECDD3"));
    }

    public string Texto { get; }
    public string Icono { get; }
    public IBrush Color { get; }
}

/// <summary>Eventos en vivo: alarma, pasos, pistas y consecuencias (reputación, caída) en el IDE.</summary>
public sealed partial class ScriptIdeViewModel
{
    private EventoEnVivo? _evento;
    private bool _eventoTicEnCurso;
    private bool _avisoCierreEvento;
    private bool _pulso;

    public ObservableCollection<PasoEventoVm> PasosEvento { get; } = new();

    public bool HayEvento => _evento is { Activo: true };
    public string EventoTitulo => _evento is { } e ? $"{e.Tipo.Icono} EVENTO EN VIVO · {e.Tipo.Titulo}{(e.Simulacro ? " (simulacro)" : "")}" : "";
    public string EventoDescripcion => _evento is { } e ? e.Tipo.Descripcion(e) : "";
    public string EventoAmenaza => _evento is { } e ? $"AMENAZA {e.Amenaza}" : "";
    public string EventoDificultad => _evento is { } e ? "Solución " + new string('★', e.Tipo.Dificultad) : "";
    public string EventoDificultadVacia => _evento is { } e ? new string('★', 5 - e.Tipo.Dificultad) : "";
    public string EventoReloj => _evento is { } e ? $"⏱ {(int)e.Duracion.TotalMinutes}:{e.Duracion.Seconds:00}" : "";
    public string EventoConsecuencias
    {
        get
        {
            if (_evento is null) return "";
            var est = _equipo.Produccion.Estado;
            var caida = est.Caida ? $"🔴 caída {_equipo.Produccion.SegundosCaida:0} s · {est.UsuariosAfectados} clientes afectados · " : "";
            return $"{caida}Reputación {_main.Perfil.Reputacion} %" + (_evento.Simulacro ? " (un simulacro no la toca)" : $" · si tarda, −{Math.Max(_evento.Perdida, 1)}");
        }
    }

    private string ColorNivel => _evento?.Tipo.Nivel switch
    {
        NivelAmenaza.Bajo => "#22D3EE",
        NivelAmenaza.Medio => "#FBBF24",
        NivelAmenaza.Alto => "#FB923C",
        _ => "#F43F5E"
    };

    public IBrush ColorAmenaza => new SolidColorBrush(Color.Parse(ColorNivel));
    /// <summary>El borde del panel late (cada segundo cambia de intensidad).</summary>
    public IBrush BordeAlarma => new SolidColorBrush(Color.Parse(ColorNivel), _pulso ? 1.0 : 0.35);

    public RelayCommand PistaEventoCommand => _pistaEvento ??= new RelayCommand(() =>
    {
        if (_equipo.Eventos.Pista() is { } p) Linea("💡 " + p, "pista");
    });
    private RelayCommand? _pistaEvento;

    public RelayCommand DejarPasarEventoCommand => _dejarPasar ??= new RelayCommand(() => _equipo.Eventos.DejarPasar());
    private RelayCommand? _dejarPasar;

    /// <summary>Cada segundo (hilo de interfaz): el reloj del evento y, en segundo plano, el bot y el azar de eventos.</summary>
    private void TicEvento()
    {
        if (EsLaboratorio || _finalizada) return;
        if (HayEvento)
        {
            _pulso = !_pulso;
            OnPropertyChanged(nameof(EventoReloj));
            OnPropertyChanged(nameof(EventoConsecuencias));
            OnPropertyChanged(nameof(BordeAlarma));
        }
        if (_eventoTicEnCurso || !_equipo.Produccion.Desplegada) return;
        _eventoTicEnCurso = true;
        var eventos = _equipo.Eventos;
        Task.Run(() =>
        {
            try
            {
                var lineas = eventos.Tic();
                if (lineas.Count > 0)
                    Despachar(() =>
                    {
                        foreach (var l in lineas) Trafico.Add(new LogLineaVm(new LineaSalida(l, "error")));
                        while (Trafico.Count > 400) Trafico.RemoveAt(0);
                    });
            }
            catch { /* producción a medio desplegar: el siguiente tic lo intenta */ }
            finally { _eventoTicEnCurso = false; }
        });
    }

    /// <summary>Empieza, avanza o termina un evento (siempre en el hilo de interfaz).</summary>
    private void CambioEvento(EventoEnVivo e)
    {
        var nuevo = !ReferenceEquals(_evento, e);
        _evento = e;
        PasosEvento.Clear();
        for (var i = 0; i < e.Tipo.Pasos.Count; i++) PasosEvento.Add(new PasoEventoVm(e.Tipo.Pasos[i].Texto, e.Hechos[i]));
        if (nuevo && e.Activo)
        {
            Sonido.Reproducir(Efecto.Alarma);
            Linea($"{e.Tipo.Icono} EVENTO EN VIVO: {e.Tipo.Titulo} · amenaza {e.Amenaza} · solución {e.Estrellas}", "error");
            Linea(e.Tipo.Descripcion(e), "error");
            Linea("Pasos en el panel rojo de arriba · eventos (estado) · eventos pista · eventos dejar", "pista");
            DirectorHabla?.Invoke($"¡Alarma en producción! {e.Tipo.Titulo}. Deja lo que estés haciendo: primero esto.", true);
        }
        else if (!e.Activo) Terminar(e);
        else Sonido.Reproducir(Efecto.Objetivo);
        ActualizarProduccion();
        foreach (var p in new[] { nameof(HayEvento), nameof(EventoTitulo), nameof(EventoDescripcion), nameof(EventoAmenaza), nameof(EventoDificultad), nameof(EventoDificultadVacia),
                     nameof(EventoReloj), nameof(EventoConsecuencias), nameof(ColorAmenaza), nameof(BordeAlarma) })
            OnPropertyChanged(p);
    }

    private void Terminar(EventoEnVivo e)
    {
        var perfil = _main.Perfil;
        var perdida = e.Perdida;
        if (!e.Simulacro)
        {
            perfil.Reputacion = Math.Clamp(perfil.Reputacion - perdida + (e.Resuelto && perdida == 0 ? 1 : 0), 0, 100);
            if (e.Resuelto) { perfil.EventosResueltos++; perfil.Monedas += e.Premio; }
            perfil.Guardar();
        }
        var tiempo = $"{(int)e.Duracion.TotalMinutes}:{e.Duracion.Seconds:00}";
        if (e.Resuelto)
        {
            Linea($"✅ Evento resuelto en {tiempo}: {e.Tipo.Titulo}" + (e.Simulacro ? " (simulacro)." : $" · +{e.Premio} monedas · reputación {perfil.Reputacion} %" + (perdida > 0 ? $" (−{perdida} por la espera)" : "")), "exito");
            Sonido.Reproducir(e.Premio > 0 ? Efecto.Monedas : Efecto.Objetivo);
            DirectorHabla?.Invoke($"Bien resuelto: {e.Tipo.Titulo.ToLowerInvariant()} controlado en {tiempo}.", false);
        }
        else
        {
            Linea($"✖ Has dejado pasar «{e.Tipo.Titulo}»" + (e.Simulacro ? " (simulacro)." : $": −{perdida} de reputación ({perfil.Reputacion} %)."), "error");
            DirectorHabla?.Invoke("Lo hemos dejado pasar. Los clientes lo han notado: la próxima vez, contén primero y arregla después.", true);
        }
        _avisoCierreEvento = false;
        // si los objetivos ya estaban cumplidos, el ticket se cierra ahora
        IntentarFinalizar();
    }

    /// <summary>Con un evento en marcha no se cierra el ticket (como con una transacción abierta).</summary>
    private bool EventoBloqueaCierre()
    {
        if (!HayEvento) return false;
        if (!_avisoCierreEvento)
        {
            _avisoCierreEvento = true;
            Linea("🚨 Objetivos cumplidos, pero hay un evento en vivo en marcha: resuélvelo (o déjalo pasar) para cerrar el ticket.", "pista");
        }
        return true;
    }
}
