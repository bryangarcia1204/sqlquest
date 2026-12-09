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

// Pasos y huecos del modo Estudiante (antes dentro de MissionViewModel.cs).

/// <summary>Un trozo de una linea de plantilla: texto fijo o un hueco que el jugador escribe.</summary>
public class HuecoVm : ViewModelBase
{
    private static readonly IBrush PincelNeutro = new SolidColorBrush(Avalonia.Media.Color.Parse("#475569"));
    private static readonly IBrush PincelCorrecto = new SolidColorBrush(Avalonia.Media.Color.Parse("#34D399"));
    private static readonly IBrush PincelError = new SolidColorBrush(Avalonia.Media.Color.Parse("#F87171"));

    private string _respuesta = string.Empty;
    private bool _marcarError;

    /// <summary>Trozo de texto fijo (no editable).</summary>
    public HuecoVm(string texto)
    {
        Texto = texto;
        EsHueco = false;
        Respuestas = new List<string>();
        Ancho = 0;
        Marca = string.Empty;
    }

    /// <summary>Hueco editable con una o varias respuestas validas.</summary>
    public HuecoVm(List<string> respuestas)
    {
        Texto = string.Empty;
        EsHueco = true;
        Respuestas = respuestas;
        var maximo = respuestas.Max(r => r.Length);
        Ancho = Math.Max(64, maximo * 9 + 26);
        Marca = new string('·', Math.Min(maximo, 12));
    }

    public string Texto { get; }

    /// <summary>Texto para mostrar sin espacios en los bordes (se dibujan como margen: Avalonia no mide bien los espacios finales).</summary>
    public string TextoVisible => Texto.Trim(' ');

    /// <summary>Margen izquierdo/derecho equivalente a los espacios del borde del texto (fuente monoespaciada).</summary>
    public Avalonia.Thickness Margen
    {
        get
        {
            const double AnchoCaracter = 8.4;
            var sinInicio = Texto.TrimStart(' ');
            var izquierda = Texto.Length - sinInicio.Length;
            var derecha = sinInicio.Length - sinInicio.TrimEnd(' ').Length;
            return new Avalonia.Thickness(izquierda * AnchoCaracter, 0, derecha * AnchoCaracter, 0);
        }
    }

    public bool EsHueco { get; }
    public bool EsTexto => !EsHueco;
    public List<string> Respuestas { get; }
    public double Ancho { get; }
    public string Marca { get; }

    public string Respuesta
    {
        get => _respuesta;
        set
        {
            if (SetProperty(ref _respuesta, value ?? string.Empty))
            {
                _marcarError = false;
                OnPropertyChanged(nameof(Borde));
            }
        }
    }

    /// <summary>La respuesta valida que coincide con lo escrito (o null).</summary>
    public string? Canonico => EsHueco
        ? Respuestas.FirstOrDefault(r => Normalizar(r) == Normalizar(_respuesta))
        : null;

    public bool Correcto => EsHueco && !string.IsNullOrWhiteSpace(_respuesta) && Canonico is not null;

    /// <summary>Verde si esta bien, rojo si se intento ejecutar con el hueco mal, gris si no.</summary>
    public IBrush Borde => !EsHueco ? PincelNeutro : Correcto ? PincelCorrecto : _marcarError ? PincelError : PincelNeutro;

    public void MarcarSiIncorrecto()
    {
        if (EsHueco && !Correcto)
        {
            _marcarError = true;
            OnPropertyChanged(nameof(Borde));
        }
    }

    public void Limpiar()
    {
        _marcarError = false;
        Respuesta = string.Empty;
        OnPropertyChanged(nameof(Borde));
    }

    /// <summary>
    /// Compara sin distinguir mayusculas, ignorando espacios repetidos y los
    /// espacios alrededor de signos como ( ) , = &lt; &gt; + - * / y un ';' final.
    /// </summary>
    public static string Normalizar(string? texto)
    {
        var t = (texto ?? string.Empty).Trim().TrimEnd(';').Trim().ToLowerInvariant();
        t = Regex.Replace(t, @"\s+", " ");
        t = Regex.Replace(t, @"\s*([(),=<>+\-*/])\s*", "$1");
        return t;
    }
}

/// <summary>Una linea de la plantilla: una fila de trozos (texto y huecos).</summary>
public class LineaPlantillaVm
{
    public List<HuecoVm> Segmentos { get; } = new();
}

/// <summary>Un paso del modo guiado: explicacion + plantilla SQL con huecos + boton de ejecutar.</summary>
public class PasoVm : ViewModelBase
{
    private static readonly Regex PatronHueco = new Regex(@"\[\[(.+?)\]\]");

    private bool _habilitado;
    private bool _completado;

    public PasoVm(int numero, PasoGuiado origen, Action<PasoVm> ejecutar, Action<PasoVm> revelar)
    {
        Numero = numero;
        Titulo = origen.Titulo;
        Explicacion = origen.Explicacion;
        Lineas = ParsearPlantilla(origen.Plantilla);
        Huecos = Lineas.SelectMany(l => l.Segmentos).Where(sg => sg.EsHueco).ToList();
        EjecutarCommand = new RelayCommand(() => ejecutar(this));
        RevelarCommand = new RelayCommand(() => revelar(this));
    }

    public int Numero { get; }
    public string Titulo { get; }
    public string Explicacion { get; }
    public List<LineaPlantillaVm> Lineas { get; }
    public List<HuecoVm> Huecos { get; }
    public RelayCommand EjecutarCommand { get; }
    public RelayCommand RevelarCommand { get; }

    public bool Habilitado
    {
        get => _habilitado;
        set
        {
            if (SetProperty(ref _habilitado, value))
            {
                NotificarEstado();
            }
        }
    }

    public bool Completado
    {
        get => _completado;
        set
        {
            if (SetProperty(ref _completado, value))
            {
                NotificarEstado();
            }
        }
    }

    public bool PuedeEjecutar => _habilitado && !_completado;
    public string Marcador => _completado ? "✓" : _habilitado ? "▶" : "🔒";
    public string Cabecera => $"{Marcador}  PASO {Numero} · {Titulo}";
    public double Opacidad => _habilitado || _completado ? 1.0 : 0.5;
    public string TextoBoton => _completado ? "Paso completado" : "▶ Ejecutar paso";

    private void NotificarEstado()
    {
        OnPropertyChanged(nameof(PuedeEjecutar));
        OnPropertyChanged(nameof(Marcador));
        OnPropertyChanged(nameof(Cabecera));
        OnPropertyChanged(nameof(Opacidad));
        OnPropertyChanged(nameof(TextoBoton));
    }

    public List<HuecoVm> HuecosIncorrectos() => Huecos.Where(h => !h.Correcto).ToList();

    public HuecoVm? PrimerHuecoIncorrecto() => Huecos.FirstOrDefault(h => !h.Correcto);

    /// <summary>El SQL final: texto fijo + la respuesta valida de cada hueco.</summary>
    public string SqlCompleto() =>
        string.Join("\n", Lineas.Select(l =>
            string.Concat(l.Segmentos.Select(sg => sg.EsHueco ? (sg.Canonico ?? sg.Respuesta) : sg.Texto))));

    public void Reiniciar(bool primero)
    {
        foreach (var hueco in Huecos)
        {
            hueco.Limpiar();
        }
        Completado = false;
        Habilitado = primero;
    }

    private static List<LineaPlantillaVm> ParsearPlantilla(string plantilla)
    {
        var lineas = new List<LineaPlantillaVm>();
        foreach (var cruda in plantilla.Replace("\r", string.Empty).Split('\n'))
        {
            var linea = new LineaPlantillaVm();
            var pos = 0;
            foreach (Match m in PatronHueco.Matches(cruda))
            {
                if (m.Index > pos)
                {
                    linea.Segmentos.Add(new HuecoVm(cruda.Substring(pos, m.Index - pos)));
                }
                linea.Segmentos.Add(new HuecoVm(m.Groups[1].Value.Split('|').ToList()));
                pos = m.Index + m.Length;
            }
            if (pos < cruda.Length)
            {
                linea.Segmentos.Add(new HuecoVm(cruda.Substring(pos)));
            }
            if (linea.Segmentos.Count == 0)
            {
                linea.Segmentos.Add(new HuecoVm(" "));
            }
            lineas.Add(linea);
        }
        return lineas;
    }
}
