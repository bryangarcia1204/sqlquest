// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// © 2026 Florat Estudios · Brayan Garcias — https://byg-dev.vercel.app/
using System;
using System.Collections.Generic;

namespace SQLQuest.ViewModels;

/// <summary>Convierte Markdown sencillo en líneas con formato (clases, apuntes, ayuda).</summary>
public static class MarkdownLineas
{
    public static List<GuideDocumentLineViewModel> Renderizar(string md)
    {
        var res = new List<GuideDocumentLineViewModel>();
        var enCodigo = false;
        foreach (var raw in (md ?? "").Replace("\r", "").Split('\n'))
        {
            var linea = raw.TrimEnd();
            if (linea.TrimStart().StartsWith("```", StringComparison.Ordinal)) { enCodigo = !enCodigo; continue; }
            if (enCodigo) { res.Add(new GuideDocumentLineViewModel(linea.Length == 0 ? " " : linea, "#070C16", "#A7F3D0", 12, false, true)); continue; }
            if (string.IsNullOrWhiteSpace(linea)) continue;
            if (linea.StartsWith("### ", StringComparison.Ordinal)) res.Add(new GuideDocumentLineViewModel(linea[4..], "#0F1B2D", "#7DD3FC", 13.5, true, false));
            else if (linea.StartsWith("## ", StringComparison.Ordinal)) res.Add(new GuideDocumentLineViewModel(linea[3..], "#13233A", "#F8FAFC", 15, true, false));
            else if (linea.StartsWith("# ", StringComparison.Ordinal)) res.Add(new GuideDocumentLineViewModel(linea[2..], "#0E3A4A", "#FFFFFF", 17, true, false));
            else if (linea.TrimStart().StartsWith("- ", StringComparison.Ordinal) || linea.TrimStart().StartsWith("* ", StringComparison.Ordinal))
                res.Add(new GuideDocumentLineViewModel("•  " + Limpiar(linea.TrimStart()[2..]), "Transparent", "#DCE7F5", 12.5, false, false));
            else if (linea.StartsWith("|", StringComparison.Ordinal)) res.Add(new GuideDocumentLineViewModel(linea, "#0B1424", "#BFDBFE", 11, false, true));
            else if (linea.StartsWith("> ", StringComparison.Ordinal)) res.Add(new GuideDocumentLineViewModel("▌ " + Limpiar(linea[2..]), "#1A1630", "#C4B5FD", 12.5, false, false));
            else res.Add(new GuideDocumentLineViewModel(Limpiar(linea), "Transparent", "#CBD5E1", 12.5, false, false));
        }
        return res;
    }

    private static string Limpiar(string s) => s.Replace("**", string.Empty).Replace("`", "«", StringComparison.Ordinal).Replace("«", "", StringComparison.Ordinal);
}
