using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Snapdive.Motor;
using static Snapdive.Motor.Win32;
namespace Snapdive.Testes;

/// <summary>Janela de prova da etapa 1. O motor só aperta e digita dentro dela.</summary>
public sealed class Bancada : Window
{
    static SolidColorBrush Cor(byte r, byte g, byte b) => new(Color.FromRgb(r, g, b));
    readonly Canvas _area = new() { Background = Cor(247, 242, 230), ClipToBounds = true };
    readonly TextBox _texto = new() { Height = 96, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 14, Margin = new(0, 10, 0, 10) };
    readonly TextBlock _saida = new() { Foreground = Cor(247, 242, 230), FontFamily = new("Consolas"), FontSize = 13, TextWrapping = TextWrapping.Wrap };
    readonly Rectangle _pulso = new() { Width = 26, Height = 26, Fill = Brushes.OrangeRed };
    readonly StringBuilder _linhas = new();
    readonly List<Point> _inicios = [];
    Polyline? _atual;
    int _concluidos, _falhas;

    public string Resultado => _linhas.ToString();
    public bool Passou => _falhas == 0;

    public Bancada(bool automatico)
    {
        Title = "Snapdive · bancada de testes"; Width = 940; Height = 700; Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Cor(23, 58, 64);
        var botao = new Button { Content = "Rodar os testes (tire a mão do mouse)", Padding = new(14, 8, 14, 8), HorizontalAlignment = HorizontalAlignment.Left };
        var g = new Grid { Margin = new(16) };
        foreach (var h in new[] { GridLength.Auto, new GridLength(300), GridLength.Auto, new GridLength(1, GridUnitType.Star) }) g.RowDefinitions.Add(new() { Height = h });
        UIElement[] itens = [botao, _area, _texto, new ScrollViewer { Content = _saida }];
        for (int i = 0; i < itens.Length; i++) { Grid.SetRow(itens[i], i); g.Children.Add(itens[i]); }
        _area.Margin = new(0, 10, 0, 0);
        _area.Children.Add(_pulso);
        Content = g;
        _area.MouseLeftButtonDown += (_, e) => { var p = e.GetPosition(_area); _inicios.Add(p); _atual = new() { Stroke = Cor(196, 84, 44), StrokeThickness = 3 }; _atual.Points.Add(p); _area.Children.Add(_atual); _area.CaptureMouse(); };
        _area.MouseMove += (_, e) => _atual?.Points.Add(e.GetPosition(_area));
        _area.MouseLeftButtonUp += (_, _) => { if (_atual != null) _concluidos++; _atual = null; _area.ReleaseMouseCapture(); };
        botao.Click += async (_, _) => { botao.IsEnabled = false; await Rodar(); botao.IsEnabled = true; };
        if (automatico) ContentRendered += async (_, _) => { await Task.Delay(400); await Rodar(); Close(); };
    }

    void Diz(bool ok, string s) { if (!ok) _falhas++; _linhas.AppendLine((ok ? "PASSOU  " : "FALHOU  ") + s); _saida.Text = Resultado; }
    static double Mediana(IEnumerable<double> v) { var a = v.Order().ToArray(); return a.Length == 0 ? 0 : a[a.Length / 2]; }
    async Task Assentar() { await Task.Delay(120); await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); }
    void Limpar() { _inicios.Clear(); _concluidos = 0; _atual = null; _area.Children.Clear(); _area.Children.Add(_pulso); }
    static void ComoUsuario(params Entrada[] e) => SendInput((uint)e.Length, e, 40);   // sem a marca do Snapdive

    async Task Rodar()
    {
        _linhas.Clear(); _falhas = 0; Limpar(); _texto.Clear();
        try { await Captura(); await Rajada(); await Digitacao(); await Interrupcao(); await EscDuplo(); }
        catch (OperationCanceledException) { Diz(false, "interrompido: você mexeu no mouse ou no teclado durante o teste"); }
        catch (Exception e) { Diz(false, e.GetType().Name + ": " + e.Message); }
    }

    static Maos NovasMaos() => new()
    {
        PodeApertar = p => JanelaEhNossa(WindowFromPoint(new() { X = p.X, Y = p.Y })),
        PodeDigitar = () => JanelaEhNossa(GetForegroundWindow()),
    };

    static async Task<Relatorio> Com(Maos m, IReadOnlyList<Acao> acoes)
    {
        using var cts = new CancellationTokenSource();
        using var v = new Vigia();
        v.UsuarioAssumiu += cts.Cancel; v.ParadaTotal += cts.Cancel;
        return await Task.Run(() => m.Executar(acoes, cts.Token));
    }

    async Task Captura()
    {
        var t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        int n = 0; t.Tick += (_, _) => Canvas.SetLeft(_pulso, n++ * 9 % 800); t.Start();
        var (ms, jpg, kb, tam) = await Task.Run(() =>
        {
            using var tela = new Tela();
            List<double> a = [], b = [], c = []; string dim = "";
            var fim = Stopwatch.StartNew();
            while (a.Count < 60 && fim.Elapsed.TotalSeconds < 8)
            {
                var r = Stopwatch.StartNew(); var q = tela.Capturar(200); double x = r.Elapsed.TotalMilliseconds;
                if (q == null) continue;
                r.Restart(); var j = q.Jpeg(); b.Add(r.Elapsed.TotalMilliseconds); a.Add(x); c.Add(j.Length / 1024.0); dim = $"{q.Largura}x{q.Altura}";
            }
            return (a, Mediana(b), Mediana(c), dim);
        });
        t.Stop();
        Diz(ms.Count == 60, $"captura: {ms.Count}/60 quadros {tam}, espera+cópia {Mediana(ms):F1} ms, JPEG {jpg:F1} ms, {kb:F0} KB (medianas)");
    }

    List<Acao> Tracos(int n) => [.. Enumerable.Range(0, n).Select(i =>
    {
        Pt P(double x, double y) { var s = _area.PointToScreen(new(x, y)); return new((int)Math.Round(s.X), (int)Math.Round(s.Y)); }
        double x0 = 40 + i % 15 * 54, y0 = 70 + i / 15 * 80;
        return (Acao)new Traco([P(x0, y0), P(x0 + 18, y0 - 26), P(x0 + 36, y0)]);
    })];

    async Task Rajada()
    {
        Limpar();
        var alvo = Tracos(45);
        var esperado = alvo.Select(a => _area.PointFromScreen(new(((Traco)a).Pontos[0].X, ((Traco)a).Pontos[0].Y))).ToArray();
        var r = await Com(NovasMaos(), alvo); await Assentar();
        double vao = Mediana(r.Acoes.Zip(r.Acoes.Skip(1), (a, b) => b.Inicio - a.Fim)), dur = Mediana(r.Acoes.Select(a => a.Fim - a.Inicio));
        double erro = _inicios.Count == 45 ? _inicios.Zip(esperado, (a, b) => (a - b).Length).Max() : double.NaN;
        Diz(_concluidos == 45 && erro <= 1.5 && vao is > 45 and < 58 && dur is > 20 and < 35,
            $"rajada: {_concluidos}/45 traços, vão {vao:F1} ms, traço {dur:F1} ms, erro máx. {erro:F1} px, total {r.Acoes[^1].Fim / 1000:F2} s");
    }

    async Task Digitacao()
    {
        const string frase = "Ação rápida: já são 25 cafés, três pães e um avião às 10h! ";
        string texto = string.Concat(Enumerable.Repeat(frase, 4))[..222];
        var c = _texto.PointToScreen(new(60, 20));
        var r = await Com(NovasMaos(), [new Clique(new((int)c.X, (int)c.Y)), new Esperar(120), new Digitar(texto)]);
        await Assentar();
        double s = (r.Acoes[2].Fim - r.Acoes[2].Inicio) / 1000;
        Diz(_texto.Text == texto && texto.Length / s >= 17, $"digitação: {_texto.Text.Length}/222 caracteres, texto idêntico: {(_texto.Text == texto ? "sim" : "não")}, {texto.Length / s:F0} por segundo");
    }

    async Task Interrupcao()
    {
        Limpar();
        using var cts = new CancellationTokenSource(); using var v = new Vigia();
        long pediu = 0; v.UsuarioAssumiu += cts.Cancel;
        var tarefa = Task.Run(() => { try { NovasMaos().Executar(Tracado, cts.Token); return -1.0; } catch (OperationCanceledException) { return Stopwatch.GetElapsedTime(pediu).TotalMilliseconds; } });
        await Task.Delay(700); pediu = Stopwatch.GetTimestamp();
        ComoUsuario(new Entrada { Tipo = 0, Dx = 12, Dy = 9, MouseFlags = 1 });
        double ms = await tarefa; await Assentar();
        bool solto = Mouse.LeftButton == MouseButtonState.Released;
        Diz(ms is >= 0 and < 50 && solto && _inicios.Count is > 0 and < 45, $"mouse do usuário: parou em {ms:F1} ms após {_inicios.Count} traços, botão solto: {(solto ? "sim" : "não")}");
    }
    IReadOnlyList<Acao> Tracado => Dispatcher.Invoke(() => Tracos(45));

    async Task EscDuplo()
    {
        Limpar();
        using var cts = new CancellationTokenSource(); using var v = new Vigia();
        long pediu = 0; v.ParadaTotal += cts.Cancel;
        var tarefa = Task.Run(() => { try { NovasMaos().Executar(Tracado, cts.Token); return -1.0; } catch (OperationCanceledException) { return Stopwatch.GetElapsedTime(pediu).TotalMilliseconds; } });
        Entrada d = new() { Tipo = 1, Tecla = 27 }, u = new() { Tipo = 1, Tecla = 27, TeclaFlags = 2 };
        if (!JanelaEhNossa(GetForegroundWindow())) { cts.Cancel(); await tarefa; Diz(false, "Esc duplo: a bancada perdeu o foco"); return; }
        await Task.Delay(500); ComoUsuario(d, u); await Task.Delay(150);
        bool umSo = !cts.IsCancellationRequested;
        pediu = Stopwatch.GetTimestamp(); ComoUsuario(d, u);
        double ms = await tarefa; await Assentar();
        Diz(umSo && ms is >= 0 and < 50, $"Esc: um toque não para: {(umSo ? "sim" : "não")}, dois toques param em {ms:F1} ms");
    }
}
