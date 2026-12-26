using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using Snapdive.Motor;
using static Snapdive.Motor.Win32;
namespace Snapdive.Seguranca;

public sealed record Pergunta(Risco Risco, string Titulo, string Detalhe, string Sim)
{
    /// <summary>Um sim vale para os próximos iguais desta tarefa. Nula: pergunta toda vez.</summary>
    public string? Chave { get; init; }
}
/// <summary>Você disse não, ou não respondeu.</summary>
public sealed class Recusado(string m) : InvalidOperationException(m);

/// <summary>Fica entre a decisão do modelo e a mão: antes de cada clique ou tecla que pode ter consequência, lê o alvo no Windows e pede o seu sim.</summary>
public sealed class Trava
{
    const int PrazoMs = 800, PasseMs = 60000, SeguinteMs = 20000, LiberadoMs = 600000;

    /// <summary>Mostra a pergunta e espera. Verdadeiro só com um sim seu.</summary>
    public required Func<Pergunta, CancellationToken, bool> Perguntar { get; init; }
    public required Func<nint, bool> Nossa { get; init; }
    /// <summary>Também pergunta quando o botão não tem nome legível.</summary>
    public Func<bool> Rigorosa { get; init; } = () => false;

    /// <summary>O que não pode ser visto também não pode ser tocado.</summary>
    public Veu? Veu { get; init; }
    void Barrar(Acao a)
    {
        if (Veu == null) return; var f = GetForegroundWindow();
        var por = a switch
        {
            Clique c => Veu.Motivo(Raiz(c.Em)), Rolar r => Veu.Motivo(Raiz(r.Em)), Traco t => Veu.Motivo(Raiz(t.Pontos[0])) ?? Veu.Motivo(Raiz(t.Pontos[^1])), Digitar => Veu.Motivo(f),
            Teclas k when k.Codigos.All(c => c is >= 173 and <= 179) => null,                                                  // som e música não são de janela nenhuma
            Teclas k => Veu.Motivo(f) ?? (Veu.SoUm().Length > 0 && Foge(k.Codigos) ? Veu.Limite : null), _ => null,
        };
        if (por != null) throw new InvalidOperationException(por);
        static bool Foge(ushort[] k) => k.Contains((ushort)91) || k.Contains((ushort)92) || k.Contains((ushort)18) && (k.Contains((ushort)9) || k.Contains((ushort)27)) || k.Contains((ushort)17) && k.Contains((ushort)27);
    }

    /// <summary>Acesso total: mandar arquivo para a Lixeira não pergunta.</summary>
    public Func<bool> Total { get; init; } = () => false;

    readonly Dictionary<nint, long> _liberadas = [];
    readonly ConcurrentDictionary<uint, string> _processos = new();
    readonly ConcurrentDictionary<uint, bool> _acordados = new();
    readonly Queue<string> _linhas = new();
    (string Marca, string Texto, long Ate)? _passe;
    (Risco Risco, string Processo, bool Definitivo, long Ate)? _seguinte;
    string _digitado = ""; nint _onde; bool _enterCoberto;

    /// <summary>Quanto levou a última leitura, para o motor descontar do intervalo entre ações.</summary>
    public double UltimaMs { get; private set; }

    /// <summary>O que estava sob o último clique, para as rotinas acharem de novo.</summary>
    internal Alvo? Visto { get; set; }
    internal string Programa(nint janela) => janela == 0 ? "" : Veu.Programa(janela);
    internal Alvo? Ver(Pt p, CancellationToken ct) => NoPonto(p, ct);
    /// <summary>Procura na janela da frente um elemento com este nome e tipo, visível, e diz onde é o meio dele.</summary>
    internal Pt? Procurar(string nome, string tipo, CancellationToken ct)
    {
        var h = GetForegroundWindow(); if (h == 0 || Nossa(h)) return null;
        return ComPrazo(() =>
        {
            using var _ = Pacote.Activate(); foreach (AutomationElement e in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, nome)))
            {
                if (Tipo(e) != tipo || e.Current.IsOffscreen) continue; var r = e.Current.BoundingRectangle; if (r.IsEmpty || r.Width < 2 || r.Height < 2) continue;
                return (object)new Pt((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2));
            }
            return null;
        }, ct, 2500) as Pt?;
    }

    readonly HashSet<string> _sins = [];
    public void NovaTarefa() { _sins.Clear(); _passe = null; _seguinte = null; _digitado = ""; _linhas.Clear(); }

    /// <summary>Chamada na thread da rajada, logo antes da ação. Verdadeiro se você foi consultado (o mouse pode ter saído do lugar).</summary>
    public bool Antes(Acao a, bool dentroDoTexto, CancellationToken ct)
    {
        var rel = Stopwatch.StartNew();
        if (!dentroDoTexto) _enterCoberto = false; Barrar(a);
        if (a is Local { Pede: { } pede })
        {
            if (pede() is not { } p0 || p0.Chave is { } feita && _sins.Contains(feita)) return false;
            if (!Perguntar(a.Aviso is { } diz ? p0 with { Detalhe = p0.Detalhe + "\n" + Tr("O Snapdive explicou: ") + (diz.Length > 200 ? diz[..199] + "…" : diz) } : p0, ct)) throw new Recusado("O usuário não autorizou.");
            if (p0.Chave is { } nova) _sins.Add(nova); return true;
        }
        Alvo? alvo; Risco r; bool legivel = true;
        switch (a)
        {
            case Clique { Direito: true } or Rolar or Esperar or Local when a.Aviso == null: return false;
            case Clique or Traco:
                var p = a is Clique c ? c.Em : ((Traco)a).Pontos[0];
                if (Nossa(Sob(p))) return false;                                  // o motor recusa sozinho
                alvo = NoPonto(p, ct); Visto = alvo; r = alvo == null || a is Clique { Direito: true } ? Risco.Nenhum : Juiz.Clique(alvo);
                if (a is Traco t && alvo is { Processo: "explorer" } && NoPonto(t.Pontos[^1], ct) is { } fim && Juiz.Lixeira(fim.Nome)) (alvo, r) = (fim, Risco.Apagar);
                legivel = alvo != null && !(Rigorosa() && Juiz.SemNome(alvo));
                break;
            case Digitar d:
                if (Nossa(GetForegroundWindow())) return false;
                if (Juiz.Cartao(d.Texto)) throw new InvalidOperationException("Parece número de cartão. Peça para o usuário digitar.");
                alvo = NoFoco(ct); r = Risco.Nenhum;
                if (alvo is { Senha: true }) throw new InvalidOperationException("Campo de senha. Peça para o usuário digitar.");
                Anotar(d.Texto);
                if (alvo is { Classe: "#32770" } && Juiz.Aciona(alvo.Tipo)) r = Juiz.PorTexto(alvo.Volta);   // uma letra já aperta o botão de um diálogo
                break;
            case Teclas k:
                var h = GetForegroundWindow();
                if (Nossa(h) || a.Aviso == null && !Juiz.Importa(k.Codigos, Classe(h), Processo(h))) return false;
                if (dentroDoTexto && _enterCoberto) { _enterCoberto = false; Enter(); return false; }
                alvo = NoFoco(ct); legivel = alvo != null; r = alvo == null ? Risco.Nenhum : Juiz.Teclas(k.Codigos, alvo, _digitado);
                break;
            default: alvo = null; r = Risco.Nenhum; break;                       // abrir ou desenhar, marcado pelo modelo
        }
        UltimaMs = rel.Elapsed.TotalMilliseconds;

        if (r == Risco.Nenhum && a.Aviso != null) r = Juiz.PorTexto(a.Aviso) is not Risco.Nenhum and var q ? q : Risco.Marcado;
        if (r == Risco.Nenhum && !legivel) r = Risco.Ilegivel;
        bool enter = a is Teclas { Codigos: var cod } && cod.Contains((ushort)13);
        if (r == Risco.Nenhum) { if (enter) Enter(); return false; }

        long agora = Environment.TickCount64; var janela = a is Clique or Traco ? Raiz(a is Clique z ? z.Em : ((Traco)a).Pontos[0]) : GetForegroundWindow();
        if (r == Risco.Ilegivel && _liberadas.TryGetValue(janela, out var ate) && agora < ate) { if (enter) Enter(); return false; }
        string Marca(Alvo? x) => $"{r}|{x?.Processo}|{x?.Alca}|{Programas.Normal(x?.Nome ?? "")}|{(a is Teclas y ? string.Join('+', y.Codigos) : a.GetType().Name)}";
        var marca = Marca(alvo); bool definitivo = Juiz.SemVolta(alvo?.Volta + " " + a.Aviso) || a is Teclas w && w.Codigos.Contains((ushort)46) && w.Codigos.Contains((ushort)16);
        if (r == Risco.Apagar && !definitivo && a.Aviso == null && a is Teclas or Traco && alvo?.Processo == "explorer" && Total()) return false;
        if (_passe is { } passe && passe.Marca == marca && passe.Texto == _digitado && agora < passe.Ate) { Feito(); return false; }
        // o "tem certeza?" que vem logo depois do que você acabou de autorizar
        if (_seguinte is { } s && a.Aviso == null && alvo != null && Juiz.Generico(alvo.Nome) && s.Risco == r && s.Processo == alvo.Processo && (s.Definitivo || !definitivo) && agora < s.Ate) { _seguinte = null; if (enter) Enter(); return false; }

        if (!Perguntar(Montar(r, a, alvo, janela, definitivo), ct)) throw new Recusado("O usuário não autorizou.");
        if (r == Risco.Ilegivel) _liberadas[janela] = Environment.TickCount64 + LiberadoMs;
        _passe = (marca, _digitado, Environment.TickCount64 + PasseMs);
        bool noTeclado = a is Teclas or Digitar; bool mudou = noTeclado && GetForegroundWindow() != janela;
        if (!mudou && alvo != null)
        {
            var de = noTeclado ? NoFoco(ct) : NoPonto(a is Clique c2 ? c2.Em : ((Traco)a).Pontos[alvo.Processo == "explorer" && Juiz.Lixeira(alvo.Nome) ? ^1 : 0], ct);
            mudou = de == null || Marca(de) != marca;
        }
        if (mudou) throw new InvalidOperationException("A tela mudou enquanto o usuário respondia. Ele autorizou este passo: olhe de novo e refaça só ele.");
        Feito();
        return true;

        void Feito()
        {
            _passe = null; _seguinte = (r, alvo?.Processo ?? "", definitivo, Environment.TickCount64 + SeguinteMs);
            if (a is Digitar) _enterCoberto = true; else if (enter) Enter();
        }
    }

    void Anotar(string texto)
    {
        var h = GetForegroundWindow(); if (h != _onde) { _onde = h; _digitado = ""; }
        _linhas.Clear(); foreach (var l in texto.Replace("\r\n", "\n").Split('\n')) _linhas.Enqueue(l);
        _digitado += _linhas.Dequeue();
    }
    void Enter() => _digitado = _linhas.TryDequeue(out var l) ? l : "";

    Pergunta Montar(Risco r, Acao a, Alvo? alvo, nint janela, bool definitivo)
    {
        var (titulo, sim) = r switch
        {
            Risco.Enviar => (Tr("Posso enviar?"), Tr("Sim, enviar")), Risco.Publicar => (Tr("Posso publicar?"), Tr("Sim, publicar")),
            Risco.Comprar => (Tr("Posso confirmar esta compra ou pagamento?"), Tr("Sim, confirmar")), Risco.Apagar => (definitivo ? Tr("Posso apagar de vez?") : Tr("Posso apagar?"), Tr("Sim, apagar")),
            Risco.Instalar => (Tr("Posso instalar ou desinstalar?"), Tr("Sim, pode")), Risco.Conta => (Tr("Posso mudar isto na conta ou no sistema?"), Tr("Sim, pode")),
            Risco.Comando => (Tr("Posso rodar este comando?"), Tr("Sim, rodar")), Risco.Ilegivel => (Tr("Não consigo ler este ponto. Posso mexer nesta janela por 10 minutos?"), Tr("Sim, pode")), _ => (Tr("Posso fazer isto?"), Tr("Sim, pode")),
        };
        static string Corta(string s, int n) => s.Length > n ? s[..(n - 1)] + "…" : s;
        var b = new StringBuilder(); string onde = Corta(Titulo(janela), 60);
        string gesto = a switch { Teclas k => k.Codigos.Contains((ushort)13) ? Tr("Tecla Enter") : k.Codigos.Contains((ushort)46) ? Tr("Tecla Delete") : Tr("Atalho de teclado"), Digitar => Tr("Digitar"), Local => "", _ => alvo is { Nome.Length: > 0 } ? Tr("Botão \"{0}\"", Corta(alvo.Nome, 60)) : Tr("Clique") };
        if (gesto.Length > 0) b.Append(onde.Length > 0 ? Tr("{0}, em {1}", gesto, onde) : gesto);
        if (r is Risco.Enviar or Risco.Publicar or Risco.Comando or Risco.Marcado && _digitado.Trim() is { Length: > 0 } t) b.Append(b.Length > 0 ? "\n" : "").Append(Tr("Texto: \"{0}\"", Corta(t.ReplaceLineEndings(" "), 220)));
        else if (alvo != null && Juiz.Generico(alvo.Nome) && alvo.Volta.Length > 0) b.Append('\n').Append(Corta(alvo.Volta, 220));
        if (a.Aviso is { } aviso) b.Append(b.Length > 0 ? "\n" : "").Append(Tr("O Snapdive explicou: ")).Append(Corta(aviso, 200));
        return new(r, titulo, b.ToString(), sim);
    }

    // ---------- leitura da tela pelo Windows ----------

    static nint Sob(Pt p) => WindowFromPoint(new() { X = p.X, Y = p.Y });
    static nint Raiz(Pt p) => GetAncestor(Sob(p), 2) is var r && r != 0 ? r : Sob(p);
    string Processo(nint h)
    {
        GetWindowThreadProcessId(h, out var id);
        return _processos.GetOrAdd(id, i => { try { using var p = Process.GetProcessById((int)i); return p.ProcessName; } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return ""; } });
    }

    static readonly CacheRequest Pacote = Criar();
    static CacheRequest Criar()
    {
        var c = new CacheRequest { TreeScope = TreeScope.Element, AutomationElementMode = AutomationElementMode.Full };
        foreach (var p in new[] { AutomationElement.NameProperty, AutomationElement.ControlTypeProperty, AutomationElement.HelpTextProperty, AutomationElement.IsPasswordProperty, AutomationElement.ProcessIdProperty }) c.Add(p);
        return c;
    }
    static string Tipo(AutomationElement e) => e.Cached.ControlType is { } t ? t.ProgrammaticName.Replace("ControlType.", "") : "";
    static string Nome(AutomationElement e) => (e.Cached.Name is { Length: > 0 } n ? n : e.Cached.HelpText ?? "").Trim();

    /// <summary>Lê com prazo: um programa travado não pode travar o Snapdive. Nulo quando não conseguiu.</summary>
    static T? ComPrazo<T>(Func<T?> f, CancellationToken ct, int ms = PrazoMs) where T : class
    {
        var t = Task.Run(() =>
        {
            for (int i = 0; ; i++)
                try { return f(); }
                catch (Exception e) when (e is ElementNotAvailableException or COMException or InvalidOperationException or Win32Exception or ArgumentException or UnauthorizedAccessException or TimeoutException) { if (i == 1) return null; Thread.Sleep(30); }
        }, CancellationToken.None);
        return t.Wait(ms, ct) ? t.Result : null;
    }

    Alvo? NoPonto(Pt p, CancellationToken ct)
    {
        var h = Sob(p); var raiz = Raiz(p); GetWindowThreadProcessId(raiz, out var id);
        return ComPrazo(() =>
        {
            long fim = Environment.TickCount64 + 600;
            while (true)
            {
                using var _ = Pacote.Activate();
                var e = AutomationElement.FromPoint(new(p.X, p.Y));
                // navegadores só montam a árvore de botões depois da primeira pergunta
                if (Classe(h).StartsWith("Chrome_") && !_acordados.ContainsKey(id) && Tipo(e) is "Document" or "Pane" or "Window" && Environment.TickCount64 < fim) { Thread.Sleep(40); continue; }
                if (Classe(h).StartsWith("Chrome_RenderWidget")) _acordados.TryAdd(id, true);
                return Descrever(e, raiz);
            }
        }, ct);
    }

    Alvo? NoFoco(CancellationToken ct)
    {
        var h = GetForegroundWindow();
        return ComPrazo(() => { using var _ = Pacote.Activate(); return AutomationElement.FocusedElement is { } e ? Descrever(e, h) : null; }, ct);
    }

    /// <summary>O texto dentro de um botão vale pelo botão.</summary>
    Alvo Descrever(AutomationElement e, nint janela)
    {
        var folha = e; var x = e; string nome = Nome(e), tipo = Tipo(e); bool senha = e.Cached.IsPassword; string classe = Classe(janela);
        if (tipo is not ("Edit" or "Document" or "ComboBox"))
            for (int i = 0; i < 4 && x != null; i++, x = TreeWalker.ControlViewWalker.GetParent(x, Pacote))
                if (Juiz.Aciona(Tipo(x))) { folha = x; tipo = Tipo(x); if (Nome(x).Length > 0) nome = Nome(x); break; }
                else if (nome.Length == 0 && i < 2 && Tipo(x) is "Text" or "Image" or "Group") nome = Nome(x);
        string volta = Juiz.Generico(nome) || classe == "#32770" ? EmVolta(folha, Titulo(janela), classe == "#32770") : "";
        return new(nome.Length > 300 ? nome[..300] : nome, tipo, Processo(janela), Titulo(janela), classe, janela, senha, volta);
    }

    /// <summary>Textos perto do botão: sobe um nível por vez até achar algo sério. Numa caixa de diálogo, lê a caixa inteira.</summary>
    static string EmVolta(AutomationElement e, string titulo, bool dialogo)
    {
        var w = TreeWalker.ControlViewWalker; long fim = Environment.TickCount64 + 350; string texto = titulo; var topo = e;
        for (int i = 0; i < 6 && Environment.TickCount64 < fim; i++)
        {
            var pai = w.GetParent(topo, Pacote); if (pai == null || pai == AutomationElement.RootElement || Tipo(pai) == "Document") break;
            topo = pai; bool janela = Tipo(topo) == "Window";
            if (dialogo && !janela && i < 5) continue;
            var b = new StringBuilder(Nome(topo)); int n = 0; Descer(topo, 0, b, ref n); if (b.Length > 0) texto = titulo.Length > 0 && !b.ToString().Contains(titulo) ? titulo + " · " + b : b.ToString();
            if (janela || Juiz.PorTexto(b.ToString()) != Risco.Nenhum) break;
        }
        return texto;

        void Descer(AutomationElement x, int nivel, StringBuilder b, ref int n)
        {
            for (var f = w.GetFirstChild(x, Pacote); f != null && n < 90 && b.Length < 900 && Environment.TickCount64 < fim; f = w.GetNextSibling(f, Pacote))
            {
                n++; if (Tipo(f) is "Text" or "Edit" or "Header" or "Pane" or "Group" or "Hyperlink" && Nome(f) is { Length: > 0 } t && !b.ToString().Contains(t)) b.Append(b.Length > 0 ? " · " : "").Append(t);
                if (nivel < 7) Descer(f, nivel + 1, b, ref n);
            }
        }
    }

    /// <summary>Acorda a leitura da janela da frente enquanto o cérebro pensa, para a primeira ação não esperar.</summary>
    public void Acordar() => _ = Task.Run(() =>
    {
        var h = GetForegroundWindow(); if (h == 0 || Nossa(h) || !GetWindowRect(h, out var r)) return;
        var meio = new Pt((r.E + r.D) / 2, (r.T + r.B) / 2);
        if (Raiz(meio) == h) try { NoPonto(meio, CancellationToken.None); } catch (AggregateException) { }
    });
}
