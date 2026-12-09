// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Media;
using SQLQuest.Models;
using SQLQuest.Services;
using SQLQuest.Services.Oficina;
using System.Threading.Tasks;

namespace SQLQuest.ViewModels;

// Elementos que muestra la pantalla de misión (antes dentro de MissionViewModel.cs).

/// <summary>Linea del log de ejecucion, con su color.</summary>
public class LogLineaVm
{
    // Se usa Avalonia.Media.Color completo porque la clase tiene una
    // propiedad de instancia llamada Color y sin el prefijo el compilador
    // resuelve Color.Parse contra ella (error CS0236).
    private static readonly IBrush PincelInfo = new SolidColorBrush(Avalonia.Media.Color.Parse("#94A3B8"));
    private static readonly IBrush PincelExito = new SolidColorBrush(Avalonia.Media.Color.Parse("#34D399"));
    private static readonly IBrush PincelError = new SolidColorBrush(Avalonia.Media.Color.Parse("#F87171"));
    private static readonly IBrush PincelPista = new SolidColorBrush(Avalonia.Media.Color.Parse("#FBBF24"));
    private static readonly IBrush PincelSql = new SolidColorBrush(Avalonia.Media.Color.Parse("#38BDF8"));
    private static readonly IBrush PincelTabla = new SolidColorBrush(Avalonia.Media.Color.Parse("#E2E8F0"));

    public string Texto { get; }
    public IBrush Color { get; }

    public LogLineaVm(LineaSalida linea)
    {
        Texto = linea.Texto;
        Color = linea.Clase switch
        {
            "exito" => PincelExito,
            "error" => PincelError,
            "pista" => PincelPista,
            "sql" => PincelSql,
            "tabla" => PincelTabla,
            _ => PincelInfo
        };
    }
}

/// <summary>Un objetivo de la checklist, marcable.</summary>
public class ObjetivoItem : ViewModelBase
{
    private static readonly IBrush PincelCumplido = new SolidColorBrush(Avalonia.Media.Color.Parse("#34D399"));
    private static readonly IBrush PincelPendiente = new SolidColorBrush(Avalonia.Media.Color.Parse("#B6C2D4"));

    private bool _completado;

    public ObjetivoItem(string descripcion)
    {
        Descripcion = descripcion;
    }

    public string Descripcion { get; }

    public bool Completado
    {
        get => _completado;
        set
        {
            if (SetProperty(ref _completado, value))
            {
                OnPropertyChanged(nameof(Marcador));
                OnPropertyChanged(nameof(Color));
            }
        }
    }

    public string Marcador => _completado ? "✓" : "›";
    public IBrush Color => _completado ? PincelCumplido : PincelPendiente;
}

/// <summary>Una tabla viva de la base de datos, renderizada como ASCII.</summary>
public class TablaVm
{
    public string Nombre { get; }
    public string Titulo { get; }
    public string Contenido { get; }

    public TablaVm(string nombre, int filas, string contenido)
    {
        Nombre = nombre;
        Titulo = $"TABLA {nombre} · {filas} fila(s)";
        Contenido = contenido;
    }
}

/// <summary>Una entrada del explorador de esquemas del modo Empresa.</summary>
public class EsquemaVm
{
    public string Nombre { get; }
    public int Filas { get; }
    public string Columnas { get; }

    public EsquemaVm(string nombre, int filas, string columnas)
    {
        Nombre = nombre;
        Filas = filas;
        Columnas = columnas;
    }

    public string Titulo => $"🗂️ {Nombre} · {Filas} fila(s)";
    public string TituloVacio => $"🗂️ {Nombre}";
}

/// <summary>Una entrada de ayuda interactiva (pregunta → respuesta desplegable).</summary>
public sealed class AyudaItemVm : ViewModelBase
{
    private bool _abierta;

    public AyudaItemVm(string pregunta, string respuesta, string fuente = "")
    {
        Pregunta = pregunta;
        Respuesta = respuesta;
        Fuente = fuente;
        AlternarCommand = new RelayCommand(() => Abierta = !Abierta);
    }

    public string Pregunta { get; }
    public string Respuesta { get; }
    public string Fuente { get; }
    public bool HayFuente => Fuente.Length > 0;
    public RelayCommand AlternarCommand { get; }
    public bool Abierta { get => _abierta; set { if (SetProperty(ref _abierta, value)) OnPropertyChanged(nameof(Marcador)); } }
    public string Marcador => _abierta ? "▾" : "▸";
}
