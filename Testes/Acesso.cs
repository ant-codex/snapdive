using System.Diagnostics;
using System.IO;
using System.Windows.Controls;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using Snapdive.Seguranca;
namespace Snapdive.Testes;

public static partial class Modelos
{
    // ---------- acesso total: aviso, administrador e comandos ----------
    static async Task Acesso(string pasta, string? foto)
    {
        var p = new Painel(); p.Show(); await Task.Delay(300); using var m = new Mesa(pasta); var (s, c, cfg, a) = (m.S, m.C, m.Cfg, m.C.Ajustes); s.PrimeiroMs = 40; s.PedacosPorSegundo = 2000;
        var (podeDeFato, subirDeFato) = (Elevacao.ContaPode, Elevacao.Subir); string pedido = ""; bool sim = false; int saiu = 0; c.Saiu += () => saiu++;
        try
        {
            Diz(!Elevacao.Ligada && podeDeFato(), $"este teste roda sem administrador, e a conta pode virar: {Sim(podeDeFato())}");
            Elevacao.Subir = x => { pedido = x; return sim; }; Elevacao.ContaPode = () => true;
            async Task Total() { a.Abrir(); await Task.Delay(80); Tocar(Achar<RadioButton>(a).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Acesso: Total")); await Task.Delay(80); }

            await Total(); bool avisou = a.Avisando && !cfg.AcessoTotal && a.Protegida; if (foto != null) Fotografar(a, foto + "-aviso");
            Tocar(a.BotoesDoAviso.Last()); await Task.Delay(50); bool segurou = a.Avisando && !cfg.AcessoTotal; Tocar(a.BotoesDoAviso.First()); await Task.Delay(50);
            Diz(avisou && segurou && !a.Avisando && !cfg.AcessoTotal && pedido == "", "o botão abre a tela de aviso; clique no susto não vale; cancelar deixa tudo normal");
            async Task Liga() { await Total(); await Task.Delay(750); Tocar(a.BotoesDoAviso.Last()); await Task.Delay(200); }
            await Liga(); Diz(pedido == $"--depois {Environment.ProcessId}" && !cfg.AcessoTotal && saiu == 0 && a.Aviso.Contains("não autorizou"), $"não na tela do Windows: segue normal e aberto (\"{a.Aviso}\")");
            sim = true; await Liga(); Diz(cfg.AcessoTotal && saiu == 1 && File.ReadAllText(cfg.Arquivo).Contains("\"AcessoTotal\": true"), "sim na tela do Windows: salva, abre o Snapdive administrador e fecha este");
            cfg.AcessoTotal = false; pedido = ""; Elevacao.ContaPode = () => false; await Liga(); Diz(cfg.AcessoTotal && pedido == "" && a.Aviso.Contains("não é de administrador"), "conta comum do Windows: vale só para os arquivos, sem pedir senha de outra pessoa");
            c.Menu.Alternar(c.Barra.Area); await Task.Delay(150); bool mostra = Achar<TextBlock>(c.Menu).Any(t => t.Text.StartsWith("Acesso total ·")); c.Menu.Fechar(); a.Abrir(); await Task.Delay(60);
            Tocar(Achar<RadioButton>(a).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Acesso: Normal")); await Task.Delay(60); Diz(mostra && !cfg.AcessoTotal, "o menu mostra quando está ligado, e um toque volta ao normal"); a.Fechar();
        }
        finally { (Elevacao.ContaPode, Elevacao.Subir) = (podeDeFato, subirDeFato); }

        var nome = @"Local\Snapdive.Teste." + Guid.NewGuid().ToString("N"); using (var um = Elevacao.Campainha(nome, out bool p1)) using (var dois = Elevacao.Campainha(nome, out bool p2)) { dois.Set(); Diz(p1 && !p2 && um.WaitOne(500), "abrir de novo só chama o que já está aberto"); }
        var exp = FindWindowExDeTeste(); Diz(!Elevacao.Acima(exp) && !Elevacao.Acima(new System.Windows.Interop.WindowInteropHelper(p).Handle), "janela comum não é confundida com a de administrador");

        // comandos
        string[] olham = ["ipconfig /all", "Get-Process | Sort-Object CPU | Select-Object -First 5", "ping 127.0.0.1 -n 1", "Get-ChildItem C:\\"], mudam = ["ipconfig /flushdns", "Get-Process; Remove-Item C:\\x", "ls $(rm x)", "Get-ChildItem env:", "Get-Process | Stop-Process", "Get-Content C:\\segredo.txt", "whoami > a.txt", "ls | % { rm $_ }", "dir \\\\servidor\\x"];
        var trocados = olham.Where(x => Comandos.Exame(x, true) != null).Concat(mudam.Where(x => Comandos.Exame(x, true) == null)).ToList();
        int negados = 0; foreach (var (x, t) in new[] { ("whoami", false), (@"del C:\Users\x\.snapdive\config.json", true), ("Stop-Process -Name Snapdive", true), ("powershell -enc SQBFAFgAIAAoAE4AZQB3AC0ATwBiAGoA", true) }) try { Comandos.Exame(x, t); } catch (InvalidOperationException) { negados++; }
        Diz(trocados.Count == 0 && negados == 4, $"comando que só olha vai direto, o que muda algo pergunta: {olham.Length + mudam.Length - trocados.Count}/{olham.Length + mudam.Length}{string.Concat(trocados.Select(x => " | " + x))}; sem acesso total, contra o próprio Snapdive ou disfarçado, não roda: {negados}/4");
        cfg.AcessoTotal = true; int n = 0; string cartao = "", visto = ""; bool resp = true; c.Perguntou += async q => { n++; cartao = q.Titulo + " " + q.Detalhe; await Task.Delay(30); c.Responder(resp); };
        string Roda(string x) => $$"""{"t":"comando","texto":{{System.Text.Json.JsonSerializer.Serialize(x)}}}"""; var arq = Path.Combine(pasta, "feito.txt");
        s.Pensa = r => { if (r.Volta == 1) visto = r.UltimoResultado; return r.Volta == 0 ? Agir(Roda("hostname") + "," + Roda($"Set-Content -Path '{arq}' -Value 'ação'; Get-Content '{arq}'")) : Agir("", "feito", "Feito."); };
        var d = await m.Pedir("roda aí", 40000); Diz(d?.Final == Final.Feito && n == 1 && cartao.Contains("Set-Content") && visto.Contains(Environment.MachineName, StringComparison.OrdinalIgnoreCase) && visto.Contains("ação") && visto.Contains("código 0"), $"roda os dois, pergunta só no que muda ({n}), mostra o comando inteiro no cartão e devolve a saída com acento");
        File.Delete(arq); resp = false; await m.Pedir("roda aí", 20000); Diz(!File.Exists(arq), "com não, o comando não roda");
        var rel = Stopwatch.StartNew(); var tarde = Comandos.Rodar("Start-Sleep 30", 2500, default); Diz(tarde.Contains("interrompido") && rel.ElapsedMilliseconds < 6000, $"comando que não termina é interrompido em {rel.Elapsed.TotalSeconds:0.0} s");
        p.Close();
    }
    static nint FindWindowExDeTeste() => Motor.Win32.FindWindowW("Shell_TrayWnd", null);
}
