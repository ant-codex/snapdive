using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using static Snapdive.Motor.Win32;
namespace Snapdive.Testes;

public static partial class Modelos
{
    // ---------- programas de senha e modo um app só ----------
    static async Task Escondidos(string pasta, string? foto)
    {
        Diz(new[] { "KeePassXC", "1Password", "Bitwarden", "Proton Pass", "keeperpasswordmanager" }.All(Veu.Cofre) && !new[] { "chrome", "excel", "notepad", "keep", "" }.Any(Veu.Cofre), "programas de senha reconhecidos pelo nome");
        var rel = Stopwatch.StartNew(); var todas = Veu.Listar(); double ms = rel.Elapsed.TotalMilliseconds; var erradas = todas.Where(j => { GetWindowThreadProcessId(j.Alca, out var id); try { using var p = Process.GetProcessById((int)id); return p.ProcessName != "ApplicationFrameHost" && !p.ProcessName.Equals(j.Programa, StringComparison.OrdinalIgnoreCase); } catch (ArgumentException) { return false; } }).ToList();
        Diz(todas.Count > 0 && erradas.Count == 0, $"{todas.Count} janelas de verdade listadas em {ms:0.0} ms, com o dono certo");

        static Window J(string t, Color c, double x, double y, double l, double a, UIElement? dentro = null) { var w = new Window { Title = t, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Left = x, Top = y, Width = l, Height = a, Topmost = true, ShowActivated = true, Background = new SolidColorBrush(c), Content = dentro }; w.Show(); return w; }
        static nint H(Window w) => new System.Windows.Interop.WindowInteropHelper(w).Handle;
        int cofre = 0, certo = 0; var bc = new Button { Content = "Copiar senha", Width = 160, Height = 50 }; bc.Click += (_, _) => cofre++; var campo = new TextBox { Width = 200, Height = 30 }; var bp = new Button { Content = "Somar", Width = 120, Height = 40 }; bp.Click += (_, _) => certo++;
        using var m = new Mesa(pasta); var (s, c, k) = (m.S, m.C, m.K);
        var senhas = J("Meu cofre", Colors.Red, 300, 300, 500, 300, new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Children = { bc, campo } }); var plan = J("Planilha", Colors.Lime, 600, 250, 500, 250, bp); nint hs = H(senhas), hp = H(plan);
        Veu.Finge = h => h == hs ? "keepassxc" : h == hp ? "planilha" : null;
        try
        {
            await Task.Delay(400); Quadro q = c.Ver!()!; uint P(int x, int y) => BitConverter.ToUInt32(q.Bgra, y * q.Passo + x * 4) & 0xFFFFFF; const uint cinza = 0x46464A, verde = 0x00FF00;
            bool Vermelho() { for (int y = 0; y < q.Altura; y += 2) for (int x = 0; x < q.Largura; x += 2) if (P(x, y) == 0xFF0000) return true; return false; }
            Diz(P(400, 400) == cinza && P(302, 302) == cinza && P(650, 400) == verde && P(900, 300) == verde && !Vermelho(), $"o cofre sai cinza e o que está na frente dele aparece: {P(400, 400):X6} {P(650, 400):X6}"); if (foto != null) System.IO.File.WriteAllBytes(foto + "-cofre.jpg", q.Jpeg(70, 0.5));
            int vazou = 0; double pior = 0; for (int i = 0; i < 20; i++) { senhas.Left = 100 + i * 9; await Task.Delay(1); var t = Task.Run(() => { var r = Stopwatch.StartNew(); var x = c.Ver!()!; return (x, r.Elapsed.TotalMilliseconds); }); while (!t.IsCompleted) { senhas.Left += 5; await Task.Delay(4); } (q, var gastou) = t.Result; pior = Math.Max(pior, gastou); if (Vermelho()) vazou++; } senhas.Left = 300; await Task.Delay(150);
            Diz(vazou == 0, $"arrastando o cofre durante 20 fotos, nenhuma mostrou: {vazou} vazamentos; foto mais lenta {pior:0} ms");

            int fechando = 0; for (int i = 0; i < 6; i++) { senhas.Show(); await Task.Delay(120); await Task.Run(() => c.Ver!()); if (i % 2 == 0) senhas.Hide(); else senhas.WindowState = WindowState.Minimized; q = (await Task.Run(() => c.Ver!()))!; if (Vermelho()) fechando++; senhas.WindowState = WindowState.Normal; } senhas.Show(); await Task.Delay(700); q = c.Ver!()!;
            Diz(fechando == 0 && P(900, 300) == verde, $"fechando ou minimizando o cofre, nada aparece: {fechando} vazamentos");
            string nota = ""; Pt M(FrameworkElement e) { var p = e.PointToScreen(new(e.ActualWidth / 2, e.ActualHeight / 2)); return new((int)p.X, (int)p.Y); }
            async Task<string> Tenta(string acao, Action<string>? ve = null) { string erro = ""; s.Pensa = r => { if (r.Volta == 0) { ve?.Invoke(r.Usuario.Last(u => u.Contains("Tela agora"))); return Agir(acao, "continuar"); } erro = r.UltimoResultado; return Agir("", "feito", "Ok."); }; await m.Pedir("faz"); return erro; }
            senhas.Activate(); campo.Focus(); await Task.Delay(150); var clica = await Tenta(Clicar(M(bc)), n => nota = n); senhas.Activate(); campo.Focus(); await Task.Delay(100); var digita = await Tenta("""{"t":"digitar","texto":"oi"}"""); senhas.Activate(); campo.Focus(); await Task.Delay(100); var copia = await Tenta("""{"t":"teclas","teclas":"ctrl+c"}""");
            Diz(cofre == 0 && campo.Text == "" && new[] { clica, digita, copia }.All(x => x.Contains("Programa de senhas")), $"clicar, digitar e copiar no cofre: recusados [{clica} | {digita} | {copia}]"); Diz(nota.Contains("escondida") && !nota.Contains("Meu cofre") && nota.Contains("programa de senhas na tela"), "o título do cofre não vai para o modelo, só o aviso");

            // um app só
            senhas.Hide(); m.Cfg.SoApp = "planilha"; m.Cfg.SoAppNome = "Planilha"; await Task.Delay(700); q = c.Ver!()!; Diz(P(20, 20) == cinza && P(1500, 850) == cinza && P(650, 300) == verde && P(1090, 490) == verde, "um app só: aparece ele, o resto fica cinza"); if (foto != null) System.IO.File.WriteAllBytes(foto + "-um.jpg", q.Jpeg(70, 0.5));
            var outra = J("Outra", Colors.Red, 300, 550, 200, 200, new Button { Content = "x", Width = 80, Height = 40 }); await Task.Delay(150); var fora = await Tenta(Clicar(new(400, 650))); outra.Close(); plan.Activate(); await Task.Delay(120);
            string abriu = ""; c.AoAbrir = (a, _) => abriu = a; var abre = await Tenta("""{"t":"abrir","alvo":"calculadora"}"""); var arq = await Tenta("""{"t":"arquivo","fazer":"listar","alvo":"downloads"}"""); var cmd = await Tenta("""{"t":"comando","texto":"Get-Date"}"""); plan.Activate(); await Task.Delay(100); var win = await Tenta("""{"t":"teclas","teclas":"win+r"}""");
            Diz(abriu == "" && new[] { fora, abre, arq, cmd, win }.All(x => x.Contains("um programa só: Planilha")), $"outro programa, arquivos, comandos e tecla do Windows: recusados [{string.Join(" | ", new[] { fora, abre, arq, cmd, win }.Select(x => x.Contains("um programa só") ? "ok" : x))}]");
            await Tenta(Clicar(M(bp))); await Tenta("""{"t":"abrir","alvo":"planilha"}"""); Diz(certo == 1 && abriu == "planilha", "dentro do escolhido, tudo funciona");
            var lidas = c.Veu.Abertos(); c.Ajustes.Abrir(); await Task.Delay(250); if (foto != null) Fotografar(c.Ajustes, foto + "-ajustes"); var ficha = Achar<RadioButton>(c.Ajustes).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == Tr("Programas") + ": " + Tr("Todos")); var marcada = Achar<RadioButton>(c.Ajustes).Any(b => b.Content as string == "Planilha" && b.IsChecked == true); Tocar(ficha); c.Ajustes.Fechar();
            Diz(marcada && m.Cfg.SoApp == "" && lidas.All(x => x.Nome.Length > 0), $"escolha nas configurações, com os {lidas.Length} programas abertos, e volta para todos"); if (m.ErrosDoSimulador.Length > 0) Diz(false, m.ErrosDoSimulador);
        }
        finally { Veu.Finge = null; senhas.Close(); plan.Close(); }
    }
}
