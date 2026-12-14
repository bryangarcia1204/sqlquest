// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;

namespace SQLQuest.Services.Audio;

/// <summary>
/// Genera los efectos de sonido del juego por síntesis (sin archivos externos ni licencias).
/// La paleta tímbrica sigue la banda sonora noir jazz: vibráfono, piano eléctrico (Rhodes),
/// contrabajo y campanas, con una reverb de sala para que todo suene en el mismo espacio.
/// Cada efecto se normaliza a un pico común; el volumen relativo lo decide <see cref="Catalogo"/>.
/// </summary>
internal static class Sintetizador
{
    public const int Frecuencia = 44100;
    private const double Dos_Pi = Math.PI * 2;

    public static short[] Generar(Efecto efecto)
    {
        var (b, reverb) = efecto switch
        {
            Efecto.Click => (Click(), 0.0),
            Efecto.ConsultaOk => (ConsultaOk(), 0.22),
            Efecto.Error => (Error(), 0.18),
            Efecto.Objetivo => (Objetivo(), 0.28),
            Efecto.MisionSuperada => (MisionSuperada(), 0.30),
            Efecto.MisionFallida => (MisionFallida(), 0.30),
            Efecto.SubirRango => (SubirRango(), 0.30),
            Efecto.Desbloqueo => (Desbloqueo(), 0.32),
            Efecto.Notificacion => (Notificacion(), 0.25),
            Efecto.Monedas => (Monedas(), 0.20),
            Efecto.Victoria => (Victoria(), 0.32),
            Efecto.Arranque => (Arranque(), 0.35),
            Efecto.Alarma => (Alarma(), 0.20),
            _ => (new float[1], 0.0),
        };
        if (reverb > 0) b = Reverb(b, reverb);
        return Finalizar(b);
    }

    // ------------------------------------------------------------------ efectos

    /// <summary>Clic de interfaz: un «tic» corto y seco, casi táctil.</summary>
    private static float[] Click()
    {
        var b = Buffer(0.035);
        var rnd = new Random(7);
        float previo = 0;
        for (var i = 0; i < b.Length; i++)
        {
            var t = i / (double)Frecuencia;
            float ruido = (float)(rnd.NextDouble() * 2 - 1);
            var agudo = ruido - previo; // paso alto sencillo: solo el «chasquido»
            previo = ruido;
            b[i] = (float)(0.35 * agudo * Math.Exp(-t / 0.0018) + 0.6 * Math.Sin(Dos_Pi * 1900 * t) * Math.Exp(-t / 0.0045));
        }
        return b;
    }

    /// <summary>Consulta ejecutada sin novedades: dos notas suaves de vibráfono (quinta justa).</summary>
    private static float[] ConsultaOk()
    {
        var b = Buffer(1.0);
        Vibrafono(b, 0.00, 79, 0.35, 0.7); // G5
        Vibrafono(b, 0.07, 86, 0.45, 0.55); // D6
        return b;
    }

    /// <summary>Error del motor: contrabajo descendiendo un tritono (el intervalo «noir»), sin estridencias.</summary>
    private static float[] Error()
    {
        var b = Buffer(1.1);
        Contrabajo(b, 0.00, 40, 0.16, 1.0); // E2
        Contrabajo(b, 0.17, 34, 0.45, 1.0); // Bb1
        Rhodes(b, 0.17, 58, 0.35, 0.18);   // Bb3 apagado por encima, da color
        Rhodes(b, 0.17, 64, 0.35, 0.14);   // E4
        return b;
    }

    /// <summary>Objetivo cumplido: arpegio rápido de vibráfono sobre Cmaj9.</summary>
    private static float[] Objetivo()
    {
        var b = Buffer(1.8);
        int[] notas = { 72, 76, 79, 83, 86 }; // C5 E5 G5 B5 D6
        for (var i = 0; i < notas.Length; i++) Vibrafono(b, i * 0.055, notas[i], 0.55, 0.55 + i * 0.05);
        return b;
    }

    /// <summary>Misión superada: cadencia IV→I (Fmaj9 → Cmaj9) en Rhodes, contrabajo y remate de vibráfono.</summary>
    private static float[] MisionSuperada()
    {
        var b = Buffer(3.6);
        Acorde(b, 0.00, new[] { 53, 57, 64, 67 }, 0.55, 0.32);  // Fmaj9 (F A E G)
        Contrabajo(b, 0.00, 41, 0.5, 0.9);                       // F2
        Acorde(b, 0.55, new[] { 48, 55, 59, 62, 64 }, 1.6, 0.32); // Cmaj9
        Contrabajo(b, 0.55, 36, 1.2, 0.9);                       // C2
        int[] arriba = { 79, 83, 86, 88, 91 };                  // G5 B5 D6 E6 G6
        for (var i = 0; i < arriba.Length; i++) Vibrafono(b, 0.6 + i * 0.08, arriba[i], 0.9, 0.45);
        return b;
    }

    /// <summary>Misión no superada: línea descendente melancólica (Am7♭5) — anima a reintentar, no castiga.</summary>
    private static float[] MisionFallida()
    {
        var b = Buffer(3.0);
        int[] notas = { 76, 72, 69, 63 }; // E5 C5 A4 Eb4 (nota de blues)
        for (var i = 0; i < notas.Length; i++) Vibrafono(b, i * 0.2, notas[i], 0.7, 0.6);
        Contrabajo(b, 0.6, 33, 1.2, 0.8);                // A1
        Acorde(b, 0.6, new[] { 57, 60, 63, 67 }, 1.4, 0.22); // Am7b5
        return b;
    }

    /// <summary>Ascenso de rango: carrerilla pentatónica de dos octavas y acorde brillante.</summary>
    private static float[] SubirRango()
    {
        var b = Buffer(3.2);
        int[] escala = { 60, 62, 64, 67, 69, 72, 74, 76, 79, 81, 84, 86, 88 };
        for (var i = 0; i < escala.Length; i++) Vibrafono(b, i * 0.045, escala[i], 0.3, 0.35 + i * 0.02);
        var fin = escala.Length * 0.045;
        Acorde(b, fin, new[] { 60, 64, 67, 71, 74 }, 1.6, 0.3); // Cmaj9
        Campana(b, fin, 96, 0.35, 1.2);                       // C7 de brillo
        Contrabajo(b, fin, 36, 1.0, 0.8);
        return b;
    }

    /// <summary>Etapa desbloqueada: destellos de campana y acorde abierto que «abre la puerta».</summary>
    private static float[] Desbloqueo()
    {
        var b = Buffer(3.0);
        int[] destellos = { 91, 88, 93, 86, 96, 91 };
        for (var i = 0; i < destellos.Length; i++) Campana(b, i * 0.07, destellos[i], 0.22, 0.6);
        Acorde(b, 0.42, new[] { 55, 62, 66, 69, 74 }, 1.6, 0.28); // Gmaj9 (sin 3ª grave: suena abierto)
        Contrabajo(b, 0.42, 43, 1.0, 0.7);
        return b;
    }

    /// <summary>Notificación: dos campanadas suaves.</summary>
    private static float[] Notificacion()
    {
        var b = Buffer(1.4);
        Campana(b, 0.00, 81, 0.5, 0.7); // A5
        Campana(b, 0.11, 88, 0.45, 0.8); // E6
        return b;
    }

    /// <summary>Alarma de evento en vivo: dos campanas en tritono que se repiten (urgente, pero en la paleta del juego).</summary>
    private static float[] Alarma()
    {
        var b = Buffer(2.2);
        for (var i = 0; i < 3; i++)
        {
            Campana(b, i * 0.42, 84, 0.55, 0.35);        // C6
            Campana(b, i * 0.42 + 0.21, 78, 0.50, 0.35); // F#5
        }
        Contrabajo(b, 0.0, 36, 1.2, 0.7);                // C2 de fondo
        return b;
    }

    /// <summary>Gasto de monedas: «ka-ching» con timbre de campana.</summary>
    private static float[] Monedas()
    {
        var b = Buffer(1.0);
        Campana(b, 0.00, 83, 0.6, 0.25); // B5
        Campana(b, 0.07, 88, 0.6, 0.55); // E6
        return b;
    }

    /// <summary>Victoria final: II–V–I completo (Dm9 → G13 → Cmaj9) con contrabajo caminando y floritura.</summary>
    private static float[] Victoria()
    {
        var b = Buffer(5.5);
        Acorde(b, 0.00, new[] { 50, 57, 60, 64, 65 }, 0.7, 0.3);  // Dm9
        Contrabajo(b, 0.00, 38, 0.33, 0.9); Contrabajo(b, 0.35, 41, 0.33, 0.8); // D2 F2
        Acorde(b, 0.70, new[] { 43, 53, 59, 64, 65 }, 0.7, 0.3);  // G13
        Contrabajo(b, 0.70, 43, 0.33, 0.9); Contrabajo(b, 1.05, 47, 0.33, 0.8); // G2 B2
        Acorde(b, 1.40, new[] { 48, 55, 59, 62, 64 }, 2.8, 0.34); // Cmaj9
        Contrabajo(b, 1.40, 36, 2.0, 1.0);                        // C2
        int[] melodia = { 74, 76, 79, 81, 83, 86, 88, 91, 95 };
        for (var i = 0; i < melodia.Length; i++) Vibrafono(b, 1.45 + i * 0.07, melodia[i], 1.2, 0.4);
        Campana(b, 2.1, 96, 0.3, 1.6);
        return b;
    }

    /// <summary>Arranque del juego: Cmaj7 de Rhodes que crece lentamente, con escobillas.</summary>
    private static float[] Arranque()
    {
        var b = Buffer(3.0);
        Escobillas(b, 0.0, 1.4, 0.10);
        foreach (var n in new[] { 48, 55, 59, 64, 67 }) Rhodes(b, 0.05, n, 1.7, 0.22, ataque: 0.45);
        Vibrafono(b, 0.9, 83, 1.0, 0.25);
        return b;
    }

    // ------------------------------------------------------------------ instrumentos

    private static double Hz(int midi) => 440.0 * Math.Pow(2, (midi - 69) / 12.0);

    private static float[] Buffer(double segundos) => new float[(int)(segundos * Frecuencia)];

    private static void Acorde(float[] b, double t0, int[] notas, double dur, double amp)
    {
        foreach (var n in notas) Rhodes(b, t0, n, dur, amp / Math.Sqrt(notas.Length) * 1.6);
    }

    /// <summary>Vibráfono: fundamental + parciales de barra (4× y ~9.8×) que se apagan rápido, con trémolo de motor.</summary>
    private static void Vibrafono(float[] b, double t0, int midi, double dur, double amp)
    {
        var f = Hz(midi);
        var tau = Math.Max(0.15, dur * 0.5);
        Pintar(b, t0, dur + tau * 5, (t, _) =>
        {
            var env = Math.Min(1, t / 0.003) * Math.Exp(-t / tau);
            var tremolo = 1 - 0.16 * (0.5 + 0.5 * Math.Sin(Dos_Pi * 5.3 * t));
            var s = Math.Sin(Dos_Pi * f * t)
                  + 0.22 * Math.Exp(-t / 0.07) * Math.Sin(Dos_Pi * 4.0 * f * t)
                  + 0.06 * Math.Exp(-t / 0.018) * Math.Sin(Dos_Pi * 9.8 * f * t);
            return amp * env * tremolo * s;
        });
    }

    /// <summary>Piano eléctrico tipo Rhodes por FM: «ladrido» al atacar que se suaviza, leve chorus.</summary>
    private static void Rhodes(float[] b, double t0, int midi, double dur, double amp, double ataque = 0.004)
    {
        var f = Hz(midi);
        const double soltar = 0.25;
        Pintar(b, t0, dur + soltar * 5, (t, _) =>
        {
            var env = Math.Min(1, t / ataque) * Math.Exp(-t / 1.4);
            if (t > dur) env *= Math.Exp(-(t - dur) / soltar);
            var indice = 1.3 * Math.Exp(-t / 0.25) + 0.12;
            var s = Math.Sin(Dos_Pi * f * t + indice * Math.Sin(Dos_Pi * f * t))
                  + 0.5 * Math.Sin(Dos_Pi * f * 1.0035 * t + indice * Math.Sin(Dos_Pi * f * 1.0035 * t));
            return amp * env * s * 0.66;
        });
    }

    /// <summary>Contrabajo pizzicato: tono grave redondo, armónicos que caen rápido y un pellizco al inicio.</summary>
    private static void Contrabajo(float[] b, double t0, int midi, double dur, double amp)
    {
        var f = Hz(midi);
        var rnd = new Random(midi);
        Pintar(b, t0, dur + 0.5, (t, _) =>
        {
            var env = Math.Min(1, t / 0.006) * Math.Exp(-t / 0.55);
            if (t > dur) env *= Math.Exp(-(t - dur) / 0.07);
            var desafinado = f * (1 + 0.012 * Math.Exp(-t / 0.03)); // la cuerda baja un pelo al pulsarla
            var s = Math.Sin(Dos_Pi * desafinado * t)
                  + 0.55 * Math.Exp(-t / 0.15) * Math.Sin(Dos_Pi * 2 * desafinado * t)
                  + 0.25 * Math.Exp(-t / 0.07) * Math.Sin(Dos_Pi * 3 * desafinado * t)
                  + 0.15 * Math.Exp(-t / 0.004) * (rnd.NextDouble() * 2 - 1);
            return amp * env * s * 0.8;
        });
    }

    /// <summary>Campana/celesta: parciales inarmónicos con caídas distintas.</summary>
    private static void Campana(float[] b, double t0, int midi, double amp, double tau)
    {
        var f = Hz(midi);
        double[] razones = { 1.0, 2.0, 2.76, 5.4, 8.93 };
        double[] amps = { 1.0, 0.35, 0.3, 0.14, 0.06 };
        double[] caidas = { 1.0, 0.7, 0.5, 0.28, 0.16 };
        Pintar(b, t0, tau * 6, (t, _) =>
        {
            double s = 0;
            for (var k = 0; k < razones.Length; k++)
                s += amps[k] * Math.Exp(-t / (tau * caidas[k])) * Math.Sin(Dos_Pi * f * razones[k] * t);
            return amp * Math.Min(1, t / 0.002) * s * 0.6;
        });
    }

    /// <summary>Escobillas sobre caja: ruido filtrado que crece y se apaga.</summary>
    private static void Escobillas(float[] b, double t0, double dur, double amp)
    {
        var rnd = new Random(3);
        double lp = 0;
        Pintar(b, t0, dur, (t, _) =>
        {
            lp += 0.18 * ((rnd.NextDouble() * 2 - 1) - lp);
            var env = Math.Sin(Math.PI * Math.Min(1, t / dur));
            return amp * env * env * lp * 2.2;
        });
    }

    /// <summary>Suma una voz al buffer a partir de <paramref name="t0"/>, recortando si no cabe.</summary>
    private static void Pintar(float[] b, double t0, double dur, Func<double, int, double> voz)
    {
        var inicio = (int)(t0 * Frecuencia);
        var n = (int)(dur * Frecuencia);
        for (var i = 0; i < n && inicio + i < b.Length; i++)
            b[inicio + i] += (float)voz(i / (double)Frecuencia, i);
    }

    // ------------------------------------------------------------------ post-proceso

    /// <summary>Reverb de sala tipo Schroeder (4 peines con amortiguación + 2 pasa-todo).</summary>
    private static float[] Reverb(float[] seco, double mezcla)
    {
        var cola = (int)(1.2 * Frecuencia);
        var x = new float[seco.Length + cola];
        Array.Copy(seco, x, seco.Length);
        var humedo = new float[x.Length];
        int[] peines = { 1426, 1781, 1973, 2098 }; // ~32–48 ms, primos entre sí
        foreach (var d in peines)
        {
            var linea = new float[d];
            int p = 0; float filtro = 0;
            for (var i = 0; i < x.Length; i++)
            {
                var salida = linea[p];
                filtro = salida * 0.6f + filtro * 0.4f; // amortigua agudos: sala cálida
                linea[p] = x[i] + filtro * 0.8f;
                humedo[i] += salida * 0.25f;
                p = (p + 1) % d;
            }
        }
        foreach (var d in new[] { 225, 341 })
        {
            var linea = new float[d];
            int p = 0;
            for (var i = 0; i < humedo.Length; i++)
            {
                var retrasado = linea[p];
                var entrada = humedo[i];
                var y = -0.7f * entrada + retrasado;
                linea[p] = entrada + 0.7f * y;
                humedo[i] = y;
                p = (p + 1) % d;
            }
        }
        for (var i = 0; i < x.Length; i++) x[i] += (float)(humedo[i] * mezcla);
        return x;
    }

    /// <summary>Recorta el silencio final, suaviza el último tramo y normaliza a un pico común (−1 dBFS).</summary>
    private static short[] Finalizar(float[] b)
    {
        float pico = 0;
        foreach (var v in b) pico = Math.Max(pico, Math.Abs(v));
        if (pico < 1e-6f) return new short[1];
        var fin = b.Length;
        while (fin > 1 && Math.Abs(b[fin - 1]) < pico * 0.0008f) fin--;
        var ganancia = 0.89f / pico;
        var fundido = Math.Min(fin, Frecuencia / 50); // 20 ms
        var r = new short[fin];
        for (var i = 0; i < fin; i++)
        {
            var v = b[i] * ganancia;
            if (i >= fin - fundido) v *= (fin - i) / (float)fundido;
            r[i] = (short)(Math.Clamp(v, -1f, 1f) * short.MaxValue);
        }
        return r;
    }
}
