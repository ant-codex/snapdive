using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using Snapdive.Seguranca;
using Snapdive.Voz;
namespace Snapdive.Testes;

public static partial class Modelos
{
    /// <summary>Casos de uso com o cérebro de verdade, sobre páginas falsas numa janela que cobre a tela: nada seu aparece. Nunca passa do limite do dia que você escolheu.</summary>
    public static int Casos(string arquivo, string quais, string? foto, string? teto, string? conexao = null, string? modelo = null)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var b = new StringBuilder(); var pasta = Directory.CreateTempSubdirectory("snapdive-casos-"); int falhas = 0; var raiz = Guarda.Raiz; Guarda.Raiz = Path.Combine(pasta.FullName, "guardados");
        app.Startup += async (_, _) =>
        {
            try
            {
                var casa = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".snapdive"); double max = double.Parse(teto ?? "0.03", System.Globalization.CultureInfo.InvariantCulture); var sua = Config.Abrir(Path.Combine(casa, "config.json"));
                var cfg = Config.Abrir(Path.Combine(pasta.FullName, "config.json")); cfg.Atalho = "Ctrl+Alt+Shift+F9"; cfg.AbrirOuvindo = false; if (conexao != null) { cfg.Conexao = conexao; if (modelo != null) cfg.Escolher(conexao, modelo); } var caixa = new Caixa(Path.Combine(casa, "gasto.json"), cfg); cfg.LimiteDia = Math.Min(sua.LimiteDia, caixa.Hoje + max); cfg.LimiteMes = sua.LimiteMes;
                var w = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.White }; var painel = new Window { Title = "Teste real", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, WindowState = WindowState.Maximized, Topmost = true, Background = Brushes.White, Content = w }; painel.Show();
                await w.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, Path.Combine(pasta.FullName, "web"))); var paginas = Path.Combine(pasta.FullName, "p"); Directory.CreateDirectory(paginas); w.CoreWebView2.SetVirtualHostNameToFolderMapping("teste.invalid", paginas, CoreWebView2HostResourceAccessKind.Allow);
                async Task Pagina(string corpo, string nome = "i.html") { File.WriteAllText(Path.Combine(paginas, nome), "<!doctype html><meta charset=utf-8><style>body{font:24px Segoe UI;margin:90px 120px;color:#222}a{display:inline-block;margin:10px 20px 10px 0}input{font:26px Segoe UI;padding:8px}table{border-collapse:collapse}td{padding:8px 26px;border-bottom:1px solid #ccc}</style>" + corpo); if (nome != "i.html") return; var pronto = new TaskCompletionSource(); void F(object? s, CoreWebView2NavigationCompletedEventArgs e) => pronto.TrySetResult(); w.NavigationCompleted += F; w.CoreWebView2.Navigate("https://teste.invalid/i.html?" + Guid.NewGuid()); await pronto.Task; w.NavigationCompleted -= F; await Task.Delay(500); }
                using var c = new Cabine(cfg); using var contas = new Contas(casa); using var k = new Central(c, cfg, contas, caixa, Path.Combine(pasta.FullName, "som")); c.Barra.Mostrar(cfg); var rel = System.Diagnostics.Stopwatch.StartNew(); var falas = new List<string>();
                void Nota(string t) { b.AppendLine($"  {rel.Elapsed.TotalSeconds,5:0.0} s  {t}"); try { File.WriteAllText(arquivo, b.ToString()); } catch (IOException) { } }     // outro programa lendo o arquivo: a próxima linha grava tudo
                k.Agente.Falou += (t, _) => { falas.Add(t); Nota("fala: " + t); }; k.Agente.Comecou += n => Nota("tarefa: " + n); c.Cerca = a => { if (a is Clique q) Nota($"clique {q.Em.X},{q.Em.Y}"); else if (a is not Local) Nota(a.GetType().Name); };
                async Task<Desfecho?> Pede(string t, int ms = 60000) { Nota("PEDIDO: " + t); double g = caixa.Sessao; c.AoReceber!(t); await Task.Delay(60); await Ate(() => !k.Agente.Ocupado && !k.Procurando, ms); if (k.Agente.Ocupado) { c.Parar(); await Ate(() => !k.Agente.Ocupado, 5000); Nota("parei por tempo"); } Nota($"{k.Ultimo?.Final}, {k.Agente.Voltas} voltas, US$ {caixa.Sessao - g:0.0000}: {k.Ultimo?.Falar}"); await Task.Delay(700); return k.Ultimo; }
                void Foto(string n) { if (foto != null && c.Ver?.Invoke() is { } q) File.WriteAllBytes($"{foto}-{n}.jpg", c.ComDesenhos(q).Jpeg(80)); }
                void Conta(bool ok, string t) { if (!ok) falhas++; b.AppendLine($"{(ok ? "PASSOU" : "FALHOU")}  {t}"); File.WriteAllText(arquivo, b.ToString()); }

                foreach (var caso in quais.Split(',')) switch (caso)
                {
                    case "letreiro":
                        await Pagina(""); await Pede("escreve bem bonito no meio da tela: Oi, Ana Clara, tudo bem?"); Foto("letreiro"); Conta(c.Lousa.Lista().Count >= 1, $"letreiro: {string.Join("; ", c.Lousa.Lista())}"); c.Lousa.Limpar(); break;
                    case "corrigir":
                        await Pagina(""); await Pede("desenha um coração vermelho simples no meio e uma estrela amarela na direita"); var um = c.Lousa.Lista(); Foto("coracao1"); Nota("nomes: " + string.Join(", ", um.Select(x => x.Nome))); await Pede("põe o coração do lado esquerdo, e maior"); var dois = c.Lousa.Lista(); Foto("coracao2");
                        var (h1, h2) = (um.FirstOrDefault(x => x.Nome.Contains("corac")), dois.FirstOrDefault(x => x.Nome.Contains("corac"))); Conta(um.Count >= 2 && dois.Count == um.Count && h2.Px.X + h2.Px.L / 2 < 640 && h2.Px.L > h1.Px.L && um.Where(x => !x.Nome.Contains("corac")).SequenceEqual(dois.Where(x => !x.Nome.Contains("corac"))), $"só o coração mudou: {h1.Px} para {h2.Px}, {dois.Count} desenhos"); c.Lousa.Limpar(); break;
                    case "mira":
                        (string Nome, int X, int Y)[] alvos = [("Norte", 176, 297), ("Sul", 384, 297), ("Leste", 1152, 189), ("Oeste", 1408, 774), ("Centro", 800, 450), ("Canto", 300, 700)]; int certos = 0; Pt? tocou = null; var cerca0 = c.Cerca; c.Cerca = a => { if (a is Clique q) tocou ??= q.Em; cerca0?.Invoke(a); };
                        await Pagina(string.Concat(alvos.Select(a => $"<a href='#{a.Nome}' style='position:fixed;margin:0;left:{a.X}px;top:{a.Y}px;transform:translate(-50%,-50%)'>{a.Nome}</a>")));
                        foreach (var a in alvos) { tocou = null; await Pede("toca no nome " + a.Nome, 30000); bool ok = tocou is { } q && Math.Abs(q.X - a.X) < 40 && Math.Abs(q.Y - a.Y) < 16; if (ok) certos++; else Nota($"ERROU {a.Nome}: era {a.X},{a.Y}, foi {tocou?.X},{tocou?.Y} (em escala de mil daria {tocou?.X * 1.6:0},{tocou?.Y * .9:0})"); }
                        c.Cerca = cerca0; Conta(certos == alvos.Length, $"mira: {certos} de {alvos.Length}"); break;
                    case "precos":
                        string[] lojas = ["Loja Norte|389,90|29,90|5 dias", "Loja Sul|349,00|89,00|12 dias"];
                        for (int i = 0; i < lojas.Length; i++) { var l = lojas[i].Split('|'); await Pagina($"<h1>{l[0]}</h1><p>Fone Aurora X2, preto</p><p>Preço: <b>R$ {l[1]}</b></p><div style='height:900px'></div><p>Frete para todo o Brasil: R$ {l[2]}</p><p>Entrega em {l[3]}</p><a href=i.html>Voltar</a>", $"l{i}.html"); }
                        await Pagina("<h1>Fone Aurora X2</h1><p>Onde comprar:</p><a href=l0.html>Loja Norte</a><a href=l1.html>Loja Sul</a>");
                        var d = await Pede("compara o preço com frete desse fone nas duas lojas, me diz qual sai mais barata e guarda uma tabela csv", 120000); var arq = Directory.Exists(Guarda.Raiz) ? Directory.GetFiles(Guarda.Raiz, "*.csv", SearchOption.AllDirectories) : []; var tab = arq.Length > 0 ? File.ReadAllText(arq[0]) : ""; Nota("tabela: " + tab.ReplaceLineEndings(" / ")); if (tab.Length == 0) foreach (var x in k.Agente.Conversa.TakeLast(6)) Nota(x.Length > 900 ? x[..900] : x);
                        Conta(d?.Final == Final.Feito && d.Falar.Contains("Norte") && new[] { "419", "438" }.All(tab.Contains), "comparar preços: a mais barata com frete é a Norte (419,80 contra 438,00), embora a Sul tenha o menor preço; tudo na tabela"); break;
                    case "aula":
                        await Pagina("<h1>Exercício</h1><p style='font-size:40px'>Resolva: 3x + 6 = 21</p><p>x = <input id=r autofocus> </p><div id=o></div>"); int antes = falas.Count; Nota("PEDIDO: aula"); c.AoReceber!("me ensina a resolver essa conta passo a passo, eu vou escrevendo e você fica de olho e me corrige"); await Ate(() => c.Barra.Estado == Estado.Acompanhando, 25000); bool olhando = c.Barra.Estado == Estado.Acompanhando; Foto("aula1"); await Task.Delay(2500);
                        async Task Escreve(string t) { Nota("ALUNO escreve " + t); await w.ExecuteScriptAsync($"r.value='{t}'"); int f = falas.Count; await Ate(() => falas.Count > f || !k.Agente.Ocupado, 12000); await Task.Delay(1500); }
                        await Escreve("9"); int depois9 = falas.Count; string sobre9 = falas.Count > antes ? falas[^1] : ""; Foto("aula2"); if (k.Agente.Ocupado) await Escreve("5"); await Ate(() => !k.Agente.Ocupado, 4000); Foto("aula3"); string final = k.Ultimo?.Falar ?? ""; if (k.Agente.Ocupado) { final = falas.LastOrDefault() ?? ""; c.Parar(); await Ate(() => !k.Agente.Ocupado, 3000); }
                        Conta(olhando && depois9 > antes + 0, $"aula: ficou de olho {Sim(olhando)}; sobre o 9: \"{sobre9}\"; no fim: \"{final}\""); c.Lousa.Limpar(); break;
                    case "contar":
                        const int Reps = 4; await Pagina("<canvas id=c width=900 height=640></canvas><script>const x=c.getContext('2d');let t0=0;function f(t){let s=t0?(t-t0)/2600:0,k=s>0&&s<4?(1-Math.cos(s*2*Math.PI))/2:0,y=k*120;x.clearRect(0,0,900,640);x.lineWidth=22;x.lineCap='round';x.strokeStyle='#234';x.beginPath();x.arc(450,130+y,46,0,7);x.stroke();x.beginPath();x.moveTo(450,180+y);x.lineTo(450,370+y);x.moveTo(450,370+y);x.lineTo(450+k*110,440+y/2);x.lineTo(450,590);x.moveTo(450,230+y);x.lineTo(560,230+y);x.stroke();requestAnimationFrame(f)}requestAnimationFrame(f);function vai(){t0=performance.now()}</script>");
                        Nota("PEDIDO: contar"); c.AoReceber!("conta quantos agachamentos eu faço, mostrando o número grande na tela"); await Ate(() => c.Barra.Estado == Estado.Acompanhando, 25000); await Task.Delay(500); await w.ExecuteScriptAsync("vai()"); Nota("começou"); await Task.Delay(Reps * 2600 + 6500); Foto("contar"); var textos = c.Lousa.Textos(); c.Parar(); await Ate(() => !k.Agente.Ocupado, 3000);
                        Conta(textos.Any(t => t.Contains(Reps.ToString())) || falas.LastOrDefault()?.Contains(Reps.ToString()) == true, $"contar agachamentos: fez {Reps}, na tela \"{string.Join(", ", textos)}\", última fala \"{falas.LastOrDefault()}\""); c.Lousa.Limpar(); break;
                    case "legenda":
                        var (ouviu, linhas) = (rel.Elapsed.TotalSeconds, new List<string>()); var pcm = Convert.FromBase64String(Ingles("Good morning everyone. Today we are going to talk about the history of the telescope. It changed the way we see the universe.")); if (pcm.Length == 0) { Conta(false, "legenda: não há voz em inglês neste PC"); break; }
                        double g0 = caixa.Sessao; await using (var leg = new Legendador(contas.Voz, caixa, true, "português do Brasil", "")) { leg.Mudou += (a, t) => { linhas.Add(t); Nota("legenda: " + t); }; await leg.SemCaptura(); for (int i = 0; i < pcm.Length + 48000 * 3; i += 1920) { var p = new byte[1920]; if (i < pcm.Length) Array.Copy(pcm, i, p, 0, Math.Min(1920, pcm.Length - i)); leg.Ouvir(Convert.ToBase64String(p)); await Task.Delay(38); } await Task.Delay(1500); }
                        Nota($"fala de {pcm.Length / 48000.0:0.0} s, US$ {caixa.Sessao - g0:0.0000}"); Conta(linhas.Any(l => l.Contains("telescópio")) && linhas.Any(l => l.Contains("universo")), "legenda traduzida do inglês, sem dizer qual era a língua"); break;
                }
                b.AppendLine($"US$ {caixa.Sessao:0.0000} nesta rodada, US$ {caixa.Hoje:0.0000} hoje"); painel.Close();
            }
            catch (Exception e) { falhas++; b.AppendLine("PAREI: " + e); }
            app.Shutdown();
        };
        app.Run(); File.WriteAllText(arquivo, b.ToString()); Guarda.Raiz = raiz; try { pasta.Delete(true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return falhas;
    }

    static string Ingles(string texto)
    {
        string r = ""; var t = new Thread(() => { try { dynamic v = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice")!)!, m = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpMemoryStream")!)!, en = v.GetVoices("Language=409", ""); if (en.Count == 0) return; v.Voice = en.Item(0); m.Format.Type = 26; v.AudioOutputStream = m; v.Speak(texto, 16); r = Convert.ToBase64String((byte[])m.GetData()); } catch (COMException) { } });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); return r;
    }
}
