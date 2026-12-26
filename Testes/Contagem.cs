using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Snapdive.Modelos;
using Snapdive.Motor;
using Snapdive.Interface;
using static Snapdive.Motor.Win32;
namespace Snapdive.Testes;

public static partial class Modelos
{
    // ---------- contagem de movimento, sem modelo ----------

    /// <summary>Uma pessoa de mentira numa câmera de mentira: x e escala do corpo, quanto agachou, quanto o braço subiu.</summary>
    static Quadro Pessoa(Random r, double x, double k, double braco, double ruido, double brilho)
    {
        const int L = 320, A = 240; var b = new byte[L * A * 4]; double yc = 70 + k * 55;
        for (int y = 0; y < A; y++) for (int u = 0; u < L; u++)
        {
            double v = 120 + 30 * Math.Sin(u * .05) + 20 * Math.Sin(y * .09 + u * .02), dx = u - x; bool cabeca = dx * dx + (y - yc + 38) * (y - yc + 38) < 225, tronco = Math.Abs(dx) < 20 && y > yc - 22 && y < yc + 45, pernas = Math.Abs(Math.Abs(dx) - 11 - k * 9) < 8 && y >= yc + 45 && y < 215;
            double by = yc + 5 - Math.Sin(braco) * 45, bx = Math.Cos(braco) * 45; bool mao = Math.Abs(y - (yc - 5) - (by - yc + 5) * Math.Clamp((Math.Abs(dx) - 18) / Math.Max(1, bx), 0, 1)) < 7 && Math.Abs(dx) >= 18 && Math.Abs(dx) < 24 + bx;
            if (cabeca) v = 205; else if (tronco) v = 45; else if (mao) v = 190; else if (pernas) v = 70; v = v * brilho + (r.NextDouble() - .5) * 2 * ruido; int o = (y * L + u) * 4; b[o] = b[o + 1] = b[o + 2] = (byte)Math.Clamp(v, 0, 255); b[o + 3] = 255;
        }
        return new(L, A, L * 4, b);
    }

    static async Task Contagem(string pasta)
    {
        // cada parte: segundos e o que o corpo faz de 0 a 1 nesse tempo
        static double Vai(double f) => (1 - Math.Cos(f * 2 * Math.PI)) / 2; const double Baixo = -1.2;
        (double S, Func<double, (double X, double K, double B)> F) Rep(double s) => (s, f => (160, Vai(f), Baixo)); (double, Func<double, (double, double, double)>) Fica(double s) => (s, f => (160 + 1.5 * Math.Sin(f * s * 2), 0, Baixo)); (double, Func<double, (double, double, double)>) Curva(double s) => (s, f => (160, 0, Baixo + Vai(f) * 2.2)); (double, Func<double, (double, double, double)>) Entra(double s) => (s, f => (40 + 120 * f, 0, Baixo)); (double, Func<double, (double, double, double)>) Sai(double s) => (s, f => (160 + 150 * f, 0, Baixo));
        static IEnumerable<T> V<T>(int n, Func<int, T> f) => Enumerable.Range(0, n).Select(f);
        (string Nome, int Certo, double Ruido, double Brilho, IEnumerable<(double, Func<double, (double, double, double)>)> Partes)[] casos =
        [
            ("10 agachamentos seguidos", 10, 6, 0, [Fica(2), .. V(10, _ => Rep(2.6)), Fica(1)]),
            ("8 com descanso em pé entre eles", 8, 6, 0, [Fica(3), .. V(8, i => new[] { Rep(2.2), Fica(1 + i % 4) }).SelectMany(x => x)]),
            ("câmera ruim, luz variando", 9, 28, .12, [Fica(2), .. V(9, _ => Rep(2.4)), Fica(1)]),
            ("cansando, de 1,5 s a 5 s", 8, 8, 0, [Fica(2), .. V(8, i => Rep(1.5 + i * .5)), Fica(1)]),
            ("pausa de 12 s no meio", 10, 8, 0, [Fica(2), .. V(6, _ => Rep(2.4)), Fica(12), .. V(4, _ => Rep(2.4)), Fica(1)]),
            ("rosca, só o braço mexe", 12, 8, 0, [Fica(2), .. V(12, _ => Curva(1.8)), Fica(1)]),
            ("rápido, 0,8 s cada", 20, 8, 0, [Fica(2), .. V(20, _ => Curva(.8)), Fica(1)]),
            ("chega andando e depois faz 6", 6, 8, 0, [Entra(2.5), Fica(3), .. V(6, _ => Rep(2.6)), Fica(1)]),
            ("faz 6 e vai embora", 6, 8, 0, [Fica(2), .. V(6, _ => Rep(2.6)), Fica(2), Sai(2)]),
            ("chega, faz 5, sai, volta e faz 4", 9, 8, 0, [Entra(2.5), Fica(3), .. V(5, _ => Rep(2.6)), Fica(1), Sai(2), Entra(2.5), Fica(2), .. V(4, _ => Rep(2.6)), Fica(1)]),
            ("anda de lado enquanto faz", 14, 8, 0, [Fica(2), .. V(14, i => (2.4, (Func<double, (double, double, double)>)(f => (160 - (i + f) * 5, Vai(f), Baixo)))), Fica(1)]),
            ("60 seguidas", 60, 8, 0, [Fica(2), .. V(60, i => Rep(2 + i % 3 * .4)), Fica(1)]),
            ("rápido, corpo todo, 0,9 s", 15, 8, 0, [Fica(2), .. V(15, _ => Rep(.9)), Fica(1)]),
            ("parado, só ruído", 0, 28, .1, [Fica(25)]),
        ];
        var saidas = await Task.WhenAll(casos.Select((c, i) => Task.Run(() =>
        {
            var r = new Random(7 + i); var n = new Contador(); double t = 0; var passos = new List<int>(); long pior = 0; double luz = 1;
            foreach (var (s, f) in c.Partes) { double ini = t; while (t - ini < s) { var (x, k, b) = f((t - ini) / s); luz = 1 + c.Brilho * Math.Sin(t * .7); var v = Contador.Olhar(Pessoa(r, x, k, b, c.Ruido, luz), null); long a = Stopwatch.GetTimestamp(); n.Ver((long)(t * 1000), v); pior = Math.Max(pior, Stopwatch.GetTimestamp() - a); if (passos.Count == 0 || passos[^1] != n.Total) passos.Add(n.Total); t += .08 + r.NextDouble() * .04; } }
            return (n.Total, Volta: passos.Zip(passos.Skip(1)).Count(p => p.Second < p.First), Ms: pior * 1000.0 / Stopwatch.Frequency, n.Conta);
        })));
        for (int i = 0; i < casos.Length; i++) Diz(Math.Abs(saidas[i].Total - casos[i].Certo) <= (casos[i].Nome.Contains("sai, volta") ? 1 : 0), $"{casos[i].Nome}{(casos[i].Nome.Contains("sai, volta") ? " (vale 1 de diferença)" : "")}: contou {saidas[i].Total} de {casos[i].Certo}; voltou atrás {saidas[i].Volta} vezes; conta mais lenta {saidas[i].Ms:0.0} ms; {(saidas[i].Total == casos[i].Certo && saidas[i].Volta == 0 ? saidas[i].Conta.Split(',')[0] : saidas[i].Conta)}");

        // do pedido ao número na tela
        var p = new Painel(); p.Show(); await Task.Delay(400); using var m = new Mesa(pasta); var (sim, cab, k2) = (m.S, m.C, m.K); var fundo = (Canvas)p.Content; await p.Zerar();
        var bola = new Ellipse { Width = 120, Height = 120, Fill = Brushes.White }; fundo.Children.Add(bola); Canvas.SetLeft(bola, 740); Canvas.SetTop(bola, 180); var anda = new Stopwatch(); int fazer = 5; var tic = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(25) };
        tic.Tick += (_, _) => { double v = Math.Min(fazer, anda.Elapsed.TotalSeconds / 1.6); Canvas.SetTop(bola, 180 + 380 * Vai(v % 1)); }; tic.Start();
        int chamou = 0; string tela = ""; sim.Pensa = r => { chamou++; tela = r.Usuario.LastOrDefault(u => u.Contains("Tela agora")) ?? ""; return chamou == 1 ? Agir("""{"t":"mostrar","nome":"placar","forma":"texto","texto":"0","x":1300,"y":300,"tamanho":200}""", "acompanhar", "", "Contagem")[..^1] + ",\"vigiar\":{\"o_que\":\"contar\",\"cada\":2,\"contar\":\"placar\",\"ate\":5,\"x\":600,\"y\":100,\"largura\":400,\"altura\":640}}" : Agir("", "feito", "Cinco, fechou!"); };
        cab.AoReceber!("conta 5 agachamentos"); await Ate(() => cab.Barra.Estado == Estado.Acompanhando, 6000); await Task.Delay(700); var vistos = new List<string>(); anda.Start(); var lim = Stopwatch.StartNew(); while (k2.Agente.Ocupado && lim.Elapsed.TotalSeconds < 13) { var x = cab.Lousa.Textos().LastOrDefault() ?? ""; if (x.Length > 0 && (vistos.Count == 0 || vistos[^1] != x)) vistos.Add(x); await Task.Delay(30); }
        Diz(string.Join(",", vistos) == "0,1,2,3,4,5" && chamou == 2 && tela.Contains("O app contou 5 e chegou na meta") && k2.Ultimo?.Falar.Contains("fechou") == true, $"na tela: {string.Join(", ", vistos)}; {chamou} consultas ao modelo; terminou {lim.Elapsed.TotalSeconds - fazer * 1.6:0.0} s depois da última volta{m.ErrosDoSimulador}"); cab.Lousa.Limpar(); tic.Stop(); p.Close();
    }
}
