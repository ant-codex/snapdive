using Snapdive.Motor;
namespace Snapdive.Modelos;

/// <summary>Conta repetições de um movimento sem modelo. Acha a direção em que a imagem mais varia, segue a imagem nessa direção, e fecha uma repetição quando ela vai até o outro extremo e volta ao lado do começo.</summary>
sealed class Contador
{
    const int Lado = 20, Base = 120; const double BaseMs = 10000, JanelaMs = 6000, MinimoMs = 350, GuardaMs = 90000, Piso = 65, Giro = 0.75;
    readonly List<(long Ms, float[] V)> _f = []; float[]? _media, _eixo, _firme; double _amplo, _meio, _tipico; int _menos, _total, _fechadas; double[] _p = [];
    /// <summary>De quanto começa: a conta que já vinha de antes.</summary>
    public int Inicio { get; init; }
    public int Total => Inicio + _total;
    public bool Mexendo { get; private set; }
    internal string Conta => $"amplitude {_amplo:0}, fechou em {string.Join(" ", _quando.Select(q => $"{q / 1000.0:0.0}"))}"; List<long> _quando = [];

    /// <summary>A imagem em poucos quadradinhos cinza e borrados, sem o brilho e o contraste gerais: câmera que clareia não conta como movimento.</summary>
    public static float[] Olhar(Quadro q, Area? onde)
    {
        var r = q.Reduzir(onde, 160); double z = Math.Max(1, Math.Max(r.Largura, r.Altura) / (double)Lado); int w = Math.Max(1, (int)(r.Largura / z)), h = Math.Max(1, (int)(r.Altura / z)); var s = new float[w * h]; var n = new int[w * h];
        for (int y = 0; y < r.Altura; y++) for (int x = 0; x < r.Largura; x++) { int k = y * r.Passo + x * 4, c = Math.Min(h - 1, (int)(y / z)) * w + Math.Min(w - 1, (int)(x / z)); s[c] += (r.Bgra[k] + 2 * r.Bgra[k + 1] + r.Bgra[k + 2]) / 4f; n[c]++; }
        for (int i = 0; i < s.Length; i++) s[i] /= Math.Max(1, n[i]);
        // três passadas de borrão: um braço fino que anda mais que a própria largura continua "perto" de onde estava
        var b = s; float soma = 0;
        for (int passada = 0; passada < 3; passada++)
        {
            var c = new float[s.Length]; soma = 0;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float t = 0; int m = 0; for (int v = Math.Max(0, y - 1); v <= Math.Min(h - 1, y + 1); v++) for (int u = Math.Max(0, x - 1); u <= Math.Min(w - 1, x + 1); u++) { t += b[v * w + u]; m++; }
                soma += c[y * w + x] = t / m;
            }
            b = c;
        }
        soma /= b.Length; double var = 0; for (int i = 0; i < b.Length; i++) { b[i] -= soma; var += b[i] * b[i]; } float ganho = (float)(40 / Math.Max(4, Math.Sqrt(var / b.Length))); for (int i = 0; i < b.Length; i++) b[i] *= ganho; return b;
    }

    public void Ver(long ms, float[] v)
    {
        if (_f.Count > 0 && _f[0].V.Length != v.Length) return; _f.Add((ms, v)); if (_f.Count < 8 || _f.Count % 2 != 0) return;
        Mirar(); if (_eixo == null) return; if (ms - _f[0].Ms > GuardaMs) Fechar();
        int novo = _fechadas + Contar(); if (novo >= _total) { _total = novo; _menos = 0; } else if (++_menos >= 5) { _total = novo; _menos = 0; }      // só volta atrás se tiver certeza
    }

    /// <summary>O que já foi contado não muda mais. Segue daqui, a partir da última repetição fechada.</summary>
    void Fechar()
    {
        _meio = 0; _fechadas += Contar(); if (_meio > 0) _tipico = _meio; long fim = _f[^1].Ms, corte = Math.Max(_quando.Count > 0 ? _quando[^1] : 0, fim - (long)(_quando.Count > 0 ? GuardaMs / 2 : BaseMs)); _f.RemoveAll(x => x.Ms < corte);
    }

    /// <summary>A direção em que a imagem mais mudou nos últimos segundos. Parado, vale a de antes.</summary>
    void Mirar()
    {
        long fim = _f[^1].Ms; int de = _f.FindIndex(x => fim - x.Ms <= BaseMs), n = _f.Count - de, q = Math.Min(n, Base), d = _f[0].V.Length; var a = new float[q][]; for (int i = 0; i < q; i++) a[i] = _f[de + i * (n - 1) / Math.Max(1, q - 1)].V;
        var m = new float[d]; foreach (var v in a) for (int j = 0; j < d; j++) m[j] += v[j] / q;
        var e = new float[d]; if (_eixo != null) _eixo.CopyTo(e, 0); else { int longe = 0; double maior = -1; for (int i = 0; i < q; i++) { double s = 0; for (int j = 0; j < d; j++) { double t = a[i][j] - m[j]; s += t * t; } if (s > maior) (maior, longe) = (s, i); } for (int j = 0; j < d; j++) e[j] = a[longe][j] - m[j]; }
        double forca = 0;
        for (int volta = 0; volta < 12; volta++)
        {
            var g = new double[d]; forca = 0; foreach (var v in a) { double p = 0; for (int j = 0; j < d; j++) p += (v[j] - m[j]) * e[j]; for (int j = 0; j < d; j++) g[j] += p * (v[j] - m[j]); }
            double t = Math.Sqrt(g.Sum(x => x * x)); if (t < 1e-6) return; for (int j = 0; j < d; j++) e[j] = (float)(g[j] / t); forca = t / q;
        }
        if (forca < Piso * Piso / 16) return;                                   // parado
        if (_eixo != null && _firme != null) { double c = 0; for (int j = 0; j < d; j++) c += e[j] * _firme[j]; if (Math.Abs(c) < Giro) { Fechar(); _firme = e; } }      // agora é outro movimento: quem chegou andando começou, ou quem fazia foi embora
        _firme ??= e; (_eixo, _media) = (e, m);
    }

    int Contar()
    {
        int n = _f.Count, d = _eixo!.Length; var p = _p = new double[n];
        var longe = new double[n];
        for (int i = 0; i < n; i++) { double s = 0, q = 0; var v = _f[i].V; for (int j = 0; j < d; j++) { double t = v[j] - _media![j]; s += t * _eixo[j]; q += t * t; } p[i] = s; longe[i] = Math.Sqrt(Math.Max(0, q - s * s)); }
        // quadro que não parece com o movimento (a pessoa chegando ou saindo) fica de fora
        double teto = Math.Max(Piso * 1.5, longe.Order().ElementAt(n / 2) * 3); bool Fora(int i) => longe[i] > teto;
        // extremos do movimento em volta de cada instante, porque a pessoa pode chegar mais perto ou mudar o ritmo
        int pula = 4; var lados = new List<(double Lo, double Hi)>(); int a = 0, b = 0;
        for (int i = 0; i < n; i += pula)
        {
            while (_f[i].Ms - _f[a].Ms > JanelaMs) a++; while (b < n && _f[b].Ms - _f[i].Ms <= JanelaMs) b++;
            int x0 = a; var o = p[a..b].Where((_, k) => !Fora(x0 + k)).ToArray(); if (o.Length < 4) { lados.Add((0, 0)); continue; } Array.Sort(o); int corte = o.Length / 40; lados.Add((o[corte], o[^(1 + corte)]));
        }
        var amplos = lados.Select(l => l.Hi - l.Lo).Order().ToArray(); var vivos = amplos.Where(x => x >= Piso).ToArray(); _amplo = vivos.Length > 0 ? vivos[vivos.Length / 2] : 0; double minimo = Math.Max(Piso, _amplo * 0.4);
        int ini = _f.FindLastIndex(x => _f[^1].Ms - x.Ms > 4000); if (ini < 0) ini = 0; var fim = p[ini..]; Mexendo = _f[^1].Ms - _f[0].Ms < 4000 || fim.Max() - fim.Min() > Math.Max(Piso, _amplo * 0.3);

        int lado = 0, casa = 0; long saiu = 0, chegou = 0; double pico = 0; var feitas = new List<(double Ms, double Amplo)>(); _quando = [];
        for (int i = 0; i < n; i++)
        {
            var (lo, hi) = lados[i / pula]; if (hi - lo < minimo || Fora(i)) continue; double f = (p[i] - lo) / (hi - lo); int novo = f < 0.35 ? -1 : f > 0.65 ? 1 : lado; if (novo == lado || novo == 0) continue; lado = novo;
            if (casa == 0) { casa = lado; chegou = _f[i].Ms; } else if (lado != casa) { saiu = chegou; pico = hi - lo; } else { double dur = _f[i].Ms - saiu; if (dur >= MinimoMs) _quando.Add(_f[i].Ms); if (dur >= MinimoMs) feitas.Add((_f[i].Ms - Math.Max(saiu, _f[i].Ms - 15000), pico)); chegou = _f[i].Ms; }
        }
        // ir embora e voltar também é um vai e vem, mas muito maior que o exercício
        if (_tipico > 0) feitas.RemoveAll(x => x.Amplo > _tipico * 1.8 || x.Amplo < _tipico * 0.4);
        if (feitas.Count < 3) return feitas.Count; double meio = _meio = feitas.Select(x => x.Amplo).Order().ElementAt(feitas.Count / 2); return feitas.Count(x => x.Amplo > meio * 0.45);
    }
}
