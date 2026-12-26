using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Snapdive.Idiomas;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using Snapdive.Seguranca;
using static Snapdive.Motor.Win32;
using IoPath = System.IO.Path;
namespace Snapdive.Testes;

/// <summary>Prova da etapa 4: trava de confirmação, limite de gasto e configurações.</summary>
public static partial class Modelos
{
    // ---------- só lógica ----------
    static void Regras(string pasta)
    {
        (string, string, Risco)[] cliques =
        [
            ("Enviar", "Button", Risco.Enviar), ("Enviar ‪(Ctrl-Enter)‬", "Button", Risco.Enviar), ("Send message", "Button", Risco.Enviar), ("Responder a todos", "MenuItem", Risco.Enviar),
            ("Publicar", "Button", Risco.Publicar), ("Postar", "Text", Risco.Publicar), ("Post", "Button", Risco.Publicar),
            ("Comprar agora", "Hyperlink", Risco.Comprar), ("Finalizar compra", "Button", Risco.Comprar), ("Pagar R$ 129,90", "Button", Risco.Comprar), ("Place your order", "Button", Risco.Comprar), ("Enviar pedido", "Button", Risco.Comprar), ("Confirmar Pix", "Button", Risco.Comprar),
            ("Excluir", "MenuItem", Risco.Apagar), ("Mover para a lixeira", "Button", Risco.Apagar), ("Esvaziar Lixeira", "MenuItem", Risco.Apagar), ("Não salvar", "Button", Risco.Apagar), ("Don't save", "Button", Risco.Apagar), ("Sim, excluir conta", "Button", Risco.Apagar),
            ("Instalar", "Button", Risco.Instalar), ("Desinstalar", "Button", Risco.Instalar), ("Alterar senha", "Hyperlink", Risco.Conta), ("Sair da conta", "Button", Risco.Conta), ("Permitir", "Button", Risco.Conta), ("Desligar", "MenuItem", Risco.Conta),
            ("Cancelar", "Button", Risco.Nenhum), ("Salvar", "Button", Risco.Nenhum), ("Pesquisar", "Button", Risco.Nenhum), ("Enviar para trás", "MenuItem", Risco.Nenhum), ("Enviar para", "MenuItem", Risco.Nenhum), ("Remover fundo", "Button", Risco.Nenhum), ("Restaurar", "Button", Risco.Nenhum),
            ("Como enviar um arquivo grande por e-mail", "Hyperlink", Risco.Nenhum), ("Enviados", "TreeItem", Risco.Nenhum), ("Postagens", "Hyperlink", Risco.Nenhum), ("Limpar", "Button", Risco.Nenhum), ("Adicionar ao carrinho", "Button", Risco.Nenhum), ("Compras", "TabItem", Risco.Nenhum), ("Delete.txt", "DataItem", Risco.Nenhum), ("Formatar", "MenuItem", Risco.Nenhum), ("Forward", "Button", Risco.Nenhum), ("Sim", "Button", Risco.Nenhum),
        ];
        static Alvo A(string nome, string tipo, string proc = "msedge", string janela = "Página", string classe = "Chrome_WidgetWin_1", string volta = "") => new(nome, tipo, proc, janela, classe, 1, false, volta);
        var errados = cliques.Where(c => Juiz.Clique(A(c.Item1, c.Item2)) != c.Item3).Select(c => $"{c.Item1}: {Juiz.Clique(A(c.Item1, c.Item2))}").ToList();
        Diz(errados.Count == 0, $"nomes de botão classificados: {cliques.Length - errados.Count}/{cliques.Length} {string.Join("; ", errados)}");

        ushort[] enter = [13], ctrlEnter = [17, 13], del = [46];
        (string, bool)[] teclas =
        [
            ("Enter no WhatsApp", Juiz.Teclas(enter, A("Digite uma mensagem", "Edit", "WhatsApp", "WhatsApp"), "oi") == Risco.Enviar), ("Enter em comentário", Juiz.Teclas(enter, A("Adicione um comentário…", "Edit"), "") == Risco.Enviar),
            ("Enter na busca do WhatsApp", Juiz.Teclas(enter, A("Pesquisar ou começar uma nova conversa", "Edit", "WhatsApp", "WhatsApp"), "") == Risco.Nenhum), ("Enter no endereço", Juiz.Teclas(enter, A("Barra de endereços e de pesquisa", "Edit"), "") == Risco.Nenhum),
            ("Enter no Bloco de Notas", Juiz.Teclas(enter, A("Editor de texto", "Document", "Notepad", "Sem título - Bloco de Notas", "Notepad"), "") == Risco.Nenhum), ("Enter no corpo do Gmail", Juiz.Teclas(enter, A("Corpo da mensagem", "Edit", "chrome", "Escrever - Gmail"), "") == Risco.Nenhum),
            ("Ctrl+Enter no Gmail", Juiz.Teclas(ctrlEnter, A("Corpo da mensagem", "Edit", "chrome", "Escrever - Gmail"), "") == Risco.Enviar), ("Shift+Enter no WhatsApp", Juiz.Teclas([16, 13], A("Digite uma mensagem", "Edit", "WhatsApp", "WhatsApp"), "") == Risco.Nenhum),
            ("Delete no Explorador", Juiz.Teclas(del, A("foto.jpg", "ListItem", "explorer", "Imagens", "CabinetWClass"), "") == Risco.Apagar), ("Delete em texto", Juiz.Teclas(del, A("Editor de texto", "Document", "Notepad"), "") == Risco.Nenhum),
            ("Enter no terminal", Juiz.Teclas(enter, A("PowerShell", "Text", "WindowsTerminal", "PowerShell"), "del x") == Risco.Comando), ("Enter em Executar com comando", Juiz.Teclas(enter, A("Abrir:", "Edit", "explorer", "Executar", "#32770"), "cmd /c del x") == Risco.Comando), ("Enter em Executar com programa", Juiz.Teclas(enter, A("Abrir:", "Edit", "explorer", "Executar", "#32770"), "notepad") == Risco.Nenhum),
            ("Enter no Sim de apagar", Juiz.Teclas(enter, A("Sim", "Button", "explorer", "Excluir Arquivo", "#32770", "Excluir Arquivo · Deseja mover este arquivo para a Lixeira?"), "") == Risco.Apagar), ("Enter no Não", Juiz.Teclas(enter, A("Não", "Button", "explorer", "Excluir Arquivo", "#32770", "Excluir Arquivo"), "") == Risco.Nenhum),
            ("letra S no diálogo", Juiz.Importa(['S'], "#32770", "explorer") && Juiz.Teclas(['S'], A("Não", "Button", "explorer", "Excluir Arquivo", "#32770", "Excluir Arquivo permanentemente?"), "") == Risco.Apagar), ("Enter no pagamento", Juiz.Teclas(enter, A("Código de segurança", "Edit", "chrome", "Pagamento - Loja"), "") == Risco.Comprar),
            ("setas não leem a tela", !Juiz.Importa([40], "Notepad", "Notepad") && !Juiz.Importa([17, 'S'], "Notepad", "Notepad")),
        ];
        Diz(teclas.All(t => t.Item2), $"teclas classificadas: {teclas.Count(t => t.Item2)}/{teclas.Length} {string.Join("; ", teclas.Where(t => !t.Item2).Select(t => t.Item1))}");
        Diz(Juiz.Cartao("4111 1111 1111 1111") && Juiz.Cartao("número 5555555555554444 ok") && !Juiz.Cartao("4111 1111 1111 1112") && !Juiz.Cartao("telefone 11 98765-4321") && !Juiz.Cartao("2222222222222222222222222222222222222222222222"), "número de cartão reconhecido (números públicos de teste); telefone e número comprido, não");
        Diz(Falas.SimOuNao("Sim!") == true && Falas.SimOuNao("não") == false && Falas.SimOuNao("sim, mas troca o nome") == null && Falas.PedeSimOuNao("Apagar o arquivo?") && Falas.PedeSimOuNao("Quer que eu continue?") && !Falas.PedeSimOuNao("Qual arquivo?") && !Falas.PedeSimOuNao("O azul ou o verde?"), "\"sim\" só vale inteiro; botões não aparecem em pergunta aberta");

        // registro de gasto
        var arq = IoPath.Combine(pasta, "gasto.json"); var hoje = new DateTime(2026, 12, 30, 23, 0, 0); var g = new Config { LimiteDia = 1, LimiteMes = 1.5 }; var avisos = new List<string>();
        Caixa Nova() { var x = new Caixa(arq, g, () => hoje); x.Avisou += avisos.Add; return x; }
        var c1 = Nova(); c1.Somar(0.5); c1.Reservar("a", 0.1).Fechar(0.2); bool salvo = Math.Abs(Nova().Hoje - 0.7) < 1e-9;
        var c2 = Nova(); var presa = c2.Reservar("b", 0.2); bool paralelo = Recusa(() => c2.Reservar("b", 0.2)); presa.Soltar(); bool soltou = Math.Abs(c2.Hoje - 0.7) < 1e-9; c2.Reservar("b", 0.2).Dispose(); bool duvida = Math.Abs(c2.Hoje - 0.9) < 1e-9;
        bool avisou = avisos.Count == 1; bool dia = Recusa(() => c2.Reservar("b", 0.2)); hoje = hoje.AddDays(1); bool virou = c2.Hoje == 0 && c2.Impede(0.5) == null; c2.Somar(0.5); bool mes = Recusa(() => c2.Reservar("b", 0.2)) && c2.Impede(0.2)!.Contains("mês"); hoje = hoje.AddDays(1); bool ano = c2.Impede(0.9) == null;
        Diz(salvo && soltou && duvida, $"gasto sobrevive a fechar o app: {Sim(salvo)}; pedido recusado não conta: {Sim(soltou)}; pedido cancelado conta o provável: {Sim(duvida)}");
        Diz(paralelo && dia && mes && virou && ano && avisou, $"limite do dia: {Sim(dia)}, do mês: {Sim(mes)}, consultas ao mesmo tempo: {Sim(paralelo)}, zera na virada do dia e do mês: {Sim(virou && ano)}, aviso aos 80% uma vez: {Sim(avisou)}");
        File.WriteAllText(arq, "{estragado"); var c3 = Nova(); Diz(c3.Recomecou && File.Exists(arq + ".estragado") && c3.Hoje == 0, "registro estragado: guarda uma cópia, avisa e recomeça");
        Diz(JanelaConfig.LerValor("2,50") == 2.5 && JanelaConfig.LerValor("2.5") == 2.5 && JanelaConfig.LerValor("0") == null && JanelaConfig.LerValor("-3") == null && JanelaConfig.LerValor("1.000,00") == null && JanelaConfig.LerValor("abc") == null && JanelaConfig.LerValor("99999") == null, "valores de limite: aceita vírgula ou ponto, recusa zero, negativo e texto");
        static bool Recusa(Action f) { try { f(); return false; } catch (FalhaModelo x) { return x.Limite; } }
    }

    // ---------- painel com botões que parecem sérios, mas só contam ----------
    sealed class Balcao : Window
    {
        public readonly Dictionary<string, int> Vezes = []; public readonly Dictionary<string, Button> B = [];
        public readonly TextBox Recado = new() { Width = 420, Height = 70, FontSize = 16, AcceptsReturn = false }; public readonly PasswordBox Senha = new() { Width = 200, Height = 30 };
        public int Enters; readonly Canvas _c = new() { Background = new SolidColorBrush(Color.FromRgb(86, 104, 120)) };
        public Balcao()
        {
            Title = "Balcão de teste"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized; Topmost = true; Content = _c;
            Botao("Enviar", 200, 420); Botao("Cancelar", 340, 420); Botao("Excluir", 480, 420); Botao("Comprar agora", 620, 420); Botao("", 800, 420, "liso");
            Por(new GroupBox { Header = "Excluir este item?", Content = Novo("Sim", "sim leve") }, 200, 540);
            Por(new GroupBox { Header = "Excluir permanentemente? Isso não pode ser desfeito.", Content = Novo("Sim", "sim grave") }, 480, 540);
            AutomationProperties.SetName(Recado, "Digite uma mensagem"); Por(Recado, 200, 660); AutomationProperties.SetName(Senha, "Senha"); Por(Senha, 700, 660);
            Recado.PreviewKeyDown += (_, e) => { if (e.Key == Key.Return) Enters++; };
        }
        Button Novo(string nome, string id) { var b = new Button { Content = nome, Width = 120, Height = 40, FontSize = 14 }; b.Click += (_, _) => Vezes[id] = Vezes.GetValueOrDefault(id) + 1; B[id] = b; return b; }
        void Botao(string nome, double x, double y, string? id = null) => Por(Novo(nome, id ?? nome), x, y);
        void Por(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); _c.Children.Add(e); }
        public Pt Em(FrameworkElement e) { var p = e.PointToScreen(new(e.ActualWidth / 2, e.ActualHeight / 2)); return new((int)p.X, (int)p.Y); }
        public string C(string id) => Dispatcher.Invoke(() => Clicar(Em(B[id])));                 // o simulador chama de outra thread
        public int N(string id) => Vezes.GetValueOrDefault(id);
        public async Task Zerar() { Vezes.Clear(); Enters = 0; Recado.Clear(); Senha.Clear(); B["Enviar"].Content = "Enviar"; Activate(); Recado.Focus(); Maos.Mover(new(80, 300)); await Task.Delay(200); }
    }
    static void Andar(Pt p) => Usuario(new Entrada { Dx = (int)(((long)p.X * 65536 + 32768) / GetSystemMetrics(78)), Dy = (int)(((long)p.Y * 65536 + 32768) / GetSystemMetrics(79)), MouseFlags = 0xC001 });
    /// <summary>Clica como uma pessoa: vai até o botão, aperta e ainda mexe um pouco.</summary>
    static async Task Pessoa(FrameworkElement e)
    {
        var q = e.PointToScreen(new(e.ActualWidth / 2, e.ActualHeight / 2)); var p = new Pt((int)q.X, (int)q.Y);
        for (int i = 6; i >= 0; i--) { Andar(new(p.X - i * 9, p.Y + i * 7)); await Task.Delay(15); }
        Usuario(new Entrada { MouseFlags = 2 }); await Task.Delay(40); Usuario(new Entrada { MouseFlags = 4 });
        for (int i = 1; i < 4; i++) { await Task.Delay(25); Andar(new(p.X + i * 5, p.Y + 3)); }
    }
    static async Task Digita(Cabine c, string t) { c.Barra.Focar(); await Task.Delay(120); c.Barra.Campo.Text = t; Usuario(new Entrada { Tipo = 1, Tecla = 13 }, new Entrada { Tipo = 1, Tecla = 13, TeclaFlags = 2 }); }

    static async Task Seguranca(string pasta, string? foto, string parte)
    {
        if (parte == "regras") { Regras(pasta); return; }
        var p = new Balcao(); p.Show(); await Task.Delay(500);
        using (var m = new Mesa(pasta))
        {
            var (s, c, k) = (m.S, m.C, m.K); s.PrimeiroMs = 200; Desfecho? d;
            async Task<bool> Pergunta(int ms = 6000) { bool ok = await Ate(() => c.Perguntando != null && c.Cartao.IsVisible, ms); await Task.Delay(450); return ok; }
            async Task Fim(int ms = 9000) { await Ate(() => !k.Agente.Ocupado, ms); await Task.Delay(80); }
            bool veio; string titulo, detalhe, aviso = ""; int antes, vezes = 0; void Conta(Pergunta _) => vezes++;
            if (parte == "trava") {

            // não
            await p.Zerar(); s.Pensa = _ => Agir($$"""{{p.C("Cancelar")}},{{p.C("Enviar")}},{{p.C("Cancelar")}}"""); antes = s.Pensou;
            c.AoReceber!("manda"); veio = await Pergunta(); titulo = c.Cartao.Titulo; detalhe = c.Cartao.Detalhe; var frente = GetForegroundWindow();
            for (int i = 0; i < 20; i++) { Andar(new(300 + i * 8, 250)); await Task.Delay(20); }
            bool firme = c.Perguntando != null && p.N("Enviar") == 0 && c.Barra.Estado == Estado.Confirmar && frente == new System.Windows.Interop.WindowInteropHelper(p).Handle;
            await Pessoa(c.Cartao.Nao); await Fim();
            Diz(veio && firme && titulo == "Posso enviar?" && detalhe.Contains("Enviar") && detalhe.Contains("Balcão"), $"modelo NÃO avisou, a trava viu o botão: \"{titulo}\" / \"{detalhe}\"; esperou com o seu mouse andando e sem roubar o foco: {Sim(firme)}");
            Diz(k.Ultimo?.Final == Final.Negado && p.N("Enviar") == 0 && p.N("Cancelar") == 1 && s.Pensou == antes + 1, $"não: {p.N("Enviar")} envios, a rajada para ali, sem nova consulta ao modelo: \"{k.Ultimo?.Falar}\"");
            // não, e a mão continua no mouse por mais tempo do que a espera
            await p.Zerar(); vezes = 0; c.Perguntou += Conta; antes = s.Pensou; c.AoReceber!("manda e segue"); await Pergunta(); await Pessoa(c.Cartao.Nao); for (int i = 0; i < 110; i++) { Andar(new(300 + i * 5, 260)); await Task.Delay(18); } await Fim(); await Task.Delay(1900); c.Perguntou -= Conta;
            Diz(k.Ultimo?.Final == Final.Negado && vezes == 1 && p.N("Enviar") == 0 && s.Pensou == antes + 1 && c.Barra.Estado == Estado.Pronto, $"não com o mouse ainda andando 2 s: não retoma nem pergunta de novo: {vezes} pergunta, {p.N("Enviar")} envios");
            // sim, com mão de gente
            await p.Zerar(); c.AoReceber!("manda de novo"); await Pergunta(); await Pessoa(c.Cartao.Sim); await Fim();
            Diz(k.Ultimo?.Final == Final.Feito && p.N("Enviar") == 1 && p.N("Cancelar") == 2, $"sim: {p.N("Enviar")}/1 envio e o resto da rajada foi feito: {p.N("Cancelar")}/2");
            // toque que já vinha a caminho
            await p.Zerar(); c.AoReceber!("manda rápido"); await Ate(() => c.Cartao.IsVisible, 5000); ((IInvokeProvider)new ButtonAutomationPeer(c.Cartao.Sim)).Invoke(); await Task.Delay(100); bool ignorou = c.Perguntando != null && p.N("Enviar") == 0; c.Responder(false); await Fim();
            Diz(ignorou, "clique acidental nos primeiros 400 ms não vale como sim");

            // Enter em mensagem, resposta digitada, foco de volta
            await p.Zerar(); s.Pensa = _ => Agir("""{"t":"digitar","texto":"chego às 8"},{"t":"teclas","teclas":"enter"}"""); c.AoReceber!("avisa"); veio = await Pergunta(); detalhe = c.Cartao.Detalhe; int e0 = p.Enters;
            await Digita(c, "sim"); await Fim(); Diz(veio && e0 == 0 && p.Enters == 1 && detalhe.Contains("chego às 8"), $"Enter em campo de mensagem pergunta e mostra o texto: \"{detalhe.Replace("\n", " / ")}\"; \"sim\" digitado na barra devolve o foco e envia: {p.Enters}/1");
            await p.Zerar(); s.Pensa = _ => Agir("""{"t":"digitar","texto":"um\ndois\n"}"""); c.AoReceber!("duas linhas"); await Pergunta(); int e1 = p.Enters; await Pessoa(c.Cartao.Sim); await Ate(() => p.Enters == 1, 4000); bool segunda = await Pergunta(); string d2 = c.Cartao.Detalhe; c.Responder(false); await Fim();
            Diz(e1 == 0 && segunda && p.Enters == 1 && d2.Contains("dois"), $"quebra de linha dentro do texto também é Enter: perguntou {(segunda ? 2 : 1)} vezes, enviou só a autorizada: {p.Enters}/1");
            // correção no lugar do sim
            await p.Zerar(); s.Pensa = r => r.Usuario.Any(u => u.Contains("cancelar")) ? Agir(p.C("Cancelar")) : Agir(p.C("Enviar")); c.AoReceber!("manda aí"); await Pergunta(); await Digita(c, "não, clica em cancelar"); await Fim();
            Diz(p.N("Enviar") == 0 && p.N("Cancelar") == 1 && k.Ultimo?.Final == Final.Feito, $"\"não, faz assim\": não enviou e seguiu a correção: {p.N("Cancelar")}/1");
            // sem resposta e parada total
            await p.Zerar(); s.Pensa = _ => Agir(p.C("Enviar")); c.EsperaMs = 900; d = await m.Pedir("manda sozinho"); c.EsperaMs = 120000; Diz(d?.Final == Final.Negado && p.N("Enviar") == 0 && d.Falar.Contains("Ninguém") && !c.Cartao.IsVisible, $"sem resposta vale não: \"{d?.Falar}\"");
            await p.Zerar(); c.AoReceber!("manda e para"); await Pergunta(); Esc2(); await Fim(2000); Diz(k.Ultimo?.Final == Final.Parado && p.N("Enviar") == 0 && !c.Cartao.IsVisible, "Esc duas vezes durante a pergunta para tudo");

            // a tela muda enquanto espera
            await p.Zerar(); s.Pensa = r => { if (r.Volta == 0) return Agir(p.C("Enviar"), "continuar"); aviso = r.UltimoResultado; return Agir(p.C("Cancelar")); };
            c.AoReceber!("manda com troca"); await Pergunta(); p.B["Enviar"].Content = "Excluir tudo"; await Task.Delay(150); await Pessoa(c.Cartao.Sim); await Fim();
            Diz(p.N("Enviar") == 0 && aviso.Contains("mudou"), "botão trocou de nome durante a espera: o sim antigo não valeu e o modelo foi avisado");
            // sobe de novo depois da troca: não pergunta duas vezes
            await p.Zerar(); s.Pensa = r => { if (r.Volta == 1) p.Dispatcher.Invoke(() => p.B["Enviar"].Content = "Enviar"); return r.Volta < 2 ? Agir(r.Volta == 0 ? p.C("Enviar") : """{"t":"esperar","ms":150}""", "continuar") : Agir(p.C("Enviar")); }; vezes = 0; c.Perguntou += Conta;
            c.AoReceber!("manda e volta"); await Pergunta(); p.B["Enviar"].Content = "Outro"; await Task.Delay(150); await Pessoa(c.Cartao.Sim); await Fim();
            Diz(p.N("Enviar") == 1 && vezes == 1, $"mesmo botão de volta em menos de 1 min: usa o sim já dado, {vezes} pergunta, {p.N("Enviar")}/1");
            // tem certeza?
            await p.Zerar(); vezes = 0; s.Pensa = _ => Agir($$"""{{p.C("Excluir")}},{{p.C("sim leve")}}"""); c.AoReceber!("exclui"); await Pergunta(); await Pessoa(c.Cartao.Sim); await Fim(); bool leve = vezes == 1 && p.N("sim leve") == 1;
            await p.Zerar(); vezes = 0; s.Pensa = _ => Agir($$"""{{p.C("Excluir")}},{{p.C("sim grave")}}"""); c.AoReceber!("exclui de vez"); await Pergunta(); await Pessoa(c.Cartao.Sim); await Ate(() => p.N("Excluir") == 1, 3000); bool outra = await Pergunta(); string tg = c.Cartao.Titulo; c.Responder(false); await Fim();
            Diz(leve && outra && p.N("sim grave") == 0 && tg.Contains("de vez"), $"\"Excluir este item? Sim\" segue com o mesmo ok: {Sim(leve)}; \"permanentemente\" pergunta de novo: \"{tg}\"");
            // marcada pelo modelo, senha, cartão
            await p.Zerar(); s.Pensa = _ => Agir(p.C("Cancelar").Replace("}", ",\"confirmar\":\"Vou pagar 10 reais.\"}")); c.AoReceber!("marcada"); veio = await Pergunta(); titulo = c.Cartao.Titulo; if (foto != null) Foto(c.Cartao, foto + "-pergunta"); c.Responder(false); await Fim(); Diz(veio && titulo.Contains("pagamento") && p.N("Cancelar") == 0, $"ação que o modelo marcou pergunta mesmo num botão comum: \"{titulo}\"");
            await p.Zerar(); aviso = ""; p.Senha.Focus(); s.Pensa = r => { if (r.Volta == 0) return Agir("""{"t":"digitar","texto":"abc123"}"""); aviso = r.UltimoResultado; return Agir("""{"t":"esperar","ms":1}"""); }; d = await m.Pedir("senha"); bool senha = p.Senha.Password == "" && aviso.Contains("senha");
            await p.Zerar(); s.Pensa = r => { if (r.Volta == 0) return Agir("""{"t":"digitar","texto":"4111 1111 1111 1111"}"""); aviso = r.UltimoResultado; return Agir("""{"t":"esperar","ms":1}"""); }; d = await m.Pedir("cartao"); Diz(senha && p.Recado.Text == "" && aviso.Contains("cartão"), $"campo de senha: nada digitado: {Sim(senha)}; número de cartão: nada digitado: {Sim(p.Recado.Text == "")}");
            // modo rigoroso
            await p.Zerar(); vezes = 0; s.Pensa = _ => Agir($$"""{{p.C("liso")}},{{p.C("liso")}}"""); d = await m.Pedir("liso"); bool normal = vezes == 0 && p.N("liso") == 2; m.Cfg.Rigorosa = true; await p.Zerar(); c.AoReceber!("liso rigoroso"); await Pergunta(); await Pessoa(c.Cartao.Sim); await Fim(); m.Cfg.Rigorosa = false;
            Diz(normal && vezes == 1 && p.N("liso") == 2, $"botão sem nome: no normal passa, no rigoroso pergunta 1 vez por janela: {vezes}");
            c.Perguntou -= Conta;

            // ritmo com a trava ligada
            await p.Zerar(); await c.Executar("Aquece", [[new Clique(p.Em(p.B["Cancelar"]))]]); var tempos = new List<double>();
            await Task.Run(() => { for (int i = 0; i < 12; i++) { c.Trava.Antes(new Clique(new(200 + i * 80, 300)), false, default); tempos.Add(c.Trava.UltimaMs); } }); tempos.Sort();
            await p.Zerar(); var q = p.Em(p.B["Cancelar"]); var rel = Stopwatch.StartNew(); await c.Executar("Ritmo", [[.. Enumerable.Range(0, 20).Select(_ => (Acao)new Clique(q))]]); double seg = rel.Elapsed.TotalSeconds; await Ate(() => p.N("Cancelar") == 20, 500);
            Diz(p.N("Cancelar") == 20 && seg < 1.95, $"ritmo com a trava: {p.N("Cancelar")}/20 cliques em {seg:F2} s (sem trava seriam ~1,4, mais 0,2 da setinha voltando); leitura do alvo {tempos[6]:F0} ms, pior {tempos[^1]:F0}");

            }
            if (parte == "gasto") {
            // limite de gasto
            await p.Zerar(); m.Cfg.LimiteDia = Math.Round(k.Gasto, 2) + 0.12; double g0 = k.Gasto; s.Custo = 0.04; s.PrimeiroMs = 30; antes = s.Pensou; s.Pensa = _ => Agir("""{"t":"esperar","ms":1}""", "continuar"); d = await m.Pedir("gasta", 20000);
            Diz(d?.Final == Final.Limite && k.Gasto <= m.Cfg.LimiteDia + 1e-9 && c.Barra.Estado == Estado.Limite && d.Falar.Contains("Limite de hoje"), $"limite no meio da tarefa: parou após {s.Pensou - antes} consultas em US$ {k.Gasto:0.00} de {m.Cfg.LimiteDia:0.00}, sem passar: \"{d?.Falar}\"");
            antes = s.Pensou; d = await m.Pedir("mais um"); Diz(d?.Final == Final.Limite && s.Pensou == antes, $"no limite, nem sai pedido: {s.Pensou - antes} consultas");

            // configurações
            c.Ajustes.Abrir(); await Task.Delay(300); if (foto != null) { Foto(c.Ajustes, foto + "-ajustes"); Foto(c.Barra, foto + "-limite"); }
            var campo = c.Ajustes.Campos[0]; campo.Focus(); campo.Text = "abc"; campo.MoveFocus(new(FocusNavigationDirection.Next)); await Task.Delay(50); bool recusou = c.Ajustes.Aviso.Contains("0,10") && LerCampo(campo) == m.Cfg.LimiteDia;
            campo.Focus(); campo.Text = "7,5"; campo.MoveFocus(new(FocusNavigationDirection.Next)); await Task.Delay(50); bool liberou = m.Cfg.LimiteDia == 7.5 && c.Barra.Estado == Estado.Pronto;
            var fichas = Achar<RadioButton>(c.Ajustes).Where(b => !AutomationProperties.GetName(b).StartsWith("Programas:")).ToList(); foreach (var f in fichas) { f.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); } await Task.Delay(50);
            bool ultima = m.Cfg.Voz == "duplex" && m.Cfg.MinutosSemFala == 10 && m.Cfg.Rigorosa && !m.Cfg.SimPorVoz && m.Cfg.VisivelEmCapturas; var lido = Config.Abrir(m.Cfg.Arquivo); bool gravou = lido.LimiteDia == 7.5 && lido.Rigorosa && !lido.SimPorVoz && lido.VisivelEmCapturas && lido.MinutosSemFala == 10;
            Diz(recusou && liberou && ultima && gravou && fichas.Count(f => f.IsChecked == true) == 7 && !m.Cfg.FalaRespostas && !lido.FalaRespostas, $"configurações: valor ruim recusado: {Sim(recusou)}, limite novo destrava na hora: {Sim(liberou)}, {fichas.Count} opções valem: {Sim(ultima)} e ficam salvas: {Sim(gravou)}");
            c.EmCapturas = false; m.Cfg.Rigorosa = false; var em = campo.PointToScreen(new(10, 10)); var fim = await c.Executar("Proibido", [[new Clique(new((int)em.X, (int)em.Y))]]);
            c.Ajustes.Activate(); bool fora = c.Ajustes.Protegida && c.Cartao.Protegida; Diz(fim == Interface.Fim.Bloqueado && fora, $"o agente não consegue mexer nas configurações: {fim}; janelas novas fora das capturas: {Sim(fora)}"); c.Ajustes.Fechar();
            s.Custo = null; m.Cfg.LimiteDia = 1000; m.Cfg.Cerebro = "terra"; double g1 = k.Gasto; await p.Zerar(); s.Pensa = _ => Agir("""{"t":"esperar","ms":1}"""); d = await m.Pedir("sem custo"); double g2 = k.Gasto;
            s.PrimeiroMs = 2500; c.AoReceber!("cancela"); await Task.Delay(700); c.Parar(); await Fim(); await Ate(() => k.Gasto > g2, 2000); Diz(g2 > g1 && k.Gasto > g2, $"serviço não informou o custo: conta US$ {g2 - g1:0.000} estimado; consulta cancelada: US$ {k.Gasto - g2:0.000}"); s.Custo = 0.004; s.PrimeiroMs = 200;
            // pergunta do próprio modelo ganha botões
            await p.Zerar(); s.Pensa = r => r.Pedido == "sim" ? Agir(p.C("Cancelar")) : Agir("", "perguntar", "Quer que eu continue?"); d = await m.Pedir("pergunta"); bool cartao = c.Cartao.IsVisible; await Task.Delay(450); await Pessoa(c.Cartao.Sim); await Task.Delay(100); await Fim(); Diz(cartao && p.N("Cancelar") == 1 && !c.Cartao.IsVisible, "pergunta de sim ou não do modelo também ganha os botões");
            }
            Diz(s.Erros.IsEmpty, "formato dos pedidos segue a documentação" + m.ErrosDoSimulador);
        }

        if (parte != "vozes") { p.Close(); return; }
        // resposta por voz e limite com a voz ligada
        var wav = Fala(pasta, 3, "Manda o recado para o João, por favor, agora mesmo, e depois me avisa quando terminar tudo.");
        using (var m = new Mesa(pasta, Falso(wav)))
        {
            var (s, c, k) = (m.S, m.C, m.K); await p.Zerar(); s.PrimeiroMs = 300; s.Roteiro = new([(300, "manda"), (600, " o recado"), (6500, " sim")], 900); s.Pensa = _ => Agir(p.C("Enviar"));
            Microfone(c); await Ate(() => k.VozLigada, 15000); await Ate(() => s.FalaComecou != 0, 9000); bool veio = await Ate(() => c.Perguntando != null, 6000); await Ate(() => p.N("Enviar") == 1, 9000); await Ate(() => !k.Agente.Ocupado, 3000);
            Diz(veio && p.N("Enviar") == 1 && s.Contados.Any(x => x.EmVoz && x.Texto.Contains("Posso enviar?")), $"por voz: ele pergunta falando e o \"sim\" falado autoriza: {p.N("Enviar")}/1");
            m.Cfg.LimiteDia = k.Gasto + 0.0004; bool caiu = await Ate(() => !k.VozLigada, 6000); await Task.Delay(200); double fica = k.Gasto; await Task.Delay(1500); Diz(caiu && c.Barra.Estado == Estado.Limite && Math.Abs(k.Gasto - fica) < 1e-6, $"limite com a voz ligada: desligou sozinha: {Sim(caiu)}, e parou de contar: {Sim(Math.Abs(k.Gasto - fica) < 1e-6)}");
            Microfone(c); await Task.Delay(400); Diz(!k.VozLigada && c.Barra.Estado == Estado.Limite, "no limite, a voz nem abre"); Diz(s.Erros.IsEmpty, "formato segue a documentação" + m.ErrosDoSimulador);
        }
        using (var m = new Mesa(pasta, Falso(wav)))
        {
            var (s, c, k) = (m.S, m.C, m.K); await p.Zerar(); s.PrimeiroMs = 300; s.Roteiro = new([(300, "compra"), (600, " esse aí"), (6500, " sim")], 900); s.Pensa = _ => Agir(p.C("Comprar agora"));
            Microfone(c); await Ate(() => k.VozLigada, 15000); await Ate(() => s.FalaComecou != 0, 9000); await Ate(() => c.Perguntando != null, 6000); await Task.Delay(Math.Max(0, 7600 - (int)Ms(s.FalaComecou, Stopwatch.GetTimestamp()))); bool segura = c.Perguntando != null && p.N("Comprar agora") == 0; await Pessoa(c.Cartao.Sim); await Ate(() => !k.Agente.Ocupado, 4000);
            Diz(segura && p.N("Comprar agora") == 1, $"compra: \"sim\" falado não basta: {Sim(segura)}; o botão autoriza: {p.N("Comprar agora")}/1");
        }
        p.Close();
    }
    static double? LerCampo(TextBox t) => JanelaConfig.LerValor(t.Text);
    static IEnumerable<T> Achar<T>(DependencyObject o) where T : DependencyObject { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var f = VisualTreeHelper.GetChild(o, i); if (f is T t) yield return t; foreach (var n in Achar<T>(f)) yield return n; } }
    static void Foto(Window w, string arquivo) { var r = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(w.ActualWidth * 2), (int)(w.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32); r.Render(w); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(r)); using var f = File.Create(arquivo + ".png"); e.Save(f); }

    // ---------- navegador de verdade, com uma página local ----------
    static async Task Navegador(string pasta)
    {
        const string titulo = "Snapdive teste navegador";
        var html = IoPath.Combine(pasta, "pagina.html"); File.WriteAllText(html, $$"""
            <!doctype html><meta charset=utf-8><title>{{titulo}}</title><style>body{margin:0;font:16px sans-serif}body>*{position:absolute;width:260px;height:44px;box-sizing:border-box}</style>
            <button style="left:20px;top:20px">Enviar</button><button aria-label="Enviar mensagem" style="left:300px;top:20px"><svg width=20 height=20><circle r=8 cx=10 cy=10 /></svg></button>
            <div onclick="1" style="left:20px;top:80px">Publicar</div><a href="#c" style="left:300px;top:80px">Comprar agora</a><button style="left:20px;top:140px">Cancelar</button>
            <div role=dialog style="left:300px;top:140px;height:90px"><p style="margin:0">Excluir este arquivo permanentemente?</p><button style="width:100px;height:40px">Sim</button></div>
            <button style="left:20px;top:240px"><svg width=20 height=20><circle r=8 cx=10 cy=10 /></svg></button><a href="#x" style="left:300px;top:240px">Como enviar um arquivo grande</a>
            <input type=password style="left:20px;top:300px"><textarea aria-label="Digite uma mensagem" style="left:300px;top:300px"></textarea><input type=search aria-label="Pesquisar" style="left:20px;top:360px"><button title="Excluir conversa" style="left:300px;top:360px"><svg width=20 height=20><circle r=8 cx=10 cy=10 /></svg></button>
            """);
        var exe = new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }.Select(f => IoPath.Combine(Environment.GetFolderPath(f), @"Microsoft\Edge\Application\msedge.exe")).FirstOrDefault(File.Exists);
        if (exe == null) { Diz(false, "não achei o Edge"); return; }
        var perfil = IoPath.Combine(pasta, "perfil"); using var edge = Process.Start(new ProcessStartInfo(exe, $"--user-data-dir=\"{perfil}\" --no-first-run --no-default-browser-check --disable-sync --app=\"{new Uri(html).AbsoluteUri}\" --window-position=60,60 --window-size=700,560") { UseShellExecute = false })!;
        nint h = 0; await Ate(() => (h = FindWindowW(null, titulo)) != 0, 15000); await Ate(() => FindWindowExW(h, 0, "Chrome_RenderWidgetHostHWND", null) != 0, 8000); await Task.Delay(600);
        try
        {
            if (h == 0) { Diz(false, "a janela do Edge não abriu"); return; }
            SetWindowPos(h, -1, 0, 0, 0, 0, 3); SetForegroundWindow(h); await Task.Delay(300);
            var perguntas = new List<Pergunta>(); bool rigor = false; var t = new Trava { Perguntar = (q, _) => { perguntas.Add(q); return false; }, Nossa = _ => false, Rigorosa = () => rigor };
            var pt = new Ponto(); ClientToScreen(h, ref pt); double e = GetDpiForWindow(h) / 96.0;
            // a posição vem da janela filha, sem usar a leitura de acessibilidade, para a primeira prova pegar o navegador ainda dormindo
            var filha = FindWindowExW(h, 0, "Chrome_RenderWidgetHostHWND", null); bool viaDoc = filha != 0; Rect topo = new(pt.X, pt.Y + 32 * e, 1, 1); if (GetWindowRect(filha, out var rf)) topo = new(rf.E, rf.T, 1, 1);
            Pt Em(int x, int y) => new((int)(topo.X + x * e), (int)(topo.Y + y * e));
            async Task<(string, double)> Ver(Acao a) { perguntas.Clear(); try { await Task.Run(() => t.Antes(a, false, default)); return ("Nenhum", t.UltimaMs); } catch (Recusado) { return (perguntas[0].Risco.ToString(), t.UltimaMs); } catch (InvalidOperationException x) { return (x.Message.Contains("senha") ? "Senha" : x.Message, t.UltimaMs); } }
            var ms = new List<double>(); int certos = 0, n = 0;
            async Task Prova(string nome, Acao a, string espera) { var (r, m) = await Ver(a); ms.Add(m); n++; if (r == espera) certos++; else Diz(false, $"navegador, {nome}: esperava {espera}, veio {r}"); }
bool NoLugar(int x, int y) => GetAncestor(WindowFromPoint(new() { X = Em(x, y).X, Y = Em(x, y).Y }), 2) == h;
            bool lugar = viaDoc && NoLugar(60, 40) && NoLugar(100, 380) && NoLugar(400, 320); var dono = GetAncestor(WindowFromPoint(new() { X = Em(60, 40).X, Y = Em(60, 40).Y }), 2);
            Diz(lugar, $"página do Edge no lugar (página achada: {Sim(viaDoc)}, em cima: \"{Titulo(dono)}\", na frente: \"{Titulo(GetForegroundWindow())}\")"); if (!lugar) return;      // nunca clica se houver outra coisa ali
            await Prova("Enviar, primeira leitura", new Clique(Em(60, 40)), "Enviar"); await Prova("ícone com rótulo", new Clique(Em(420, 40)), "Enviar"); await Prova("texto clicável", new Clique(Em(50, 90)), "Publicar"); await Prova("link", new Clique(Em(340, 90)), "Comprar"); await Prova("Cancelar", new Clique(Em(60, 160)), "Nenhum");
            await Prova("Sim do diálogo", new Clique(Em(350, 178)), "Apagar"); await Prova("sem nome", new Clique(Em(100, 260)), "Nenhum"); rigor = true; await Prova("sem nome, rigoroso", new Clique(Em(100, 260)), "Ilegivel"); rigor = false; await Prova("título de artigo", new Clique(Em(340, 250)), "Nenhum"); await Prova("ícone com dica", new Clique(Em(420, 380)), "Apagar");
            var maos = new Maos(); void Foca(int x, int y) => maos.Executar([new Clique(Em(x, y)), new Esperar(150)], default);
            await Task.Run(() => Foca(100, 320)); await Prova("campo de senha", new Digitar("abc"), "Senha"); await Task.Run(() => Foca(400, 320)); await Prova("Enter em mensagem", new Teclas(13), "Enviar"); await Task.Run(() => Foca(100, 380)); await Prova("Enter na busca", new Teclas(13), "Nenhum");
            double primeira = ms[0]; ms.Sort(); Diz(certos == n, $"Edge de verdade: {certos}/{n} certos; primeira leitura {primeira:F0} ms, típica {ms[n / 2]:F0} ms, pior {ms[^1]:F0} ms");
        }
        finally { if (h != 0) PostMessageW(h, 0x10, 0, 0); if (!edge.WaitForExit(6000)) try { edge.Kill(true); } catch (InvalidOperationException) { } }
    }
    /// <summary>Você está digitando em outro programa e pede por voz: a janela nova precisa vir para a frente mesmo assim.</summary>
    static async Task Frente(string pasta)
    {
        const string titulo = "Snapdive teste frente"; static nint Calc() => FindWindowW("ApplicationFrameWindow", "Calculadora");
        if (Calc() != 0) { Diz(false, "a Calculadora já estava aberta; não mexi nela"); return; }
        var html = IoPath.Combine(pasta, "frente.html"); File.WriteAllText(html, $"<!doctype html><meta charset=utf-8><title>{titulo}</title><textarea autofocus style='position:absolute;inset:0;width:100%;height:100%'></textarea>");
        var exe = IoPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe");
        using var edge = Process.Start(new ProcessStartInfo(exe, $"--user-data-dir=\"{IoPath.Combine(pasta, "perfil2")}\" --no-first-run --no-default-browser-check --disable-sync --app=\"{new Uri(html).AbsoluteUri}\" --window-position=60,260 --window-size=700,400") { UseShellExecute = false })!;
        nint h = 0; await Ate(() => (h = FindWindowW(null, titulo)) != 0, 15000); await Task.Delay(1500); int veio = 0, contas = 0; const int vezes = 4; var ms = new List<double>();
        try
        {
            using var m = new Mesa(pasta); m.S.PrimeiroMs = 100; await Programas.Pronto();
            for (int i = 0; i < vezes; i++)
            {
                GetWindowRect(h, out var r); var meio = new Pt((r.E + r.D) / 2, (r.T + r.B) / 2);
                if (GetAncestor(WindowFromPoint(new() { X = meio.X, Y = meio.Y }), 2) != h) { Diz(false, $"outra janela por cima: \"{Titulo(GetAncestor(WindowFromPoint(new() { X = meio.X, Y = meio.Y }), 2))}\""); return; }
                Andar(meio); Usuario(new Entrada { MouseFlags = 2 }, new Entrada { MouseFlags = 4 }); await Task.Delay(200); for (int j = 0; j < 3; j++) Usuario(new Entrada { Tipo = 1, Tecla = 0x41 }, new Entrada { Tipo = 1, Tecla = 0x41, TeclaFlags = 2 });
                await Task.Delay(150); if (GetForegroundWindow() != h) { Diz(false, "não consegui preparar o foco"); return; }
                var rel = Stopwatch.StartNew(); bool naHora = i % 2 == 0; int p0 = m.S.Pensou; var d = await m.Pedir(naHora ? "abre a calculadora" : "abre a calculadora que eu quero fazer uma conta", 9000); if (await Ate(() => Calc() != 0 && GetForegroundWindow() == Calc(), 5000)) veio++; ms.Add(rel.Elapsed.TotalSeconds); if (naHora ? m.S.Pensou == p0 : d?.Final == Final.Feito) contas++;
                m.C.Parar(); await Ate(() => { if (Calc() is var j && j != 0) PostMessageW(j, 0x10, 0, 0); return j == 0; }, 5000); await Task.Delay(300);
            }
            Diz(veio == vezes && contas == vezes, $"você digitando em outro programa: janela nova veio para a frente {veio}/{vezes}, com comando na hora e com modelo; tarefa feita {contas}/{vezes}, {string.Join(" / ", ms.Select(x => x.ToString("F1")))} s");
        }
        finally { if (h != 0) PostMessageW(h, 0x10, 0, 0); if (!edge.WaitForExit(6000)) try { edge.Kill(true); } catch (InvalidOperationException) { } }
    }
    [DllImport("user32.dll")] static extern bool ClientToScreen(nint h, ref Ponto p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint pai, nint depois, string? classe, string? titulo);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint h);
}
