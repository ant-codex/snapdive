using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using static Snapdive.Motor.Win32;
namespace Snapdive.Motor;

/// <summary>Abre programas e sites como uma pessoa faria: a setinha vai até o ícone na barra de tarefas, ou procura no menu Iniciar, e clica. Falso quando não deu: aí quem chamou abre direto.</summary>
public static class AVista
{
    /// <summary>Os passos da última abertura, para os testes explicarem uma falha.</summary>
    internal static readonly List<string> Passos = []; static long _t0;
    static void Nota(string s) { lock (Passos) { if (Passos.Count == 0) _t0 = Environment.TickCount64; if (Passos.Count < 40) Passos.Add($"{Environment.TickCount64 - _t0} {s}"); } }
    static readonly CacheRequest Pacote = Criar();
    static CacheRequest Criar()
    {
        var c = new CacheRequest { TreeScope = TreeScope.Element, AutomationElementMode = AutomationElementMode.Full };
        foreach (var p in new[] { AutomationElement.NameProperty, AutomationElement.AutomationIdProperty, AutomationElement.ControlTypeProperty, AutomationElement.BoundingRectangleProperty, AutomationElement.IsOffscreenProperty }) c.Add(p);
        return c;
    }
    static T? Ler<T>(Func<T?> f, int ms, CancellationToken ct)
    {
        var t = Task.Run(() => { try { return f(); } catch (Exception e) when (e is ElementNotAvailableException or COMException or InvalidOperationException or Win32Exception or ArgumentException or UnauthorizedAccessException or TimeoutException) { return default; } }, CancellationToken.None);
        return t.Wait(ms, ct) ? t.Result : default;
    }
    static Pt? Meio(AutomationElement e) { var r = e.Cached.BoundingRectangle; return r.IsEmpty || r.Width < 4 || r.Height < 4 || e.Cached.IsOffscreen ? null : new((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2)); }

    /// <summary>Vazia enquanto o menu Iniciar está aberto, e também depois que ele fecha por um clique num resultado: o Windows a esconde da leitura até o menu abrir e fechar de novo.</summary>
    /// <summary>Um jogo ou vídeo em tela cheia pode estar por cima da barra: aí o clique cairia nele.</summary>
    static bool ABarra(Pt p) => GetAncestor(WindowFromPoint(new Ponto { X = p.X, Y = p.Y }), 2) == FindWindowW("Shell_TrayWnd", null);
    static List<AutomationElement> Barra() { using var _ = Pacote.Activate(); return [.. AutomationElement.FromHandle(FindWindowW("Shell_TrayWnd", null)).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)).Cast<AutomationElement>()]; }
    /// <summary>A primeira leitura do Windows é lenta: fica feita antes do primeiro pedido.</summary>
    public static void Preparar() => _ = Task.Run(() => { try { Barra(); } catch (Exception e) when (e is ElementNotAvailableException or COMException or InvalidOperationException or ArgumentException or TimeoutException) { } });
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int AssocQueryStringW(int como, int o, string de, string? extra, System.Text.StringBuilder saida, ref int n);


    /// <summary>O botão do programa na barra de tarefas e quantas janelas ele tem abertas.</summary>
    internal static (Pt Em, int Janelas)? Botao(string nome, string id, CancellationToken ct)
    {
        var n = Programas.Normal(nome); var x = Ler(() =>
        {
            var l = Barra().Where(b => b.Cached.AutomationId.StartsWith("Appid: ")).ToList();
            var b = l.FirstOrDefault(b => b.Cached.AutomationId[7..].Equals(id, StringComparison.OrdinalIgnoreCase)) ?? l.FirstOrDefault(b => (Programas.Normal(b.Cached.Name) + " ").StartsWith(n + " "));
            return b != null && Meio(b) is { } p && ABarra(p) ? Tuple.Create(p, Regex.Match(b.Cached.Name, @" ?- (\d+) ") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0) : null;
        }, 1500, ct);
        return x == null ? null : (x.Item1, x.Item2);
    }

    /// <summary>Pela barra de tarefas; se ele não está lá, pelo menu Iniciar.</summary>
    public static bool Programa(Maos maos, string nome, string id, CancellationToken ct)
    {
        if ((" " + Programas.Normal(Titulo(GetForegroundWindow())) + " ").Contains(" " + Programas.Normal(nome) + " ")) return false;      // já está na frente: o clique na barra o esconderia
        lock (Passos) Passos.Clear(); if (Botao(nome, id, ct) is not { } b) return Iniciar(maos, nome, ct);
        maos.Executar([new Clique(b.Em, Ctrl: b.Janelas > 1)], ct); return true;      // com várias janelas, o clique simples só mostraria miniaturas
    }

    static readonly HashSet<int> Clicaveis = [.. new[] { ControlType.Button, ControlType.Hyperlink, ControlType.MenuItem, ControlType.TabItem, ControlType.ListItem, ControlType.CheckBox, ControlType.RadioButton, ControlType.SplitButton, ControlType.ComboBox, ControlType.TreeItem }.Select(t => t.Id)];
    /// <summary>O meio do único item clicável com esse nome na janela, ou na barra de tarefas. Nada se não há nenhum ou se há dúvida: aí o modelo olha a tela.</summary>
    /// <param name="guia">Procura entre as guias, por parte do nome.</param>
    internal static Pt? Achar(string nome, bool guia, nint janela, CancellationToken ct) => Ler(() =>
    {
        if (janela == 0 || !GetWindowRect(janela, out var q)) return null; var n = Programas.Normal(nome); List<AutomationElement> l; Condition Tipo(ControlType t) => new PropertyCondition(AutomationElement.ControlTypeProperty, t);
        using (Pacote.Activate()) l = [.. AutomationElement.FromHandle(janela).FindAll(TreeScope.Descendants, guia ? Tipo(ControlType.TabItem) : new OrCondition([.. Clicaveis.Select(i => Tipo(ControlType.LookupById(i)))])).Cast<AutomationElement>()];
        bool Serve(AutomationElement e) { var x = Programas.Normal(e.Cached.Name); return guia ? (" " + x + " ").Contains(" " + n + " ") : x == n; }
        var achados = new List<System.Windows.Rect>();
        foreach (var e in l.Where(Serve)) if (Meio(e) is { } p && p.X >= q.E && p.X < q.D && p.Y >= q.T && p.Y < q.B && !achados.Any(r => r.Contains(p.X, p.Y) || e.Cached.BoundingRectangle.Contains(new System.Windows.Point(r.X + r.Width / 2, r.Y + r.Height / 2)))) achados.Add(e.Cached.BoundingRectangle);
        if (achados.Count == 0 && !guia) achados.AddRange(Barra().Where(b => Programas.Normal(b.Cached.Name) is var x && (x == n || x.StartsWith(n + " ") && b.Cached.AutomationId.StartsWith("Appid: ")) && Meio(b) is { } p && ABarra(p)).Select(b => b.Cached.BoundingRectangle));
        return achados is [var um] ? Tuple.Create(new Pt((int)(um.X + um.Width / 2), (int)(um.Y + um.Height / 2))) : null;
    }, 600, ct)?.Item1;

    static string Dono(nint h) => h == 0 ? "" : Veu.Programa(h);
    static bool Ate(Func<bool> f, int ms, CancellationToken ct) { for (long fim = Environment.TickCount64 + ms; Environment.TickCount64 < fim;) { if (f()) return true; ct.WaitHandle.WaitOne(15); ct.ThrowIfCancellationRequested(); } return false; }

    /// <summary>Clica no Iniciar, escreve o nome, aponta a melhor correspondência e confirma. O nome vem inteiro da lista de programas do Windows, então ela é o próprio programa.</summary>
    internal static bool Iniciar(Maos maos, string nome, CancellationToken ct)
    {
        var botao = Ler(() => Barra().FirstOrDefault(b => b.Cached.AutomationId == "StartButton") is { } b && Meio(b) is { } p && ABarra(p) ? Tuple.Create(p) : null, 1500, ct);
        bool Menu() => Dono(GetForegroundWindow()) is "startmenuexperiencehost" or "searchhost" or "searchapp";
        maos.Executar([botao == null ? new Teclas(91) : new Clique(botao.Item1)], ct); bool abriu = Ate(Menu, 900, ct); Nota($"menu {(botao == null ? "pela tecla" : "pelo botão")}: {abriu}"); if (!abriu) return false;
        try
        {
            maos.Executar([new Esperar(60), new Digitar(nome)], ct); long digitou = Environment.TickCount64; Pt? onde = null;
            Ate(() => (onde = Melhor(ct)) != null, 700, ct); ct.WaitHandle.WaitOne((int)Math.Max(0, 380 - (Environment.TickCount64 - digitou))); ct.ThrowIfCancellationRequested(); Nota($"resultado em {onde}");
            if (Menu()) { if (onde is { } p) maos.Apontar(p, ct); maos.Executar([new Teclas(13)], ct); return true; }      // com Enter, e não com clique, a barra de tarefas continua legível depois
        }
        catch (InvalidOperationException) { }
        if (Menu()) maos.Executar([new Teclas(27)], ct);
        return false;
    }
    /// <summary>A busca do Windows não deixa ler os resultados, só o campo. A melhor correspondência fica sempre no mesmo lugar abaixo dele.</summary>
    static Pt? Melhor(CancellationToken ct) => Ler(() =>
    {
        using var _ = Pacote.Activate(); var h = GetForegroundWindow(); double e = GetDpiForWindow(h) / 96.0;
        return AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "SearchTextBox")) is { } c && c.Cached.BoundingRectangle is { IsEmpty: false } r ? Tuple.Create(new Pt((int)(r.X + 110 * e), (int)(r.Y + 169 * e))) : null;
    }, 500, ct)?.Item1;

    // ---------- sites ----------

    static readonly Regex Navegador = new("^(?:chrome|msedge|firefox|brave|opera|vivaldi|arc|librewolf|waterfox|chromium)$");
    /// <summary>O nome e o identificador do navegador que abre os sites neste PC.</summary>
    static (string Nome, string Id)? Padrao()
    {
        string? Pede(int o) { int n = 300; var t = new System.Text.StringBuilder(n); return AssocQueryStringW(0x1000, o, "https", null, t, ref n) == 0 ? t.ToString() : null; }      // pergunta ao Windows: o registro guarda também escolhas antigas
        return Pede(4) is { Length: > 0 } nome ? (nome, Pede(21) ?? "") : null;
    }
    /// <summary>O campo que está com o cursor, se ele é a barra de endereço do navegador da frente.</summary>
    static Pt? Endereco(CancellationToken ct)
    {
        var h = GetForegroundWindow(); if (!GetWindowRect(h, out var q)) return null; double e = GetDpiForWindow(h) / 96.0;
        return Ler(() => { using var _ = Pacote.Activate(); return AutomationElement.FocusedElement is { } f && f.Cached.ControlType == ControlType.Edit && f.Cached.BoundingRectangle is { IsEmpty: false } r && r.Width > 150 && r.Top >= q.T - 10 && r.Bottom < q.T + 150 * e ? Tuple.Create(new Pt((int)(r.X + Math.Min(120 * e, r.Width / 2)), (int)(r.Y + r.Height / 2))) : null; }, 500, ct)?.Item1;
    }

    /// <summary>Vai ao navegador, abre uma aba, clica na barra de endereço e escreve o endereço.</summary>
    public static bool Site(Maos maos, string url, CancellationToken ct)
    {
        lock (Passos) Passos.Clear(); if (url.Length > 200) return false; bool NoNavegador() => Navegador.IsMatch(Dono(GetForegroundWindow())); bool novo = false;
        if (!NoNavegador())
        {
            if (Padrao() is not { } d || Botao(d.Nome, d.Id, ct) is not { } b) { Nota($"navegador fora da barra: {Padrao()?.Nome}"); return false; }
            Nota($"navegador com {b.Janelas} janelas"); novo = b.Janelas == 0; maos.Executar([new Clique(b.Em, Ctrl: b.Janelas > 1)], ct); if (!Ate(NoNavegador, 6000, ct)) return false;
        }
        Nota($"navegador na frente, novo: {novo}"); try
        {
            Pt? onde = null; if (novo) Ate(() => (onde = Endereco(ct)) != null, 3000, ct);
            if (onde == null) { maos.Executar([new Teclas(17, 84)], ct); if (!Ate(() => (onde = Endereco(ct)) != null, 1200, ct)) return false; }      // Ctrl+T: a página que está aberta fica
            if (!NoNavegador()) return false;
            maos.Executar([new Clique(onde!.Value), new Teclas(17, 65), new Digitar(url), new Teclas(46), new Teclas(13)], ct); return true;                 // Delete tira o que o navegador completou sozinho
        }
        catch (InvalidOperationException) { return false; }
    }
}
