using System.Windows;
using System.Windows.Media;
using Snapdive.Motor;
namespace Snapdive.Interface;

/// <summary>Curvas de verdade a partir do atributo "d" do SVG (M, L, H, V, C, S, Q, T, A, Z).</summary>
public static class Curvas
{
    const int MaxTexto = 6000, MaxPartes = 60, MaxPontos = 6000;

    /// <summary>Lê o caminho em pixels da imagem e devolve em pixels da tela.</summary>
    public static Geometry Ler(string d, double escalaX, double escalaY)
    {
        if (d.Length is 0 or > MaxTexto) throw new ArgumentException("\"caminho\" vazio ou longo demais.");
        PathGeometry g;
        try { g = PathGeometry.CreateFromGeometry(Geometry.Parse(d.Trim())); }
        catch (Exception e) when (e is FormatException or InvalidOperationException or ArgumentException or OverflowException) { throw new ArgumentException("\"caminho\" não é um caminho SVG válido."); }
        if (g.Figures.Count is 0 or > MaxPartes || g.Bounds.IsEmpty || !double.IsFinite(g.Bounds.Width + g.Bounds.Height + g.Bounds.X + g.Bounds.Y)) throw new ArgumentException("\"caminho\" não desenha nada ou tem partes demais.");
        g.Transform = new ScaleTransform(escalaX, escalaY); g.Freeze(); return g;
    }

    /// <summary>Cada parte do caminho como uma linha de pontos bem juntos.</summary>
    internal static IEnumerable<List<Point>> Partes(Geometry g, double tolerancia)
    {
        foreach (var f in g.GetFlattenedPathGeometry(tolerancia, ToleranceType.Absolute).Figures)
        {
            var l = new List<Point> { f.StartPoint };
            foreach (var s in f.Segments) if (s is PolyLineSegment p) l.AddRange(p.Points); else if (s is LineSegment r) l.Add(r.Point);
            if (f.IsClosed && l[^1] != l[0]) l.Add(l[0]);
            if (l.Count > 1) yield return l;
        }
    }

    public static double Comprimento(Geometry g) => Partes(g, 1).Sum(l => l.Zip(l.Skip(1), (a, b) => (b - a).Length).Sum());

    /// <summary>Os traços que o mouse faz para desenhar isto num programa: um por parte.</summary>
    public static List<Acao> Tracos(Geometry g, int w, int h)
    {
        var tudo = new List<Acao>(); int n = 0;
        foreach (var l in Partes(g, 0.35))
        {
            var pts = new List<Pt>();
            foreach (var p in l)
            {
                if (p.X < -0.5 || p.Y < -0.5 || p.X > w || p.Y > h) throw new ArgumentException($"O caminho sai da tela em {p.X:0},{p.Y:0}.");
                var q = new Pt(Math.Clamp((int)Math.Round(p.X), 0, w - 1), Math.Clamp((int)Math.Round(p.Y), 0, h - 1)); if (pts.Count == 0 || pts[^1] != q) pts.Add(q);
            }
            if (pts.Count == 1) pts.Add(pts[0]);
            n += pts.Count; tudo.Add(new Traco(pts));
        }
        return tudo.Count > 0 && n <= MaxPontos ? tudo : throw new ArgumentException("\"caminho\" vazio ou longo demais.");
    }
}
