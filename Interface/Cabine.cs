using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Snapdive.Motor;
using Snapdive.Seguranca;
using static Snapdive.Motor.Win32;
namespace Snapdive.Interface;

public enum Fim { Completo, Parado, Usuario, Bloqueado, Ocupado }

/// <summary>Junta barra, cursor, desenhos, atalho e motor. Usar só na thread da interface.</summary>
public sealed class Cabine : IDisposable
{
    readonly Config _config;
    readonly Atalho _atalho = new();
    CancellationTokenSource? _tarefa, _espera;
    bool _desistiu;
    readonly Aviso _aoTrocarJanela;                    // referência viva enquanto o gancho existir
    readonly nint _gancho;
    nint _focoAnterior, _ultimoPrograma;
    Presenca? _presenca;
    long _ultimoUso;                                  // último gesto seu enquanto havia tarefa
    volatile bool _perguntando;
    TaskCompletionSource<bool>? _resposta;

    public Barra Barra { get; } = new();
    public Ponteiro Ponteiro { get; } = new();
    public Lousa Lousa { get; }
    public JanelaChave Chave { get; } = new();
    public JanelaConfirma Cartao { get; } = new();
    public JanelaConfig Ajustes { get; } = new();
    public JanelaMenu Menu { get; } = new();
    public Balao Balao { get; } = new();
    public Legenda Legenda { get; } = new();
    /// <summary>A pílula apareceu a seu pedido. Verdadeiro se a voz ou o menu já cuidou disso; senão abre o campo de digitar.</summary>
    internal Func<bool>? AoAbrirPilula { get; set; }
    /// <summary>A tela agora, para escolher um lugar livre.</summary>
    internal Func<Quadro?>? Ver { get; set; }
    public event Action? Ocultou;
    internal Trava Trava { get; }
    /// <summary>Só na medição de modelos: recusa ações fora da tela de provas, e programas.</summary>
    internal Action<Acao>? Cerca { get; set; }
    internal Action<string, CancellationToken>? AoAbrir { get; set; }
    /// <summary>Sem resposta neste tempo, vale como não.</summary>
    internal int EsperaMs { get; set; } = 120000;
    /// <summary>A trava está esperando o seu sim ou não.</summary>
    public Pergunta? Perguntando { get; private set; }
    public bool SemResposta { get; private set; }
    public event Action<Pergunta>? Perguntou;
    internal Maos Maos { get; }
    internal Modelos.Recursos Recursos { get; }
    internal Modelos.Memoria Memoria { get; }
    internal Veu Veu { get; }
    /// <summary>O que o usuário pediu nesta tarefa, nas palavras dele.</summary>
    internal volatile string PedidoDele = "";
    /// <summary>Quem entende os pedidos digitados. Sem ele, só "demo" e "limpar" funcionam.</summary>
    public Action<string>? AoReceber { get; set; }
    /// <summary>Estado da barra quando não há tarefa: pronto ou ouvindo.</summary>
    public Estado Repouso { get; private set; } = Estado.Pronto;
    /// <summary>Depois que você assume o mouse: verdadeiro quando o Snapdive pode continuar, falso se você mandou parar.</summary>
    internal Task<bool> Pausa { get; private set; } = Task.FromResult(false);
    public string? AtalhoAtual => _atalho.Atual;
    public event Action? Saiu, Reabriu;
    /// <summary>A língua mudou: os textos são montados com as janelas, então o app fecha e abre de novo.</summary>
    public void Reabrir() => Reabriu?.Invoke();

    public Cabine(Config config)
    {
        _config = config; Memoria = new(config.Arquivo.Length > 0 ? System.IO.Path.ChangeExtension(config.Arquivo, ".memoria") : null);
        Lousa = new() { Livre = () => _tarefa == null, Levar = Riscar };
        foreach (var j in Janelas) { j.EmCapturas = config.VisivelEmCapturas && j != Chave; j.Preparar(); }
        Veu = new() { SoUm = () => config.SoApp, NomeDoUnico = () => config.SoAppNome, Nossa = h => Janelas.Any(j => j.Alca == h) };
        Trava = new()
        {
            Perguntar = (q, ct) => Barra.Dispatcher.InvokeAsync(() => Confirmar(q, ct)).Task.Unwrap().GetAwaiter().GetResult(),
            Nossa = Minha, Rigorosa = () => config.Rigorosa, Total = () => config.AcessoTotal, Veu = Veu,
        };
        Maos = new()
        {
            Antes = (a, dentro, ct) => { Cerca?.Invoke(a); if (!dentro) { Alcancar(a); Desviar(a); Anotar(a); } return Trava.Antes(a, dentro, ct); },
            AoMover = Ponteiro.Ir, AoApertar = Ponteiro.Apertar,
            PodeApertar = p => !Minha(WindowFromPoint(new() { X = p.X, Y = p.Y })),   // o agente nunca aperta os próprios botões
            PodeDigitar = () => !Minha(GetForegroundWindow()),
        };
        void Livre(string alvo = "") { if (config.SoApp.Length > 0 && (alvo.Length == 0 || Programas.Normal(alvo) != Programas.Normal(config.SoAppNome) && !alvo.Equals(config.SoApp, StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException(Veu.Limite); }
        Recursos = new((alvo, ct) => { Livre(alvo); if (AoAbrir is { } f) f(alvo, ct); else Programas.Abrir(alvo, false, ct, config.SoApp.Length > 0 ? null : Maos); },
            (d, cor, ct) => Barra.Dispatcher.InvokeAsync(() => Colocar(d, ct, cor)).Task.Unwrap().GetAwaiter().GetResult(),
            nome => Barra.Dispatcher.Invoke(() => { if (nome.Length > 0) Lousa.Limpar(nome); else Lousa.Limpar(); }),
            (nome, em, escala, cor, ct) => Barra.Dispatcher.InvokeAsync(() => Ajustar(nome, em, escala, cor, ct)).Task.Unwrap().GetAwaiter().GetResult(),
            Guardar, AteMudar, (fonte, para, volta) => Barra.Dispatcher.InvokeAsync(() => (AoLegendar ?? throw new InvalidOperationException("Sem legenda."))(fonte, para, volta)).Task.Unwrap().GetAwaiter().GetResult())
        {
            ExameArquivo = p => { Livre(); return Arquivos.Exame(p, config.AcessoTotal); }, Arquivo = (p, ct) => { Livre(); Retornos.Enqueue(Arquivos.Cumprir(p, ct)); if (Arquivos.Consulta(p.Fazer)) Leu = true; },
            ExameComando = c => { Livre(); return Comandos.Exame(c, config.AcessoTotal); }, Comando = (c, ms, ct) => { Livre(); Retornos.Enqueue(Comandos.Rodar(c, ms, ct)); Leu = true; }, AbrirAdmin = (alvo, ct) => { Livre(alvo); Programas.Abrir(alvo, true, ct); },
            ExameLembrar = t => Modelos.Memoria.PedeLembrar(PedidoDele) ? null : new(Risco.Marcado, Tr("Posso me lembrar disto?"), Trava!.Programa(GetForegroundWindow()) + ": " + t, Tr("Sim, lembrar")),
            Lembrar = t => Memoria.Lembrar(Trava!.Programa(GetForegroundWindow()), t),
        };
        _olhar.Tick += async (_, _) => await Reler();
        Barra.PediuParar += Parar; Barra.PediuRecolher += () => { Barra.Expandir(false); DevolverFoco(); }; Barra.VaiFocar += Lembrar; Barra.PediuMenu += () => Menu.Alternar(Barra.Area);
        Menu.PediuEsconder += Ocultar; Menu.PediuLimpar += Lousa.Limpar; Menu.PediuSair += Sair; Menu.PediuOpcoes += Ajustes.Abrir;
        Barra.Arrastou += Guardar;
        Barra.EscolheuAtalho += a => TrocarAtalho(a);
        Barra.Enviou += Receber;
        _atalho.Apertado += Alternar;
        _aoTrocarJanela = (_, _, _, _, _, _, _) => { var f = GetForegroundWindow(); if (DeAlguem(f)) _ultimoPrograma = f; Subir(); };
        _gancho = SetWinEventHook(3, 3, 0, _aoTrocarJanela, 0, 0, 0);
        bool ok = _atalho.Trocar(config.Atalho);
        if (!ok) Barra.Recado(Tr("{0} já está em uso. Escolha outro em Configurações.", Atalho.Mostrar(config.Atalho)));
    }

    /// <summary>O Windows descarta em silêncio o que um programa comum manda para uma janela de administrador: melhor avisar.</summary>
    static void Alcancar(Acao a)
    {
        nint h = a switch { Clique c => WindowFromPoint(new() { X = c.Em.X, Y = c.Em.Y }), Rolar r => WindowFromPoint(new() { X = r.Em.X, Y = r.Em.Y }), Traco t => WindowFromPoint(new() { X = t.Pontos[0].X, Y = t.Pontos[0].Y }), Teclas or Digitar => GetForegroundWindow(), _ => 0 };
        if (h != 0 && Elevacao.Acima(h)) throw new InvalidOperationException(Elevacao.Falta);
    }

    /// <summary>A pílula sai de cima do que o Snapdive vai clicar, traçar ou rolar.</summary>
    void Desviar(Acao a)
    {
        switch (a) { case Clique c: Sair(c.Em); break; case Rolar r: Sair(r.Em); break; case Traco t: foreach (var p in t.Pontos) Sair(p); break; }
        void Sair(Pt p) { Barra.Desviar(p); Balao.Desviar(p); }
    }

    void Subir() { foreach (var j in new JanelaFlutuante[] { Lousa, Legenda, Balao, Barra, Menu, Ajustes, Chave, Cartao, Lousa.Borracha, Ponteiro }) j.Subir(); }
    JanelaFlutuante[] Janelas => [Barra, Ponteiro, Lousa, Lousa.Borracha, Chave, Cartao, Ajustes, Menu, Balao, Legenda];
    bool Minha(nint h) => h != 0 && (h == Barra.Alca || h == Chave.Alca || h == Cartao.Alca || h == Ajustes.Alca || h == Menu.Alca || h == Balao.Alca || h == Legenda.Alca || h == Lousa.Borracha.Alca);
    public void Guardar() { if (!_config.Salvar()) Barra.Recado(Tr("Não consegui salvar suas opções.")); }

    public bool EmCapturas { get => _config.VisivelEmCapturas; set { _config.VisivelEmCapturas = value; foreach (var j in Janelas) j.EmCapturas = value && j != Chave; Guardar(); } }

    public bool TrocarAtalho(string novo)
    {
        if (!_atalho.Trocar(novo)) { Barra.Recado(Tr("{0} já está em uso. Mantive {1}.", Atalho.Mostrar(novo), _atalho.Atual is { } a ? Atalho.Mostrar(a) : Tr("sem atalho"))); return false; }
        _config.Atalho = novo; Barra.Recado(Tr("Novo atalho: {0}", Atalho.Mostrar(novo))); Guardar();
        return true;
    }

    /// <summary>Guarda o programa em que você estava, para devolver o foco a ele.</summary>
    /// <summary>A janela do usuário: a da frente ou, com a pílula na frente, a que estava antes dela.</summary>
    internal nint DoUsuario { get { var f = GetForegroundWindow(); return DeAlguem(f) ? f : _ultimoPrograma; } }
    void Lembrar() { var f = GetForegroundWindow(); if (DeAlguem(f)) _focoAnterior = f; else if (DoWindows(f) && _ultimoPrograma != 0) _focoAnterior = _ultimoPrograma; }
    /// <summary>Um programa seu: nem janela nossa, nem a barra de tarefas.</summary>
    bool DeAlguem(nint f) => f != 0 && f != _presenca?.Alca && !Janelas.Any(j => j.Alca == f) && !DoWindows(f);
    static bool DoWindows(nint f) => Classe(f) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "XamlExplorerHostIslandWindow" or "TaskListThumbnailWnd";

    /// <summary>Põe o Snapdive na barra de tarefas. Clicar no botão mostra ou esconde a pílula, como qualquer app; fechar por ali encerra.</summary>
    public void NaBarraDeTarefas()
    {
        if (_presenca != null) return;
        _presenca = new(); _presenca.PediuFechar += Sair; _presenca.Show();
        _presenca.Tocou += () => { if (Barra.IsVisible) { Lembrar(); Ocultar(); DevolverFoco(); return; } Abrir(); if (!Barra.IsActive && !Menu.IsVisible) DevolverFoco(); };
    }
    internal Presenca? Presenca => _presenca;
    public void Sair() => Saiu?.Invoke();

    /// <summary>Mostra a pílula. Com voz, ela já escuta e o foco continua no seu programa; sem voz, abre o campo.</summary>
    public void Abrir() { Lembrar(); Barra.Mostrar(_config); if (AoAbrirPilula?.Invoke() != true) Barra.Focar(); }

    public void Ocultar()
    {
        bool nosso = Janelas.Any(j => j.Alca == GetForegroundWindow());
        Menu.Fechar(); Barra.Expandir(false); Barra.Hide(); CalarBalao(); Ocultou?.Invoke(); if (nosso) DevolverFoco();
    }
    /// <summary>O atalho: abre; se já está ouvindo ou com o campo aberto, esconde.</summary>
    public void Alternar() { if (Barra.IsVisible && (Repouso == Estado.Ouvindo || Barra.IsActive || _tarefa != null)) Ocultar(); else Abrir(); }

    // ---------- fala e desenhos no lugar certo ----------

    volatile Assunto? _assunto; int _fala;
    sealed record Assunto(Area Px);
    static Area Junta(Area a, Area b) { int x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y); return new(x, y, Math.Max(a.D, b.D) - x, Math.Max(a.B, b.B) - y); }
    static Area Volta(Pt p, int raio) => new(p.X - raio, p.Y - raio, 2 * raio, 2 * raio);

    /// <summary>Tarefa nova: o que foi mexido na anterior deixa de ser o assunto.</summary>
    internal void NovoAssunto() => _assunto = null;
    /// <summary>Lembra onde ele mexeu por último: o que foi traçado se junta, um clique recomeça.</summary>
    void Anotar(Acao a)
    {
        if (a is Clique c) _assunto = new(Volta(c.Em, 40));
        else if (a is Traco t) { var r = new Area(t.Pontos[0].X, t.Pontos[0].Y, 1, 1); foreach (var p in t.Pontos) r = Junta(r, new(p.X, p.Y, 1, 1)); _assunto = new(_assunto is { } j ? Junta(j.Px, r) : r); }
    }

    Area Perto(Pt? onde) { if (onde is { } p) return Volta(p, 26); if (Lousa.Recente is { } r) return r; if (_assunto is { } s) return s.Px; GetCursorPos(out var m); return Volta(new(m.X, m.Y), 30); }

    /// <summary>Escreve a fala na tela: ao lado de "onde", do que foi desenhado ou mexido, ou de onde está o seu mouse.</summary>
    public async void Falar(string texto, Pt? onde = null)
    {
        if (texto.Length > 600) texto = texto[..599] + "…"; if (_dizendo is { } dita && texto.StartsWith(dita.TrimEnd(), StringComparison.Ordinal)) { _dizendo = texto; if (Balao.IsVisible) { Balao.Continuar(texto, Util); _dizendo = null; } return; }      // já está na tela, ou entra completa assim que achar o lugar
        _dizendo = null; int eu = ++_fala;
        var (l, a) = Balao.Medir(texto); var (em, tom) = await Vaga(l, a, Perto(onde), [.. Lousa.Areas()]); if (eu == _fala) { Balao.Mostrar(texto, em, tom); _olhar.Start(); }
    }
    string? _dizendo;
    Area Util { get { double e = Barra.Escala; var r = SystemParameters.WorkArea; return new((int)(r.X * e), (int)(r.Y * e), (int)(r.Width * e), (int)(r.Height * e)); } }
    /// <summary>A resposta enquanto ele ainda escreve: acha o lugar com as primeiras palavras e completa ali mesmo.</summary>
    internal async void Dizer(string texto, Pt? onde)
    {
        if (texto.Length > 600) return; bool comeca = _dizendo == null; _dizendo = texto; if (!comeca) { Balao.Continuar(texto, Util); return; }
        int eu = ++_fala; Balao.Sumir(); var (l, a) = Balao.Medir(texto + new string('n', Math.Max(0, 90 - texto.Length)));      // reserva espaço para uma frase
        var (em, tom) = await Vaga(l, a, Perto(onde), [.. Lousa.Areas()]); if (eu != _fala || _dizendo == null) return;
        Balao.Mostrar(_dizendo, em, tom); _olhar.Start();
    }
    public void CalarBalao() { _fala++; _dizendo = null; Balao.Sumir(); }

    readonly System.Windows.Threading.DispatcherTimer _olhar = new() { Interval = TimeSpan.FromMilliseconds(900) };
    /// <summary>O que está atrás da fala mudou (rolou, trocou de janela)? Então a cor dela muda junto.</summary>
    async Task Reler()
    {
        if (Balao.Onde is not { } em) { _olhar.Stop(); return; }
        int eu = _fala; var ver = Ver; var tom = await Task.Run(() => { try { return Fundo(ver?.Invoke(), em); } catch (InvalidOperationException) { return Tom.Placa; } });
        if (eu == _fala && Balao.IsVisible && Balao.Tom != tom) Balao.Vestir(tom);
    }
    static Tom Fundo(Quadro? q, Area em) { if (q == null) return Tom.Placa; var (luz, confusa) = Espaco.Fundo(q, em); return confusa > 0.42 ? Tom.Placa : luz < 125 ? Tom.Claro : Tom.Escuro; }

    async Task<(Area Em, Tom Tom)> Vaga(int l, int a, Area sobre, IReadOnlyList<Area> desenhos)
    {
        double e = Barra.Escala; Area Px(Rect r) => new((int)(r.X * e), (int)(r.Y * e), (int)(r.Width * e), (int)(r.Height * e));
        List<Area> ocupado = [.. desenhos]; if (Barra.IsVisible) ocupado.Add(Px(Barra.Area)); if (Legenda.Onde is { } leg) ocupado.Add(leg); var util = Px(SystemParameters.WorkArea); int w = GetSystemMetrics(0), h = GetSystemMetrics(1);
        foreach (var j in new JanelaFlutuante[] { Cartao, Menu, Ajustes, Chave }) if (j.IsVisible) ocupado.Add(Px(new(j.Left + Tema.Folga, j.Top + Tema.Folga, Math.Max(0, j.ActualWidth - 2 * Tema.Folga), Math.Max(0, j.ActualHeight - 2 * Tema.Folga))));
        var ver = Ver;
        return await Task.Run(() => { Quadro? q = null; try { q = ver?.Invoke(); } catch (InvalidOperationException) { } var em = Espaco.Achar(q ?? new Quadro(w, h, w * 4, new byte[w * h * 4]), l, a, sobre, ocupado, util); return (em, Fundo(q, em)); });
    }

    /// <summary>Um desenho pedido pelo cérebro. A nota vai para o lado do que ela explica, sem tapar.</summary>
    /// <summary>Troca o número na tela enquanto o app conta. Sem desenho com esse nome, o número sai na pílula.</summary>
    internal void Placar(string nome, int n) => Barra.Dispatcher.BeginInvoke(async () =>
    {
        if (Lousa.Placar(nome, n) is not { } p) { if (!Lousa.Textos().Any(t => t.Contains(n.ToString()))) Barra.Recado(n.ToString()); return; }
        try { await Mostrar(p.D, CancellationToken.None, p.Cor); } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { }
    });

    async Task Colocar(Desenho d, CancellationToken ct, Color? cor)
    {
        if (d is Nota n)
        {
            var (l, a) = Balao.Medir(n.Texto); GetCursorPos(out var m); var desenhos = Lousa.Areas().ToArray();
            var sobre = n.Em != Modelos.Acoes.SemLugar ? Volta(n.Em, 20) : desenhos.Length > 0 ? desenhos[^1] : Volta(new(m.X, m.Y), 30); var (em, tom) = await Vaga(l, a, sobre, desenhos); d = n with { Em = new(em.X, em.Y), Tom = tom };
        }
        else if (d is Letreiro { Fundo: null } t)
        {
            var em = Lousa.AreaDe(t); var ver = Ver; d = t with { Tom = await Task.Run(() => { try { return Fundo(ver?.Invoke(), em); } catch (InvalidOperationException) { return Tom.Placa; } }, ct) };
        }
        await Mostrar(d, ct, cor);
    }

    /// <summary>O que uma ação tem a contar ao cérebro, como o caminho do arquivo que ela criou.</summary>
    internal System.Collections.Concurrent.ConcurrentQueue<string> Retornos { get; } = new();
    /// <summary>Ele acabou de pedir para ver um arquivo ou uma pasta: a resposta só chega na próxima volta.</summary>
    internal volatile bool Leu;
    string? _pasta;
    internal void NovaPasta() { _pasta = null; Leu = false; Retornos.Clear(); }

    void Guardar(string nome, string texto, Area? parte)
    {
        try
        {
            var q = texto.Length > 0 ? null : Ver?.Invoke() ?? throw new InvalidOperationException(Tr("Não consegui ver a tela."));
            _pasta ??= Guarda.Pasta(Barra.Dispatcher.Invoke(() => Barra.Tarefa ?? "")); Retornos.Enqueue("Guardado em " + (q == null ? Guarda.Texto(_pasta, nome, texto) : Guarda.Print(_pasta, nome, q, parte)));
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { throw new InvalidOperationException(e.Message); }
    }

    /// <summary>Liga, troca ou desliga a legenda ao vivo: de onde vem o som, a língua e a língua de volta.</summary>
    internal Func<string, string, string, Task>? AoLegendar { get; set; }
    internal volatile bool ComLegenda;

    /// <summary>Espera a tela mudar sem gastar consulta ao cérebro.</summary>
    void AteMudar(int ms, CancellationToken ct)
    {
        byte[]? Agora() { try { return Ver?.Invoke()?.Resumo(); } catch (InvalidOperationException) { return null; } }
        var antes = Agora(); var r = Stopwatch.StartNew();
        while (r.ElapsedMilliseconds < ms)
        {
            ct.WaitHandle.WaitOne(500); ct.ThrowIfCancellationRequested();
            if (Agora() is { } b && (antes == null || Quadro.Mudou(antes, b))) { Retornos.Enqueue($"A tela mudou depois de {r.Elapsed.TotalSeconds:0} s"); return; }
        }
        Retornos.Enqueue($"Nada mudou na tela em {ms / 1000} s");
    }

    async Task Ajustar(string nome, Pt? em, double escala, Color? cor, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); Lousa.Ajustar(nome, em, escala, cor);
        try { await Task.Delay(Lousa.Falta + 30, ct); } catch (OperationCanceledException) { Lousa.Completar(); throw; }
        if (Lousa.Lista().FirstOrDefault(d => d.Nome == Programas.Normal(nome)) is { Nome.Length: > 0 } f) Retornos.Enqueue($"\"{nome}\" agora vai de {f.Px.X},{f.Px.Y} a {f.Px.D},{f.Px.B}");
    }

    /// <summary>A captura não mostra os nossos desenhos. Aqui eles entram na imagem que vai para o cérebro, para ele conferir o que fez. Fora da thread da interface.</summary>
    internal Quadro ComDesenhos(Quadro q)
    {
        if (Lousa.Vazia || _config.VisivelEmCapturas) return q;
        var c = Barra.Dispatcher.Invoke(() => Lousa.Foto(q.Largura, q.Altura)); var b = (byte[])q.Bgra.Clone();
        for (int y = 0; y < q.Altura; y++) for (int x = 0, i = y * q.Largura * 4, o = y * q.Passo; x < q.Largura; x++, i += 4, o += 4) { int v = 255 - c[i + 3]; if (v != 255) for (int k = 0; k < 3; k++) b[o + k] = (byte)(c[i + k] + b[o + k] * v / 255); }
        return q with { Bgra = b };
    }
    void DevolverFoco() { if (IsWindow(_focoAnterior)) SetForegroundWindow(_focoAnterior); }
    public void Parar() { if (_tarefa is { } t) t.Cancel(); else { _desistiu = true; _espera?.Cancel(); } }
    /// <summary>Você respondeu ou completou o pedido: continua sem esperar a pausa acabar.</summary>
    internal void Retomar() { if (_tarefa == null) _espera?.Cancel(); }
    /// <summary>Ele fica de olho na tela enquanto você usa o PC: o mouse continua seu. A espera acaba se você parar ou completar o pedido.</summary>
    internal CancellationToken Acompanhar(string nome)
    {
        _espera?.Cancel(); var c = _espera = new CancellationTokenSource(); _desistiu = false; if (Barra.Estado != Estado.Acompanhando) Barra.Definir(Estado.Acompanhando, nome); return c.Token;
    }
    internal bool Desistiu => _desistiu;
    internal void LargarTela() { _espera = null; Barra.Definir(Repouso); if (_desistiu) Barra.Recado(Tr("Parei")); }
    public void Repousar(Estado e) { Repouso = e; if (_tarefa == null && _espera == null) Barra.Definir(e); }

    internal async Task<bool> LiberarFoco(CancellationToken ct)
    {
        if (!Minha(GetForegroundWindow())) return false;
        DevolverFoco(); await Task.Delay(60, ct); return true;
    }

    // ---------- sim ou não ----------

    /// <summary>Mostra a pergunta da trava. Enquanto ela está aberta o seu mouse é só seu: mexer nele não interrompe a tarefa.</summary>
    async Task<bool> Confirmar(Pergunta q, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var foco = GetForegroundWindow(); var nome = Barra.Tarefa; bool sim = false;
        var r = _resposta = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _perguntando = true; Perguntando = q; SemResposta = false; Ponteiro.Desligar();      // para responder, o mouse volta a ser o seu
        if (!Barra.IsVisible) Barra.Mostrar(_config);
        Barra.Definir(Estado.Confirmar, Tr("Responda sim ou não")); Cartao.Abrir(Barra, q.Titulo, q.Detalhe, q.Sim, v => r.TrySetResult(v)); Subir();
        try
        {
            using var liga = ct.Register(() => r.TrySetCanceled(ct));
            Perguntou?.Invoke(q);
            SemResposta = await Task.WhenAny(r.Task, Task.Delay(EsperaMs, ct)) != r.Task && !ct.IsCancellationRequested;
            sim = !SemResposta && await r.Task;
            Cartao.Fechar(); Perguntando = null;
            // deixa a sua mão sair do mouse: no sim, antes de o Snapdive pegar de volta; no não, para o resto do gesto não parecer que você assumiu
            for (long fim = Environment.TickCount64 + 1500; Environment.TickCount64 - Interlocked.Read(ref _ultimoUso) < 250 && Environment.TickCount64 < fim;) await Task.Delay(20, ct);
            if (sim)
            {
                if (Minha(GetForegroundWindow()) && IsWindow(foco)) { SetForegroundWindow(foco); await Task.Delay(120, ct); }
            }
            return sim;
        }
        finally
        {
            Cartao.Fechar(); Perguntando = null; _resposta = null; _perguntando = false;
            if (_tarefa is { IsCancellationRequested: false }) { Barra.Definir(Estado.Trabalhando, nome); Ponteiro.Ligar(); }
        }
    }
    /// <summary>Resposta digitada ou falada.</summary>
    internal void Responder(bool sim) => _resposta?.TrySetResult(sim);

    async void Receber(string pedido)
    {
        switch (pedido.ToLowerInvariant())
        {
            case "demo": await Demo(); break;
            case "limpar": Lousa.Limpar(); break;
            default: if (AoReceber != null) AoReceber(pedido); else Barra.Recado(Tr("Ainda sem cérebro. Digite demo para ver a tela.")); break;
        }
    }

    /// <summary>Executa rajadas no computador, com o cursor do Snapdive. No fim, o mouse volta para onde você o deixou.</summary>
    public Task<Fim> Executar(string nome, IReadOnlyList<IReadOnlyList<Acao>> rajadas) => Rodar(nome, async ct =>
    {
        await LiberarFoco(ct);
        GetCursorPos(out var antes);
        await Task.Run(() => { foreach (var r in rajadas) Maos.Executar(r, ct); Devolver(new(antes.X, antes.Y), ct); }, ct);
    });

    /// <summary>Terminou: a setinha volta andando para onde você a deixou.</summary>
    internal void Devolver(Pt casa, CancellationToken ct) { GetCursorPos(out var m); if (Math.Abs(m.X - casa.X) + Math.Abs(m.Y - casa.Y) < 7) return; ct.WaitHandle.WaitOne(70); ct.ThrowIfCancellationRequested(); Maos.Andar(casa, ct); }

    /// <summary>A setinha do mouse anda na ponta do traço. Fora de uma tarefa o mouse é seu e não se mexe.</summary>
    void Riscar(Pt p) { if (_tarefa is not { IsCancellationRequested: false }) return; try { Maos.Mover(p); Ponteiro.Ir(p); } catch (System.ComponentModel.Win32Exception) { } }      // recusado: o desenho segue sem ela

    /// <summary>Desenha por cima da tela, com a setinha do mouse riscando. Não clica em nada.</summary>
    public async Task<int> Mostrar(Desenho d, CancellationToken ct, Color? cor = null)
    {
        ct.ThrowIfCancellationRequested();
        int id = Lousa.Desenhar(d, cor);
        try { await Task.Delay(d is Nota ? 420 : Lousa.Falta + 30, ct); }      // um traço de cada vez, como quem desenha
        catch (OperationCanceledException) { Lousa.Largar(); throw; }
        return id;
    }

    public Task<Fim> Demo() => Rodar(Tr("Mostrando os desenhos"), async ct =>
    {
        Lousa.Limpar(); GetCursorPos(out var antes);
        double e = Barra.Escala; int w = GetSystemMetrics(0), a = GetSystemMetrics(1);
        var v = Barra.Area; Pt barra = new((int)((v.Left + v.Width / 2) * e), (int)((v.Top + v.Height / 2) * e)), meio = new(w / 2, a / 2);
        bool acima = barra.Y > meio.Y; int alto = (int)((v.Height / 2 + 12) * e);
        await Mostrar(new Circulo(barra, (int)((v.Width / 2 + 22) * e), alto), ct);
        Pt nota = new(meio.X - (int)(150 * e), meio.Y - (int)(20 * e));
        await Mostrar(new Nota(nota, Tr("Fale, ou toque ali para digitar. Passe o mouse num desenho para apagar só ele.")), ct);
        await Mostrar(new Seta(new(meio.X, acima ? nota.Y + (int)(90 * e) : nota.Y - (int)(12 * e)), new(barra.X, barra.Y + (acima ? -1 : 1) * (alto + (int)(14 * e)))), ct);
        int id = await Mostrar(new Destaque(new(nota.X - (int)(16 * e), nota.Y - (int)(6 * e)), new(nota.X + (int)(356 * e), nota.Y + (int)(66 * e))), ct);
        await Task.Delay(400, ct);
        Lousa.Recolorir(id, Tema.Verde);
        await Task.Delay(900, ct); Maos.Mover(new(antes.X, antes.Y));
    });

    internal async Task<Fim> Rodar(string nome, Func<CancellationToken, Task> trabalho)
    {
        if (_tarefa != null) return Fim.Ocupado;
        _espera?.Cancel();
        using var cts = new CancellationTokenSource();
        _tarefa = cts;
        bool usuario = false, esc = false;
        var vigia = new Vigia();
        vigia.ParadaTotal += () => { esc = true; Cancelar(); Barra.Dispatcher.BeginInvoke(() => { if (_tarefa == null && _espera != null) Parar(); }); };
        vigia.UsuarioAssumiu += () => { Interlocked.Exchange(ref _ultimoUso, Environment.TickCount64); if (!Volatile.Read(ref esc) && !_perguntando) { usuario = true; Cancelar(); } };
        void Cancelar() { try { cts.Cancel(); } catch (ObjectDisposedException) { } }

        GetCursorPos(out var m);
        Barra.Definir(Estado.Trabalhando, nome); Ponteiro.Ir(new(m.X, m.Y)); Ponteiro.Ligar(); Subir();
        Fim fim; string? erro = null;
        try { await trabalho(cts.Token); fim = Fim.Completo; }
        catch (OperationCanceledException) { fim = usuario && !esc ? Fim.Usuario : Fim.Parado; }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { fim = Fim.Bloqueado; erro = e.Message; }
        finally { _tarefa = null; Ponteiro.Desligar(); }

        if (fim == Fim.Usuario) { Barra.Definir(Estado.VoceNoControle); Pausa = Aguardar(vigia); return fim; }
        vigia.Dispose();
        Barra.Definir(Repouso);
        if (fim == Fim.Parado) Barra.Recado(Tr("Parei")); else if (erro != null) Barra.Recado(erro);
        return fim;
    }

    /// <summary>Libera depois que você fica 1,5 s sem mexer e sem um pedido pela metade no campo.</summary>
    async Task<bool> Aguardar(Vigia vigia)
    {
        using var cts = new CancellationTokenSource(); _espera = cts; _desistiu = false;
        try
        {
            while (Environment.TickCount64 - Interlocked.Read(ref _ultimoUso) < 1500 || Barra.IsActive && Barra.Campo.Text.Length > 0) await Task.Delay(100, cts.Token);
            Barra.Definir(Repouso);
        }
        catch (OperationCanceledException) { if (_desistiu) { Barra.Definir(Repouso); Barra.Recado(Tr("Parei")); } }
        finally { vigia.Dispose(); if (_espera == cts) _espera = null; }
        return !_desistiu;
    }

    public void Dispose() { _olhar.Stop(); _fala++; Parar(); _espera?.Cancel(); UnhookWinEvent(_gancho); _atalho.Dispose(); Ponteiro.Desligar(); foreach (var j in Janelas) j.Close(); _presenca?.Encerrar(); }
}
