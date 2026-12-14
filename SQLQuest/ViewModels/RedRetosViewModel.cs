// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Media;
using SQLQuest.Controls;
using SQLQuest.Models;

namespace SQLQuest.ViewModels;

/// <summary>Una misión de un servidor en el panel del mapa de red.</summary>
public sealed class MisionRedVm
{
    public MisionRedVm(Mission m, string empresa, int numero, bool abierta, bool completada, RelayCommand jugar)
    {
        Id = m.Id;
        // el nombre de la empresa ya está en la cabecera del panel
        var titulo = m.Titulo.StartsWith(empresa + " · ", System.StringComparison.Ordinal) ? m.Titulo[(empresa.Length + 3)..] : m.Titulo;
        Titulo = $"{numero}. {titulo}";
        var n = System.Math.Clamp(m.Dificultad, 1, 5);
        Estrellas = new string('★', n);
        EstrellasVacias = new string('★', 5 - n);
        Dificultad = $"Dificultad {n} de 5";
        Abierta = abierta;
        Completada = completada;
        JugarCommand = jugar;
        Estado = completada ? "✓" : abierta ? "▶" : "🔒";
        Color = new SolidColorBrush(Avalonia.Media.Color.Parse(completada ? "#22D3EE" : abierta ? "#86EFAC" : "#64748B"));
        Xp = $"{m.XpRecompensa} XP";
    }

    public int Id { get; }
    public string Titulo { get; }
    public string Estrellas { get; }
    public string EstrellasVacias { get; }
    public string Dificultad { get; }
    public string Estado { get; }
    public string Xp { get; }
    public bool Abierta { get; }
    public bool Completada { get; }
    public IBrush Color { get; }
    public RelayCommand JugarCommand { get; }
}

/// <summary>🌐 Mapa de red de retos (sub-etapa 4): servidores de empresas de ficción a los que te conectas para arreglar sus webs.</summary>
public sealed class RedRetosViewModel : ViewModelBase
{
    private readonly MainWindowViewModel _main;
    private string? _seleccionado;

    public RedRetosViewModel(MainWindowViewModel main, string? servidor = null)
    {
        _main = main;
        VolverCommand = new RelayCommand(() => _main.MostrarEtapa("scripting"));
        var banco = main.Misiones;
        var perfil = main.Perfil;
        Nodos = RedRetos.Servidores.Select(s => new NodoRed(s.Id, s.Nombre, Siglas(s.Nombre), s.Padre,
            RedRetos.Conectado(s, banco, perfil), RedRetos.Completadas(s, perfil), s.Misiones.Count)).ToList();
        var total = RedRetos.Servidores.Sum(s => s.Misiones.Count);
        var hechas = RedRetos.Servidores.Sum(s => RedRetos.Completadas(s, perfil));
        Progreso = $"{hechas}/{total} retos · {Nodos.Count(n => n.Conectado)}/{Nodos.Count} servidores conectados";
        Seleccionado = servidor ?? RedRetos.Servidores.FirstOrDefault(s => RedRetos.Conectado(s, banco, perfil) && RedRetos.Completadas(s, perfil) < s.Misiones.Count)?.Id
                       ?? RedRetos.Servidores.FirstOrDefault()?.Id;
    }

    private static string Siglas(string nombre) =>
        string.Concat(nombre.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Where(p => p.Length > 2 && char.IsUpper(p[0])).Take(2).Select(p => p[0]));

    public RelayCommand VolverCommand { get; }
    public IReadOnlyList<NodoRed> Nodos { get; }
    public string Progreso { get; }
    public ObservableCollection<MisionRedVm> Misiones { get; } = new();

    public string? Seleccionado
    {
        get => _seleccionado;
        set
        {
            if (!SetProperty(ref _seleccionado, value)) return;
            Refrescar();
        }
    }

    private ServidorRed? Servidor => _seleccionado is null ? null : RedRetos.Servidor(_seleccionado);

    public string Nombre => Servidor?.Nombre ?? "";
    public string Detalle => Servidor is { } s ? $"{s.Sector} · {s.Ip}" : "";
    public string Descripcion => Servidor?.Descripcion ?? "";
    public bool Conectado => Servidor is { } s && RedRetos.Conectado(s, _main.Misiones, _main.Perfil);
    public string EstadoConexion
    {
        get
        {
            if (Servidor is not { } s) return "";
            if (Conectado) return $"🟢 Enlace activo · {RedRetos.Completadas(s, _main.Perfil)}/{s.Misiones.Count} misiones";
            var padre = s.Padre is null ? null : RedRetos.Servidor(s.Padre);
            return padre is null ? "🔴 Sin conexión: llega a la sub-etapa 4 de Scripting"
                : $"🔴 Sin conexión: completa {RedRetos.ParaAbrirHijos} misiones de {padre.Nombre} para abrir el enlace";
        }
    }
    public IBrush ColorConexion => new SolidColorBrush(Color.Parse(Conectado ? "#86EFAC" : "#FCA5A5"));

    private void Refrescar()
    {
        Misiones.Clear();
        if (Servidor is { } s)
        {
            var lista = RedRetos.MisionesDe(s, _main.Misiones);
            for (var i = 0; i < lista.Count; i++)
            {
                var m = lista[i];
                var abierta = RedRetos.MisionAbierta(m, _main.Misiones, _main.Perfil);
                var id = m.Id;
                Misiones.Add(new MisionRedVm(m, s.Nombre, i + 1, abierta, _main.Perfil.NivelesCompletados.Contains(m.Id),
                    new RelayCommand(() => _main.IniciarNivel(id, ModoJuego.Empresa, ContextoJuego.Campana), () => abierta)));
            }
        }
        OnPropertyChanged(nameof(Nombre));
        OnPropertyChanged(nameof(Detalle));
        OnPropertyChanged(nameof(Descripcion));
        OnPropertyChanged(nameof(Conectado));
        OnPropertyChanged(nameof(EstadoConexion));
        OnPropertyChanged(nameof(ColorConexion));
    }
}
