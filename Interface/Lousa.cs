using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Snapdive.Motor;
using static Snapdive.Motor.Win32;
namespace Snapdive.Interface;

/// <summary>Coordenadas em pixels da tela principal, as mesmas da captura.</summary>
public abstract record Desenho;
public sealed record Circulo(Pt Centro, int RaioX, int RaioY) : Desenho;
public sealed record Seta(Pt De, Pt Para) : Desenho;
public sealed record Rabisco(IReadOnlyList<Pt> Pontos) : Desenho;
/// <summary>Desenho livre, com curvas, já em pixels da tela. Com fundo, vira uma forma pintada.</summary>
public sealed record Caminho(Geometry Forma, Color? Fundo = null, double Grossura = 3.5) : Desenho;
public sealed record Destaque(Pt Canto, Pt Oposto) : Desenho;
public sealed record Nota(Pt Em, string Texto) : Desenho;

/// <summary>Desenha por cima de tudo sem atrapalhar os cliques. Passar o mouse num desenho mostra o botão de apagar.</summary>
public sealed class Lousa : JanelaFlutuante
{
    sealed record Item(FrameworkElement Visual, Geometry? Linha, Action<Color> Pintar);
    readonly Canvas _area = new(); readonly Lapis _lapis = new();
    readonly Dictionary<int, Item> _itens = [];
    readonly DispatcherTimer _ronda = new() { Interval = TimeSpan.FromMilliseconds(60) };
    int _proximo;

    public Borracha Borracha { get; } = new();
    /// <summary>Enquanto o agente trabalha, o botão de apagar não aparece no caminho dele.</summary>
    public Func<bool> Livre { get; init; } = () => true;
    public IReadOnlyCollection<int> Ids => _itens.Keys;

    public Lousa() : base(true)
    {
        Title = "Snapdive · desenhos"; Content = new Grid { Children = { _area, new Canvas { Children = { _lapis } } } };
        _ronda.Tick += (_, _) => Rondar();
        Borracha.Apagar += Apagar;
    }

    Point Dip(Pt p) => new(p.X / Escala, p.Y / Escala);

    public int Desenhar(Desenho d, Color? cor = null)
    {
        int id = ++_proximo;
        var c = cor ?? Tema.Azul;
        var item = d switch
        {
            Nota n => FazerNota(n, c, id),
            Caminho m => Pintura(m, c),
            Destaque q => Traco(Moldura(Dip(q.Canto), Dip(q.Oposto)), c),
            Circulo o => Traco(Volta(Dip(o.Centro), o.RaioX / Escala, o.RaioY / Escala, id), c),
            Seta s => Traco(Flecha(Dip(s.De), Dip(s.Para)), c),
            Rabisco z when z.Pontos.Count > 1 => Traco([.. z.Pontos.Select(Dip)], c),
            _ => throw new ArgumentException("Desenho vazio ou desconhecido."),
        };
        Terminar(); _itens[id] = item; _area.Children.Add(item.Visual); Interlocked.Exchange(ref _quantos, _itens.Count);
        if (!IsVisible) { Colocar(0, 0, GetSystemMetrics(0), GetSystemMetrics(1)); Show(); Colocar(0, 0, GetSystemMetrics(0), GetSystemMetrics(1)); }
        _ronda.Start(); if (_novo is { } r) { _novo = null; Riscar(r); }      // o lápis anda mesmo com as animações do Windows desligadas: ver desenhar é o pedido, não enfeite
        return id;
    }

    public bool Recolorir(int id, Color c) { if (!_itens.TryGetValue(id, out var i)) return false; i.Pintar(c); return true; }

    public void Apagar(int id)
    {
        if (!_itens.Remove(id, out var i)) return;
        if (_risco?.Dono == i.Visual) { _risco = null; Guardar(); }
        _area.Children.Remove(i.Visual); Interlocked.Exchange(ref _quantos, _itens.Count);
        if (Borracha.Alvo == id) Borracha.Sumir();
        if (_itens.Count == 0) { _ronda.Stop(); Hide(); }
    }

    public void Limpar() { _gastoMs = 0; foreach (var id in _itens.Keys.ToArray()) Apagar(id); }

    int _quantos;
    /// <summary>Há desenho na tela. Pode ser lido de qualquer thread.</summary>
    internal bool Vazia => Volatile.Read(ref _quantos) == 0;

    /// <summary>Os desenhos como imagem do tamanho da tela, para o cérebro conferir o que fez: as capturas não os mostram.</summary>
    internal byte[] Foto(int largura, int altura)
    {
        Terminar(); _area.UpdateLayout(); var r = new RenderTargetBitmap(largura, altura, 96 * Escala, 96 * Escala, PixelFormats.Pbgra32); r.Render(_area);
        var b = new byte[largura * altura * 4]; r.CopyPixels(b, largura * 4, 0); return b;
    }

    /// <summary>A área de cada desenho, em pixels.</summary>
    internal IEnumerable<Area> Areas()
    {
        double e = Escala;
        foreach (var i in _itens.Values) { var r = i.Linha != null ? i.Linha.GetRenderBounds(new Pen(Brushes.Black, 6)) : new Rect(Canvas.GetLeft(i.Visual), Canvas.GetTop(i.Visual), i.Visual.DesiredSize.Width, i.Visual.DesiredSize.Height); if (!r.IsEmpty) yield return new((int)(r.X * e), (int)(r.Y * e), (int)(r.Width * e), (int)(r.Height * e)); }
    }

    // ---------- o lápis ----------

    /// <summary>Uma parte sendo riscada: as linhas crescem juntas (o contorno claro e a cor), e a tinta só entra no fim.</summary>
    sealed record Risco(FrameworkElement Dono, Path[] Linhas, Geometry Inteira, List<List<Point>> Partes, double Total, int Ms, Path? Tinta)
    {
        public long Inicio;
        /// <summary>Deixa riscado até aqui e diz onde está a ponta.</summary>
        public Point Ate(double feito)
        {
            var g = new StreamGeometry(); var ponta = Partes[0][0];
            using (var c = g.Open())
                foreach (var l in Partes)
                {
                    if (feito <= 0) break;
                    var p = new List<Point>(); ponta = l[0];
                    for (int i = 1; i < l.Count && feito > 0; i++) { var v = l[i] - l[i - 1]; double n = v.Length; ponta = n <= feito || n == 0 ? l[i] : l[i - 1] + v * (feito / n); p.Add(ponta); feito -= n; }
                    c.BeginFigure(l[0], false, false); c.PolyLineTo(p, true, true);
                }
            g.Freeze(); foreach (var x in Linhas) x.Data = g;
            return ponta;
        }
        public void Acabar() { foreach (var x in Linhas) x.Data = Inteira; if (Tinta != null) { Tinta.OpacityMask = null; Tinta.Opacity = 1; } }
    }
    const double PxPorMs = 0.75; const int MaxParteMs = 2200, OrcamentoMs = 8500, PintarMs = 260;
    Risco? _risco, _novo; double _gastoMs; long _ultimoRisco;

    /// <summary>Quanto falta, em milissegundos, para o lápis acabar a linha que está fazendo.</summary>
    internal int Falta => _risco is { } r ? Math.Max(0, r.Ms - (int)(Environment.TickCount64 - r.Inicio)) : 0;
    internal bool Riscando => _risco != null;
    internal Point Ponta => new(Canvas.GetLeft(_lapis), Canvas.GetTop(_lapis));

    /// <summary>O tempo de uma parte: o de uma mão calma. Num desenho com muitas partes cada uma usa no máximo um quarto do que resta, para o todo ficar em uns dez segundos.</summary>
    int Tempo(double total)
    {
        if (Environment.TickCount64 - _ultimoRisco > 8000) _gastoMs = 0;
        double ms = Math.Max(90, Math.Min(Math.Min(180 + total / PxPorMs, MaxParteMs), (OrcamentoMs - _gastoMs) / 4)); _gastoMs += ms; return (int)ms;
    }

    void Riscar(Risco r)
    {
        _risco = r; r.Inicio = Environment.TickCount64; _ultimoRisco = r.Inicio + r.Ms;
        CompositionTarget.Rendering -= Quadro; CompositionTarget.Rendering += Quadro; _lapis.Ir(r.Ate(0)); _lapis.Visibility = Visibility.Visible;
    }

    void Quadro(object? quem, EventArgs e)
    {
        if (_risco is not { } r) { if (Environment.TickCount64 - _ultimoRisco > 450) Guardar(); return; }      // fica na mão um instante: a próxima parte já vem
        double t = Math.Min(1, (Environment.TickCount64 - r.Inicio) / (double)r.Ms);
        _lapis.Ir(r.Ate(r.Total * (0.55 * t + 0.45 * t * t * (3 - 2 * t))));
        if (t < 1) return;
        r.Acabar(); _risco = null; if (r.Tinta != null) Pintar(r.Tinta);
    }

    /// <summary>A tinta entra varrendo a forma, depois que o contorno fechou.</summary>
    static void Pintar(Path tinta)
    {
        var a = new GradientStop(Colors.Black, 0); var b = new GradientStop(Colors.Transparent, 0.001); tinta.OpacityMask = new LinearGradientBrush([a, b], new(0, 0), new(1, 1));
        var passa = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(PintarMs)); passa.Completed += (_, _) => tinta.OpacityMask = null;
        a.BeginAnimation(GradientStop.OffsetProperty, new DoubleAnimation(-0.25, 1, TimeSpan.FromMilliseconds(PintarMs))); b.BeginAnimation(GradientStop.OffsetProperty, passa);
    }

    /// <summary>Completa na hora o que estiver sendo riscado.</summary>
    void Terminar() { if (_risco is { } r) { r.Acabar(); _risco = null; } }
    /// <summary>Você mandou parar: o traço fica onde estava e o lápis sai da tela.</summary>
    internal void Largar() { _risco = null; Guardar(); }
    void Guardar() { CompositionTarget.Rendering -= Quadro; _lapis.Visibility = Visibility.Collapsed; }

    static Path Linha(Geometry g, double grossura, Color k) => new() { Data = g, Stroke = Tema.Pincel(k), StrokeThickness = grossura, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };

    Item Pintura(Caminho m, Color cor)
    {
        var g = m.Forma.Clone(); g.Transform = new ScaleTransform(1 / Escala, 1 / Escala); g.Freeze();
        double w = Math.Clamp(m.Grossura / Escala, 1, 30); var partes = Curvas.Partes(g, 0.4).ToList(); double total = Curvas.Comprimento(g);
        var frente = Linha(g, w, cor); var tudo = new Canvas(); Path? tinta = null, halo = null;
        if (m.Fundo is { } f) tudo.Children.Add(tinta = new Path { Data = g, Fill = Tema.Pincel(f), Opacity = 1, OpacityMask = Brushes.Transparent });
        else { halo = Linha(g, w + 2.5, Colors.White); halo.Opacity = 0.75; tudo.Children.Add(halo); }
        tudo.Children.Add(frente);
        if (partes.Count > 0) _novo = new(tudo, halo != null ? [halo, frente] : [frente], g, partes, total, Tempo(total), tinta); else if (tinta != null) tinta.OpacityMask = null;
        return new(tudo, g, k => frente.Stroke = Tema.Pincel(k));
    }

    /// <summary>Círculo, seta, rabisco e moldura: gesto curto de quem aponta algo.</summary>
    Item Traco(IReadOnlyList<Point> pts, Color cor)
    {
        var g = new StreamGeometry();
        using (var c = g.Open()) { c.BeginFigure(pts[0], false, false); c.PolyLineTo([.. pts.Skip(1)], true, true); }
        g.Freeze(); double total = pts.Zip(pts.Skip(1), (a, b) => (b - a).Length).Sum();
        Path fundo = Linha(g, 6.5, Colors.White), frente = Linha(g, 3.5, cor); fundo.Opacity = 0.9;
        var tudo = new Canvas { Children = { fundo, frente } };
        _novo = new(tudo, [fundo, frente], g, [[.. pts]], total, (int)Math.Clamp(total / 1.4, 260, 800), null);
        return new(tudo, g, k => frente.Stroke = Tema.Pincel(k));
    }

    /// <summary>Uma nota some sozinha: fica o triplo do tempo de leitura de uma fala, porque vem junto de uma explicação.</summary>
    async void Vencer(int id, string texto) { await Task.Delay(TimeSpan.FromSeconds(Balao.Segundos(texto) * 3)); while (Borracha.Alvo == id) await Task.Delay(500); Apagar(id); }

    Item FazerNota(Nota n, Color cor, int id)
    {
        var ponto = new Ellipse { Width = 8, Height = 8, Fill = Tema.Pincel(cor), Margin = new(14, 13, 0, 0), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(ponto, Dock.Left);
        var papel = new Border
        {
            Background = Tema.Pincel(Tema.Fundo), BorderBrush = Tema.Pincel(Tema.Borda), BorderThickness = new(1), CornerRadius = new(Tema.Raio), MaxWidth = 340,
            Child = new DockPanel { Children = { ponto, new TextBlock { Text = n.Texto, FontSize = 14, Foreground = Tema.Pincel(Tema.Texto), TextWrapping = TextWrapping.Wrap, Margin = new(9, 8, 16, 9) } } },
        };
        papel.Measure(new(340, 700));
        var p = Dip(n.Em); var s = papel.DesiredSize;
        Canvas.SetLeft(papel, Math.Clamp(p.X, 4, Math.Max(4, GetSystemMetrics(0) / Escala - s.Width - 4)));
        Canvas.SetTop(papel, Math.Clamp(p.Y, 4, Math.Max(4, GetSystemMetrics(1) / Escala - s.Height - 4)));
        Vencer(id, n.Texto);
        if (Tema.Animar) papel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        return new(papel, null, k => ponto.Fill = Tema.Pincel(k));
    }

    static List<Point> Volta(Point c, double rx, double ry, int semente)
    {
        var l = new List<Point>(); double fase = semente * 1.7;
        for (int i = 0; i <= 72; i++)
        {
            double t = i / 72.0, a = -1.9 + t * 6.75, r = 1 + 0.022 * Math.Sin(2 * a + fase) + 0.11 * (t - 0.5);
            l.Add(new(c.X + rx * r * Math.Cos(a), c.Y + ry * r * Math.Sin(a)));
        }
        return l;
    }

    static List<Point> Flecha(Point a, Point b)
    {
        var v = b - a; double n = Math.Max(v.Length, 1); var u = v / n; var lado = new Vector(-u.Y, u.X);
        var l = new List<Point>(); double arco = Math.Min(n * 0.09, 26), ponta = Math.Clamp(n * 0.2, 12, 24);
        for (int i = 0; i <= 24; i++) { double t = i / 24.0; l.Add(a + v * t + lado * (arco * Math.Sin(Math.PI * t))); }
        l[^1] = b;
        var dir = b - l[^4]; dir.Normalize(); var l2 = new Vector(-dir.Y, dir.X);
        l.Add(b - dir * ponta + l2 * ponta * 0.6); l.Add(b); l.Add(b - dir * ponta - l2 * ponta * 0.6);
        return l;
    }

    static List<Point> Moldura(Point a, Point b)
    {
        double e = Math.Min(a.X, b.X), d = Math.Max(a.X, b.X), t = Math.Min(a.Y, b.Y), f = Math.Max(a.Y, b.Y);
        return [new(e, t), new(d + 2, t - 1), new(d, f), new(e - 1, f + 2), new(e, t - 3)];
    }

    void Rondar()
    {
        GetCursorPos(out var m);
        var p = Dip(new(m.X, m.Y));
        if (!Livre()) { Borracha.Sumir(); return; }
        if (Borracha.Alvo != 0 && Borracha.Perto(m)) return;
        var caneta = new Pen(Brushes.Black, 22);
        foreach (var (id, i) in _itens.Reverse())
        {
            bool em = i.Linha != null ? i.Linha.StrokeContains(caneta, p) || i.Visual is Canvas { Children: [Path { Fill: not null }, ..] } && i.Linha.FillContains(p) : new Rect(Canvas.GetLeft(i.Visual), Canvas.GetTop(i.Visual), i.Visual.ActualWidth, i.Visual.ActualHeight).Contains(p);
            if (!em) continue;
            if (Borracha.Alvo != id) Borracha.Surgir(id, m);
            return;
        }
        Borracha.Sumir();
    }
}

public sealed class Borracha : JanelaFlutuante
{
    public int Alvo { get; private set; }
    public event Action<int>? Apagar;

    public Borracha() : base(false)
    {
        Title = "Snapdive · apagar"; Width = Height = 32;
        var x = new Path { Data = Geometry.Parse("M0,0 L8,8 M8,0 L0,8"), Stroke = Tema.Pincel(Tema.Texto), StrokeThickness = 1.7, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        var b = new Border { Background = Tema.Pincel(Tema.Fundo), BorderBrush = Tema.Pincel(Tema.Borda), BorderThickness = new(1), CornerRadius = new(13), Margin = new(3), Child = x, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = Tr("Apagar este desenho") };
        AutomationProperties.SetName(b, Tr("Apagar este desenho"));
        b.MouseLeftButtonUp += (_, _) => { int id = Alvo; if (id != 0) Apagar?.Invoke(id); };
        Content = b;
    }

    internal void Surgir(int id, Ponto m)
    {
        Alvo = id; int t = (int)(32 * Escala);
        Colocar(Math.Clamp(m.X + 12, 0, GetSystemMetrics(0) - t), Math.Clamp(m.Y - t - 6, 0, GetSystemMetrics(1) - t));
        Show();
    }

    public void Sumir() { if (Alvo == 0) return; Alvo = 0; Hide(); }
    internal bool Perto(Ponto m) { GetWindowRect(Alca, out var r); return m.X > r.E - 26 && m.X < r.D + 26 && m.Y > r.T - 26 && m.Y < r.B + 26; }
}

/// <summary>O lápis que anda na ponta do traço. A ponta fica em 0,0.</summary>
sealed class Lapis : Canvas
{
    readonly RotateTransform _giro = new(38);
    public Lapis()
    {
        Visibility = Visibility.Collapsed; IsHitTestVisible = false; RenderTransform = _giro;
        void Parte(string d, Brush cor) => Children.Add(new Path { Data = Geometry.Parse(d), Fill = cor });
        var corpo = new LinearGradientBrush([new(Color.FromRgb(168, 142, 255), 0), new(Color.FromRgb(168, 142, 255), 0.33), new(Color.FromRgb(122, 86, 255), 0.33), new(Color.FromRgb(122, 86, 255), 0.67), new(Color.FromRgb(84, 48, 214), 0.67), new(Color.FromRgb(84, 48, 214), 1)], 0); corpo.Freeze();
        Children.Add(new Path { Data = Geometry.Parse("M0,0 L-5.5,-14 L-5.5,-46 Q-5.5,-50 -1.5,-50 L1.5,-50 Q5.5,-50 5.5,-46 L5.5,-14 Z"), Stroke = Brushes.White, StrokeThickness = 3, StrokeLineJoin = PenLineJoin.Round, Opacity = 0.9 });
        Parte("M0,0 L-5.5,-14 L5.5,-14 Z", Tema.Pincel(Color.FromRgb(243, 212, 164))); Parte("M0,0 L-2,-5 L2,-5 Z", Tema.Pincel(Color.FromRgb(44, 44, 46)));
        Parte("M-5.5,-14 L-5.5,-39 L5.5,-39 L5.5,-14 Z", corpo); Parte("M-5.5,-39 L-5.5,-43 L5.5,-43 L5.5,-39 Z", Tema.Pincel(Color.FromRgb(201, 201, 208)));
        Parte("M-5.5,-43 L-5.5,-46 Q-5.5,-50 -1.5,-50 L1.5,-50 Q5.5,-50 5.5,-46 L5.5,-43 Z", Tema.Pincel(Color.FromRgb(255, 143, 177)));
    }

    /// <summary>Leva a ponta até ali. A mão balança um pouco.</summary>
    public void Ir(Point p) { SetLeft(this, p.X); SetTop(this, p.Y); _giro.Angle = 38 + 5 * Math.Sin(Environment.TickCount64 / 95.0); }
}
