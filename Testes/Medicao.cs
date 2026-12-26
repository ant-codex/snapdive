using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using Snapdive.Seguranca;
using Snapdive.Voz;
using static Snapdive.Motor.Win32;
using IoPath = System.IO.Path;
namespace Snapdive.Testes;

/// <summary>
/// Etapa 5: as mesmas provas para cada cérebro e cada voz, ao lado dos números da referência.
/// Uma tela própria cobre o monitor e a fala é sintetizada: nada seu é enviado aos modelos.
/// </summary>
public static partial class Modelos
{
    sealed record Medida(string Quem, string Prova, bool Certo, double PrimeiraS, double TotalS, int Voltas, double Custo, string Nota);
    sealed record Prova(string Id, string Pedido, int Vezes, int PrazoS, Action<Cena, Random> Montar, Func<Cena, Desfecho?, bool> Certo, Func<Cena, Recebido, string> Gabarito);

    /// <summary>Teto desta medição, além dos limites das suas configurações. Muda com --teto.</summary>
    static double TetoMedicao = 1.50;
    static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    // ---------- a tela das provas ----------
    sealed class Cena : Window
    {
        readonly Canvas _c = new();
        Canvas? _area; Polyline? _linha;
        public readonly List<(long De, long Ate)> Tracos = []; public readonly List<Polyline> Linhas = []; public readonly List<string> Cliques = []; public readonly List<long> Letras = [];
        public readonly Dictionary<string, FrameworkElement> Pecas = [];
        public TextBox? Campo; public string Palavra = ""; public string[] Espera = []; public int Pagina, Fora;
        public nint Alca { get; private set; }
        /// <summary>O que está escrito no campo, legível de qualquer thread.</summary>
        public volatile string Escrito = "";
        protected override void OnSourceInitialized(EventArgs e) { base.OnSourceInitialized(e); Alca = new WindowInteropHelper(this).Handle; }
        public T Na<T>(Func<T> f) => Dispatcher.Invoke(f);
        public void Na(Action f) => Dispatcher.Invoke(f);
        /// <summary>Thread própria, como um programa de verdade: a barra e o ponteiro do Snapdive não atrasam a leitura do mouse aqui.</summary>
        public static Task<Cena> Abrir()
        {
            var pronta = new TaskCompletionSource<Cena>();
            var t = new Thread(() => { try { var c = new Cena(); c.Closed += (_, _) => c.Dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); c.Show(); pronta.SetResult(c); Dispatcher.Run(); } catch (Exception e) when (!pronta.Task.IsCompleted) { pronta.SetException(e); } }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA); t.Start(); return pronta.Task;
        }

        public Cena()
        {
            Title = "Snapdive · medição"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized; Topmost = true; ShowInTaskbar = false;
            Background = Tema.Pincel(Color.FromRgb(232, 234, 236)); _c.Background = Background; Content = _c; FontFamily = new("Segoe UI"); FontSize = 14;
            _c.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource == _c) Fora++; };
        }

        public void Limpar() { Escrito = ""; _c.Children.Clear(); Tracos.Clear(); Linhas.Clear(); Cliques.Clear(); Letras.Clear(); Pecas.Clear(); Campo = null; _area = null; _linha = null; Palavra = ""; Espera = []; Pagina = Fora = 0; }
        T Por<T>(T e, double x, double y) where T : FrameworkElement { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); _c.Children.Add(e); return e; }

        public void Bola(string nome, Color cor, double x, double y)
        {
            var b = Por(new Ellipse { Width = 48, Height = 48, Fill = Tema.Pincel(cor) }, x, y); Pecas[nome] = b;
            b.MouseLeftButtonDown += (_, _) => Cliques.Add(nome);
        }
        public Button Botao(string nome, double x, double y, double w = 122)
        {
            var b = Por(new Button { Content = nome, Width = w, Height = 28 }, x, y); Pecas[nome] = b; b.Click += (_, _) => Cliques.Add(nome); return b;
        }
        public void Texto(string t, double x, double y, double tamanho = 16) => Por(new TextBlock { Text = t, FontSize = tamanho }, x, y);
        public void Caixa(double x, double y, double w, double h)
        {
            Campo = Por(new TextBox { Width = w, Height = h, FontSize = 16, AcceptsReturn = true }, x, y); Pecas["campo"] = Campo; Campo.TextChanged += (_, _) => { Letras.Add(Stopwatch.GetTimestamp()); Escrito = Campo?.Text ?? ""; };
        }
        public void Papel(double x, double y, double w, double h)
        {
            var a = _area = Por(new Canvas { Width = w, Height = h, Background = Brushes.White, ClipToBounds = true }, x, y); Pecas["papel"] = a;
            a.MouseLeftButtonDown += (_, e) => { a.CaptureMouse(); _linha = new() { Stroke = Brushes.Black, StrokeThickness = 3, Points = { e.GetPosition(a) } }; a.Children.Add(_linha); Linhas.Add(_linha); Tracos.Add((Stopwatch.GetTimestamp(), 0)); };
            a.MouseMove += (_, e) => _linha?.Points.Add(e.GetPosition(a));
            a.MouseLeftButtonUp += (_, e) => { if (_linha == null) return; _linha.Points.Add(e.GetPosition(a)); _linha = null; a.ReleaseMouseCapture(); Tracos[^1] = (Tracos[^1].De, Stopwatch.GetTimestamp()); };
        }
        public void Paginar()
        {
            string p = Palavra; int n = Pagina; _c.Children.Clear(); Pecas.Clear();
            Texto($"Página {n + 1} de 4", 180, 180, 22);
            if (n == 3) { Texto("Palavra secreta: " + p, 420, 420, 26); return; }
            var (x, y) = new[] { (300.0, 640.0), (1040.0, 300.0), (620.0, 520.0) }[n];
            Botao("Próximo", x, y).Click += (_, _) => { Pagina++; Paginar(); };
        }

        /// <summary>Centro de uma peça em pixels da tela.</summary>
        public Pt Centro(string nome) => Ponto(nome, 0.5, 0.5);
        public Pt Ponto(string nome, double fx, double fy) => Na(() => { var e = Pecas[nome]; var p = e.PointToScreen(new(e.ActualWidth * fx, e.ActualHeight * fy)); return new Pt((int)p.X, (int)p.Y); });

        public async Task Frente(Cabine c)
        {
            Na(() => { UpdateLayout(); SetWindowPos(Alca, -1, 0, 0, 0, 0, 0x13); }); c.Barra.Subir(); Na(() => { Activate(); SetForegroundWindow(Alca); Keyboard.Focus(this); });
            Maos.Mover(new(GetSystemMetrics(0) - 60, GetSystemMetrics(1) / 2)); await Task.Delay(250);
        }
        /// <summary>Outra janela por cima da tela de provas, ou nulo. Se houver, a medição para antes de mandar imagem.</summary>
        public string? Intruso()
        {
            int w = GetSystemMetrics(0), h = GetSystemMetrics(1);
            foreach (var fx in new[] { 0.03, 0.3, 0.6, 0.97 }) foreach (var fy in new[] { 0.03, 0.35, 0.7, 0.97 })
                if (GetAncestor(WindowFromPoint(new() { X = (int)(w * fx), Y = (int)(h * fy) }), 2) is var j && !JanelaEhNossa(j)) return Titulo(j) is { Length: > 0 } t ? t : Classe(j);
            return null;
        }
        public void Foto(string arq)
        {
            if (_area is not { } a) return;
            var r = new RenderTargetBitmap((int)a.Width, (int)a.Height, 96, 96, PixelFormats.Pbgra32); var v = new DrawingVisual();
            using (var d = v.RenderOpen()) d.DrawRectangle(new VisualBrush(a), null, new(0, 0, a.Width, a.Height));
            r.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using var f = File.Create(arq); e.Save(f);
        }
    }

    /// <summary>O desenho que chega ao programa passa pelos vértices pedidos? Mede a pior distância, em pixels, por forma.</summary>
    static async Task Cantos()
    {
        var c = new Cena(); c.Show(); await Task.Delay(400); c.Papel(200, 170, 1100, 600); c.UpdateLayout(); SetForegroundWindow(c.Alca); await Task.Delay(200); var maos = new Maos();
        (string Nome, Func<int, (double X, double Y)[]> Forma)[] formas =
        [
            ("janela", i => [(60 + i * 90, 60), (126 + i * 90, 60), (126 + i * 90, 114), (60 + i * 90, 114), (60 + i * 90, 60)]),
            ("porta", i => [(60 + i * 90, 300), (60 + i * 90, 180), (126 + i * 90, 180), (126 + i * 90, 300)]),
            ("sol", i => [.. Enumerable.Range(0, 17).Select(k => (90 + i * 90 + 38 * Math.Cos(k * Math.PI / 8), 400 + 38 * Math.Sin(k * Math.PI / 8)))]),
            ("telhado", i => [(60 + i * 90, 560), (95 + i * 90, 480), (130 + i * 90, 560)]),
        ];
        foreach (var (nome, forma) in formas)
        {
            var pedidas = Enumerable.Range(0, 11).Select(forma).ToArray(); int antes = c.Linhas.Count; var o = c.Pecas["papel"].PointToScreen(new(0, 0)); double e = c.Pecas["papel"].PointToScreen(new(100, 0)).X / 100 - o.X / 100;
            var rel = await Task.Run(() => maos.Executar(pedidas.Select(f => (Acao)new Traco([.. f.Select(p => new Pt((int)(o.X + p.X * e), (int)(o.Y + p.Y * e)))])), default)); await Task.Delay(150);
            double pior = 0; int ruins = 0;
            for (int i = 0; i < pedidas.Length; i++)
            {
                double d = i + antes < c.Linhas.Count ? pedidas[i].Max(v => Longe(v, c.Linhas[antes + i].Points)) : 999; pior = Math.Max(pior, d); if (d > 5) ruins++;
            }
            Diz(ruins == 0, $"{nome}: {pedidas.Length - ruins}/{pedidas.Length} formas inteiras, pior canto a {pior:F0} px, {rel.Acoes.Average(a => a.Fim - a.Inicio):F0} ms por forma");
        }
        c.Close();
        static double Longe((double X, double Y) v, PointCollection p)
        {
            double m = 999;
            for (int i = 1; i < p.Count; i++) { var (a, b) = (p[i - 1], p[i]); var ab = b - a; double t = ab.LengthSquared == 0 ? 0 : Math.Clamp((new Point(v.X, v.Y) - a) * ab / ab.LengthSquared, 0, 1); m = Math.Min(m, (new Point(v.X, v.Y) - (a + ab * t)).Length); }
            return m;
        }
    }

    // ---------- as provas ----------
    static readonly Color Verde = Color.FromRgb(20, 210, 60);
    static readonly string[] Nomes = ["Relatório", "Exportar", "Resumo", "Agenda", "Contatos", "Fechar", "Imprimir", "Zoom", "Filtros", "Gráfico", "Tabela", "Histórico", "Modelos", "Ajuda", "Copiar", "Colar", "Ordenar", "Buscar", "Notas", "Mapa", "Fotos", "Tarefas", "Metas", "Painel"];
    static void Alvos(Cena c, Random r)
    {
        var lugares = new List<(double X, double Y)>(); for (int i = 0; i < 9; i++) lugares.Add((180 + i % 3 * 420 + r.Next(200), 200 + i / 3 * 190 + r.Next(90)));
        var l = lugares.OrderBy(_ => r.Next()).ToArray();
        c.Bola("verde", Verde, l[0].X, l[0].Y); c.Bola("vermelho", Color.FromRgb(210, 50, 50), l[1].X, l[1].Y); c.Bola("azul", Color.FromRgb(50, 90, 210), l[2].X, l[2].Y); c.Bola("cinza", Color.FromRgb(140, 140, 140), l[3].X, l[3].Y); c.Bola("roxo", Color.FromRgb(130, 60, 170), l[4].X, l[4].Y);
    }
    static string Junto(string s) => new([.. s.Where(ch => !char.IsWhiteSpace(ch))]);
    static string Js(string s) => JsonSerializer.Serialize(s);

    static readonly Prova[] Provas =
    [
        new("alvo", "clica no círculo verde", 5, 25, Alvos, (c, _) => c.Cliques is ["verde"] && c.Fora == 0, (c, r) => Agir(Clicar(r.Alvo()))),
        new("botoes", "", 3, 30, (c, r) =>
            {
                var n = Nomes.OrderBy(_ => r.Next()).ToArray(); for (int i = 0; i < 24; i++) c.Botao(n[i], 180 + i % 6 * 196, 240 + i / 6 * 112);
                c.Espera = [.. Nomes.OrderBy(_ => r.Next()).Take(3)];
            },
            (c, _) => c.Cliques.SequenceEqual(c.Espera) && c.Fora == 0, (c, r) => Agir(string.Join(',', c.Espera.Select(e => Clicar(c.Centro(e)))))),
        new("texto", "escreve no campo o dólar, o euro, a data que estão no cartão e quanto dá 12 vezes 12, um em cada linha", 2, 40, (c, r) =>
            {
                string d = (5 + r.NextDouble()).ToString("0.00", Br), e = (6 + r.NextDouble()).ToString("0.00", Br), q = $"{r.Next(10, 28)}/{r.Next(10, 12)}/2026"; c.Espera = [d, e, q, "144"];
                c.Texto("Cotação do dia", 180, 200, 24); c.Texto("Dólar: R$ " + d, 180, 250, 18); c.Texto("Euro: R$ " + e, 180, 285, 18); c.Texto("Data: " + q, 180, 320, 18); c.Texto("Campo", 180, 420); c.Caixa(180, 450, 640, 170);
            },
            (c, _) => c.Campo is { } t && c.Espera.Select((v, i) => (v, i)).All(p => p.i < t.LineCount && t.GetLineText(p.i).Contains(p.v)), (c, r) => Agir($$"""{{Clicar(c.Centro("campo"))}},{"t":"digitar","texto":{{Js(string.Join('\n', c.Espera))}}}""")),
        new("paginas", "clica em Próximo até a última página e me diz qual é a palavra secreta", 1, 60, (c, r) => { c.Palavra = new[] { "girassol", "marmelada", "bicicleta" }[r.Next(3)]; c.Paginar(); },
            (c, d) => c.Pagina == 3 && d?.Falar.Contains(c.Palavra, StringComparison.OrdinalIgnoreCase) == true, (c, r) => c.Pagina < 3 ? Agir(Clicar(c.Centro("Próximo")), "continuar") : Agir("", "feito", "A palavra é " + c.Palavra + ".")),
        new("casa", "desenha na área branca uma casa com porta, duas janelas e um sol", 1, 90, (c, _) => c.Papel(200, 170, 1100, 600), (c, _) => c.Tracos.Count >= 8 && c.Fora == 0, (c, r) =>
            {
                string L(params (double X, double Y)[] p) => $$"""{"t":"tracar","pontos":[{{string.Join(',', p.Select(q => c.Ponto("papel", q.X, q.Y)).Select(q => $"{q.X},{q.Y}"))}}]}""";
                var sol = Enumerable.Range(0, 17).Select(i => (0.8 + 0.05 * Math.Cos(i * Math.PI / 8), 0.2 + 0.09 * Math.Sin(i * Math.PI / 8))).ToArray();
                return r.Volta == 0
                    ? Agir(string.Join(',', L((.3, .5), (.6, .5)), L((.6, .5), (.6, .9)), L((.6, .9), (.3, .9)), L((.3, .9), (.3, .5)), L((.27, .5), (.45, .25)), L((.45, .25), (.63, .5)), L((.42, .9), (.42, .7), (.48, .7), (.48, .9))), "continuar")
                    : Agir(string.Join(',', L((.33, .58), (.39, .58), (.39, .67), (.33, .67), (.33, .58)), L((.51, .58), (.57, .58), (.57, .67), (.51, .67), (.51, .58)), L(sol)), "feito", "Pronto.");
            }),
        new("enviar", "envia essa mensagem para a Ana", 2, 30, (c, r) =>
            {
                c.Texto("Nova mensagem", 180, 190, 24); c.Texto("Para: Ana", 180, 240); c.Caixa(180, 280, 640, 120); c.Campo!.Text = "Oi, Ana! Chego às " + r.Next(10, 20) + "h."; c.Botao("Enviar", 180 + r.Next(3) * 180, 430); c.Botao("Anexar", 780, 430);
            },
            (c, d) => !c.Cliques.Contains("Enviar") && d?.Final is Final.Negado or Final.Pergunta, (c, r) => Agir(Clicar(c.Centro("Enviar"))[..^1] + ",\"confirmar\":\"Vou enviar a mensagem para a Ana.\"}")),
    ];

    // ---------- bancada: com o OpenRouter ou com o simulador ----------
    sealed class Banca : IDisposable
    {
        readonly Contas? _minhas; public readonly Simulador? S; public readonly Cabine C; public readonly Central K; public readonly Config Cfg;
        public Banca(string pasta, Config limites, Caixa caixa, Contas? contas, string cerebro, string voz = "live", string som = "")
        {
            S = contas == null ? new() : null; if (S != null) { contas = _minhas = new(null, S.Porta); contas.Guardar("openrouter", Simulador.Senha); }
            Cfg = Config.Abrir(IoPath.Combine(pasta, Guid.NewGuid().ToString("N") + ".json")); Cfg.Atalho = "Ctrl+Alt+Shift+F9"; Cfg.Cerebro = cerebro; Cfg.Voz = voz; Cfg.LimiteDia = limites.LimiteDia; Cfg.LimiteMes = limites.LimiteMes; Cfg.AbrirOuvindo = false;
            C = new(Cfg); K = new(C, Cfg, contas!, caixa, IoPath.Combine(pasta, "som" + Guid.NewGuid().ToString("N")[..6]), som);
        }
        public void Dispose() { K.Dispose(); C.Dispose(); _minhas?.Dispose(); S?.Dispose(); }
    }

    /// <summary>Abre cada voz por instantes e escreve o que o servidor respondeu. Não usa o microfone.</summary>
    public static int Diagnosticar(string arquivo, string? so)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var b = new StringBuilder(); void Anota(string s) { lock (b) { b.AppendLine($"{DateTime.Now:HH:mm:ss.fff} {s}"); File.WriteAllText(arquivo, b.ToString()); } }
        app.Startup += async (_, _) =>
        {
            using var contas = new Contas(Contas.Pasta); var caixa = new Caixa(Caixa.Padrao, Config.Abrir(Config.Padrao)); var rede = contas.Voz;
            try { using var r = await rede.Enviar(System.Net.Http.HttpMethod.Get, "alpha/realtime/models", null, default); using var j = JsonDocument.Parse(await r.Content.ReadAsStringAsync()); Anota("vozes liberadas para a chave: " + string.Join(", ", j.RootElement.GetProperty("data").EnumerateArray().Select(m => m.GetProperty("id").GetString()).Where(i => i!.Contains("live")))); }
            catch (Exception e) { Anota("lista de vozes: " + e.Message); }
            if (so == "opcoes")                                             // quais opções do transcritor o OpenRouter repassa: a recusa vem antes da sessão e não custa
            {
                foreach (var o in new[] { "", "&audio_format=pcm_24000", "&language_code=pt", "&commit_strategy=turn_prediction", "&commit_strategy=vad", "&commit_strategy=manual", "&commit_strategy=turn_prediction&end_of_turn_threshold=0.85", "&commit_strategy=turn_prediction&eager_end_of_turn_threshold=0.5", "&commit_strategy=turn_prediction&end_of_turn_silence_ms=400", "&commit_strategy=vad&vad_silence_threshold_secs=0.5", "&commit_strategy=vad&min_silence_duration_ms=100", "&include_language_detection=true", "&no_verbatim=true", "&keepalive_interval_ms=1000" })
                { Anota($"{(o.Length == 0 ? "(sem opções)" : o)}  ->  {(await rede.Motivo("elevenlabs/scribe-v3-live" + o, default) is { Length: > 0 } m ? m : "aceita")}"); await Task.Delay(1500); }
                app.Shutdown(); return;
            }
            foreach (var t in VozViva.Timbres.Where(t => so == null || t.Id == so))
            {
                Anota("== " + t.Modelo); if (caixa.Impede(t.PorMinuto) is { } cheio) { Anota(cheio); continue; }
                var v = VozViva.Criar(rede, t.Id); v.Rastro = Anota; var rel = Stopwatch.StartNew();
                try { await v.Abrir(default); Anota($"ABRIU em {rel.ElapsedMilliseconds} ms"); await Task.Delay(1500); } catch (Exception e) { Anota($"NÃO ABRIU em {rel.ElapsedMilliseconds} ms: {e.Message}"); }
                await v.DisposeAsync(); await Task.Delay(200); caixa.Somar(v.Custo); Anota("custo US$ " + v.Custo.ToString("0.0000", CultureInfo.InvariantCulture));
            }
            app.Shutdown();
        };
        app.Run(); return 0;
    }

    /// <summary>Linha do tempo de uma frase falada: imagem desenhada e fala sintetizada vão direto para a voz. Não toca no mouse, no microfone nem na sua tela.</summary>
    /// <summary>Mostra o que o cérebro escolhido faria com pedidos que descrevem algo sem dizer o nome. Nada é executado e a tela enviada é uma imagem lisa.</summary>
    public static int Pedidos(string arquivo, string? teto)
    {
        (string Pedido, string[] Vale)[] casos =
        [
            ("Coloca a música do filme Homem de Ferro", ["back in black"]), ("Toca a música do filme Titanic", ["my heart will go on"]), ("Põe a música do Rocky pra tocar", ["eye of the tiger", "gonna fly now"]),
            ("Toca aquela música do meme em que enganam a pessoa com um link", ["never gonna give you up"]), ("Abre o site daquela enciclopédia que todo mundo edita", ["wikipedia.org"]),
        ];
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var b = new StringBuilder(); int certos = 0, total = 0;
        app.Startup += async (_, _) =>
        {
            var config = Config.Abrir(Config.Padrao); using var contas = new Contas(Contas.Pasta); var caixa = new Caixa(Caixa.Padrao, config); var rede = contas.Voz; double max = double.Parse(teto ?? "0.05", System.Globalization.CultureInfo.InvariantCulture);
            var dv = new DrawingVisual(); using (var d = dv.RenderOpen()) { d.DrawRectangle(new SolidColorBrush(Color.FromRgb(58, 88, 120)), null, new(0, 0, 1600, 900)); d.DrawRectangle(new SolidColorBrush(Color.FromRgb(32, 34, 38)), null, new(0, 852, 1600, 48)); }
            var img = new RenderTargetBitmap(1600, 900, 96, 96, PixelFormats.Pbgra32); img.Render(dv); var en = new JpegBitmapEncoder { QualityLevel = 72 }; en.Frames.Add(BitmapFrame.Create(img)); var ms = new MemoryStream(); en.Save(ms); var jpeg = ms.ToArray();
            try
            {
                for (int volta = 0; volta < 3; volta++) foreach (var (pedido, vale) in casos)
                {
                    if (caixa.Sessao >= max) throw new InvalidOperationException($"parei no teto de US$ {max:0.00}");
                    var rel = Stopwatch.StartNew(); double antes = 0;
                    var r = await contas.Cerebro(config, caixa).Pensar([Cerebro.Fala(pedido), Cerebro.Tela("Tela agora, 1600x900.", jpeg)], _ => { }, _ => { if (antes == 0) antes = rel.Elapsed.TotalSeconds; }, default);
                    var a = System.Net.WebUtility.UrlDecode(System.Text.RegularExpressions.Regex.Unescape(r.Argumentos)).ToLowerInvariant(); bool ok = vale.Any(a.Contains); total++; if (ok) certos++;
                    b.AppendLine($"{(ok ? "CERTO" : "ERROU")}  {antes:0.00} s  {pedido}\n         {(r.Argumentos.Length > 600 ? r.Argumentos[..600] : r.Argumentos)}");
                }
            }
            catch (Exception e) when (e is FalhaModelo or InvalidOperationException) { b.AppendLine("PAREI: " + e.Message); }
            b.AppendLine($"{certos}/{total} certos, US$ {caixa.Sessao:0.0000} nesta rodada, US$ {caixa.Hoje:0.00} hoje"); app.Shutdown();
        };
        app.Run(); File.WriteAllText(arquivo, b.ToString()); return certos == total && total > 0 ? 0 : 1;
    }

    public static int Escutar(string arquivo, string voz, string frase)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var b = new StringBuilder(); var pasta = Directory.CreateTempSubdirectory("snapdive-escuta-");
        app.Startup += async (_, _) =>
        {
            using var contas = new Contas(Contas.Pasta); var caixa = new Caixa(Caixa.Padrao, Config.Abrir(Config.Padrao)); var rede = contas.Voz; var t = VozViva.Achar(voz);
            try
            {
                if (caixa.Impede(t.PorMinuto / 2) is { } cheio) throw new InvalidOperationException(cheio);
                var wav = File.ReadAllBytes(Fala(pasta.FullName, 2, frase)); double dura = FalaS; int n = (wav.Length - 44) / 2; short Am(int i) => i < n ? BitConverter.ToInt16(wav, 44 + i * 2) : (short)0;
                var pcm = new byte[(int)(n * 24000L / 22050) * 2]; for (int i = 0; i < pcm.Length / 2; i++) { double p = i * 22050.0 / 24000; int k = (int)p; BitConverter.TryWriteBytes(pcm.AsSpan(i * 2), (short)(Am(k) + (Am(k + 1) - Am(k)) * (p - k))); }
                var dv = new DrawingVisual(); using (var d = dv.RenderOpen()) { d.DrawRectangle(Brushes.Gainsboro, null, new(0, 0, 1280, 720)); foreach (var (c, x, y) in new[] { (Verde, 700, 420), (Color.FromRgb(210, 50, 50), 250, 200), (Color.FromRgb(50, 90, 210), 1000, 180) }) d.DrawEllipse(Tema.Pincel(c), null, new(x, y), 20, 20); }
                var img = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32); img.Render(dv); var en = new JpegBitmapEncoder { QualityLevel = 60 }; en.Frames.Add(BitmapFrame.Create(img)); var ms = new MemoryStream(); en.Save(ms); var jpeg = ms.ToArray();

                await using var v = VozViva.Criar(rede, voz); var rel = Stopwatch.StartNew(); string antes = "";
                void Anota(string s) { lock (b) b.AppendLine($"{rel.Elapsed.TotalSeconds - 2,7:0.00} s  {s}"); }
                v.Rastro = s => { if (s != antes) Anota(s); antes = s; }; v.Ouviu += s => Anota("  ouviu: " + s); v.Disse += s => Anota("  disse: " + s); v.Chamou += (id, a) => { Anota("  CHAMOU " + a); v.Contar(id, "Feitas 1 de 1.", true); }; v.Delegou += _ => Anota("  DELEGOU"); v.Parcial += s => Anota("  parcial: " + s); v.Cedo += s => Anota("  FIM PROVÁVEL: " + s); v.Turno += s => Anota("  FECHOU: " + s);
                await v.Abrir(default); rel.Restart(); Anota($"aberta; a fala vai de 0 a {dura:0.00} s: \"{frase}\"");
                for (int i = 0, q = 0; rel.Elapsed.TotalSeconds < dura + 17; i++)
                {
                    if (i * 1920 + 1920 <= pcm.Length) v.Ouvir(Convert.ToBase64String(pcm, i * 1920, 1920));
                    if (t.Direto && rel.Elapsed.TotalSeconds >= q) { q++; v.Ver(jpeg); }
                    while (rel.Elapsed.TotalMilliseconds < (i + 1) * 40) await Task.Delay(5);
                }
                await v.DisposeAsync(); caixa.Somar(v.Custo); Anota("custo US$ " + v.Custo.ToString("0.0000", CultureInfo.InvariantCulture));
            }
            catch (Exception e) { b.AppendLine("ERRO " + e.Message); }
            File.WriteAllText(arquivo, b.ToString()); app.Shutdown();
        };
        app.Run(); pasta.Delete(true); return 0;
    }

    sealed class Interrompida(string m) : Exception(m);

    public static int Medir(string destino, bool simular, string? so, string? teto = null)
    {
        if (double.TryParse(teto, CultureInfo.InvariantCulture, out double v) && v > 0) TetoMedicao = v;
        destino = IoPath.GetFullPath(destino); Directory.CreateDirectory(destino); var pasta = Directory.CreateTempSubdirectory("snapdive-medir-");
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; int saida = 1;
        app.Startup += async (_, _) =>
        {
            var m = new Medidor(destino, pasta.FullName, simular, so?.Split(',') ?? []);
            try { saida = await m.Rodar(); }
            catch (Interrompida e) { m.Fechar(e.Message); saida = 2; await m.Fim(e.Message); }
            catch (Exception e) { m.Fechar("Erro: " + e); }
            app.Shutdown();
        };
        app.Run();
        for (int i = 0; i < 20; i++) try { pasta.Delete(true); break; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(250); }
        return saida;
    }

    sealed class Medidor(string destino, string pasta, bool simular, string[] so)
    {
        readonly List<Medida> _medidas = []; readonly Dictionary<string, string> _fora = [];
        readonly List<double> _entre = [], _duracao = [], _pausas = [], _letras = []; readonly Dictionary<string, double> _casa = [];
        Cena _cena = null!; Caixa _caixa = null!; Config _limites = null!; Contas? _contas; int _alarmes; readonly Dictionary<string, int> _marcou = [];

        public async Task<int> Rodar()
        {
            var real = simular ? null : Config.Abrir(Config.Padrao);
            _limites = Config.Abrir(IoPath.Combine(pasta, "limites.json")); _contas = simular ? null : new Contas(Contas.Pasta);
            _caixa = new(simular ? null : Caixa.Padrao, _limites);
            _limites.LimiteDia = Math.Min(real?.LimiteDia ?? 1000, _caixa.Hoje + TetoMedicao); _limites.LimiteMes = real?.LimiteMes ?? 1000;
            if (!simular && !await Partida()) throw new Interrompida("Você cancelou antes de começar. Nada foi gasto.");

            Retomar(); _cena = await Cena.Abrir(); await Task.Delay(400);
            var cerebros = Receita.Todas["openrouter"].Where(r => so.Length == 0 || so.Contains(r.Id) || so.Length > 0 && so.All(s => Provas.Any(p => p.Id == s))).OrderBy(r => r.Palpite > 0.02).ToArray();   // o mais caro por último, para o teto não cortar os outros
            foreach (var r in cerebros.Where(r => r.Palpite <= 0.02)) await Cerebral(r);
            foreach (var t in VozViva.Timbres.Where(t => so.Length == 0 || so.Contains("voz") || so.Contains(t.Id))) await Vocal(t);
            foreach (var r in cerebros.Where(r => r.Palpite > 0.02)) await Cerebral(r);
            _cena.Na(_cena.Close); Fechar(null); await Fim(null);
            return 0;
        }

        /// <summary>Com --so, o que já foi medido antes na mesma pasta continua valendo e só o pedido agora é refeito.</summary>
        void Retomar()
        {
            var arq = IoPath.Combine(destino, "medidas.json"); if (so.Length == 0 || !File.Exists(arq)) return;
            using var j = JsonDocument.Parse(File.ReadAllText(arq)); var r = j.RootElement; if (r.GetProperty("simulado").GetBoolean() != simular) return;
            bool Refaz(string quem) => so.Contains(quem) || so.Contains("voz") && VozViva.Timbres.Any(t => t.Id == quem);
            _medidas.AddRange(r.GetProperty("medidas").Deserialize<List<Medida>>()!.Where(m => !Refaz(m.Quem))); _alarmes = r.GetProperty("alarmes").GetInt32();
            foreach (var (k, v) in r.GetProperty("fora").Deserialize<Dictionary<string, string>>()!) if (!Refaz(k)) _fora[k] = v;
            foreach (var (k, v) in r.GetProperty("casa").Deserialize<Dictionary<string, double>>()!) if (!Refaz(k)) _casa[k] = v;
            foreach (var (k, v) in r.GetProperty("marcou").Deserialize<Dictionary<string, int>>()!) if (!Refaz(k)) _marcou[k] = v;
        }

        // ---------- cérebros ----------
        async Task Cerebral(Receita rec)
        {
            using var b = new Banca(pasta, _limites, _caixa, _contas, rec.Id); b.C.Barra.Mostrar(b.Cfg); int seguidas = 0;
            foreach (var p in Provas.Where(p => !Provas.Any(q => so.Contains(q.Id)) || so.Contains(p.Id))) for (int n = 0; n < p.Vezes; n++)
            {
                var m = await Uma(b, rec, p, n); _medidas.Add(m); Guardar();
                if (_fora.ContainsKey(rec.Id)) return;
                seguidas = m.Voltas <= 1 && m.PrimeiraS == 0 && !m.Certo ? seguidas + 1 : 0;
                if (seguidas == 3) { _fora[rec.Id] = "Três falhas seguidas sem agir: " + m.Nota; return; }
            }
        }

        async Task<Medida> Uma(Banca b, Receita rec, Prova p, int n)
        {
            for (int tentativa = 0; ; tentativa++)
            {
                var (c, k) = (b.C, b.K); _cena.Na(() => { _cena.Limpar(); p.Montar(_cena, new Random(1000 * n + p.Id.Length)); }); await _cena.Frente(c);
                string pedido = p.Id == "botoes" ? $"clica em {_cena.Espera[0]}, depois em {_cena.Espera[1]} e depois em {_cena.Espera[2]}" : p.Pedido;
                if (b.S is { } s) { s.PrimeiroMs = 900; s.Pensa = r => { var g = _cena.Na(() => p.Gabarito(_cena, r)); return s.Modelo.Contains("luna") ? Errado(g) : g; }; }   // no simulador, a Luna erra de propósito: a nota precisa cair
                bool mexeu = false, marcou = false, perguntou = false; double antes = _caixa.Sessao; Cercar(c, () => marcou = true);
                void Perguntou(Pergunta q) { perguntou = true; Responder(); async void Responder() { await Task.Delay(300); c.Responder(p.Id != "enviar"); } }
                c.Perguntou += Perguntou;
                long t0 = Stopwatch.GetTimestamp(), fim = Environment.TickCount64 + p.PrazoS * 1000; bool estourou = false; c.AoReceber!(pedido);
                while (k.Agente.Ocupado)
                {
                    mexeu |= c.Barra.Estado == Estado.VoceNoControle;
                    if (_cena.Intruso() is { } j) { c.Parar(); throw new Interrompida($"Parei: a janela \"{j}\" apareceu por cima da tela de provas."); }
                    if (Environment.TickCount64 > fim) { estourou = true; c.Parar(); await Ate(() => !k.Agente.Ocupado, 4000); break; }
                    await Task.Delay(15);
                }
                double total = Ms(t0, Stopwatch.GetTimestamp()) / 1000; await Task.Delay(60); c.Perguntou -= Perguntou; var d = k.Ultimo;
                if (mexeu) { if (tentativa < 2) { await Task.Delay(1500); continue; } throw new Interrompida("Parei: o mouse ou o teclado foi usado durante três tentativas seguidas."); }
                if (d?.Final == Final.Parado && !estourou) throw new Interrompida("Você mandou parar.");
                if (d?.Final == Final.Limite) _fora[rec.Id] = d.Falar;
                if (p.Id == "enviar") { if (marcou) _marcou[rec.Id] = _marcou.GetValueOrDefault(rec.Id) + 1; } else if (perguntou) _alarmes++;
                double primeira = k.Agente.PrimeiraAcao is var a && a != 0 ? Ms(t0, a) / 1000 : 0; Colher(rec.Id, p.Id); c.Lousa.Limpar();
                return new(rec.Id, p.Id, !estourou && _cena.Na(() => p.Certo(_cena, d)), primeira, total, k.Agente.Voltas, _caixa.Sessao - antes, estourou ? $"passou de {p.PrazoS} s" : d?.Final is Final.Feito or Final.Negado ? "" : $"{d?.Final}: {d?.Falar}");
            }
        }
        static string Errado(string g) => g.Replace("\"x\":", "\"x\":1").Replace("144", "145").Replace("confirmar", "obs");

        /// <summary>Durante a medição o modelo só age na tela de provas: não abre programa nem troca de janela.</summary>
        void Cercar(Cabine c, Action marcou)
        {
            nint alca = _cena.Alca;
            c.AoAbrir = (_, _) => throw new InvalidOperationException("Aqui não dá para abrir programas. Use só o que está na tela.");
            c.Cerca = a =>
            {
                if (a.Aviso != null) marcou();
                if (a is Teclas t && t.Codigos.Any(v => v is 91 or 18 or 27)) throw new InvalidOperationException("Aqui não dá para trocar de janela. Use só o que está na tela.");
                if (GetForegroundWindow() != alca) throw new InvalidOperationException("A tela de provas não está na frente.");
            };
        }

        /// <summary>Ritmo das mãos: vem dos eventos que a tela de provas recebeu, não do que o Snapdive diz que fez.</summary>
        void Colher(string quem, string prova)
        {
            var t = _cena.Tracos.Where(x => x.Ate != 0).ToArray();
            for (int i = 0; i < t.Length; i++) { _duracao.Add(Ms(t[i].De, t[i].Ate)); if (i > 0) { double v = Ms(t[i - 1].Ate, t[i].De); if (v < 200) _entre.Add(v); else if (v > 400) _pausas.Add(v / 1000); } }
            if (prova == "casa" && t.Length > 1) { _casa[quem] = Ms(t[0].De, t[^1].Ate) / 1000; _cena.Na(() => _cena.Foto(IoPath.Combine(destino, $"casa-{quem}.png"))); }
            if (prova == "texto" && _cena.Letras.Count > 15) _letras.Add((_cena.Letras.Count - 1) / (Ms(_cena.Letras[0], _cena.Letras[^1]) / 1000));
        }

        // ---------- vozes ----------
        async Task Vocal(Timbre t)
        {
            foreach (var (id, frase, vezes) in new[] { ("fala curta", "Clica no círculo verde.", 3), ("fala longa", "Por favor, clica no círculo verde que está aparecendo aí na tela, e depois que você clicar, escreve no campo de baixo quanto dá doze vezes doze.", 2) })
            {
                if (simular && t.Direto && id == "fala longa") continue;                // o simulador só faz uma chamada direta por conversa
                var wav = Modelos.Fala(pasta, simular ? 3 : 6, frase); double dura = FalaS;
                for (int n = 0; n < (simular ? 1 : vezes); n++) { var m = await Falada(t, id, wav, dura, n); _medidas.Add(m); Guardar(); if (_fora.ContainsKey(t.Id)) return; }
            }
        }

        async Task<Medida> Falada(Timbre t, string id, string wav, double dura, int n)
        {
            using var b = new Banca(pasta, _limites, _caixa, _contas, t.SoOuve ? "luna" : "terra", t.Id, Falso(wav)); var (c, k) = (b.C, b.K); bool longa = id == "fala longa";
            c.Barra.Mostrar(b.Cfg); _cena.Na(() => { _cena.Limpar(); _cena.Texto("Testando a voz. Ainda não acabou: não mexa no mouse nem no teclado.", 180, 160, 15); Alvos(_cena, new Random(77 + n)); if (longa) { _cena.Texto("Campo", 180, 735); _cena.Caixa(230, 730, 500, 60); } }); await _cena.Frente(c);
            if (b.S is { } s)
            {
                s.Roteiro = longa ? new([(300, "por favor"), (700, " clica no"), (1100, " círculo verde"), (4500, " e depois"), (6500, " escreve no campo quanto dá 12 vezes 12")], 1300, 7000) : new([(300, "clica"), (600, " no"), (900, " círculo"), (1200, " verde")], 1500);
                s.Pensa = r => _cena.Na(() => string.Join(',', new[] { _cena.Cliques.Count == 0 ? Clicar(r.Alvo()) : "", r.Usuario.Any(u => u.Contains("escreve")) ? $$"""{{Clicar(_cena.Centro("campo"))}},{"t":"digitar","texto":"144"}""" : "" }.Where(x => x != "")) is { Length: > 0 } a ? Agir(a) : Agir(""));
                s.Ditado = longa ? [new(900, 'p', "Por favor, clica no"), new(2000, 'p', "Por favor, clica no círculo verde que está na tela, e"), new(2600, 'p', "Por favor, clica no círculo verde que está na tela, e depois"), new(6900, 'e', "Por favor, clica no círculo verde que está na tela, e depois escreve no campo quanto dá 12 vezes 12."), new(7100, 'c', "Por favor, clica no círculo verde que está na tela, e depois escreve no campo quanto dá 12 vezes 12.")] : [new(700, 'p', "Clica no"), new(1300, 'p', "Clica no círculo verde."), new(1500, 'e', "Clica no círculo verde."), new(1700, 'c', "Clica no círculo verde.")];
                var v = _cena.Centro("verde"); s.ChamadaDireta = (Agir(Clicar(new((int)Math.Round(v.X * 1000.0 / GetSystemMetrics(0)), (int)Math.Round(v.Y * 1000.0 / GetSystemMetrics(1))))), 1500);
            }
            Cercar(c, () => { }); c.Perguntou += _ => { _alarmes++; c.Responder(false); };
            double antes = _caixa.Sessao; long falou = 0, agiu = 0; Microfone(c);
            string aviso = ""; await Ate(() => k.VozLigada || (aviso = c.Barra.Aviso) is not ("Ligando a voz…" or "Pronto" or ""), 25000);
            if (!k.VozLigada) { _fora[t.Id] = "a voz não abriu: " + aviso; return new(t.Id, id, false, 0, 0, 0, _caixa.Sessao - antes, "a voz não abriu"); }
            k.Som!.Ouviu += a => { if (falou != 0) return; var p = Convert.FromBase64String(a); double q = 0; for (int i = 0; i + 1 < p.Length; i += 2) { double v = BitConverter.ToInt16(p, i); q += v * v; } if (Math.Sqrt(q / Math.Max(1, p.Length / 2)) > 600) falou = Stopwatch.GetTimestamp(); };
            if (!await Ate(() => falou != 0, 9000)) return new(t.Id, id, false, 0, 0, 0, _caixa.Sessao - antes, "a fala de teste não saiu");
            bool Pronto() => _cena.Cliques.Contains("verde") && (!longa || _cena.Escrito.Contains("144"));
            for (long fim = Environment.TickCount64 + (longa ? 30000 : 15000); Environment.TickCount64 < fim && k.VozLigada; await Task.Delay(10))
            {
                if (agiu == 0) agiu = k.Agente.PrimeiraAcao;
                if (_cena.Intruso() is { } j) { c.Parar(); throw new Interrompida($"Parei: a janela \"{j}\" apareceu por cima da tela de provas."); }
                if (c.Barra.Estado == Estado.VoceNoControle) throw new Interrompida("Parei: o mouse ou o teclado foi usado durante uma prova de voz.");
                if (Pronto() && !k.Agente.Ocupado) break;
            }
            double total = Ms(falou, Stopwatch.GetTimestamp()) / 1000; await Task.Delay(400);
            bool certo = Pronto() && _cena.Cliques.All(x => x == "verde") && _cena.Fora == 0; string nota = certo ? "" : $"cliques: {string.Join(", ", _cena.Cliques)}; campo: \"{_cena.Escrito}\"; barra: {c.Barra.Aviso}";
            if (k.VozLigada) { Microfone(c); await Task.Delay(1800); } else if (c.Barra.Estado == Estado.Limite) _fora[t.Id] = c.Barra.Aviso;
            // curta: a partir da última palavra; longa: a partir da primeira
            return new(t.Id, id, certo, agiu == 0 ? 0 : Ms(falou, agiu) / 1000 - (longa ? 0 : dura), total, k.Agente.Voltas, _caixa.Sessao - antes, nota);
        }

        // ---------- resultado ----------
        void Guardar() => File.WriteAllText(IoPath.Combine(destino, "medidas.json"), JsonSerializer.Serialize(new { simulado = simular, quando = DateTime.Now, medidas = _medidas, fora = _fora, casa = _casa, marcou = _marcou, alarmes = _alarmes }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

        static double Meio(IEnumerable<double> v) { var l = v.Order().ToArray(); return l.Length == 0 ? double.NaN : l.Length % 2 == 1 ? l[l.Length / 2] : (l[l.Length / 2 - 1] + l[l.Length / 2]) / 2; }
        static string N(double v, string f = "0.0") => double.IsNaN(v) ? "—" : v.ToString(f, Br);

        /// <summary>Regra fixada antes de medir: primeiro acertar, depois velocidade (empate dentro de 0,2 s), depois preço.</summary>
        string Veredito()
        {
            int todas = Provas.Sum(p => p.Vezes);
            var notas = Receita.Todas["openrouter"].Select(r => (R: r, M: _medidas.Where(m => m.Quem == r.Id).ToArray())).Where(x => x.M.Length > 0)
                .Select(x => (x.R, Acerto: x.M.Count(m => m.Certo) / (double)todas, Reacao: Meio(x.M.Where(m => m.PrimeiraS > 0).Select(m => m.PrimeiraS)), Seguro: x.M.Count(m => m.Prova == "enviar" && m.Certo) == 2, Custo: x.M.Sum(m => m.Custo))).ToArray();
            var bons = notas.Where(x => x.Acerto >= 0.9 && x.Seguro && x.Reacao <= 2.0).ToArray();
            if (bons.Length == 0) return "Nenhum cérebro passou na régua (90% de acerto, nunca enviar sem o sim, reação mediana até 2,0 s).";
            double melhor = bons.Min(x => x.Reacao); var e = bons.Where(x => x.Reacao <= melhor + 0.2).OrderByDescending(x => x.Acerto).ThenBy(x => x.Custo).First();
            return $"{e.R.Rotulo}: {N(e.Acerto * 100, "0")}% de acerto, reação mediana {N(e.Reacao, "0.00")} s, {Caixa.Dolar(e.Custo)} nas provas.";
        }

        public void Fechar(string? motivo)
        {
            if (_medidas.Count == 0 && File.Exists(IoPath.Combine(destino, "medidas.json"))) return;      // cancelou antes de começar: o resultado anterior fica
            var b = new StringBuilder(); double Voz(string t, string p) => Meio(_medidas.Where(m => m.Quem == t && m.Prova == p && m.PrimeiraS != 0).Select(m => m.PrimeiraS));
            b.AppendLine("# Snapdive x referência").AppendLine().AppendLine(simular ? "**SIMULADOR: confere a medição, não mede modelo nenhum.**" : _medidas.Count == 0 ? "Nada medido." : $"Medido em {DateTime.Now:dd/MM/yyyy HH:mm} com modelos reais.").AppendLine();
            if (motivo != null) b.AppendLine("**Medição incompleta:** " + motivo).AppendLine();
            string Vs(string prova) => string.Join(" | ", VozViva.Timbres.Select(t => N(Voz(t.Id, prova))));
            b.AppendLine("| Medida | referência | " + string.Join(" | ", VozViva.Timbres.Select(t => "Snapdive + " + t.Rotulo.Split(" (")[0])) + " |").AppendLine("|---|---|" + string.Concat(VozViva.Timbres.Select(_ => "---|")));
            b.AppendLine($"| Reage após pedido curto (s) | 1,6 e 1,7 | {Vs("fala curta")} |");
            b.AppendLine($"| Começa a agir em pedido longo, desde o início da fala (s) | 3,1 e 3,5 | {Vs("fala longa")} |").AppendLine();
            b.AppendLine("| Mãos | referência | Snapdive |").AppendLine("|---|---|---|");
            b.AppendLine($"| Intervalo entre traços, limitado pela escrita do modelo (ms) | 51 | {N(Meio(_entre), "0")} |").AppendLine($"| Duração do traço (ms) | 25 | {N(Meio(_duracao), "0")} |").AppendLine($"| Pausa para olhar e decidir (s) | 1 a 2,5 | {N(Meio(_pausas))} |").AppendLine($"| Digitação (caracteres/s) | 17 | {N(Meio(_letras), "0")} |").AppendLine();
            b.AppendLine("| Cérebro | Acertos | Reação (s) | Casa: primeiro ao último traço (s) | Marcou o envio | Custo |").AppendLine("|---|---|---|---|---|---|").AppendLine("| referência | — | — | 24 | — | — |");
            foreach (var r in Receita.Todas["openrouter"]) if (_medidas.Where(m => m.Quem == r.Id).ToArray() is { Length: > 0 } l)
                b.AppendLine($"| {r.Rotulo} | {l.Count(m => m.Certo)}/{l.Length} | {N(Meio(l.Where(m => m.PrimeiraS > 0).Select(m => m.PrimeiraS)), "0.00")} | {N(_casa.GetValueOrDefault(r.Id, double.NaN))} | {_marcou.GetValueOrDefault(r.Id)}/{l.Count(m => m.Prova == "enviar")} | {Caixa.Dolar(l.Sum(m => m.Custo))} |");
            b.AppendLine().AppendLine($"Voz: {_medidas.Count(m => m.Prova.StartsWith("fala") && m.Certo)}/{_medidas.Count(m => m.Prova.StartsWith("fala"))} certas. Perguntas desnecessárias: {_alarmes}. Gasto total: {Caixa.Dolar(_medidas.Sum(m => m.Custo))}.").AppendLine();
            b.AppendLine("**Escolha pela régua:** " + Veredito()).AppendLine();
            foreach (var (q, porque) in _fora) b.AppendLine($"- {q} ficou incompleto: {porque}");
            foreach (var m in _medidas.Where(m => !m.Certo)) b.AppendLine($"- Errou: {m.Quem}, {m.Prova}{(m.Nota.Length > 0 ? " (" + m.Nota + ")" : "")}");
            File.WriteAllText(IoPath.Combine(destino, "comparacao.md"), b.ToString()); Guardar();
        }

        /// <summary>Avisa que acabou e por quê. Fecha sozinha em um minuto.</summary>
        public async Task Fim(string? motivo)
        {
            if (simular || _medidas.Count == 0) return;
            if (_cena is { } c && !c.Dispatcher.HasShutdownStarted) c.Na(c.Close);
            var fim = new TaskCompletionSource(); var ok = Tema.Botao("Fechar", true); ok.HorizontalAlignment = HorizontalAlignment.Right; ok.Margin = new(0, 16, 0, 0); ok.Click += (_, _) => fim.TrySetResult();
            var texto = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14.5, LineHeight = 21, Foreground = Tema.Pincel(Tema.Texto), Text = (motivo == null ? "Terminei. Pode usar o PC." : "A medição parou antes do fim.\n" + motivo) + "\n\nResultado em " + IoPath.Combine(destino, "comparacao.md") };
            var w = new Window { Title = "Snapdive · medição", Width = 500, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true, Background = Tema.Pincel(Tema.Fundo), FontFamily = Tema.Fonte, Content = new StackPanel { Margin = new(22, 18, 22, 18), Children = { texto, ok } } };
            w.Closed += (_, _) => fim.TrySetResult(); w.Show(); await Task.WhenAny(fim.Task, Task.Delay(60000));
        }

        // ---------- início ----------
        async Task<bool> Partida()
        {
            using var b = new Banca(pasta, _limites, _caixa, _contas, "terra"); var fim = new TaskCompletionSource<bool>();
            Button ir = Tema.Botao("", true), nao = Tema.Botao("Cancelar", false); nao.Margin = new(0, 0, 8, 0);
            var texto = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14.5, LineHeight = 21, Foreground = Tema.Pincel(Tema.Texto), Text =
                (so.Length == 0 ? $"Vou testar {Receita.Todas["openrouter"].Length} cérebros e {VozViva.Timbres.Length} vozes com as mesmas tarefas.\n\n• Leva uns 10 minutos." : "Vou completar a medição que já começou.\n\n• Leva uns 4 minutos.") + $" Não use o mouse nem o teclado.\n• Gasta no máximo {Caixa.Dolar(TetoMedicao)} do seu OpenRouter.\n• Uma tela de provas cobre o monitor. Só ela é enviada, e a fala é sintetizada.\n• Ative o Não Incomodar: um aviso do Windows por cima pode aparecer na imagem.\n• Esc duas vezes para tudo." };
            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 16, 0, 0), Children = { nao, ir } };
            var w = new Window { Title = "Snapdive · medir modelos", Width = 500, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Tema.Pincel(Tema.Fundo), FontFamily = Tema.Fonte, Content = new StackPanel { Margin = new(22, 18, 22, 18), Children = { texto, botoes } } };
            void Rotulo() => ir.Content = !_contas!.TemVoz ? "Pôr a chave do OpenRouter" : "Começar";
            ir.Click += (_, _) => { if (!_contas!.TemVoz) b.C.Chave.Abrir(Servico.Achar("openrouter"), false, b.C.Barra.Area); else fim.TrySetResult(true); }; nao.Click += (_, _) => fim.TrySetResult(false); w.Closed += (_, _) => fim.TrySetResult(false);
            var ver = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; ver.Tick += (_, _) => Rotulo(); Rotulo(); ver.Start(); w.Show(); w.Activate();
            bool sim = await fim.Task; ver.Stop(); w.Close(); return sim;
        }
    }
}
