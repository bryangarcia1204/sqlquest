// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia.Media;

namespace SQLQuest.ViewModels;

/// <summary>Un documento del manual (docs/NN-nombre.md).</summary>
public sealed class DocManualVm : ViewModelBase
{
    private bool _activo;

    public DocManualVm(string archivo, string titulo, string numero)
    {
        Archivo = archivo;
        Titulo = titulo;
        Numero = numero;
    }

    public string Archivo { get; }
    public string Titulo { get; }
    public string Numero { get; }
    public bool Activo
    {
        get => _activo;
        set { if (SetProperty(ref _activo, value)) { OnPropertyChanged(nameof(Fondo)); OnPropertyChanged(nameof(Borde)); } }
    }
    public IBrush Fondo => new SolidColorBrush(Color.Parse(_activo ? "#13233A" : "#0B1220"));
    public IBrush Borde => new SolidColorBrush(Color.Parse(_activo ? "#22D3EE" : "#1F2A3D"));
}

/// <summary>
/// Manual del jugador dentro del juego: lista los documentos de docs/ (copiados a Docs/Manual en la compilación)
/// y muestra el seleccionado con el mismo formato que las clases de las misiones.
/// </summary>
public sealed class ManualViewModel : ViewModelBase
{
    private readonly MainWindowViewModel _main;
    private DocManualVm? _seleccionado;

    public ManualViewModel(MainWindowViewModel main, string? documento = null)
    {
        _main = main;
        VolverCommand = new RelayCommand(_main.VolverDeManual);
        AbrirCommand = new RelayCommand(p => { if (p is DocManualVm d) Seleccionar(d); });

        var carpeta = Carpeta();
        if (carpeta is not null)
        {
            foreach (var f in Directory.GetFiles(carpeta, "*.md").OrderBy(f => Path.GetFileName(f) == "README.md" ? "00" : Path.GetFileName(f), StringComparer.Ordinal))
            {
                var nombre = Path.GetFileNameWithoutExtension(f);
                var titulo = (File.ReadLines(f).FirstOrDefault(l => l.StartsWith("# "))?[2..].Trim() ?? nombre).Replace("`", "");
                // «04 · SQLite: la sucursal» → número aparte para la lista
                var m = Regex.Match(titulo, @"^(\d+)\s*·\s*(.+)$");
                Documentos.Add(m.Success
                    ? new DocManualVm(f, m.Groups[2].Value, m.Groups[1].Value)
                    : new DocManualVm(f, nombre == "README" ? "Índice" : titulo, nombre == "README" ? "★" : ""));
            }
        }

        var inicial = documento is null ? null
            : Documentos.FirstOrDefault(d => Path.GetFileNameWithoutExtension(d.Archivo).Equals(documento, StringComparison.OrdinalIgnoreCase));
        if (inicial is not null || Documentos.Count > 0) Seleccionar(inicial ?? Documentos[0]);
        else Lineas.Add(new GuideDocumentLineViewModel("No se encontró el manual (carpeta Docs/Manual). Está también en la carpeta docs/ del proyecto.",
            "#172033", "#FCA5A5", 13, true, false));
    }

    public ObservableCollection<DocManualVm> Documentos { get; } = new();
    public ObservableCollection<GuideDocumentLineViewModel> Lineas { get; } = new();
    public RelayCommand VolverCommand { get; }
    public RelayCommand AbrirCommand { get; }

    /// <summary>Abre el capítulo en una ventana aparte donde se puede seleccionar todo y copiar.</summary>
    public RelayCommand VerTextoCommand => _verTexto ??= new RelayCommand(() =>
        SQLQuest.Services.Dialogos.Copiar("el capítulo", SQLQuest.Services.Dialogos.Unir(Lineas.Select(l => l.Text))));
    private RelayCommand? _verTexto;

    public string TituloActual => _seleccionado is null ? "" : (_seleccionado.Numero is { Length: > 0 } n && n != "★" ? $"{n} · " : "") + _seleccionado.Titulo;

    /// <summary>Incremento que la vista usa para volver arriba al cambiar de documento.</summary>
    public int Version { get; private set; }

    private void Seleccionar(DocManualVm d)
    {
        if (_seleccionado is not null) _seleccionado.Activo = false;
        _seleccionado = d;
        d.Activo = true;
        Lineas.Clear();
        string texto;
        try { texto = File.ReadAllText(d.Archivo); }
        catch (Exception ex) { texto = "# Error\n\nNo se pudo leer el documento: " + ex.Message; }
        foreach (var l in MarkdownLineas.Renderizar(SinEnlaces(texto))) Lineas.Add(l);
        Version++;
        OnPropertyChanged(nameof(TituloActual));
        OnPropertyChanged(nameof(Version));
    }

    /// <summary>
    /// Ajusta el Markdown al formato de líneas del juego: [texto](archivo.md) → texto (se navega con la lista),
    /// tablas sin la fila separadora ni comillas invertidas, y sin glifos que la fuente del texto no tiene.
    /// </summary>
    private static string SinEnlaces(string md)
    {
        md = Regex.Replace(md, @"\[([^\]]+)\]\([^)]+\)", "$1").Replace("⌨ ", "").Replace("⌨", "");
        var lineas = md.Replace("\r", "").Split('\n').ToList();
        var res = new System.Collections.Generic.List<string>();
        foreach (var l in lineas)
        {
            var t = l.TrimStart();
            if (t.StartsWith('|'))
            {
                if (Regex.IsMatch(t, @"^\|[\s\-:|]+\|?$")) continue; // |---|---|
                res.Add(t.Replace("`", "").Replace("**", ""));
            }
            else res.Add(l);
        }
        return string.Join('\n', res);
    }

    /// <summary>Docs/Manual junto al ejecutable; si se lanza desde el código fuente, la carpeta docs/ del repositorio.</summary>
    private static string? Carpeta()
    {
        var junto = Path.Combine(AppContext.BaseDirectory, "Docs", "Manual");
        if (Directory.Exists(junto) && Directory.EnumerateFiles(junto, "*.md").Any()) return junto;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var docs = Path.Combine(dir.FullName, "docs");
            if (File.Exists(Path.Combine(docs, "01-primeros-pasos.md"))) return docs;
        }
        return null;
    }
}
