// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SQLQuest.Models;
using SQLQuest.Services;
using SQLQuest.Services.Sandbox;

namespace SQLQuest.ViewModels;

/// <summary>🧪 Laboratorio: elegir entre Base de datos y Nexo. Sin misiones: solo tú y tus ganas de aprender.</summary>
public sealed class LaboratorioViewModel : ViewModelBase
{
    private readonly MainWindowViewModel _main;
    private bool _confirmarBd, _confirmarNexo;
    private string _mensaje = "";

    public LaboratorioViewModel(MainWindowViewModel main)
    {
        _main = main;
        VolverCommand = new RelayCommand(() => _main.MostrarInicio());
        SqliteCommand = new RelayCommand(() => _main.AbrirLaboratorioBd(Dialectos.Sqlite));
        PostgresCommand = new RelayCommand(() => _main.AbrirLaboratorioBd(Dialectos.Postgres), () => PostgresDisponible);
        MysqlCommand = new RelayCommand(() => _main.AbrirLaboratorioBd(Dialectos.MySql), () => MysqlDisponible);
        NexoCommand = new RelayCommand(_main.AbrirLaboratorioNexo);
        VaciarBdCommand = new RelayCommand(async () => await VaciarBd());
        VaciarNexoCommand = new RelayCommand(async () => await VaciarNexo());
        EntornoCommand = new RelayCommand(_main.MostrarEntorno);
    }

    public RelayCommand VolverCommand { get; }
    public RelayCommand SqliteCommand { get; }
    public RelayCommand PostgresCommand { get; }
    public RelayCommand MysqlCommand { get; }
    public RelayCommand NexoCommand { get; }
    public RelayCommand VaciarBdCommand { get; }
    public RelayCommand VaciarNexoCommand { get; }
    public RelayCommand EntornoCommand { get; }

    public bool PostgresDisponible => MotorFactory.Disponible(Dialectos.Postgres, out _);
    public bool MysqlDisponible => MotorFactory.Disponible(Dialectos.MySql, out _);
    public string EstadoServidores => PostgresDisponible && MysqlDisponible
        ? $"Servidores reales listos ({SandboxManager.NombreModo})."
        : "PostgreSQL / MySQL no están en marcha: puedes usar SQLite ya mismo, o arrancarlos en ⚙ Entorno.";

    public bool Conservar
    {
        get => _main.Perfil.LaboratorioConservar;
        set
        {
            if (_main.Perfil.LaboratorioConservar == value) return;
            _main.Perfil.LaboratorioConservar = value;
            _main.Perfil.Guardar();
            OnPropertyChanged();
            OnPropertyChanged(nameof(TextoConservar));
        }
    }

    public string TextoConservar => Conservar
        ? "Al salir todo queda como lo dejaste: tablas, datos, el código del editor y tu proyecto Nexo."
        : "Modo efímero: al salir de cada laboratorio se borra lo que hiciste en él.";

    public string ResumenBd
    {
        get
        {
            var partes = new System.Collections.Generic.List<string>();
            if (File.Exists(Laboratorio.RutaSqlite)) partes.Add($"SQLite: laboratorio.db ({new FileInfo(Laboratorio.RutaSqlite).Length / 1024.0:0.#} KB)");
            foreach (var d in Laboratorio.Motores)
                if (Laboratorio.LeerEditor(d) is not null) partes.Add($"código guardado en {Dialectos.Nombre(d)}");
            return partes.Count == 0 ? "Todavía no has guardado nada: empieza cuando quieras." : "Guardado: " + string.Join(" · ", partes);
        }
    }

    public string ResumenNexo => Directory.Exists(Laboratorio.CarpetaNexo)
        ? $"Tu proyecto: {Directory.EnumerateFiles(Laboratorio.CarpetaNexo, "*.nx", SearchOption.AllDirectories).Count()} archivo(s) .nx en laboratorio/nexo"
        : "Proyecto nuevo: main.nx de ejemplo y una app Forja lista para probar.";

    public string TextoVaciarBd => _confirmarBd ? "⚠ ¿Seguro? Pulsa otra vez para borrar tus bases del laboratorio" : "♻ Empezar de cero (bases del laboratorio)";
    public string TextoVaciarNexo => _confirmarNexo ? "⚠ ¿Seguro? Pulsa otra vez para borrar tu proyecto Nexo" : "♻ Empezar de cero (proyecto Nexo)";
    public string Mensaje { get => _mensaje; private set { SetProperty(ref _mensaje, value); OnPropertyChanged(nameof(HayMensaje)); } }
    public bool HayMensaje => _mensaje.Length > 0;

    private async Task VaciarBd()
    {
        if (!_confirmarBd) { _confirmarBd = true; OnPropertyChanged(nameof(TextoVaciarBd)); return; }
        _confirmarBd = false;
        OnPropertyChanged(nameof(TextoVaciarBd));
        var errores = await Espera.EnSegundoPlano("Vaciando el laboratorio de bases de datos…", () =>
            Laboratorio.Motores
                .Where(d => d == Dialectos.Sqlite || MotorFactory.Disponible(d, out _))
                .Select(d => (d, e: Laboratorio.VaciarBd(d))).Where(x => x.e is not null).ToList());
        Mensaje = errores.Count == 0
            ? "🧹 Bases del laboratorio vacías (SQLite y los servidores en marcha)."
            : "⚠ " + string.Join(" · ", errores.Select(x => $"{Dialectos.Nombre(x.d)}: {x.e}"));
        OnPropertyChanged(nameof(ResumenBd));
    }

    private async Task VaciarNexo()
    {
        if (!_confirmarNexo) { _confirmarNexo = true; OnPropertyChanged(nameof(TextoVaciarNexo)); return; }
        _confirmarNexo = false;
        OnPropertyChanged(nameof(TextoVaciarNexo));
        var error = await Espera.EnSegundoPlano("Borrando el proyecto Nexo del laboratorio…", () => Laboratorio.VaciarNexo());
        Mensaje = error is null ? "🧹 Proyecto Nexo borrado: al entrar empezarás con el ejemplo." : "⚠ " + error;
        OnPropertyChanged(nameof(ResumenNexo));
    }
}
