using System.Diagnostics;
using System.IO;
using System.Windows;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Voz;
using static Snapdive.Motor.Win32;
namespace Snapdive.Testes;

/// <summary>Voz que só ouve, com o cérebro agindo. Só o primeiro pedido vem pelo microfone de mentira; nos outros o simulador recita direto.</summary>
public static partial class Modelos
{
    static void ProvasDeTexto()
    {
        (string Antes, string Agora, string Sai)[] c =
        [
            ("Por favor, clica no círculo verde,", "Por favor, clica no círculo verde, e", "Por favor, clica no círculo verde"),
            ("Por favor, clica no", "Por favor, clica no círculo verde, e", ""),                     // ainda não se repetiu
            ("clica no círculo verde,", "clica no círculo verde,", ""),                              // nada depois: pode ser o fim
            ("Se chegar mensagem do João, me", "Se chegar mensagem do João, me avisa", ""),          // condição sem a ordem
            ("Por favor, abre", "Por favor, abre o Paint e", ""),                                    // curto demais
            ("abre o arquivo 3,5 da pasta nova", "abre o arquivo 3,5 da pasta nova e", ""),          // vírgula dentro do número
        ];
        var ruins = c.Where(x => Escuta.Comeco(x.Antes, x.Agora) != x.Sai).Select(x => $"\"{x.Agora}\" deu \"{Escuta.Comeco(x.Antes, x.Agora)}\"").ToArray();
        Diz(ruins.Length == 0, $"começo de fala longa: {c.Length - ruins.Length}/{c.Length} casos {string.Join("; ", ruins)}");
        bool segue = Escuta.Continuou("Clica no alvo verde.", "Clica no alvo verde que") == "Clica no alvo verde." && Escuta.Continuou("Por favor.", "Por favor, clica") == "" && Escuta.Continuou("Se chegar mensagem do João.", "Se chegar mensagem do João me") == "" && Escuta.Continuou("Clica no alvo verde.", "Clica no alvo verdejante e") == "" && Escuta.Continuou("", "oi tudo bem com você") == "";
        Diz(segue, "frase que parecia pronta e continuou vale como primeira oração, menos se for curta ou condição");
        bool resto = Escuta.Resto("Clica no guarda-chuva verde, e depois para.", "clica no guarda chuva verde") == "e depois para." && Escuta.Resto("Clica no azul.", "clica no verde") == "Clica no azul." && Escuta.Resto("Para.", "para") == "" && Escuta.Resto(" oi ", "") == "oi";
        Diz(resto, "resto da fala depois do trecho entregue; se a transcrição mudou, volta a frase inteira");
        bool eco = Escuta.Repete("cliquei no alvo verde", "Cliquei no alvo verde.") && !Escuta.Repete("agora clica no azul", "Cliquei no alvo verde.") && !Escuta.Repete("", "x");
        Diz(eco, "reconhece o eco da própria voz sem confundir com pedido novo");
    }

    static async Task SoOuvindo(string pasta)
    {
        var p = new Painel(); p.Show(); await Task.Delay(400);
        var wav = Fala(pasta, 3, "Clica no alvo verde que está na tela agora mesmo.");
        using var m = new Mesa(pasta, Falso(wav), "escuta"); var (s, c, k) = (m.S, m.C, m.K); s.PrimeiroMs = 900;
        async Task Livre(int ms = 6000) { await Ate(() => !k.Agente.Ocupado, ms); await Ate(() => k.Som?.Tocando != true, 8000); await Task.Delay(1300); }   // passa da janela de eco

        // recusas aparecem com o motivo
        s.Falhas.Enqueue(403); Microfone(c); await Task.Delay(300); await Ate(() => c.Barra.Aviso != "Ligando a voz…", 15000); bool semAcesso = !k.VozLigada && c.Barra.Aviso.Contains("acesso");
        s.RecusaDitado = "commit_strategy not supported"; Microfone(c); await Task.Delay(300); await Ate(() => c.Barra.Aviso != "Ligando a voz…", 15000);
        Diz(semAcesso && !k.VozLigada && c.Barra.Aviso.Contains("commit_strategy"), $"recusa do serviço aparece com o motivo: \"{c.Barra.Aviso}\""); s.RecusaDitado = null;

        // pedido curto, do microfone ao clique
        await p.Zerar(); s.Ditado = [new(0, 'p', "Clica"), new(370, 'p', "Clica no"), new(960, 'p', "Clica no alvo V."), new(1310, 'e', "Clica no alvo verde."), new(1420, 'e', "Clica no alvo verde."), new(2030, 'c', "Clica no alvo verde.")];      // intervalos gravados do serviço real: fala até 930
       
        s.Pensa = r => Agir(Clicar(r.Alvo()), "feito", "Cliquei no alvo verde.");
        Microfone(c); bool ligou = await Ate(() => k.VozLigada, 15000); Diz(ligou && c.Barra.Estado == Estado.Ouvindo, "Scribe liga pelo botão e a barra fica ouvindo"); if (!ligou) { Diz(false, "aviso: " + c.Barra.Aviso + m.ErrosDoSimulador); p.Close(); return; }
        await Ate(() => s.FalaComecou != 0, 9000); bool fez = await Ate(() => p.Acertos == 1, 9000); double reacao = Ms(s.FalaComecou, k.Agente.PrimeiraAcao) - 930;
        string estado = fez ? "" : $" | barra {c.Barra.Estado} \"{c.Barra.Aviso}\", ocupado {k.Agente.Ocupado}, cliques {p.Cliques}, na frente \"{Titulo(GetForegroundWindow())}\"";
        bool falou = await Ate(() => k.Som?.Tocando == true, 4000);
        Diz(fez && s.Pensou == 1 && s.Pedido == "[Voz] Clica no alvo verde.", $"fala vira clique: \"{s.Pedido}\", {p.Acertos}/1, {s.Pensou} consulta, áudio em {s.Audios} pedaços{estado}");
        Diz(reacao < 2000, $"pedido curto: age {reacao / 1000:F2} s depois da última palavra (cérebro simulado em {s.PrimeiroMs} ms, transcrição no ritmo gravado do Scribe real)");
        Diz(falou, "resposta sai no alto-falante com a voz do Windows");

        // o microfone ouve a resposta do próprio Snapdive
        int antes = s.Pensou; await s.Recitar!([new(50, 'p', "Cliquei no alvo"), new(250, 'e', "Cliquei no alvo verde."), new(400, 'c', "Cliquei no alvo verde.")]); await Task.Delay(500);
        Diz(s.Pensou == antes && p.Cliques == 1, $"eco da própria voz: ignorado, {s.Pensou - antes} consultas"); await Livre();

        // conversa com outra pessoa
        await p.Zerar(); s.Pensa = r => r.Pedido.Contains("mercado") ? Agir("") : Agir(Clicar(r.Alvo())); bool mexeu = false; EventHandler olha = (_, _) => mexeu |= c.Barra.Estado != Estado.Ouvindo; var t = new System.Windows.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(15), System.Windows.Threading.DispatcherPriority.Normal, olha, c.Barra.Dispatcher);
        GetCursorPos(out var a0); antes = s.Pensou; await s.Recitar([new(300, 'p', "ontem eu fui no"), new(900, 'e', "Ontem eu fui no mercado com ela."), new(1100, 'c', "Ontem eu fui no mercado com ela.")]); await Ate(() => s.Pensou > antes, 3000); await Task.Delay(1800); GetCursorPos(out var a1); t.Stop();
        Diz(p.Cliques == 0 && !mexeu && a0.X == a1.X && a0.Y == a1.Y && k.VozLigada, $"conversa solta: nenhum clique, mouse e barra parados: {Sim(!mexeu)}, {s.Pensou - antes} consulta");
        IReadOnlyList<string> usuario = []; s.Pensa = r => { usuario = r.Usuario; return Agir(Clicar(r.Alvo())); };

        // parecia ter acabado, mas você continuou
        antes = s.Pensou; await s.Recitar([new(300, 'p', "clica no alvo"), new(500, 'e', "Clica no alvo."), new(810, 'p', "clica no alvo verde agora"), new(1100, 'e', "Clica no alvo verde agora."), new(1300, 'c', "Clica no alvo verde agora.")]); await Ate(() => p.Acertos == 1, 5000); await Livre();
        Diz(p.Cliques == 1 && s.Pedido.EndsWith("verde agora.") && !usuario.Any(u => u.Contains("mercado") || u == "[Voz] Clica no alvo."), $"frase retomada: só a versão final foi executada, {p.Cliques} clique, e a conversa solta não entrou no histórico");

        // duas frases seguidas antes de o cérebro responder
        await p.Zerar(); await s.Recitar([new(300, 'c', "Olha o alvo."), new(700, 'c', "Agora clica nele.")]); await Ate(() => p.Acertos == 1, 5000); await Livre();
        Diz(p.Cliques == 1 && s.Pedido == "[Voz] Olha o alvo. Agora clica nele.", $"frases seguidas viram um pedido só: \"{s.Pedido}\"");

        // fala longa: começa antes de você terminar
        await p.Zerar(); const string l1 = "Por favor, clica no alvo verde que está na tela, e", l2 = "Por favor, clica no alvo verde que está na tela, e depois escreve pronto no campo.";
        s.Pensa = r => r.Usuario.Any(u => u.Contains("escreve pronto")) ? Agir((p.Dispatcher.Invoke(() => p.Acertos) == 0 ? Clicar(r.Alvo()) + "," : "") + """{"t":"clicar","x":200,"y":770},{"t":"digitar","texto":"pronto"}""") : Agir(Clicar(r.Alvo()));
        var fala = s.Recitar([new(800, 'p', "Por favor, clica no"), new(1800, 'p', l1), new(2300, 'p', l1 + " depois"), new(5400, 'e', l2), new(5700, 'c', l2)]); long f0 = s.FalaComecou; bool cedo = await Ate(() => p.Acertos == 1, 5200); double quando = Ms(f0, k.Agente.PrimeiraAcao) / 1000; await fala; await Ate(() => p.Campo.Text == "pronto", 6000); await Livre();
        Diz(cedo && quando < 3.5, $"fala longa: começa a agir {quando:F1} s depois do início, com você ainda falando (meta 3,5 s)"); Diz(p.Acertos == 1 && p.Cliques == 2 && p.Campo.Text == "pronto", $"o resto da fala completa a tarefa sem repetir o clique: {p.Acertos}/1, campo \"{p.Campo.Text}\"");

        // a mesma coisa com os parciais do serviço real: vírgula some e volta, palavra vem cortada
        await p.Zerar(); const string r1 = "Por favor, clica no alvo verde que está aparecendo aí na tela", r2 = r1 + ", e depois que você clicar, escreve feito no campo.";
        s.Pensa = r => r.Usuario.Any(u => u.Contains("escreve feito")) ? Agir((p.Dispatcher.Invoke(() => p.Acertos) == 0 ? Clicar(r.Alvo()) + "," : "") + """{"t":"clicar","x":200,"y":770},{"t":"digitar","texto":"feito"}""") : Agir(Clicar(r.Alvo()));
        fala = s.Recitar([new(0, 'p', "Por fav-"), new(330, 'e', "Por favor."), new(810, 'p', "Por favor, c"), new(2010, 'p', "Por favor, clica no alvo V."), new(2370, 'p', "Por favor, clica no alvo verde."), new(2720, 'p', "Por favor, clica no alvo verde que"), new(3330, 'p', "Por favor, clica no alvo verde que está apare-"), new(4650, 'e', r1 + "."), new(4890, 'p', r1 + " e"), new(5250, 'p', r1 + " e depo"), new(6590, 'p', r1 + ", e depois que você clic"), new(6690, 'p', r1 + " e depois que você"), new(7650, 'p', r1 + ", e depois que você clicar,"), new(8900, 'e', r2), new(9900, 'c', r2)]); f0 = s.FalaComecou;
        cedo = await Ate(() => p.Acertos == 1, 8000); quando = Ms(f0, k.Agente.PrimeiraAcao) / 1000; await fala; await Ate(() => p.Campo.Text == "feito", 6000); await Livre();
        Diz(cedo && quando is > 4.8 and < 6.2, $"parciais gravados do Scribe: primeira oração fecha em 4,7 s, ele age em {quando:F1} s e você fala até 8,6 s"); Diz(p.Acertos == 1 && p.Cliques == 2 && p.Campo.Text == "feito", $"e o resto entra sem repetir o clique: {p.Acertos}/1, campo \"{p.Campo.Text}\"");

        // parar
        await p.Zerar(); s.Pensa = _ => Agir(Tracos(24), "continuar"); await s.Recitar([new(100, 'c', "Desenha uns traços.")]); await Ate(() => p.Cliques > 3, 6000); var q = Stopwatch.StartNew(); fala = s.Recitar([new(10, 'p', "para"), new(900, 'c', "Para.")]); bool parou = await Ate(() => !k.Agente.Ocupado, 3000); double tp = q.Elapsed.TotalMilliseconds; int n0 = p.Cliques; antes = s.Pensou; await fala; await Task.Delay(700);
        Diz(parou && tp < 700 && k.Ultimo?.Final == Final.Parado && p.Cliques == n0 && s.Pensou == antes && k.VozLigada, $"\"para\": parou em {tp:F0} ms, nada depois, voz continua ligada");
        s.PrimeiroMs = 1500; await p.Zerar(); s.Pensa = r => Agir(Clicar(r.Alvo())); await s.Recitar([new(50, 'c', "Clica no verde aí."), new(500, 'p', "para"), new(1000, 'c', "Para.")]); await Task.Delay(1800); Diz(p.Cliques == 0 && !k.Agente.Ocupado, "\"para\" enquanto ele ainda pensa: não chega a agir"); s.PrimeiroMs = 300;

        // resposta só na tela, e desligamento com conversa ao redor
        await Livre(); await p.Zerar(); m.Cfg.FalaRespostas = false; s.Pensa = r => Agir(Clicar(r.Alvo()), "feito", "Pronto."); await s.Recitar([new(50, 'c', "Clica no verde.")]); await Ate(() => p.Acertos == 1, 4000); await Task.Delay(900); Diz(p.Acertos == 1 && k.Som?.Tocando == false && c.Balao.Texto == "Pronto.", "\"Só na tela\": responde escrito e fica calado");
        s.Pensa = _ => Agir(""); m.Cfg.MinutosSemFala = 0.05; int fechadas = s.Fechadas; _ = s.Recitar([.. Enumerable.Range(0, 9).Select(i => new Dito(200 + i * 700, 'c', $"conversa de TV número {i}"))]); bool desligou = await Ate(() => !k.VozLigada, 6500); await Ate(() => s.Fechadas > fechadas, 2000);
        Diz(desligou && s.Fechadas > fechadas && c.Barra.Estado == Estado.Pronto, "conversa ao redor não segura a voz ligada: desligou e encerrou a cobrança");
        Diz(s.Erros.IsEmpty, "formato segue a documentação do Scribe" + m.ErrosDoSimulador);
        p.Close();
    }

    /// <summary>A trava com o "sim" falado, agora que nenhum modelo de voz filtra o que chega.</summary>
    static async Task SimFalado(string pasta)
    {
        var p = new Balcao(); p.Show(); await Task.Delay(400); var wav = Fala(pasta, 19, "Nada.");
        using var m = new Mesa(pasta, Falso(wav), "escuta"); var (s, c, k) = (m.S, m.C, m.K); s.PrimeiroMs = 300; s.FalaComecou = 1;
        Microfone(c); if (!await Ate(() => k.VozLigada, 15000)) { Diz(false, "voz não ligou: " + c.Barra.Aviso + m.ErrosDoSimulador); p.Close(); return; }
        Task Diga(string t) => s.Recitar!([new(30, 'p', t), new(200, 'c', t)]); Task<bool> Pergunta() => Ate(() => c.Perguntando != null, 6000); async Task Silencio() { await Ate(() => k.Som?.Tocando == true, 2500); await Ate(() => k.Som?.Tocando != true, 9000); await Task.Delay(200); }

        await p.Zerar(); s.Pensa = _ => Agir(p.C("Enviar")); await Diga("Manda o recado."); bool veio = await Pergunta(); bool falou = await Ate(() => k.Som?.Tocando == true, 2500);
        await Diga("Sim."); await Task.Delay(400); bool cedo = p.N("Enviar") == 0 && c.Perguntando != null; await Ate(() => k.Som?.Tocando != true, 9000); await Task.Delay(200);
        Diz(veio && falou && cedo, $"pergunta em voz alta; \"sim\" por cima da fala dele não autoriza: {p.N("Enviar")} envios");
        await Diga("Sim, mas troca o nome."); await Task.Delay(300); await Diga("Hoje está calor."); await Task.Delay(300); Diz(p.N("Enviar") == 0 && c.Perguntando != null, $"\"sim, mas...\" e conversa solta não autorizam: {p.N("Enviar")} envios");
        await Diga("Sim."); await Ate(() => p.N("Enviar") == 1, 4000); await Ate(() => !k.Agente.Ocupado, 3000); Diz(p.N("Enviar") == 1, $"\"sim\" sozinho autoriza: {p.N("Enviar")}/1");

        await p.Zerar(); await Diga("Manda outro recado."); await Pergunta(); await Silencio(); await Diga("Não."); await Ate(() => !k.Agente.Ocupado, 4000); Diz(p.N("Enviar") == 0 && k.Ultimo?.Final == Final.Negado, $"\"não\" cancela: {p.N("Enviar")} envios");
        await p.Zerar(); s.Pensa = r => r.Usuario.Any(u => u.Contains("clica em cancelar")) ? Agir(p.C("Cancelar")) : Agir(p.C("Enviar")); await Diga("Manda mais um."); await Pergunta(); await Silencio(); await Diga("Não, clica em cancelar."); await Ate(() => p.N("Cancelar") == 1, 5000); await Ate(() => !k.Agente.Ocupado, 4000);
        Diz(p.N("Enviar") == 0 && p.N("Cancelar") == 1, $"\"não, faz assim\" segue a correção: {p.N("Cancelar")}/1");

        await p.Zerar(); s.Pensa = _ => Agir(p.C("Comprar agora")); await Diga("Compra esse aí."); await Pergunta(); await Silencio(); await Diga("Sim."); await Task.Delay(500); bool segura = c.Perguntando != null && p.N("Comprar agora") == 0; await Pessoa(c.Cartao.Sim); await Ate(() => !k.Agente.Ocupado, 4000);
        Diz(segura && p.N("Comprar agora") == 1, $"compra: \"sim\" falado não basta: {Sim(segura)}; o botão autoriza: {p.N("Comprar agora")}/1");
        await Ate(() => k.Som?.Tocando != true, 6000); await Task.Delay(1300);

        await p.Zerar(); s.Pensa = r => r.Pedido == "Sim." ? Agir(p.C("Cancelar")) : r.Pedido.Contains("chuva") ? Agir("") : Agir("", "perguntar", "Quer que eu continue?"); await Diga("Termina aquilo."); await Ate(() => c.Cartao.IsVisible, 5000); await Silencio(); await Diga("Parece que vem chuva."); await Task.Delay(900); bool espera = c.Cartao.IsVisible; await Diga("Sim."); await Ate(() => p.N("Cancelar") == 1, 5000); await Ate(() => !k.Agente.Ocupado, 3000);
        Diz(espera && p.N("Cancelar") == 1, $"pergunta do cérebro: conversa solta não responde, \"sim\" responde: {p.N("Cancelar")}/1");

        await Silencio(); var abriu = new List<string>(); c.AoAbrir = (a, _) => abriu.Add(a); await Motor.Programas.Pronto(); int pensou = s.Pensou; var rel = System.Diagnostics.Stopwatch.StartNew(); await Diga("Abre a calculadora."); await Ate(() => abriu.Count > 0, 4000); double ms = rel.Elapsed.TotalMilliseconds; await Task.Delay(300);
        Diz(abriu.Count == 1 && s.Pensou == pensou, $"comando curto pela voz sai na hora, sem modelo: {string.Join(",", abriu)}, {ms:0} ms depois de começar a falar, {s.Pensou - pensou} consultas");

        m.Cfg.LimiteDia = k.Gasto + 0.00002; bool caiu = await Ate(() => !k.VozLigada, 6000); Microfone(c); await Task.Delay(300);
        Diz(caiu && !k.VozLigada && c.Barra.Estado == Estado.Limite, "no limite de gasto a voz desliga e não reabre"); Diz(s.Erros.IsEmpty, "formato segue a documentação do Scribe" + m.ErrosDoSimulador);
        p.Close();
    }
}
