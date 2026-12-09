// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using NLayer;
using Silk.NET.OpenAL;

namespace SQLQuest.Services.Audio;

/// <summary>
/// Motor de audio sobre OpenAL Soft (incluido con el juego para Linux y Windows).
/// Toda llamada a OpenAL ocurre en un único hilo propio: la interfaz solo encola órdenes
/// y cambia ajustes, así nunca se bloquea ni compite por el contexto de audio.
/// Si no hay dispositivo de sonido (servidor sin audio, drivers rotos…) el motor queda
/// inactivo y el juego sigue funcionando en silencio.
/// </summary>
internal sealed unsafe class MotorAudio : IDisposable
{
    private const int Fr = Sintetizador.Frecuencia;
    private const int MuestrasPorBuffer = 8192 * 2;   // ~0,19 s estéreo
    private const int BuffersMusica = 4;
    private const int Voces = 12;
    private const int SilencioEntrePistasMs = 2200;

    private readonly ConcurrentQueue<Action> _ordenes = new();
    private readonly AutoResetEvent _despertar = new(false);
    private readonly Thread _hilo;
    private readonly string[] _pistas;
    private volatile bool _cerrar;

    // ajustes escritos desde la interfaz y leídos en el hilo de audio
    private volatile float _volMusica = 0.45f, _volEfectos = 0.7f;
    private volatile bool _musicaOn = true, _efectosOn = true, _ventanaVisible = true;
    private volatile ContextoMusical _contexto = ContextoMusical.Menu;
    private volatile bool _saltarPista;

    // estado del hilo de audio
    private ALContext? _alc;
    private AL? _al;
    private Device* _dispositivo;
    private Context* _contextoAl;
    private readonly Dictionary<Efecto, uint> _buffersEfecto = new();
    private readonly Dictionary<Efecto, long> _ultimoEfecto = new();
    private readonly uint[] _voces = new uint[Voces];
    private readonly long[] _vozInicio = new long[Voces];
    private readonly Stopwatch _reloj = Stopwatch.StartNew();

    private uint _fuenteMusica;
    private uint[] _buffersMusica = Array.Empty<uint>();
    private MpegFile? _mp3;
    private int[] _orden = Array.Empty<int>();
    private int _posicion = -1;
    private int _silencioPendiente;
    private readonly float[] _decodificado = new float[MuestrasPorBuffer];
    private readonly short[] _pcm = new short[MuestrasPorBuffer];
    private float _gananciaMusica;
    private long _agacharHastaMs;
    private readonly Random _azar = new();

    public bool Funcionando { get; private set; }
    public int PistaActual => _posicion < 0 || _orden.Length == 0 ? 0 : _orden[_posicion] + 1;
    public int TotalPistas => _pistas.Length;

    /// <summary>Se dispara (desde el hilo de audio) al arrancar el motor y al cambiar de canción.</summary>
    public event Action? Cambio;

    public MotorAudio(string carpetaMusica)
    {
        _pistas = Directory.Exists(carpetaMusica)
            ? Directory.GetFiles(carpetaMusica, "*.mp3").OrderBy(p => p, StringComparer.Ordinal).ToArray()
            : Array.Empty<string>();
        _hilo = new Thread(Bucle) { IsBackground = true, Name = "SQLQuest-Audio", Priority = ThreadPriority.AboveNormal };
        _hilo.Start();
    }

    // ------------------------------------------------------------------ API (cualquier hilo)

    public void Ajustar(float volMusica, float volEfectos, bool musicaOn, bool efectosOn)
    {
        _volMusica = Math.Clamp(volMusica, 0, 1);
        _volEfectos = Math.Clamp(volEfectos, 0, 1);
        _musicaOn = musicaOn;
        _efectosOn = efectosOn;
        _despertar.Set();
    }

    public void Contexto(ContextoMusical c) => _contexto = c;
    public void VentanaVisible(bool visible) => _ventanaVisible = visible;
    public void SiguientePista() { _saltarPista = true; _despertar.Set(); }

    public void Reproducir(Efecto e)
    {
        if (!_efectosOn || _volEfectos <= 0.001f) return;
        _ordenes.Enqueue(() => ReproducirEnHilo(e));
        _despertar.Set();
    }

    public void Dispose()
    {
        _cerrar = true;
        _despertar.Set();
        _hilo.Join(1500);
    }

    // ------------------------------------------------------------------ hilo de audio

    private void Bucle()
    {
        try
        {
            if (!Iniciar()) return;
            Funcionando = true;
            Cambio?.Invoke();
            ReproducirEnHilo(Efecto.Arranque);
            var anterior = _reloj.Elapsed.TotalSeconds;
            while (!_cerrar)
            {
                while (_ordenes.TryDequeue(out var orden)) orden();
                var ahora = _reloj.Elapsed.TotalSeconds;
                ActualizarMusica(Math.Min(0.1, ahora - anterior));
                anterior = ahora;
                _despertar.WaitOne(15);
            }
        }
        catch (Exception ex)
        {
            Program.RegistrarError("audio", ex);
        }
        finally
        {
            Funcionando = false;
            Liberar();
        }
    }

    private bool Iniciar()
    {
        try
        {
            CargarOpenAl();
            _dispositivo = _alc!.OpenDevice(null);
            if (_dispositivo == null)
            {
                Program.RegistrarError("audio: no hay dispositivo de sonido, el juego sigue en silencio", null);
                return false;
            }
            _contextoAl = _alc.CreateContext(_dispositivo, null);
            _alc.MakeContextCurrent(_contextoAl);
        }
        catch (Exception ex)
        {
            Program.RegistrarError("audio: OpenAL no disponible, el juego sigue en silencio", ex);
            return false;
        }

        var al = _al!;
        foreach (var e in Enum.GetValues<Efecto>())
        {
            var muestras = Sintetizador.Generar(e);
            var buf = al.GenBuffer();
            fixed (short* p = muestras) al.BufferData(buf, BufferFormat.Mono16, p, muestras.Length * sizeof(short), Fr);
            _buffersEfecto[e] = buf;
        }
        for (var i = 0; i < Voces; i++)
        {
            _voces[i] = al.GenSource();
            al.SetSourceProperty(_voces[i], SourceBoolean.SourceRelative, true); // sin posicionamiento 3D
        }

        if (_pistas.Length > 0)
        {
            _fuenteMusica = al.GenSource();
            al.SetSourceProperty(_fuenteMusica, SourceBoolean.SourceRelative, true);
            al.SetSourceProperty(_fuenteMusica, SourceFloat.Gain, 0f);
            _buffersMusica = new uint[BuffersMusica];
            for (var i = 0; i < BuffersMusica; i++) _buffersMusica[i] = al.GenBuffer();
            ArrancarStream(); // la primera apertura baraja: cada partida empieza con otra canción
        }
        return true;
    }

    /// <summary>
    /// Carga OpenAL Soft. Primero la copia que viaja con el juego (junto al ejecutable en los paquetes,
    /// en runtimes/ al compilar), para sonar igual en cualquier equipo; si falta, la del sistema.
    /// Se carga por ruta absoluta: en la publicación de un solo archivo el buscador de Silk.NET no la encuentra solo.
    /// </summary>
    private void CargarOpenAl()
    {
        var (nombre, rid) = OperatingSystem.IsWindows()
            ? ("soft_oal.dll", Environment.Is64BitProcess ? "win-x64" : "win-x86")
            : OperatingSystem.IsMacOS() ? ("libopenal.dylib", "osx") : ("libopenal.so", "linux-x64");
        var base_ = AppContext.BaseDirectory;
        var candidatos = new[]
        {
            Path.Combine(base_, nombre),
            Path.Combine(base_, "runtimes", rid, "native", nombre),
        };
        foreach (var ruta in candidatos.Where(File.Exists))
        {
            try
            {
                var nativo = new Silk.NET.Core.Contexts.DefaultNativeContext(ruta);
                _alc = new ALContext(nativo);
                _al = new AL(nativo);
                return;
            }
            catch (Exception ex)
            {
                Program.RegistrarError($"audio: no se pudo cargar {ruta}, se prueba otra", ex);
            }
        }
        try
        {
            _alc = ALContext.GetApi(true);
            _al = AL.GetApi(true);
        }
        catch
        {
            _alc = ALContext.GetApi(false); // OpenAL del sistema (openal32.dll / libopenal.so.1)
            _al = AL.GetApi(false);
        }
        Program.RegistrarError("audio: se usa el OpenAL del sistema (no se encontró el incluido)", null);
    }

    private void ReproducirEnHilo(Efecto e)
    {
        if (_al is null || !_efectosOn || !_buffersEfecto.TryGetValue(e, out var buf)) return;
        var ajuste = Catalogo.De(e);
        var ahora = _reloj.ElapsedMilliseconds;
        if (_ultimoEfecto.TryGetValue(e, out var ultimo) && ahora - ultimo < ajuste.SeparacionMs) return;
        _ultimoEfecto[e] = ahora;

        // voz libre o, si todas suenan, la más antigua
        var elegida = -1;
        for (var i = 0; i < Voces; i++)
        {
            _al.GetSourceProperty(_voces[i], GetSourceInteger.SourceState, out var estado);
            if ((SourceState)estado != SourceState.Playing) { elegida = i; break; }
        }
        if (elegida < 0) elegida = Array.IndexOf(_vozInicio, _vozInicio.Min());

        var fuente = _voces[elegida];
        _al.SourceStop(fuente);
        _al.SetSourceProperty(fuente, SourceInteger.Buffer, (int)buf);
        _al.SetSourceProperty(fuente, SourceFloat.Gain, ajuste.Ganancia * Curva(_volEfectos));
        _al.SourcePlay(fuente);
        _vozInicio[elegida] = ahora;

        if (ajuste.AgachaMusica)
        {
            _al.GetBufferProperty(buf, GetBufferInteger.Size, out var bytes);
            var duracionMs = bytes / sizeof(short) * 1000L / Fr;
            _agacharHastaMs = Math.Max(_agacharHastaMs, ahora + duracionMs);
        }
    }

    /// <summary>Respuesta de volumen perceptiva: el deslizador al 50% suena «a la mitad».</summary>
    private static float Curva(float v) => (float)Math.Pow(v, 1.7);

    // ------------------------------------------------------------------ música

    private void ActualizarMusica(double dt)
    {
        if (_al is null || _buffersMusica.Length == 0) return;
        var al = _al;

        var objetivo = _musicaOn && _ventanaVisible ? Curva(_volMusica) : 0f;
        if (_contexto == ContextoMusical.Trabajo) objetivo *= 0.7f;
        if (_reloj.ElapsedMilliseconds < _agacharHastaMs) objetivo *= 0.3f;
        if (_saltarPista) objetivo = 0f;

        var tau = _saltarPista ? 0.12 : objetivo < _gananciaMusica ? 0.25 : 0.6; // baja rápido, sube con suavidad
        _gananciaMusica += (float)((objetivo - _gananciaMusica) * (1 - Math.Exp(-dt / tau)));
        al.SetSourceProperty(_fuenteMusica, SourceFloat.Gain, _gananciaMusica);

        al.GetSourceProperty(_fuenteMusica, GetSourceInteger.SourceState, out var estadoInt);
        var estado = (SourceState)estadoInt;

        if (_saltarPista && _gananciaMusica < 0.003f)
        {
            _saltarPista = false;
            al.SourceStop(_fuenteMusica);
            _mp3?.Dispose();
            _mp3 = null;
            _silencioPendiente = 0;
            ArrancarStream();
            return;
        }

        // en silencio total se pausa (no se decodifica para nada); al volver, sigue donde estaba
        if (objetivo == 0f && _gananciaMusica < 0.002f)
        {
            if (estado == SourceState.Playing) al.SourcePause(_fuenteMusica);
            return;
        }

        al.GetSourceProperty(_fuenteMusica, GetSourceInteger.BuffersProcessed, out var procesados);
        while (procesados-- > 0)
        {
            uint buf = 0;
            al.SourceUnqueueBuffers(_fuenteMusica, 1, &buf);
            Llenar(buf);
            al.SourceQueueBuffers(_fuenteMusica, 1, &buf);
        }
        if (estado != SourceState.Playing) al.SourcePlay(_fuenteMusica); // reanudar tras pausa o vaciado
    }

    private void ArrancarStream()
    {
        var al = _al!;
        al.SetSourceProperty(_fuenteMusica, SourceInteger.Buffer, 0); // suelta la cola anterior
        AbrirSiguiente();
        foreach (var b in _buffersMusica)
        {
            var buf = b;
            Llenar(buf);
            al.SourceQueueBuffers(_fuenteMusica, 1, &buf);
        }
        al.SourcePlay(_fuenteMusica);
    }

    /// <summary>Rellena un buffer con la canción en curso; al acabar, un respiro y la siguiente.</summary>
    private void Llenar(uint buf)
    {
        var hecho = 0;
        var intentos = 0;
        while (hecho < MuestrasPorBuffer)
        {
            if (_silencioPendiente > 0)
            {
                var n = Math.Min(MuestrasPorBuffer - hecho, _silencioPendiente);
                Array.Clear(_decodificado, hecho, n);
                hecho += n;
                _silencioPendiente -= n;
                continue;
            }
            if (_mp3 is null && (++intentos > _pistas.Length || !AbrirSiguiente()))
            {
                Array.Clear(_decodificado, hecho, MuestrasPorBuffer - hecho);
                break;
            }
            var leidas = _mp3!.ReadSamples(_decodificado, hecho, MuestrasPorBuffer - hecho);
            if (leidas <= 0)
            {
                _mp3.Dispose();
                _mp3 = null;
                _silencioPendiente = Fr * 2 * SilencioEntrePistasMs / 1000;
            }
            else hecho += leidas;
        }
        for (var i = 0; i < MuestrasPorBuffer; i++)
            _pcm[i] = (short)(Math.Clamp(_decodificado[i], -1f, 1f) * short.MaxValue);
        fixed (short* p = _pcm) _al!.BufferData(buf, BufferFormat.Stereo16, p, MuestrasPorBuffer * sizeof(short), Fr);
    }

    private bool AbrirSiguiente()
    {
        _posicion++;
        if (_posicion >= _orden.Length) Barajar(evitar: _orden.Length > 0 ? _orden[^1] : -1);
        var ruta = _pistas[_orden[_posicion]];
        try
        {
            var mp3 = new MpegFile(ruta);
            if (mp3.SampleRate != Fr || mp3.Channels != 2)
            {
                mp3.Dispose();
                Program.RegistrarError($"audio: {Path.GetFileName(ruta)} no es 44,1 kHz estéreo, se omite", null);
                return false;
            }
            _mp3 = mp3;
            Cambio?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            Program.RegistrarError($"audio: no se pudo abrir {Path.GetFileName(ruta)}", ex);
            return false;
        }
    }

    /// <summary>Orden aleatorio sin repetir hasta agotar la lista; la nueva ronda no empieza por la última que sonó.</summary>
    private void Barajar(int evitar)
    {
        _orden = Enumerable.Range(0, _pistas.Length).ToArray();
        _azar.Shuffle(_orden);
        if (_orden.Length > 1 && _orden[0] == evitar) (_orden[0], _orden[^1]) = (_orden[^1], _orden[0]);
        _posicion = 0;
    }

    private void Liberar()
    {
        try
        {
            _mp3?.Dispose();
            if (_al is null) return;
            foreach (var v in _voces) if (v != 0) { _al.SourceStop(v); _al.DeleteSource(v); }
            if (_fuenteMusica != 0) { _al.SourceStop(_fuenteMusica); _al.DeleteSource(_fuenteMusica); }
            foreach (var b in _buffersMusica) _al.DeleteBuffer(b);
            foreach (var b in _buffersEfecto.Values) _al.DeleteBuffer(b);
            if (_alc is not null)
            {
                _alc.MakeContextCurrent(null);
                if (_contextoAl != null) _alc.DestroyContext(_contextoAl);
                if (_dispositivo != null) _alc.CloseDevice(_dispositivo);
            }
        }
        catch { /* al cerrar, nada debe impedir salir */ }
    }
}
