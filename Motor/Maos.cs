using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using static Snapdive.Motor.Win32;
namespace Snapdive.Motor;

public readonly record struct Pt(int X, int Y);
public abstract record Acao
{
    /// <summary>O modelo avisou que esta ação tem consequência: o que vai acontecer, para você autorizar.</summary>
    public string? Aviso { get; init; }
}
/// <param name="Ctrl">Com Ctrl. Na barra de tarefas, traz a última janela usada de um programa que tem várias.</param>
public sealed record Clique(Pt Em, bool Direito = false, int Vezes = 1, bool Ctrl = false) : Acao;
public sealed record Traco(IReadOnlyList<Pt> Pontos, int MinimoMs = 25) : Acao;
public sealed record Rolar(Pt Em, int Passos) : Acao;
public sealed record Digitar(string Texto) : Acao;
public sealed record Teclas(params ushort[] Codigos) : Acao;
public sealed record Esperar(int Ms) : Acao;
/// <summary>Algo que não usa mouse nem teclado (abrir programa, desenhar na tela), feito na ordem da rajada.</summary>
public sealed record Local(Action<CancellationToken> Fazer) : Acao
{
    /// <summary>Confere na hora de fazer se precisa do seu sim. Vale no lugar do aviso do modelo.</summary>
    public Func<Seguranca.Pergunta?>? Pede { get; init; }
}

/// <summary>Instantes de início e fim de cada ação, em ms desde o começo da rajada.</summary>
public sealed record Relatorio(IReadOnlyList<(double Inicio, double Fim)> Acoes);

/// <summary>Executa rajadas de ações com ritmo fixo. Cancelar solta na hora tudo o que estiver apertado.</summary>
public sealed class Maos
{
    public int IntervaloMs { get; init; } = 50;
    public int TeclaMs { get; init; } = 4;
    /// <summary>O tempo máximo que a setinha leva andando até o alvo. Perto, leva menos; o caminho cabe quase todo no intervalo entre ações.</summary>
    public int CaminhoMs { get; init; } = 150;
    /// <summary>Trava opcional: só aperta onde a função permitir.</summary>
    public Func<Pt, bool>? PodeApertar { get; init; }
    public Func<bool>? PodeDigitar { get; init; }
    /// <summary>Avisos para o ponteiro visual. Rodam na thread da rajada: precisam voltar na hora.</summary>
    public Action<Pt>? AoMover { get; init; }
    public Action<bool>? AoApertar { get; init; }

    /// <summary>Última conferência antes de agir. Verdadeiro se você foi consultado; exceção cancela a rajada. O segundo valor diz se é um Enter no meio de um texto.</summary>
    public Func<Acao, bool, CancellationToken, bool>? Antes { get; init; }

    static readonly Teclas EnterDoTexto = new(13);
    double _conferencia;
    readonly Lock _um = new();
    readonly List<ushort> _teclas = [];
    uint _soltarMouse;

    public Relatorio Executar(IEnumerable<Acao> acoes, CancellationToken ct)
    {
        lock (_um)
        {
            var feitas = new List<(double, double)>();
            var relogio = Stopwatch.StartNew();
            double livre = 0;
            timeBeginPeriod(1);
            try
            {
                foreach (var a in acoes)
                {
                    ct.ThrowIfCancellationRequested();
                    if (Inicio(a) is { } p) Andar(p, ct);
                    if (Antes != null)
                    {
                        Ate(relogio, livre - _conferencia, ct);           // confere dentro do intervalo, sem perder o ritmo
                        double c0 = relogio.Elapsed.TotalMilliseconds;
                        if (Antes(a, false, ct)) { if (Inicio(a) is { } volta) { Ir(volta); Pausa(60, ct); } }
                        else _conferencia = Math.Min(30, relogio.Elapsed.TotalMilliseconds - c0);
                    }
                    Ate(relogio, livre, ct);
                    double t = relogio.Elapsed.TotalMilliseconds;
                    Fazer(a, ct);
                    double fim = relogio.Elapsed.TotalMilliseconds;
                    feitas.Add((t, fim));
                    livre = fim + IntervaloMs;
                }
            }
            finally { SoltarTudo(); timeEndPeriod(1); }
            return new Relatorio(feitas);
        }
    }

    static Pt? Inicio(Acao a) => a switch { Clique c => c.Em, Traco t => t.Pontos[0], Rolar r => r.Em, _ => null };

    void Fazer(Acao a, CancellationToken ct)
    {
        switch (a)
        {
            case Clique c:
                for (int i = 0; i < c.Vezes; i++)
                {
                    if (i > 0) Pausa(40, ct);
                    if (c.Ctrl) { Tecla(17, false); _teclas.Add(17); Pausa(12, ct); }
                    Apertar(c.Em, c.Direito); Pausa(20, ct); SoltarMouse(); if (c.Ctrl) { Pausa(12, ct); SoltarTeclas(); }
                }
                break;
            case Traco t: Tracar(t, ct); break;
            case Rolar r: for (int i = Math.Abs(r.Passos); i > 0; i--) { Mouse(0x0800, dado: -120 * Math.Sign(r.Passos)); Pausa(6, ct); } break;      // um entalhe por vez, como a rodinha: há programa que conta tudo junto como um só
            case Digitar d: Escrever(d.Texto, ct); break;
            case Teclas k:
                VerificarTeclado();
                foreach (var v in k.Codigos) { Tecla(v, false); _teclas.Add(v); Pausa(8, ct); }
                SoltarTeclas();
                break;
            case Esperar e: Pausa(e.Ms, ct); break;
            case Local l: l.Fazer(ct); break;
        }
    }

    void Tracar(Traco t, CancellationToken ct)
    {
        var p = t.Pontos;
        double total = 0;
        for (int i = 1; i < p.Count; i++) total += Dist(p[i - 1], p[i]);
        double dur = Math.Max(t.MinimoMs, total / 4);          // até 4 px por ms
        Apertar(p[0], false);
        var r = Stopwatch.StartNew();
        double andado = 0;
        for (int i = 1; i < p.Count; i++)
        {
            double seg = Dist(p[i - 1], p[i]);
            int passos = Math.Max(1, (int)Math.Ceiling(dur * seg / Math.Max(total, 1) / 5));
            for (int s = 1; s <= passos; s++)
            {
                double f = (double)s / passos;
                Ate(r, dur * (andado + seg * f) / Math.Max(total, 1), ct);
                Ir(new((int)Math.Round(p[i - 1].X + (p[i].X - p[i - 1].X) * f), (int)Math.Round(p[i - 1].Y + (p[i].Y - p[i - 1].Y) * f)));
            }
            andado += seg;
        }
        SoltarMouse();
    }

    void Escrever(string texto, CancellationToken ct)
    {
        var teclado = GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(), out _)); bool caps = CapsLigado(); var solto = new Stopwatch();
        foreach (char ch in texto.Replace("\r\n", "\n"))
        {
            ct.ThrowIfCancellationRequested();
            VerificarTeclado();
            if (ch == '\n') { Antes?.Invoke(EnterDoTexto, true, ct); Tecla(13, false); Tecla(13, true); }
            else if (TeclaDe(ch, teclado, caps) is var (v, shift) && v != 0)
            {
                if (shift) Tecla(16, false);
                try { Tecla(v, false); Tecla(v, true); } finally { if (shift) Tecla(16, true); }
            }
            else
            {
                if (solto.IsRunning) Ate(solto, UnicodeMs, ct);
                Unicode(ch, false); Unicode(ch, true); solto.Restart();
            }
            Pausa(TeclaMs, ct);
        }
    }

    /// <summary>O Windows guarda só o último caractere injetado: se o programa se atrasa, lê o seguinte no lugar deste. Por isso eles não vão colados.</summary>
    const double UnicodeMs = 60;

    /// <summary>Tecla que produz este caractere no teclado da janela em foco. Zero para acento, símbolo com Shift ou caractere que o teclado não tem.</summary>
    static (ushort V, bool Shift) TeclaDe(char c, nint teclado, bool caps)
    {
        short r = VkKeyScanExW(c, teclado); if (r == -1) return default;
        int v = r & 0xFF, mod = (r >> 8) & 0xFF;
        if (v is >= 65 and <= 90 && char.IsAsciiLetter(c)) return mod <= 1 ? ((ushort)v, mod == 1 != caps) : default;
        if (mod != 0 || char.IsLetter(c) || char.IsControl(c) || (MapVirtualKeyExW((uint)v, 2, teclado) & 0x80000000) != 0) return default;   // tecla morta fica de fora
        return ((ushort)v, false);
    }

    /// <summary>Lido numa thread nova: nas antigas o Windows devolve o estado da última tecla que elas viram.</summary>
    static bool CapsLigado() { bool sim = false; var t = new Thread(() => sim = (GetKeyState(20) & 1) != 0); t.Start(); t.Join(); return sim; }

    void VerificarTeclado() { if (PodeDigitar?.Invoke() == false) throw new InvalidOperationException(Tr("Digitação bloqueada: a janela em foco não é a esperada.")); }

    void Apertar(Pt em, bool direito)
    {
        if (PodeApertar?.Invoke(em) == false) throw new InvalidOperationException(Tr("Clique bloqueado: a janela sob o ponteiro não é a esperada."));
        _soltarMouse = direito ? 0x10u : 0x04u;
        Mouse(direito ? 0x08u : 0x02u);
        AoApertar?.Invoke(true);
    }

    void Ir(Pt p) { Mover(p); AoMover?.Invoke(p); }

    /// <summary>Vai até o alvo e mostra a escolha, sem clicar: a confirmação vem do teclado.</summary>
    public void Apontar(Pt em, CancellationToken ct) { Andar(em, ct); AoApertar?.Invoke(true); Pausa(40, ct); AoApertar?.Invoke(false); }

    /// <summary>Vai até o alvo andando, para a pessoa ver de onde veio e aonde foi.</summary>
    public void Andar(Pt para, CancellationToken ct)
    {
        GetCursorPos(out var m); Pt de = new(m.X, m.Y); double longe = Dist(de, para), ms = Math.Min(CaminhoMs, 25 + longe * 0.2);
        if (longe > 6 && CaminhoMs > 0)
            for (var r = Stopwatch.StartNew(); r.Elapsed.TotalMilliseconds is var t && t < ms;)
            {
                double f = 1 - Math.Pow(1 - t / ms, 3); Ir(new((int)Math.Round(de.X + (para.X - de.X) * f), (int)Math.Round(de.Y + (para.Y - de.Y) * f)));      // sai rápido e chega devagar
                Pausa(6, ct);
            }
        Ir(para);
    }

    public static void Mover(Pt p)
    {
        int x0 = GetSystemMetrics(76), y0 = GetSystemMetrics(77), w = GetSystemMetrics(78), h = GetSystemMetrics(79);
        Mouse(0xC001, (int)(((long)(p.X - x0) * 65536 + 32768) / w), (int)(((long)(p.Y - y0) * 65536 + 32768) / h));
    }

    void SoltarMouse() { if (_soltarMouse != 0) { var f = _soltarMouse; _soltarMouse = 0; Mouse(f); AoApertar?.Invoke(false); } }
    void SoltarTeclas() { for (int i = _teclas.Count - 1; i >= 0; i--) Tecla(_teclas[i], true); _teclas.Clear(); }
    void SoltarTudo() { try { SoltarMouse(); } finally { SoltarTeclas(); } }

    static void Mouse(uint flags, int dx = 0, int dy = 0, int dado = 0) => Enviar(new() { Tipo = 0, Dx = dx, Dy = dy, Dado = dado, MouseFlags = flags, MouseMarca = Marca });
    static void Unicode(char c, bool sobe) => Enviar(new() { Tipo = 1, Codigo = c, TeclaFlags = 4u | (sobe ? 2u : 0), TeclaMarca = Marca });
    static void Tecla(ushort v, bool sobe) => Enviar(new() { Tipo = 1, Tecla = v, TeclaFlags = (v is (>= 33 and <= 40) or 45 or 46 or 91 or (>= 173 and <= 179) ? 1u : 0) | (sobe ? 2u : 0), TeclaMarca = Marca });
    static void Enviar(Entrada e)
    {
        if (SendInput(1, [e], Marshal.SizeOf<Entrada>()) != 1) throw new Win32Exception(Marshal.GetLastWin32Error(), Tr("O Windows recusou o comando."));
    }

    static double Dist(Pt a, Pt b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
    static void Pausa(double ms, CancellationToken ct) => Ate(Stopwatch.StartNew(), ms, ct);
    static void Ate(Stopwatch r, double ms, CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            double falta = ms - r.Elapsed.TotalMilliseconds;
            if (falta <= 0) return;
            if (falta > 2.5) Thread.Sleep(1); else Thread.SpinWait(60);
        }
    }
}
