using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using Snapdive.Seguranca;
using static Snapdive.Motor.Win32;
using IoPath = System.IO.Path;
namespace Snapdive.Testes;

/// <summary>Prova da etapa 3 contra o simulador. Um painel liso cobre a tela e o microfone é um arquivo de fala sintetizada: nada seu é visto nem ouvido.</summary>
public static partial class Modelos
{
    static readonly StringBuilder Linhas = new();
    static bool _soCurto; static int _falhas; static string _saida = "";
    static void Diz(bool ok, string s) { if (!ok) _falhas++; Linhas.AppendLine((ok ? "PASSOU  " : "FALHOU  ") + s); File.WriteAllText(_saida, Linhas.ToString()); }
    static string Sim(bool b) => b ? "sim" : "não";
    static double Ms(long de, long ate) => (ate - de) * 1000.0 / Stopwatch.Frequency;

    public static int Rodar(string saida, string? grupo, string? foto = null)
    {
        _saida = saida; File.WriteAllText(saida, "");
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var pasta = Directory.CreateTempSubdirectory("snapdive-teste-");
        app.Startup += async (_, _) =>
        {
            var t = pasta.FullName;
            try
            {
                switch (grupo)
                {
                    case "curto": _soCurto = true; await Vozes(t); break;
                    case "regras" or "trava" or "gasto" or "vozes": await Seguranca(t, foto, grupo); break;
                    case "escuta": ProvasDeTexto(); await SoOuvindo(t); break;
                    case "linguas": await Linguas(t, foto); break;
                    case "presenca": await Presencas(t); break;
                    case "legenda": await Legendas(t, foto); break;
                    case "acompanha": await Acompanha(t, foto); break;
                    case "folego": await Folego(t); break;
                    case "escritos": await Escritos(t, foto); break;
                    case "arquivos": await ProvaArquivos(t); break;
                    case "acesso": await Acesso(t, foto); break;
                    case "rapidos": await Rapidos(t); break;
                    case "escondidos": await Escondidos(t, foto); break;
                    case "contagem": await Contagem(t); break;
                    case "rotinas": await Rotinas(t, foto); break;
                    case "contas": await PorConta(t, foto); break;
                    case "risco": await Riscos(t, foto); break;
                    case "escutasim": await SimFalado(t); break;
                    case "conexoes": await Ligacoes(t, foto); break;
                    case "balao": await Baloes(t); break;
                    case "abrir": await Abertura(t); break;
                    case "avista": await AVistas(t); break;
                    case "aovivo": await AoVivo(t); break;
                    case "digitar": await Digitacao(); break;
                    case "cantos": await Cantos(); break;
                    case "frente": await Frente(t); break;
                    case "navegador": await Navegador(t); break;
                    case "programa": await Programa(t, foto); break;
                    default: if (grupo != "voz") { Partes(t); await Texto(t); } if (grupo != "texto") await Vozes(t); break;
                }
            }
            catch (Exception e) { Diz(false, e.ToString()); }
            app.Shutdown();
        };
        app.Run();
        for (int i = 0; i < 20; i++) try { pasta.Delete(true); break; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(250); }
        return _falhas == 0 ? 0 : 1;
    }

    static async Task<bool> Ate(Func<bool> f, int ms) { long fim = Environment.TickCount64 + ms; while (!f()) { if (Environment.TickCount64 > fim) return false; await Task.Delay(10); } return true; }
    static void Usuario(params Entrada[] e) => SendInput((uint)e.Length, e, 40);
    static void Esc2() { for (int i = 0; i < 2; i++) Usuario(new Entrada { Tipo = 1, Tecla = 27 }, new Entrada { Tipo = 1, Tecla = 27, TeclaFlags = 2 }); }
    static string Agir(string acoes, string situacao = "feito", string falar = "", string tarefa = "Teste") => $$"""{"tarefa":"{{tarefa}}","acoes":[{{acoes}}],"situacao":"{{situacao}}","falar":"{{falar}}"}""";
    static string Clicar(Pt? p) => p is { } q ? $$"""{"t":"clicar","x":{{q.X}},"y":{{q.Y}}}""" : """{"t":"esperar","ms":1}""";
    static string Tracos(int n, int y = 200) => string.Join(',', Enumerable.Range(0, n).Select(i => $$"""{"t":"tracar","pontos":[{{200 + i % 12 * 60}},{{y + i / 12 * 50}},{{240 + i % 12 * 60}},{{y + 20 + i / 12 * 50}}]}"""));

    // ---------- peças sem tela ----------
    static void Partes(string pasta)
    {
        const string json = """{"tarefa":"Nome com \"aspas\" e }","acoes":[{"t":"digitar","texto":"a } ] { \" b"},{"t":"tracar","pontos":[1,2,3,4]},{"t":"x","sub":{"a":[{}]}}],"situacao":"feito","falar":"[{ ok"}""";
        bool tudo = true;
        for (int n = 1; n <= 40; n++)
        {
            string nome = ""; var a = new List<string>(); var l = new LeitorAcoes(s => nome = s, a.Add);
            for (int i = 0; i < json.Length; i += n) l.Alimentar(json.Substring(i, Math.Min(n, json.Length - i)));
            tudo &= nome == "Nome com \"aspas\" e }" && a.Count == 3 && a[0].Contains("a } ] {") && a[2].EndsWith("{\"a\":[{}]}}");
        }
        Diz(tudo, "ações lidas no meio do fluxo, com 40 tamanhos de pedaço");
        List<Dizendo> Ditas(string texto, int n) { var l = new List<Dizendo>(); var x = new LeitorAcoes(_ => { }, _ => { }, l.Add); for (int i = 0; i < texto.Length; i += n) x.Alimentar(texto.Substring(i, Math.Min(n, texto.Length - i))); return l; }
        const string fala = """{"acoes":[],"situacao":"feito","onde":[120,340],"falar":"Ol\u00e1! \"Paris\", chefe."}"""; bool vivo = true; for (int n = 1; n <= 20; n++) { var l = Ditas(fala, n); vivo &= l.Count > 0 && l[^1] == new Dizendo("Olá! \"Paris\", chefe.", 120, 340) && l.Zip(l.Skip(1)).All(p => p.Second.Texto.StartsWith(p.First.Texto)); }
        Diz(vivo && Ditas(fala, 1).Count > 15 && Ditas("""{"acoes":[{"t":"teclas"}],"situacao":"feito","falar":"Pronto"}""", 1).Count == 0 && Ditas("""{"acoes":[],"situacao":"perguntar","falar":"Qual?"}""", 1).Count == 0, "fala entregue enquanto é escrita, com o ponto dela; com ação ou pergunta, só no fim");

        bool teclas = Acoes.LerTeclas("ctrl+shift+s") is [17, 16, 83] && Acoes.LerTeclas("volume+") is [175] && Acoes.LerTeclas("ctrl++") is [17, 187] && Acoes.LerTeclas("F11") is [122];
        bool recusa = false; try { Acoes.LerTeclas("ctrl+banana"); } catch (ArgumentException) { recusa = true; }
        Diz(teclas && recusa, "nomes de teclas traduzidos e tecla inventada recusada");

        List<(string, string)> menu = [("Microsoft Edge", "1"), ("Edge Tools", "2"), ("Bloco de Notas", "3"), ("Calculadora", "4"), ("Paint 3D", "5"), ("Paint", "6")];
        bool nomes = Programas.Achar("paint", menu)?.Item2 == "6" && Programas.Achar("CALCULADORA", menu)?.Item2 == "4" && Programas.Achar("notas", menu)?.Item2 == "3" && Programas.Achar("photoshop", menu) == null;
        bool caminho = false; try { Programas.Abrir(@"C:\Windows\System32\cmd.exe /c echo", false, new CancellationTokenSource(9000).Token); } catch (InvalidOperationException) { caminho = true; }
        Diz(nomes && caminho, $"abrir acha pelo nome e recusa caminho com argumentos: {Sim(caminho)}");

        var abertas = new List<string>(); var aberto = Cerebro.Abrir("""{"tarefa":"x","acoes":"[{\"t\":\"clicar\",\"x\":1,\"y\":2},{\"t\":\"digitar\",\"texto\":\"oi\"}]","situacao":"feito"}""", abertas.Add); var normal = """{"acoes":[{"t":"clicar","x":1,"y":2}]}"""; Diz(abertas.Count == 2 && abertas[1].Contains("digitar") && aberto.Contains("\"acoes\":[{") && Cerebro.Abrir(normal, _ => abertas.Add("")) == normal && Cerebro.Abrir("""{"acoes":"quebrado"}""", _ => abertas.Add("")).Contains("quebrado") && abertas.Count == 2, "ações mandadas como texto são abertas e feitas; as normais não se repetem");
        Diz(Agente.Parecidas("""{"t":"clicar","x":384,"y":299}""", """{"t":"clicar","x":383,"y":300}""") && !Agente.Parecidas("""{"t":"clicar","x":384,"y":299}""", """{"t":"clicar","x":420,"y":299}""") && !Agente.Parecidas("""{"t":"rolar","x":384,"y":299,"passos":3}""", """{"t":"rolar","x":384,"y":299,"passos":4}"""), "clique repetido uns pixels ao lado conta como o mesmo passo");
        bool D(params string[] t) => Cerebro.PedeDesenho([.. t.Select(Cerebro.Fala), Cerebro.Tela("Tela agora.", [1])]);
        Diz(D("Desenha um carro") && D("oi", "[Voz] pinta um gato aí") && D("faz um desenho", "[Snapdive] continue") && !D("desenha um carro", "agora toca Queen") && !D("aumenta o volume"), "só pedido de desenho ganha tempo extra de planejamento");

        var arq = IoPath.Combine(pasta, "chave.bin"); const string falsa = "sk-or-teste-nao-e-real-123456";
        new Chave(arq).Guardar(falsa); var bruto = File.ReadAllBytes(arq);
        bool cifrada = !Encoding.UTF8.GetString(bruto).Contains("sk-or") && !Encoding.Unicode.GetString(bruto).Contains("sk-or"), volta = new Chave(arq).Ler() == falsa;
        new Chave(arq).Apagar();
        Diz(cifrada && volta && new Chave(arq).Ler() == null, $"chave cifrada no disco: {Sim(cifrada)}, lida de volta: {Sim(volta)}, apagada: {Sim(!File.Exists(arq))}");
    }

    // ---------- painel ----------
    sealed class Painel : Window
    {
        public readonly TextBox Campo = new() { Width = 500, Height = 60, FontSize = 16 };
        readonly Ellipse _alvo = new() { Width = 48, Height = 48, Fill = new SolidColorBrush(Color.FromRgb(20, 210, 60)) };
        static readonly Point[] Lugares = [new(300, 520), new(980, 300), new(620, 640), new(1200, 560), new(420, 380)];
        public int Acertos, Cliques;
        public Painel()
        {
            Title = "Snapdive · teste de modelos"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized; Topmost = true;
            Background = new SolidColorBrush(Color.FromRgb(86, 104, 120)); var c = new Canvas { Background = Background }; Content = c;
            c.Children.Add(Campo); Canvas.SetLeft(Campo, 60); Canvas.SetTop(Campo, 740); c.Children.Add(_alvo); Por();
            PreviewMouseLeftButtonDown += (_, _) => Cliques++;
            _alvo.MouseLeftButtonDown += (_, _) => { Acertos++; Por(); };
        }
        void Por() { var p = Lugares[Acertos % Lugares.Length]; Canvas.SetLeft(_alvo, p.X); Canvas.SetTop(_alvo, p.Y); }
        public async Task Zerar() { Acertos = Cliques = 0; Por(); Campo.Clear(); Activate(); Campo.Focus(); Maos.Mover(new(80, 420)); await Task.Delay(150); }
    }

    sealed class Mesa : IDisposable
    {
        public readonly Simulador S = new(); public readonly Cabine C; public readonly Central K; public readonly Config Cfg; public readonly Caixa Cx;
        public readonly Contas Contas;
        public string? Senha { set { if (value == null) Contas.Apagar("openrouter"); else Contas.Guardar("openrouter", value); } }
        public Mesa(string pasta, string som = "", string voz = "live", string? registro = null)
        {
            Cfg = Config.Abrir(IoPath.Combine(pasta, Guid.NewGuid().ToString("N") + ".json")); Cfg.Atalho = "Ctrl+Alt+Shift+F9"; Cfg.Voz = voz; Cfg.LimiteDia = Cfg.LimiteMes = 1000; Cfg.FalaRespostas = true; Cfg.AbrirOuvindo = false; Contas = new(null, S.Porta); Senha = Simulador.Senha; Cx = new(registro, Cfg);
            C = new(Cfg); K = new(C, Cfg, Contas, Cx, IoPath.Combine(pasta, "som" + Guid.NewGuid().ToString("N")[..6]), som);
            C.Barra.Mostrar(Cfg);
        }
        public async Task<Desfecho?> Pedir(string t, int ms = 15000) { C.AoReceber!(t); await Task.Delay(30); await Ate(() => !K.Agente.Ocupado && !K.Procurando, ms); await Task.Delay(30); return K.Ultimo; }
        public string ErrosDoSimulador => S.Erros.IsEmpty ? "" : " | SIMULADOR RECLAMOU: " + string.Join("; ", S.Erros);
        public void Dispose() { K.Dispose(); C.Dispose(); Contas.Dispose(); S.Dispose(); }
    }

    // ---------- programa de verdade, com o cérebro de exemplo ----------
    static async Task Programa(string pasta, string? foto)
    {
        const string nome = "Calculadora";
        using var m = new Mesa(pasta); var c = m.C;
        static nint Janela() => FindWindowW(null, nome);
        if (Janela() != 0) { Diz(false, "a Calculadora já estava aberta; não mexi nela"); return; }
        m.S.PrimeiroMs = 300; var rel = Stopwatch.StartNew(); var d = await m.Pedir("abre a calculadora e faz 12 vezes 12"); double t = rel.Elapsed.TotalSeconds; await Task.Delay(500);
        var h = Janela(); string visor = "";
        if (h != 0) visor = await Task.Run(() => System.Windows.Automation.AutomationElement.FromHandle(h).FindFirst(System.Windows.Automation.TreeScope.Descendants, new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.AutomationIdProperty, "CalculatorResults"))?.Current.Name ?? "");
        Diz(d?.Final == Final.Feito && visor.Contains("144"), $"abriu a Calculadora do Windows e fez a conta em {t:F1} s: visor \"{visor}\", fim {d}{(d == null ? $", barra {c.Barra.Estado}, na frente \"{Titulo(GetForegroundWindow())}\"" : "")}");
        if (h != 0) { bool fechou = await Ate(() => { if (Janela() is var j && j != 0) PostMessageW(j, 0x10, 0, 0); return j == 0; }, 5000); Diz(fechou, "Calculadora fechada no fim"); }
        if (foto == null) return;
        c.Barra.MostrarMicrofone(true); c.Repousar(Estado.Ouvindo); c.Chave.Abrir(Servico.Achar("openrouter"), true, c.Barra.Area); await Task.Delay(300);
        void Salvar(Window w, string sufixo) { var r = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(w.ActualWidth * 2), (int)(w.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32); r.Render(w); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(r)); using var f = File.Create(foto + sufixo + ".png"); e.Save(f); }
        Salvar(c.Barra, "-ouvindo"); Salvar(c.Chave, "-chave"); c.Repousar(Estado.Pronto); c.Barra.Definir(Estado.Confirmar, "Apagar o arquivo de vez?"); await Task.Delay(200); Salvar(c.Barra, "-pergunta");
    }

    // ---------- pedidos digitados ----------
    static async Task Texto(string pasta)
    {
        var p = new Painel(); p.Show(); await Task.Delay(400);
        using var m = new Mesa(pasta); var (s, c, k) = (m.S, m.C, m.K);

        // vê, mira, clica, olha de novo
        await p.Zerar(); GetCursorPos(out var antes);
        s.Pensa = r => r.Volta < 2 ? Agir(Clicar(r.Alvo()), "continuar") : Agir($$"""{{Clicar(r.Alvo())}},{"t":"clicar","x":200,"y":770},{"t":"digitar","texto":"ação concluída"}""", "feito", "Pronto.");
        var d = await m.Pedir("clica no verde três vezes"); await Task.Delay(100); GetCursorPos(out var depois);
        Diz(d?.Final == Final.Feito && p.Acertos == 3 && p.Campo.Text == "ação concluída" && s.Pensou == 3, $"3 voltas olhando a tela: {p.Acertos}/3 alvos acertados pela imagem, texto digitado: {Sim(p.Campo.Text == "ação concluída")}");
        Diz(antes.X == depois.X && antes.Y == depois.Y && c.Barra.Estado == Estado.Pronto && Math.Abs(k.Gasto - 0.012) < 1e-9, $"mouse devolvido, barra pronta, gasto somado: US$ {k.Gasto:0.000}");

        // a primeira ação sai antes de a resposta acabar
        var extras = new List<double>(); double adianto = 0;
        for (int i = 0; i < 4; i++)
        {
            await p.Zerar(); s.PrimeiroMs = 400; s.Pensa = _ => Agir(Tracos(12));
            d = await m.Pedir("doze traços " + i);
            extras.Add(Ms(s.PrimeiraAcaoEm, k.Agente.PrimeiraAcao)); adianto = Ms(k.Agente.PrimeiraAcao, s.TerminouEm);
        }
        extras.Sort();
        Diz(p.Cliques == 12 && adianto > 1000 && extras[^1] < 60, $"rajada de {p.Cliques}/12 começa {adianto:F0} ms antes de a resposta terminar; atraso do Snapdive por ação: {extras[1]:F0} ms (pior {extras[^1]:F0})");

        // pedido muda no meio
        await p.Zerar(); s.PrimeiroMs = 500; s.Pensou = 0; string visto = "";
        s.Pensa = r => { if (r.Usuario.Any(u => u == "não, no verde")) { visto = r.Pedido; return Agir(Clicar(r.Alvo())); } return Agir(Tracos(12)); };
        c.AoReceber!("faz traços"); await Task.Delay(250); c.AoReceber!("não, no verde"); await Ate(() => !k.Agente.Ocupado, 9000);
        Diz(p.Acertos == 1 && p.Cliques == 1 && visto == "não, no verde", $"correção antes de agir: recomeçou com o pedido novo, {p.Cliques - p.Acertos} ações do antigo");
        await p.Zerar(); s.Pensa = r => r.Usuario.Any(u => u == "agora o verde") ? Agir(Clicar(r.Alvo())) : Agir(Tracos(12));
        c.AoReceber!("mais traços"); await Ate(() => p.Cliques > 2, 5000); c.AoReceber!("agora o verde"); await Ate(() => !k.Agente.Ocupado, 9000);
        Diz(p.Acertos == 1 && p.Cliques == 13, $"correção no meio: terminou a rajada ({p.Cliques - 1}/12) e fez o pedido novo ({p.Acertos}/1)");

        // usuário assume e o Snapdive retoma; Esc duas vezes não retoma
        await p.Zerar(); s.PrimeiroMs = 300; bool avisado = false;
        s.Pensa = r => { avisado = r.Usuario[^2].Contains("continue de onde parou"); return avisado ? Agir(Clicar(r.Alvo())) : Agir(Tracos(24)); };
        c.AoReceber!("vinte e quatro traços"); await Ate(() => p.Cliques > 3, 5000); int ate = p.Cliques;
        Usuario(new Entrada { Dx = 14, Dy = 9, MouseFlags = 1 }); await Task.Delay(120); bool seu = c.Barra.Estado == Estado.VoceNoControle; int parou = p.Cliques;
        await Task.Delay(700); bool quieto = p.Cliques == parou; await Ate(() => !k.Agente.Ocupado, 9000);
        Diz(seu && quieto && avisado && p.Acertos == 1, $"você mexe no mouse: parou em {parou}/24, mostrou você no controle: {Sim(seu)}, retomou sozinho depois da pausa: {Sim(p.Acertos == 1)}");
        await p.Zerar(); s.Pensa = _ => Agir(Tracos(24), "continuar"); c.AoReceber!("traços sem fim"); await Ate(() => p.Cliques > 3, 5000);
        Usuario(new Entrada { Dx = 14, Dy = 9, MouseFlags = 1 }); await Task.Delay(300); Esc2(); await Task.Delay(300); int nc = p.Cliques; await Task.Delay(2000);
        Diz(!k.Agente.Ocupado && p.Cliques == nc && k.Ultimo?.Final == Final.Parado, $"Esc duas vezes durante a pausa: acabou de vez: {Sim(!k.Agente.Ocupado && p.Cliques == nc)}");
        await p.Zerar(); s.PrimeiroMs = 1500; int canc = s.Cancelou; c.AoReceber!("pensa"); await Task.Delay(500); var rel = Stopwatch.StartNew(); c.Parar(); await Ate(() => !k.Agente.Ocupado, 3000);
        Diz(rel.ElapsedMilliseconds < 150 && p.Cliques == 0, $"parar enquanto pensa: {rel.ElapsedMilliseconds} ms, nenhuma ação depois");

        // pergunta e resposta
        await p.Zerar(); s.PrimeiroMs = 300; s.Pensa = r => r.Pedido == "sim" ? Agir(Clicar(r.Alvo()), "feito", "Feito.") : Agir("", "perguntar", "Apagar o arquivo de vez?");
        d = await m.Pedir("apaga"); bool espera = d?.Final == Final.Pergunta && c.Barra.Estado == Estado.Confirmar && p.Cliques == 0; d = await m.Pedir("sim");
        Diz(espera && d?.Final == Final.Feito && p.Acertos == 1, $"pergunta antes de agir: esperou sem clicar: {Sim(espera)}, seguiu depois do sim: {Sim(p.Acertos == 1)}");

        // ação impossível volta para o modelo
        await p.Zerar(); string retorno = ""; s.Pensa = r => { if (r.Volta == 0) return Agir("""{"t":"clicar","x":99999,"y":10},{"t":"clicar","x":300,"y":300}""", "feito"); retorno = r.UltimoResultado; return Agir(Clicar(r.Alvo())); };
        d = await m.Pedir("clica fora"); Diz(d?.Final == Final.Feito && p.Cliques == 1 && retorno.Contains("fora da tela"), $"ponto fora da tela: não clicou na borda, o modelo soube e corrigiu: {Sim(p.Acertos == 1)}");
        await p.Zerar(); c.Ajustes.Abrir(); await Task.Delay(150); var nela = Clicar(new(GetSystemMetrics(0) / 2, GetSystemMetrics(1) / 2)); s.Pensa = _ => Agir(nela, "continuar");
        d = await m.Pedir("clica nas suas opções"); c.Ajustes.Fechar(); Diz(d?.Final == Final.Falhou && d.Falar.Contains("bloqueado"), $"insistir em clicar nas janelas do Snapdive: desiste após 4 tentativas: {Sim(d?.Final == Final.Falhou)}");

        // falhas do serviço
        s.PrimeiroMs = 150; s.Pensa = r => Agir(Clicar(r.Alvo()));
        async Task Falha(int[] codigos, bool deveFazer, string texto, string nome) { await p.Zerar(); foreach (var x in codigos) s.Falhas.Enqueue(x); d = await m.Pedir("falha " + nome); s.Falhas.Clear(); bool ok = deveFazer ? d?.Final == Final.Feito && p.Acertos == 1 : d?.Final is Final.Falhou or Final.Limite && p.Cliques == 0 && d.Falar.Contains(texto); Diz(ok, $"{nome}: {(deveFazer ? "tentou de novo e fez" : "avisou \"" + d?.Falar + "\"")}{(ok ? "" : " | veio " + d)}"); }
        int antesMudo = Cerebro.MudoMs; Cerebro.MudoMs = 700; await p.Zerar(); s.Falhas.Enqueue(-3); var trava = System.Diagnostics.Stopwatch.StartNew(); d = await m.Pedir("travou lá"); s.Falhas.Clear(); Cerebro.MudoMs = antesMudo;
        Diz(d?.Final == Final.Feito && p.Acertos == 1 && trava.ElapsedMilliseconds < 3500, $"serviço travado, só dando sinal de vida: pede de novo e termina em {trava.ElapsedMilliseconds} ms");
        await Falha([503], true, "", "serviço fora do ar uma vez"); await Falha([429], true, "", "excesso de pedidos uma vez"); await Falha([-2], true, "", "erro dentro da resposta"); await Falha([-1], true, "", "resposta cortada no meio");
        await Falha([402], false, "saldo", "sem saldo"); Diz(c.Barra.Estado == Estado.Limite, $"barra mostra limite: {c.Barra.Estado}"); await Falha([403], false, "acesso", "modelo sem acesso"); await Falha([503, 503, 503], false, "fora do ar", "serviço fora do ar de vez");
        m.Senha = "errada"; await p.Zerar(); d = await m.Pedir("chave errada"); Diz(d?.Falar.Contains("recusou a chave") == true, $"chave errada: \"{d?.Falar}\"");
        m.Senha = null; c.AoReceber!("sem chave"); await Task.Delay(250); bool menu = c.Menu.IsVisible && c.Barra.Campo.Text == "sem chave" && c.Menu.Protegida; c.Menu.Conexoes.First(r => (string)r.Tag == "openrouter").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); await Task.Delay(250); bool pediu = menu && !c.Menu.IsVisible && c.Chave.IsVisible && c.Chave.Campo.IsKeyboardFocused && c.Chave.Protegida;
        var (certa, _) = await c.Chave.Conferir!(c.Chave.Servico, Simulador.Senha); var (ruim, _) = await c.Chave.Conferir!(c.Chave.Servico, "sk-or-errada");
        c.Barra.Campo.Clear(); c.Chave.Hide(); m.Senha = Simulador.Senha;
        Diz(pediu && certa && !ruim, $"sem chave: abre o menu com o pedido guardado e, ao tocar, a janela da chave, e fora das capturas: {Sim(pediu)}; chave boa aceita e ruim recusada: {Sim(certa && !ruim)}");

        // desenhar explicando, histórico longo
        await p.Zerar(); s.Pensa = _ => Agir("""{"t":"mostrar","forma":"circulo","x":500,"y":400,"rx":60,"ry":40},{"t":"mostrar","forma":"seta","pontos":[700,500,560,410],"cor":"verde"},{"t":"mostrar","forma":"nota","x":720,"y":500,"texto":"É aqui."}""");
        d = await m.Pedir("onde fica?"); Diz(d?.Final == Final.Feito && c.Lousa.Ids.Count == 3 && p.Cliques == 0, $"ensinar desenhando: {c.Lousa.Ids.Count}/3 desenhos e {p.Cliques} cliques"); c.Lousa.Limpar();
        await p.Zerar(); s.PrimeiroMs = 20; s.PedacosPorSegundo = 2000; s.Pensa = r => r.Volta < 18 ? Agir(Clicar(r.Alvo()), "continuar") : Agir(Clicar(r.Alvo())); d = await m.Pedir("dezenove", 30000);
        Diz(d?.Final == Final.Feito && p.Acertos == 19, $"tarefa longa com poda de imagens: {p.Acertos}/19");
        await p.Zerar(); s.Pensa = _ => Agir("""{"t":"esperar","ms":1}""", "continuar"); d = await m.Pedir("sem fim", 60000); Diz(d?.Final == Final.Falhou && d.Falar.Contains("10 vezes"), $"tarefa que nunca acaba: \"{d?.Falar}\"");

        // cérebros trocáveis
        s.PrimeiroMs = 100; s.PedacosPorSegundo = 60; bool todos = true; foreach (var r in Receita.Todas["openrouter"]) { m.Cfg.Cerebro = r.Id; await p.Zerar(); s.Pensa = x => Agir(Clicar(x.Alvo())); d = await m.Pedir("com " + r.Id); todos &= p.Acertos == 1; }
        Diz(todos, $"{Receita.Todas["openrouter"].Length} cérebros aceitos pelo simulador, cada um com seus parâmetros");
        Diz(s.Erros.IsEmpty, "formato dos pedidos segue a documentação" + m.ErrosDoSimulador);
        p.Close();
    }

    // ---------- voz ----------
    /// <summary>Duração da última fala gerada, sem os silêncios das pontas.</summary>
    static double FalaS;
    static string Fala(string pasta, double antes, string texto)
    {
        var cru = IoPath.Combine(pasta, "cru.wav"); var t = new Thread(() =>
        {
            dynamic v = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice")!)!, f = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpFileStream")!)!;
            dynamic pt = v.GetVoices("Language=416", ""); if (pt.Count > 0) v.Voice = pt.Item(0);
            f.Format.Type = 22; f.Open(cru, 3, false); v.AudioOutputStream = f; v.Speak(texto, 0); f.Close();
        }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        var b = File.ReadAllBytes(cru); int d = b.AsSpan().IndexOf("data"u8) + 8; var som = b.AsSpan(d).ToArray();
        int i0 = 0; while (i0 + 1 < som.Length && Math.Abs((int)BitConverter.ToInt16(som, i0)) < 500) i0 += 2;
        int i1 = som.Length - 2; while (i1 > i0 && Math.Abs((int)BitConverter.ToInt16(som, i1)) < 500) i1 -= 2; FalaS = (i1 - i0) / 44100.0;
        var arq = IoPath.Combine(pasta, Guid.NewGuid().ToString("N")[..8] + ".wav"); using var w = new BinaryWriter(File.Create(arq)); byte[] ini = new byte[(int)(antes * 22050) * 2], fim = new byte[22050 * 2 * 20]; int n = ini.Length + som.Length - i0 + fim.Length;
        w.Write("RIFF"u8); w.Write(36 + n); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(22050); w.Write(44100); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(n); w.Write(ini); w.Write(som, i0, som.Length - i0); w.Write(fim);
        return arq;
    }
    static string Falso(string wav) => $"--use-fake-device-for-media-stream --use-file-for-fake-audio-capture=\"{wav}%noloop\" --mute-audio";
    static void Microfone(Cabine c) => ((System.Windows.Automation.Provider.IInvokeProvider)new System.Windows.Automation.Peers.ButtonAutomationPeer(c.Barra.Mic)).Invoke();

    static async Task Vozes(string pasta)
    {
        var p = new Painel(); p.Show(); await Task.Delay(400);
        var wav = Fala(pasta, 3, "Por favor, clique no alvo verde que está na tela agora mesmo, e depois escreva o resultado no campo de baixo.");

        // pedido curto
        using (var m = new Mesa(pasta, Falso(wav)))
        {
            var (s, c, k) = (m.S, m.C, m.K); await p.Zerar(); s.PrimeiroMs = 900;
            s.Roteiro = new([(300, "clica"), (600, " no"), (900, " alvo"), (1200, " verde")], 1700); string pedido = "";
            s.Pensa = r => { pedido = r.Pedido; return Agir(Clicar(r.Alvo()), "feito", "Cliquei no verde."); };
            var abre = Stopwatch.StartNew(); Microfone(c); bool ligou = await Ate(() => k.VozLigada, 15000); double t0 = abre.Elapsed.TotalSeconds; bool ouvindo = c.Barra.Estado == Estado.Ouvindo;
            Diz(ligou && ouvindo, $"voz liga em {t0:F1} s, barra ouvindo: {Sim(ouvindo)}, som: {k.Som?.Detalhes}"); if (!ligou) { Diz(false, "aviso: " + c.Barra.Aviso); p.Close(); return; }
            bool chegou = await Ate(() => s.FalaComecou != 0, 9000); Diz(chegou, $"áudio do microfone chega ao modelo: {s.Audios} pedaços");
            bool fez = await Ate(() => p.Acertos == 1, 9000); bool falou = await Ate(() => k.Som?.Tocando == true, 3000); await Ate(() => !k.Agente.Ocupado, 3000);
            double reacao = Ms(s.FalaComecou, k.Agente.PrimeiraAcao) - 1200, depois = Ms(s.DelegouEm, k.Agente.PrimeiraAcao);
            Diz(fez && pedido == "clica no alvo verde" && s.Pensou == 1, $"fala vira clique: \"{pedido}\", {p.Acertos}/1, {s.Pensou} consulta ao cérebro");
            Diz(reacao < 2000, $"pedido curto: age {reacao / 1000:F1} s depois da última palavra e {depois / 1000:F1} s depois da delegação (cérebro simulado em {s.PrimeiroMs} ms). Linha do tempo após a última palavra: pedido ao cérebro {Ms(s.FalaComecou, s.PediuEm) - 1200:F0} ms, delegação {Ms(s.FalaComecou, s.DelegouEm) - 1200:F0}, primeiro texto {Ms(s.FalaComecou, s.PrimeiroEm) - 1200:F0}, ação completa {Ms(s.FalaComecou, s.PrimeiraAcaoEm) - 1200:F0}, agiu {reacao:F0}");
            bool idOk = s.Contados.Any(x => x.EmVoz && x.Texto == "Cliquei no verde." && x.Id != null); Diz(falou && idOk, $"resposta volta para a voz e toca no alto-falante: {Sim(falou && idOk)}");
            await Ate(() => k.Som?.Tocando == false, 4000); m.Cfg.MinutosSemFala = 0.02; bool desligou = await Ate(() => !k.VozLigada, 5000); await Ate(() => s.Fechadas == 1, 3000);
            Diz(desligou && s.Fechadas == 1 && c.Barra.Estado == Estado.Pronto, $"sem fala, a voz desliga sozinha e encerra a cobrança: {Sim(desligou && s.Fechadas == 1)}");
            Diz(s.Erros.IsEmpty, "formato da voz segue a documentação" + m.ErrosDoSimulador);
        }

        if (_soCurto) { p.Close(); return; }
        // pedido longo: começa no meio da fala, recebe o resto, para por voz
        using (var m = new Mesa(pasta, Falso(wav)))
        {
            var (s, c, k) = (m.S, m.C, m.K); await p.Zerar(); s.PrimeiroMs = 900; var pedidos = new List<string>();
            s.Roteiro = new([(300, "desenha"), (600, " uns traços"), (900, " na tela"), (1400, " e depois"), (4600, " clica"), (4900, " no verde"), (8200, " para")], 1100);
            s.Pensa = r => { lock (pedidos) pedidos.Add(r.Pedido); return r.Usuario.Any(u => u.Contains("no verde")) ? Agir(r.Volta == 0 ? Clicar(r.Alvo()) : Tracos(24, 420), "continuar", r.Volta == 0 ? "Achei o verde, vou continuar os traços agora." : "") : Agir(Tracos(12), "continuar"); };
            Microfone(c); await Ate(() => k.VozLigada, 15000); await Ate(() => s.FalaComecou != 0, 9000);
            await Ate(() => k.Agente.PrimeiraAcao != 0, 9000); double inicio = Ms(s.FalaComecou, k.Agente.PrimeiraAcao) / 1000; bool verde = await Ate(() => p.Acertos == 1, 9000);
            Diz(inicio < 3.5, $"pedido longo: começa a agir {inicio:F1} s depois do início da fala, ainda ouvindo (meta 3,5 s)"); Diz(verde, $"o resto da fala corrige a tarefa em andamento: {Sim(verde)}");
            await Ate(() => k.Som?.Tocando == true, 1500); await Task.Delay(8200 - (int)Math.Min(8100, Ms(s.FalaComecou, Stopwatch.GetTimestamp()))); var q = Stopwatch.StartNew(); bool parou = await Ate(() => !k.Agente.Ocupado, 3000); double tp = q.Elapsed.TotalMilliseconds;
            Diz(parou && k.Ultimo?.Final == Final.Parado && tp < 700, $"dizer \"para\": parou {tp:F0} ms depois da palavra, voz continua ligada: {Sim(k.VozLigada)}");
            Diz(s.Erros.IsEmpty, "formato segue a documentação" + m.ErrosDoSimulador);
        }

        // falar por cima, recusa do servidor
        using (var m = new Mesa(pasta, Falso(wav)))
        {
            var (s, c, k) = (m.S, m.C, m.K); await p.Zerar(); s.Falhas.Enqueue(403); Microfone(c); await Task.Delay(300); await Ate(() => c.Barra.Aviso != "Ligando a voz…", 15000);
            Diz(!k.VozLigada && c.Barra.Aviso.Contains("acesso"), $"chave sem acesso à voz: \"{c.Barra.Aviso}\"");
            s.Roteiro = new([(1500, "espera"), (1700, " aí"), (1900, " um pouco")], null); Microfone(c); await Ate(() => k.VozLigada, 15000);
            var som = k.Som; var longo = Convert.ToBase64String(new byte[24000 * 2 * 8]); await Ate(() => s.FalaComecou != 0, 9000); som?.Tocar(longo); await Task.Delay(700); bool tocava = som?.Tocando == true;
            await Ate(() => som?.Tocando == false, 3500); double calou = Ms(s.FalaComecou, Stopwatch.GetTimestamp());
            Diz(tocava && calou < 2300, $"falar por cima cala o Snapdive {calou - 1700:F0} ms depois da segunda palavra");
            await Task.Delay(1500); Diz(p.Cliques == 0 && !k.Agente.Ocupado, "conversa sem delegação não mexe no PC"); Microfone(c); await Task.Delay(300); Diz(!k.VozLigada && c.Barra.Estado == Estado.Pronto, "botão desliga a voz");
        }

        // modelo que vê e age sozinho
        using (var m = new Mesa(pasta, Falso(wav), "duplex"))
        {
            var (s, c, k) = (m.S, m.C, m.K); await p.Zerar(); int w = GetSystemMetrics(0), h = GetSystemMetrics(1); double e = c.Barra.Escala;
            s.ChamadaDireta = (Agir(Clicar(new((int)Math.Round(324 * e * 1000 / w), (int)Math.Round(544 * e * 1000 / h))), "continuar"), 1200);
            Microfone(c); bool ligou = await Ate(() => k.VozLigada, 15000); int q0 = s.Quadros; await Task.Delay(3000); int qs = s.Quadros - q0; bool fez = await Ate(() => p.Acertos == 1 && !s.Resultados.IsEmpty, 9000);
            Diz(ligou && fez && s.Resultados.First().StartsWith("Feitas 1 de 1"), $"Gemini direto: clique em escala 0 a 1000 acertou {p.Acertos}/1, resultado devolvido: {s.Resultados.FirstOrDefault()}");
            Diz(qs is >= 2 and <= 4, $"tela enviada {qs} vezes em 3 s"); Diz(s.Erros.IsEmpty, "formato segue a documentação" + m.ErrosDoSimulador);
        }
        p.Close();
    }
}
