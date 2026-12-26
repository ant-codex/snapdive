using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
namespace Snapdive.Interface;

/// <summary>Como o texto se destaca do que está atrás dele: branco em fundo escuro, escuro em fundo claro, ou branco sobre uma placa quando o fundo é confuso.</summary>
public enum Tom { Claro, Escuro, Placa }

/// <summary>O texto do Snapdive na tela: solto, em negrito, sem balão.</summary>
static class Escrito
{
    static readonly Color Tinta = Color.FromRgb(24, 24, 27);
    static readonly Thickness Dentro = new(14, 8, 16, 10);

    /// <summary>Frase curta sai grande; texto longo, menor, para não tomar a tela.</summary>
    static double Tamanho(string t) => t.Length <= 70 ? 22 : t.Length <= 190 ? 18 : 15.5;
    public static (Border Papel, TextBlock Texto) Montar()
    {
        var t = new TextBlock { FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, MaxWidth = 430 };
        return (new Border { CornerRadius = new(15), Padding = Dentro, Child = t }, t);
    }
    public static void Escrever(TextBlock t, string texto) { t.Text = texto; t.FontSize = Tamanho(texto); t.LineHeight = Math.Round(t.FontSize * 1.34); }

    public static void Vestir(Border papel, TextBlock t, Tom tom)
    {
        papel.Background = tom == Tom.Placa ? Tema.Pincel(Tinta, 0.84) : Tema.Pincel(Color.FromArgb(1, 0, 0, 0));      // quase invisível, mas o mouse o encontra
        t.Foreground = Tema.Pincel(tom == Tom.Escuro ? Tinta : Colors.White);
        t.Effect = tom switch { Tom.Claro => new DropShadowEffect { BlurRadius = 7, ShadowDepth = 1, Direction = 270, Opacity = 0.8, Color = Colors.Black }, Tom.Escuro => new DropShadowEffect { BlurRadius = 6, ShadowDepth = 0, Opacity = 0.95, Color = Colors.White }, _ => null };
    }

    // ---------- letreiro ----------

    /// <summary>Uma linha do letreiro já em forma de contorno.</summary>
    public static List<Geometry> Linhas(string texto, double tamanho, bool mao, Point centro, double larguraMax, double alturaMax)
    {
        var fonte = new Typeface(new FontFamily(mao ? "Segoe Print, " + Letras : Letras), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        FormattedText F(string s) => new(s, Cultura, FlowDirection.LeftToRight, fonte, tamanho, Brushes.Black, 1);
        while (true)
        {
            var linhas = new List<string>();
            foreach (var bruta in texto.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                string atual = ""; bool letras = !bruta.Contains(' ') && Oriental(bruta);
                foreach (var p in letras ? StringInfo.GetTextElementEnumerator(bruta).Cada() : bruta.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var junta = atual.Length == 0 ? p : letras ? atual + p : atual + " " + p; if (atual.Length > 0 && F(junta).WidthIncludingTrailingWhitespace > larguraMax) { linhas.Add(atual); atual = p; } else atual = junta;
                }
                if (atual.Length > 0) linhas.Add(atual);
            }
            double alta = tamanho * (mao ? 1.5 : 1.16), total = alta * linhas.Count; var fs = linhas.Select(F).ToList();
            if (tamanho > 16 && (total > alturaMax || fs.Any(f => f.Width > larguraMax))) { tamanho *= 0.9; continue; }
            var l = new List<Geometry>();
            for (int i = 0; i < fs.Count; i++) { var g = fs[i].BuildGeometry(new(centro.X - fs[i].Width / 2, centro.Y - total / 2 + i * alta + (alta - fs[i].Height) / 2)); g.Freeze(); if (!g.Bounds.IsEmpty) l.Add(g); }
            return l.Count > 0 ? l : throw new ArgumentException("O texto não tem letras para escrever.");
        }
    }
    static IEnumerable<string> Cada(this TextElementEnumerator e) { while (e.MoveNext()) yield return e.GetTextElement(); }

    // ---------- contraste ----------

    static double Luz(Color c) { static double L(byte b) { double v = b / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); } return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B); }
    public static double Contraste(Color a, Color b) { double x = Luz(a), y = Luz(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
    public static Color Mistura(Color a, Color b, double quanto) => Color.FromRgb((byte)(a.R + (b.R - a.R) * quanto), (byte)(a.G + (b.G - a.G) * quanto), (byte)(a.B + (b.B - a.B) * quanto));
    /// <summary>A cor pedida, clareada ou escurecida só o que faltar para ler sobre o fundo.</summary>
    public static Color Legivel(Color cor, Color fundo) { var alvo = Luz(fundo) < 0.2 ? Colors.White : Color.FromRgb(20, 20, 22); for (double q = 0; q < 1; q += 0.1) if (Mistura(cor, alvo, q) is var c && Contraste(c, fundo) >= 4) return c; return alvo; }
}
