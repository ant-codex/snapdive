using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using static Snapdive.Motor.Win32;
namespace Snapdive.Motor;

/// <summary>Uma janela visível.</summary>
/// <param name="Cobre">Tapa mesmo o que está atrás. Janela transparente não conta.</param>
internal readonly record struct Janela(nint Alca, string Programa, Ret Onde, bool Cobre);

/// <summary>Decide o que o cérebro não pode ver nem tocar: programas de senha, sempre; e tudo menos um programa, se você escolheu assim. Pinta de cinza antes de a imagem sair do Olho.</summary>
public sealed class Veu
{
    /// <summary>O único programa liberado. Vazio: todos.</summary>
    public Func<string> SoUm { get; init; } = () => "";
    public Func<string> NomeDoUnico { get; init; } = () => "";
    /// <summary>Janelas do Snapdive: não aparecem nas imagens e não contam.</summary>
    public Func<nint, bool> Nossa { get; init; } = _ => false;
    /// <summary>Nos testes, finge que uma janela é de outro programa.</summary>
    internal static Func<nint, string?>? Finge;

    static readonly string[] Cofres = ["1password", "bitwarden", "keepass", "dashlane", "lastpass", "protonpass", "nordpass", "enpass", "roboform", "keeperpassword", "icloudpasswords", "passwarden", "stickypassword", "pwsafe", "passwordsafe", "credentialuibroker"];
    public static bool Cofre(string programa) { var n = new string([.. programa.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit)]); return Cofres.Any(n.StartsWith); }

    /// <summary>Nome do programa dono da janela, em minúsculas e sem ".exe". Nos apps da loja, o app, não a moldura do Windows.</summary>
    public static string Programa(nint h) => Finge?.Invoke(h) ?? Path.GetFileNameWithoutExtension(Caminho(h)).ToLowerInvariant();
    static string Caminho(nint h)
    {
        var c = De(h); if (!Path.GetFileName(c).Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) return c;
        var dentro = FindWindowExW(h, 0, "Windows.UI.Core.CoreWindow", null); return dentro != 0 ? De(dentro) : c;
        static string De(nint h)
        {
            GetWindowThreadProcessId(h, out var id); if (id == 0) return ""; var p = OpenProcess(0x1000, false, id);
            if (p != 0) try { var t = new char[1024]; int n = t.Length; if (QueryFullProcessImageNameW(p, 0, t, ref n)) return new(t, 0, n); } finally { CloseHandle(p); }
            try { using var q = Process.GetProcessById((int)id); return q.ProcessName + ".exe"; } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return ""; }
        }
    }

    public bool Esconde(nint h) => h != 0 && !Nossa(h) && Esconde(Programa(h));
    bool Esconde(string programa) => Cofre(programa) || SoUm() is { Length: > 0 } so && programa != so;

    /// <summary>Por que não pode mexer nesta janela. Nulo se pode.</summary>
    public string? Motivo(nint h)
    {
        if (h == 0 || Nossa(h)) return null; var p = Programa(h);
        if (Cofre(p)) return "Programa de senhas: você não vê nem mexe nele. Peça para o usuário fazer essa parte."; return Esconde(p) ? Limite : null;
    }
    public string Limite => $"O usuário limitou você a um programa só: {NomeDoUnico()}. Para usar outro, ele muda em Configurações.";

    /// <summary>O que contar ao cérebro junto da imagem.</summary>
    public string Nota() => (SoUm().Length > 0 ? $" Você só vê e usa um programa: {NomeDoUnico()}. O resto está pintado de cinza, por escolha do usuário." : "") + (_cofre ? " Há um programa de senhas na tela, pintado de cinza." : "");
    volatile bool _cofre;

    /// <summary>Janelas visíveis, da frente para o fundo.</summary>
    internal static List<Janela> Listar()
    {
        var l = new List<Janela>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return true; if (DwmGetWindowAttribute(h, 14, out int oculta, 4) == 0 && oculta != 0) return true;
            long ex = GetWindowLongPtrW(h, -20); if ((ex & 0x20) != 0) return true;                                          // o clique atravessa: é só um enfeite
            if (DwmGetWindowAttribute(h, 9, out Ret r, 16) != 0 && !GetWindowRect(h, out r) || r.D <= r.E || r.B <= r.T) return true;
            l.Add(new(h, Programa(h), r, (ex & 0x280000) == 0 && GetWindowRgnBox(h, out var _) == 0)); return true;
        }, 0);
        return l;
    }

    // A imagem do Windows chega um pouco depois da posição das janelas, e uma janela que fecha ainda aparece encolhendo.
    // Por isso valem todas as posições do último meio segundo, não só a de agora.
    const int LembraMs = 500, AtrasoMs = 70, PassoMs = 60;
    readonly Lock _um = new(); readonly List<(long Ms, List<Janela> L)> _antes = []; long _olhou; bool _ronda;

    bool Segredo(List<Janela> l) => l.Any(j => Cofre(j.Programa) && !Nossa(j.Alca));
    void Anotar()
    {
        var l = Listar(); long t = Environment.TickCount64;
        lock (_um) { _antes.RemoveAll(x => t - x.Ms > LembraMs); if (_antes.Count > 0 && _antes[^1].L.SequenceEqual(l)) _antes[^1] = (t, l); else _antes.Add((t, l)); }
    }
    bool Precisa() { lock (_um) return SoUm().Length > 0 && Environment.TickCount64 - _olhou < 3000 || _antes.Any(x => Segredo(x.L)); }

    /// <summary>Antes da foto. Se há algo a esconder, começa a seguir as janelas e espera a imagem alcançar a posição delas.</summary>
    internal void Preparar(CancellationToken ct)
    {
        _olhou = Environment.TickCount64; Anotar(); if (!Precisa()) return; lock (_um) { if (_ronda) return; _ronda = true; }
        _ = Task.Run(async () => { while (true) { await Task.Delay(PassoMs).ConfigureAwait(false); Anotar(); lock (_um) if (!Precisa()) { _ronda = false; return; } } });
        ct.WaitHandle.WaitOne(AtrasoMs);
    }

    /// <summary>Pinta o que não pode ser visto.</summary>
    internal Quadro Cobrir(Quadro q)
    {
        Anotar(); List<Janela>[] vistas; lock (_um) vistas = [.. _antes.Select(x => x.L)];
        bool um = SoUm().Length > 0; _cofre = vistas.Any(Segredo); if (!um && !_cofre) return q;
        var tapa = new bool[q.Largura * q.Altura]; foreach (var l in vistas) Marcar(l);
        foreach (var g in vistas.SelectMany(l => l).Where(j => Cofre(j.Programa) && !Nossa(j.Alca)).GroupBy(j => j.Alca))
            if (g.Select(j => j.Onde).Distinct().Count() > 1) Pintar(tapa, new() { E = g.Min(j => j.Onde.E), T = g.Min(j => j.Onde.T), D = g.Max(j => j.Onde.D), B = g.Max(j => j.Onde.B) }, true, 8);     // andou: tapa o caminho todo
        var b = (byte[])q.Bgra.Clone();
        for (int y = 0; y < q.Altura; y++) { var linha = MemoryMarshal.Cast<byte, uint>(b.AsSpan(y * q.Passo, q.Largura * 4)); var m = tapa.AsSpan(y * q.Largura, q.Largura); for (int x = 0; x < m.Length; x++) if (m[x]) linha[x] = 0xFF46464A; }
        return q with { Bgra = b };

        void Marcar(List<Janela> l)
        {
            var m = new bool[tapa.Length]; if (um) Array.Fill(m, true);
            for (int i = l.Count - 1; i >= 0; i--) { var j = l[i]; if (Nossa(j.Alca)) continue; bool some = Esconde(j.Programa); if (some || um || j.Cobre) Pintar(m, j.Onde, some, some ? 2 : 0); }
            for (int i = 0; i < m.Length; i++) tapa[i] |= m[i];
        }
        void Pintar(bool[] m, Ret r, bool some, int folga)
        {
            int e = Math.Clamp(r.E - folga, 0, q.Largura), d = Math.Clamp(r.D + folga, 0, q.Largura), t = Math.Clamp(r.T - folga, 0, q.Altura), f = Math.Clamp(r.B + folga, 0, q.Altura);
            for (int y = t; y < f && d > e; y++) m.AsSpan(y * q.Largura + e, d - e).Fill(some);
        }
    }

    /// <summary>Programas abertos agora, com o nome que a pessoa conhece.</summary>
    public (string Programa, string Nome)[] Abertos() => [.. Listar().Where(j => j.Programa.Length > 0 && !Nossa(j.Alca) && !JanelaEhNossa(j.Alca) && !Cofre(j.Programa) && Titulo(j.Alca).Length > 0 && Classe(j.Alca) is not ("Progman" or "WorkerW" or "Shell_TrayWnd"))
        .DistinctBy(j => j.Programa).Take(10).Select(j => (j.Programa, Nome(j.Alca)))];
    static string Nome(nint h)
    {
        string n = ""; try { n = FileVersionInfo.GetVersionInfo(Caminho(h)).FileDescription?.Trim() ?? ""; } catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { }
        if (n.Length is 0 or > 40) n = Titulo(h); return n.Length > 40 ? n[..39] + "…" : n;
    }

    delegate bool PorJanela(nint h, nint l);
    [DllImport("user32.dll")] static extern bool EnumWindows(PorJanela f, nint l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] static extern int GetWindowRgnBox(nint h, out Ret r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint pai, nint depois, string? classe, string? titulo);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h, int qual, out int v, int n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h, int qual, out Ret v, int n);
    [DllImport("kernel32.dll")] static extern nint OpenProcess(uint acesso, bool herda, uint id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(nint p, uint f, char[] nome, ref int n);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
}
