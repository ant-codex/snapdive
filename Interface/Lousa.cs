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
public abstract record Desenho
{
    /// <summary>A que desenho esta parte pertence, para corrigir um sem mexer nos outros.</summary>
    public string Nome { get; init; } = "";
}
public sealed record Circulo(Pt Centro, int RaioX, int RaioY) : Desenho;
public sealed record Seta(Pt De, Pt Para) : Desenho;
public sealed record Rabisco(IReadOnlyList<Pt> Pontos) : Desenho;
/// <summary>Desenho livre, com curvas, já em pixels da tela. Com fundo, vira uma forma pintada.</summary>
public sealed record Caminho(Geometry Forma, Color? Fundo = null, double Grossura = 3.5) : Desenho;
public sealed record Destaque(Pt Canto, Pt Oposto) : Desenho;
public sealed record Nota(Pt Em, string Texto, Tom Tom = Tom.Placa) : Desenho;
/// <summary>Texto grande escrito na tela, centrado num ponto.</summary>
/// <param name="Fundo">Cor da placa atrás. Sem ela, só aparece placa se o fundo da tela for confuso.</param>
/// <param name="Mao">Letra de mão em vez da reta.</param>
/// <param name="Enfeite">Sublinhado e brilhos em volta.</param>
public sealed record Letreiro(Pt Centro, string Texto, double Tamanho = 72, Color? Fundo = null, bool Mao = false, bool Enfeite = false, Tom Tom = Tom.Claro) : Desenho;

/// <summary>Desenha por cima de tudo sem atrapalhar os cliques. Passar o mouse num desenho mostra o botão de apagar.</summary>
public sealed class Lousa : JanelaFlutuante
{
    sealed class Item(FrameworkElement visual, Geometry? linha, Action<Color> pintar)
    {
        public FrameworkElement Visual => visual;
        readonly Geometry? _linha = linha;
        public Geometry? Linha { get; private set; } = linha;
        public Action<Color> Pintar => pintar;
        public string Nome = "", Escrita = ""; public Letreiro? Placa; public Color? Cor;
        Matrix _posto = Matrix.Identity;
        /// <summary>Move e muda o tamanho a partir de onde está. Fixar grava a posição nova.</summary>
        public void Por(Matrix m, bool fixar)
        {
            var t = _posto * m; visual.RenderTransform = new MatrixTransform(t); if (!fixar) return;
            _posto = t; if (Linha == null) return;
            var g = _linha!.Clone(); g.Transform = new MatrixTransform(_linha.Transform.Value * t); g.Freeze(); Linha = g;
        }
        public Rect Dip => Linha != null ? Linha.GetRenderBounds(new Pen(Brushes.Black, 6)) : visual.RenderTransform.TransformBounds(new Rect(Canvas.GetLeft(visual), Canvas.GetTop(visual), visual.DesiredSize.Width, visual.DesiredSize.Height));
    }
    readonly Canvas _area = new();
    readonly Dictionary<int, Item> _itens = [];
    readonly DispatcherTimer _ronda = new() { Interval = TimeSpan.FromMilliseconds(60) };
    int _proximo;

    public Borracha Borracha { get; } = new();
    /// <summary>Enquanto o agente trabalha, o botão de apagar não aparece no caminho dele.</summary>
    public Func<bool> Livre { get; init; } = () => true;
    /// <summary>Leva a setinha do mouse, em pixels da tela: é ela que risca.</summary>
    internal Action<Pt>? Levar { get; set; }
    public IReadOnlyCollection<int> Ids => _itens.Keys;

    public Lousa() : base(true)
    {
        Title = "Snapdive · desenhos"; Content = new Grid { Children = { _area } };
        _ronda.Tick += (_, _) => Rondar();
        Borracha.Apagar += Apagar;
    }

    Point Dip(Pt p) => new(p.X / Escala, p.Y / Escala);

    public int Desenhar(Desenho d, Color? cor = null)
    {
        int id = ++_proximo;
        var c = cor ?? Tema.Roxo;
        var item = d switch
        {
            Nota n => FazerNota(n, id),
            Letreiro t => FazerLetreiro(t, cor),
            Caminho m => Pintura(m, c),
            Destaque q => Traco(Moldura(Dip(q.Canto), Dip(q.Oposto)), c),
            Circulo o => Traco(Volta(Dip(o.Centro), o.RaioX / Escala, o.RaioY / Escala, id), c),
            Seta s => Traco(Flecha(Dip(s.De), Dip(s.Para)), c),
            Rabisco z when z.Pontos.Count > 1 => Traco([.. z.Pontos.Select(Dip)], c),
            _ => throw new ArgumentException("Desenho vazio ou desconhecido."),
        };
        if (d.Nome.Length > 0 && Numero((d as Letreiro)?.Texto ?? (d as Nota)?.Texto)) foreach (var v in _itens.Where(p => p.Value.Nome == Programas.Normal(d.Nome) && Numero(p.Value.Escrita)).Select(p => p.Key).ToArray()) Apagar(v);      // placar: o número novo toma o lugar do antigo
        item.Placa = d as Letreiro; item.Cor = cor; item.Escrita = (d as Letreiro)?.Texto ?? (d as Nota)?.Texto ?? ""; item.Nome = _recente = Programas.Normal(d.Nome); Terminar(); _itens[id] = item; _area.Children.Add(item.Visual); Interlocked.Exchange(ref _quantos, _itens.Count);
        if (!IsVisible) { Colocar(0, 0, GetSystemMetrics(0), GetSystemMetrics(1)); Show(); Colocar(0, 0, GetSystemMetrics(0), GetSystemMetrics(1)); }
        _ronda.Start(); if (_novo is { } r) { _novo = null; Riscar(r); }      // a seta anda mesmo com as animações do Windows desligadas: ver desenhar é o pedido, não enfeite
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
    /// <summary>Apaga só um desenho, com todas as partes dele.</summary>
    public void Limpar(string nome) { _gastoMs = 0; foreach (var id in Do(nome)) Apagar(id); }

    int[] Do(string nome)
    {
        var n = Programas.Normal(nome); var l = _itens.Where(p => p.Value.Nome == n).Select(p => p.Key).ToArray();
        return l.Length > 0 ? l : throw new ArgumentException($"Não há desenho chamado \"{nome}\". Na tela: {(_itens.Count == 0 ? "nenhum" : string.Join(", ", _itens.Values.Select(i => i.Nome.Length > 0 ? i.Nome : "sem nome").Distinct()))}.");
    }

    string _recente = "";
    /// <summary>O desenho em que ele mexeu por último, em pixels.</summary>
    internal Area? Recente => Lista() is { Count: > 0 } l ? l.Where(d => d.Nome == _recente).Select(d => (Area?)d.Px).FirstOrDefault() ?? l[^1].Px : null;

    static bool Numero(string? t) => t is { Length: > 0 and < 8 } && t.All(char.IsDigit);

    /// <summary>O mesmo letreiro, no lugar onde está agora, com outro número. Nulo se não há número com este nome.</summary>
    internal (Letreiro D, Color? Cor)? Placar(string nome, int n)
    {
        var a = Programas.Normal(nome); if (_itens.FirstOrDefault(p => p.Value.Nome == a && p.Value.Placa is { } l && l.Texto.Any(char.IsDigit)) is not { Value: { Placa: { } velho } i } par) return null;
        var texto = System.Text.RegularExpressions.Regex.Replace(velho.Texto, @"\d+", n.ToString()); if (texto == velho.Texto) return null; double e = Escala; var r = i.Dip; Apagar(par.Key); return (velho with { Texto = texto, Centro = new((int)((r.X + r.Width / 2) * e), (int)((r.Y + r.Height / 2) * e)) }, i.Cor);
    }

    /// <summary>O que está escrito na tela.</summary>
    internal List<string> Textos() => [.. _itens.Values.Where(i => i.Escrita.Length > 0).Select(i => i.Escrita)];

    /// <summary>Cada desenho pelo nome, com a área em pixels.</summary>
    internal List<(string Nome, Area Px)> Lista()
    {
        double e = Escala; Area Px(Rect r) => new((int)(r.X * e), (int)(r.Y * e), (int)(r.Width * e), (int)(r.Height * e));
        return [.. _itens.Values.GroupBy(i => i.Nome).Select(g => (g.Key, Px(g.Select(i => i.Dip).Aggregate(Rect.Union))))];
    }

    /// <summary>Muda um desenho de lugar, de tamanho ou de cor, sem refazer: a setinha pega no meio dele e arrasta.</summary>
    public void Ajustar(string nome, Pt? centro, double escala, Color? cor)
    {
        Terminar(); var l = Do(nome).Select(i => _itens[i]).ToList(); _recente = Programas.Normal(nome); if (cor is { } k) foreach (var i in l) i.Pintar(k);
        var b = l.Select(i => i.Dip).Aggregate(Rect.Union); Point de = new(b.X + b.Width / 2, b.Y + b.Height / 2), para = centro is { } p ? Dip(p) : de; if (centro == null && escala == 1) return;
        double w = GetSystemMetrics(0) / Escala, h = GetSystemMetrics(1) / Escala; escala = Math.Min(escala, Math.Min(w * 0.96 / b.Width, h * 0.96 / b.Height)); double mw = b.Width * escala / 2 + 4, mh = b.Height * escala / 2 + 4;
        para = new(Math.Clamp(para.X, Math.Min(mw, w / 2), Math.Max(w - mw, w / 2)), Math.Clamp(para.Y, Math.Min(mh, h / 2), Math.Max(h - mh, h / 2)));      // inteiro dentro da tela
        Point Por(double f, bool fixar) { var m = Matrix.Identity; double z = 1 + (escala - 1) * f; var onde = de + (para - de) * f; m.Translate(-de.X, -de.Y); m.Scale(z, z); m.Translate(onde.X, onde.Y); foreach (var i in l) i.Por(m, fixar); return onde; }
        Riscar(new(null, de, 1, (int)Math.Clamp(260 + (para - de).Length / 2.2, 320, 750), f => Por(f, false), () => Por(1, true)));
    }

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
        double e = Escala; foreach (var i in _itens.Values) if (i.Dip is { IsEmpty: false } r) yield return new((int)(r.X * e), (int)(r.Y * e), (int)(r.Width * e), (int)(r.Height * e));
    }

    // ---------- a seta que risca ----------

    /// <summary>Algo que a seta está fazendo aos poucos: uma linha que cresce, um texto que se revela, um desenho que muda de lugar.</summary>
    /// <param name="ate">Deixa feito até aqui, de 0 ao total, e diz onde está a ponta.</param>
    sealed class Risco(FrameworkElement? dono, Point comeco, double total, int ms, Func<double, Point> ate, Action acabar)
    {
        public FrameworkElement? Dono => dono;
        public Point Comeco => comeco;
        public double Total => total;
        public int Ms => ms;
        public Point Ate(double feito) => ate(feito);
        public void Acabar() => acabar();
        public Path? Tinta { get; init; }
        public long Inicio;
        /// <summary>De onde a seta sai e quanto leva até o começo da linha.</summary>
        public Point De; public int IdaMs;
    }

    /// <summary>As linhas crescem juntas (o contorno claro e a cor), e a tinta só entra no fim.</summary>
    static Risco Linhas(FrameworkElement dono, Path[] linhas, Geometry inteira, List<List<Point>> partes, double total, int ms, Path? tinta) => new(dono, partes[0][0], total, ms,
        f => { var g = Crescer(partes, f, out var ponta); foreach (var x in linhas) x.Data = g; return ponta; },
        () => { foreach (var x in linhas) x.Data = inteira; if (tinta != null) { tinta.OpacityMask = null; tinta.Opacity = 1; } }) { Tinta = tinta };

    static Geometry Crescer(List<List<Point>> partes, double feito, out Point ponta)
    {
        var g = new StreamGeometry(); ponta = partes[0][0];
        using (var c = g.Open())
            foreach (var l in partes)
            {
                if (feito <= 0) break;
                var p = new List<Point>(); ponta = l[0];
                for (int i = 1; i < l.Count && feito > 0; i++) { var v = l[i] - l[i - 1]; double n = v.Length; ponta = n <= feito || n == 0 ? l[i] : l[i - 1] + v * (feito / n); p.Add(ponta); feito -= n; }
                c.BeginFigure(l[0], false, false); c.PolyLineTo(p, true, true);
            }
        g.Freeze(); return g;
    }
    static double Comprido(IEnumerable<Point> l) => l.Zip(l.Skip(1), (a, b) => (b - a).Length).Sum();
    const double PxPorMs = 0.75; const int MaxParteMs = 2200, OrcamentoMs = 8500, PintarMs = 260;
    Risco? _risco, _novo; double _gastoMs; long _ultimoRisco;

    /// <summary>Quanto falta, em milissegundos, para a seta acabar a linha que está fazendo.</summary>
    internal int Falta => _risco is { } r ? Math.Max(0, r.IdaMs + r.Ms - (int)(Environment.TickCount64 - r.Inicio)) : 0;
    internal bool Riscando => _risco != null;
    /// <summary>Onde a seta está riscando.</summary>
    internal Point Ponta { get; private set; }
    void Ir(Point p) { Ponta = p; double e = Escala; Levar?.Invoke(new((int)Math.Round(p.X * e), (int)Math.Round(p.Y * e))); }

    /// <summary>O tempo de uma parte: o de uma mão calma. Num desenho com muitas partes cada uma usa no máximo um quarto do que resta, para o todo ficar em uns dez segundos.</summary>
    int Tempo(double total)
    {
        if (Environment.TickCount64 - _ultimoRisco > 8000) _gastoMs = 0;
        double ms = Math.Max(90, Math.Min(Math.Min(180 + total / PxPorMs, MaxParteMs), (OrcamentoMs - _gastoMs) / 4)); _gastoMs += ms; return (int)ms;
    }

    void Riscar(Risco r)
    {
        GetCursorPos(out var m); r.De = Dip(new(m.X, m.Y)); r.IdaMs = Levar == null ? 0 : (int)Math.Min((r.Comeco - r.De).Length / 4, Math.Min(220, r.Ms * 0.35));
        _risco = r; r.Inicio = Environment.TickCount64; _ultimoRisco = r.Inicio + r.IdaMs + r.Ms;
        CompositionTarget.Rendering -= Quadro; CompositionTarget.Rendering += Quadro; r.Ate(0);
    }

    void Quadro(object? quem, EventArgs e)
    {
        if (_risco is not { } r) { Guardar(); return; }
        double passou = Environment.TickCount64 - r.Inicio;
        if (passou < r.IdaMs) { double i = passou / r.IdaMs; Ir(r.De + (r.Comeco - r.De) * (i * i * (3 - 2 * i))); return; }
        double t = Math.Min(1, (passou - r.IdaMs) / r.Ms);
        Ir(r.Ate(r.Total * (0.55 * t + 0.45 * t * t * (3 - 2 * t))));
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
    /// <summary>Você mandou parar: o traço fica onde estava.</summary>
    internal void Largar() { _risco = null; Guardar(); }
    /// <summary>Termina na hora o que estiver em andamento.</summary>
    internal void Completar() => Terminar();
    void Guardar() => CompositionTarget.Rendering -= Quadro;

    static Path Linha(Geometry g, double grossura, Color k) => new() { Data = g, Stroke = Tema.Pincel(k), StrokeThickness = grossura, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };

    Item Pintura(Caminho m, Color cor)
    {
        var g = m.Forma.Clone(); g.Transform = new ScaleTransform(1 / Escala, 1 / Escala); g.Freeze();
        double w = Math.Clamp(m.Grossura / Escala, 1, 30); var partes = Curvas.Partes(g, 0.4).ToList(); double total = Curvas.Comprimento(g);
        var frente = Linha(g, w, cor); var tudo = new Canvas(); Path? tinta = null, halo = null;
        if (m.Fundo is { } f) tudo.Children.Add(tinta = new Path { Data = g, Fill = Tema.Pincel(f), Opacity = 1, OpacityMask = Brushes.Transparent });
        else { halo = Linha(g, w + 2.5, Colors.White); halo.Opacity = 0.75; tudo.Children.Add(halo); }
        tudo.Children.Add(frente);
        if (partes.Count > 0) _novo = Linhas(tudo, halo != null ? [halo, frente] : [frente], g, partes, total, Tempo(total), tinta); else if (tinta != null) tinta.OpacityMask = null;
        return new(tudo, g, k => frente.Stroke = Tema.Pincel(k));
    }

    /// <summary>Círculo, seta, rabisco e moldura: gesto curto de quem aponta algo.</summary>
    Item Traco(IReadOnlyList<Point> pts, Color cor)
    {
        var g = new StreamGeometry();
        using (var c = g.Open()) { c.BeginFigure(pts[0], false, false); c.PolyLineTo([.. pts.Skip(1)], true, true); }
        g.Freeze(); double total = Comprido(pts);
        Path fundo = Linha(g, 6.5, Colors.White), frente = Linha(g, 3.5, cor); fundo.Opacity = 0.9;
        var tudo = new Canvas { Children = { fundo, frente } };
        _novo = Linhas(tudo, [fundo, frente], g, [[.. pts]], total, (int)Math.Clamp(total / 1.4, 260, 800), null);
        return new(tudo, g, k => frente.Stroke = Tema.Pincel(k));
    }

    /// <summary>Uma nota some sozinha: fica o dobro do tempo de uma fala, porque vem junto de uma explicação.</summary>
    async void Vencer(int id, string texto) { await Task.Delay(TimeSpan.FromSeconds(Balao.Segundos(texto) * 2)); while (Borracha.Alvo == id) await Task.Delay(500); Apagar(id); }

    Item FazerNota(Nota n, int id)
    {
        var (papel, texto) = Escrito.Montar(); papel.IsHitTestVisible = false; Escrito.Escrever(texto, n.Texto); Escrito.Vestir(papel, texto, n.Tom); papel.Measure(new(520, 900));
        var p = Dip(n.Em); var s = papel.DesiredSize;
        Canvas.SetLeft(papel, Math.Clamp(p.X, 4, Math.Max(4, GetSystemMetrics(0) / Escala - s.Width - 4)));
        Canvas.SetTop(papel, Math.Clamp(p.Y, 4, Math.Max(4, GetSystemMetrics(1) / Escala - s.Height - 4)));
        Vencer(id, n.Texto);
        if (Tema.Animar) papel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        return new(papel, null, k => texto.Foreground = Tema.Pincel(k));
    }

    // ---------- letreiro ----------

    List<Geometry> Letras(Letreiro t) => Escrito.Linhas(t.Texto, Math.Clamp(t.Tamanho / Escala, 16, 260), t.Mao, Dip(t.Centro), GetSystemMetrics(0) / Escala * 0.9, GetSystemMetrics(1) / Escala * 0.8);
    static Rect Bordas(IEnumerable<Geometry> l) => l.Select(g => g.Bounds).Aggregate(Rect.Union);
    /// <summary>Onde o letreiro vai ficar, em pixels.</summary>
    internal Area AreaDe(Letreiro t) { var r = Bordas(Letras(t)); double e = Escala; return new((int)(r.X * e), (int)(r.Y * e), (int)(r.Width * e), (int)(r.Height * e)); }

    /// <summary>O texto se revela da esquerda para a direita, atrás da setinha. Depois ela faz o sublinhado e os brilhos.</summary>
    Item FazerLetreiro(Letreiro t, Color? pedida)
    {
        var letras = Letras(t); var b = Bordas(letras); double alta = letras.Max(g => g.Bounds.Height), w = GetSystemMetrics(0) / Escala, h = GetSystemMetrics(1) / Escala;
        var cor = pedida ?? (t.Tom == Tom.Escuro ? Tema.Roxo : Tema.Claro); var fundo = t.Fundo ?? (t.Tom == Tom.Placa ? Escrito.Mistura(cor, Color.FromRgb(16, 14, 22), 0.8) : null as Color?); if (fundo is { } f) cor = Escrito.Legivel(cor, f);
        var caixa = b; caixa.Inflate(alta * 0.42, alta * (t.Enfeite ? 0.46 : 0.3)); double dx = Math.Max(4 - caixa.Left, Math.Min(0, w - 4 - caixa.Right)), dy = Math.Max(4 - caixa.Top, Math.Min(0, h - 4 - caixa.Bottom)); var move = new TranslateTransform(dx, dy); caixa.Offset(dx, dy);      // inteiro na tela
        var placa = new Path { Data = new RectangleGeometry(caixa, Math.Min(26, caixa.Height / 3), Math.Min(26, caixa.Height / 3)), Fill = fundo is { } q ? Tema.Pincel(q, 0.9) : Brushes.Transparent, Opacity = 0 };
        var tudo = new Canvas { Children = { placa } }; var folhas = new List<(Canvas Folha, Rect B)>(); var tintas = new List<Path>(); double grossa = Math.Max(3, alta * 0.09);
        var contorno = fundo != null ? null as Color? : Escrito.Contraste(cor, Colors.White) > 2.2 ? Colors.White : Color.FromRgb(24, 24, 27);
        foreach (var g0 in letras)
        {
            var g = g0.Clone(); g.Transform = move; g.Freeze(); var folha = new Canvas { Clip = new RectangleGeometry(new(0, 0, 0, 0)) };
            if (contorno is { } o) folha.Children.Add(new Path { Data = g, Stroke = Tema.Pincel(o, 0.92), StrokeThickness = grossa, StrokeLineJoin = PenLineJoin.Round });
            var tinta = new Path { Data = g, Fill = Tema.Pincel(cor) }; tintas.Add(tinta); folha.Children.Add(tinta); tudo.Children.Add(folha); folhas.Add((folha, g.Bounds));
        }
        var extras = new List<List<Point>>(); Path? risca = null;
        if (t.Enfeite)
        {
            var u = folhas[^1].B; double y = u.Bottom + alta * 0.2, r = alta * 0.13; extras.Add([.. Enumerable.Range(0, 41).Select(i => new Point(u.Left + u.Width * i / 40, y + Math.Sin(i / 40.0 * Math.PI * 2.4) * alta * 0.045 - i / 40.0 * alta * 0.05))]);
            var c = folhas[0].B; foreach (var (x, z, k) in new[] { (c.Right + alta * 0.24, c.Top - alta * 0.08, 1.0), (c.Left - alta * 0.22, c.Top + alta * 0.04, 0.75), (u.Right + alta * 0.26, u.Bottom - alta * 0.05, 0.6) }) { extras.Add([new(x, z - r * k), new(x, z + r * k)]); extras.Add([new(x - r * k, z), new(x + r * k, z)]); }
            var amarelo = Color.FromRgb(255, 209, 64); risca = Linha(Geometry.Empty, Math.Max(3, alta * 0.075), Escrito.Contraste(amarelo, cor) < 1.25 ? Color.FromRgb(255, 94, 158) : amarelo); tudo.Children.Add(risca);
        }
        double texto = folhas.Sum(x => x.B.Width), enfeite = extras.Sum(Comprido), total = texto + enfeite;
        Point Ate(double feito)
        {
            placa.Opacity = Math.Min(1, feito / Math.Max(1, texto * 0.15)); Point ponta = new(folhas[0].B.Left, folhas[0].B.Top + alta / 2);
            foreach (var (folha, r) in folhas)
            {
                double x = Math.Clamp(feito, 0, r.Width); folha.Clip = new RectangleGeometry(new(r.Left - alta, r.Top - alta, x <= 0 ? 0 : x + alta + (x >= r.Width ? alta : 0), r.Height + 2 * alta));
                if (feito > 0) ponta = new(r.Left + x, r.Top + r.Height * (0.5 + 0.34 * Math.Sin(x / alta * 7)));
                feito -= r.Width;
            }
            if (feito > 0 && risca != null) risca.Data = Crescer(extras, feito, out ponta);
            return ponta;
        }
        _novo = new(tudo, new(folhas[0].B.Left, folhas[0].B.Top + alta / 2), total, (int)Math.Clamp(300 + texto / 0.95 + enfeite / 1.6, 500, 3000), Ate, () => { Ate(total + 1); foreach (var (folha, _) in folhas) folha.Clip = null; });
        return new(tudo, new RectangleGeometry(caixa), k => { var z = fundo is { } q2 ? Escrito.Legivel(k, q2) : k; foreach (var p in tintas) p.Fill = Tema.Pincel(z); });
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
            bool em = i.Linha != null ? i.Linha.StrokeContains(caneta, p) || i.Visual is Canvas { Children: [Path { Fill: not null }, ..] } && i.Linha.FillContains(p) : i.Dip.Contains(p);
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
