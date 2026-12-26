using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using static Snapdive.Motor.Win32;
namespace Snapdive.Testes;

public static partial class Modelos
{
    // ---------- de olho na tela ----------
    static async Task Acompanha(string pasta, string? foto)
    {
        var p = new Painel(); p.Show(); await Task.Delay(400); using var m = new Mesa(pasta); var (s, c) = (m.S, m.C); s.PrimeiroMs = 60; s.PedacosPorSegundo = 2000; var fundo = (Canvas)p.Content; await p.Zerar();
        const string Vigiar = ",\"vigiar\":{\"o_que\":\"ele fazer a conta\",\"cada\":1}}"; string Olho(string acoes, string falar = "", string? vigiar = null) => Agir(acoes, "acompanhar", falar, "Aula")[..^1] + (vigiar ?? "}");
        void Mexer() { for (int i = 0; i < 6; i++) { Usuario(new Entrada { Tipo = 0, Dx = 9, Dy = 5, MouseFlags = 1 }); } }

        // aula: marca, espera, corrige e termina; o mouse é do usuário o tempo todo
        int chamadas = 0; string aviso = ""; bool folha = false;
        s.Pensa = r => { chamadas++; aviso = r.Usuario.LastOrDefault(t => t.Contains("Tela agora")) ?? ""; return chamadas switch { 1 => Olho("""{"t":"mostrar","nome":"passo","forma":"circulo","x":310,"y":770,"rx":280,"ry":50}""", "Escreve aqui.", Vigiar), 2 => Olho(""), 3 => Olho("""{"t":"apagar_desenhos","nome":"passo"},{"t":"mostrar","nome":"certo","forma":"circulo","x":900,"y":500,"rx":120,"ry":90,"cor":"verde"}""", "Isso!"), _ => Agir("", "feito", "Aula dada.") }; };
        c.AoReceber!("me ensina a fazer a conta"); await Ate(() => c.Barra.Estado == Estado.Acompanhando, 8000); await Task.Delay(1500); int parado = chamadas; await Task.Delay(3500);
        Diz(chamadas == 1 && parado == 1 && c.Barra.Parar.IsEnabled && m.K.Agente.Ocupado, $"de olho na tela: parada por 5 s, {chamadas} consulta, botão de parar visível");
        Mexer(); await Task.Delay(500); bool segue = c.Barra.Estado == Estado.Acompanhando; p.Campo.Text = "12 + 30 = 41"; await Ate(() => chamadas == 2, 5000); await Task.Delay(600); bool calado = chamadas == 2 && c.Lousa.Ids.Count == 1;
        GetCursorPos(out var antes); p.Campo.Text = "12 + 30 = 42 pronto"; await Ate(() => chamadas == 3, 5000); await Ate(() => c.Lousa.Riscando, 2000); await Task.Delay(300); GetCursorPos(out var durante); await Ate(() => !c.Lousa.Riscando, 5000);
        Diz(segue && calado && antes.X == durante.X && antes.Y == durante.Y, $"você usa o mouse e ele segue olhando: {Sim(segue)}; mudança sem importância, fica calado: {Sim(calado)}; desenha sem pegar o seu mouse: {Sim(antes.X == durante.X && antes.Y == durante.Y)}");
        Diz(aviso.Contains("Você está acompanhando: ele fazer a conta") && aviso.Contains("A tela mudou") && c.Lousa.Lista() is [{ Nome: "certo" }], "o cérebro lembra o combinado e troca a marca do passo");
        c.AoReceber!("pode acabar"); await Ate(() => !m.K.Agente.Ocupado, 5000); Diz(chamadas == 4 && m.K.Ultimo?.Final == Final.Feito && c.Barra.Estado == Estado.Pronto, $"falar com ele no meio funciona: \"{m.K.Ultimo?.Falar}\"{m.ErrosDoSimulador}"); c.Lousa.Limpar();

        // quando algo aparece ele clica, devolve o mouse e volta a olhar; parar é na hora
        await p.Zerar(); chamadas = 0; s.Pensa = r => { chamadas++; return chamadas == 1 ? Olho("", "", Vigiar) : r.Volta > 0 && chamadas == 2 ? Olho(Clicar(r.Alvo())) : Olho(""); }; c.AoReceber!("troca de câmera quando mudar"); await Ate(() => c.Barra.Estado == Estado.Acompanhando, 5000); await Task.Delay(1300);
        fundo.Background = new SolidColorBrush(Color.FromRgb(60, 60, 90)); await Ate(() => p.Acertos == 1, 6000); bool voltou = await Ate(() => c.Barra.Estado == Estado.Acompanhando, 4000); Diz(p.Acertos == 1 && voltou, $"mudou, ele clicou ({p.Acertos}) e voltou a olhar: {Sim(voltou)}");
        var rel = Stopwatch.StartNew(); c.Parar(); await Ate(() => !m.K.Agente.Ocupado, 3000); int fim = chamadas; double ms = rel.Elapsed.TotalMilliseconds; fundo.Background = new SolidColorBrush(Color.FromRgb(86, 104, 120)); await Task.Delay(1800); Diz(m.K.Ultimo?.Final == Final.Parado && chamadas == fim && ms < 300, $"parar de olhar: em {ms:0} ms, sem consultas depois");

        // contar repetições: as fotos continuam enquanto o cérebro pensa
        var bola = new Ellipse { Width = 120, Height = 120, Fill = Brushes.White }; fundo.Children.Add(bola); Canvas.SetLeft(bola, 740); var anda = Stopwatch.StartNew(); var t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(30) };
        t.Tick += (_, _) => Canvas.SetTop(bola, 380 - 200 * Math.Cos(anda.Elapsed.TotalSeconds * Math.PI)); t.Start();      // uma repetição a cada 2 s
        s.PrimeiroMs = 1200; chamadas = 0; var fotos = new List<(int N, double S)>(); long primeira = 0, ultima = 0;
        s.Pensa = r => { chamadas++; if (r.Usuario.LastOrDefault(x => x.Contains("Folha com")) is { } f && Regex.Match(f, @"com (\d+) fotos.* em ([\d.]+) s") is { Success: true } g) { fotos.Add((int.Parse(g.Groups[1].Value), double.Parse(g.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture))); ultima = Environment.TickCount64; if (primeira == 0) primeira = ultima; if (foto != null && fotos.Count == 2 && s.Penultima != null) File.WriteAllBytes($"{foto}-folha.jpg", s.Penultima); }
            return Olho("", "", ",\"vigiar\":{\"o_que\":\"contar as subidas\",\"cada\":2,\"movimento\":true,\"x\":600,\"y\":100,\"largura\":400,\"altura\":600}}"); };
        c.AoReceber!("conta quantas vezes sobe"); await Task.Delay(13000); c.Parar(); await Ate(() => !m.K.Agente.Ocupado, 3000); t.Stop(); fundo.Children.Remove(bola);
        double visto = fotos.Skip(1).Sum(f => f.S), passou = (ultima - primeira) / 1000.0; folha = fotos.Count >= 4 && fotos.Skip(1).All(f => f.N is >= 8 and <= 16) && Math.Abs(visto - passou) < 0.5;
        Diz(folha, $"contar movimento: {fotos.Count} folhas, {string.Join(", ", fotos.Select(f => f.N))} fotos; cobrem {visto:0.0} s de {passou:0.0} s, sem buraco{m.ErrosDoSimulador}"); p.Close();
    }
}
