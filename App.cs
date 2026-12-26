using System.IO;
using System.Windows;
using Snapdive.Idiomas;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using Snapdive.Seguranca;
using Snapdive.Testes;
namespace Snapdive;

public static class App
{
    [STAThread]
    public static int Main(string[] args)
    {
        string? Depois(string nome) { int i = Array.IndexOf(args, nome); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        if (int.TryParse(Depois("--depois"), out int anterior)) try { using var p = System.Diagnostics.Process.GetProcessById(anterior); p.WaitForExit(8000); } catch (ArgumentException) { }   // reabrindo em outra língua
        if (args is ["--falso", var qual, var porta, .. var resto]) return ProgramaFalso.Rodar(qual, int.Parse(porta), resto);      // imita os programas oficiais nos testes
        Idioma.Usar(Depois("--idioma") ?? "pt");                                           // os testes conferem os textos em português
        if (Depois("--autoteste") is { } motor) return Bancada(motor);
        if (args.Contains("--bancada")) return Bancada(null);
        if (Depois("--autoteste-visual") is { } visual) return Visual.Rodar(visual, Depois("--foto"));
        if (Depois("--autoteste-modelos") is { } modelos) return Testes.Modelos.Rodar(modelos, Depois("--grupo"), Depois("--foto"));

        if (Depois("--icone") is { } icone) { Marca.Gravar(icone); return 0; }
        if (Depois("--casos") is { } casos) return Testes.Modelos.Casos(casos, Depois("--quais") ?? "letreiro", Depois("--foto"), Depois("--teto"), Depois("--conexao"), Depois("--modelo"));
        if (Depois("--real") is { } real) return Testes.Modelos.Real(real, Depois("--frase") ?? "Desenha um carro na tela", Depois("--foto"), Depois("--teto"), Depois("--conexao"), Depois("--modelo"));
        if (Depois("--diagnostico-voz") is { } diagnostico) return Testes.Modelos.Diagnosticar(diagnostico, Depois("--so"));
        if (Depois("--escutar") is { } escuta) return Testes.Modelos.Escutar(escuta, Depois("--so") ?? "duplex", Depois("--frase") ?? "Clica no círculo verde.");
        if (Depois("--pedidos") is { } pedidos) return Testes.Modelos.Pedidos(pedidos, Depois("--teto"));
        if (Depois("--medir") is { } destino) return Testes.Modelos.Medir(destino, args.Contains("--simulador"), Depois("--so"), Depois("--teto"));

        using var abrir = Elevacao.Campainha(@"Local\Snapdive.Abrir", out bool primeiro);
        if (!primeiro) { Win32.AllowSetForegroundWindow(-1); abrir.Set(); return 0; }   // já está aberto: só mostra a barra
        // com acesso total, quem autoriza é você, na tela do Windows. Sem o seu sim, abre comum desta vez
        bool sobe = Config.Abrir(Config.Padrao).AcessoTotal && !Elevacao.Ligada && Elevacao.ContaPode() && !args.Contains("--simulador"); if (sobe && Elevacao.Subir($"--depois {Environment.ProcessId}")) return 0;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Ponteiro.Restaurar(true); AppDomain.CurrentDomain.ProcessExit += (_, _) => Ponteiro.Restaurar(); AppDomain.CurrentDomain.UnhandledException += (_, _) => Ponteiro.Restaurar();
        var config = Config.Abrir(Config.Padrao);
        Idioma.Usar(config.Idioma); FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(System.Windows.Markup.XmlLanguage.GetLanguage(Cultura.IetfLanguageTag)));   // escolhe as formas certas das letras em japonês e chinês
        using var cabine = new Cabine(config);
        using var simulador = args.Contains("--simulador") ? new Simulador() : null;
        var caixa = new Caixa(simulador == null ? Caixa.Padrao : null, config);
        using var contas = simulador == null ? new Contas(Contas.Pasta) : new Contas(null, simulador.Porta); if (simulador != null) contas.Guardar("openrouter", Simulador.Senha);
        using var central = new Central(cabine, config, contas, caixa);
        bool reabrir = false; cabine.Saiu += app.Shutdown; cabine.Reabriu += () => { reabrir = true; app.Shutdown(); };
        var espera = ThreadPool.RegisterWaitForSingleObject(abrir, (_, _) => app.Dispatcher.BeginInvoke(cabine.Abrir), null, -1, false);
        app.Startup += (_, _) => { cabine.NaBarraDeTarefas(); cabine.Abrir(); if (sobe) cabine.Barra.Recado(Tr("Sem administrador desta vez: faltou o seu sim na tela do Windows.")); };
        app.Run();
        espera.Unregister(null);
        if (reabrir) System.Diagnostics.Process.Start(Environment.ProcessPath!, $"--depois {Environment.ProcessId}" + (simulador != null ? " --simulador" : ""))?.Dispose();
        return 0;
    }

    static int Bancada(string? arquivo)
    {
        var janela = new Bancada(arquivo != null);
        new Application().Run(janela);
        if (arquivo == null) return 0;
        File.WriteAllText(arquivo, janela.Resultado);
        return janela.Passou ? 0 : 1;
    }
}
