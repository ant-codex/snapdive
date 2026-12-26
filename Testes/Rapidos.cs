using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Snapdive.Idiomas;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using static Snapdive.Motor.Win32;
namespace Snapdive.Testes;

public static partial class Modelos
{
    // ---------- comandos na hora, sem modelo ----------
    static async Task Rapidos(string pasta)
    {
        Diz(Instantaneo.Confusas() is { Count: 0 } or null, "nenhuma frase aponta para dois comandos nem se confunde com parar, sim ou fechar: " + string.Join(", ", Instantaneo.Confusas()));
        var menu = new[] { "Google Chrome", "Word", "WordPad", "Visual Studio Code", "Spotify", "Editor de Vídeo", "Editor de Vídeo Pro", "Microsoft Edge", "Bloco de Notas" }.Select(n => (n, n)).ToList(); string? E(string s) => Programas.Exato(s, menu);
        Diz(E("chrome") == "Google Chrome" && E("word") == "Word" && E("code") == "Visual Studio Code" && E("bloco de notas") == "Bloco de Notas" && E("video") == null && E("pro") == null && E("a porta") == null && E("chrome e entra no youtube") == null, "programa pelo nome só quando não há dúvida");

        using var m = new Mesa(pasta); var (c, k) = (m.C, m.K); m.S.Pensa = _ => Agir("", "feito", "Fui eu, o modelo.");
        var campo = new TextBox { Height = 60, FontSize = 18, Text = "abc" }; var linhas = new StackPanel(); for (int i = 0; i < 300; i++) linhas.Children.Add(new TextBlock { Text = "linha " + i, FontSize = 18, Foreground = Brushes.White });
        var rolo = new ScrollViewer { Content = linhas }; var tudo = new DockPanel(); DockPanel.SetDock(campo, Dock.Top); tudo.Children.Add(campo); tudo.Children.Add(rolo);
        var w = new Window { Title = "Teste de comandos", Content = tudo, Width = 900, Height = 700, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = new SolidColorBrush(Color.FromRgb(70, 80, 90)), Topmost = true }; w.Show(); w.Activate(); campo.Focus(); await Task.Delay(500);
        await Programas.Pronto(); var abriu = new List<string>(); c.AoAbrir = (a, _) => abriu.Add(a); var h = new System.Windows.Interop.WindowInteropHelper(w).Handle;

        async Task<(bool Local, double Ms)> Pede(string t) { w.Activate(); campo.Focus(); await Task.Delay(120); int antes = m.S.Pensou; var rel = Stopwatch.StartNew(); c.AoReceber!(t); while (k.Ultimo == null && rel.ElapsedMilliseconds < 5000) await Task.Delay(5); double ms = rel.Elapsed.TotalMilliseconds; await Task.Delay(120); return (m.S.Pensou == antes, ms); }
        double y0 = rolo.VerticalOffset; var um = await Pede("Desce a página, por favor"); double y1 = rolo.VerticalOffset; var dois = await Pede("mais um pouco"); double y2 = rolo.VerticalOffset; await Pede("sobe um pouquinho"); double y3 = rolo.VerticalOffset;
        Diz(um.Local && dois.Local && y1 > y0 + 100 && y2 > y1 + 100 && y3 < y2 && y3 > y1 - 200, $"rola a página em {um.Ms:0} ms, repete com \"mais um pouco\" e sobe: {y0:0} → {y1:0} → {y2:0} → {y3:0}");
        var guardado = Clipboard.ContainsText() ? Clipboard.GetText() : null; var sel = await Pede("seleciona tudo"); await Pede("copia"); campo.CaretIndex = 3; campo.Select(3, 0); var cola = await Pede("cola aqui"); string depois = campo.Text; await Pede("desfaz isso"); string voltou = campo.Text; if (guardado != null) Clipboard.SetText(guardado); else Clipboard.Clear();
        Diz(sel.Local && cola.Local && depois == "abcabc" && voltou == "abc", $"seleciona, copia, cola e desfaz sem modelo: \"{depois}\", \"{voltou}\", {cola.Ms:0} ms");
        await Pede("aperta backspace"); Diz(campo.Text != "abc", $"aperta uma tecla pelo nome: \"{campo.Text}\"");

        if (Programas.Exato("calculadora") is { } calc) { var a = await Pede("abre a calculadora"); Diz(a.Local && abriu.SequenceEqual([calc]), $"abre um programa em {a.Ms:0} ms: {string.Join(",", abriu)}"); } else Diz(false, "este PC não tem a Calculadora");
        // o que tem dúvida continua com o cérebro
        foreach (var t in new[] { "nova aba", "desce a página até achar o preço", "abre o site do banco", "salva a tabela no desktop", "copia o texto da página", "aperta o botão azul", "fecha a janela" }) { var r = await Pede(t); if (r.Local) Diz(false, $"\"{t}\" devia ir para o modelo"); }
        Diz(true, "frases com dúvida, ou fora do lugar, vão para o modelo");
        string mandou = ""; m.S.Pensa = r => { mandou = string.Join(" ", r.Usuario); return Agir("", "feito", "Ok."); }; await Pede("desce"); await Pede("o que eu pedi agora?"); Diz(m.ErrosDoSimulador.Length == 0, "o cérebro fica sabendo do que foi feito sem ele" + m.ErrosDoSimulador);

        // clicar pelo nome, sem modelo
        (string T, string N, bool G)[] pedidos = [("Clica em Entrar", "entrar", false), ("clica no botão de enviar, por favor", "enviar", false), ("Snapdive, clique no link Saiba mais", "saiba mais", false), ("click on Sign in", "sign in", false), ("click the Save button", "save", false), ("vai para a guia do YouTube", "youtube", true), ("troca para a aba do Gmail", "gmail", true), ("go to the GitHub tab", "github", true), ("haz clic en Enviar", "enviar", false)];
        var falhou = pedidos.Where(x => Instantaneo.Clicar(x.T) is not { } r || r.Nome != x.N || r.Guia != x.G).Select(x => $"{x.T} → {Instantaneo.Clicar(x.T)}").ToList(); string[] soltas = ["desce a página", "o que você acha de clicar?", "vai para o banco", "abre o youtube", "toca Queen"]; Diz(falhou.Count == 0 && soltas.All(t => Instantaneo.Clicar(t) == null), $"entende \"clica em X\" e \"vai para a guia do X\": {string.Join("; ", falhou)}");
        int enviou = 0, salvou = 0; var b1 = new Button { Content = "Enviar relatório", Width = 200, Height = 40 }; b1.Click += (_, _) => enviou++; Button Igual() { var b = new Button { Content = "Salvar rascunho", Width = 200, Height = 40 }; b.Click += (_, _) => salvou++; return b; } var pilha = new StackPanel(); pilha.Children.Add(b1); pilha.Children.Add(Igual()); pilha.Children.Add(Igual()); w.Content = pilha; await Task.Delay(300);
        var clicou = await Pede("clica em enviar relatório"); await Task.Delay(100); Diz(clicou.Local && enviou == 1, $"clica pelo nome sem modelo, com a setinha indo até lá: {clicou.Ms:0} ms, {enviou} clique"); var dois2 = await Pede("clica em salvar rascunho"); Diz(!dois2.Local && salvou == 0, "com dois iguais na tela, quem decide é o modelo"); w.Content = tudo; await Task.Delay(200);

        // pela voz: só com duas palavras ou o nome dele
        Imediato? V(string t, bool voz = true) => Instantaneo.Ler(t, voz, null, h, _ => _ => { });
        Diz(V("desce") == null && V("copia") == null && V("Snapdive, desce") != null && V("desce a página") != null && V("copia isso.") != null && V("mais um pouco") == null, "pela voz, palavra solta de conversa não mexe em nada");
        string[] outras = ["scroll down please", "baja la página, por favor", "descends un peu", "nach unten scrollen", "scorri in basso", "прокрути вниз", "下にスクロールして", "아래로 스크롤", "向下滚动一点", "turn up the volume", "sube el volumen", "monte le son", "mach lauter", "alza il volume", "сделай громче", "音量を上げて", "볼륨 올려줘", "调高音量"];
        var nao = outras.Where(t => V(t) == null).ToList(); Diz(nao.Count == 0, $"entende nas dez línguas, sem trocar a do menu: {outras.Length - nao.Count}/{outras.Length} {string.Join("; ", nao)}");
        m.Contas.Apagar("openrouter"); var sem = await Pede("desce"); Diz(sem.Local && !c.Menu.IsVisible, "funciona até sem conta nenhuma conectada"); w.Close();
    }
}
