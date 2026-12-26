namespace Snapdive.Motor;

public readonly record struct Area(int X, int Y, int L, int A)
{
    public int D => X + L;
    public int B => Y + A;
    public bool Cruza(Area o, int folga = 0) => X < o.D + folga && o.X < D + folga && Y < o.B + folga && o.Y < B + folga;
    /// <summary>Distância entre as bordas das duas áreas. Zero se elas se tocam.</summary>
    public double Longe(Area o) { double x = Math.Max(0, Math.Max(o.X - D, X - o.D)), y = Math.Max(0, Math.Max(o.Y - B, Y - o.B)); return Math.Sqrt(x * x + y * y); }
}

/// <summary>Acha onde uma mensagem cabe sem tapar o que importa: perto do assunto e num pedaço liso da tela.</summary>
public static class Espaco
{
    const int Celula = 16, Passo = 4;

    /// <param name="assunto">Sobre o que é a mensagem. Fica descoberto.</param>
    /// <param name="ocupado">Pílula, desenhos e outras janelas nossas.</param>
    /// <param name="util">A tela sem a barra de tarefas.</param>
    public static Area Achar(Quadro q, int largura, int altura, Area assunto, IReadOnlyList<Area> ocupado, Area util)
    {
        var soma = Detalhes(q, out int cx, out int cy);
        // quanto detalhe (texto, ícones, bordas) existe debaixo da área, de 0 a 1
        double Cheio(Area a)
        {
            int x0 = Math.Clamp(a.X / Celula, 0, cx), x1 = Math.Clamp((a.D + Celula - 1) / Celula, 0, cx), y0 = Math.Clamp(a.Y / Celula, 0, cy), y1 = Math.Clamp((a.B + Celula - 1) / Celula, 0, cy);
            double n = Math.Max(1, (x1 - x0) * (y1 - y0)); return (soma[y1, x1] - soma[y0, x1] - soma[y1, x0] + soma[y0, x0]) / n;
        }
        const int margem = 14, perto = 18; double diagonal = Math.Sqrt((double)util.L * util.L + (double)util.A * util.A);
        Area melhor = new(util.X + margem, util.Y + margem, largura, altura); double menor = double.MaxValue;
        void Provar(int x, int y)
        {
            var a = new Area(x, y, largura, altura); if (a.X < util.X + margem || a.Y < util.Y + margem || a.D > util.D - margem || a.B > util.B - margem) return;
            double longe = a.Longe(assunto), nota = Cheio(a) * 3 + Math.Max(0, longe - perto) / diagonal * 2.2;
            if (a.Cruza(assunto, perto - 4)) nota += 4;
            foreach (var o in ocupado) if (a.Cruza(o, 8)) nota += 6;
            if (nota < menor - 1e-9) (menor, melhor) = (nota, a);
        }
        int mx = assunto.X + assunto.L / 2 - largura / 2, my = assunto.Y + assunto.A / 2 - altura / 2;
        Provar(assunto.D + perto, my); Provar(assunto.X - perto - largura, my); Provar(mx, assunto.B + perto); Provar(mx, assunto.Y - perto - altura);      // encostado ao lado, se estiver livre
        for (int y = util.Y + margem; y <= util.B - altura - margem; y += Celula) for (int x = util.X + margem; x <= util.D - largura - margem; x += Celula) Provar(x, y);
        return melhor;
    }

    /// <summary>Como é a tela debaixo de uma área: luz média de 0 a 255 e quanto ela é confusa, de 0 a 1.</summary>
    public static (double Luz, double Confusa) Fundo(Quadro q, Area a)
    {
        int x0 = Math.Clamp(a.X, 0, q.Largura - 5), x1 = Math.Clamp(a.D, x0 + 1, q.Largura - 4), y0 = Math.Clamp(a.Y, 0, q.Altura - 5), y1 = Math.Clamp(a.B, y0 + 1, q.Altura - 4); var b = q.Bgra; double soma = 0, quad = 0; int n = 0, muda = 0;
        int Luz(int x, int y) { int i = y * q.Passo + x * 4; return (b[i] + b[i + 1] * 2 + b[i + 2]) >> 2; }
        for (int y = y0; y < y1; y += 3) for (int x = x0; x < x1; x += 3) { int l = Luz(x, y); soma += l; quad += l * l; n++; if (Math.Abs(l - Luz(x + 3, y)) + Math.Abs(l - Luz(x, y + 3)) > 30) muda++; }
        double m = soma / n; return (m, Math.Min(1, Math.Max(muda * 5.0 / n, Math.Sqrt(Math.Max(0, quad / n - m * m)) / 80)));
    }

    /// <summary>Soma acumulada, por célula, de quanto a imagem muda de um ponto para o vizinho.</summary>
    static double[,] Detalhes(Quadro q, out int cx, out int cy)
    {
        cx = q.Largura / Celula; cy = q.Altura / Celula; var s = new double[cy + 1, cx + 1]; var b = q.Bgra;
        int Luz(int x, int y) { int i = y * q.Passo + x * 4; return (b[i] + b[i + 1] * 2 + b[i + 2]) >> 2; }
        for (int j = 0; j < cy; j++)
        {
            double linha = 0;
            for (int i = 0; i < cx; i++)
            {
                int n = 0, total = 0;
                for (int y = j * Celula; y < (j + 1) * Celula - Passo; y += Passo) for (int x = i * Celula; x < (i + 1) * Celula - Passo; x += Passo)
                {
                    int l = Luz(x, y); total++; if (Math.Abs(l - Luz(x + Passo, y)) + Math.Abs(l - Luz(x, y + Passo)) > 24) n++;
                }
                linha += Math.Min(1, n * 2.5 / total); s[j + 1, i + 1] = s[j, i + 1] + linha;
            }
        }
        return s;
    }
}
