using System.Diagnostics;
using System.Windows.Automation;
using Snapdive.Modelos;
using Snapdive.Motor;
using Snapdive.Seguranca;
using static Snapdive.Motor.Win32;
namespace Snapdive.Testes;

public static partial class Modelos
{
    /// <summary>Abre de verdade, clicando nos ícones: a Calculadora pelo menu Iniciar e uma página em branco pelo navegador. Fecha só o que abriu.</summary>
    static async Task AVistas(string pasta)
    {
        await Programas.Pronto(); AVista.Preparar(); await Task.Delay(1500); GetCursorPos(out var casa); var passos = new List<(Pt P, long T)>(); var rel = Stopwatch.StartNew(); var maos = new Maos { AoMover = p => passos.Add((p, rel.ElapsedMilliseconds)) };
        // o caminho da setinha
        Maos.Mover(new(200, 200)); passos.Clear(); double ini = rel.Elapsed.TotalMilliseconds; await Task.Run(() => maos.Andar(new(1300, 700), default)); double levou = rel.Elapsed.TotalMilliseconds - ini;
        int pontos = passos.Select(x => x.P).Distinct().Count(); GetCursorPos(out var chegou); Diz(pontos >= 6 && levou < 260 && chegou.X == 1300 && chegou.Y == 700, $"a setinha anda até o alvo: {pontos} pontos em {levou:F0} ms, chegou em {chegou.X},{chegou.Y}");

        var calc = Programas.Exato("calculadora"); if (calc == null || Process.GetProcessesByName("CalculatorApp").Length > 0) { Diz(true, "Calculadora aberta ou ausente: abertura à vista pulada (NÃO TESTADA)"); return; }
        passos.Clear(); ini = rel.Elapsed.TotalMilliseconds; string erro = ""; await Task.Run(() => { try { Programas.Abrir("calculadora", false, new CancellationTokenSource(15000).Token, maos); } catch (Exception e) { erro = e.Message; } }); levou = rel.Elapsed.TotalMilliseconds - ini;
        var h = GetForegroundWindow(); bool abriu = Titulo(h).Contains(calc, StringComparison.OrdinalIgnoreCase); Diz(abriu && passos.Count > 5, $"abre a Calculadora clicando no Windows: {Sim(abriu)}, {levou:F0} ms, a setinha passou por {passos.Select(x => x.P).Distinct().Count()} pontos {erro} [{string.Join("; ", AVista.Passos)}]");
        if (abriu)
        {
            SetForegroundWindow(FindWindowW("Shell_TrayWnd", null)); await Task.Delay(300); var b = await Task.Run(() => AVista.Botao(calc, "", default)); Diz(b is { Janelas: 1 }, $"botão dela na barra de tarefas: {b}");
            PostMessageW(h, 0x10, 0, 0); await Task.Delay(700);
        }
        ini = rel.Elapsed.TotalMilliseconds; bool foi = false; var antes = GetForegroundWindow(); await Task.Run(() => { try { foi = AVista.Site(maos, "https://example.com/", new CancellationTokenSource(15000).Token); } catch (Exception e) { erro = e.Message; } }); levou = rel.Elapsed.TotalMilliseconds - ini;
        bool pagina = await Ate(() => Titulo(GetForegroundWindow()).Contains("Example Domain"), 8000); Diz(foi && pagina, $"site pelo navegador, com o endereço digitado na barra: {Sim(foi)}, {levou:F0} ms, página aberta: {Sim(pagina)} \"{Titulo(GetForegroundWindow()).Length} letras no título\" {erro} [{string.Join("; ", AVista.Passos)}]");
        if (pagina) { await Task.Run(() => maos.Executar([new Teclas(17, 87)], default)); await Task.Delay(300); }      // fecha só a aba do teste
        // pelo app inteiro, com as travas ligadas: programa sem modelo, e site a pedido do cérebro
        using (var m = new Mesa(pasta))
        {
            var (s, c, k) = (m.S, m.C, m.K); s.PrimeiroMs = 60; c.Ponteiro.Preparar(); var t = Stopwatch.StartNew(); c.AoReceber!("abre a calculadora"); while (k.Ultimo == null && t.ElapsedMilliseconds < 12000) await Task.Delay(20); double um = t.Elapsed.TotalMilliseconds; h = GetForegroundWindow(); bool foi1 = Titulo(h).Contains(calc, StringComparison.OrdinalIgnoreCase);
            Diz(foi1 && k.Ultimo?.Final == Final.Feito && s.Pensou == 0 && AVista.Passos.Any(x => x.Contains("resultado em")), $"\"abre a calculadora\" pelo app: {k.Ultimo?.Final} em {um:F0} ms, sem modelo, à vista [{string.Join("; ", AVista.Passos)}]"); if (foi1) { PostMessageW(h, 0x10, 0, 0); await Task.Delay(700); }
            s.Pensa = _ => Agir("""{"t":"abrir","alvo":"https://example.com/"}""", "feito", "Abri."); var d = await m.Pedir("quero ver o site de exemplo"); pagina = await Ate(() => Titulo(GetForegroundWindow()).Contains("Example Domain"), 8000);
            Diz(pagina && d?.Final == Final.Feito && c.Perguntando == null && AVista.Passos.Any(x => x.Contains("navegador na frente")), $"site pedido pelo cérebro, com as travas: {d?.Final}, página {Sim(pagina)} [{string.Join("; ", AVista.Passos)}]{m.ErrosDoSimulador}"); if (pagina) { await Task.Run(() => maos.Executar([new Teclas(17, 87)], default)); await Task.Delay(300); }
        }
        Maos.Mover(new(casa.X, casa.Y));
    }
}
