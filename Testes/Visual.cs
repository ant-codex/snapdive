using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Snapdive.Interface;
using Snapdive.Motor;
using static Snapdive.Motor.Win32;
namespace Snapdive.Testes;

/// <summary>Prova da etapa 2. Um painel liso cobre a tela: nada seu aparece nas capturas nem recebe os cliques.</summary>
public static class Visual
{
    static readonly StringBuilder Linhas = new();
    static int _falhas;
    static void Diz(bool ok, string s) { if (!ok) _falhas++; Linhas.AppendLine((ok ? "PASSOU  " : "FALHOU  ") + s); }
    static string Sim(bool b) => b ? "sim" : "não";

    public static int Rodar(string saida, string? foto)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var pasta = Directory.CreateTempSubdirectory("snapdive-teste-");
        app.Startup += async (_, _) =>
        {
            try { await Tudo(Path.Combine(pasta.FullName, "config.json"), foto); }
            catch (Exception e) { Diz(false, e.ToString()); }
            app.Shutdown();
        };
        app.Run();
        pasta.Delete(true);
        File.WriteAllText(saida, Linhas.ToString());
        return _falhas == 0 ? 0 : 1;
    }

    static void Usuario(params Entrada[] e) => SendInput((uint)e.Length, e, 40);
    static void Teclas(params ushort[] t) => Usuario([.. t.Select(v => new Entrada { Tipo = 1, Tecla = v }), .. t.Reverse().Select(v => new Entrada { Tipo = 1, Tecla = v, TeclaFlags = 2 })]);
    static void Clicar() => Usuario(new Entrada { MouseFlags = 2 }, new Entrada { MouseFlags = 4 });

    static bool Acima(nint h, nint outra) { for (int i = 0; h != 0 && i < 5000; i++) if ((h = GetWindow(h, 2)) == outra) return true; return false; }

    [DllImport("user32.dll")] static extern bool GetIconInfo(nint h, out Icone i);
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref Atual a);
    [DllImport("gdi32.dll")] static extern int GetBitmapBits(nint b, int n, byte[] dados);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o);
    struct Icone { public int Tipo, X, Y; public nint Mascara, Cor; }
    struct Atual { public int Tamanho, Flags; public nint Cursor; public Ponto Em; }
    /// <summary>Os pixels do cursor que está na tela agora.</summary>
    static byte[] Cursor()
    {
        var t = new Atual { Tamanho = Marshal.SizeOf<Atual>() }; if (!GetCursorInfo(ref t) || !GetIconInfo(t.Cursor, out var i)) return [];
        var b = new byte[128 * 128 * 4]; int n = GetBitmapBits(i.Cor != 0 ? i.Cor : i.Mascara, b.Length, b); DeleteObject(i.Cor); DeleteObject(i.Mascara); return [(byte)i.X, (byte)i.Y, .. b[..n]];
    }

    const string Meu = "Ctrl+Alt+Shift+F8";

    static async Task Tudo(string config, string? foto)
    {
        int cliques = 0;
        var texto = new TextBox { Width = 500, Height = 60, FontSize = 16, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(60) };
        var fundo = new Window { Title = "Snapdive · teste visual", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, WindowState = WindowState.Maximized, Topmost = true, Background = new SolidColorBrush(Color.FromRgb(86, 104, 120)), Content = new Grid { Children = { texto } } };
        fundo.PreviewMouseLeftButtonDown += (_, _) => cliques++;
        fundo.Show(); fundo.Activate(); texto.Focus();
        nint alvo = new WindowInteropHelper(fundo).Handle;
        await Task.Delay(500);
        var cfg = Config.Abrir(config); bool deFabrica = cfg.Atalho == "Ctrl+Alt+Enter" && !cfg.FalaRespostas && cfg.AbrirOuvindo; cfg.Atalho = Meu; using var c = new Cabine(cfg);      // atalho só do teste: não briga com um Snapdive aberto
        int w = GetSystemMetrics(0), a = GetSystemMetrics(1);

        // atalho e foco
        Diz(deFabrica && c.AtalhoAtual == Meu, $"atalho registrado: {c.AtalhoAtual ?? "nenhum"}; de fábrica é Ctrl+Alt+Enter e já ouvindo, sem respostas faladas: {Sim(deFabrica)}");
        Teclas(17, 18, 16, 0x77); await Task.Delay(350);
        bool abriu = c.Barra.IsVisible && c.Barra.Campo.IsKeyboardFocused && GetForegroundWindow() == c.Barra.Alca;
        Teclas(17, 18, 16, 0x77); await Task.Delay(350);
        Diz(abriu && !c.Barra.IsVisible && GetForegroundWindow() == alvo, $"atalho abre com o cursor no campo: {Sim(abriu)}, fecha e devolve o foco: {Sim(!c.Barra.IsVisible && GetForegroundWindow() == alvo)}");
        using (var outro = new Atalho())
        {
            bool tomou = outro.Trocar("Ctrl+Alt+Shift+F10"), recusou = !c.TrocarAtalho("Ctrl+Alt+Shift+F10");
            Diz(tomou && recusou && c.AtalhoAtual == Meu, $"atalho ocupado é recusado e o antigo continua: {Sim(recusou && c.AtalhoAtual == Meu)}");
        }
        bool trocou = c.TrocarAtalho("Ctrl+Alt+Shift+F9"); var lido = Config.Abrir(config).Atalho; c.TrocarAtalho(Meu);
        Diz(trocou && lido == "Ctrl+Alt+Shift+F9", $"trocar atalho funciona e fica salvo: {Sim(trocou && lido == "Ctrl+Alt+Shift+F9")}");

        c.Abrir(); await Task.Delay(200); c.Barra.GravarAtalho(); await Task.Delay(100);
        Teclas(17, 18, 16, 0x78); await Task.Delay(250); var gravado = c.AtalhoAtual; c.TrocarAtalho(Meu);
        Diz(gravado == "Ctrl+Alt+Shift+F9", $"gravar atalho pelo teclado: {gravado}");
        await Task.Delay(200); double esc = c.Barra.Escala; var ca = c.Barra.Area; var wa = SystemParameters.WorkArea;
        Diz(c.Barra.Expandida && Math.Abs(ca.Left + ca.Width / 2 - wa.Left - wa.Width / 2) <= 1 && ca.Top < wa.Top + 20 && ca.Height < 90, $"campo de digitar abre na própria pílula, no topo: {ca.Width:F0}x{ca.Height:F0} em {ca.Left:F0},{ca.Top:F0}");
        fundo.Activate(); texto.Focus(); await Task.Delay(300); ca = c.Barra.Area; double x0 = ca.Left; var pega = new Pt((int)((ca.Left + 9) * esc), (int)((ca.Top + ca.Height / 2) * esc));
        Maos.Mover(pega); await Task.Delay(80); bool naBarra = WindowFromPoint(new() { X = pega.X, Y = pega.Y }) == c.Barra.Alca;
        if (naBarra)
        {
            Usuario(new Entrada { MouseFlags = 2 }); await Task.Delay(80);
            for (int i = 1; i <= 10; i++) { Maos.Mover(new(pega.X - i * 12, pega.Y + i * 6)); await Task.Delay(15); }
            Usuario(new Entrada { MouseFlags = 4 }); await Task.Delay(200);
        }
        double andou = x0 - c.Barra.Area.Left; var salvo = Config.Abrir(config).PilulaX;
        Diz(Math.Abs(andou * esc - 120) <= 2 && salvo is { } sx && Math.Abs(sx - c.Barra.Area.Left - c.Barra.Area.Width / 2) < 1 && !c.Barra.Expandida, $"arrastar a pílula: andou {andou * esc:F0}/120 px, posição salva: {Sim(salvo != null)}");
        var toque = c.Barra.Area; Maos.Mover(new((int)((toque.Left + 20) * esc), (int)((toque.Top + toque.Height / 2) * esc))); await Task.Delay(80); Clicar(); await Task.Delay(300); var aberta = c.Barra.Area;
        Diz(c.Barra.Expandida && c.Barra.Campo.IsKeyboardFocused && Math.Abs(aberta.Left + aberta.Width / 2 - toque.Left - toque.Width / 2) <= 1, $"tocar na pílula abre o campo no mesmo lugar: {toque.Width:F0} vira {aberta.Width:F0}"); cfg.PilulaX = cfg.PilulaY = null;

        // desenhos não bloqueiam clique, barra não rouba foco, avião no ponto certo
        c.Abrir(); await Task.Delay(200); fundo.Activate(); texto.Focus(); await Task.Delay(250); var pa = c.Barra.Area;
        Diz(!c.Barra.Expandida && pa.Height < 50 && pa.Top < wa.Top + 20 && Math.Abs(pa.Left + pa.Width / 2 - wa.Left - wa.Width / 2) <= 1, $"clicar fora encolhe para a pílula no topo: {pa.Width:F0}x{pa.Height:F0} em {pa.Left:F0},{pa.Top:F0}");
        var centro = new Pt(w / 2, a / 2);
        int id1 = c.Lousa.Desenhar(new Circulo(centro, 160, 100)), id2 = c.Lousa.Desenhar(new Nota(new(w / 2 + 260, a / 2), "Nota de teste"));
        await Task.Delay(600);
        bool topo = Acima(c.Barra.Alca, alvo) && Acima(c.Lousa.Alca, alvo);
        fundo.Topmost = false; fundo.Topmost = true; Teclas(17, 18, 16, 0x77); await Task.Delay(250); fundo.Activate(); texto.Focus(); await Task.Delay(250);
        topo &= Acima(c.Barra.Alca, alvo) && Acima(c.Lousa.Alca, alvo) && GetForegroundWindow() == alvo;
        Diz(topo, $"barra e desenhos ficam sobre outra janela fixa no topo: {Sim(topo)}");
        var sobre = new Pt(centro.X + 160, centro.Y);
        GetCursorPos(out var antes); cliques = 0;
        var t = texto.PointToScreen(new(30, 30));
        var fim = await c.Executar("Teste", [[new Clique(sobre), new Clique(new((int)t.X, (int)t.Y)), new Digitar("ação ok"), new Esperar(150)]]);
        GetCursorPos(out var depois); await Task.Delay(150);
        Diz(fim == Fim.Completo && cliques == 2 && texto.Text == "ação ok", $"clique atravessa o desenho: {cliques}/2, texto chegou no programa: {Sim(texto.Text == "ação ok")}, fim: {fim}");
        Diz(antes.X == depois.X && antes.Y == depois.Y, $"mouse volta para onde estava: {Sim(antes.X == depois.X && antes.Y == depois.Y)}");

        // um ponteiro só: o cursor do Windows ganha o desenho e volta igual
        Maos.Mover(new(80, a / 2)); await Task.Delay(120); var normal = Cursor(); byte[] vestido = [];
        var noMeio = c.Executar("Cursor", [[new Clique(new(90, a / 2)), new Esperar(400)]]); await Task.Delay(260); vestido = Cursor(); await noMeio; await Task.Delay(120); var voltou = Cursor();
        Diz(normal.Length > 0 && !vestido.SequenceEqual(normal) && voltou.SequenceEqual(normal), $"um ponteiro só: muda enquanto trabalha: {Sim(!vestido.SequenceEqual(normal))}, volta idêntico: {Sim(voltou.SequenceEqual(normal))}");

        // ritmo com o cursor trocado
        List<Acao> tracos = [.. Enumerable.Range(0, 30).Select(i => (Acao)new Traco([new(200 + i % 10 * 60, 200 + i / 10 * 60), new(240 + i % 10 * 60, 220 + i / 10 * 60)]))];
        cliques = 0; var rel = Stopwatch.StartNew(); fim = await c.Executar("Ritmo", [tracos]); double s = rel.Elapsed.TotalSeconds; await Task.Delay(100);
        Diz(fim == Fim.Completo && cliques == 30 && s < 2.9, $"ritmo com o cursor do Snapdive: {cliques}/30 traços em {s:F2} s (previsto ~2,3 s)");

        // parar, usuário assume, Esc duplo, trava da barra
        async Task<(Fim, double)> Interromper(Action como)
        {
            var tarefa = c.Executar("Longa", [tracos, tracos]); await Task.Delay(500);
            var q = Stopwatch.StartNew(); como(); var f = await tarefa; return (f, q.Elapsed.TotalMilliseconds);
        }
        var (f1, m1) = await Interromper(() => ((IInvokeProvider)new ButtonAutomationPeer(c.Barra.Parar)).Invoke());
        Diz(f1 == Fim.Parado && c.Barra.IsVisible && c.Barra.Estado == Estado.Pronto && m1 < 100, $"botão parar: {f1} em {m1:F0} ms, barra continua: {Sim(c.Barra.IsVisible)}");
        var (f2, m2) = await Interromper(() => Usuario(new Entrada { Dx = 14, Dy = 9, MouseFlags = 1 }));
        bool controle = c.Barra.Estado == Estado.VoceNoControle, meu = Cursor().SequenceEqual(normal); await Task.Delay(1900);
        Diz(f2 == Fim.Usuario && controle && meu && c.Barra.Estado == Estado.Pronto && m2 < 100, $"mexer no mouse: {f2} em {m2:F0} ms, mostrou você no controle: {Sim(controle)}, cursor voltou na hora: {Sim(meu)}, voltou a pronto: {Sim(c.Barra.Estado == Estado.Pronto)}");
        var (f3, m3) = await Interromper(() => { Teclas(27); Teclas(27); });
        Diz(f3 == Fim.Parado && m3 < 100, $"Esc duas vezes: {f3} em {m3:F0} ms");
        double e = c.Barra.Escala;
        var pil = c.Barra.Area; cliques = 0; var sob = new Pt((int)((pil.Left + pil.Width / 2) * e), (int)((pil.Top + pil.Height / 2) * e)); double topoDela = 0;
        var tf4 = c.Executar("Embaixo da pílula", [[new Clique(sob), new Esperar(250)]]); await Task.Delay(250); topoDela = c.Barra.Area.Top; var f4 = await tf4; await Task.Delay(100);
        Diz(f4 == Fim.Completo && cliques == 1 && topoDela > a / e / 2 && c.Barra.Area.Top < 40, $"alvo embaixo da pílula: ela sai da frente, o clique chega no programa ({cliques}/1) e ela volta ao topo: {Sim(c.Barra.Area.Top < 40)}");
        c.Ajustes.Abrir(); await Task.Delay(200); f4 = await c.Executar("Proibido", [[new Clique(new(w / 2, a / 2))]]); c.Ajustes.Fechar();
        Diz(f4 == Fim.Bloqueado, $"agente não consegue clicar nas janelas do Snapdive: {f4}");

        // apagar um desenho com o mouse
        c.Lousa.Apagar(id2); id2 = c.Lousa.Desenhar(new Nota(new(w / 2 + 260, a / 2), "Nota de teste")); await Task.Delay(300);
        Maos.Mover(new(w / 2 + 290, a / 2 + 18)); await Task.Delay(350);
        bool surgiu = c.Lousa.Borracha.Alvo == id2 && c.Lousa.Borracha.IsVisible;
        GetWindowRect(c.Lousa.Borracha.Alca, out var rb);
        if (surgiu) { Maos.Mover(new((rb.E + rb.D) / 2, (rb.T + rb.B) / 2)); await Task.Delay(120); Clicar(); await Task.Delay(250); }
        Diz(surgiu && c.Lousa.Ids.SequenceEqual([id1]), $"apagar um desenho com o mouse: botão surgiu {Sim(surgiu)}, sobrou só o outro {Sim(c.Lousa.Ids.SequenceEqual([id1]))}");

        // fora das capturas
        Maos.Mover(new(80, a / 2));
        using var tela = new Tela();
        async Task<Quadro> Foto() { for (int i = 0; i < 60; i++) { fundo.Background = new SolidColorBrush(Color.FromRgb(86, 104, (byte)(119 + i % 2))); await Task.Delay(40); if (i > 4 && tela.Capturar(100) is { } q) return q; } throw new TimeoutException("sem quadro novo"); }
        static int Conta(Quadro q, Color k) { int n = 0; for (int i = 0; i < q.Bgra.Length; i += 4) if (Math.Abs(q.Bgra[i + 2] - k.R) < 14 && Math.Abs(q.Bgra[i + 1] - k.G) < 14 && Math.Abs(q.Bgra[i] - k.B) < 14) n++; return n; }
        int oculto = Conta(await Foto(), Tema.Roxo);
        foreach (var j in new JanelaFlutuante[] { c.Barra, c.Lousa, c.Ponteiro }) j.EmCapturas = true;
        await Task.Delay(200); c.Menu.EmCapturas = c.Ajustes.EmCapturas = true; var solta = await Foto(); int visivel = Conta(solta, Tema.Roxo);
        Diz(oculto == 0 && visivel > 500, $"fora das capturas: {oculto} pontos roxos escondido, {visivel} quando liberado");
        c.Menu.Abrir(c.Barra.Area); await Task.Delay(250); var menu = await Foto(); c.Menu.Fechar(); c.Ajustes.Abrir(); await Task.Delay(250); var opcoes = await Foto(); c.Ajustes.Fechar(); await Task.Delay(100);
        int azuis = new[] { solta, menu, opcoes }.Sum(q => Conta(q, Color.FromRgb(47, 140, 255)) + Conta(q, Color.FromRgb(146, 199, 249))), claros = Conta(menu, Tema.Claro) + Conta(opcoes, Tema.Claro);
        Diz(azuis == 0 && claros > 100, $"pílula, menu e configurações: {azuis} pontos do azul antigo, {claros} do roxo claro");

        // custo parado e animado
        async Task<double> Cpu() { var p = Process.GetCurrentProcess(); var x = p.TotalProcessorTime; await Task.Delay(2500); p.Refresh(); return (p.TotalProcessorTime - x).TotalMilliseconds / 25; }
        c.Barra.Definir(Estado.Pronto); GC.Collect(); GC.WaitForPendingFinalizers(); await Task.Delay(1500); double parado = await Cpu();
        c.Barra.Definir(Estado.Trabalhando, "Medindo"); double animado = await Cpu(); c.Barra.Definir(Estado.Pronto); await Task.Delay(300); double parado2 = await Cpu();
        Diz(parado < 5 && parado2 < 5 && animado < 25, $"uso de um núcleo: {parado:F1}% e {parado2:F1}% parado com desenho (antes e depois), {animado:F1}% trabalhando");

        c.Lousa.Limpar(); c.Abrir(); await Task.Delay(300);
        if (GetForegroundWindow() == c.Barra.Alca) { Teclas(0x44); Teclas(0x45); Teclas(0x4D); Teclas(0x4F); await Task.Delay(80); Teclas(13); }
        await Task.Delay(300); bool rodando = c.Barra.Estado == Estado.Trabalhando;
        for (int i = 0; i < 80 && c.Barra.Estado == Estado.Trabalhando; i++) await Task.Delay(100);
        fim = rodando && c.Barra.Estado == Estado.Pronto ? Fim.Completo : Fim.Parado; int nd = c.Lousa.Ids.Count;
        Diz(fim == Fim.Completo && nd == 4, $"digitar demo e Enter: {fim}, {nd}/4 desenhos");

        if (foto != null)
        {
            texto.Text = ""; c.Lousa.Limpar(); foreach (var j in new JanelaFlutuante[] { c.Barra, c.Lousa, c.Cartao, c.Ajustes, c.Balao, c.Menu }) j.EmCapturas = true;
            async Task Guarda(string n) { await Task.Delay(400); File.WriteAllBytes(foto + n + ".jpg", (await Foto()).Jpeg(90)); }
            c.Barra.Definir(Estado.Pronto); c.Barra.MostrarMicrofone(true); c.Barra.Definir(Estado.Ouvindo); await Guarda("-0pilula"); c.Falar("Back in Black, claro. Esse riff do Angus Young abre qualquer porta. Quer que eu aumente o volume?", new(1100, 420)); await Guarda("-0balao"); c.CalarBalao(); c.Barra.MostrarMicrofone(false); c.Barra.Definir(Estado.Pronto); c.Abrir(); await Guarda("-1campo");
            c.Barra.Campo.Text = "Coloca a música do filme Homem de Ferro"; c.Barra.MostrarMicrofone(true); c.Barra.Definir(Estado.Ouvindo); await Guarda("-2ouvindo"); c.Barra.Campo.Clear(); fundo.Activate(); await Guarda("-3pilulavoz"); c.Barra.MostrarMicrofone(false);
            c.Barra.Definir(Estado.Trabalhando, "Tocando Back in Black"); c.Lousa.Desenhar(new Circulo(new(330, 330), 90, 60)); c.Lousa.Desenhar(new Seta(new(620, 520), new(430, 360))); c.Lousa.Desenhar(new Nota(new(630, 500), "Clique aqui para abrir as camadas.")); await Guarda("-4trabalhando"); c.Lousa.Limpar();
            c.Barra.Definir(Estado.Confirmar, "Responda sim ou não"); c.Cartao.Abrir(c.Barra, "Enviar esta mensagem?", "Para João: chego às 8.", "Enviar", _ => { }); await Guarda("-5pergunta"); c.Cartao.Fechar();
            c.Barra.Perguntar("Achei duas contas abertas no navegador. Uso a pessoal ou a do trabalho?"); await Guarda("-6aberta"); c.Barra.Definir(Estado.Pronto); c.Barra.Expandir(false);
            File.WriteAllBytes(foto + "-cursor.png", Ponteiro.Desenhar(128)[4..]);
        }
        fundo.Close();
    }
}
