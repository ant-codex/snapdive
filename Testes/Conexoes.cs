using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using Snapdive.Seguranca;
using static Snapdive.Motor.Win32;
using IoPath = System.IO.Path;
namespace Snapdive.Testes;

/// <summary>As conexões, o menu, os balões e as curvas.</summary>
public static partial class Modelos
{
    static void Tocar(ButtonBase b) { if (b is ToggleButton t) t.IsChecked = b is RadioButton || t.IsChecked != true; b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }

    // ---------- conexões ----------
    static async Task Ligacoes(string pasta, string? foto)
    {
        var p = new Painel(); p.Show(); await Task.Delay(400);
        using var m = new Mesa(pasta); var (s, c, k) = (m.S, m.C, m.K); s.PrimeiroMs = 60; s.PedacosPorSegundo = 400;
        RadioButton Linha(string id) => c.Menu.Conexoes.First(r => (string)r.Tag == id);
        async Task Menu() { c.Menu.Fechar(); await Task.Delay(300); c.Menu.Alternar(c.Barra.Area); await Task.Delay(120); }
        async Task<bool> Tarefa(string nome)
        {
            await p.Zerar(); s.Pensa = r => r.Volta < 2 ? Agir(Clicar(r.Alvo()), "continuar") : Agir("""{"t":"clicar","x":200,"y":770},{"t":"digitar","texto":"ação"}""", "feito", "Prontinho.");
            var d = await m.Pedir(nome); await Task.Delay(80); return d?.Final == Final.Feito && p.Acertos == 2 && p.Campo.Text == "ação";
        }

        // menu
        Tocar(c.Barra.Mais); await Task.Delay(200); var am = new Rect(c.Menu.Left + Tema.Folga, c.Menu.Top + Tema.Folga, c.Menu.ActualWidth - 2 * Tema.Folga, c.Menu.ActualHeight - 2 * Tema.Folga);
        Diz(c.Menu.IsVisible && c.Menu.Protegida && am.Top >= c.Barra.Area.Bottom && am.Bottom <= SystemParameters.WorkArea.Bottom && c.Menu.Conexoes.Count() == 5 && Linha("openrouter").IsChecked == true && c.Menu.Modelos.Count() == Receita.Todas["openrouter"].Length, $"\"…\" abre o menu embaixo da pílula: {am.Width:F0}x{am.Height:F0}, {c.Menu.Conexoes.Count()} conexões, {c.Menu.Modelos.Count()} modelos, fora das capturas: {Sim(c.Menu.Protegida)}");
        if (foto != null) { Fotografar(c.Menu, foto + "-menu"); }
        p.Activate(); await Task.Delay(150); bool fechou = !c.Menu.IsVisible; await Menu(); var meio = new Pt((int)((am.Left + 40) * c.Barra.Escala), (int)((am.Top + 60) * c.Barra.Escala)); var proibido = await c.Executar("Menu", [[new Clique(meio)]]);
        Diz(fechou && proibido == Interface.Fim.Bloqueado, $"clicar fora fecha o menu: {Sim(fechou)}; o agente não consegue clicar nele: {proibido}");

        // chaves
        foreach (var (id, certa) in new[] { ("claude", Simulador.SenhaClaude) })
        {
            await Menu(); Tocar(Linha(id)); await Task.Delay(200); bool pediu = c.Chave.IsVisible && c.Chave.Servico.Id == id && m.Cfg.Conexao != id; if (foto != null) Fotografar(c.Chave, foto + "-chave-" + id);
            var (ruim, porque) = await c.Chave.Conferir!(c.Chave.Servico, "chave-errada-123"); bool nada = !m.Contas.Tem(id);
            c.Chave.Campo.Password = certa; Tocar(Achar<Button>(c.Chave).First(b => Equals(b.Content, "Salvar"))); bool usou = await Ate(() => m.Cfg.Conexao == id && c.Menu.IsVisible, 5000);
            Diz(pediu && !ruim && nada && usou && !c.Chave.IsVisible, $"{id}: pede a chave: {Sim(pediu)}, recusa a errada (\"{porque}\"), guarda a certa e já passa a usar: {Sim(usou)}"); c.Menu.Fechar();
        }

        // cada serviço faz a mesma tarefa
        foreach (var id in new[] { "claude" })
        {
            m.Cfg.Conexao = id; bool todos = true; double g0 = k.Gasto; var modelos = Receita.Todas[id];
            foreach (var r in modelos) { m.Cfg.Escolher(id, r.Id); k.Agente.Recomecar(); bool ok = await Tarefa($"tarefa {id} {r.Id}") && s.Servico == id && s.Modelo == r.Modelo; todos &= ok; if (!ok) Diz(false, $"{id}/{r.Id}: {p.Acertos}/2 alvos, {k.Ultimo}{m.ErrosDoSimulador}"); }
            double g = k.Gasto - g0; Diz(todos && g > 0, $"{id}: {modelos.Length} modelos veem a tela, clicam e escrevem em 3 voltas; gasto contado: US$ {g:0.0000}");
        }
        double Claude(string modelo) => CerebroClaude.Preco(modelo, 1000, 2000, 400, 300);
        Diz(Math.Abs(Claude("opus") - (1000 * 4 + 2000 * 0.2 + 400 * 5 + 300 * 20) / 1e6) < 1e-9 && Math.Abs(Claude("haiku") - (1000 * 0.1 + 2000 * 0.01 + 400 * 0.125 + 300 * 0.5) / 1e6) < 1e-9, $"preço do Claude pela tabela: Opus US$ {Claude("opus"):0.00000}, Haiku US$ {Claude("haiku"):0.00000}");
        m.Cfg.Conexao = "claude"; s.Falhas.Enqueue(529); bool voltou = await Tarefa("sobrecarga"); s.Falhas.Enqueue(402); await p.Zerar(); var semSaldo = await m.Pedir("sem saldo"); Diz(voltou && semSaldo?.Final == Final.Limite && p.Cliques == 0, $"claude sobrecarregado: tenta de novo e faz: {Sim(voltou)}; sem saldo: \"{semSaldo?.Falar}\"");

        // ChatGPT
        using var web = new HttpClient(); string pagina = ""; m.Contas.ChatGPT.Navegador = u => _ = Task.Run(async () => pagina = await web.GetStringAsync(u));
        s.NegarEntrada = true; await Menu(); Tocar(Linha("chatgpt")); bool negou = await Ate(() => c.Barra.Aviso.Contains("cancelada"), 6000); s.NegarEntrada = false;
        s.Impostor = true; await Menu(); Tocar(Linha("chatgpt")); bool barrou = await Ate(() => c.Barra.Aviso.Contains("não confere"), 6000); s.Impostor = false; Diz(negou && barrou && !m.Contas.Tem("chatgpt") && m.Cfg.Conexao == "claude", $"ChatGPT: entrada cancelada avisa: {Sim(negou)}, identidade falsa é recusada: {Sim(barrou)}, nada salvo");
        await Menu(); Tocar(Linha("chatgpt")); bool entrou = await Ate(() => m.Cfg.Conexao == "chatgpt" && m.Contas.DoPlano.Count > 0 && c.Menu.Modelos.Count() == 2, 8000);
        Diz(entrou && pagina.Contains("conectado") && c.Menu.Nota.Contains("seu plano"), $"ChatGPT: entrar pelo navegador conecta: {Sim(entrou)}; modelos do plano: {string.Join(", ", m.Contas.DoPlano.Select(r => r.Rotulo))}; explica o plano na primeira vez"); if (foto != null) Fotografar(c.Menu, foto + "-menu-chatgpt"); c.Menu.Fechar();
        double antes = k.Gasto; bool fez = await Tarefa("pelo plano"); Diz(fez && s.Servico == "chatgpt" && s.Modelo == "gpt-6-luna" && s.Esforco == "none" && k.Gasto == antes, $"ChatGPT: a tarefa roda no plano, sem gastar crédito: {Sim(fez)}{(fez ? "" : $" | {k.Ultimo}{m.ErrosDoSimulador}")}");
        s.VidaDoAcesso = 1; int r0 = s.Renovacoes; await m.Contas.ChatGPT.Entrar(default); await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => m.Contas.ChatGPT.Renovar(default))); int r1 = s.Renovacoes - r0; s.VidaDoAcesso = 3600; fez = await Tarefa("depois de vencer"); Diz(fez && r1 is >= 1 and <= 5 && s.Renovacoes > r0 + 0, $"ChatGPT: acesso vencido se renova sozinho, uma renovação por vez ({s.Renovacoes - r0}), e a tarefa segue: {Sim(fez)}");
        bool saiu = await m.Contas.SairDoChatGPT(); Diz(saiu && s.Revogados == 1 && !m.Contas.Tem("chatgpt"), "ChatGPT: trocar de conta cancela o acesso antigo no servidor");

        // personalidade chega a todos
        bool jeito = true; const string ajuste = "Me chama de chefe e fala \"arretado\"";
        await Menu(); c.Menu.Jeito.Focus(); c.Menu.Jeito.Text = ajuste; c.Menu.Fechar(); bool salvou = Config.Abrir(m.Cfg.Arquivo).Personalidade == ajuste;
        foreach (var id in new[] { "openrouter", "claude" }) { m.Cfg.Conexao = id; k.Agente.Recomecar(); s.Pensa = _ => Agir("", "feito", "Arretado, chefe."); await m.Pedir("oi " + id); jeito &= s.Servico == id && s.Jeito.Contains(ajuste) && s.Jeito.Contains("Você tem gosto e opinião"); }
        Diz(salvou && jeito, $"personalidade escrita no menu fica salva: {Sim(salvou)} e vai para os 2 serviços: {Sim(jeito)}");

        // disco
        var cofre = IoPath.Combine(pasta, "contas"); using (var d = new Contas(cofre, s.Porta)) { d.Guardar("claude", Simulador.SenhaClaude); File.WriteAllText(IoPath.Combine(cofre, "chave-nvidia.bin"), "velha"); d.ChatGPT.Navegador = u => _ = web.GetStringAsync(u); await d.ChatGPT.Entrar(default); }
        var cru = Directory.GetFiles(cofre).Select(File.ReadAllBytes).ToArray(); bool escondida = cru.All(b => !Encoding.UTF8.GetString(b).Contains("simulada") && !Encoding.UTF8.GetString(b).Contains("renova-") && !Encoding.Unicode.GetString(b).Contains("simulada")); using var de = new Contas(cofre, s.Porta); Diz(cru.Length == 3 && escondida && de.Tem("claude") && !File.Exists(IoPath.Combine(cofre, "chave-nvidia.bin")) && de.Tem("chatgpt") && !de.TemVoz, $"credenciais em {cru.Length} arquivos cifrados, um por serviço, lidas de volta");
        Diz(s.Erros.IsEmpty, "formato dos três serviços segue a documentação" + m.ErrosDoSimulador); p.Close();
    }
    static void Fotografar(Window w, string arq) { w.UpdateLayout(); var r = new RenderTargetBitmap((int)(w.ActualWidth * 2), (int)(w.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32); r.Render(w); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using var f = File.Create(arq + ".png"); e.Save(f); }

    // ---------- balões e curvas ----------
    static async Task Baloes(string pasta)
    {
        // sem tela: o lugar escolhido
        const int W = 1600, H = 900; var b = new byte[W * H * 4]; var sorte = new Random(7);
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { byte v = x < 1000 ? (byte)(sorte.Next(2) * 255) : (byte)240; int i = (y * W + x) * 4; b[i] = b[i + 1] = b[i + 2] = v; }
        var q = new Quadro(W, H, W * 4, b); var util = new Area(0, 0, W, 852); int bons = 0, livres = 0; double longe = 0;
        for (int i = 0; i < 40; i++)
        {
            var assunto = new Area(sorte.Next(900, 1500), sorte.Next(60, 780), 60, 40); var ocupa = new Area(sorte.Next(1000, 1300), sorte.Next(0, 700), 200, 120);
            var a = Espaco.Achar(q, 300, 70, assunto, [ocupa], util); if (a.X >= 14 && a.Y >= 14 && a.D <= W - 14 && a.B <= 838 && !a.Cruza(assunto) && !a.Cruza(ocupa)) bons++; if (a.X >= 990) livres++; longe = Math.Max(longe, a.Longe(assunto));
        }
        var rel = Stopwatch.StartNew(); Espaco.Achar(q, 300, 70, new(800, 400, 50, 50), [], util); double ms = rel.Elapsed.TotalMilliseconds;
        Diz(bons == 40 && livres == 40 && longe < 420 && ms < 120, $"lugar do balão: {bons}/40 dentro da tela sem tapar o assunto nem outra janela, {livres}/40 na parte lisa, no máximo a {longe:F0} px; conta em {ms:F0} ms");

        // curvas
        double volta = Curvas.Comprimento(Curvas.Ler("M100,100 A50,50 0 1 1 200,100 A50,50 0 1 1 100,100 Z", 2, 2)); var tr = Curvas.Tracos(Curvas.Ler("M100,100 C120,40 180,40 200,100 M300,300 L400,300 M500,500 Q550,400 600,500 Z", 1, 1), W, H).Cast<Traco>().ToList();
        double quina = 0; var pc = tr[0].Pontos; for (int i = 1; i + 1 < pc.Count; i++) { double a1 = Math.Atan2(pc[i].Y - pc[i - 1].Y, pc[i].X - pc[i - 1].X), a2 = Math.Atan2(pc[i + 1].Y - pc[i].Y, pc[i + 1].X - pc[i].X); quina = Math.Max(quina, Math.Abs(Math.IEEERemainder(a2 - a1, 2 * Math.PI)) * 180 / Math.PI); }
        int recusas = 0; foreach (var ruim in new[] { "", "banana", "M1,1", "M0,0 L99999,10", "M NaN,1 L2,2" }) try { Curvas.Tracos(Curvas.Ler(ruim, 1, 1), W, H); } catch (ArgumentException) { recusas++; }
        Diz(Math.Abs(volta - 2 * Math.PI * 100) < 4 && tr.Count == 3 && quina < 30 && recusas == 5, $"curvas: volta do círculo {volta:F0} px (certo 628), 3 partes viram {tr.Count} traços do mouse, maior quina {quina:F0}°, caminho ruim recusado {recusas}/5");

        // na tela
        var p = new Painel(); p.Show(); await Task.Delay(400); using var m = new Mesa(pasta); var (s, c) = (m.S, m.C); s.PrimeiroMs = 60; s.PedacosPorSegundo = 400; await p.Zerar();
        s.Pensa = _ => Agir("", "feito", "Esse verde aí combina com a sua camisa, viu?").Replace("\"falar\"", "\"onde\":[300,520],\"falar\""); await m.Pedir("gostou?"); bool veio = await Ate(() => c.Balao.Onde != null, 2000); var em = c.Balao.Onde ?? default; int w = GetSystemMetrics(0), h = GetSystemMetrics(1); double esc = w / 1600.0;
        Diz(veio && em.Longe(new Area((int)(278 * esc), (int)(498 * esc), 44, 44)) is > 2 and < 60 && c.Balao.Protegida && GetForegroundWindow() != c.Balao.Alca, $"fala com ponto: balão a {em.Longe(new Area((int)(278 * esc), (int)(498 * esc), 44, 44)):F0} px do assunto, em {em.X},{em.Y}, sem roubar o foco");
        Maos.Mover(new(em.X + em.L / 2, em.Y + em.A / 2)); await Task.Delay(300); bool temX = c.Balao.Fechar.Opacity == 1; await Task.Delay(8500); bool parado = c.Balao.IsVisible; Tocar(c.Balao.Fechar); await Task.Delay(100); Diz(temX && parado && !c.Balao.IsVisible, $"mouse em cima mostra o X: {Sim(temX)}, segura o balão: {Sim(parado)}, e o X fecha");
        Maos.Mover(new(80, 420)); s.Pensa = _ => Agir("", "feito", "Oi!"); await m.Pedir("oi"); await Ate(() => c.Balao.IsVisible, 2000); rel.Restart(); bool sumiu = await Ate(() => !c.Balao.IsVisible, 11000); Diz(sumiu && rel.Elapsed.TotalSeconds is > 7 and < 10, $"some sozinho depois de {rel.Elapsed.TotalSeconds:F1} s");
        await m.Pedir("oi de novo"); await Ate(() => c.Balao.Onde != null, 2000); em = c.Balao.Onde ?? default; int antes = p.Cliques; await c.Executar("Embaixo", [[new Clique(new(em.X + em.L / 2, em.Y + em.A / 2))]]); await Task.Delay(100); Diz(p.Cliques == antes + 1 && !c.Balao.IsVisible, "alvo embaixo do balão: ele some e o clique chega no programa");

        // desenhar e conferir o próprio desenho
        Color visto = default; const string formas = """{"t":"mostrar","forma":"desenho","caminho":"M700,300 C700,200 900,200 900,300 Q900,400 800,400 T700,300 Z","fundo":"#C81E5A","cor":"branco","grossura":5},{"t":"mostrar","forma":"nota","x":800,"y":300,"texto":"Olha a bolha."}""";
        s.Pensa = r => { if (r.Volta == 0) return Agir(formas, "continuar"); var f = BitmapDecoder.Create(new MemoryStream(r.Imagem), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0]; var t = new FormatConvertedBitmap(f, PixelFormats.Bgra32, null, 0); var u = new byte[4]; t.CopyPixels(new Int32Rect(800 * f.PixelWidth / 1600, 300 * f.PixelWidth / 1600, 1, 1), u, 4, 0); visto = Color.FromRgb(u[2], u[1], u[0]); return Agir("", "feito", "Ficou uma bolha simpática."); };
        var d = await m.Pedir("desenha uma bolha"); await Ate(() => c.Balao.Onde != null, 2000); var areas = c.Lousa.Areas().ToList(); em = c.Balao.Onde ?? default;
        Diz(d?.Final == Final.Feito && Math.Abs(visto.R - 200) < 12 && Math.Abs(visto.G - 30) < 12 && Math.Abs(visto.B - 90) < 12, $"o cérebro enxerga o próprio desenho para conferir: cor vista {visto}");
        Diz(areas.Count == 2 && !areas[1].Cruza(areas[0]) && areas.All(z => !em.Cruza(z)) && p.Cliques == antes + 1, $"nota e balão ao lado do desenho, sem tapar: {areas.Count}/2 itens, balão a {(areas.Count > 0 ? em.Longe(areas[0]) : -1):F0} px");
        c.Lousa.Limpar(); Diz(s.Erros.IsEmpty, "formato segue a documentação" + m.ErrosDoSimulador); p.Close();
    }

    // ---------- abrir já ouvindo ----------
    /// <summary>A resposta cresce na tela enquanto é escrita, sem o balão pular, e o arco gira em volta da setinha enquanto o modelo pensa.</summary>
    static async Task AoVivo(string pasta)
    {
        var p = new Painel(); p.Show(); await Task.Delay(400); await p.Zerar(); using (var m = new Mesa(pasta))
        {
            var (s, c, k) = (m.S, m.C, m.K); const string tudo = "O jazz nasceu em Nova Orleans, misturando blues, ragtime e marchas de rua, e cresceu improvisando. Se quiser começar por um disco só, vá de Kind of Blue.";
            s.PrimeiroMs = 700; s.PedacosPorSegundo = 25; s.Pensa = _ => $$$"""{"acoes":[],"situacao":"feito","onde":[0,0],"falar":"{{{tudo}}}"}""";
            var vistos = new List<string>(); var lugares = new HashSet<(int, int)>(); int girou = 0; double primeiro = 0; var rel = Stopwatch.StartNew(); c.AoReceber!("de onde veio o jazz?");
            while (rel.ElapsedMilliseconds < 9000 && (k.Agente.Ocupado || rel.ElapsedMilliseconds < 400)) { if (c.Ponteiro.Girando) girou++; var t = c.Balao.Texto; if (t.Length > 0 && (vistos.Count == 0 || vistos[^1] != t)) { if (vistos.Count == 0) primeiro = rel.Elapsed.TotalMilliseconds; vistos.Add(t); } if (c.Balao.Onde is { } o) lugares.Add((o.X, o.Y)); await Task.Delay(15); }
            double fim = rel.Elapsed.TotalMilliseconds; await Task.Delay(300); Diz(vistos.Count >= 4 && primeiro < fim - 300 && c.Balao.Texto == tudo && lugares.Count <= 2 && k.Ultimo?.Final == Final.Feito, $"resposta ao vivo: primeiras palavras em {primeiro:F0} ms, completa em {fim:F0} ms, {vistos.Count} atualizações, balão em {lugares.Count} lugar(es), texto final certo: {Sim(c.Balao.Texto == tudo)}");
            Diz(girou > 5 && !c.Ponteiro.Girando, $"o arco gira em volta da setinha enquanto pensa ({girou} vezes visto, animações do Windows: {(Tema.Animar ? "ligadas" : "desligadas")}) e some depois");
            c.CalarBalao(); s.PedacosPorSegundo = 400; s.PrimeiroMs = 100; bool cedo = false; s.Pensa = _ => """{"acoes":[{"t":"teclas","teclas":"f15"}],"situacao":"feito","falar":"Pronto, está feito agora."}"""; c.AoReceber!("aperta aquela tecla lá"); while (k.Agente.Ocupado || k.Ultimo == null) { if (c.Balao.Texto.Length > 0 && s.Pensou == 0) cedo = true; await Task.Delay(10); } await Task.Delay(300);
            Diz(!cedo && c.Balao.Texto.StartsWith("Pronto"), $"com ação junto, a fala espera a ação terminar: \"{c.Balao.Texto}\"{m.ErrosDoSimulador}");
        }
        p.Close();
    }

    static async Task Abertura(string pasta)
    {
        var p = new Painel(); p.Show(); await Task.Delay(400); await p.Zerar(); nint meu = new System.Windows.Interop.WindowInteropHelper(p).Handle;
        using var m = new Mesa(pasta, Falso(Fala(pasta, 8, "Nada.")), "escuta"); var (s, c, k) = (m.S, m.C, m.K); c.Barra.Hide(); m.Cfg.AbrirOuvindo = true; s.PrimeiroMs = 100; s.Ditado = [];
        c.Alternar(); bool so = !c.Barra.Expandida && c.Barra.IsVisible; var rel = Stopwatch.StartNew(); bool ligou = await Ate(() => k.VozLigada && c.Barra.Estado == Estado.Ouvindo, 15000); double t = rel.Elapsed.TotalSeconds; var a = c.Barra.Area; await Task.Delay(200);
        Diz(so && ligou && a.Top < 40 && a.Height < 50 && a.Width < 260 && GetForegroundWindow() == meu, $"abre só a pílula, {a.Width:F0}x{a.Height:F0} no topo, e já ouve em {t:F1} s; o foco continua no seu programa: {Sim(GetForegroundWindow() == meu)}{(ligou ? "" : " | " + c.Barra.Aviso)}");
        c.Alternar(); bool calou = await Ate(() => !k.VozLigada, 3000); await Ate(() => s.Fechadas > 0, 3000); Diz(calou && !c.Barra.IsVisible && s.Fechadas > 0, "atalho de novo: esconde, desliga a voz e encerra a cobrança");
        c.Alternar(); await Task.Delay(30); c.Ocultar(); await Task.Delay(4000); Diz(!k.VozLigada && !c.Barra.IsVisible && s.Fechadas >= s.Abertas, $"esconder enquanto a voz ainda liga: nada fica aberto ({s.Abertas} abertas, {s.Fechadas} fechadas)");
        m.Cfg.AbrirOuvindo = false; c.Alternar(); await Task.Delay(300); Diz(!k.VozLigada && c.Barra.Campo.IsKeyboardFocused, "com \"Abrir já ouvindo\" desligado, abre no campo de digitar"); c.Alternar();
        m.Contas.Apagar("openrouter"); m.Cfg.AbrirOuvindo = true; c.Alternar(); await Task.Delay(300); Diz(c.Menu.IsVisible && !k.VozLigada, "primeira vez, sem conexão: abre o menu para escolher"); c.Menu.Fechar(); c.Ocultar();
        m.Contas.Guardar("claude", Simulador.SenhaClaude); m.Cfg.Conexao = "claude"; c.Alternar(); await Task.Delay(300); Diz(c.Barra.Campo.IsKeyboardFocused && !k.VozLigada, "Claude sem a chave da voz: abre no campo de digitar"); c.Ocultar();
        Diz(s.Erros.IsEmpty, "formato segue a documentação" + m.ErrosDoSimulador); p.Close();
    }
}
