// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using SQLQuest.Models;

namespace SQLQuest.ViewModels;

/// <summary>Elemento de la lista de misiones de la pantalla de inicio.</summary>
public class LevelItemViewModel
{
    public int Numero { get; }
    public string Titulo { get; }
    public int TotalObjetivos { get; }
    public int XpRecompensa { get; }
    public bool Desbloqueado { get; }
    public bool Completado { get; }
    public bool EsAleatoria { get; set; }
    public RelayCommand EntrarCommand { get; }

    public LevelItemViewModel(int numero, string titulo, int totalObjetivos, int xpRecompensa,
        bool desbloqueado, bool completado, Action<int, ModoJuego, ContextoJuego> entrar)
    {
        Numero = numero;
        Titulo = titulo;
        TotalObjetivos = totalObjetivos;
        XpRecompensa = xpRecompensa;
        Desbloqueado = desbloqueado;
        Completado = completado;
        EntrarCommand = new RelayCommand(() => entrar(numero, Modo, Contexto));
    }

    /// <summary>Modo de juego con el que se abrira la mision (lo fija la pestaña).</summary>
    public ModoJuego Modo { get; set; } = ModoJuego.Guiado;

    /// <summary>Pestaña desde la que se abre: decide si gana XP de campaña o de entrenamiento.</summary>
    public ContextoJuego Contexto { get; set; } = ContextoJuego.Campana;

    /// <summary>Etiqueta fija para misiones de etapa (si se asigna, sustituye a la calculada).</summary>
    public string? EtiquetaPersonalizada { get; set; }

    /// <summary>Texto secundario opcional (sub-etapa, conexión manual, motor, por qué está bloqueado...).</summary>
    public string Detalle { get; set; } = "";
    public bool HayDetalle => Detalle.Length > 0;

    public string Etiqueta => EtiquetaPersonalizada ?? $"Misión {Numero}";
    public bool EsJefe { get; set; }
    public string Resumen => $"{TotalObjetivos} objetivos · +{XpRecompensa} XP {(Contexto.EsEntrenamiento() ? "entrenamiento" : "campaña")}";
    public string Estado => Completado ? "Completado" : Desbloqueado ? "Disponible" : "Bloqueado";
    public bool MostrarCandado => !Desbloqueado;
}

/// <summary>
/// Pantalla de inicio: perfil del jugador, rango actual, monedas, XP,
/// acceso a las misiones y reinicio del perfil.
/// Todas las etapas (SQLite incluida) usan las mismas 4 pestañas: Campaña, Estudiante, Empresarial y Retos.
/// </summary>
public class StartViewModel : ViewModelBase
{
    private readonly MainWindowViewModel _main;

    public StartViewModel(MainWindowViewModel main, string? etapa = null, string? pestana = null)
    {
        _main = main;
        if (pestana is "campana" or "estudiante" or "empresa" or "desafios") _pestana = pestana;

        foreach (var info in Carrera.Etapas)
            Etapas.Add(new EtapaVm(info, this));
        SeleccionarEtapaCommand = new RelayCommand(p => { if (p is EtapaVm e) SeleccionarEtapa(e); });
        PestanaCommand = new RelayCommand(p => { if (p is string t) CambiarPestana(t); });
        EntornoCommand = new RelayCommand(_main.MostrarEntorno);
        var inicial = etapa is not null
            ? Etapas.FirstOrDefault(e => e.Clave == etapa)
            : Etapas.LastOrDefault(e => e.Desbloqueada);
        SeleccionarEtapa(inicial ?? Etapas[0]);

        JugarCommand = new RelayCommand(Jugar);
        GuiaCommand = new RelayCommand(_main.MostrarGuia);
        ManualCommand = new RelayCommand(() => _main.MostrarManual());
        CreditosCommand = new RelayCommand(() => _main.MostrarManual("13-creditos"));
        LaboratorioCommand = new RelayCommand(_main.MostrarLaboratorio);
        RedRetosCommand = new RelayCommand(() => _main.MostrarRedRetos());
        ContinuarCommand = new RelayCommand(Continuar);
        ReiniciarPerfilCommand = new RelayCommand(ReiniciarPerfil);
    }

    // ───────── reiniciar el perfil: pide un segundo clic (borra todo el progreso y no tiene vuelta atrás) ─────────

    private bool _confirmarReinicio;
    private int _armadoReinicio; // cada vez que se arma; el temporizador solo desarma si sigue siendo el mismo

    public string TextoReiniciarPerfil => _confirmarReinicio ? "> ¿seguro? pulsa otra vez (6 s)" : "> reiniciar__perfil()";

    private void ReiniciarPerfil()
    {
        if (!_confirmarReinicio)
        {
            _confirmarReinicio = true;
            var armado = ++_armadoReinicio;
            OnPropertyChanged(nameof(TextoReiniciarPerfil));
            _main.Notificar("⚠ Reiniciar el perfil borra tu XP, monedas, misiones completadas y etapas abiertas, y no se puede deshacer. " +
                            "Pulsa otra vez «reiniciar__perfil()» en 6 s para confirmar.", 6);
            Avalonia.Threading.DispatcherTimer.RunOnce(() =>
            {
                if (armado != _armadoReinicio || !_confirmarReinicio) return;
                _confirmarReinicio = false;
                OnPropertyChanged(nameof(TextoReiniciarPerfil));
            }, TimeSpan.FromSeconds(6));
            return;
        }
        _confirmarReinicio = false;
        OnPropertyChanged(nameof(TextoReiniciarPerfil));
        _main.Perfil.Reiniciar();
        foreach (var e in Etapas) e.Refrescar();
        SeleccionarEtapa(Etapas[0]);
        RefrescarPerfil();
        _main.Notificar("🧹 Perfil reiniciado: empiezas de cero.", 5, sonar: false);
    }

    public RelayCommand JugarCommand { get; }
    public RelayCommand GuiaCommand { get; }
    /// <summary>Abre el manual del jugador (docs/).</summary>
    public RelayCommand ManualCommand { get; }
    public RelayCommand CreditosCommand { get; }
    public RelayCommand LaboratorioCommand { get; }
    public RelayCommand ContinuarCommand { get; }
    public RelayCommand ReiniciarPerfilCommand { get; }
    public RelayCommand SeleccionarEtapaCommand { get; }
    public RelayCommand PestanaCommand { get; }
    public RelayCommand EntornoCommand { get; }

    // ==================================================================
    //  Mapa de etapas (carrera)
    // ==================================================================

    public ObservableCollection<EtapaVm> Etapas { get; } = new();
    public ObservableCollection<LevelItemViewModel> MisionesEtapa { get; } = new();

    private EtapaVm? _etapa;
    private string _pestana = "campana";

    public EtapaVm? EtapaSeleccionada => _etapa;
    public bool EsEtapaSqlite => _etapa?.Clave == "sqlite";
    public string Pestana => _pestana;
    public bool PestanaCampana => _pestana == "campana";
    public bool PestanaEstudiante => _pestana == "estudiante";
    public bool PestanaEmpresa => _pestana == "empresa";
    public bool PestanaDesafios => _pestana == "desafios";
    public RelayCommand RedRetosCommand { get; }
    /// <summary>El mapa de red de retos solo aparece en Scripting y a partir de la sub-etapa 4.</summary>
    public bool RedRetosVisible => _etapa?.Clave == "scripting" && RedRetos.Visible(_main.Misiones, _main.Perfil);
    public bool EtapaBloqueada => _etapa is { Desbloqueada: false };
    public string TextoBloqueo => _etapa is null ? "" : Carrera.ComoSeAbre(_etapa.Clave, _main.Misiones, _main.Perfil);
    /// <summary>Aviso visible mientras el modo debug (beta) está activo.</summary>
    public bool ModoDebug => _main.Perfil.ModoDebug;

    /// <summary>Recalcula etapas y misiones (al volver de Entorno tras cambiar el modo debug).</summary>
    public void Refrescar()
    {
        foreach (var e in Etapas) e.Refrescar();
        ReconstruirEtapa();
        OnPropertyChanged(nameof(EtapaBloqueada));
        OnPropertyChanged(nameof(TextoBloqueo));
        OnPropertyChanged(nameof(ModoDebug));
        RefrescarPerfil();
    }
    public bool EtapaSinMisiones => !EtapaBloqueada && MisionesEtapa.Count == 0;

    /// <summary>Umbral de retos de la etapa seleccionada (Scripting: cada sub-etapa tiene el suyo).</summary>
    private string UmbralTexto
    {
        get
        {
            if (_etapa is null) return "";
            if (_etapa.Clave == "scripting") return "la mitad de la XP de entrenamiento de su sub-etapa";
            return $"{Carrera.UmbralRetos(_etapa.Clave, _main.Misiones)} XP de entrenamiento de {_etapa.Nombre}";
        }
    }

    public string DescripcionPestana => _etapa?.Clave switch
    {
        "sqlite" => _pestana switch
        {
            "estudiante" => "MODO ESTUDIANTE · las misiones clásicas de SQL completando huecos en código real, paso a paso. Dan XP de entrenamiento de SQLite, que abre los retos de esta etapa.",
            "empresa" => "MODO EMPRESARIAL · las misiones clásicas escribiendo todo el SQL a mano en la consola del banco. Dan XP de entrenamiento de SQLite (cada modo premia la primera vez), que abre los retos.",
            "desafios" => $"RETOS (desafíos) · los {_main.Misiones.BancoContratos().Count} contratos aleatorios del Banco (PostgreSQL). Se abren con {UmbralTexto}; no van en orden. Dan XP de campaña y completarlos todos abre la siguiente etapa.",
            _ => $"CAMPAÑA · Banco plug-and-play: {_main.Misiones.BancoPrincipales().Count} misiones en orden, primero en SQLite y después en PostgreSQL. Dan XP de campaña, la que abre las etapas siguientes."
        },
        "scripting" => _pestana switch
        {
            "estudiante" => "MODO ESTUDIANTE · las mismas misiones del IDE Nexo con la clase abierta, pistas gratis y la mitad de XP. Dan XP de entrenamiento de su sub-etapa, que abre los retos de esa sub-etapa.",
            "empresa" => "MODO EMPRESARIAL · las mismas misiones sin pistas gratis: tu código contra el tráfico real. Dan XP de entrenamiento de su sub-etapa (cada modo premia la primera vez).",
            "desafios" => $"RETOS (desafíos) · proyectos grandes que mezclan SQL, Redis y Nexo. Los de cada sub-etapa se abren con {UmbralTexto}. Dan XP de campaña y completarlos todos abre la siguiente etapa.",
            _ => "CAMPAÑA · 4 sub-etapas: scripts y memoria persistente → apps y Forja → ORM → la web del banco. Da XP de campaña (abre etapas) y cada misión desbloquea palabras reservadas y librerías."
        },
        _ => _pestana switch
        {
            "estudiante" => "MODO ESTUDIANTE · completa huecos en código real, paso a paso. Da XP de entrenamiento de esta etapa, que abre sus retos.",
            "empresa" => "MODO EMPRESARIAL · escribe todo a mano en la consola, como en un turno real. Da XP de entrenamiento de esta etapa (cada modo premia la primera vez), que abre sus retos.",
            "desafios" => $"RETOS (desafíos) · encargos difíciles que combinan varios temas. Se abren con {UmbralTexto}; no van en orden. Dan XP de campaña y completarlos todos abre la siguiente etapa.",
            _ => "CAMPAÑA · misiones en orden; dan XP de campaña, la que abre las etapas siguientes. Las 3 primeras te obligan a conectarte a mano al servidor desde la terminal."
        }
    };

    /// <summary>Cuánta XP de entrenamiento lleva el jugador en esta etapa y cuánta abre sus retos.</summary>
    public string EntrenamientoEtapaTexto
    {
        get
        {
            if (_etapa is null || EtapaBloqueada) return "";
            var banco = _main.Misiones;
            var perfil = _main.Perfil;
            var ambitos = _etapa.Clave == "scripting"
                ? banco.DeEtapa("scripting").Select(Carrera.Ambito).Distinct().ToList()
                : new List<string> { _etapa.Clave };
            var partes = ambitos.Select(a =>
            {
                var umbral = Carrera.UmbralRetos(a, banco);
                var xp = perfil.XpEntrenamientoDe(a);
                var nombre = a.Contains(':') ? "sub-etapa " + a.Split(':')[1] : _etapa.Nombre;
                return xp >= umbral ? $"{nombre} {xp} XP ✔ retos abiertos" : $"{nombre} {xp}/{umbral} XP";
            });
            return "🎓 Entrenamiento · " + string.Join("  ·  ", partes);
        }
    }

    private void SeleccionarEtapa(EtapaVm e)
    {
        _etapa = e;
        foreach (var x in Etapas) x.Seleccionada = ReferenceEquals(x, e);
        if (_pestana is not ("campana" or "estudiante" or "empresa" or "desafios")) _pestana = "campana";
        ReconstruirEtapa();
        OnPropertyChanged(nameof(EtapaSeleccionada));
        OnPropertyChanged(nameof(RedRetosVisible));
        OnPropertyChanged(nameof(EsEtapaSqlite));
        OnPropertyChanged(nameof(EtapaBloqueada));
        OnPropertyChanged(nameof(TextoBloqueo));
    }

    private void CambiarPestana(string pestana)
    {
        _pestana = pestana;
        ReconstruirEtapa();
    }

    private void ReconstruirEtapa()
    {
        MisionesEtapa.Clear();
        if (_etapa is not null)
        {
            var perfil = _main.Perfil;
            var banco = _main.Misiones;
            var sqlite = _etapa.Clave == "sqlite";
            var contexto = Contextos.DePestana(_pestana);
            var numero = 0;
            foreach (var m in Carrera.MisionesPestana(_etapa.Clave, _pestana, banco))
            {
                numero++;
                var completada = Carrera.Completada(m, contexto, perfil);
                var abierta = Carrera.MisionDesbloqueada(m, banco, perfil, contexto);
                var etiqueta = sqlite
                    ? (m.Campana == "banco" ? banco.EtiquetaSqlite(m) : m.EsJefeFinal ? "JEFE FINAL" : $"MISIÓN {numero}")
                    : m.EsTutorial ? $"TUTORIAL {numero}" : m.EsDesafio ? $"RETO {numero}" : $"MISIÓN {numero}";
                var detalle = new List<string>();
                if (sqlite)
                {
                    var motor = Services.Dialectos.Normalizar(m.Motor) == "postgres" ? "🐘 PostgreSQL" : "🗃 SQLite";
                    if (m.Campana == "banco") detalle.Add((m.Aleatoria ? "🎲 contrato aleatorio del Banco" : "🏦 Banco plug-and-play") + " · " + motor);
                    else detalle.Add(contexto == ContextoJuego.Estudiante ? "🧩 huecos paso a paso" : "🏢 consola SQL libre");
                }
                if (m.Subetapa > 0) detalle.Add(Carrera.NombresSubetapa[Math.Clamp(m.Subetapa, 0, 4)]);
                if (m.ConexionManual) detalle.Add("🔌 conexión manual");
                if (m.Clase is not null) detalle.Add("📖 " + m.Clase.Titulo);
                if (!abierta && Carrera.EsReto(m) && !EtapaBloqueada) detalle.Add(Carrera.ComoSeAbreReto(m, banco, perfil));
                // Nexo en modo Estudiante da la mitad de XP
                var xp = contexto == ContextoJuego.Estudiante && m.EsScripting ? m.XpRecompensa / 2 : m.XpRecompensa;
                MisionesEtapa.Add(new LevelItemViewModel(m.Id, m.Titulo, m.Objetivos.Count, xp,
                    abierta, completada, (n, modo, ctx) => _main.IniciarNivel(n, modo, ctx))
                {
                    Modo = contexto.Modo(m),
                    Contexto = Carrera.EsReto(m) ? ContextoJuego.Desafio : contexto,
                    EsAleatoria = m.Aleatoria,
                    EsJefe = m.EsJefeFinal,
                    EtiquetaPersonalizada = etiqueta,
                    Detalle = string.Join("  ·  ", detalle)
                });
            }
        }
        OnPropertyChanged(nameof(Pestana));
        OnPropertyChanged(nameof(PestanaCampana));
        OnPropertyChanged(nameof(PestanaEstudiante));
        OnPropertyChanged(nameof(PestanaEmpresa));
        OnPropertyChanged(nameof(PestanaDesafios));
        OnPropertyChanged(nameof(DescripcionPestana));
        OnPropertyChanged(nameof(EntrenamientoEtapaTexto));
        OnPropertyChanged(nameof(EtapaSinMisiones));
    }

    /// <summary>Datos de progreso para el mapa.</summary>
    internal (bool Abierta, bool Completa, int Hechas, int Total) EstadoEtapa(string clave)
    {
        var (h, t) = Carrera.Progreso(clave, _main.Misiones, _main.Perfil);
        return (Carrera.EtapaDesbloqueada(clave, _main.Misiones, _main.Perfil),
                Carrera.EtapaCompletada(clave, _main.Misiones, _main.Perfil), h, t);
    }

    public string EntornoTexto => Services.Sandbox.SandboxManager.UsaIncluidos
        ? $"📦 Incluidos · PG {Estado(Services.Sandbox.SandboxManager.Postgres)} · MySQL {Estado(Services.Sandbox.SandboxManager.MySql)} · Redis {Estado(Services.Sandbox.SandboxManager.Redis)}"
        : Services.Sandbox.SandboxManager.UsaDocker
        ? $"🐳 Docker · PG {Estado(Services.Sandbox.SandboxManager.Postgres)} · MySQL {Estado(Services.Sandbox.SandboxManager.MySql)} · Redis {Estado(Services.Sandbox.SandboxManager.Redis)}"
        : "🧪 Sandbox propio (sin Docker)";

    private static string Estado(Services.Sandbox.ServicioSandbox s) => s.Estado switch
    {
        Services.Sandbox.EstadoServicio.Listo => "●",
        Services.Sandbox.EstadoServicio.Emulado => "◐",
        _ => "○"
    };

    // ---- Datos del perfil para la UI ----
    public string NombreJugador => "Becario de Bancomax";
    public string NombreRango => RankCalculator.NombreRango(_main.Perfil.XpTotal);
    public int XpTotal => _main.Perfil.XpTotal;
    public int XpCampana => _main.Perfil.XpCampana;
    public int XpEntrenamiento => _main.Perfil.XpEntrenamientoTotal;
    /// <summary>Las dos XP por separado: la de campaña abre etapas y la de entrenamiento abre retos.</summary>
    public string XpTexto => $"🏆 XP campaña {XpCampana} · 🎓 XP entrenamiento {XpEntrenamiento}";
    public int Monedas => _main.Perfil.Monedas;
    public string ObjetivosTexto => $"{_main.Perfil.ObjetivosCompletados} objetivos superados";
    public string EjecucionesTexto => $"{_main.Perfil.EjecucionesRealizadas} sentencias ejecutadas";
    public string NivelesCompletadosTexto => $"{_main.Perfil.NivelesCompletados.Count} de {_main.Misiones.TotalMisiones}";
    public string ResumenPerfil => $"{NombreRango} · {XpTexto} · {Monedas} 🪙";

    /// <summary>El rango sigue la XP total (campaña + entrenamiento).</summary>
    public string ProgresoRangoTexto
    {
        get
        {
            var xp = _main.Perfil.XpTotal;
            var indice = RankCalculator.IndiceRango(xp);
            if (indice + 1 >= RankCalculator.Rangos.Length)
            {
                return "Has alcanzado el rango máximo: DBA Maestro";
            }
            var siguiente = RankCalculator.Rangos[indice + 1];
            return $"{xp} / {siguiente.XpMinimo} XP total (campaña + entrenamiento) para ascender a {siguiente.Nombre}";
        }
    }

    public double ProgresoRangoValor
    {
        get
        {
            var xp = _main.Perfil.XpTotal;
            var indice = RankCalculator.IndiceRango(xp);
            if (indice + 1 >= RankCalculator.Rangos.Length) return 100.0;
            var actual = RankCalculator.Rangos[indice].XpMinimo;
            var siguiente = RankCalculator.Rangos[indice + 1].XpMinimo;
            if (siguiente <= actual) return 100.0;
            return 100.0 * (xp - actual) / (siguiente - actual);
        }
    }

    // ---- Acciones ----

    /// <summary>Abre la primera misión disponible y sin completar de la pestaña actual (con su contexto).</summary>
    private void Jugar()
    {
        var siguiente = MisionesEtapa.FirstOrDefault(m => m.Desbloqueado && !m.Completado) ?? MisionesEtapa.FirstOrDefault(m => m.Desbloqueado);
        siguiente?.EntrarCommand.Execute(null);
    }

    private void Continuar() => Jugar();

    /// <summary>Notifica explicitamente los cambios del perfil en pantalla.</summary>
    private void RefrescarPerfil()
    {
        OnPropertyChanged(nameof(NombreRango));
        OnPropertyChanged(nameof(XpTotal));
        OnPropertyChanged(nameof(XpCampana));
        OnPropertyChanged(nameof(XpEntrenamiento));
        OnPropertyChanged(nameof(XpTexto));
        OnPropertyChanged(nameof(Monedas));
        OnPropertyChanged(nameof(ObjetivosTexto));
        OnPropertyChanged(nameof(EjecucionesTexto));
        OnPropertyChanged(nameof(NivelesCompletadosTexto));
        OnPropertyChanged(nameof(ProgresoRangoTexto));
        OnPropertyChanged(nameof(ProgresoRangoValor));
        OnPropertyChanged(nameof(ResumenPerfil));
        OnPropertyChanged(nameof(EntrenamientoEtapaTexto));
    }
}

/// <summary>Nodo del mapa de etapas.</summary>
public sealed class EtapaVm : ViewModelBase
{
    private readonly StartViewModel _inicio;
    private bool _seleccionada;

    public EtapaVm(EtapaInfo info, StartViewModel inicio)
    {
        Info = info;
        _inicio = inicio;
    }

    public EtapaInfo Info { get; }
    public string Clave => Info.Clave;
    public string Nombre => Info.Nombre;
    public string Icono => Info.Icono;
    public string Descripcion => Info.Descripcion;
    public int Numero => Carrera.Indice(Clave) + 1;
    public bool MostrarConector => Numero > 1;

    public bool Desbloqueada => _inicio.EstadoEtapa(Clave).Abierta;
    public bool Completa => _inicio.EstadoEtapa(Clave).Completa;
    public string ProgresoTexto
    {
        get
        {
            var e = _inicio.EstadoEtapa(Clave);
            if (!e.Abierta) return "🔒 bloqueada";
            return e.Total == 0 ? "próximamente" : $"{e.Hechas}/{e.Total}";
        }
    }
    public double Progreso
    {
        get
        {
            var e = _inicio.EstadoEtapa(Clave);
            return e.Total == 0 ? 0 : 100.0 * e.Hechas / e.Total;
        }
    }

    public bool Seleccionada
    {
        get => _seleccionada;
        set
        {
            if (SetProperty(ref _seleccionada, value))
            {
                OnPropertyChanged(nameof(Borde));
                OnPropertyChanged(nameof(Fondo));
            }
        }
    }

    public IBrush Acento => new SolidColorBrush(Color.Parse(Desbloqueada ? Info.Color : "#334155"));
    public IBrush Borde => new SolidColorBrush(Color.Parse(_seleccionada ? Info.Color : Desbloqueada ? "#2A3A55" : "#1A2233"));
    public IBrush Fondo => new SolidColorBrush(Color.Parse(_seleccionada ? "#13203A" : "#0F1626"));
    public double Opacidad => Desbloqueada ? 1.0 : 0.55;

    public void Refrescar()
    {
        OnPropertyChanged(nameof(Desbloqueada));
        OnPropertyChanged(nameof(Completa));
        OnPropertyChanged(nameof(ProgresoTexto));
        OnPropertyChanged(nameof(Progreso));
        OnPropertyChanged(nameof(Acento));
        OnPropertyChanged(nameof(Opacidad));
    }
}
