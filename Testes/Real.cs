using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Seguranca;
namespace Snapdive.Testes;

public static partial class Modelos
{
    /// <summary>Pedidos de verdade ao cérebro escolhido, sobre uma tela lisa: nada seu aparece na imagem. Guarda o que ficou desenhado.</summary>
    /// <param name="pedidos">Separados por |. Os desenhos saem da tela antes do próximo.</param>
    public static int Real(string arquivo, string pedidos, string? foto, string? teto, string? conexao = null, string? modelo = null)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var b = new StringBuilder(); var pasta = Directory.CreateTempSubdirectory("snapdive-real-"); int falhas = 0;
        app.Startup += async (_, _) =>
        {
            try
            {
                var casa = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".snapdive"); double max = double.Parse(teto ?? "0.05", System.Globalization.CultureInfo.InvariantCulture);
                var cfg = Config.Abrir(Path.Combine(pasta.FullName, "config.json")); cfg.Atalho = "Ctrl+Alt+Shift+F9"; cfg.AbrirOuvindo = false; if (conexao != null) { cfg.Conexao = conexao; if (modelo != null) cfg.Escolher(conexao, modelo); }
                var caixa = new Caixa(Path.Combine(casa, "gasto.json"), cfg); cfg.LimiteDia = caixa.Hoje + max; cfg.LimiteMes = 1000;
                var painel = new Window { Title = "Teste real", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, WindowState = WindowState.Maximized, Topmost = true, Background = new SolidColorBrush(Color.FromRgb(214, 226, 236)) }; painel.Show(); await Task.Delay(500);
                using var c = new Cabine(cfg); using var contas = new Contas(casa); using var k = new Central(c, cfg, contas, caixa, Path.Combine(pasta.FullName, "som")); c.Barra.Mostrar(cfg); int n = 0;
                foreach (var p in pedidos.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    n++; c.Lousa.Limpar(); int quadro = 0; long riscou = 0, comecou = Environment.TickCount64; var olho = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                    olho.Tick += (_, _) => { if (!c.Lousa.Riscando) return; if (riscou == 0) b.AppendLine($"    seta riscando aos {(Environment.TickCount64 - comecou) / 1000.0:0.0} s"); riscou += 100; if (foto != null && riscou % 700 == 0) Quadrinho(c, painel, $"{foto}-{n}-meio{++quadro}.png"); }; olho.Start();
                    double g = caixa.Sessao; var rel = System.Diagnostics.Stopwatch.StartNew(); c.AoReceber!(p); await Task.Delay(60); await Ate(() => !k.Agente.Ocupado, 150000); double t = rel.Elapsed.TotalSeconds; await Task.Delay(900);
                    olho.Stop(); b.AppendLine($"    seta riscando por {riscou / 1000.0:0.0} s"); var d = k.Ultimo; if (d?.Final != Final.Feito) falhas++; b.AppendLine($"[{n}] {p}\n    {d?.Final} em {t:0.0} s, {k.Agente.Voltas} voltas, {c.Lousa.Ids.Count} partes na tela, US$ {caixa.Sessao - g:0.0000}\n    fala: {d?.Falar}"); File.WriteAllText(arquivo, b.ToString());
                    if (foto == null || c.Lousa.Ids.Count == 0) continue;
                    Quadrinho(c, painel, $"{foto}-{n}.png");
                }
                b.AppendLine($"US$ {caixa.Sessao:0.0000} nesta rodada, US$ {caixa.Hoje:0.0000} hoje"); painel.Close();
            }
            catch (Exception e) { falhas++; b.AppendLine("PAREI: " + e); }
            app.Shutdown();
        };
        app.Run(); File.WriteAllText(arquivo, b.ToString()); try { pasta.Delete(true); } catch (IOException) { }
        return falhas;
    }

    /// <summary>A lousa e a pílula sobre o painel liso, como aparecem na tela.</summary>
    static void Quadrinho(Cabine c, Window painel, string arquivo, Brush? fundo = null)
    {
        double w = painel.ActualWidth, h = painel.ActualHeight; var d = new DrawingVisual();
        using (var q = d.RenderOpen())
        {
            q.DrawRectangle(fundo ?? painel.Background, null, new(0, 0, w, h));
            foreach (var j in new Window[] { c.Lousa, c.Barra, c.Legenda, c.Balao }) if (j.IsVisible) q.DrawImage(Retrato(j), new(j.Left, j.Top, j.ActualWidth, j.ActualHeight));
            if (c.Ponteiro.Ligado) { Motor.Win32.GetCursorPos(out var m); double z = c.Barra.Escala; q.PushTransform(new TranslateTransform(m.X / z - 2, m.Y / z - 2)); q.DrawGeometry(Tema.Pincel(Color.FromRgb(17, 18, 20)), new Pen(Brushes.White, 2.2) { LineJoin = PenLineJoin.Round }, Ponteiro.Seta); q.Pop(); }
        }
        var alvo = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32); alvo.Render(d); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(alvo)); using var s = File.Create(arquivo); e.Save(s);
    }
    static RenderTargetBitmap Retrato(FrameworkElement f) { var r = new RenderTargetBitmap((int)Math.Ceiling(f.ActualWidth), (int)Math.Ceiling(f.ActualHeight), 96, 96, PixelFormats.Pbgra32); r.Render(f); return r; }
}
